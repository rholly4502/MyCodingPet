using System;
using System.Collections.Generic;

namespace MyCodingPet.Services
{
    /// <summary>
    /// Guards XP and activity rewards against accidental or intentional farming
    /// (rapid Ctrl+S spam, Clean actions, and duplicate build completion events).
    /// </summary>
    public sealed class XpRewardGuard
    {
        private readonly TimeSpan _perFileSaveCooldown;
        private readonly TimeSpan _globalSaveCooldown;
        private readonly Dictionary<string, DateTime> _lastFileRewardsUtc = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);

        private DateTime _lastGlobalSaveRewardUtc = DateTime.MinValue;
        private bool _buildSessionActive;
        private bool _buildSessionRewarded;

        public XpRewardGuard(TimeSpan? perFileSaveCooldown = null, TimeSpan? globalSaveCooldown = null)
        {
            _perFileSaveCooldown = perFileSaveCooldown ?? TimeSpan.FromSeconds(90);
            _globalSaveCooldown = globalSaveCooldown ?? TimeSpan.FromSeconds(15);
        }

        public bool CanRewardSave(string? filePath, DateTime utcNow)
        {
            if (_lastGlobalSaveRewardUtc != DateTime.MinValue &&
                (utcNow - _lastGlobalSaveRewardUtc) < _globalSaveCooldown)
            {
                return false;
            }

            var key = string.IsNullOrWhiteSpace(filePath)
                ? "default"
                : filePath!.Trim().ToLowerInvariant();

            if (_lastFileRewardsUtc.TryGetValue(key, out var lastFileUtc) &&
                (utcNow - lastFileUtc) < _perFileSaveCooldown)
            {
                return false;
            }

            _lastGlobalSaveRewardUtc = utcNow;
            _lastFileRewardsUtc[key] = utcNow;
            return true;
        }

        public void NotifyBuildStarted(bool isCleanAction)
        {
            _buildSessionActive = !isCleanAction;
            _buildSessionRewarded = false;
        }

        public bool CanRewardBuildCompletion(bool isCleanAction = false)
        {
            if (isCleanAction || !_buildSessionActive || _buildSessionRewarded)
            {
                return false;
            }

            _buildSessionRewarded = true;
            _buildSessionActive = false;
            return true;
        }

        public void Reset()
        {
            _lastFileRewardsUtc.Clear();
            _lastGlobalSaveRewardUtc = DateTime.MinValue;
            _buildSessionActive = false;
            _buildSessionRewarded = false;
        }
    }
}
