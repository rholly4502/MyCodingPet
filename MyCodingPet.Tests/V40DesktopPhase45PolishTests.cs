using System;
using System.IO;
using MyCodingPet.Services;
using Xunit;

namespace MyCodingPet.Tests
{
    public sealed class V40DesktopPhase45PolishTests : IDisposable
    {
        private readonly string _tempDir;

        public V40DesktopPhase45PolishTests()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "MyCodingPetV40P45_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
        }

        public void Dispose()
        {
            try { if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, recursive: true); } catch { }
        }

        [Fact]
        public void PetState_V10ToV11Migration_DefaultsWeatherToOffAndSanitizesInvalidCity()
        {
            var path = Path.Combine(_tempDir, "pet-v10.json");
            File.WriteAllText(path, "{\"SchemaVersion\":10,\"Level\":8,\"DesktopDynamicSkyEnabled\":true}");
            var state = new PetStateStorage(path).Load();

            Assert.Equal(PetState.CurrentSchemaVersion, state.SchemaVersion);
            Assert.Equal((int)DesktopWeatherMode.Off, state.DesktopWeatherMode);
            Assert.Equal("jakarta", state.DesktopWeatherCityId);
            Assert.True(state.DesktopAutoBatterySaver);

            // Invalid mode/city values reset safely via ClampStats
            state.DesktopWeatherMode = 999;
            state.DesktopWeatherCityId = "atlantis";
            state.ClampStats();

            Assert.Equal((int)DesktopWeatherMode.Off, state.DesktopWeatherMode);
            Assert.Equal("jakarta", state.DesktopWeatherCityId);
        }

        [Fact]
        public void DesktopWeatherLogic_CuratedCitiesAndModeCycling_WorkWithoutAutoLocation()
        {
            Assert.True(DesktopWeatherLogic.CuratedCities.Length >= 10);
            var jkt = DesktopWeatherLogic.GetCityById("jakarta");
            Assert.Equal("Jakarta, ID", jkt.DisplayName);

            var next = DesktopWeatherLogic.NextCityId("jakarta");
            Assert.Equal("bandung", next);

            var fallback = DesktopWeatherLogic.GetCityById("nonexistent-city");
            Assert.Equal("jakarta", fallback.Id);

            Assert.Equal(DesktopWeatherMode.AutoAmbience, DesktopWeatherLogic.NextWeatherMode(DesktopWeatherMode.Off));
            Assert.Equal(DesktopWeatherMode.Off, DesktopWeatherLogic.NextWeatherMode(DesktopWeatherMode.LiveCity));
        }

        [Fact]
        public void DesktopWeatherLogic_ParsesOpenMeteoJsonAndComputesWindDrift()
        {
            const string rainJson = "{\"latitude\":-6.2,\"current\":{\"time\":\"2026-12-24T10:00\",\"temperature_2m\":28.5,\"weather_code\":63,\"wind_speed_10m\":18.4}}";
            var reading = DesktopWeatherLogic.ParseOpenMeteoCurrentJson(rainJson);
            Assert.NotNull(reading);
            Assert.Equal(63, reading!.Value.WeatherCode);
            Assert.Equal(28.5, reading.Value.TemperatureC, 1);
            Assert.Equal(ActiveWeatherVisual.Rain, reading.Value.Visual);
            Assert.Contains("28.5°C", reading.Value.Summary);

            Assert.Equal(ActiveWeatherVisual.Storm, DesktopWeatherLogic.MapWmoCodeToVisual(95, 22.0));
            Assert.Equal(ActiveWeatherVisual.Snow, DesktopWeatherLogic.MapWmoCodeToVisual(73, 10.0));
            Assert.Equal(ActiveWeatherVisual.Windy, DesktopWeatherLogic.MapWmoCodeToVisual(2, 32.0));
            Assert.Equal(ActiveWeatherVisual.Clear, DesktopWeatherLogic.MapWmoCodeToVisual(0, 8.0));

            Assert.Equal(0.0, DesktopWeatherLogic.ComputeWindDriftPxPerSec(ActiveWeatherVisual.Clear, 5.0, 1.0));
            Assert.True(DesktopWeatherLogic.ComputeWindDriftPxPerSec(ActiveWeatherVisual.Sakura, 14.0, 1.0) > 0.0);
            Assert.True(DesktopWeatherLogic.ComputeWindDriftPxPerSec(ActiveWeatherVisual.Storm, 30.0, 1.0) < 0.0);
        }

        [Fact]
        public void DesktopWeatherLogic_AdaptiveFrameInterval_CapsHighRefreshDisplaysAndSavesBattery()
        {
            var normal60 = DesktopWeatherLogic.ComputeAdaptiveFrameIntervalSeconds(
                allSleeping: false, hasActiveParticles: false, reducedMotion: false, lowPowerMode: false, isQuietOrCalm: false, onBattery: false);
            var battery30 = DesktopWeatherLogic.ComputeAdaptiveFrameIntervalSeconds(
                allSleeping: false, hasActiveParticles: false, reducedMotion: false, lowPowerMode: false, isQuietOrCalm: false, onBattery: true);
            var quiet30 = DesktopWeatherLogic.ComputeAdaptiveFrameIntervalSeconds(
                allSleeping: false, hasActiveParticles: false, reducedMotion: false, lowPowerMode: false, isQuietOrCalm: true, onBattery: false);
            var lowPower25 = DesktopWeatherLogic.ComputeAdaptiveFrameIntervalSeconds(
                allSleeping: false, hasActiveParticles: false, reducedMotion: false, lowPowerMode: true, isQuietOrCalm: false, onBattery: false);
            var sleepIdle = DesktopWeatherLogic.ComputeAdaptiveFrameIntervalSeconds(
                allSleeping: true, hasActiveParticles: false, reducedMotion: false, lowPowerMode: false, isQuietOrCalm: false, onBattery: false);

            Assert.InRange(normal60, 0.015, 0.018); // 60 FPS cap (never 0.0 / 144Hz-240Hz drain)
            Assert.InRange(battery30, 0.032, 0.035); // 30 FPS on battery
            Assert.Equal(battery30, quiet30);
            Assert.Equal(0.04, lowPower25);
            Assert.True(sleepIdle > lowPower25);
        }

        [Fact]
        public void PetState_SupportsSixPetPartyAndMigratesRemovedClaudeToClawd()
        {
            var path = Path.Combine(_tempDir, "legacy-claude.json");
            File.WriteAllText(path, "{\"SchemaVersion\":10,\"Species\":3,\"PartySize\":6,\"PartyMembers\":[3,0,9,10,11,5,6]}");
            var state = new PetStateStorage(path).Load();

            // Legacy Species 3 (removed Claude starburst) migrates safely to ClaudeCode (Clawd)
            Assert.Equal((int)PetSpecies.ClaudeCode, state.Species);
            Assert.Equal(6, PetState.MaxPartySize);
            Assert.Equal(6, state.PartySize);

            var party = state.GetActiveParty();
            Assert.Equal(6, party.Count);
            Assert.Equal(PetSpecies.ClaudeCode, party[0]);
            Assert.Contains(PetSpecies.Ghost, party);
            Assert.Contains(PetSpecies.Penguin, party);
            Assert.Contains(PetSpecies.Shiba, party);

            // New species names, emojis, gliders & quips are all configured
            var rng = new Random(42);
            Assert.Equal("Boo", PetNames.DefaultName(PetSpecies.Ghost));
            Assert.Equal("Pebble", PetNames.DefaultName(PetSpecies.Penguin));
            Assert.Equal("Boba", PetNames.DefaultName(PetSpecies.Shiba));
            Assert.Equal("👻", PetNames.Emoji(PetSpecies.Ghost));
            Assert.Equal("🐧", PetNames.Emoji(PetSpecies.Penguin));
            Assert.Equal("🐶", PetNames.Emoji(PetSpecies.Shiba));
            Assert.Equal(PetGlider.StarWings, PetGliderCatalog.ResolveEffectiveGlider(PetGlider.Auto, PetSpecies.Ghost));
            Assert.False(string.IsNullOrWhiteSpace(PetQuipCatalog.IdleQuip(PetSpecies.Ghost, rng)));
            Assert.False(string.IsNullOrWhiteSpace(PetQuipCatalog.IdleQuip(PetSpecies.Penguin, rng)));
            Assert.False(string.IsNullOrWhiteSpace(PetQuipCatalog.IdleQuip(PetSpecies.Shiba, rng)));
        }
    }
}
