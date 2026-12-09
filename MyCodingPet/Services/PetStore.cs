using System;
using System.Collections.Generic;
using System.Windows.Threading;

namespace MyCodingPet.Services
{
    /// <summary>
    /// Single package-level in-memory store for PetState with debounced atomic disk persistence,
    /// XP anti-farm guard, coin/quest/achievement progression, VCS/Test tracking, and centralized stat decay.
    /// Accessed and mutated on the UI thread.
    /// </summary>
    internal static class PetStore
    {
        private static readonly IClock Clock = new SystemClock();
        private static DispatcherTimer? _saveTimer;
        private static DispatcherTimer? _decayTimer;
        private static bool _initialized;
        private static DateTime _lastVcsRewardUtc = DateTime.MinValue;
        private static VcsEventKind _lastVcsRewardKind = VcsEventKind.None;

        public static PetState State { get; private set; } = new PetState();
        public static XpRewardGuard XpGuard { get; } = new XpRewardGuard();
        public static bool IsPomodoroActive { get; set; }
        public static bool IsQuietFocus => State.FocusShieldEnabled || (IsPomodoroActive && State.MuteDuringPomodoro);

        public static event EventHandler? Changed;
        public static event EventHandler<string>? MilestoneAnnounced;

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

        public static bool RecordPomodoroCompleted()
        {
            var leveled = false;
            var announcements = new List<string>();
            Mutate(s =>
            {
                s.TouchDailyStreak(Clock.Now);
                s.EnsureDailyQuestsFresh(Clock.Now);
                s.TotalPomodorosCompleted++;
                s.DailyPomodorosProgress++;
                s.Happiness += 10;
                s.Coins += 20;
                s.RecordDailyActivity(Clock.Now, 5);
                leveled = s.AddXp(20);
                announcements.AddRange(EvaluateProgression(s, ref leveled));
            });
            NotifyAnnouncements(announcements);
            return leveled;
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
