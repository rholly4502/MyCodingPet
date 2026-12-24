using System;
using System.IO;
using MyCodingPet.Services;
using Xunit;

namespace MyCodingPet.Tests
{
    public sealed class V40DesktopPhase2Tests : IDisposable
    {
        private readonly string _tempDir;

        public V40DesktopPhase2Tests()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "MyCodingPetV40P2_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
        }

        public void Dispose()
        {
            try { if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, recursive: true); } catch { }
        }

        [Fact]
        public void PetState_V7ToV8Migration_InitializesPhase2DefaultsAndClampsCounters()
        {
            var path = Path.Combine(_tempDir, "pet-v7.json");
            File.WriteAllText(path, "{\"SchemaVersion\":7,\"Level\":4,\"Coins\":120,\"DesktopWallClimbEnabled\":true}");
            var state = new PetStateStorage(path).Load();

            Assert.Equal(PetState.CurrentSchemaVersion, state.SchemaVersion);
            Assert.True(state.DesktopAutoMultiMonitorRoaming);
            Assert.False(state.DesktopTrampolineEnabled);
            Assert.True(state.DesktopCozyEventsEnabled);
            Assert.Equal(0, state.TotalSnacksCaught);
            Assert.Equal(0, state.TotalTrampolineBounces);
            Assert.Equal(0, state.TotalWindowParkours);

            state.TotalSnacksCaught = -3;
            state.TotalTrampolineBounces = -1;
            state.TotalWindowParkours = -7;
            state.ClampStats();

            Assert.Equal(0, state.TotalSnacksCaught);
            Assert.Equal(0, state.TotalTrampolineBounces);
            Assert.Equal(0, state.TotalWindowParkours);
        }

        [Fact]
        public void DesktopToyAndParkourMath_WindowSideClimb_DetectsLeftAndRightFrames()
        {
            var win = new DesktopRectDip(left: 400, top: 220, right: 1200, bottom: 920);

            // Pet walking near left edge of window -> climbs right-facing (+1)
            Assert.True(DesktopToyAndParkourMath.TryFindWindowSideClimbTarget(
                petCenterX: 375.0, petBottomY: 1036.0, windowRect: win,
                overlayWidth: 1920.0, edgeMargin: 12.0, petSize: 72.0,
                out var leftWallSide, out _, out var leftTopY));
            Assert.Equal(1, leftWallSide);
            Assert.Equal(220.0 - 72.0, leftTopY, precision: 2);

            // Pet walking near right edge of window -> climbs left-facing (-1)
            Assert.True(DesktopToyAndParkourMath.TryFindWindowSideClimbTarget(
                petCenterX: 1222.0, petBottomY: 1036.0, windowRect: win,
                overlayWidth: 1920.0, edgeMargin: 12.0, petSize: 72.0,
                out var rightWallSide, out _, out _));
            Assert.Equal(-1, rightWallSide);

            // Pet already above window top -> does not trigger side climb
            Assert.False(DesktopToyAndParkourMath.TryFindWindowSideClimbTarget(
                petCenterX: 375.0, petBottomY: 220.0, windowRect: win,
                overlayWidth: 1920.0, edgeMargin: 12.0, petSize: 72.0,
                out _, out _, out _));
        }

        [Fact]
        public void DesktopToyAndParkourMath_AdjacentMonitors_FindsSideNeighborsAccurately()
        {
            var monitors = new[]
            {
                new DesktopRectDip(0, 0, 1920, 1040),      // Monitor 0 (Center)
                new DesktopRectDip(1920, 0, 3840, 1040),   // Monitor 1 (Right)
                new DesktopRectDip(-1920, 0, 0, 1040),     // Monitor 2 (Left)
                new DesktopRectDip(0, -1080, 1920, 0),     // Monitor 3 (Stacked Above)
            };

            Assert.True(DesktopToyAndParkourMath.TryFindAdjacentMonitor(monitors, currentIndex: 0, exitSide: 1, out var rightIdx));
            Assert.Equal(1, rightIdx);

            Assert.True(DesktopToyAndParkourMath.TryFindAdjacentMonitor(monitors, currentIndex: 0, exitSide: -1, out var leftIdx));
            Assert.Equal(2, leftIdx);

            // Outermost right monitor has no monitor further right
            Assert.False(DesktopToyAndParkourMath.TryFindAdjacentMonitor(monitors, currentIndex: 1, exitSide: 1, out _));
        }

        [Fact]
        public void DesktopToyAndParkourMath_SnackTrampolineAndCritter_ProduceValidMotion()
        {
            // Snack flutter descends smoothly within horizontal bounds
            DesktopToyAndParkourMath.StepFallingSnack(
                x: 500, y: 40, age: 0.5, swayPhase: 0.0, dt: 0.016,
                minX: 20, maxX: 1800,
                out var sx, out var sy, out var spin);
            Assert.True(sy > 40);
            Assert.InRange(sx, 20, 1800);
            Assert.InRange(spin, -30, 30);

            // Trampoline hit & high upward launch
            Assert.True(DesktopToyAndParkourMath.IsHittingTrampoline(
                petCenterX: 244, petBottomY: 1036, trampolineLeftX: 200, floorY: 1040));
            Assert.False(DesktopToyAndParkourMath.IsHittingTrampoline(
                petCenterX: 500, petBottomY: 1036, trampolineLeftX: 200, floorY: 1040));

            DesktopToyAndParkourMath.ComputeTrampolineLaunch(currentDir: 1.0, randomFactor: 0.5, out var vx, out var vy);
            Assert.True(vx > 0);
            Assert.True(vy <= -550.0);

            // Cozy critter advances horizontally with sinusoidal altitude
            DesktopToyAndParkourMath.StepCozyCritter(100, 800, dir: 1.0, age: 1.0, dt: 0.016, out var cx, out var cy, out var tilt);
            Assert.True(cx > 100);
            Assert.InRange(cy, 750, 850);
            Assert.InRange(tilt, -20, 20);
        }

        [Fact]
        public void PetAchievementCatalog_UnlocksSnackBounceAndWindowParkour()
        {
            var state = new PetState
            {
                TotalSnacksCaught = 5,
                TotalTrampolineBounces = 5,
                TotalWindowParkours = 3,
                Coins = 0,
            };

            var unlocked = PetAchievementCatalog.EvaluateAndUnlock(state, new DateTime(2026, 12, 24, 12, 0, 0));

            Assert.Contains(unlocked, a => a.Id == "snack_catcher");
            Assert.Contains(unlocked, a => a.Id == "bounce_master");
            Assert.Contains(unlocked, a => a.Id == "window_parkour");
            Assert.Equal(135, state.Coins);
        }
    }
}
