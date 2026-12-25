using System;
using System.Windows;
using System.Windows.Input;
using MyCodingPet.Desktop.Services;
using MyCodingPet.Services;
using MyCodingPet.Visuals;
using FormsScreen = System.Windows.Forms.Screen;

namespace MyCodingPet.Desktop.Windows
{
    /// <summary>
    /// Desktop v4.0 Phase 1.5 &amp; Phase 2 host engine:
    /// Laser Pointer chase mode, falling Snack mid-air catch, Taskbar Mini-Trampoline prop,
    /// Cozy Butterfly/Firefly micro-events, and Seamless Multi-Monitor Roaming.
    /// </summary>
    public partial class FloatingPetWindow
    {
        private const int VK_ESCAPE = 0x1B;
        private const double DesktopSnackDiameter = 26.0;

        // Laser Pointer state
        private bool _laserActive;
        private double _laserX;
        private double _laserY;

        // Falling Snack state
        private bool _snackActive;
        private DesktopSnackKind _snackKind = DesktopSnackKind.Cookie;
        private double _snackX;
        private double _snackY;
        private double _snackAge;
        private double _snackSwayPhase;

        // Taskbar Mini-Trampoline state
        private double _trampolineXRatio = 0.28;
        private double _trampolineLeftX = 180.0;
        private Spring1D _trampolineSquishSpring = new Spring1D(1.0);
        private double _lastTrampolineBounceSec = -10.0;

        // Cozy Critter (Butterfly / Firefly) state
        private bool _critterActive;
        private double _critterX;
        private double _critterBaseY;
        private double _critterY;
        private double _critterDir = 1.0;
        private double _critterAge;
        private double _nextCritterSpawnSec = 32.0;

        // Seamless Multi-Monitor Roaming cooldown
        private double _lastMonitorCrossSec = -10.0;

        public bool IsLaserPointerActive => _laserActive;

        public void ToggleLaserPointer()
        {
            SetLaserPointer(!_laserActive);
        }

        public void SetLaserPointer(bool enabled)
        {
            if (_isClosed) return;
            if (enabled && (!IsVisible || !DesktopPetStore.State.Enabled || DesktopPetStore.State.FocusShieldEnabled))
            {
                enabled = false;
            }

            var changed = _laserActive != enabled;
            _laserActive = enabled;
            DesktopLaserDot.Visibility = enabled ? Visibility.Visible : Visibility.Collapsed;

            if (enabled)
            {
                _laserX = _hasCursorPosition ? _lastMouseX : OverlayWidth * 0.5;
                _laserY = _hasCursorPosition ? _lastMouseY : Math.Max(EdgeMargin, FloorY - 110.0);
                DesktopLaserPos.X = _laserX - 12.0;
                DesktopLaserPos.Y = _laserY - 12.0;

                for (var i = 0; i < _agents.Count; i++)
                {
                    _agents[i].WakeForToy();
                }

                if (changed && _agents.Count > 0)
                {
                    _agents[0].ShowBubble("🔴 Laser Pointer: ON! (Esc untuk matikan)");
                }
            }
            else if (changed && _agents.Count > 0 && IsVisible && DesktopPetStore.State.Enabled && !DesktopPetStore.State.FocusShieldEnabled)
            {
                _agents[0].ShowBubble("🔴 Laser Pointer: OFF ✨");
            }
        }

