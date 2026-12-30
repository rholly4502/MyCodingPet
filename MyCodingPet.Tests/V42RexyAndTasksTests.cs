using System;
using System.Collections.Generic;
using MyCodingPet.Services;
using Xunit;

namespace MyCodingPet.Tests
{
    public sealed class V42RexyAndTasksTests
    {
        [Fact]
        public void RexSpecies_MetadataQuipsGliderAndQuirk_AreConfigured()
        {
            Assert.Equal(12, (int)PetSpecies.Rex);
            Assert.Equal("Rexy", PetNames.DefaultName(PetSpecies.Rex));
            Assert.Equal("🦖", PetNames.Emoji(PetSpecies.Rex));

            var companions = PetNames.DefaultCompanions(PetSpecies.Rex);
            Assert.Equal(5, companions.Length);
            Assert.DoesNotContain(PetSpecies.Rex, companions);

            Assert.Equal(PetGlider.MiniJetpack, PetGliderCatalog.ResolveEffectiveGlider(PetGlider.Auto, PetSpecies.Rex));
            Assert.Equal(PetQuirkKind.RexVisorOverdrive, V41FeaturesLogic.GetSignatureQuirk(PetSpecies.Rex, isNight: false, isZooming: false));
            Assert.True(V41FeaturesLogic.SupportsNightGlow(PetSpecies.Rex));

            var rng = new Random(42);
            Assert.NotEmpty(PetQuipCatalog.IdleQuip(PetSpecies.Rex, rng));
            Assert.NotEmpty(PetQuipCatalog.FlowQuip(PetSpecies.Rex, rng));
            Assert.NotEmpty(PetQuipCatalog.LowHungerQuip(PetSpecies.Rex));
            Assert.NotEmpty(PetQuipCatalog.LowEnergyQuip(PetSpecies.Rex));
        }

        [Fact]
        public void SchemaV13_MigratesCleanlyAndCapsFocusTasks()
        {
            var state = new PetState
            {
                SchemaVersion = 12,
                DailyGoalReachedCount = -2,
                FocusTasks = new List<FocusTaskItem>
                {
                    new FocusTaskItem { Id = "1", Title = "T1", IsCompleted = true },
                    new FocusTaskItem { Id = "2", Title = "T2", IsCompleted = false },
                    new FocusTaskItem { Id = "3", Title = "T3", IsCompleted = false },
                    new FocusTaskItem { Id = "4", Title = "T4", IsCompleted = false },
                    new FocusTaskItem { Id = "5", Title = "T5", IsCompleted = false },
                    new FocusTaskItem { Id = "6", Title = "T6", IsCompleted = false },
                },
            };

            state.MigrateIfNeeded();

            Assert.Equal(PetState.CurrentSchemaVersion, state.SchemaVersion);
            Assert.Equal(13, PetState.CurrentSchemaVersion);
            Assert.Equal(0, state.DailyGoalReachedCount);
            Assert.NotNull(state.FocusTasks);
            Assert.Equal(5, state.FocusTasks!.Count);
        }

        [Fact]
        public void StandupSummary_IncludesCompletedFocusTasks()
        {
            var now = new DateTime(2026, 12, 30, 10, 0, 0);
            var state = new PetState();
            state.EnsureDailyQuestsFresh(now);
            state.FocusTasks = new List<FocusTaskItem>
            {
                new FocusTaskItem { Id = "1", Title = "Add Rexy pet", IsCompleted = true },
                new FocusTaskItem { Id = "2", Title = "Publish release", IsCompleted = false },
            };

            var summary = state.BuildTodayStandupSummary(now);
            Assert.Contains("Task selesai:", summary);
            Assert.Contains("[x] Add Rexy pet", summary);
            Assert.DoesNotContain("Publish release", summary);
        }

        [Fact]
        public void V42Achievements_UnlockWhenThresholdsMet()
        {
            var state = new PetState
            {
                PurchasedDecors = new List<int>
                {
                    (int)RoomDecor.Monstera,
                    (int)RoomDecor.BookStack,
                    (int)RoomDecor.AromaCandle,
                },
                DailyGoalReachedCount = 1,
            };

            var unlocked = PetAchievementCatalog.EvaluateAndUnlock(state, new DateTime(2026, 12, 30, 10, 0, 0));
            Assert.Contains(unlocked, a => a.Id == "decor_collector");
            Assert.Contains(unlocked, a => a.Id == "daily_goal_hit");
        }

        [Fact]
        public void FocusSessionStateMachine_AutoLongBreakTriggersEveryFourthSession()
        {
            var sm = new FocusSessionStateMachine();
            for (var session = 1; session <= 4; session++)
            {
                sm.StartFocus(5, 5, $"S{session}");
                var totalTicks = 5 * 60;
                FocusTickResult last = new FocusTickResult();
                for (var t = 0; t < totalTicks; t++)
                {
                    last = sm.Tick(softOvertimeEnabled: false, autoLongBreakEnabled: true);
                }

                Assert.True(last.SessionCompleted);
                Assert.True(last.EnteredBreak);
                Assert.Equal(session == 4 ? 15 : 5, sm.ActiveBreakMinutes);
                sm.SkipBreak();
            }
        }
    }
}
