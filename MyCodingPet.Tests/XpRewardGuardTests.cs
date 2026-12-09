using System;
using MyCodingPet.Services;
using Xunit;

namespace MyCodingPet.Tests
{
    public sealed class XpRewardGuardTests
    {
        [Fact]
        public void SaveCooldown_BlocksRapidCtrlSOnSameFileAndRespectsGlobalCooldown()
        {
            var guard = new XpRewardGuard(
                perFileSaveCooldown: TimeSpan.FromSeconds(90),
                globalSaveCooldown: TimeSpan.FromSeconds(15));

            var t0 = new DateTime(2026, 12, 9, 10, 0, 0, DateTimeKind.Utc);

            Assert.True(guard.CanRewardSave("Program.cs", t0));
            // Same file 5s later -> blocked
            Assert.False(guard.CanRewardSave("Program.cs", t0.AddSeconds(5)));
            // Different file 5s later -> blocked by global cooldown
            Assert.False(guard.CanRewardSave("Helper.cs", t0.AddSeconds(5)));
            // Different file 20s later -> allowed
            Assert.True(guard.CanRewardSave("Helper.cs", t0.AddSeconds(20)));
            // First file 50s later -> still blocked by 90s per-file cooldown
            Assert.False(guard.CanRewardSave("Program.cs", t0.AddSeconds(50)));
            // First file 95s later -> allowed
            Assert.True(guard.CanRewardSave("Program.cs", t0.AddSeconds(95)));
        }

        [Fact]
        public void BuildGuard_IgnoresCleanAndAllowsOneRewardPerBuildSession()
        {
            var guard = new XpRewardGuard();

            // Clean action must never reward
            guard.NotifyBuildStarted(isCleanAction: true);
            Assert.False(guard.CanRewardBuildCompletion(isCleanAction: true));
            Assert.False(guard.CanRewardBuildCompletion(isCleanAction: false));

            // Normal build rewards once and ignores duplicate completion
            guard.NotifyBuildStarted(isCleanAction: false);
            Assert.True(guard.CanRewardBuildCompletion());
            Assert.False(guard.CanRewardBuildCompletion());

            // Completion without a prior build start is ignored
            Assert.False(guard.CanRewardBuildCompletion());
        }
    }
}
