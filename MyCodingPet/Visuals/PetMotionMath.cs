using System;

namespace MyCodingPet.Visuals
{
    /// <summary>
    /// Unconditionally stable 1D damped spring with fixed micro sub-stepping
    /// so animation settles identically across 60fps, 25fps LowPower, and sleep cadences.
    /// </summary>
    internal struct Spring1D
    {
        public double Value;
        public double Velocity;

        public Spring1D(double initialValue)
        {
            Value = initialValue;
            Velocity = 0.0;
        }

        public double Step(double target, double stiffness, double damping, double dt)
        {
            var remaining = Math.Min(0.08, Math.Max(0.0, dt));
            if (remaining <= 0.0)
            {
                return Value;
            }

            const double maxSubStep = 0.016;
            const int maxSubSteps = 6;
            var steps = (int)Math.Ceiling(remaining / maxSubStep);
            if (steps < 1) steps = 1;
            if (steps > maxSubSteps) steps = maxSubSteps;

            var subDt = remaining / steps;
            for (var i = 0; i < steps; i++)
            {
                var acc = (target - Value) * stiffness - Velocity * damping;
                Velocity += acc * subDt;
                Value += Velocity * subDt;
            }

            return Value;
        }

        public void Impulse(double deltaVelocity)
        {
            Velocity += deltaVelocity;
        }

        public void Snap(double value)
        {
            Value = value;
            Velocity = 0.0;
        }
    }

    /// <summary>
    /// Frame-rate-independent damping and cartoon easing helpers inspired by traditional animation timing.
    /// </summary>
    internal static class PetMotionMath
    {
        public static double Clamp(double value, double min, double max)
        {
            return value < min ? min : (value > max ? max : value);
        }

        public static double Damp(double current, double target, double lambda, double dt)
        {
            var clampedDt = Math.Max(0.0, Math.Min(0.1, dt));
            return current + (target - current) * (1.0 - Math.Exp(-lambda * clampedDt));
        }

        public static double EaseInOutQuad(double t)
        {
            t = Clamp(t, 0.0, 1.0);
            return t < 0.5 ? 2.0 * t * t : 1.0 - Math.Pow(-2.0 * t + 2.0, 2.0) / 2.0;
        }

        public static double EaseOutCubic(double t)
        {
            t = Clamp(t, 0.0, 1.0);
            var inv = 1.0 - t;
            return 1.0 - inv * inv * inv;
        }

        public static double EaseOutBack(double t, double overshoot = 1.70158)
        {
            t = Clamp(t, 0.0, 1.0);
            var c3 = overshoot + 1.0;
            var tm1 = t - 1.0;
            return 1.0 + c3 * tm1 * tm1 * tm1 + overshoot * tm1 * tm1;
        }
    }
}
