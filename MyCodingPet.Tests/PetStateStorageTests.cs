using System;
using System.Collections.Generic;
using System.IO;
using MyCodingPet.Services;
using Xunit;

namespace MyCodingPet.Tests
{
    public sealed class PetStateStorageTests : IDisposable
    {
        private sealed class FakeClock : IClock
        {
            public DateTime Now { get; set; }
            public DateTime UtcNow { get; set; }
        }

        private readonly string _tempDir;

        public PetStateStorageTests()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "MyCodingPetTests_" + Guid.NewGuid().ToString("N"));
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
                // Ignore temp cleanup errors.
            }
        }

        [Fact]
        public void SaveAndLoad_RoundtripsStateAtomicallyWithoutLeftoverTempFile()
        {
            var path = Path.Combine(_tempDir, "pet-state.json");
            var clock = new FakeClock
            {
                Now = new DateTime(2026, 12, 9, 10, 0, 0),
                UtcNow = new DateTime(2026, 12, 9, 3, 0, 0, DateTimeKind.Utc),
            };
            var storage = new PetStateStorage(path, clock);

            var state = new PetState
            {
                Name = "Clawd",
                Species = (int)PetSpecies.ClaudeCode,
                Level = 4,
                Xp = 75,
                CodingStreakDays = 6,
                SelectedHat = (int)PetHat.DetectiveHat,
            };

            storage.Save(state);
            Assert.True(File.Exists(path));
            Assert.False(File.Exists(path + ".tmp"));

            var loaded = storage.Load();
            Assert.Equal("Clawd", loaded.Name);
            Assert.Equal(4, loaded.Level);
            Assert.Equal(75, loaded.Xp);
            Assert.Equal(6, loaded.CodingStreakDays);
            Assert.Equal((int)PetHat.DetectiveHat, loaded.SelectedHat);
            Assert.Equal(PetState.CurrentSchemaVersion, loaded.SchemaVersion);
        }

        [Fact]
        public void Load_CorruptJson_BacksUpToBakLogsErrorAndReturnsDefault()
        {
            var path = Path.Combine(_tempDir, "pet-state.json");
            File.WriteAllText(path, "{ broken json !!!");

            var errors = new List<string>();
            var storage = new PetStateStorage(path, new FakeClock
            {
                Now = DateTime.Now,
                UtcNow = DateTime.UtcNow,
            }, errors.Add);

            var loaded = storage.Load();
            Assert.Equal(1, loaded.Level);
            Assert.True(File.Exists(path + ".bak"));
            Assert.Single(errors);
        }

        [Fact]
        public void Load_LegacyV200JsonWithoutSchemaVersion_MigratesCleanly()
        {
            var path = Path.Combine(_tempDir, "pet-state.json");
            const string legacyJson = "{\"Name\":\"Mochi\",\"Species\":0,\"Level\":6,\"Xp\":55,\"Hunger\":80,\"Happiness\":95,\"Energy\":88,\"CodingStreakDays\":10,\"SelectedHat\":3}";
            File.WriteAllText(path, legacyJson);

            var storage = new PetStateStorage(path, new FakeClock
            {
                Now = new DateTime(2026, 12, 9, 10, 0, 0),
                UtcNow = new DateTime(2026, 12, 9, 3, 0, 0, DateTimeKind.Utc),
            });

            var loaded = storage.Load();
            Assert.Equal(PetState.CurrentSchemaVersion, loaded.SchemaVersion);
            Assert.Equal(6, loaded.Level);
            Assert.Equal(55, loaded.Xp);
            Assert.Equal(10, loaded.CodingStreakDays);
            Assert.Equal(3, loaded.SelectedHat);
        }
    }
}
