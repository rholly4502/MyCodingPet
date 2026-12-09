using System;
using System.Windows.Threading;

namespace MyCodingPet.Services
{
    /// <summary>
    /// Single package-level in-memory store for PetState with debounced disk persistence
    /// and centralized stat decay. Always accessed and mutated on the UI thread.
    /// </summary>
    internal static class PetStore
    {
        private static DispatcherTimer? _saveTimer;
        private static DispatcherTimer? _decayTimer;
        private static bool _initialized;

        public static PetState State { get; private set; } = new PetState();

        public static event EventHandler? Changed;

        public static void Initialize()
        {
            if (_initialized) return;
            _initialized = true;

            State = PetStateService.Load();

            _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            _saveTimer.Tick += (_, _) =>
            {
                _saveTimer.Stop();
                PetStateService.Save(State);
            };

            _decayTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(60) };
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

        public static bool ApplyActivity(IdeActivityKind kind)
        {
            if (!_initialized) Initialize();
            if (!State.Enabled || kind == IdeActivityKind.BuildStarted)
            {
                return false;
            }

            var leveledUp = false;
            Mutate(s =>
            {
                s.TouchDailyStreak();
                switch (kind)
                {
                    case IdeActivityKind.DocumentSaved:
                        s.TotalSaves++;
                        s.Happiness += 3;
                        leveledUp = s.AddXp(10);
                        break;

                    case IdeActivityKind.BuildSucceeded:
                        s.TotalBuildsSucceeded++;
                        s.ConsecutiveBuildFails = 0;
                        s.Happiness += 10;
                        leveledUp = s.AddXp(25);
                        break;

                    case IdeActivityKind.BuildFailed:
                        s.TotalBuildsFailed++;
                        s.ConsecutiveBuildFails++;
                        s.Happiness -= 4;
                        break;
                }
            });
            return leveledUp;
        }

        private static void ScheduleSave()
        {
            if (_saveTimer == null)
            {
                PetStateService.Save(State);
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
                PetStateService.Save(State);
            }
        }
    }
}
