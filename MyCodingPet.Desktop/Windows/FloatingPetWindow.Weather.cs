using System;
using MyCodingPet.Desktop.Services;
using MyCodingPet.Services;

namespace MyCodingPet.Desktop.Windows
{
    /// <summary>
    /// Desktop v4.0 Phase 4.5 opt-in weather overlay emitter (default OFF).
    /// Reuses the zero-GC PetParticleSystem pool for rain, snow, sakura petals, and autumn leaves,
    /// and computes lateral wind drift passed to gliding pets.
    /// </summary>
    public partial class FloatingPetWindow
    {
        private double _nextWeatherEmitSec;
        private double _nextStormFlashCheckSec = 18.0;
        private double _nextWeatherSnapshotSec = -1.0;
        private volatile bool _weatherCacheDirty = true;
        private DesktopWeatherSnapshot _cachedWeatherSnap;

        private void OnWeatherUpdated(object? sender, EventArgs e)
        {
            _weatherCacheDirty = true;
        }

        private void InvalidateWeatherSnapshotCache()
        {
            _weatherCacheDirty = true;
        }

        private void StepDesktopWeather(
            double now,
            double overlayWidth,
            double floorY,
            bool reducedMotion,
            out ActiveWeatherVisual visual,
            out double windDrift)
        {
            if (_weatherCacheDirty || now >= _nextWeatherSnapshotSec)
            {
                _weatherCacheDirty = false;
                _cachedWeatherSnap = DesktopWeatherService.GetCurrentSnapshot();
                _nextWeatherSnapshotSec = now + 1.5;
            }
            var snap = _cachedWeatherSnap;
            visual = snap.Visual;
            windDrift = 0.0;

            if (visual == ActiveWeatherVisual.None || visual == ActiveWeatherVisual.Clear)
            {
                return;
            }

            windDrift = DesktopWeatherLogic.ComputeWindDriftPxPerSec(visual, snap.WindSpeedKmh, now);

            var state = DesktopPetStore.State;
            if (state.LowPowerMode || state.FocusShieldEnabled || reducedMotion || DesktopPetStore.IsQuietFocus)
            {
                return;
            }

            if (now < _nextWeatherEmitSec)
            {
                return;
            }

            var spawnX = EdgeMargin + _rng.NextDouble() * Math.Max(80.0, overlayWidth - EdgeMargin * 2.0);
            var topY = Math.Max(EdgeMargin, floorY - 260.0 - _rng.NextDouble() * 140.0);

            switch (visual)
            {
                case ActiveWeatherVisual.Storm:
                    _nextWeatherEmitSec = now + 0.14;
                    _particles.EmitRainDrop(spawnX, topY, windVx: windDrift - 24.0);
                    if (now >= _nextStormFlashCheckSec)
                    {
                        _nextStormFlashCheckSec = now + 16.0 + _rng.NextDouble() * 18.0;
                        _particles.EmitZap(spawnX, Math.Max(EdgeMargin + 16.0, topY), 2);
                    }
                    break;

                case ActiveWeatherVisual.Rain:
                    _nextWeatherEmitSec = now + 0.22;
                    _particles.EmitRainDrop(spawnX, topY, windVx: windDrift - 14.0);
                    break;

                case ActiveWeatherVisual.Snow:
                    _nextWeatherEmitSec = now + 0.36;
                    _particles.EmitSnowflake(spawnX, topY, windVx: windDrift);
                    break;

                case ActiveWeatherVisual.Sakura:
                    _nextWeatherEmitSec = now + 0.42;
                    _particles.EmitSakuraPetal(spawnX, topY, windVx: windDrift);
                    break;

                case ActiveWeatherVisual.Autumn:
                    _nextWeatherEmitSec = now + 0.42;
                    _particles.EmitAutumnLeaf(spawnX, topY, windVx: windDrift);
                    break;

                case ActiveWeatherVisual.Windy:
                    _nextWeatherEmitSec = now + 0.65;
                    _particles.EmitLeaves(spawnX, topY + 60.0, 1);
                    break;
            }
        }
    }
}