        public void DropDesktopSnack(DesktopSnackKind kind, double? startX = null)
        {
            if (_isClosed || !IsVisible || !DesktopPetStore.State.Enabled)
            {
                return;
            }

            var width = OverlayWidth;
            var minX = EdgeMargin + 36.0;
            var maxX = Math.Max(minX + 20.0, width - EdgeMargin - DesktopSnackDiameter - 36.0);

            _snackKind = kind;
            _snackX = startX.HasValue
                ? PetMotionMath.Clamp(startX.Value, minX, maxX)
                : minX + (maxX - minX) * (0.18 + _rng.NextDouble() * 0.64);
            _snackY = EdgeMargin + 12.0;
            _snackAge = 0.0;
            _snackSwayPhase = _rng.NextDouble() * Math.PI * 2.0;
            _snackActive = true;

            DesktopSnackItem.Text = DesktopToyAndParkourMath.SnackEmoji(kind);
            DesktopSnackPos.X = _snackX;
            DesktopSnackPos.Y = _snackY;
            DesktopSnackRotate.Angle = 0.0;
            DesktopSnackItem.Visibility = Visibility.Visible;

            if (!DesktopPetStore.State.FocusShieldEnabled)
            {
                _particles.EmitSparkles(_snackX + DesktopSnackDiameter * 0.5, _snackY + DesktopSnackDiameter * 0.5, 4);
            }

            for (var i = 0; i < _agents.Count; i++)
            {
                _agents[i].WakeForToy();
            }
        }

        public bool TryCrossToAdjacentMonitor(int exitSide)
        {
            if (_isClosed || !DesktopPetStore.State.DesktopAutoMultiMonitorRoaming)
            {
                return false;
            }

            var now = _clock.Elapsed.TotalSeconds;
            if (now - _lastMonitorCrossSec < 3.5)
            {
                return false;
            }

            var screens = FormsScreen.AllScreens;
            if (screens == null || screens.Length < 2)
            {
                return false;
            }

            var rects = new DesktopRectDip[screens.Length];
            for (var i = 0; i < screens.Length; i++)
            {
                var b = screens[i].WorkingArea;
                rects[i] = new DesktopRectDip(b.Left, b.Top, b.Right, b.Bottom);
            }

            if (!DesktopToyAndParkourMath.TryFindAdjacentMonitor(rects, TargetMonitorIndex, exitSide, out var nextIdx))
            {
                return false;
            }

            _lastMonitorCrossSec = now;
            SetTargetMonitor(nextIdx);

            // Position party near the entry edge facing inward so the transition feels seamless!
            var enterFromLeft = exitSide > 0; // exited right -> enter left of next monitor
            var w = OverlayWidth;
            var floorY = FloorY;
            for (var i = 0; i < _agents.Count; i++)
            {
                var offset = i * 44.0;
                var startX = enterFromLeft
                    ? EdgeMargin + 10.0 + offset
                    : Math.Max(EdgeMargin, w - _agents[i].Size - EdgeMargin - 10.0 - offset);
                _agents[i].EnterFromMonitorEdge(startX, floorY, enterFromLeft ? 1.0 : -1.0);
            }

            if (_agents.Count > 0 && !DesktopPetStore.State.FocusShieldEnabled)
            {
                _agents[0].ShowBubble($"🖥 Nyebrang ke {CurrentMonitorLabel}! ✨");
            }
            return true;
        }

        private void ClearToyboxItems()
        {
            _laserActive = false;
            DesktopLaserDot.Visibility = Visibility.Collapsed;

            ClearDesktopSnack();

            _critterActive = false;
            DesktopCozyCritter.Visibility = Visibility.Collapsed;

            DesktopTrampolinePad.Visibility = Visibility.Collapsed;
        }

        private void ClearDesktopSnack()
        {
            _snackActive = false;
            DesktopSnackItem.Visibility = Visibility.Collapsed;
        }

        private void SyncTrampolineLayout(double overlayWidth, double floorY)
        {
            var show = DesktopPetStore.State.Enabled &&
                       IsVisible &&
                       DesktopPetStore.State.DesktopTrampolineEnabled &&
                       !DesktopPetStore.State.FocusShieldEnabled;

            DesktopTrampolinePad.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            if (!show) return;

            var minX = EdgeMargin + 36.0;
            var maxX = Math.Max(minX + 10.0, overlayWidth - DesktopToyAndParkourMath.TrampolinePadWidthPx - EdgeMargin - 36.0);
            _trampolineLeftX = PetMotionMath.Clamp(overlayWidth * _trampolineXRatio, minX, maxX);
            TrampolinePos.X = _trampolineLeftX;
            TrampolinePos.Y = Math.Max(EdgeMargin, floorY - DesktopToyAndParkourMath.TrampolinePadHeightPx + 1.0);
        }

