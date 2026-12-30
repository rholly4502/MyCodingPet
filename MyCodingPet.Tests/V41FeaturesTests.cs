using System;
using System.IO;
using MyCodingPet.Services;
using Xunit;

namespace MyCodingPet.Tests
{
    public sealed class V41FeaturesTests : IDisposable
    {
        private readonly string _tempDir;

        public V41FeaturesTests()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "MyCodingPetV41_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
        }

        public void Dispose()
        {
            try { if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, recursive: true); } catch { }
        }

        [Fact]
        public void PetState_V11ToV12Migration_InitializesV41DefaultsAndPerPetWardrobe()
        {
            var path = Path.Combine(_tempDir, "pet-v11.json");
            File.WriteAllText(path, "{\"SchemaVersion\":11,\"Level\":8,\"Coins\":500,\"PartySize\":6}");
            var state = new PetStateStorage(path).Load();

            Assert.Equal(PetState.CurrentSchemaVersion, state.SchemaVersion);
            Assert.True(PetState.CurrentSchemaVersion >= 12);
            Assert.False(state.DesktopCardboardBoxEnabled);
            Assert.True(state.DesktopNightGlowEnabled);
            Assert.False(state.DesktopSystemVitalsEnabled);
            Assert.Equal(0, state.DesktopSecondaryAmbienceMode);
            Assert.Equal(16, state.DesktopSecondaryAmbienceVolume);
            Assert.Equal(0, state.TotalBubblesPopped);

            // Per-pet hat and glider overrides work independently while falling back to global defaults
            state.SelectedHat = (int)PetHat.Headphones;
            state.SetHatForSpecies(PetSpecies.Penguin, PetHat.Beanie);
            state.SetHatForSpecies(PetSpecies.Ghost, PetHat.WizardHat);
            state.SetGliderForSpecies(PetSpecies.Bot, PetGlider.MiniJetpack);

            Assert.Equal(PetHat.Beanie, state.GetHatForSpecies(PetSpecies.Penguin));
            Assert.Equal(PetHat.WizardHat, state.GetHatForSpecies(PetSpecies.Ghost));
            Assert.Equal(PetHat.Headphones, state.GetHatForSpecies(PetSpecies.Cat));

            // Clear override reverts to global default
            state.SetHatForSpecies(PetSpecies.Penguin, null);
            Assert.Equal(PetHat.Headphones, state.GetHatForSpecies(PetSpecies.Penguin));

            // Save & reload preserves per-pet maps & reminders
            state.PetReminders = new System.Collections.Generic.List<PetReminderEntry>
            {
                V41FeaturesLogic.CreateReminder(DateTime.UtcNow, 10, "Standup meeting"),
            };
            var storage = new PetStateStorage(path);
            storage.Save(state);

            var reloaded = storage.Load();
            Assert.Equal(PetHat.WizardHat, reloaded.GetHatForSpecies(PetSpecies.Ghost));
            Assert.NotNull(reloaded.PetReminders);
            Assert.Single(reloaded.PetReminders!);
            Assert.Equal("Standup meeting", reloaded.PetReminders![0].Message);
        }

        [Fact]
        public void PetHat_NewV41Accessories_HaveLabelsPricesAndUnlocks()
        {
            var newHats = new[]
            {
                PetHat.Beanie,
                PetHat.Flower,
                PetHat.PixelGlasses,
                PetHat.WinterScarf,
            };

            var lv1 = new PetState { Level = 1, Coins = 0 };
            var lv6 = new PetState { Level = 6, Coins = 0 };

            foreach (var hat in newHats)
            {
                Assert.False(string.IsNullOrWhiteSpace(PetNames.HatLabel(hat)));
                Assert.False(string.IsNullOrWhiteSpace(PetNames.HatEmoji(hat)));
                Assert.True(PetNames.HatPriceCoins(hat) > 0);
                Assert.False(PetNames.IsHatUnlocked(hat, lv1));
                Assert.True(PetNames.IsHatUnlocked(hat, lv6));
            }
        }

        [Fact]
        public void V41FeaturesLogic_QuirksNightGlowAndChoreographyMath_WorkCorrectly()
        {
            Assert.Equal(PetQuirkKind.BellySlide, V41FeaturesLogic.GetSignatureQuirk(PetSpecies.Penguin, isNight: false, isZooming: false));
            Assert.Equal(PetQuirkKind.GhostPhase, V41FeaturesLogic.GetSignatureQuirk(PetSpecies.Ghost, isNight: true, isZooming: false));
            Assert.Equal(PetQuirkKind.CatLoaf, V41FeaturesLogic.GetSignatureQuirk(PetSpecies.Cat, isNight: false, isZooming: false));
            Assert.Equal(PetQuirkKind.ShibaHappySpin, V41FeaturesLogic.GetSignatureQuirk(PetSpecies.Shiba, isNight: false, isZooming: false));
            Assert.Equal(PetQuirkKind.VoltyStaticDash, V41FeaturesLogic.GetSignatureQuirk(PetSpecies.Volty, isNight: true, isZooming: true));
            Assert.Equal(PetQuirkKind.ByteOledFocus, V41FeaturesLogic.GetSignatureQuirk(PetSpecies.Bot, isNight: false, isZooming: false));

            Assert.True(V41FeaturesLogic.SupportsNightGlow(PetSpecies.Ghost));
            Assert.True(V41FeaturesLogic.SupportsNightGlow(PetSpecies.Volty));
            Assert.True(V41FeaturesLogic.SupportsNightGlow(PetSpecies.Bot));
            Assert.False(V41FeaturesLogic.SupportsNightGlow(PetSpecies.Cat));

            Assert.Equal(92.0, V41FeaturesLogic.ComputeCongaTargetX(200.0, 1.0, 2, 54.0, 10.0, 1000.0));
            Assert.Equal(10.0, V41FeaturesLogic.ComputeCongaTargetX(50.0, 1.0, 3, 54.0, 10.0, 1000.0));
            Assert.True(V41FeaturesLogic.CanStackPair(100.0, 220.0, 160.0));
            Assert.False(V41FeaturesLogic.CanStackPair(100.0, 400.0, 160.0));

            Assert.Equal(100.0, V41FeaturesLogic.ComputeHuddleTargetX(100.0, 0, 1, 40.0, 0.0, 500.0));
            Assert.Equal(80.0, V41FeaturesLogic.ComputeHuddleTargetX(100.0, 0, 2, 40.0, 0.0, 500.0));
            Assert.Equal(120.0, V41FeaturesLogic.ComputeHuddleTargetX(100.0, 1, 2, 40.0, 0.0, 500.0));
        }

        [Fact]
        public void V41FeaturesLogic_RemindersCpuCooldownAndBubbleHit_BehaveSafely()
        {
            var baseUtc = new DateTime(2026, 12, 25, 10, 0, 0, DateTimeKind.Utc);
            var r1 = V41FeaturesLogic.CreateReminder(baseUtc, 5, "Cek PR #7\nnow");
            var r2 = V41FeaturesLogic.CreateReminder(baseUtc, 30, "Minum air");
            Assert.DoesNotContain("\n", r1.Message);

            var dueEarly = V41FeaturesLogic.CollectDueReminders(new[] { r1, r2 }, baseUtc.AddMinutes(3));
            Assert.Empty(dueEarly);

            var dueLater = V41FeaturesLogic.CollectDueReminders(new[] { r1, r2 }, baseUtc.AddMinutes(6));
            Assert.Single(dueLater);
            Assert.Equal(r1.Id, dueLater[0].Id);

            Assert.Equal("sekarang", V41FeaturesLogic.FormatReminderRemaining(r1, baseUtc.AddMinutes(6)));
            Assert.Equal("24m", V41FeaturesLogic.FormatReminderRemaining(r2, baseUtc.AddMinutes(6)));

            Assert.False(V41FeaturesLogic.ShouldReactHeavyCpu(95.0, isEnabled: false, nowSec: 100.0, lastReactSec: 0.0));
            Assert.False(V41FeaturesLogic.ShouldReactHeavyCpu(70.0, isEnabled: true, nowSec: 100.0, lastReactSec: 0.0));
            Assert.False(V41FeaturesLogic.ShouldReactHeavyCpu(92.0, isEnabled: true, nowSec: 20.0, lastReactSec: 0.0));
            Assert.True(V41FeaturesLogic.ShouldReactHeavyCpu(92.0, isEnabled: true, nowSec: 50.0, lastReactSec: 0.0));

            Assert.True(V41FeaturesLogic.IsBubbleHit(108.0, 105.0, 100.0, 100.0, 10.0));
            Assert.False(V41FeaturesLogic.IsBubbleHit(140.0, 140.0, 100.0, 100.0, 10.0));
        }

        [Fact]
        public void PetAchievements_V41AchievementsAndDynamicHatCount_UnlockCorrectly()
        {
            Assert.Equal(10, PetNames.TotalUnlockableHats);

            var state = new PetState
            {
                Level = 10,
                CodingStreakDays = 7,
                PartySize = PetState.MaxPartySize,
                TotalBubblesPopped = 15,
            };

            var unlocked = PetAchievementCatalog.EvaluateAndUnlock(state, new DateTime(2026, 12, 25, 14, 0, 0));
            Assert.Contains(unlocked, a => a.Id == "bubble_popper");
            Assert.Contains(unlocked, a => a.Id == "full_squad");
            Assert.Contains(unlocked, a => a.Id == "hat_collector");
        }
    }
}
