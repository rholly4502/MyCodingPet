using System;
using System.IO;
using MyCodingPet.Services;
using Xunit;

namespace MyCodingPet.Tests
{
    public sealed class V40DesktopPhase1Tests : IDisposable
    {
        private readonly string _tempDir;

        public V40DesktopPhase1Tests()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "MyCodingPetV40_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
        }

        public void Dispose()
        {
            try { if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, recursive: true); } catch { }
        }

        [Fact]
        public void PetState_V6ToV7Migration_InitializesWallClimbAndGliderDefaults()
        {
            var path = Path.Combine(_tempDir, "pet-v6.json");
            File.WriteAllText(path, "{\"SchemaVersion\":6,\"Level\":3,\"Coins\":150,\"DesktopWindowPerchEnabled\":true}");
            var state = new PetStateStorage(path).Load();

            Assert.Equal(PetState.CurrentSchemaVersion, state.SchemaVersion);
            Assert.Equal(7, state.SchemaVersion);
            Assert.True(state.DesktopWallClimbEnabled);
            Assert.Equal((int)PetGlider.Auto, state.SelectedGlider);
            Assert.Equal(0, state.TotalWallClimbs);
            Assert.Equal(0, state.TotalGlides);
        }

        [Fact]
        public void PetState_ClampStats_SanitizesLockedOrInvalidGliderAndNegativeCounters()
        {
            var state = new PetState
            {
                Level = 1,
                SelectedGlider = (int)PetGlider.StarWings, // locked at Lv 1
                TotalWallClimbs = -5,
                TotalGlides = -2,
            };

            state.ClampStats();

            Assert.Equal((int)PetGlider.Auto, state.SelectedGlider);
            Assert.Equal(0, state.TotalWallClimbs);
            Assert.Equal(0, state.TotalGlides);
        }

        [Fact]
        public void PetGliderCatalog_BuyUnlockAndResolveAuto_WorksCorrectly()
        {
            var state = new PetState { Level = 1, Coins = 100 };

            Assert.True(PetGliderCatalog.IsUnlocked(PetGlider.Auto, state));
            Assert.True(PetGliderCatalog.IsUnlocked(PetGlider.LeafParachute, state));
            Assert.False(PetGliderCatalog.IsUnlocked(PetGlider.CozyUmbrella, state));
            Assert.False(PetGliderCatalog.IsUnlocked(PetGlider.StarWings, state));

            // Buy CozyUmbrella (35 coins)
            Assert.True(PetGliderCatalog.TryBuyGlider(PetGlider.CozyUmbrella, state));
            Assert.Equal(65, state.Coins);
            Assert.Equal((int)PetGlider.CozyUmbrella, state.SelectedGlider);
            Assert.True(PetGliderCatalog.IsUnlocked(PetGlider.CozyUmbrella, state));

            // Cannot re-buy already unlocked glider
            Assert.False(PetGliderCatalog.TryBuyGlider(PetGlider.CozyUmbrella, state));

            // Cannot afford StarWings (130 coins > 65 coins)
            Assert.False(PetGliderCatalog.TryBuyGlider(PetGlider.StarWings, state));

            // Every species resolves Auto to a concrete visual glider
            foreach (var sp in PetNames.SpeciesList)
            {
                var eff = PetGliderCatalog.ResolveEffectiveGlider(PetGlider.Auto, sp);
                Assert.NotEqual(PetGlider.Auto, eff);
            }
        }

        [Fact]
        public void WallClimbGlideMath_WallTiltAndGrabDetection_BehaveAsExpected()
        {
            Assert.True(WallClimbGlideMath.ComputeWallTiltAngle(-1) > 0);
            Assert.True(WallClimbGlideMath.ComputeWallTiltAngle(1) < 0);

            // Near left edge and elevated -> grabs left wall (-1)
            Assert.True(WallClimbGlideMath.TryDetectWallGrab(
                rx: 18.0, ry: 320.0, overlayWidth: 1920.0, floorY: 1040.0, petSize: 72.0, edgeMargin: 12.0, out var leftWall));
            Assert.Equal(-1, leftWall);

            // Near right edge and elevated -> grabs right wall (+1)
            Assert.True(WallClimbGlideMath.TryDetectWallGrab(
                rx: 1830.0, ry: 320.0, overlayWidth: 1920.0, floorY: 1040.0, petSize: 72.0, edgeMargin: 12.0, out var rightWall));
            Assert.Equal(1, rightWall);

            // Middle of monitor -> does not grab wall
            Assert.False(WallClimbGlideMath.TryDetectWallGrab(
                rx: 900.0, ry: 320.0, overlayWidth: 1920.0, floorY: 1040.0, petSize: 72.0, edgeMargin: 12.0, out _));

            // Near bottom taskbar floor -> does not grab wall
            Assert.False(WallClimbGlideMath.TryDetectWallGrab(
                rx: 14.0, ry: 950.0, overlayWidth: 1920.0, floorY: 1040.0, petSize: 72.0, edgeMargin: 12.0, out _));
        }

        [Fact]
        public void WallClimbGlideMath_LeapAndGlideKinematics_ConvergeToGentleTerminalSpeed()
        {
            WallClimbGlideMath.ComputeLeapImpulse(wallSide: -1, randomFactor: 0.5, out var vx, out var vy);
            Assert.True(vx > 0); // leaps inward (right) from left wall
            Assert.True(vy < 0); // upward initial hop

            var t = 0.0;
            var deployedEver = false;
            var dt = 0.016;
            for (var i = 0; i < 180; i++)
            {
                t += dt;
                WallClimbGlideMath.StepGlideKinematics(
                    vx, vy, t, swayPhase: 0.0, dt,
                    out vx, out vy, out _, out var tilt, out var deployed);
                if (deployed) deployedEver = true;
                Assert.InRange(tilt, -20.0, 20.0);
            }

            Assert.True(deployedEver);
            Assert.InRange(vy, WallClimbGlideMath.GlideTerminalVyPxPerSec - 6.0, WallClimbGlideMath.GlideTerminalVyPxPerSec + 6.0);
        }

        [Fact]
        public void PetAchievementCatalog_UnlocksSkyClimberAndGlideAce()
        {
            var state = new PetState
            {
                TotalWallClimbs = 5,
                TotalGlides = 10,
                Coins = 0,
            };

            var unlocked = PetAchievementCatalog.EvaluateAndUnlock(state, new DateTime(2026, 12, 24, 10, 0, 0));

            Assert.Contains(unlocked, a => a.Id == "sky_climber");
            Assert.Contains(unlocked, a => a.Id == "glide_ace");
            Assert.Equal(95, state.Coins);
        }
    }
}
