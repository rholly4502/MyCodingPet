using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Windows.Threading;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Threading;

namespace MyCodingPet.Services
{
    internal sealed class FocusEventArgs : EventArgs
    {
        public FocusEventArgs(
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
    /// Single package-level in-memory store for PetState with debounced atomic disk persistence,
    /// live two-way FileSystemWatcher sync with MyCodingPet.Desktop, XP anti-farm guard,
    /// coin/quest/achievement progression, package-level Focus timer, VCS/Test tracking, and centralized stat decay.
    /// Accessed and mutated on the UI thread.
    /// </summary>
    internal static class PetStore
    {
        private static readonly string StateDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "MyCodingPet");

        private const string StateFileName = "pet-state.json";
        private static readonly int CurrentPid = System.Diagnostics.Process.GetCurrentProcess().Id;

        private static readonly IClock Clock = new SystemClock();
        private static readonly FocusSessionStateMachine FocusMachine = new FocusSessionStateMachine();
        private static Dispatcher? _dispatcher;
        private static JoinableTaskFactory? _joinableTaskFactory;
        private static CancellationToken _disposalToken;
        private static DispatcherTimer? _saveTimer;
        private static DispatcherTimer? _decayTimer;
        private static DispatcherTimer? _focusTimer;
        private static DispatcherTimer? _reloadTimer;
        private static DispatcherTimer? _liveReloadTimer;
        private static FileSystemWatcher? _watcher;
        private static bool _initialized;
        private static DateTime _suppressReloadUntilUtc = DateTime.MinValue;
        private static DateTime _suppressLiveReloadUntilUtc = DateTime.MinValue;
        private static string _lastKnownSavedUtc = string.Empty;
        private static string _lastKnownLiveUpdatedUtc = string.Empty;
        private static DateTime _lastVcsRewardUtc = DateTime.MinValue;
        private static VcsEventKind _lastVcsRewardKind = VcsEventKind.None;

        public static PetState State { get; private set; } = new PetState();
        public static XpRewardGuard XpGuard { get; } = new XpRewardGuard();
        public static FocusPhase FocusPhase => FocusMachine.Phase;
        public static FocusSessionSnapshot FocusSnapshot => FocusMachine.GetSnapshot(State.PomodoroWorkMinutes, State.PomodoroBreakMinutes);
        public static bool IsPomodoroActive => FocusMachine.Phase == FocusPhase.Focusing;
        public static bool IsFocusBreakActive => FocusMachine.Phase == FocusPhase.Break;
        public static bool IsQuietFocus => State.FocusShieldEnabled || (IsPomodoroActive && State.MuteDuringPomodoro);

        public static event EventHandler? Changed;
        public static event EventHandler<string>? MilestoneAnnounced;
        public static event EventHandler<FocusEventArgs>? FocusStateChanged;

        public static void AttachJoinableTaskFactory(JoinableTaskFactory joinableTaskFactory, CancellationToken disposalToken)
        {
            _joinableTaskFactory = joinableTaskFactory;
            _disposalToken = disposalToken;
        }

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

            StartFileWatcher();
            SyncDecayTimer();
            TryImportLiveFocusFromDisk(initialLoad: true);
        }

        public static void Shutdown()
        {
            if (!_initialized) return;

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
            _joinableTaskFactory = null;
            _disposalToken = default;
        }

        private static void OnSaveTimerTick(object sender, EventArgs e)
        {
            _saveTimer?.Stop();
            SaveStateInternal();
        }

        private static void OnDecayTimerTick(object sender, EventArgs e)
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

