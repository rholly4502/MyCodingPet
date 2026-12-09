using System;

namespace MyCodingPet.Services
{
    /// <summary>
    /// Time abstraction for deterministic testing of daily streaks, offline decay, and XP cooldowns.
    /// </summary>
    public interface IClock
    {
        DateTime Now { get; }
        DateTime UtcNow { get; }
    }

    public sealed class SystemClock : IClock
    {
        public DateTime Now => DateTime.Now;
        public DateTime UtcNow => DateTime.UtcNow;
    }
}
