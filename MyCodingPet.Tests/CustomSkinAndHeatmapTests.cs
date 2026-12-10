using System;
using System.IO;
using MyCodingPet.Services;
using Xunit;

namespace MyCodingPet.Tests
{
    public sealed class CustomSkinAndHeatmapTests : IDisposable
    {
        private readonly string _tempDir;

        public CustomSkinAndHeatmapTests()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "MyCodingPetV3Tests_" + Guid.NewGuid().ToString("N"));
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
        public void CustomSkinLoader_CreatesAndLoadsValidSampleAndRejectsInvalidSkins()
        {
            CustomSkinLoader.EnsureSampleSkin(_tempDir);

            // Drop an invalid skin JSON alongside the valid sample
            File.WriteAllText(
                Path.Combine(_tempDir, "invalid.json"),
                "{\"Id\":\"bad\",\"Name\":\"Bad\",\"HighlightHex\":\"not-a-color\",\"BodyHex\":\"#112233\",\"ShadowHex\":\"#112233\",\"EyeHex\":\"#112233\",\"Rows\":[\"XXXX\"]}");

            var loaded = CustomSkinLoader.LoadAll(_tempDir);
            Assert.Single(loaded);
            Assert.Equal("pixel-slime", loaded[0].Id);
            Assert.True(CustomSkinLoader.IsValid(loaded[0]));
        }

        [Fact]
        public void HeatmapAndV3Achievements_TrackAndMigrateCleanly()
        {
            var day = new DateTime(2026, 12, 9, 11, 0, 0);
            var state = new PetState
            {
                SchemaVersion = 3,
                TotalCommits = 3,
                TotalPushes = 2,
                TotalTestsPassedRuns = 5,
            };

            state.MigrateIfNeeded();
            Assert.Equal(PetState.CurrentSchemaVersion, state.SchemaVersion);

            state.RecordDailyActivity(day, 16);
            state.RecordDailyActivity(day.AddDays(-2), 2);
            var heatmap = state.BuildHeatmapSummary(day, 28);
            Assert.Contains("Aktif 2/28h", heatmap);
            Assert.Contains("█", heatmap);

            var unlocked = PetAchievementCatalog.EvaluateAndUnlock(state, day);
            Assert.Contains(unlocked, a => a.Id == "vcs_hero");
            Assert.Contains(unlocked, a => a.Id == "test_champion");
        }
    }
}
