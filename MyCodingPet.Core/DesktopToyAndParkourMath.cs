using System;

namespace MyCodingPet.Services
{
    public enum DesktopSnackKind
    {
        Cookie = 0,
        Fish = 1,
        Coffee = 2,
    }

    public readonly struct DesktopRectDip
    {
        public DesktopRectDip(double left, double top, double right, double bottom)
        {
            Left = left;
            Top = top;
            Right = right;
            Bottom = bottom;
        }

        public double Left { get; }
        public double Top { get; }
        public double Right { get; }
        public double Bottom { get; }
        public double Width => Math.Max(0.0, Right - Left);
        public double Height => Math.Max(0.0, Bottom - Top);
    }

    /// <summary>
    /// Pure, frame-rate-independent geometry and physics helpers for Desktop v4.0 Phase 1.5 &amp; Phase 2:
    /// active-window side-climbing (Window Parkour), multi-monitor adjacency detection,
    /// falling snack flutter physics, taskbar trampoline bounce detection, and cozy critter paths.
    /// </summary>
    public static class DesktopToyAndParkourMath
    {
        public const double WindowSideProximityPx = 38.0;
        public const double MinWindowParkourHeightPx = 110.0;
        public const double SnackFallSpeedPxPerSec = 96.0;
        public const double SnackSwayAmplitudePxPerSec = 38.0;
        public const double SnackSwayFreqRadPerSec = 3.1;
        public const double TrampolinePadWidthPx = 88.0;
        public const double TrampolinePadHeightPx = 22.0;

        public static string SnackEmoji(DesktopSnackKind kind) => kind switch
        {
            DesktopSnackKind.Fish => "🐟",
            DesktopSnackKind.Coffee => "☕",
            _ => "🍪",
        };

        public static string SnackLabel(DesktopSnackKind kind) => kind switch
        {
            DesktopSnackKind.Fish => "🐟 Ikan Segar (+15 Hunger, +14 Mood)",
            DesktopSnackKind.Coffee => "☕ Kopi Hangat (+18 Energy, Zoomies!)",
            _ => "🍪 Kukis Hangat (+20 Hunger)",
        };

        /// <summary>
        /// Checks whether a pet strolling on the taskbar near an active foreground window can grab
        /// the left or right outer frame of that window to climb up onto its titlebar.
        /// </summary>
        public static bool TryFindWindowSideClimbTarget(
            double petCenterX,
            double petBottomY,
            DesktopRectDip windowRect,
            double overlayWidth,
            double edgeMargin,
            double petSize,
            out int wallSide,
            out double climbX,
            out double targetTopY)
        {
            wallSide = 0;
            climbX = 0.0;
            targetTopY = 0.0;

            if (windowRect.Width < 180.0 || windowRect.Height < MinWindowParkourHeightPx)
            {
                return false;
            }

            // Titlebar must have headroom for the pet to sit on top
            if (windowRect.Top < edgeMargin + petSize * 0.65)
            {
                return false;
            }

            // Pet must currently be noticeably below the window titlebar
            if (petBottomY <= windowRect.Top + 64.0)
            {
                return false;
            }

            var minX = edgeMargin;
            var maxX = Math.Max(minX + 10.0, overlayWidth - petSize - edgeMargin);

            // Left outer wall of the window: pet climbs on the left of the frame (facing right -> wallSide = +1)
            if (windowRect.Left >= minX + petSize * 0.5 &&
                Math.Abs(petCenterX - (windowRect.Left - petSize * 0.35)) <= WindowSideProximityPx)
            {
                wallSide = 1; // window wall is to the pet's right
                climbX = Clamp(windowRect.Left - petSize * 0.72, minX, maxX);
                targetTopY = Math.Max(edgeMargin, windowRect.Top - petSize);
                return true;
            }

            // Right outer wall of the window: pet climbs on the right of the frame (facing left -> wallSide = -1)
            if (windowRect.Right <= overlayWidth - edgeMargin - petSize * 0.5 &&
                Math.Abs(petCenterX - (windowRect.Right + petSize * 0.35)) <= WindowSideProximityPx)
            {
                wallSide = -1; // window wall is to the pet's left
                climbX = Clamp(windowRect.Right - petSize * 0.28, minX, maxX);
                targetTopY = Math.Max(edgeMargin, windowRect.Top - petSize);
                return true;
            }

            return false;
        }

