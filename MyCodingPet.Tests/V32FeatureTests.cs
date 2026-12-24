using System;
using System.IO;
using MyCodingPet.Services;
using Xunit;

namespace MyCodingPet.Tests
{
    public sealed class V32FeatureTests : IDisposable
    {
        private readonly string _tempDir;

        public V32FeatureTests()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "MyCodingPetV32_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
        }

        public void Dispose()
        {
            try { if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, recursive: true); } catch { }
        }

        [Fact]
        public void PetState_V5ToV6Migration_InitializesDesktopAndGoalDefaults()
        {
            var path = Path.Combine(_tempDir, "pet-v5.json");
            File.WriteAllText(path, "{\"SchemaVersion\":5,\"Level\":4,\"Coins\":120,\"TotalFocusMinutes\":75}");
            var state = new PetStateStorage(path).Load();

            Assert.Equal(PetState.CurrentSchemaVersion, state.SchemaVersion);
            Assert.Equal(4, state.Level);
            Assert.Equal(120, state.Coins);
            Assert.Equal(75, state.TotalFocusMinutes);
            Assert.Equal(60, state.DailyFocusGoalMinutes);
            Assert.Equal(22, state.DesktopAmbienceVolume);
            Assert.Equal(5, state.AutoPauseIdleMinutes);
            Assert.True(state.DesktopWindowPerchEnabled);
            Assert.True(state.DesktopHideInFullscreen);
        }

        [Fact]
        public void RoomDecorCatalog_BuyEquipAndCapAtThree_WorksCorrectly()
        {
            var state = new PetState { Coins = 300 };

            Assert.True(RoomDecorCatalog.TryBuyDecor(RoomDecor.Monstera, state));
            Assert.True(RoomDecorCatalog.TryBuyDecor(RoomDecor.BookStack, state));
            Assert.True(RoomDecorCatalog.TryBuyDecor(RoomDecor.AromaCandle, state));
            Assert.Equal(3, state.EquippedDecors!.Count);

            // Buying 4th decor caps equipped list at MaxEquipped (3), evicting oldest
            Assert.True(RoomDecorCatalog.TryBuyDecor(RoomDecor.MiniAquarium, state));
            Assert.Equal(4, RoomDecorCatalog.CountUnlocked(state));
            Assert.Equal(RoomDecorCatalog.MaxEquipped, state.EquippedDecors!.Count);
            Assert.DoesNotContain((int)RoomDecor.Monstera, state.EquippedDecors);
            Assert.Contains((int)RoomDecor.MiniAquarium, state.EquippedDecors);

            // Cannot buy already-unlocked decor
            Assert.False(RoomDecorCatalog.TryBuyDecor(RoomDecor.BookStack, state));

            // Toggle off and back on
            Assert.False(RoomDecorCatalog.ToggleEquippedDecor(RoomDecor.BookStack, state));
            Assert.False(RoomDecorCatalog.IsEquipped(RoomDecor.BookStack, state));
            Assert.True(RoomDecorCatalog.ToggleEquippedDecor(RoomDecor.BookStack, state));
            Assert.True(RoomDecorCatalog.IsEquipped(RoomDecor.BookStack, state));
        }

        [Fact]
        public void SessionLogAndStandupSummary_FormatAndCapAtTenEntries()
        {
            var state = new PetState
            {
                DailyFocusMinutes = 50,
                DailyFocusGoalMinutes = 60,
                DailyPomodorosProgress = 2,
                FocusStreakDays = 4,
            };
            var now = new DateTime(2026, 12, 21, 10, 30, 0);
            state.EnsureDailyQuestsFresh(now);
            state.DailyFocusMinutes = 50;
            state.DailyPomodorosProgress = 2;

            for (var i = 0; i < 12; i++)
            {
                state.RecordFocusSessionLog(now.AddMinutes(-i * 10), 25, $"Task #{i}", completedFull: i % 2 == 0);
            }

            Assert.Equal(10, state.RecentFocusSessions!.Count);
            var summary = state.BuildTodayStandupSummary(now);
            Assert.Contains("50/60m (83%)", summary);
            Assert.Contains("Task #11", summary);
            Assert.Contains("Streak fokus 4d", summary);
        }

        [Fact]
        public void LiveFocusSync_RoundtripsAndReconstructsRemainingTimeFromUtc()
        {
            var path = Path.Combine(_tempDir, "focus-live.json");
            var machine = new FocusSessionStateMachine();
            var t0 = new DateTime(2026, 12, 21, 4, 0, 0, DateTimeKind.Utc);
            machine.StartFocus(25, 5, "Build v3.2");

            var record = machine.ExportLiveRecord(t0, processId: 1234);
            Assert.True(LiveFocusSyncStorage.Write(record, path));

            var loaded = LiveFocusSyncStorage.Read(path);
            Assert.NotNull(loaded);
            Assert.Equal("Build v3.2", loaded!.Intention);
            Assert.Equal(1234, loaded.OwnerProcessId);

            // Simulate another process reading 10 minutes later
            var receiver = new FocusSessionStateMachine();
            Assert.True(receiver.ImportLiveRecord(loaded, t0.AddMinutes(10), softOvertimeEnabled: true));
            Assert.Equal(FocusPhase.Focusing, receiver.Phase);
            Assert.InRange(receiver.RemainingSeconds, 899, 901);

            // Simulate reading 27 minutes later with SoftOvertime -> Overtime +02:00
            Assert.True(receiver.ImportLiveRecord(loaded, t0.AddMinutes(27), softOvertimeEnabled: true));
            Assert.Equal(FocusPhase.Overtime, receiver.Phase);
            Assert.InRange(receiver.OvertimeSeconds, 119, 121);
        }

        [Fact]
        public void CustomSkinLoader_SaveSkin_WritesValidJsonThatLoadsBack()
        {
            var def = new CustomPixelPetDefinition
            {
                Id = "My Cute Bot!",
                Name = "CuteBot",
                Emoji = "🤖",
                HighlightHex = "#B4D7FF",
                BodyHex = "#89B4FA",
                ShadowHex = "#4A72B8",
                EyeHex = "#1E1E2E",
                Rows = new[]
                {
                    "....HHHHHHHH....",
                    "...HXXXXXXXXH...",
                    "..XXXXXXXXXXXX..",
                    "..XXXXXXXXXXXX..",
                    "..XXXXXXXXXXXX..",
                    "..XXXXXXXXXXXX..",
                    "..SSSSSSSSSSSS..",
                    "...SS......SS...",
                    "................",
                },
            };

            var saved = CustomSkinLoader.SaveSkin(def, _tempDir);
            Assert.NotNull(saved);
            Assert.True(File.Exists(saved));

            var loaded = CustomSkinLoader.LoadAll(_tempDir);
            Assert.Single(loaded);
            Assert.Equal("my-cute-bot", loaded[0].Id);
            Assert.Equal("CuteBot", loaded[0].Name);
        }
    }
}