        private void DesktopTrampolinePad_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            // Cycle trampoline position across left / center / right of taskbar
            _trampolineXRatio = _trampolineXRatio < 0.35
                ? 0.50
                : _trampolineXRatio < 0.65
                    ? 0.72
                    : 0.24;
            _trampolineSquishSpring.Impulse(-4.0);
            SyncTrampolineLayout(OverlayWidth, FloorY);
            if (_agents.Count > 0)
            {
                _agents[0].ShowBubble("🎪 Trampolin dipindah!");
            }
        }

        private void StepToyboxAndEvents(double now, double dt, double overlayWidth, double floorY, bool reducedMotion)
        {
            // Disable laser on Escape key or Focus Shield
            if (_laserActive)
            {
                var escDown = (GetAsyncKeyState(VK_ESCAPE) & 0x8000) != 0;
                if (escDown || DesktopPetStore.State.FocusShieldEnabled)
                {
                    SetLaserPointer(false);
                }
                else if (_hasCursorPosition)
                {
                    _laserX = PetMotionMath.Damp(_laserX, _lastMouseX, 28.0, dt);
                    _laserY = PetMotionMath.Damp(_laserY, _lastMouseY, 28.0, dt);
                    DesktopLaserPos.X = _laserX - 12.0;
                    DesktopLaserPos.Y = _laserY - 12.0;
                }
            }

            // Step falling snack
            if (_snackActive)
            {
                _snackAge += dt;
                var minX = EdgeMargin + 12.0;
                var maxX = Math.Max(minX + 10.0, overlayWidth - DesktopSnackDiameter - EdgeMargin - 12.0);
                DesktopToyAndParkourMath.StepFallingSnack(
                    _snackX,
                    _snackY,
                    _snackAge,
                    _snackSwayPhase,
                    dt,
                    minX,
                    maxX,
                    out _snackX,
                    out _snackY,
                    out var spinAngle);

                DesktopSnackPos.X = _snackX;
                DesktopSnackPos.Y = _snackY;
                DesktopSnackRotate.Angle = spinAngle;

                if (_snackY + DesktopSnackDiameter >= floorY + 2.0)
                {
                    // Missed snack gently puffs away on taskbar
                    if (!DesktopPetStore.State.LowPowerMode && !DesktopPetStore.State.FocusShieldEnabled)
                    {
                        _particles.EmitDust(_snackX + DesktopSnackDiameter * 0.5, floorY - 4.0, 3);
                    }
                    ClearDesktopSnack();
                }
            }

            // Step taskbar mini-trampoline pad spring & bounce checks
            SyncTrampolineLayout(overlayWidth, floorY);
            if (DesktopTrampolinePad.Visibility == Visibility.Visible)
            {
                var sy = PetMotionMath.Clamp(_trampolineSquishSpring.Step(1.0, 290.0, 14.0, dt), 0.52, 1.32);
                TrampolineSquish.ScaleY = sy;
                TrampolineSquish.ScaleX = PetMotionMath.Clamp(2.0 - sy, 0.78, 1.30);

                if (now - _lastTrampolineBounceSec >= 0.45)
                {
                    for (var i = 0; i < _agents.Count; i++)
                    {
                        var agent = _agents[i];
                        if (!agent.CanUseTrampoline) continue;

                        if (DesktopToyAndParkourMath.IsHittingTrampoline(
                                agent.CenterX,
                                agent.Top + agent.Size,
                                _trampolineLeftX,
                                floorY))
                        {
                            _lastTrampolineBounceSec = now;
                            _trampolineSquishSpring.Impulse(-7.5);
                            if (!DesktopPetStore.State.LowPowerMode)
                            {
                                _particles.EmitSparkles(_trampolineLeftX + DesktopToyAndParkourMath.TrampolinePadWidthPx * 0.5, floorY - 18.0, 6);
                            }

                            DesktopSoundService.PlayBounce();
                            var leveled = DesktopPetStore.RecordTrampolineBounce(out var rewarded);
                            agent.LaunchFromTrampoline(now, leveled, rewarded);
                            break;
                        }
                    }
                }
            }

            // Step cozy critter micro-event (daytime butterfly / nighttime firefly)
            StepCozyCritter(now, dt, overlayWidth, floorY, reducedMotion);
        }