        public static void Mutate(Action<PetState> change)
        {
            if (!_initialized) Initialize();

            change(State);
            State.ClampStats();
            SyncDecayTimer();
            ScheduleSave();
            Changed?.Invoke(null, EventArgs.Empty);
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

        private static void SyncDecayTimer()
        {
            if (_decayTimer == null) return;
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

        private static void OnFocusTimerTick(object sender, EventArgs e)
        {
            if (!State.Enabled || !FocusSnapshot.IsActive || FocusMachine.Phase == FocusPhase.Paused)
            {
                _focusTimer?.Stop();
                return;
            }

            var tick = FocusMachine.Tick(State.SoftOvertimeEnabled);
            if (!tick.StateChanged)
            {
                return;
            }

            var leveledUp = false;
            var announcement = string.Empty;

            if (tick.SessionCompleted || tick.EnteredBreak || tick.EnteredOvertime || tick.BreakFinished)
            {
                PublishLiveFocusState();
            }

            if (tick.SessionCompleted)
            {
                leveledUp = RecordPomodoroCompleted(tick.CompletedWorkMinutes);
                PetSoundService.PlayPomodoroDone();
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
                PetSoundService.PlayBreakReady();
                announcement = $"☕ Istirahat {FocusMachine.ActiveBreakMinutes} menit selesai! Klik 🍅 Mulai Fokus kalau siap sesi baru.";
            }

            FocusStateChanged?.Invoke(
                null,
                new FocusEventArgs(
                    FocusSnapshot,
                    sessionCompleted: tick.SessionCompleted,
                    leveledUp: leveledUp,
                    enteredOvertime: tick.EnteredOvertime,
                    enteredBreak: tick.EnteredBreak,
                    breakFinished: tick.BreakFinished,
                    announcement: announcement));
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
            _focusTimer?.Start();
            PublishLiveFocusState();
            PetSoundService.PlayFocusStart();

            var label = string.IsNullOrEmpty(snap.Intention) ? string.Empty : $" · \"{snap.Intention}\"";
            FocusStateChanged?.Invoke(
                null,
                new FocusEventArgs(
                    snap,
                    announcement: $"🍅 Fokus {snap.ActiveWorkMinutes}m dimulai{label}! Aku temani dengan tenang di sampingmu."));
            return true;
        }

        public static bool PauseFocus(bool dueToSystemLock = false)
        {
            if (!_initialized) Initialize();
            if (!FocusMachine.Pause()) return false;

            _focusTimer?.Stop();
            PublishLiveFocusState();
            var msg = dueToSystemLock
                ? "⏸ Fokus otomatis dijeda saat layar terkunci. Klik ▶ Lanjut saat siap!"
                : "⏸ Sesi fokus dijeda. Tidak ada penalti — lanjutkan kapan saja!";
            FocusStateChanged?.Invoke(null, new FocusEventArgs(FocusSnapshot, announcement: msg));
            return true;
        }

        public static bool ResumeFocus()
        {
            if (!_initialized) Initialize();
            if (!State.Enabled || !FocusMachine.Resume()) return false;

            _focusTimer?.Start();
            PublishLiveFocusState();
            PetSoundService.PlayFocusStart();
            FocusStateChanged?.Invoke(
                null,
                new FocusEventArgs(FocusSnapshot, announcement: "▶ Sesi fokus dilanjutkan! Tetap santai & fokus 🍅"));
            return true;
        }

        public static bool ExtendFocusMinutes(int extraMinutes = 5)
        {
            if (!_initialized) Initialize();
            if (!FocusMachine.ExtendFocusMinutes(extraMinutes)) return false;

            PublishLiveFocusState();
            FocusStateChanged?.Invoke(
                null,
                new FocusEventArgs(FocusSnapshot, announcement: $"⏱ Ditambah +{extraMinutes} menit untuk menjaga flow!"));
            return true;
        }

        public static bool StartBreak()
        {
            if (!_initialized) Initialize();
            if (!State.Enabled) return false;

            var stopRes = FocusMachine.StartBreak(State.PomodoroBreakMinutes);
            var credited = stopRes.OvertimeMinutes + stopRes.PartialFocusMinutes;
            if (credited > 0)
            {
                RecordAdditionalFocusMinutes(credited, logPartial: stopRes.PartialFocusMinutes > 0);
            }

            _focusTimer?.Start();
            PublishLiveFocusState();
            PetSoundService.PlayBreakReady();
            var extra = credited > 0 ? $" (+{credited}m dicatat)" : string.Empty;
            FocusStateChanged?.Invoke(
                null,
                new FocusEventArgs(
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
                new FocusEventArgs(FocusSnapshot, breakFinished: true, announcement: "⏭ Break dilewati — siap untuk sesi fokus berikutnya!"));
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
            FocusStateChanged?.Invoke(null, new FocusEventArgs(FocusSnapshot, announcement: msg));
            return true;
        }

        public static void SetPomodoroPreset(int workMinutes, int breakMinutes)
        {
            Mutate(s =>
            {
                s.PomodoroWorkMinutes = workMinutes;
                s.PomodoroBreakMinutes = breakMinutes;
            });
            FocusStateChanged?.Invoke(null, new FocusEventArgs(FocusSnapshot));
        }

        public static bool AddXp(int amount)
        {
            var leveledUp = false;
            Mutate(s => leveledUp = s.AddXp(amount));
            return leveledUp;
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
                var mins = Math.Max(1, completedMinutes ?? s.PomodoroWorkMinutes);
                s.TotalPomodorosCompleted++;
                s.DailyPomodorosProgress++;
                s.DailyFocusMinutes += mins;
                s.TotalFocusMinutes += mins;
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

        public static void RecordAdditionalFocusMinutes(int minutes, bool logPartial = false)
        {
            if (minutes <= 0) return;
            var leveled = false;
            var announcements = new List<string>();
            Mutate(s =>
            {
                s.EnsureDailyQuestsFresh(Clock.Now);
                s.DailyFocusMinutes += minutes;
                s.TotalFocusMinutes += minutes;
                if (logPartial)
                {
                    s.RecordFocusSessionLog(Clock.Now, minutes, FocusMachine.Intention, completedFull: false);
                }
                s.RecordDailyActivity(Clock.Now, Math.Min(3, Math.Max(1, minutes / 5)));
                announcements.AddRange(EvaluateProgression(s, ref leveled));
            });
            NotifyAnnouncements(announcements);
        }

        public static bool ApplyActivity(IdeActivityKind kind, string detail = "")
        {
            if (!_initialized) Initialize();
            if (!State.Enabled || kind == IdeActivityKind.BuildStarted)
            {
                return false;
            }

            if (kind == IdeActivityKind.DocumentSaved && !XpGuard.CanRewardSave(detail, Clock.UtcNow))
            {
                return false;
            }

            if ((kind == IdeActivityKind.BuildSucceeded || kind == IdeActivityKind.BuildFailed) &&
                !XpGuard.CanRewardBuildCompletion())
            {
                return false;
            }

            var leveledUp = false;
            var announcements = new List<string>();
            Mutate(s =>
            {
                s.TouchDailyStreak(Clock.Now);
                s.EnsureDailyQuestsFresh(Clock.Now);
                switch (kind)
                {
                    case IdeActivityKind.DocumentSaved:
                        s.TotalSaves++;
                        s.DailySavesProgress++;
                        s.Happiness += 3;
                        s.Coins += 5;
                        s.RecordDailyActivity(Clock.Now, 1);
                        leveledUp = s.AddXp(s.SaveXpValue);
                        break;

                    case IdeActivityKind.BuildSucceeded:
                        s.TotalBuildsSucceeded++;
                        s.DailyBuildsProgress++;
                        s.ConsecutiveBuildFails = 0;
                        s.ConsecutiveBuildSuccesses++;
                        s.Happiness += 10;
                        s.Coins += 15;
                        s.RecordDailyActivity(Clock.Now, 3);
                        leveledUp = s.AddXp(s.BuildXpValue);
                        break;

                    case IdeActivityKind.BuildFailed:
                        s.TotalBuildsFailed++;
                        s.ConsecutiveBuildFails++;
                        s.ConsecutiveBuildSuccesses = 0;
                        s.Happiness -= 4;
                        break;
                }

                announcements.AddRange(EvaluateProgression(s, ref leveledUp));
            });

            NotifyAnnouncements(announcements);
            return leveledUp;
        }

        public static bool TryApplyVcsActivity(VcsEventKind kind, out bool leveledUp)
        {
            leveledUp = false;
            if (!_initialized) Initialize();
            if (!State.Enabled || kind == VcsEventKind.None)
            {
                return false;
            }

            var nowUtc = Clock.UtcNow;
            if (kind == _lastVcsRewardKind && (nowUtc - _lastVcsRewardUtc).TotalSeconds < 4.0)
            {
                return false;
            }
            _lastVcsRewardKind = kind;
            _lastVcsRewardUtc = nowUtc;

            if (kind == VcsEventKind.PushFailed)
            {
                Mutate(s => s.Happiness -= 3);
                return true;
            }

            var leveled = false;
            var announcements = new List<string>();
            Mutate(s =>
            {
                s.TouchDailyStreak(Clock.Now);
                s.EnsureDailyQuestsFresh(Clock.Now);
                s.RecordDailyActivity(Clock.Now, 4);

                switch (kind)
                {
                    case VcsEventKind.TfsCheckIn:
                        s.TotalCommits++;
                        s.TotalPushes++;
                        s.Happiness += 8;
                        s.Coins += 15;
                        leveled = s.AddXp(20);
                        break;

                    case VcsEventKind.GitCommit:
                        s.TotalCommits++;
                        s.Happiness += 6;
                        s.Coins += 10;
                        leveled = s.AddXp(15);
                        break;

                    case VcsEventKind.GitPush:
                        s.TotalPushes++;
                        s.Happiness += 8;
                        s.Coins += 12;
                        leveled = s.AddXp(15);
                        break;
                }

                announcements.AddRange(EvaluateProgression(s, ref leveled));
            });

            leveledUp = leveled;
            NotifyAnnouncements(announcements);
            return true;
        }

        public static bool ApplyTestRunResult(int passed, int failed)
        {
            if (!_initialized) Initialize();
            if (!State.Enabled) return false;

            if (failed > 0)
            {
                Mutate(s => s.Happiness -= 2);
                return false;
            }

            if (passed <= 0)
            {
                return false;
            }

            var leveledUp = false;
            var announcements = new List<string>();
            Mutate(s =>
            {
                s.TouchDailyStreak(Clock.Now);
                s.EnsureDailyQuestsFresh(Clock.Now);
                s.TotalTestsPassedRuns++;
                s.Happiness += 8;
                s.Coins += 15;
                s.RecordDailyActivity(Clock.Now, 3);
                leveledUp = s.AddXp(20);
                announcements.AddRange(EvaluateProgression(s, ref leveledUp));
            });

            NotifyAnnouncements(announcements);
            return leveledUp;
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

            PetSoundService.PlayCoin();
            for (var i = 0; i < announcements.Count; i++)
            {
                MilestoneAnnounced?.Invoke(null, announcements[i]);
            }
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
            return true;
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

        public static void SaveNow()
        {
            _saveTimer?.Stop();
            if (_initialized)
            {
                SaveStateInternal();
            }
        }

        private static void SaveStateInternal()
        {
            // Suppress external FileSystemWatcher reloads caused by our own atomic save.
            _suppressReloadUntilUtc = DateTime.UtcNow.AddMilliseconds(1500);
            PetStateService.Save(State, Clock);
            _lastKnownSavedUtc = State.LastSavedUtc ?? string.Empty;
            _suppressReloadUntilUtc = DateTime.UtcNow.AddMilliseconds(1500);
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

        private static void OnWatchedFileChanged(object sender, FileSystemEventArgs e)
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

        private static void OnWatchedFileRenamed(object sender, RenamedEventArgs e)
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

            var jtf = _joinableTaskFactory;
            if (jtf == null || _disposalToken.IsCancellationRequested)
            {
                return;
            }

            var token = _disposalToken;
            try
            {
                jtf.RunAsync(async () =>
                {
                    await jtf.SwitchToMainThreadAsync(token);
                    if (!_initialized || token.IsCancellationRequested || _liveReloadTimer == null || DateTime.UtcNow < _suppressLiveReloadUntilUtc)
                    {
                        return;
                    }
                    _liveReloadTimer.Stop();
                    _liveReloadTimer.Start();
                }).Task.FileAndForget("MyCodingPet/ExternalLiveFocusReload");
            }
            catch
            {
                // Ignore if package is shutting down.
            }
        }

        private static void OnLiveReloadTimerTick(object sender, EventArgs e)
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
                FocusStateChanged?.Invoke(null, new FocusEventArgs(FocusSnapshot));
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

            var jtf = _joinableTaskFactory;
            if (jtf == null || _disposalToken.IsCancellationRequested)
            {
                return;
            }

            var token = _disposalToken;
            try
            {
                jtf.RunAsync(async () =>
                {
                    await jtf.SwitchToMainThreadAsync(token);
                    if (!_initialized || token.IsCancellationRequested || _reloadTimer == null || DateTime.UtcNow < _suppressReloadUntilUtc)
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
                }).Task.FileAndForget("MyCodingPet/ExternalStateReload");
            }
            catch
            {
                // Ignore if dispatcher or VS shell is closing.
            }
        }

        private static void OnReloadTimerTick(object sender, EventArgs e)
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
            FocusStateChanged?.Invoke(null, new FocusEventArgs(FocusSnapshot));
        }
    }
}
