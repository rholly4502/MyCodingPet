using System;
using System.IO;
using MyCodingPet.Services;
using Xunit;

namespace MyCodingPet.Tests
{
    public sealed class PetProgressionTests : IDisposable
    {
        private readonly string _tempDir;

        public PetProgressionTests()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "MyCodingPetProgTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
        }

        public void Dispose()
        {
            try
            {
                if (Directory.Exists(_tempDir))
                {
                    Directory.Delete(_tempDir, recursive: true);
                }
            }
            catch
            {
                // Ignore cleanup errors.
            }
        }

        [Fact]
        public void EvolutionStages_MapLevelRangesCorrectly()
        {
            Assert.Equal(EvolutionStage.Baby, PetNames.GetEvolutionStage(1));
            Assert.Equal(EvolutionStage.Baby, PetNames.GetEvolutionStage(2));
            Assert.Equal(EvolutionStage.Adult, PetNames.GetEvolutionStage(3));
            Assert.Equal(EvolutionStage.Adult, PetNames.GetEvolutionStage(5));
            Assert.Equal(EvolutionStage.Star, PetNames.GetEvolutionStage(6));
            Assert.Equal(EvolutionStage.Star, PetNames.GetEvolutionStage(9));
            Assert.Equal(EvolutionStage.Legend, PetNames.GetEvolutionStage(10));
        }

        [Fact]
        public void CoinShop_BuysLockedHatAndUnlocksRegardlessOfLevel()
        {
            var state = new PetState { Level = 1, Coins = 30 };
            Assert.False(PetNames.IsHatUnlocked(PetHat.Ribbon, state));

            // Not enough coins (Ribbon costs 40)
            Assert.False(PetNames.TryBuyHat(PetHat.Ribbon, state));
            Assert.Equal(30, state.Coins);

            // Grant coins and purchase
            state.Coins = 50;
            Assert.True(PetNames.TryBuyHat(PetHat.Ribbon, state));
            Assert.Equal(10, state.Coins);
            Assert.True(PetNames.IsHatUnlocked(PetHat.Ribbon, state));
            Assert.Equal((int)PetHat.Ribbon, state.SelectedHat);

            // Cannot buy again once unlocked
            Assert.False(PetNames.TryBuyHat(PetHat.Ribbon, state));
        }

        [Fact]
        public void DailyQuests_ClaimOnceAndResetNextDay()
        {
            var day1 = new DateTime(2026, 12, 9, 11, 0, 0);
            var state = new PetState();
            state.EnsureDailyQuestsFresh(day1);
            state.DailySavesProgress = 5;
            state.DailyBuildsProgress = 3;
            state.DailyPomodorosProgress = 1;

            var claim = state.TryClaimCompletedQuests(day1);
            Assert.Equal(3, claim.Count);
            Assert.Equal(100, claim.BonusCoins);
            Assert.Equal(60, claim.BonusXp);
            Assert.Equal(100, state.Coins);

            // Claiming again same day yields 0
            var secondClaim = state.TryClaimCompletedQuests(day1.AddHours(2));
            Assert.Equal(0, secondClaim.Count);

            // Next day resets progress & flags
            state.EnsureDailyQuestsFresh(day1.AddDays(1));
            Assert.Equal(0, state.DailySavesProgress);
            Assert.Equal(0, state.DailyBuildsProgress);
            Assert.Equal(0, state.DailyPomodorosProgress);
            Assert.False(state.DailySaveQuestClaimed);
            Assert.False(state.DailyBuildQuestClaimed);
            Assert.False(state.DailyFocusQuestClaimed);
        }

        [Fact]
        public void Achievements_UnlockAwardCoinsAndAreIdempotent()
        {
            var state = new PetState
            {
                TotalSaves = 50,
                ConsecutiveBuildSuccesses = 5,
                CodingStreakDays = 7,
            };

            var nightTime = new DateTime(2026, 12, 9, 23, 30, 0);
            var unlocked = PetAchievementCatalog.EvaluateAndUnlock(state, nightTime);
            Assert.True(unlocked.Count >= 4);
            Assert.Contains(unlocked, a => a.Id == "first_save");
            Assert.Contains(unlocked, a => a.Id == "save_50");
            Assert.Contains(unlocked, a => a.Id == "build_streak_5");
            Assert.Contains(unlocked, a => a.Id == "streak_7");
            Assert.Contains(unlocked, a => a.Id == "night_owl");
            Assert.True(state.Coins > 0);

            var coinsAfterFirst = state.Coins;
            var secondRun = PetAchievementCatalog.EvaluateAndUnlock(state, nightTime);
            Assert.Empty(secondRun);
            Assert.Equal(coinsAfterFirst, state.Coins);
        }

        [Fact]
        public void QuipCatalog_ReturnsNonEmptyQuipsForAllSpecies()
        {
            var rng = new Random(42);
            foreach (var sp in PetNames.SpeciesList)
            {
                Assert.False(string.IsNullOrWhiteSpace(PetQuipCatalog.IdleQuip(sp, rng)));
                Assert.False(string.IsNullOrWhiteSpace(PetQuipCatalog.FlowQuip(sp, rng)));
                Assert.False(string.IsNullOrWhiteSpace(PetQuipCatalog.LowHungerQuip(sp)));
                Assert.False(string.IsNullOrWhiteSpace(PetQuipCatalog.LowEnergyQuip(sp)));
            }
        }

        [Fact]
        public void ExportAndImport_RoundtripsAndRejectsCorruptFiles()
        {
            var exportPath = Path.Combine(_tempDir, "backup.json");
            var state = new PetState
            {
                Name = "Kopi",
                CustomNameSet = true,
                Coins = 125,
                Level = 4,
                FocusShieldEnabled = true,
            };

            Assert.True(PetStateService.ExportToFile(state, exportPath));
            var imported = PetStateService.ImportFromFile(exportPath);
            Assert.NotNull(imported);
            Assert.Equal("Kopi", imported!.Name);
            Assert.True(imported.CustomNameSet);
            Assert.Equal(125, imported.Coins);
            Assert.Equal(4, imported.Level);
            Assert.True(imported.FocusShieldEnabled);
            Assert.Equal(PetState.CurrentSchemaVersion, imported.SchemaVersion);

            var badPath = Path.Combine(_tempDir, "bad.json");
            File.WriteAllText(badPath, "not json!");
            Assert.Null(PetStateService.ImportFromFile(badPath));
        }
    }
}
