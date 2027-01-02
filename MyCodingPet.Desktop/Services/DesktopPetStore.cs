using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Threading;
using Microsoft.Win32;
using MyCodingPet.Services;

namespace MyCodingPet.Desktop.Services
{
    internal sealed class DesktopFocusEventArgs : EventArgs
    {
        public DesktopFocusEventArgs(
            FocusSessionSnapshot snapshot,
            bool sessionCompleted = false,
            bool leveledUp = false,
            bool enteredOvertime = false,
            bool enteredBreak = false,
            bool breakFinished = false,
            string announcement = "")
        {
            Snapshot = snapshot;
            SessionCompleted = sessionCompleted;
            LeveledUp = leveledUp;
            EnteredOvertime = enteredOvertime;
            EnteredBreak = enteredBreak;
            BreakFinished = breakFinished;
            Announcement = announcement ?? string.Empty;
        }

        public FocusSessionSnapshot Snapshot { get; }
        public bool SessionCompleted { get; }
        public bool LeveledUp { get; }
        public bool EnteredOvertime { get; }
        public bool EnteredBreak { get; }
        public bool BreakFinished { get; }
        public string Announcement { get; }
    }

    /// <summary>
    /// Standalone desktop store for PetState synchronized with %LocalAppData%\MyCodingPet\pet-state.json.
    /// Provides debounced atomic persistence, live FileSystemWatcher sync with Visual Studio VSIX without save loops,
    /// stat decay, progression/quests/achievements, Focus session state machine, and OS lock auto-pause.
    /// Accessed and mutated on the WPF UI thread.
    /// </summary>
    internal static class DesktopPetStore
    {
        private static readonly string StateDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "MyCodingPet");

        private const string StateFileName = "pet-state.json";
        private static readonly int CurrentPid = System.Diagnostics.Process.GetCurrentProcess().Id;

        private static readonly IClock Clock = new SystemClock();
        private static readonly FocusSessionStateMachine FocusMachine = new FocusSessionStateMachine();

        private static Dispatcher? _dispatcher;
        private static DispatcherTimer? _saveTimer;
        private static DispatcherTimer? _decayTimer;
        private static DispatcherTimer? _focusTimer;
        private static DispatcherTimer? _reloadTimer;
        private static DispatcherTimer? _liveReloadTimer;
        private static FileSystemWatcher? _watcher;

        private static bool _initialized;
        private static bool _systemEventsHooked;
        private static int _idleCheckCounter;
        private static DateTime _suppressReloadUntilUtc = DateTime.MinValue;
        private static DateTime _suppressLiveReloadUntilUtc = DateTime.MinValue;
        private static string _lastKnownSavedUtc = string.Empty;
        private static string _lastKnownLiveUpdatedUtc = string.Empty;

        public static PetState State { get; private set; } = new PetState();
        public static FocusPhase FocusPhase => FocusMachine.Phase;
        public static FocusSessionSnapshot FocusSnapshot => FocusMachine.GetSnapshot(State.PomodoroWorkMinutes, State.PomodoroBreakMinutes);
        public static bool IsQuietFocus => State.FocusShieldEnabled || (FocusMachine.Phase == FocusPhase.Focusing && State.MuteDuringPomodoro);

        public static event EventHandler? Changed;
        public static event EventHandler<string>? MilestoneAnnounced;
        public static event EventHandler<DesktopFocusEventArgs>? FocusStateChanged;

        public static void Initialize()
        {
            if (_initialized) return;
            _initialized = true;
            _dispatcher = Dispatcher.CurrentDispatcher;

            State = PetStateService.Load(Clock);
            State.EnsureDailyQuestsFresh(Clock.Now);
            _lastKnownSavedUtc = State.LastSavedUtc ?? string.Empty;

            _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            _saveTimer.Tick += OnSaveTimerTick;

            _decayTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(Math.Max(1, State.DecayIntervalMinutes)) };
            _decayTimer.Tick += OnDecayTimerTick;

            _focusTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _focusTimer.Tick += OnFocusTimerTick;

