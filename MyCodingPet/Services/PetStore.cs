using System;
using System.Collections.Generic;
using System.Windows.Threading;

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
    /// XP anti-farm guard, coin/quest/achievement progression, package-level Focus timer, VCS/Test tracking, and centralized stat decay.
    /// Accessed and mutated on the UI thread.
    /// </summary>
    internal static class PetStore
    {
        private static readonly IClock Clock = new SystemClock();
        private static readonly FocusSessionStateMachine FocusMachine = new FocusSessionStateMachine();
        private static DispatcherTimer? _saveTimer;
        private static DispatcherTimer? _decayTimer;
        private static DispatcherTimer? _focusTimer;
        private static bool _initialized;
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

        public static void Initialize()
        {
            if (_initialized) return;
            _initialized = true;

            State = PetStateService.Load(Clock);
            State.EnsureDailyQuestsFresh(Clock.Now);

            _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            _saveTimer.Tick += (_, _) =>
            {
                _saveTimer.Stop();
                PetStateService.Save(State, Clock);
            };

            _decayTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(Math.Max(1, State.DecayIntervalMinutes)) };
            _decayTimer.Tick += (_, _) =>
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
            };

            _focusTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _focusTimer.Tick += OnFocusTimerTick;

            SyncDecayTimer();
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
                RecordAdditionalFocusMinutes(credited);
            }

            _focusTimer?.Start();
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
                RecordAdditionalFocusMinutes(credited);
            }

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
                s.Happiness += 10;
                s.Coins += 20;
                s.RecordDailyActivity(Clock.Now, 5);
                leveled = s.AddXp(20);
                announcements.AddRange(EvaluateProgression(s, ref leveled));
            });
            NotifyAnnouncements(announcements);
            return leveled;
        }

        public static void RecordAdditionalFocusMinutes(int minutes)
        {
            if (minutes <= 0) return;
            var leveled = false;
            var announcements = new List<string>();
            Mutate(s =>
            {
                s.EnsureDailyQuestsFresh(Clock.Now);
                s.DailyFocusMinutes += minutes;
                s.TotalFocusMinutes += minutes;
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
                PetStateService.Save(State, Clock);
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
                PetStateService.Save(State, Clock);
            }
        }
    }
}
