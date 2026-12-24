using System;

namespace MyCodingPet.Services
{
    /// <summary>
    /// Pure, frame-rate-independent kinematic helpers for desktop monitor wall climbing,
    /// ceiling crawling, top-of-screen leap, and sinusoidal parachute gliding.
    /// Kept in MyCodingPet.Core so trajectories and edge conditions are unit-testable.
    /// </summary>
    public static class WallClimbGlideMath
    {
        public const double ClimbSpeedPxPerSec = 94.0;
        public const double CeilingCrawlSpeedPxPerSec = 68.0;
        public const double WallGrabMarginPx = 30.0;
        public const double MinClimbHeightPx = 110.0;
        public const double GlideTerminalVyPxPerSec = 104.0;
        public const double GlideGravityPxPerSec2 = 440.0;
        public const double GlideSwayFrequencyRadPerSec = 2.65;
        public const double GlideSwayAmplitudePxPerSec = 62.0;

        /// <summary>
        /// Computes the vertical wall rotation angle in WPF degrees so the pet's feet press
        /// against the monitor edge and its face points upward along the bezel.
        /// Left wall (-1) rotates +84 deg CW; right wall (+1) rotates -84 deg CCW.
        /// </summary>
        public static double ComputeWallTiltAngle(int wallSide)
        {
            return wallSide < 0 ? 84.0 : -84.0;
        }

        /// <summary>
        /// Computes a climb destination Y near the upper half of the monitor.
        /// <paramref name="normalizedRoll"/> in [0, 1] maps between near-top and mid-upper screen.
        /// </summary>
        public static double ComputeClimbTargetTopY(
            double edgeMargin,
            double floorY,
            double petSize,
            double normalizedRoll)
        {
            var clampedRoll = Clamp(normalizedRoll, 0.0, 1.0);
            var minTopY = Math.Max(4.0, edgeMargin);
            var maxFloorTopY = Math.Max(minTopY, floorY - petSize);
            var travelSpan = Math.Max(0.0, maxFloorTopY - minTopY);

            if (travelSpan < MinClimbHeightPx)
            {
                return minTopY;
            }

            // Target between 2% (very top) and 38% down from top edge so glides have satisfying airtime
            var desiredY = minTopY + travelSpan * (0.02 + clampedRoll * 0.36);
            return Clamp(desiredY, minTopY, Math.Max(minTopY, maxFloorTopY - MinClimbHeightPx));
        }

        /// <summary>
        /// Returns true if a pet dropped at (rx, ry) is close enough to the left or right monitor
        /// edge and sufficiently above the taskbar to grab the wall and begin climbing.
        /// </summary>
        public static bool TryDetectWallGrab(
            double rx,
            double ry,
            double overlayWidth,
            double floorY,
            double petSize,
            double edgeMargin,
            out int wallSide)
        {
            wallSide = 0;
            var maxX = Math.Max(edgeMargin, overlayWidth - petSize - edgeMargin);
            var floorTopY = Math.Max(edgeMargin, floorY - petSize);

            // Must be lifted noticeably above taskbar floor so normal low tosses still bounce on taskbar
            if (floorTopY - ry < Math.Max(42.0, petSize * 0.65))
            {
                return false;
            }

            if (rx <= edgeMargin + WallGrabMarginPx)
            {
                wallSide = -1;
                return true;
            }

            if (rx >= maxX - WallGrabMarginPx)
            {
                wallSide = 1;
                return true;
            }

            return false;
        }

        /// <summary>
        /// Computes initial leap velocity inward away from the climbed wall (plus an upward pop)
        /// before the glider opens at the apex.
        /// </summary>
        public static void ComputeLeapImpulse(
            int wallSide,
            double randomFactor,
            out double vx,
            out double vy)
        {
            var r = Clamp(randomFactor, 0.0, 1.0);
            var inwardDir = wallSide < 0 ? 1.0 : -1.0;
            vx = inwardDir * (150.0 + r * 70.0);
            vy = -(130.0 + (1.0 - r) * 35.0);
        }

        /// <summary>
        /// Advances one frame of glide kinematics: initial leap arc transitions smoothly into a
        /// gentle terminal-velocity float with sinusoidal lateral sway and pendulum body tilt.
        /// </summary>
        public static void StepGlideKinematics(
            double vx,
            double vy,
            double glideTime,
            double swayPhase,
            double dt,
            out double nextVx,
            out double nextVy,
            out double effectiveHorizontalVelocity,
            out double tiltDegrees,
            out bool canopyDeployed)
        {
            var clampedDt = Clamp(dt, 0.0, 0.08);

            // Canopy opens right after the upward leap slows near the apex
            canopyDeployed = vy >= -22.0 || glideTime >= 0.24;

            if (canopyDeployed)
            {
                // Smoothly damp vertical speed toward cozy terminal glide velocity
                var dampFactor = 1.0 - Math.Exp(-5.2 * clampedDt);
                nextVy = vy + (GlideTerminalVyPxPerSec - vy) * dampFactor;

                // Decay initial horizontal leap momentum gently while sinusoidal air currents take over
                var drag = Math.Exp(-1.65 * clampedDt);
                nextVx = vx * drag;

                var swayVx = Math.Cos(glideTime * GlideSwayFrequencyRadPerSec + swayPhase) * GlideSwayAmplitudePxPerSec;
                effectiveHorizontalVelocity = nextVx + swayVx;
                tiltDegrees = Clamp(effectiveHorizontalVelocity * 0.14, -18.0, 18.0);
            }
            else
            {
                // Brief initial leap arc before parachute pops open
                nextVy = vy + GlideGravityPxPerSec2 * clampedDt;
                nextVx = vx;
                effectiveHorizontalVelocity = nextVx;
                tiltDegrees = Clamp(nextVx * 0.08, -20.0, 20.0);
            }
        }

        private static double Clamp(double value, double min, double max)
        {
            return value < min ? min : (value > max ? max : value);
        }
    }
}