        private void CheckDesktopSnackCatch()
        {
            if (!_snackActive) return;

            var snackCenterX = _snackX + DesktopSnackDiameter * 0.5;
            var snackCenterY = _snackY + DesktopSnackDiameter * 0.5;

            for (var i = 0; i < _agents.Count; i++)
            {
                var agent = _agents[i];
                if (!agent.CanCatchSnack) continue;

                var dx = agent.CenterX - snackCenterX;
                var dy = (agent.Top + agent.Size * 0.48) - snackCenterY;
                var catchRadius = agent.Size * 0.56 + 16.0;
                if ((dx * dx + dy * dy) <= catchRadius * catchRadius)
                {
                    var caughtKind = _snackKind;
                    ClearDesktopSnack();
                    var leveled = DesktopPetStore.RecordSnackCaught(caughtKind);
                    agent.OnSnackCaught(caughtKind, leveled);
                    return;
                }
            }
        }

        private void StepCozyCritter(double now, double dt, double overlayWidth, double floorY, bool reducedMotion)
        {
            var allowCritter = DesktopPetStore.State.DesktopCozyEventsEnabled &&
                               !DesktopPetStore.State.FocusShieldEnabled &&
                               !DesktopPetStore.IsQuietFocus &&
                               !DesktopPetStore.State.LowPowerMode &&
                               !reducedMotion &&
                               !_ballActive &&
                               !_laserActive;

            if (!allowCritter)
            {
                if (_critterActive)
                {
                    _critterActive = false;
                    DesktopCozyCritter.Visibility = Visibility.Collapsed;
                }
                return;
            }

            if (!_critterActive)
            {
                if (now >= _nextCritterSpawnSec)
                {
                    _critterActive = true;
                    _critterAge = 0.0;
                    _critterDir = _rng.Next(2) == 0 ? 1.0 : -1.0;
                    _critterX = _critterDir > 0 ? EdgeMargin : Math.Max(EdgeMargin, overlayWidth - 28.0);
                    _critterBaseY = Math.Max(EdgeMargin + 60.0, floorY - 135.0 - _rng.NextDouble() * 95.0);
                    _critterY = _critterBaseY;

                    var hour = DateTime.Now.Hour;
                    var isNight = hour >= 19 || hour < 6;
                    DesktopCozyCritter.Text = isNight ? "✨" : "🦋";
                    DesktopCozyCritter.Visibility = Visibility.Visible;
                }
                return;
            }

            _critterAge += dt;
            DesktopToyAndParkourMath.StepCozyCritter(
                _critterX,
                _critterBaseY,
                _critterDir,
                _critterAge,
                dt,
                out _critterX,
                out _critterY,
                out var tilt);

            CozyCritterPos.X = _critterX;
            CozyCritterPos.Y = _critterY;
            CozyCritterRotate.Angle = tilt;

            if (_critterX < -24.0 || _critterX > overlayWidth + 24.0 || _critterAge > 26.0)
            {
                _critterActive = false;
                DesktopCozyCritter.Visibility = Visibility.Collapsed;
                _nextCritterSpawnSec = now + 38.0 + _rng.NextDouble() * 34.0;
            }
        }
    }
}