            _reloadTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) };
            _reloadTimer.Tick += OnReloadTimerTick;

            _liveReloadTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(220) };
            _liveReloadTimer.Tick += OnLiveReloadTimerTick;

            HookSystemEvents();
            StartFileWatcher();
            SyncDecayTimer();
            TryImportLiveFocusFromDisk(initialLoad: true);
        }

        public static void Shutdown()
        {
            if (!_initialized) return;

            UnhookSystemEvents();
            StopFileWatcher();

            if (_reloadTimer != null)
            {
                _reloadTimer.Stop();
                _reloadTimer.Tick -= OnReloadTimerTick;
                _reloadTimer = null;
            }

            if (_liveReloadTimer != null)
            {
                _liveReloadTimer.Stop();
                _liveReloadTimer.Tick -= OnLiveReloadTimerTick;
                _liveReloadTimer = null;
            }

            if (_saveTimer != null)
            {
                _saveTimer.Stop();
                _saveTimer.Tick -= OnSaveTimerTick;
                _saveTimer = null;
            }

            if (_decayTimer != null)
            {
                _decayTimer.Stop();
                _decayTimer.Tick -= OnDecayTimerTick;
                _decayTimer = null;
            }

            if (_focusTimer != null)
            {
                _focusTimer.Stop();
                _focusTimer.Tick -= OnFocusTimerTick;
                _focusTimer = null;
            }

            SaveStateInternal();
            _initialized = false;
            _dispatcher = null;
        }

        private static bool _evaluatingAchievements;

        public static void Mutate(Action<PetState> change)
        {
            if (!_initialized) Initialize();

            change(State);
            State.ClampStats();

            List<PetAchievement>? autoUnlocked = null;
            if (!_evaluatingAchievements)
            {
                _evaluatingAchievements = true;
                try
                {
                    var unlocked = PetAchievementCatalog.EvaluateAndUnlock(State, Clock.Now);
                    if (unlocked.Count > 0)
                    {
                        autoUnlocked = unlocked;
                    }
                }
                finally
                {
                    _evaluatingAchievements = false;
                }
            }

            SyncDecayTimer();
            ScheduleSave();
            Changed?.Invoke(null, EventArgs.Empty);

            if (autoUnlocked != null)
            {
                for (var i = 0; i < autoUnlocked.Count; i++)
                {
                    var a = autoUnlocked[i];
                    MilestoneAnnounced?.Invoke(null, $"🏆 Achievement: {a.Emoji} {a.Title} (+{a.CoinReward} 🪙)");
                }
            }
        }

        public static bool ToggleEnabled()
        {
            var enabled = false;
            Mutate(s =>
            {
                s.Enabled = !s.Enabled;
                enabled = s.Enabled;
            });
            return enabled;
        }

        public static bool RecordPat()
        {
            var leveled = false;
            var announcements = new List<string>();
            Mutate(s =>
            {
                s.Happiness += 6;
                s.Coins += 2;
                s.RecordDailyActivity(Clock.Now, 1);
                leveled = s.AddXp(5);
                announcements.AddRange(EvaluateProgression(s, ref leveled));
            });
            NotifyAnnouncements(announcements);
            return leveled;
        }

        public static bool RecordFeed()
        {
            var leveled = false;
            var announcements = new List<string>();
            Mutate(s =>
            {
                s.Hunger += 25;
                s.Happiness += 5;
                s.Coins += 2;
                s.RecordDailyActivity(Clock.Now, 1);
                leveled = s.AddXp(8);
                announcements.AddRange(EvaluateProgression(s, ref leveled));
            });
            NotifyAnnouncements(announcements);
            return leveled;
        }

        public static bool RecordBallCatch()
        {
            var leveled = false;
            var announcements = new List<string>();
            Mutate(s =>
            {
                s.Happiness += 18;
                s.Energy -= 10;
                s.Hunger -= 4;
                s.Coins += 5;
                s.RecordDailyActivity(Clock.Now, 2);
                leveled = s.AddXp(15);
                announcements.AddRange(EvaluateProgression(s, ref leveled));
            });
            NotifyAnnouncements(announcements);
            return leveled;
        }

        public static bool RecordPomodoroCompleted(int? completedMinutes = null)
        {
            var leveled = false;
            var announcements = new List<string>();
            Mutate(s =>
            {
                s.TouchDailyStreak(Clock.Now);
                s.EnsureDailyQuestsFresh(Clock.Now);
                var prevDaily = s.DailyFocusMinutes;
                var mins = Math.Max(1, completedMinutes ?? s.PomodoroWorkMinutes);
                s.TotalPomodorosCompleted++;
                s.DailyPomodorosProgress++;
                s.DailyFocusMinutes += mins;
                s.TotalFocusMinutes += mins;
                if (s.DailyFocusGoalMinutes > 0 && prevDaily < s.DailyFocusGoalMinutes && s.DailyFocusMinutes >= s.DailyFocusGoalMinutes)
                {
                    s.DailyGoalReachedCount++;
                }
                s.TouchFocusStreak(Clock.Now);
                s.RecordFocusSessionLog(Clock.Now, mins, FocusMachine.Intention, completedFull: true);
                s.Happiness += 10;
                s.Coins += 20;
                s.RecordDailyActivity(Clock.Now, 5);
                leveled = s.AddXp(20);
                announcements.AddRange(EvaluateProgression(s, ref leveled));
            });
            NotifyAnnouncements(announcements);
            return leveled;
        }

        private static DateTime _lastGlideRewardUtc = DateTime.MinValue;
        private static DateTime _lastTrampolineRewardUtc = DateTime.MinValue;
        private static DateTime _lastParkourRewardUtc = DateTime.MinValue;
        private static DateTime _lastFlowComboRewardUtc = DateTime.MinValue;
        private static DateTime _lastDesktopGitRewardUtc = DateTime.MinValue;

        public static void RecordMusicVibe()
        {
            var leveled = false;
            var announcements = new List<string>();
            Mutate(s =>
            {
                s.TotalMusicVibes++;
                s.Happiness += 2;
                announcements.AddRange(EvaluateProgression(s, ref leveled));
            });
            NotifyAnnouncements(announcements);
        }

        public static bool RecordFlowCombo(out bool rewarded)
        {
            var leveled = false;
            var didReward = false;
            var announcements = new List<string>();
            var utcNow = Clock.UtcNow;
            var canReward = (utcNow - _lastFlowComboRewardUtc).TotalSeconds >= 90.0;

            Mutate(s =>
            {
                s.TotalFlowCombos++;
                if (canReward)
                {
                    _lastFlowComboRewardUtc = utcNow;
                    didReward = true;
                    s.TouchDailyStreak(Clock.Now);
                    s.Happiness += 4;
                    s.Coins += 3;
                    s.RecordDailyActivity(Clock.Now, 2);
                    leveled = s.AddXp(8);
                }
                announcements.AddRange(EvaluateProgression(s, ref leveled));
            });

            rewarded = didReward;
            NotifyAnnouncements(announcements);
            return leveled;
        }

        public static bool RecordDesktopGitEvent(bool isPush, out bool rewarded)
        {
            var leveled = false;
            var didReward = false;
            var announcements = new List<string>();
            var utcNow = Clock.UtcNow;
            var canReward = (utcNow - _lastDesktopGitRewardUtc).TotalSeconds >= 20.0;

            Mutate(s =>
            {
                s.TouchDailyStreak(Clock.Now);
                s.EnsureDailyQuestsFresh(Clock.Now);
                if (isPush) s.TotalPushes++;
                else s.TotalCommits++;

                if (canReward)
                {
                    _lastDesktopGitRewardUtc = utcNow;
                    didReward = true;
                    s.Happiness += 10;
                    s.Coins += isPush ? 12 : 10;
                    s.RecordDailyActivity(Clock.Now, isPush ? 4 : 3);
                    leveled = s.AddXp(isPush ? 18 : 15);
                }
                announcements.AddRange(EvaluateProgression(s, ref leveled));
            });

            rewarded = didReward;
            NotifyAnnouncements(announcements);
            return leveled;
        }

        public static bool AddWatchedGitRepo(string folderPath)
        {
            if (string.IsNullOrWhiteSpace(folderPath)) return false;
            var normalized = folderPath.Trim().TrimEnd('\\', '/');
            var added = false;
            Mutate(s =>
            {
                s.DesktopWatchedGitRepos ??= new List<string>();
                for (var i = 0; i < s.DesktopWatchedGitRepos.Count; i++)
                {
                    if (string.Equals(s.DesktopWatchedGitRepos[i], normalized, StringComparison.OrdinalIgnoreCase))
                    {
                        return;
                    }
                }
                if (s.DesktopWatchedGitRepos.Count >= 8)
                {
                    s.DesktopWatchedGitRepos.RemoveAt(0);
                }
                s.DesktopWatchedGitRepos.Add(normalized);
                added = true;
            });
            return added;
        }

        public static bool RemoveWatchedGitRepo(string folderPath)
        {
            if (string.IsNullOrWhiteSpace(folderPath)) return false;
            var removed = false;
            Mutate(s =>
            {
                if (s.DesktopWatchedGitRepos == null) return;
                for (var i = s.DesktopWatchedGitRepos.Count - 1; i >= 0; i--)
                {
                    if (string.Equals(s.DesktopWatchedGitRepos[i], folderPath, StringComparison.OrdinalIgnoreCase))
                    {
                        s.DesktopWatchedGitRepos.RemoveAt(i);
                        removed = true;
                    }
                }
            });
            return removed;
        }

        public static void RecordWallClimb()
        {
            var leveled = false;
            var announcements = new List<string>();
            Mutate(s =>
            {
                s.TotalWallClimbs++;
                announcements.AddRange(EvaluateProgression(s, ref leveled));
            });
            NotifyAnnouncements(announcements);
        }

        public static bool RecordWindowParkour(out bool rewarded)
        {
            var leveled = false;
            var didReward = false;
            var announcements = new List<string>();
            var utcNow = Clock.UtcNow;
            var canReward = (utcNow - _lastParkourRewardUtc).TotalSeconds >= 25.0;

            Mutate(s =>
            {
                s.TotalWindowParkours++;
                if (canReward)
                {
                    _lastParkourRewardUtc = utcNow;
                    didReward = true;
                    s.Happiness += 5;
                    s.Coins += 4;
                    s.RecordDailyActivity(Clock.Now, 1);
                    leveled = s.AddXp(8);
                }
                announcements.AddRange(EvaluateProgression(s, ref leveled));
            });

            rewarded = didReward;
            NotifyAnnouncements(announcements);
            return leveled;
        }

        public static bool RecordSnackCaught(DesktopSnackKind kind)
        {
            var leveled = false;
            var announcements = new List<string>();
            Mutate(s =>
            {
                s.TotalSnacksCaught++;
                switch (kind)
                {
                    case DesktopSnackKind.Fish:
                        s.Hunger += 15;
                        s.Happiness += 14;
                        s.Coins += 4;
                        leveled = s.AddXp(10);
                        break;
                    case DesktopSnackKind.Coffee:
                        s.Energy += 18;
                        s.Happiness += 8;
                        s.Coins += 4;
                        leveled = s.AddXp(10);
                        break;
                    default:
                        s.Hunger += 20;
                        s.Happiness += 7;
                        s.Coins += 3;
                        leveled = s.AddXp(8);
                        break;
                }
                s.RecordDailyActivity(Clock.Now, 1);
                announcements.AddRange(EvaluateProgression(s, ref leveled));
            });
            NotifyAnnouncements(announcements);
            return leveled;
        }

        public static bool RecordTrampolineBounce(out bool rewarded)
        {
            var leveled = false;
            var didReward = false;
            var announcements = new List<string>();
            var utcNow = Clock.UtcNow;
            var canReward = (utcNow - _lastTrampolineRewardUtc).TotalSeconds >= 18.0;

            Mutate(s =>
            {
                s.TotalTrampolineBounces++;
                if (canReward)
                {
                    _lastTrampolineRewardUtc = utcNow;
                    didReward = true;
                    s.Happiness += 5;
                    s.Coins += 3;
                    s.RecordDailyActivity(Clock.Now, 1);
                    leveled = s.AddXp(6);
                }
                announcements.AddRange(EvaluateProgression(s, ref leveled));
            });

            rewarded = didReward;
            NotifyAnnouncements(announcements);
            return leveled;
        }

        public static bool RecordGlideLanded(out bool rewarded)
        {
            var leveled = false;
            var didReward = false;
            var announcements = new List<string>();
            var utcNow = Clock.UtcNow;
            var canReward = (utcNow - _lastGlideRewardUtc).TotalSeconds >= 20.0;

            Mutate(s =>
            {
                s.TotalGlides++;
                if (canReward)
                {
                    _lastGlideRewardUtc = utcNow;
                    didReward = true;
                    s.Happiness += 4;
                    s.Coins += 3;
                    s.RecordDailyActivity(Clock.Now, 1);
                    leveled = s.AddXp(6);
                }
                announcements.AddRange(EvaluateProgression(s, ref leveled));
            });

            rewarded = didReward;
            NotifyAnnouncements(announcements);
            return leveled;
        }

        public static bool TryBuyOrSelectGlider(PetGlider glider, out string feedback)
        {
            var msg = string.Empty;
            var changed = false;
            Mutate(s =>
            {
                if (PetGliderCatalog.IsUnlocked(glider, s))
                {
                    s.SelectedGlider = (int)glider;
                    msg = $"🪂 Glider aktif: {PetGliderCatalog.Label(glider)}!";
                    changed = true;
                }
                else
                {
                    var price = PetGliderCatalog.PriceCoins(glider);
                    if (PetGliderCatalog.TryBuyGlider(glider, s))
                    {
                        msg = $"🎉 Berhasil beli & pakai {PetGliderCatalog.Label(glider)} ({price} 🪙)!";
                        changed = true;
                    }
                    else
                    {
                        msg = $"Koin belum cukup untuk {PetGliderCatalog.Label(glider)} (butuh {price} 🪙, punya {s.Coins} 🪙).";
                    }
                }
            });
            feedback = msg;
            return changed;
        }

        public static bool TryBuyOrToggleDecor(RoomDecor decor, out string feedback)
        {
            var msg = string.Empty;
            var changed = false;
            Mutate(s =>
            {
                if (RoomDecorCatalog.IsUnlocked(decor, s))
                {
                    var nowEquipped = RoomDecorCatalog.ToggleEquippedDecor(decor, s);
                    msg = nowEquipped
                        ? $"🛋 Dipajang di panggung: {RoomDecorCatalog.Label(decor)}!"
                        : $"📦 Disimpan: {RoomDecorCatalog.Label(decor)}.";
                    changed = true;
                }
                else
                {
                    var price = RoomDecorCatalog.PriceCoins(decor);
                    if (RoomDecorCatalog.TryBuyDecor(decor, s))
                    {
                        msg = $"🎉 Berhasil beli & pajang {RoomDecorCatalog.Label(decor)} ({price} 🪙)!";
                        changed = true;
                    }
                    else
                    {
                        msg = $"Koin belum cukup untuk {RoomDecorCatalog.Label(decor)} (butuh {price} 🪙, punya {s.Coins} 🪙).";
                    }
                }
            });
            feedback = msg;
            return changed;
        }

        public static bool StartFocus(string? intention = null)
        {
            if (!_initialized) Initialize();
            if (!State.Enabled) return false;

            var cleanIntention = intention != null
                ? FocusSessionStateMachine.SanitizeIntention(intention)
                : State.LastFocusIntention;

            if (!string.Equals(cleanIntention, State.LastFocusIntention, StringComparison.Ordinal))
            {
                Mutate(s => s.LastFocusIntention = cleanIntention);
            }

            var snap = FocusMachine.StartFocus(State.PomodoroWorkMinutes, State.PomodoroBreakMinutes, cleanIntention);
            _idleCheckCounter = 0;
            _focusTimer?.Start();
            PublishLiveFocusState();
            DesktopSoundService.PlayFocusStart();

            var label = string.IsNullOrEmpty(snap.Intention) ? string.Empty : $" · \"{snap.Intention}\"";
            FocusStateChanged?.Invoke(
                null,
                new DesktopFocusEventArgs(
                    snap,
                    announcement: $"🍅 Fokus {snap.ActiveWorkMinutes}m dimulai{label}! Aku temani dengan tenang di sampingmu."));
            return true;
        }

        public static bool PauseFocus(bool dueToSystemLock = false, bool dueToIdle = false)
        {
            if (!_initialized) Initialize();
            if (!FocusMachine.Pause()) return false;

            _focusTimer?.Stop();
            PublishLiveFocusState();
            var msg = dueToSystemLock
                ? "⏸ Fokus otomatis dijeda saat layar terkunci. Klik ▶ Lanjut saat siap!"
                : dueToIdle
                    ? $"⏸ Fokus otomatis dijeda setelah {State.AutoPauseIdleMinutes} menit idle."
                    : "⏸ Sesi fokus dijeda. Tidak ada penalti — lanjutkan kapan saja!";
            FocusStateChanged?.Invoke(null, new DesktopFocusEventArgs(FocusSnapshot, announcement: msg));
            return true;
        }

        public static bool ResumeFocus()
        {
            if (!_initialized) Initialize();
            if (!State.Enabled || !FocusMachine.Resume()) return false;

            _idleCheckCounter = 0;
            _focusTimer?.Start();
            PublishLiveFocusState();
            DesktopSoundService.PlayFocusStart();
            FocusStateChanged?.Invoke(
                null,
                new DesktopFocusEventArgs(FocusSnapshot, announcement: "▶ Sesi fokus dilanjutkan! Tetap santai & fokus 🍅"));
            return true;
        }

        public static bool ExtendFocusMinutes(int extraMinutes = 5)
        {
            if (!_initialized) Initialize();
            if (!FocusMachine.ExtendFocusMinutes(extraMinutes)) return false;

            PublishLiveFocusState();
            FocusStateChanged?.Invoke(
                null,
                new DesktopFocusEventArgs(FocusSnapshot, announcement: $"⏱ Ditambah +{extraMinutes} menit untuk menjaga flow!"));
            return true;
        }

        public static bool AddFocusTask(string title)
        {
            var clean = FocusSessionStateMachine.SanitizeIntention(title);
            if (string.IsNullOrEmpty(clean)) return false;
            var added = false;
            Mutate(s =>
            {
                s.FocusTasks ??= new List<FocusTaskItem>();
                if (s.FocusTasks.Count >= 5) return;
                s.FocusTasks.Add(new FocusTaskItem
                {
                    Id = Guid.NewGuid().ToString("N").Substring(0, 8),
                    Title = clean,
                    IsCompleted = false,
                });
                added = true;
            });
            return added;
        }

        public static bool ToggleFocusTask(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            var nowDone = false;
            var leveled = false;
            var announcements = new List<string>();
            Mutate(s =>
            {
                if (s.FocusTasks == null) return;
                for (var i = 0; i < s.FocusTasks.Count; i++)
                {
                    var t = s.FocusTasks[i];
                    if (t != null && string.Equals(t.Id, id, StringComparison.Ordinal))
                    {
                        t.IsCompleted = !t.IsCompleted;
                        nowDone = t.IsCompleted;
                        if (nowDone)
                        {
                            s.Coins += 5;
                            s.Happiness += 5;
                            s.RecordDailyActivity(Clock.Now, 1);
                            leveled = s.AddXp(10);
                            announcements.AddRange(EvaluateProgression(s, ref leveled));
                        }
                        break;
                    }
                }
            });
            if (nowDone) NotifyAnnouncements(announcements);
            return nowDone;
        }

        public static void RemoveFocusTask(string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            Mutate(s =>
            {
                if (s.FocusTasks == null) return;
                s.FocusTasks.RemoveAll(t => t != null && string.Equals(t.Id, id, StringComparison.Ordinal));
            });
        }

        public static bool StartBreak()
        {
            if (!_initialized) Initialize();
            if (!State.Enabled) return false;

            var stopRes = FocusMachine.StartBreak(State.PomodoroBreakMinutes, State.AutoLongBreakEnabled);
            var credited = stopRes.OvertimeMinutes + stopRes.PartialFocusMinutes;
            if (credited > 0)
            {
                RecordAdditionalFocusMinutes(credited, logPartial: stopRes.PartialFocusMinutes > 0);
            }

            _focusTimer?.Start();
            PublishLiveFocusState();
            DesktopSoundService.PlayBreakReady();
            var extra = credited > 0 ? $" (+{credited}m dicatat)" : string.Empty;
            FocusStateChanged?.Invoke(
                null,
                new DesktopFocusEventArgs(
                    FocusSnapshot,
                    enteredBreak: true,
                    announcement: $"☕ Istirahat {FocusMachine.ActiveBreakMinutes} menit dimulai{extra}! Istirahatkan mata, minum air, atau stretch sebentar."));
            return true;
        }

        public static bool SkipBreak()
        {
            if (!_initialized) Initialize();
            if (!FocusMachine.SkipBreak()) return false;

            _focusTimer?.Stop();
            PublishLiveFocusState();
            FocusStateChanged?.Invoke(
                null,
                new DesktopFocusEventArgs(FocusSnapshot, breakFinished: true, announcement: "⏭ Break dilewati — siap untuk sesi fokus berikutnya!"));
            return true;
        }

        public static bool StopFocus()
        {
            if (!_initialized) Initialize();
            if (!FocusSnapshot.IsActive) return false;

            var stopRes = FocusMachine.Stop();
            _focusTimer?.Stop();

            var credited = stopRes.OvertimeMinutes + stopRes.PartialFocusMinutes;
            if (credited > 0)
            {
                RecordAdditionalFocusMinutes(credited, logPartial: stopRes.PartialFocusMinutes > 0);
            }

            PublishLiveFocusState();
            var msg = stopRes.OvertimeMinutes > 0
                ? $"✨ Sesi flow selesai (+{stopRes.OvertimeMinutes}m overtime tercatat). Kerja bagus!"
                : stopRes.PartialFocusMinutes > 0
                    ? $"🍅 Sesi dihentikan dengan tenang (+{stopRes.PartialFocusMinutes}m fokus tetap dicatat, tanpa penalti)."
                    : "🍅 Focus timer dihentikan.";
            FocusStateChanged?.Invoke(null, new DesktopFocusEventArgs(FocusSnapshot, announcement: msg));
            return true;
        }

        public static void SetPomodoroPreset(int workMinutes, int breakMinutes)
        {
            Mutate(s =>
            {
                s.PomodoroWorkMinutes = workMinutes;
                s.PomodoroBreakMinutes = breakMinutes;
            });
            FocusStateChanged?.Invoke(null, new DesktopFocusEventArgs(FocusSnapshot));
        }

        public static bool ExportState(string destinationPath)
        {
            if (!_initialized) Initialize();
            return PetStateService.ExportToFile(State, destinationPath, Clock);
        }

        public static bool ImportState(string sourcePath)
        {
            if (!_initialized) Initialize();
            var imported = PetStateService.ImportFromFile(sourcePath, Clock);
            if (imported == null)
            {
                return false;
            }

            State = imported;
            State.EnsureDailyQuestsFresh(Clock.Now);
            SyncDecayTimer();
            ScheduleSave();
            Changed?.Invoke(null, EventArgs.Empty);
            FocusStateChanged?.Invoke(null, new DesktopFocusEventArgs(FocusSnapshot));
            return true;
        }

        public static void SaveNow()
        {
            _saveTimer?.Stop();
            if (_initialized)
            {
                SaveStateInternal();
            }
        }

        private static void RecordAdditionalFocusMinutes(int minutes, bool logPartial = false)
        {
            if (minutes <= 0) return;
            var leveled = false;
            var announcements = new List<string>();
            Mutate(s =>
            {
                s.EnsureDailyQuestsFresh(Clock.Now);
                var prevDaily = s.DailyFocusMinutes;
                s.DailyFocusMinutes += minutes;
                s.TotalFocusMinutes += minutes;
                if (s.DailyFocusGoalMinutes > 0 && prevDaily < s.DailyFocusGoalMinutes && s.DailyFocusMinutes >= s.DailyFocusGoalMinutes)
                {
                    s.DailyGoalReachedCount++;
                }
                if (logPartial)
                {
                    s.RecordFocusSessionLog(Clock.Now, minutes, FocusMachine.Intention, completedFull: false);
                }
                s.RecordDailyActivity(Clock.Now, Math.Min(3, Math.Max(1, minutes / 5)));
                announcements.AddRange(EvaluateProgression(s, ref leveled));
            });
            NotifyAnnouncements(announcements);
        }

        private static void OnSaveTimerTick(object? sender, EventArgs e)
        {
            _saveTimer?.Stop();
            SaveStateInternal();
        }

        private static void OnDecayTimerTick(object? sender, EventArgs e)
        {
            if (!State.Enabled) return;
            Mutate(st =>
            {
                st.Hunger -= 2;
                st.Energy -= 1;
                if (st.Hunger < 30)
                {
                    st.Happiness -= 2;
                }
            });
        }

        private static void OnFocusTimerTick(object? sender, EventArgs e)
        {
            if (!State.Enabled || !FocusSnapshot.IsActive || FocusMachine.Phase == FocusPhase.Paused)
            {
                _focusTimer?.Stop();
                return;
            }

            if (FocusMachine.Phase == FocusPhase.Focusing && State.AutoPauseIdleMinutes > 0)
            {
                _idleCheckCounter++;
                if (_idleCheckCounter >= 5)
                {
                    _idleCheckCounter = 0;
                    if (SystemActivityService.GetSystemIdleDuration().TotalMinutes >= State.AutoPauseIdleMinutes)
                    {
                        PauseFocus(dueToIdle: true);
                        return;
                    }
                }
            }

            var tick = FocusMachine.Tick(State.SoftOvertimeEnabled, State.AutoLongBreakEnabled);
            if (!tick.StateChanged)
            {
                return;
            }

            if (tick.SessionCompleted || tick.EnteredBreak || tick.EnteredOvertime || tick.BreakFinished)
            {
                PublishLiveFocusState();
            }

            var leveledUp = false;
            var announcement = string.Empty;

            if (tick.SessionCompleted)
            {
                leveledUp = RecordPomodoroCompleted(tick.CompletedWorkMinutes);
                if (leveledUp)
                {
                    DesktopSoundService.PlayLevelUp();
                }
                else
                {
                    DesktopSoundService.PlayPomodoroDone();
                }

                var sessions = State.DailyFocusSessions;
                var totalToday = State.DailyFocusMinutes;
                if (tick.EnteredOvertime)
                {
                    announcement = leveledUp
                        ? $"🍅 Sesi ke-{sessions} tuntas (+20 XP, +20 🪙, LEVEL UP Lv {State.Level})! Total {totalToday}m hari ini · Mode Flow aktif ✨"
                        : $"🍅 Sesi ke-{sessions} tuntas (+20 XP, +20 🪙)! Total {totalToday}m hari ini · Lanjut flow atau klik Break ☕";
                }
                else
                {
                    announcement = leveledUp
                        ? $"🍅 Sesi ke-{sessions} tuntas (+20 XP, +20 🪙, LEVEL UP Lv {State.Level})! Istirahat {FocusMachine.ActiveBreakMinutes} menit ☕"
                        : $"🍅 Sesi ke-{sessions} tuntas ({totalToday}m hari ini)! Waktunya istirahat {FocusMachine.ActiveBreakMinutes} menit ☕";
                }
            }
            else if (tick.BreakFinished)
            {
                _focusTimer?.Stop();
                DesktopSoundService.PlayBreakReady();
                announcement = $"☕ Istirahat {FocusMachine.ActiveBreakMinutes} menit selesai! Klik 🍅 Mulai Fokus kalau siap sesi baru.";
            }

            FocusStateChanged?.Invoke(
                null,
                new DesktopFocusEventArgs(
                    FocusSnapshot,
                    sessionCompleted: tick.SessionCompleted,
                    leveledUp: leveledUp,
                    enteredOvertime: tick.EnteredOvertime,
                    enteredBreak: tick.EnteredBreak,
                    breakFinished: tick.BreakFinished,
                    announcement: announcement));
        }

        private static void SyncDecayTimer()
        {
            if (_decayTimer != null)
            {
                var desiredInterval = TimeSpan.FromMinutes(Math.Max(1, State.DecayIntervalMinutes));
                if (_decayTimer.Interval != desiredInterval)
                {
                    _decayTimer.Interval = desiredInterval;
                }

                if (State.Enabled && !_decayTimer.IsEnabled)
                {
                    _decayTimer.Start();
                }
                else if (!State.Enabled && _decayTimer.IsEnabled)
                {
                    _decayTimer.Stop();
                }
            }

            if (_focusTimer != null)
            {
                var shouldRunFocus = State.Enabled &&
                                     (FocusMachine.Phase == FocusPhase.Focusing ||
                                      FocusMachine.Phase == FocusPhase.Overtime ||
                                      FocusMachine.Phase == FocusPhase.Break);
                if (shouldRunFocus && !_focusTimer.IsEnabled)
                {
                    _focusTimer.Start();
                }
                else if (!shouldRunFocus && _focusTimer.IsEnabled)
                {
                    _focusTimer.Stop();
                }
            }
        }

        private static List<string> EvaluateProgression(PetState s, ref bool leveledUp)
        {
            var messages = new List<string>();
            var quests = s.TryClaimCompletedQuests(Clock.Now);
            if (quests.Count > 0)
            {
                if (quests.LeveledUp) leveledUp = true;
                messages.Add($"{string.Join(" & ", quests.Titles)} (+{quests.BonusCoins} 🪙, +{quests.BonusXp} XP)");
            }

            var unlocked = PetAchievementCatalog.EvaluateAndUnlock(s, Clock.Now);
            for (var i = 0; i < unlocked.Count; i++)
            {
                var a = unlocked[i];
                messages.Add($"🏆 {a.Emoji} {a.Title} (+{a.CoinReward} 🪙)");
            }

            return messages;
        }

        private static void NotifyAnnouncements(List<string> announcements)
        {
            if (announcements.Count == 0) return;

            DesktopSoundService.PlayCoin();
            for (var i = 0; i < announcements.Count; i++)
            {
                MilestoneAnnounced?.Invoke(null, announcements[i]);
            }
        }

        private static void ScheduleSave()
        {
            if (_saveTimer == null)
            {
                SaveStateInternal();
                return;
            }

            _saveTimer.Stop();
            _saveTimer.Start();
        }

        private static void SaveStateInternal()
        {
            // Suppress external FileSystemWatcher reloads caused by our own atomic save.
            _suppressReloadUntilUtc = DateTime.UtcNow.AddMilliseconds(1500);
            PetStateService.Save(State, Clock);
            _lastKnownSavedUtc = State.LastSavedUtc ?? string.Empty;
            _suppressReloadUntilUtc = DateTime.UtcNow.AddMilliseconds(1500);
        }

        private static void HookSystemEvents()
        {
            if (_systemEventsHooked) return;
            try
            {
                SystemEvents.SessionSwitch += OnSystemSessionSwitch;
                SystemEvents.PowerModeChanged += OnSystemPowerModeChanged;
                _systemEventsHooked = true;
            }
            catch
            {
                // Non-fatal if OS session events cannot be registered.
            }
        }

        private static void UnhookSystemEvents()
        {
            if (!_systemEventsHooked) return;
            _systemEventsHooked = false;
            try
            {
                SystemEvents.SessionSwitch -= OnSystemSessionSwitch;
                SystemEvents.PowerModeChanged -= OnSystemPowerModeChanged;
            }
            catch
            {
                // Ignore cleanup errors on shutdown.
            }
        }

        private static void OnSystemSessionSwitch(object? sender, SessionSwitchEventArgs e)
        {
            if (e.Reason == SessionSwitchReason.SessionLock ||
                e.Reason == SessionSwitchReason.ConsoleDisconnect ||
                e.Reason == SessionSwitchReason.RemoteDisconnect)
            {
                RequestAutoPauseForLock();
            }
        }

        private static void OnSystemPowerModeChanged(object? sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode == PowerModes.Suspend)
            {
                RequestAutoPauseForLock();
            }
        }

        private static void RequestAutoPauseForLock()
        {
            var dispatcher = _dispatcher;
            if (dispatcher == null || dispatcher.HasShutdownStarted || dispatcher.HasShutdownFinished)
            {
                return;
            }

            try
            {
                dispatcher.BeginInvoke(new Action(() =>
                {
                    if (_initialized &&
                        State.Enabled &&
                        State.AutoPauseOnLock &&
                        FocusPhase == FocusPhase.Focusing)
                    {
                        PauseFocus(dueToSystemLock: true);
                    }
                }));
            }
            catch
            {
                // Ignore if dispatcher is already shutting down.
            }
        }

        private static void StartFileWatcher()
        {
            try
            {
                Directory.CreateDirectory(StateDirectory);
                var watcher = new FileSystemWatcher(StateDirectory)
                {
                    Filter = "*.json",
                    NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.CreationTime | NotifyFilters.Size,
                    IncludeSubdirectories = false,
                };
                watcher.Changed += OnWatchedFileChanged;
                watcher.Created += OnWatchedFileChanged;
                watcher.Renamed += OnWatchedFileRenamed;
                watcher.EnableRaisingEvents = true;
                _watcher = watcher;
            }
            catch
            {
                // Non-fatal if filesystem watcher cannot be created.
            }
        }

        private static void StopFileWatcher()
        {
            var watcher = _watcher;
            _watcher = null;
            if (watcher == null) return;

            try
            {
                watcher.EnableRaisingEvents = false;
                watcher.Changed -= OnWatchedFileChanged;
                watcher.Created -= OnWatchedFileChanged;
                watcher.Renamed -= OnWatchedFileRenamed;
                watcher.Dispose();
            }
            catch
            {
                // Ignore watcher disposal errors.
            }
        }

        private static void OnWatchedFileChanged(object? sender, FileSystemEventArgs e)
        {
            if (string.Equals(e.Name, StateFileName, StringComparison.OrdinalIgnoreCase))
            {
                ScheduleExternalReload();
            }
            else if (string.Equals(e.Name, LiveFocusSyncStorage.FileName, StringComparison.OrdinalIgnoreCase))
            {
                ScheduleExternalLiveReload();
            }
        }

        private static void OnWatchedFileRenamed(object? sender, RenamedEventArgs e)
        {
            if (string.Equals(e.Name, StateFileName, StringComparison.OrdinalIgnoreCase))
            {
                ScheduleExternalReload();
            }
            else if (string.Equals(e.Name, LiveFocusSyncStorage.FileName, StringComparison.OrdinalIgnoreCase))
            {
                ScheduleExternalLiveReload();
            }
        }

        private static void PublishLiveFocusState()
        {
            var record = FocusMachine.ExportLiveRecord(Clock.UtcNow, CurrentPid);
            _lastKnownLiveUpdatedUtc = record.UpdatedUtc;
            _suppressLiveReloadUntilUtc = DateTime.UtcNow.AddMilliseconds(900);
            LiveFocusSyncStorage.Write(record);
        }

        private static void ScheduleExternalLiveReload()
        {
            if (!_initialized || DateTime.UtcNow < _suppressLiveReloadUntilUtc)
            {
                return;
            }

            var dispatcher = _dispatcher;
            if (dispatcher == null || dispatcher.HasShutdownStarted || dispatcher.HasShutdownFinished)
            {
                return;
            }

            try
            {
                dispatcher.BeginInvoke(new Action(() =>
                {
                    if (!_initialized || _liveReloadTimer == null || DateTime.UtcNow < _suppressLiveReloadUntilUtc)
                    {
                        return;
                    }
                    _liveReloadTimer.Stop();
                    _liveReloadTimer.Start();
                }));
            }
            catch
            {
                // Ignore if dispatcher is closing.
            }
        }

        private static void OnLiveReloadTimerTick(object? sender, EventArgs e)
        {
            _liveReloadTimer?.Stop();
            TryImportLiveFocusFromDisk(initialLoad: false);
        }

        private static void TryImportLiveFocusFromDisk(bool initialLoad)
        {
            if (!_initialized) return;
            if (!initialLoad && DateTime.UtcNow < _suppressLiveReloadUntilUtc) return;

            var record = LiveFocusSyncStorage.Read();
            if (record == null) return;

            if (!initialLoad && record.OwnerProcessId == CurrentPid) return;
            if (!string.IsNullOrEmpty(record.UpdatedUtc) &&
                string.Equals(record.UpdatedUtc, _lastKnownLiveUpdatedUtc, StringComparison.Ordinal))
            {
                return;
            }

            if (FocusMachine.ImportLiveRecord(record, Clock.UtcNow, State.SoftOvertimeEnabled))
            {
                _lastKnownLiveUpdatedUtc = record.UpdatedUtc ?? string.Empty;
                var shouldRun = State.Enabled &&
                                (FocusMachine.Phase == FocusPhase.Focusing ||
                                 FocusMachine.Phase == FocusPhase.Overtime ||
                                 FocusMachine.Phase == FocusPhase.Break);
                if (shouldRun) _focusTimer?.Start();
                else _focusTimer?.Stop();
                FocusStateChanged?.Invoke(null, new DesktopFocusEventArgs(FocusSnapshot));
            }
        }

        private static void ScheduleExternalReload()
        {
            if (!_initialized || DateTime.UtcNow < _suppressReloadUntilUtc)
            {
                return;
            }

            var dispatcher = _dispatcher;
            if (dispatcher == null || dispatcher.HasShutdownStarted || dispatcher.HasShutdownFinished)
            {
                return;
            }

            try
            {
                dispatcher.BeginInvoke(new Action(() =>
                {
                    if (!_initialized || _reloadTimer == null || DateTime.UtcNow < _suppressReloadUntilUtc)
                    {
                        return;
                    }

                    // If we have a pending local unsaved write, do not overwrite local edits mid-debounce.
                    if (_saveTimer != null && _saveTimer.IsEnabled)
                    {
                        return;
                    }

                    _reloadTimer.Stop();
                    _reloadTimer.Start();
                }));
            }
            catch
            {
                // Ignore if dispatcher is closing.
            }
        }

        private static void OnReloadTimerTick(object? sender, EventArgs e)
        {
            _reloadTimer?.Stop();
            if (!_initialized || DateTime.UtcNow < _suppressReloadUntilUtc)
            {
                return;
            }

            if (_saveTimer != null && _saveTimer.IsEnabled)
            {
                return;
            }

            var stateFilePath = Path.Combine(StateDirectory, StateFileName);
            if (!File.Exists(stateFilePath))
            {
                return;
            }

            var reloaded = PetStateService.ImportFromFile(stateFilePath, Clock);
            if (reloaded == null)
            {
                return;
            }

            // Guard against reloading our own save.
            var incomingStamp = reloaded.LastSavedUtc ?? string.Empty;
            if (!string.IsNullOrEmpty(incomingStamp) &&
                string.Equals(incomingStamp, _lastKnownSavedUtc, StringComparison.Ordinal))
            {
                return;
            }

            _lastKnownSavedUtc = incomingStamp;
            State = reloaded;
            State.EnsureDailyQuestsFresh(Clock.Now);
            SyncDecayTimer();
            Changed?.Invoke(null, EventArgs.Empty);
            FocusStateChanged?.Invoke(null, new DesktopFocusEventArgs(FocusSnapshot));
        }

        public static void ApplyDeskPreset(DeskPresetMode mode)
        {
            Mutate(s =>
            {
                switch (mode)
                {
                    case DeskPresetMode.DeepWork:
                        s.Enabled = true;
                        s.FocusShieldEnabled = true;
                        s.DesktopClickThrough = true;
                        s.LowPowerMode = false;
                        s.DesktopCozyEventsEnabled = false;
                        s.DesktopTrampolineEnabled = false;
                        s.DesktopCardboardBoxEnabled = false;
                        if (s.DesktopAmbienceMode == (int)FocusAmbienceMode.Off)
                        {
                            s.DesktopAmbienceMode = (int)FocusAmbienceMode.BrownNoise;
                        }
                        break;

                    case DeskPresetMode.Playtime:
                        s.Enabled = true;
                        s.FocusShieldEnabled = false;
                        s.DesktopClickThrough = false;
                        s.LowPowerMode = false;
                        s.PartySize = PetState.MaxPartySize;
                        s.DesktopTrampolineEnabled = true;
                        s.DesktopCardboardBoxEnabled = true;
                        s.DesktopCozyEventsEnabled = true;
                        s.DesktopWallClimbEnabled = true;
                        break;

                    case DeskPresetMode.UltraLight:
                        s.Enabled = true;
                        s.FocusShieldEnabled = false;
                        s.LowPowerMode = true;
                        s.PartySize = 1;
                        s.DesktopCozyEventsEnabled = false;
                        s.DesktopTrampolineEnabled = false;
                        s.DesktopCardboardBoxEnabled = false;
                        s.DesktopWallClimbEnabled = false;
                        s.DesktopWeatherMode = (int)DesktopWeatherMode.Off;
                        s.DesktopAmbienceMode = (int)FocusAmbienceMode.Off;
                        s.DesktopSecondaryAmbienceMode = (int)FocusAmbienceMode.Off;
                        break;
                }
            });
        }

        public static bool RecordBubblePop()
        {
            var leveled = false;
            System.Collections.Generic.List<PetAchievement>? unlocked = null;
            Mutate(s =>
            {
                s.TotalBubblesPopped++;
                s.Coins += V41FeaturesLogic.BubblePopRewardCoins;
                s.Happiness = Math.Min(100, s.Happiness + 1);
                leveled = s.AddXp(V41FeaturesLogic.BubblePopRewardXp);
                unlocked = PetAchievementCatalog.EvaluateAndUnlock(s, Clock.Now);
            });
            if (unlocked != null)
            {
                for (var i = 0; i < unlocked.Count; i++)
                {
                    MilestoneAnnounced?.Invoke(null, $"🏆 Achievement: {unlocked[i].Emoji} {unlocked[i].Title} (+{unlocked[i].CoinReward} 🪙)");
                }
            }
            return leveled;
        }

        public static void ClearAllReminders()
        {
            Mutate(s => s.PetReminders = null);
        }

        public static PetReminderEntry AddReminder(int delayMinutes, string message)
        {
            var entry = V41FeaturesLogic.CreateReminder(Clock.UtcNow, delayMinutes, message);
            Mutate(s =>
            {
                s.PetReminders ??= new System.Collections.Generic.List<PetReminderEntry>();
                s.PetReminders.Add(entry);
                if (s.PetReminders.Count > V41FeaturesLogic.MaxReminders)
                {
                    s.PetReminders.RemoveAt(0);
                }
            });
            return entry;
        }

        public static void RemoveReminder(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return;
            Mutate(s =>
            {
                if (s.PetReminders == null) return;
                s.PetReminders.RemoveAll(r => r != null && string.Equals(r.Id, id, StringComparison.Ordinal));
            });
        }

        public static System.Collections.Generic.List<PetReminderEntry> PopDueReminders()
        {
            var due = V41FeaturesLogic.CollectDueReminders(State.PetReminders, Clock.UtcNow);
            if (due.Count == 0) return due;

            Mutate(s =>
            {
                if (s.PetReminders == null) return;
                for (var i = 0; i < due.Count; i++)
                {
                    var match = s.PetReminders.Find(r => r != null && r.Id == due[i].Id);
                    if (match != null) match.Fired = true;
                }
                s.PetReminders.RemoveAll(r => r != null && r.Fired);
            });
            return due;
        }
    }
}
