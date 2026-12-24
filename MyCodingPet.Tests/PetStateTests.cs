using System;
using System.Globalization;
using System.Threading;
using MyCodingPet.Services;
using Xunit;

namespace MyCodingPet.Tests
{
    public sealed class PetStateTests
    {
        [Fact]
        public void AddXp_SingleAndCascadingLevelUps_WorkCorrectly()
        {
            var state = new PetState();
            Assert.Equal(1, state.Level);
            Assert.Equal(100, state.XpToNextLevel);

            Assert.False(state.AddXp(60));
            Assert.Equal(60, state.Xp);
            Assert.Equal(1, state.Level);

            // +200 XP => 260 total: Lv1->Lv2 (100), Lv2->Lv3 (150), remainder 10 XP
            Assert.True(state.AddXp(200));
            Assert.Equal(3, state.Level);
            Assert.Equal(10, state.Xp);

            // Negative XP is ignored
            Assert.False(state.AddXp(-50));
            Assert.Equal(10, state.Xp);
        }

        [Fact]
        public void TouchDailyStreak_HandlesFirstDaySameDayConsecutiveAndSkipped()
        {
            var state = new PetState();
            var day1 = new DateTime(2026, 12, 1, 9, 0, 0);

            state.TouchDailyStreak(day1);
            Assert.Equal(1, state.CodingStreakDays);
            Assert.Equal("2026-12-01", state.LastActiveDate);

            // Same day should keep streak at 1
            state.TouchDailyStreak(day1.AddHours(6));
            Assert.Equal(1, state.CodingStreakDays);

            // Consecutive day increments
            state.TouchDailyStreak(day1.AddDays(1));
            Assert.Equal(2, state.CodingStreakDays);
            Assert.Equal("2026-12-02", state.LastActiveDate);

            // Skipping a day resets to 1
            state.TouchDailyStreak(day1.AddDays(3));
            Assert.Equal(1, state.CodingStreakDays);
            Assert.Equal("2026-12-04", state.LastActiveDate);
        }

        [Fact]
        public void TouchDailyStreak_IsInvariantAcrossCultures()
        {
            var prevCulture = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = new CultureInfo("id-ID");
                var state = new PetState
                {
                    LastActiveDate = "2026-12-08",
                    CodingStreakDays = 4,
                };

                state.TouchDailyStreak(new DateTime(2026, 12, 9));
                Assert.Equal(5, state.CodingStreakDays);
                Assert.Equal("2026-12-09", state.LastActiveDate);
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = prevCulture;
            }
        }

        [Fact]
        public void PartyManagement_EnforcesLeaderMaxFourAndValidSpecies()
        {
            var state = new PetState
            {
                Species = (int)PetSpecies.Cat,
                PartySize = 3,
            };

            // Leader cannot be toggled off
            Assert.False(state.TogglePartyMember(PetSpecies.Cat));

            // Add 4th member
            Assert.True(state.TogglePartyMember(PetSpecies.Volty));
            var party = state.GetActiveParty();
            Assert.Equal(4, party.Count);
            Assert.Equal(PetSpecies.Cat, party[0]);
            Assert.Contains(PetSpecies.Volty, party);

            // Can expand up to MaxPartySize (6), and adding a 7th replaces the last slot
            Assert.True(state.TogglePartyMember(PetSpecies.Kuro));
            Assert.True(state.TogglePartyMember(PetSpecies.Fox));
            party = state.GetActiveParty();
            Assert.Equal(PetState.MaxPartySize, party.Count);
            Assert.Contains(PetSpecies.Kuro, party);

            Assert.True(state.TogglePartyMember(PetSpecies.Bot));
            party = state.GetActiveParty();
            Assert.Equal(PetState.MaxPartySize, party.Count);
            Assert.Contains(PetSpecies.Bot, party);

            // Invalid enum IDs in PartyMembers are stripped on ClampStats
            state.PartyMembers!.Add(999);
            state.ClampStats();
            Assert.DoesNotContain(999, state.PartyMembers);
        }

        [Fact]
        public void HatUnlocks_RespectLevelAndStreakRules()
        {
            var state = new PetState { Level = 1, CodingStreakDays = 1 };
            Assert.True(PetNames.IsHatUnlocked(PetHat.None, state));
            Assert.True(PetNames.IsHatUnlocked(PetHat.Headphones, state));
            Assert.False(PetNames.IsHatUnlocked(PetHat.Ribbon, state));
            Assert.False(PetNames.IsHatUnlocked(PetHat.Crown, state));
            Assert.Equal(1, PetNames.CountUnlockedHats(state));
            Assert.Equal(PetHat.Headphones, PetNames.NextUnlockedHat(PetHat.None, state));
            Assert.Equal(PetHat.None, PetNames.NextUnlockedHat(PetHat.Headphones, state));

            // 7-day streak unlocks Crown even at Level 1
            state.CodingStreakDays = 7;
            Assert.True(PetNames.IsHatUnlocked(PetHat.Crown, state));

            // Locked hat is reset by ClampStats
            state.CodingStreakDays = 1;
            state.SelectedHat = (int)PetHat.WizardHat;
            state.ClampStats();
            Assert.Equal((int)PetHat.None, state.SelectedHat);
        }

        [Fact]
        public void ApplyOfflineDecay_RespectsGentleFloors()
        {
            var now = new DateTime(2026, 12, 9, 12, 0, 0, DateTimeKind.Utc);
            var state = new PetState
            {
                Hunger = 30,
                Energy = 30,
                LastSavedUtc = now.AddHours(-24).ToString("O", CultureInfo.InvariantCulture),
            };

            state.ApplyOfflineDecay(now);
            Assert.Equal(20, state.Hunger);
            Assert.Equal(25, state.Energy);
        }

        [Fact]
        public void MigrateIfNeeded_UpgradesLegacySchemaAndPreservesProgress()
        {
            var state = new PetState
            {
                SchemaVersion = 0,
                Level = 5,
                Xp = 42,
                CodingStreakDays = 9,
                Theme = 99,
            };

            state.MigrateIfNeeded();
            Assert.Equal(PetState.CurrentSchemaVersion, state.SchemaVersion);
            Assert.Equal(5, state.Level);
            Assert.Equal(42, state.Xp);
            Assert.Equal(9, state.CodingStreakDays);
            Assert.Equal((int)CozyTheme.Meadow, state.Theme);
        }
    }
}
