using System;
using System.Windows;
using System.Windows.Media;
using MyCodingPet.Desktop.Services;
using MyCodingPet.Services;
using MyCodingPet.Visuals;

namespace MyCodingPet.Desktop.Windows
{
    /// <summary>
    /// Desktop v4.0 Phase 4 enhancements for FocusDashboardWindow:
    /// Real-time Dawn/Day/Sunset/Night sky tint, Rain/Fireplace visual ambience particles,
    /// interactive pet visits to equipped 2.5D Room Decor props, AI Rubber Duck launch,
    /// and on-demand GitHub Releases update check.
    /// </summary>
    public partial class FocusDashboardWindow
    {
        private static readonly Brush DawnSkyOverlayBrush = CreateWeatherWash(Color.FromArgb(62, 245, 194, 231), Color.FromArgb(42, 250, 179, 135));
        private static readonly Brush DaySkyOverlayBrush = CreateWeatherWash(Color.FromArgb(38, 137, 220, 235), Color.FromArgb(0, 137, 180, 250));
        private static readonly Brush SunsetSkyOverlayBrush = CreateWeatherWash(Color.FromArgb(68, 250, 179, 135), Color.FromArgb(52, 243, 139, 168));
        private static readonly Brush NightSkyOverlayBrush = CreateWeatherWash(Color.FromArgb(72, 17, 17, 27), Color.FromArgb(44, 49, 50, 68));
        private static readonly Brush FireplaceGlowBrush = CreateWeatherWash(Color.FromArgb(58, 250, 179, 135), Color.FromArgb(0, 243, 139, 168));

        private double _nextWeatherRefreshSec;
        private double _nextWeatherParticleSec;
        private double _nextDecorVisitSec = 14.0;
        private bool _decorVisitWalking;
        private double _decorVisitTargetX;
        private double _decorVisitPauseUntilSec;
        private RoomDecor _decorVisitProp = RoomDecor.Monstera;
        private string? _pendingUpdateReleaseUrl;

        private static Brush CreateWeatherWash(Color top, Color bottom)
        {
            var grad = new LinearGradientBrush(top, bottom, new Point(0.5, 0), new Point(0.5, 1));
            grad.Freeze();
            return grad;
        }

