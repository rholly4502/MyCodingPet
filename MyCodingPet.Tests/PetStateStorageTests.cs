using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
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

        [Fact]
        public async Task ConcurrentSaveAndLoad_SucceedsCleanlyWithNoLeftoverTempFilesAndIntactState()
        {
            var path = Path.Combine(_tempDir, "pet-state.json");
            var errors = new ConcurrentBag<string>();
            var clock = new FakeClock
            {
                Now = new DateTime(2026, 12, 18, 12, 0, 0),
                UtcNow = new DateTime(2026, 12, 18, 5, 0, 0, DateTimeKind.Utc),
            };

            // Seed initial state so early concurrent loads also validate full JSON reads.
            var seedStorage = new PetStateStorage(path, clock, errors.Add);
            seedStorage.Save(new PetState
            {
                Name = "Clawd",
                Species = (int)PetSpecies.ClaudeCode,
                Level = 3,
                Xp = 40,
                Coins = 120,
            });

            var tasks = new List<Task>();
            for (var worker = 0; worker < 8; worker++)
            {
                var workerId = worker;
                tasks.Add(Task.Run(() =>
                {
                    var workerStorage = new PetStateStorage(path, clock, errors.Add);
                    for (var i = 0; i < 20; i++)
                    {
                        if ((workerId + i) % 2 == 0)
                        {
                            workerStorage.Save(new PetState
                            {
                                Name = "Pet_" + workerId,
                                Species = workerId % 9,
                                Level = 2 + (i % 5),
                                Xp = 10 + i,
                                Coins = 50 + workerId * 10 + i,
                            });
                        }
                        else
                        {
                            var loadedState = workerStorage.Load();
                            Assert.NotNull(loadedState);
                            Assert.Equal(PetState.CurrentSchemaVersion, loadedState.SchemaVersion);
                            Assert.True(loadedState.Level >= 2);
                        }
                    }
                }));
            }

            await Task.WhenAll(tasks);

            Assert.Empty(errors);
            Assert.True(File.Exists(path));
            Assert.Empty(Directory.GetFiles(_tempDir, "*.tmp"));
            Assert.False(File.Exists(path + ".bak"));

            var finalState = seedStorage.Load();
            Assert.Equal(PetState.CurrentSchemaVersion, finalState.SchemaVersion);
            Assert.StartsWith("Pet_", finalState.Name, StringComparison.Ordinal);
            Assert.True(finalState.Level >= 2);
            Assert.True(finalState.Coins >= 50);
        }
    }
}
