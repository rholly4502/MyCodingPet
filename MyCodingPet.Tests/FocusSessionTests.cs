using System;
using System.IO;
using MyCodingPet.Services;
using Xunit;

namespace MyCodingPet.Tests
{
    public sealed class FocusSessionTests
    {
        [Fact]
        public void StateMachine_StartPauseResumeExtendAndSoftOvertime_WorkCorrectly()
        {
            var machine = new FocusSessionStateMachine();
            Assert.Equal(FocusPhase.Idle, machine.Phase);

            var snap = machine.StartFocus(workMinutes: 5, breakMinutes: 2, intention: "  Fix TFS check-in  ");
            Assert.Equal(FocusPhase.Focusing, snap.Phase);
            Assert.Equal(300, snap.TotalSeconds);
            Assert.Equal("Fix TFS check-in", snap.Intention);
            Assert.Equal("05:00", snap.FormattedClock);

            Assert.True(machine.Pause());
            Assert.Equal(FocusPhase.Paused, machine.Phase);

            // Tick while paused does nothing
            var pausedTick = machine.Tick(softOvertimeEnabled: true);
            Assert.False(pausedTick.StateChanged);

            Assert.True(machine.Resume());
            Assert.Equal(FocusPhase.Focusing, machine.Phase);

            // Extend +5m locks active work duration to 10m
            Assert.True(machine.ExtendFocusMinutes(5));
            Assert.Equal(10, machine.ActiveWorkMinutes);
            Assert.Equal(600, machine.RemainingSeconds);

            // Run 599 ticks -> still Focusing with 1s left
            for (var i = 0; i < 599; i++)
            {
                var t = machine.Tick(softOvertimeEnabled: true);
                Assert.False(t.SessionCompleted);
            }
            Assert.Equal(FocusPhase.Focusing, machine.Phase);
            Assert.Equal(1, machine.RemainingSeconds);

            // Final tick completes session and enters Overtime
            var done = machine.Tick(softOvertimeEnabled: true);
            Assert.True(done.SessionCompleted);
            Assert.Equal(10, done.CompletedWorkMinutes);
            Assert.True(done.EnteredOvertime);
            Assert.Equal(FocusPhase.Overtime, machine.Phase);

            // 125 seconds of overtime -> +02:05 -> StartBreak credits 2 overtime minutes
            for (var i = 0; i < 125; i++)
            {
                machine.Tick(softOvertimeEnabled: true);
            }
            Assert.Equal("+02:05", machine.GetSnapshot().FormattedClock);

            var breakStart = machine.StartBreak(3);
            Assert.Equal(FocusPhase.Overtime, breakStart.PreviousPhase);
            Assert.Equal(2, breakStart.OvertimeMinutes);
            Assert.Equal(FocusPhase.Break, machine.Phase);
            Assert.Equal(180, machine.RemainingSeconds);

            Assert.True(machine.SkipBreak());
            Assert.Equal(FocusPhase.Idle, machine.Phase);
        }

        [Fact]
        public void StateMachine_AutoBreakWhenSoftOvertimeDisabled_CompletesBreakCleanly()
        {
            var machine = new FocusSessionStateMachine();
            machine.StartFocus(workMinutes: 5, breakMinutes: 1);

            FocusTickResult last = new FocusTickResult();
            for (var i = 0; i < 300; i++)
            {
                last = machine.Tick(softOvertimeEnabled: false);
            }

            Assert.True(last.SessionCompleted);
            Assert.True(last.EnteredBreak);
            Assert.Equal(FocusPhase.Break, machine.Phase);
            Assert.Equal(60, machine.RemainingSeconds);

            for (var i = 0; i < 60; i++)
            {
                last = machine.Tick(softOvertimeEnabled: false);
            }

            Assert.True(last.BreakFinished);
            Assert.Equal(FocusPhase.Idle, machine.Phase);
        }

        [Fact]
        public void StateMachine_StopAwardsZeroGuiltPartialCreditOnlyAtOrAboveFiveMinutes()
        {
            var machine = new FocusSessionStateMachine();
            machine.StartFocus(25, 5);

            // 4 minutes 59 seconds elapsed -> 0 partial credit
            for (var i = 0; i < 299; i++)
            {
                machine.Tick(true);
            }
            var shortStop = machine.Stop();
            Assert.Equal(0, shortStop.PartialFocusMinutes);
            Assert.Equal(FocusPhase.Idle, machine.Phase);

            // 6 minutes elapsed -> 6m partial credit
            machine.StartFocus(25, 5);
            for (var i = 0; i < 360; i++)
            {
                machine.Tick(true);
            }
            var validStop = machine.Stop();
            Assert.Equal(6, validStop.PartialFocusMinutes);
            Assert.Equal(FocusPhase.Idle, machine.Phase);
        }