        private void OnWeatherUpdated(object? sender, EventArgs e)
        {
            if (_isCleanedUp) return;
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (!_isCleanedUp)
                    {
                        RefreshDynamicSkyAndWeather(_clock.Elapsed.TotalSeconds);
                    }
                }));
                return;
            }

            RefreshDynamicSkyAndWeather(_clock.Elapsed.TotalSeconds);
        }

        private void RefreshDynamicSkyAndWeather(double now)
        {
            var state = DesktopPetStore.State;
            var ambience = FocusAmbienceService.Mode;

            if (!state.DesktopDynamicSkyEnabled)
            {
                DynamicSkyOverlay.Opacity = 0.0;
                StageWeatherBadge.Visibility = Visibility.Collapsed;
                return;
            }

            var slot = RoomWeatherAndUpdateLogic.GetTimeOfDaySlot(DateTime.Now.Hour);
            if (ambience == FocusAmbienceMode.CozyFireplace)
            {
                DynamicSkyOverlay.Background = FireplaceGlowBrush;
                DynamicSkyOverlay.Opacity = 0.85 + Math.Sin(now * 6.0) * 0.12;
            }
            else
            {
                DynamicSkyOverlay.Background = slot switch
                {
                    TimeOfDaySlot.Dawn => DawnSkyOverlayBrush,
                    TimeOfDaySlot.Day => DaySkyOverlayBrush,
                    TimeOfDaySlot.Sunset => SunsetSkyOverlayBrush,
                    _ => NightSkyOverlayBrush,
                };
                DynamicSkyOverlay.Opacity = 0.90;
            }

            var weatherSnap = DesktopWeatherService.GetCurrentSnapshot();
            var weatherTag = weatherSnap.Mode != DesktopWeatherMode.Off && weatherSnap.Visual != ActiveWeatherVisual.None
                ? $" · {DesktopWeatherLogic.VisualSummaryLabel(weatherSnap.Visual, weatherSnap.TemperatureC)}"
                : string.Empty;
            var ambienceTag = ambience switch
            {
                FocusAmbienceMode.SoftRain when weatherSnap.Mode == DesktopWeatherMode.Off => " · 🌧 Hujan",
                FocusAmbienceMode.CozyFireplace => " · 🔥 Perapian",
                FocusAmbienceMode.SoftLoFiHum => " · 🌙 Lo-Fi",
                FocusAmbienceMode.BrownNoise => " · 🌊 Ombak",
                _ => string.Empty,
            };
            StageWeatherBadgeText.Text = RoomWeatherAndUpdateLogic.TimeOfDayLabel(slot) + weatherTag + ambienceTag;
            StageWeatherBadge.Visibility = Visibility.Visible;
        }

        private bool StepStageWeatherAndDecorVisit(double now, double dt, double maxX, FocusPhase focusPhase)
        {
            var state = DesktopPetStore.State;

            if (now >= _nextWeatherRefreshSec)
            {
                _nextWeatherRefreshSec = now + 8.0;
                RefreshDynamicSkyAndWeather(now);
            }
            else if (state.DesktopDynamicSkyEnabled && FocusAmbienceService.Mode == FocusAmbienceMode.CozyFireplace)
            {
                // Gentle hearth flicker when Cozy Fireplace ambience is active
                DynamicSkyOverlay.Opacity = 0.78 + Math.Sin(now * 6.5) * 0.14;
            }

            // Visual weather particles synced with Desktop Weather or Focus Ambience
            if (state.DesktopDynamicSkyEnabled &&
                !state.LowPowerMode &&
                !state.FocusShieldEnabled &&
                now >= _nextWeatherParticleSec)
            {
                var weather = DesktopWeatherService.GetCurrentSnapshot();
                var amb = FocusAmbienceService.Mode;
                var rx = 18.0 + _rng.NextDouble() * Math.Max(40.0, _stageWidth - 36.0);

                if (weather.Visual == ActiveWeatherVisual.Rain || weather.Visual == ActiveWeatherVisual.Storm || amb == FocusAmbienceMode.SoftRain)
                {
                    _nextWeatherParticleSec = now + 0.22;
                    _particles.EmitRainDrop(rx, 8.0, windVx: -22.0);
                }
                else if (weather.Visual == ActiveWeatherVisual.Snow)
                {
                    _nextWeatherParticleSec = now + 0.36;
                    _particles.EmitSnowflake(rx, 8.0, windVx: 8.0);
                }
                else if (weather.Visual == ActiveWeatherVisual.Sakura)
                {
                    _nextWeatherParticleSec = now + 0.40;
                    _particles.EmitSakuraPetal(rx, 8.0, windVx: 14.0);
                }
                else if (weather.Visual == ActiveWeatherVisual.Autumn)
                {
                    _nextWeatherParticleSec = now + 0.42;
                    _particles.EmitAutumnLeaf(rx, 8.0, windVx: 16.0);
                }
                else if (amb == FocusAmbienceMode.CozyFireplace)
                {
                    _nextWeatherParticleSec = now + 0.55;
                    var fx = 30.0 + _rng.NextDouble() * Math.Max(40.0, _stageWidth - 60.0);
                    _particles.EmitSparkles(fx, 132.0, 1);
                }
                else if (RoomWeatherAndUpdateLogic.GetTimeOfDaySlot(DateTime.Now.Hour) == TimeOfDaySlot.Night)
                {
                    // Occasional serene shooting star on clear night sky
                    _nextWeatherParticleSec = now + 11.0 + _rng.NextDouble() * 14.0;
                    _particles.EmitShootingStar(Math.Max(80.0, _stageWidth - 28.0), 14.0 + _rng.NextDouble() * 24.0);
                }
                else
                {
                    _nextWeatherParticleSec = now + 1.5;
                }
            }

            // Interactive 2.5D Room Decor Visits (only when relaxed & not focusing/shielded)
            var equipped = state.EquippedDecors;
            if (equipped == null ||
                equipped.Count == 0 ||
                state.FocusShieldEnabled ||
                focusPhase == FocusPhase.Focusing)
            {
                _decorVisitWalking = false;
                _decorVisitPauseUntilSec = 0.0;
                return false;
            }

            // Currently admiring an equipped decoration prop
            if (now < _decorVisitPauseUntilSec)
            {
                _walkPhase += dt * 0.75;
                PetBounceTransform.Y = -Math.Abs(Math.Sin(_walkPhase * 4.5)) * 2.0;
                _sprite.SetAirborneFactor(0);
                _sprite.StepMotion(_walkPhase, dt, 0.0, 1.5, airborne: false);
                return true;
            }

            // Walking toward the chosen decoration prop
            if (_decorVisitWalking)
            {
                var dx = _decorVisitTargetX - _petX;
                if (Math.Abs(dx) <= 6.0)
                {
                    _petX = _decorVisitTargetX;
                    PetBounceTransform.X = _petX;
                    _decorVisitWalking = false;
                    _decorVisitPauseUntilSec = now + 3.2;
                    _nextDecorVisitSec = now + 22.0 + _rng.NextDouble() * 18.0;

                    RoomWeatherAndUpdateLogic.GetDecorInteraction(_decorVisitProp, out _, out var speech);
                    _sprite.SetExpression(PetExpression.Happy);
                    _squashYSpring.Impulse(-3.6);
                    SetSpeech(speech);

                    if (!state.LowPowerMode)
                    {
                        switch (_decorVisitProp)
                        {
                            case RoomDecor.MiniAquarium:
                                _particles.EmitBubbles(_petX + 38, 92, 4);
                                break;
                            case RoomDecor.CornerGuitar:
                                _particles.EmitMusicNote(_petX + 38, 84);
                                break;
                            case RoomDecor.Monstera:
                                _particles.EmitLeaves(_petX + 38, 88, 3);
                                break;
                            default:
                                _particles.EmitSparkles(_petX + 38, 88, 4);
                                break;
                        }
                    }
                    return true;
                }

                _dir = dx >= 0 ? 1.0 : -1.0;
                _petX = PetMotionMath.Clamp(_petX + _dir * 48.0 * dt, 10.0, maxX);
                PetBounceTransform.X = _petX;
                _walkPhase += dt * 1.1;
                var bob = Math.Abs(Math.Sin(_walkPhase * 8.0)) * 3.5;
                PetBounceTransform.Y = -bob;
                _sprite.SetAirborneFactor(bob / 16.0);
                _sprite.StepMotion(_walkPhase, dt, 1.0, 1.3, airborne: false);
                return true;
            }

            // Schedule a new decor visit periodically
            if (now >= _nextDecorVisitSec)
            {
                _nextDecorVisitSec = now + 20.0 + _rng.NextDouble() * 16.0;
                var rawId = equipped[_rng.Next(equipped.Count)];
                if (Enum.IsDefined(typeof(RoomDecor), rawId))
                {
                    _decorVisitProp = (RoomDecor)rawId;
                    RoomWeatherAndUpdateLogic.GetDecorInteraction(_decorVisitProp, out var ratio, out _);
                    _decorVisitTargetX = PetMotionMath.Clamp(ratio * maxX, 12.0, maxX);
                    _decorVisitWalking = true;
                }
            }

            return false;
        }

        private void DynamicSkyButton_Click(object sender, RoutedEventArgs e)
        {
            DesktopPetStore.Mutate(s => s.DesktopDynamicSkyEnabled = !s.DesktopDynamicSkyEnabled);
            RefreshDynamicSkyAndWeather(_clock.Elapsed.TotalSeconds);
            SetSpeech(DesktopPetStore.State.DesktopDynamicSkyEnabled
                ? "🌤 Langit & Cuaca Dinamis ON: warna panggung ikut waktu & efek hujan/perapian Ambience!"
                : "🌤 Langit & Cuaca Dinamis OFF.");
        }

        private void OpenRubberDuckButton_Click(object sender, RoutedEventArgs e)
        {
            DesktopAppHost.OpenRubberDuck();
        }

        private async void CheckUpdateButton_Click(object sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrWhiteSpace(_pendingUpdateReleaseUrl))
            {
                DesktopUpdateService.OpenReleasePage(_pendingUpdateReleaseUrl);
                return;
            }

            CheckUpdateButton.IsEnabled = false;
            CheckUpdateButton.Content = "🔄 Mengecek...";
            SetSpeech($"🔄 Memeriksa rilis terbaru MyCodingPet Desktop (saat ini v{DesktopUpdateService.CurrentVersion})...");

            var (ok, info, message) = await DesktopUpdateService.CheckForUpdateAsync();
            if (_isCleanedUp) return;

            CheckUpdateButton.IsEnabled = true;
            if (ok && info.HasValue && info.Value.IsNewer)
            {
                _pendingUpdateReleaseUrl = info.Value.HtmlUrl;
                CheckUpdateButton.Content = $"⬆ Unduh {info.Value.TagName}";
                DesktopSoundService.PlayCoin();
            }
            else
            {
                CheckUpdateButton.Content = $"🔄 Update (v{DesktopUpdateService.CurrentVersion})";
            }
            SetSpeech(message);
        }

        private void WeatherModeButton_Click(object sender, RoutedEventArgs e)
        {
            var cur = (DesktopWeatherMode)DesktopPetStore.State.DesktopWeatherMode;
            var next = DesktopWeatherLogic.NextWeatherMode(cur);
            DesktopPetStore.Mutate(s => s.DesktopWeatherMode = (int)next);

            if (next == DesktopWeatherMode.LiveCity)
            {
                DesktopWeatherService.ForceRefreshLiveCity();
                var city = DesktopWeatherLogic.GetCityById(DesktopPetStore.State.DesktopWeatherCityId);
                SetSpeech($"🌍 Cuaca Kota ON ({city.DisplayName}) — tanpa GPS, hemat koneksi (cache 30 menit)!");
            }
            else if (next == DesktopWeatherMode.Off)
            {
                SetSpeech("🌤 Cuaca Desktop: OFF (0 koneksi jaringan & hemat daya).");
            }
            else
            {
                SetSpeech($"🌦️ Cuaca Desktop: {DesktopWeatherLogic.ModeEmoji(next)} {DesktopWeatherLogic.ModeShortLabel(next)} (Offline preset!).");
            }

            RefreshDynamicSkyAndWeather(_clock.Elapsed.TotalSeconds);
        }

        private void WeatherCityButton_Click(object sender, RoutedEventArgs e)
        {
            var nextId = DesktopWeatherLogic.NextCityId(DesktopPetStore.State.DesktopWeatherCityId);
            DesktopPetStore.Mutate(s => s.DesktopWeatherCityId = nextId);
            var city = DesktopWeatherLogic.GetCityById(nextId);

            if ((DesktopWeatherMode)DesktopPetStore.State.DesktopWeatherMode == DesktopWeatherMode.LiveCity)
            {
                DesktopWeatherService.ForceRefreshLiveCity();
                SetSpeech($"📍 Wilayah cuaca diubah ke {city.DisplayName} — memuat cuaca terbaru...");
            }
            else
            {
                SetSpeech($"📍 Wilayah cuaca diset ke {city.DisplayName} (aktif saat mode 🌍 Kota dipilih).");
            }
        }

        private void BatterySaverButton_Click(object sender, RoutedEventArgs e)
        {
            DesktopPetStore.Mutate(s => s.DesktopAutoBatterySaver = !s.DesktopAutoBatterySaver);
            SetSpeech(DesktopPetStore.State.DesktopAutoBatterySaver
                ? "🔋 Auto Hemat Baterai ON: otomatis 30 FPS saat laptop tidak dicas (default cap 60 FPS)."
                : "🔋 Auto Hemat Baterai OFF (tetap cap 60 FPS yang ringan).");
        }
    }
}