        /// <summary>
        /// Finds an adjacent monitor directly to the left (<paramref name="exitSide"/> &lt; 0)
        /// or right (<paramref name="exitSide"/> &gt; 0) of <paramref name="currentIndex"/>.
        /// </summary>
        public static bool TryFindAdjacentMonitor(
            DesktopRectDip[] monitors,
            int currentIndex,
            int exitSide,
            out int nextIndex)
        {
            nextIndex = -1;
            if (monitors == null || monitors.Length < 2 || currentIndex < 0 || currentIndex >= monitors.Length)
            {
                return false;
            }

            var cur = monitors[currentIndex];
            var curCenterY = (cur.Top + cur.Bottom) * 0.5;
            var bestScore = double.MaxValue;

            for (var i = 0; i < monitors.Length; i++)
            {
                if (i == currentIndex) continue;
                var cand = monitors[i];

                // Must share vertical overlap so stacked-only monitors aren't treated as side neighbors
                var verticalOverlap = Math.Min(cur.Bottom, cand.Bottom) - Math.Max(cur.Top, cand.Top);
                if (verticalOverlap < 80.0) continue;

                double gap;
                if (exitSide < 0)
                {
                    // Looking for a monitor to the LEFT of current
                    if (cand.Right > cur.Left + 48.0) continue;
                    gap = Math.Abs(cur.Left - cand.Right);
                }
                else
                {
                    // Looking for a monitor to the RIGHT of current
                    if (cand.Left < cur.Right - 48.0) continue;
                    gap = Math.Abs(cand.Left - cur.Right);
                }

                if (gap > 160.0) continue;

                var candCenterY = (cand.Top + cand.Bottom) * 0.5;
                var score = gap + Math.Abs(candCenterY - curCenterY) * 0.25;
                if (score < bestScore)
                {
                    bestScore = score;
                    nextIndex = i;
                }
            }

            return nextIndex >= 0;
        }

        /// <summary>
        /// Steps a gently fluttering falling desktop snack downward.
        /// </summary>
        public static void StepFallingSnack(
            double x,
            double y,
            double age,
            double swayPhase,
            double dt,
            double minX,
            double maxX,
            out double nextX,
            out double nextY,
            out double spinAngleDeg)
        {
            var clampedDt = Clamp(dt, 0.0, 0.08);
            var swayVx = Math.Cos(age * SnackSwayFreqRadPerSec + swayPhase) * SnackSwayAmplitudePxPerSec;
            nextX = Clamp(x + swayVx * clampedDt, minX, Math.Max(minX, maxX));
            nextY = y + SnackFallSpeedPxPerSec * clampedDt;
            spinAngleDeg = Math.Sin(age * SnackSwayFreqRadPerSec + swayPhase) * 24.0;
        }

        /// <summary>
        /// Checks if a pet's feet are landing on/stepping onto the taskbar mini-trampoline pad.
        /// </summary>
        public static bool IsHittingTrampoline(
            double petCenterX,
            double petBottomY,
            double trampolineLeftX,
            double floorY)
        {
            var padRight = trampolineLeftX + TrampolinePadWidthPx;
            if (petCenterX < trampolineLeftX + 6.0 || petCenterX > padRight - 6.0)
            {
                return false;
            }

            return petBottomY >= floorY - TrampolinePadHeightPx - 8.0 &&
                   petBottomY <= floorY + 12.0;
        }

        /// <summary>
        /// Computes launch velocity when bouncing off the taskbar mini-trampoline.
        /// </summary>
        public static void ComputeTrampolineLaunch(
            double currentDir,
            double randomFactor,
            out double vx,
            out double vy)
        {
            var r = Clamp(randomFactor, 0.0, 1.0);
            var dir = currentDir >= 0 ? 1.0 : -1.0;
            vx = dir * (110.0 + r * 95.0);
            vy = -(560.0 + r * 110.0);
        }

        /// <summary>
        /// Computes gentle butterfly/firefly sinusoidal drift position.
        /// </summary>
        public static void StepCozyCritter(
            double x,
            double baseY,
            double dir,
            double age,
            double dt,
            out double nextX,
            out double nextY,
            out double tiltDeg)
        {
            var clampedDt = Clamp(dt, 0.0, 0.08);
            var speed = 72.0;
            nextX = x + dir * speed * clampedDt;
            nextY = baseY + Math.Sin(age * 3.4) * 28.0 + Math.Cos(age * 1.7) * 12.0;
            tiltDeg = Math.Cos(age * 3.4) * 16.0;
        }

        private static double Clamp(double value, double min, double max)
        {
            return value < min ? min : (value > max ? max : value);
        }
    }
}