        [Fact]
        public void SanitizeIntention_TrimsAndCapsAt40Chars()
        {
            var longText = "   " + new string('a', 60) + "   ";
            var clean = FocusSessionStateMachine.SanitizeIntention(longText);
            Assert.Equal(40, clean.Length);
        }

        [Fact]
        public void PetState_V4ToV5Migration_SetsSafeDefaultsAndPreservesExistingFields()
        {
            var tmp = Path.Combine(Path.GetTempPath(), $"mycodingpet-v4-{Guid.NewGuid():N}.json");
            try
            {
                // Minimal v4 payload lacking v5 fields
                File.WriteAllText(tmp, "{\"SchemaVersion\":4,\"Level\":6,\"TotalPomodorosCompleted\":4,\"TotalCommits\":9,\"PomodoroWorkMinutes\":50}");
                var state = new PetStateStorage(tmp).Load();

                Assert.Equal(PetState.CurrentSchemaVersion, state.SchemaVersion);
                Assert.Equal(6, state.Level);
                Assert.Equal(4, state.TotalPomodorosCompleted);
                Assert.Equal(9, state.TotalCommits);
                Assert.Equal(50, state.PomodoroWorkMinutes);
                Assert.True(state.SoftOvertimeEnabled);
                Assert.True(state.AutoPauseOnLock);
                Assert.True(state.ShowFocusInStatusBar);
                Assert.Equal(0, state.TotalFocusMinutes);
                Assert.Equal(0, state.FocusStreakDays);
            }
            finally
            {
                if (File.Exists(tmp)) File.Delete(tmp);
            }
        }

        [Fact]
        public void EnsureDailyQuestsFresh_ResetsDailyCountersWithoutWipingLifetimeStats()
        {
            var state = new PetState
            {
                DailyQuestDate = "2026-12-17",
                DailySavesProgress = 7,
                DailyBuildsProgress = 4,
                DailyPomodorosProgress = 2,
                DailyFocusMinutes = 50,
                TotalCommits = 12,
                TotalPushes = 8,
                PomodoroWorkMinutes = 50,
                ActiveCustomSkinId = "sample-slime",
            };
            state.RecordDailyActivity(new DateTime(2026, 12, 17), 10);

            state.EnsureDailyQuestsFresh(new DateTime(2026, 12, 18));

            Assert.Equal("2026-12-18", state.DailyQuestDate);
            Assert.Equal(0, state.DailySavesProgress);
            Assert.Equal(0, state.DailyBuildsProgress);
            Assert.Equal(0, state.DailyPomodorosProgress);
            Assert.Equal(0, state.DailyFocusMinutes);

            // Lifetime & user settings MUST remain intact!
            Assert.Equal(12, state.TotalCommits);
            Assert.Equal(8, state.TotalPushes);
            Assert.Equal(50, state.PomodoroWorkMinutes);
            Assert.Equal("sample-slime", state.ActiveCustomSkinId);
            Assert.NotNull(state.DailyActivityMap);
            Assert.Equal(10, state.DailyActivityMap!["2026-12-17"]);
        }

        [Fact]
        public void TouchFocusStreak_TracksDailyAndLongestStreakAccurately()
        {
            var state = new PetState();
            var d1 = new DateTime(2026, 12, 15, 10, 0, 0);

            state.TouchFocusStreak(d1);
            Assert.Equal(1, state.FocusStreakDays);
            Assert.Equal(1, state.LongestFocusStreakDays);

            // Second session same day does not double-increment
            state.TouchFocusStreak(d1.AddHours(3));
            Assert.Equal(1, state.FocusStreakDays);

            // Consecutive days
            state.TouchFocusStreak(d1.AddDays(1));
            state.TouchFocusStreak(d1.AddDays(2));
            Assert.Equal(3, state.FocusStreakDays);
            Assert.Equal(3, state.LongestFocusStreakDays);

            // Skipped day resets current streak but keeps longest record
            state.TouchFocusStreak(d1.AddDays(5));
            Assert.Equal(1, state.FocusStreakDays);
            Assert.Equal(3, state.LongestFocusStreakDays);
        }

        [Fact]
        public void FocusAchievements_UnlockFirstFocusHourOfFlowAndStreaks()
        {
            var state = new PetState
            {
                TotalPomodorosCompleted = 1,
                DailyFocusMinutes = 60,
                FocusStreakDays = 7,
            };

            var unlocked = PetAchievementCatalog.EvaluateAndUnlock(state, new DateTime(2026, 12, 18, 14, 0, 0));
            Assert.Contains(unlocked, a => a.Id == "first_focus");
            Assert.Contains(unlocked, a => a.Id == "focus_60min_day");
            Assert.Contains(unlocked, a => a.Id == "focus_streak_3");
            Assert.Contains(unlocked, a => a.Id == "focus_streak_7");

            // Idempotent: second evaluation unlocks nothing new
            var again = PetAchievementCatalog.EvaluateAndUnlock(state, new DateTime(2026, 12, 18, 14, 5, 0));
            Assert.Empty(again);
        }
    }
}
