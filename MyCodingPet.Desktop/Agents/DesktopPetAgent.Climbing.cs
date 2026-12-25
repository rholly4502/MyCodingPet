using System;
using System.Windows.Media;
using MyCodingPet.Desktop.Services;
using MyCodingPet.Services;
using MyCodingPet.Visuals;

namespace MyCodingPet.Desktop.Agents
{
    /// <summary>
    /// Wall-climbing, ceiling-crawling, top-of-screen perching, and parachute-gliding behaviors
    /// for DesktopPetAgent (Phase 1 of Desktop v4.0 "Living Desktop World").
    /// </summary>
    internal sealed partial class DesktopPetAgent
    {
        private static readonly string[] ClimbStartQuips =
        {
            "Ayo manjat! 🧗",
            "Naik ke atas yuk! ✨",
            "Mode Spider-Pet aktif! 🧗‍♂️",
        };

        private static readonly string[] TopPerchQuips =
        {
            "Wah tinggi banget! 🌤",
            "Siap melayang turun! 🪂",
            "Pemandangan dari atas keren! ✨",
        };

        private static readonly string[] GlideQuips =
        {
            "Wheee!! Melayang santai~ 🪂",
            "Terbang pelan kayak awan ☁️✨",
            "Paragliding desktop! 🍃",
        };

        private static readonly string[] CeilingQuips =
        {
            "Jalan di langit-langit! 🙃",
            "Gravity? Apa itu? 😆",
        };

        // Wall climb & glide runtime state
        private int _climbWallSide = 1; // -1 = left monitor edge, +1 = right monitor edge
        private double _climbTargetTopY;
        private double _climbGripPauseUntilSec;
        private double _nextClimbGripPauseSec;
        private double _nextClimbStridePulseSec;
        private double _wallPerchUntilSec;
        private double _ceilingCrawlUntilSec;
        private double _nextAutoClimbAllowedSec;
        private double _glideElapsedSec;
        private double _glideSwayPhase;
        private double _nextGlideParticleSec;
        private bool _gliderCanopyActive;
        private PetGlider _activeGlideStyle = PetGlider.LeafParachute;

        /// <summary>
        /// Triggers an immediate wall climb + top leap + parachute glide on demand
        /// (e.g. from the right-click context menu or Focus Studio).
        /// </summary>
        public void TriggerWallClimbNow(int? preferredWallSide = null)
        {
            var now = _clock.Elapsed.TotalSeconds;
            _lastActivitySec = now;
            WakeUp();

            if (_mode == Mode.Dragging)
            {
                return;
            }

            if (_mode == Mode.WallClimbing || _mode == Mode.CeilingCrawling || _mode == Mode.WallPerched)
            {
                BeginLeapAndGlide(now, showQuip: true);
                return;
            }

            var overlayWidth = _owner.OverlayWidth;
            _climbWallSide = preferredWallSide.HasValue
                ? (preferredWallSide.Value < 0 ? -1 : 1)
                : (CenterX < overlayWidth * 0.5 ? -1 : 1);

            var targetX = _climbWallSide < 0
                ? EdgeMargin
                : Math.Max(EdgeMargin, overlayWidth - Size - EdgeMargin);

            _gliderLayer.ResetImmediate();
            if (Math.Abs(_rx - targetX) <= 18.0)
            {
                _rx = targetX;
                StartWallAscent(now, _climbWallSide, _owner.FloorY, announce: true);
            }
            else
            {
                _mode = Mode.ApproachingWall;
                _dir = _climbWallSide;
                _smallHopRemaining = 0.24;
                _squashYSpring.Impulse(-3.6);
                _sprite.SetExpression(PetExpression.Excited);
                _sprite.SetBadge("🧗", Color.FromRgb(166, 227, 161));
                _reactRemaining = 1.6;
                if (IsLeader)
                {
                    ShowBubble(ClimbStartQuips[_rng.Next(ClimbStartQuips.Length)]);
                }
            }
        }

        private bool TryStartAutonomousWallClimb(
            double now,
            int wallSide,
            double floorY,
            bool isLowStat,
            bool isCalmFocus,
            bool reducedMotion)
        {
            var state = DesktopPetStore.State;
            if (!state.DesktopWallClimbEnabled ||
                state.FocusShieldEnabled ||
                DesktopPetStore.IsQuietFocus ||
                isLowStat ||
                isCalmFocus ||
                reducedMotion ||
                _isHovered ||
                now < _nextAutoClimbAllowedSec)
            {
                return false;
            }

            // Ensure there is enough vertical room to climb cleanly
            if (floorY - Size - EdgeMargin < WallClimbGlideMath.MinClimbHeightPx)
            {
                return false;
            }

            // ~42% chance when reaching the left/right monitor bezel
            if (_rng.NextDouble() >= 0.42)
            {
                return false;
            }

            StartWallAscent(now, wallSide, floorY, announce: IsLeader && _rng.NextDouble() < 0.65);
            return true;
        }

        private void BeginWallClimbFromGrab(double now, int wallSide, double overlayWidth, double floorY)
        {
            _climbWallSide = wallSide < 0 ? -1 : 1;
            _rx = _climbWallSide < 0
                ? EdgeMargin
                : Math.Max(EdgeMargin, overlayWidth - Size - EdgeMargin);

            // If user dropped the pet right near the top edge, immediately perch & glide!
            var topThreshold = EdgeMargin + 36.0;
            if (_ry <= topThreshold)
            {
                _ry = EdgeMargin;
                _dir = _climbWallSide;
                _wallAngleSpring.Snap(WallClimbGlideMath.ComputeWallTiltAngle(_climbWallSide) * 0.6);
                EnterWallPerched(now, showQuip: true);
                return;
            }

            StartWallAscent(now, _climbWallSide, floorY, announce: true, customTargetTopY: Math.Min(_ry - 48.0, WallClimbGlideMath.ComputeClimbTargetTopY(EdgeMargin, floorY, Size, _rng.NextDouble() * 0.35)));
            ShowBubble("Hap! Nempel di tepi layar! 🧗");
        }

        private void StartWallAscent(
            double now,
            int wallSide,
            double floorY,
            bool announce,
            double? customTargetTopY = null)
        {
            _climbWallSide = wallSide < 0 ? -1 : 1;
            _dir = _climbWallSide;
            _mode = Mode.WallClimbing;
            _gliderLayer.ResetImmediate();
            _hop.Y = 0;

            var computedTop = WallClimbGlideMath.ComputeClimbTargetTopY(EdgeMargin, floorY, Size, _rng.NextDouble());
            _climbTargetTopY = customTargetTopY.HasValue
                ? PetMotionMath.Clamp(customTargetTopY.Value, EdgeMargin, Math.Max(EdgeMargin, _ry))
                : computedTop;

            _climbGripPauseUntilSec = 0.0;
            _nextClimbGripPauseSec = now + 1.4 + _rng.NextDouble() * 1.4;
            _nextClimbStridePulseSec = now + 0.24;
            _nextAutoClimbAllowedSec = now + 26.0 + _rng.NextDouble() * 24.0;

            _squashYSpring.Impulse(-3.8);
            _sprite.SetExpression(PetExpression.Excited);
            _sprite.SetBadge("🧗", Color.FromRgb(166, 227, 161));
            _reactRemaining = 1.6;

            if (!DesktopPetStore.State.LowPowerMode && !DesktopPetStore.State.FocusShieldEnabled)
            {
                _particles.EmitDust(CenterX, _ry + Size * 0.75, 3);
            }

            if (announce)
            {
                ShowBubble(ClimbStartQuips[_rng.Next(ClimbStartQuips.Length)]);
            }
        }

        private double StepApproachingWall(
            double now,
            double dt,
            double hopOffset,
            double overlayWidth,
            double floorY)
        {
            _ry = Math.Max(EdgeMargin, floorY - Size);
            var minX = EdgeMargin;
            var maxX = Math.Max(minX + 10.0, overlayWidth - Size - EdgeMargin);
            var targetX = _climbWallSide < 0 ? minX : maxX;

            var speed = 152.0 * _tempoScale;
            var dx = targetX - _rx;
            if (Math.Abs(dx) <= speed * dt + 4.0)
            {
                _rx = targetX;
                StartWallAscent(now, _climbWallSide, floorY, announce: false);
                return 0.0;
            }

            _dir = dx >= 0 ? 1.0 : -1.0;
            _rx = PetMotionMath.Clamp(_rx + _dir * speed * dt, minX, maxX);

            if (now >= _nextDustEmitSec && !DesktopPetStore.State.LowPowerMode)
            {
                _nextDustEmitSec = now + 0.16;
                _particles.EmitDust(_rx + (_dir > 0 ? 6.0 : Size - 6.0), _ry + Size - 6.0, 1);
            }

            _walkPhase += dt * 1.8 * _tempoScale;
            _hop.Y = hopOffset - Math.Abs(Math.Sin(_walkPhase * 9.0)) * 4.5;
            _sprite.SetAirborneFactor(0.18);
            _sprite.StepMotion(_walkPhase, dt, 1.6, 2.2, airborne: false);
            if (_trickRemaining <= 0) _sprite.AnimateRays((now + _phaseSeed) * 180.0);
            return 8.5;
        }

        private double StepWallClimbing(
            double now,
            double dt,
            double overlayWidth,
            double floorY,
            out double targetWallAngle)
        {
            var minX = EdgeMargin;
            var maxX = Math.Max(minX + 10.0, overlayWidth - Size - EdgeMargin);
            var baseWallX = _climbWallSide < 0 ? minX : maxX;
            _dir = _climbWallSide;

            // Feet press against left (+84 deg) or right (-84 deg) monitor bezel, facing upward
            targetWallAngle = WallClimbGlideMath.ComputeWallTiltAngle(_climbWallSide);

            // Occasional quick breather pause mid-climb for lively cartoon timing
            if (now < _climbGripPauseUntilSec)
            {
                _rx = baseWallX;
                _hop.Y = 0;
                _walkPhase += dt * 0.7 * _tempoScale;
                _sprite.SetAirborneFactor(0.15);
                _sprite.StepMotion(_walkPhase, dt, 0.25, 1.2, airborne: false);
                return 0.0;
            }

            if (now >= _nextClimbGripPauseSec && (_ry - _climbTargetTopY) > 90.0)
            {
                _climbGripPauseUntilSec = now + 0.24 + _rng.NextDouble() * 0.22;
                _nextClimbGripPauseSec = _climbGripPauseUntilSec + 1.8 + _rng.NextDouble() * 1.6;
                _squashYSpring.Impulse(-2.0);
                return 0.0;
            }

            var climbSpeed = WallClimbGlideMath.ClimbSpeedPxPerSec * _tempoScale;
            _ry -= climbSpeed * dt;

            // Subtle organic grip-tug oscillation against the bezel
            _walkPhase += dt * 2.1 * _tempoScale;
            var tug = Math.Sin(_walkPhase * 8.5) * 1.8;
            _rx = baseWallX - _climbWallSide * tug;
            _hop.Y = 0;

            if (now >= _nextClimbStridePulseSec)
            {
                _nextClimbStridePulseSec = now + 0.28;
                _squashYSpring.Impulse(1.9);
                if (!DesktopPetStore.State.LowPowerMode && !DesktopPetStore.State.FocusShieldEnabled)
                {
                    var dustX = _climbWallSide < 0 ? EdgeMargin + 3.0 : overlayWidth - EdgeMargin - 3.0;
                    _particles.EmitDust(dustX, _ry + Size * 0.65, 1);
                }
            }

            _sprite.SetAirborneFactor(0.25);
            _sprite.StepMotion(_walkPhase, dt, 1.65, 2.2, airborne: false);
            if (_trickRemaining <= 0) _sprite.AnimateRays((now + _phaseSeed) * 145.0);

            if (_ry <= _climbTargetTopY)
            {
                _ry = _climbTargetTopY;
                _rx = baseWallX;
                DesktopPetStore.RecordWallClimb();

                // 35% chance to crawl across the top ceiling bezel when reaching the very top
                if (_climbTargetTopY <= EdgeMargin + 22.0 &&
                    overlayWidth >= 420.0 &&
                    _rng.NextDouble() < 0.35)
                {
                    EnterCeilingCrawling(now);
                }
                else
                {
                    EnterWallPerched(now, showQuip: IsLeader && _rng.NextDouble() < 0.70);
                }
            }

            return Math.Sin(_walkPhase * 8.5) * 5.0;
        }

        private void EnterCeilingCrawling(double now)
        {
            _mode = Mode.CeilingCrawling;
            _ry = EdgeMargin;
            _dir = _climbWallSide < 0 ? 1.0 : -1.0; // crawl inward across top edge
            _ceilingCrawlUntilSec = now + 1.5 + _rng.NextDouble() * 1.8;
            _squashYSpring.Impulse(-2.8);
            _sprite.SetExpression(PetExpression.Cool);
            _sprite.SetBadge("🙃", Color.FromRgb(203, 166, 247));
            _reactRemaining = 2.0;

            if (IsLeader && _rng.NextDouble() < 0.75)
            {
                ShowBubble(CeilingQuips[_rng.Next(CeilingQuips.Length)]);
            }
        }

        private double StepCeilingCrawling(
            double now,
            double dt,
            double overlayWidth,
            out double targetWallAngle)
        {
            _ry = EdgeMargin;
            targetWallAngle = _climbWallSide < 0 ? 178.0 : -178.0;

            var minX = EdgeMargin + 24.0;
            var maxX = Math.Max(minX + 20.0, overlayWidth - Size - EdgeMargin - 24.0);
            var speed = WallClimbGlideMath.CeilingCrawlSpeedPxPerSec * _tempoScale;
            _rx = PetMotionMath.Clamp(_rx + _dir * speed * dt, minX, maxX);

            _walkPhase += dt * 1.55 * _tempoScale;
            _hop.Y = Math.Abs(Math.Sin(_walkPhase * 7.5)) * 2.4;
            _sprite.SetAirborneFactor(0.2);
            _sprite.StepMotion(_walkPhase, dt, 1.35, 1.8, airborne: false);
            if (_trickRemaining <= 0) _sprite.AnimateRays((now + _phaseSeed) * 110.0);

            if (now >= _ceilingCrawlUntilSec || _rx <= minX + 2.0 || _rx >= maxX - 2.0)
            {
                // Ready to drop & open parachute from ceiling!
                BeginLeapAndGlide(now, showQuip: IsLeader, fromCeiling: true);
            }

            return Math.Sin(_walkPhase * 7.5) * 4.0;
        }

        private void EnterWallPerched(double now, bool showQuip)
        {
            _mode = Mode.WallPerched;
            _wallPerchUntilSec = now + 0.60 + _rng.NextDouble() * 0.30;
            _hop.Y = 0;
            _squashYSpring.Impulse(-4.4);
            _sprite.SetExpression(PetExpression.Proud);
            _sprite.SetBadge("✨", Color.FromRgb(249, 226, 175));
            _reactRemaining = 1.2;

            if (!DesktopPetStore.State.LowPowerMode && !DesktopPetStore.State.FocusShieldEnabled)
            {
                _particles.EmitSparkles(CenterX, _ry + Size * 0.25, 4);
            }

            if (showQuip)
            {
                ShowBubble(TopPerchQuips[_rng.Next(TopPerchQuips.Length)]);
            }
        }

        private double StepWallPerched(
            double now,
            double dt,
            double overlayWidth,
            out double targetWallAngle)
        {
            var minX = EdgeMargin;
            var maxX = Math.Max(minX + 10.0, overlayWidth - Size - EdgeMargin);
            _rx = _climbWallSide < 0 ? minX : maxX;

            // Lean inward looking down over the edge before leaping!
            var remaining = Math.Max(0.0, _wallPerchUntilSec - now);
            var crouchWindow = remaining < 0.22;
            targetWallAngle = _climbWallSide < 0 ? 48.0 : -48.0;

            if (crouchWindow)
            {
                // Anticipation crouch just before launching off the wall
                _squashYSpring.Impulse(-1.6 * dt * 30.0);
            }

            _walkPhase += dt * 0.9 * _tempoScale;
            _sprite.SetAirborneFactor(0.15);
            _sprite.StepMotion(_walkPhase, dt, 0.0, 1.6, airborne: false);

            if (now >= _wallPerchUntilSec)
            {
                BeginLeapAndGlide(now, showQuip: IsLeader && _rng.NextDouble() < 0.70);
            }

            return _climbWallSide < 0 ? 10.0 : -10.0;
        }

        private void BeginLeapAndGlide(double now, bool showQuip, bool fromCeiling = false)
        {
            _mode = Mode.Gliding;
            _glideElapsedSec = 0.0;
            _glideSwayPhase = _rng.NextDouble() * Math.PI * 2.0;
            _nextGlideParticleSec = now + 0.35;
            _gliderCanopyActive = false;

            var selected = DesktopPetStore.State.GetGliderForSpecies(Species);
            _activeGlideStyle = PetGliderCatalog.ResolveEffectiveGlider(selected, Species);

            if (fromCeiling)
            {
                _fallVx = _dir * (85.0 + _rng.NextDouble() * 55.0);
                _fallVy = 25.0; // immediately opens canopy as pet detaches from ceiling
            }
            else
            {
                WallClimbGlideMath.ComputeLeapImpulse(_climbWallSide, _rng.NextDouble(), out _fallVx, out _fallVy);
                _dir = _fallVx >= 0 ? 1.0 : -1.0;
            }

            _hop.Y = 0;
            _squashYSpring.Impulse(4.8);
            _sprite.ImpulseSecondary(-90.0, _dir * 20.0);
            _sprite.SetExpression(PetExpression.Excited);
            _sprite.SetBadge(PetGliderCatalog.Emoji(_activeGlideStyle), Color.FromRgb(137, 220, 235));
            _reactRemaining = 2.4;

            if (!DesktopPetStore.State.LowPowerMode && !DesktopPetStore.State.FocusShieldEnabled)
            {
                _particles.EmitSparkles(CenterX, _ry + Size * 0.4, 5);
            }

            if (showQuip)
            {
                ShowBubble(GlideQuips[_rng.Next(GlideQuips.Length)]);
            }
        }

        private bool _rainUmbrellaActive;

        private void SyncRainUmbrella(bool shouldCarryUmbrella)
        {
            if (_gliderCanopyActive)
            {
                _rainUmbrellaActive = false;
                return;
            }

            if (shouldCarryUmbrella && !_rainUmbrellaActive)
            {
                _rainUmbrellaActive = true;
                _gliderLayer.SetDeployed(true, PetGlider.CozyUmbrella);
            }
            else if (!shouldCarryUmbrella && _rainUmbrellaActive)
            {
                _rainUmbrellaActive = false;
                _gliderLayer.SetDeployed(false, PetGlider.CozyUmbrella);
            }
        }

        private double StepGliding(
            double now,
            double dt,
            double overlayWidth,
            double floorY,
            double windDriftPxPerSec,
            bool isRaining,
            out double gliderSwayDeg)
        {
            _glideElapsedSec += dt;
            _rainUmbrellaActive = false;

            WallClimbGlideMath.StepGlideKinematics(
                _fallVx,
                _fallVy,
                _glideElapsedSec,
                _glideSwayPhase,
                dt,
                out _fallVx,
                out _fallVy,
                out var horizVx,
                out var tiltDeg,
                out var canopyDeployed);

            if (canopyDeployed && !_gliderCanopyActive)
            {
                _gliderCanopyActive = true;
                _gliderLayer.SetDeployed(true, _activeGlideStyle);
                _squashYSpring.Impulse(3.2);
                _sprite.SetExpression(PetExpression.Happy);
            }

            var effectiveHorizVx = horizVx + (_gliderCanopyActive ? windDriftPxPerSec : windDriftPxPerSec * 0.25);
            _rx += effectiveHorizVx * dt;
            _ry += _fallVy * dt;

            var minX = EdgeMargin;
            var maxX = Math.Max(minX + 10.0, overlayWidth - Size - EdgeMargin);
            if (_rx <= minX)
            {
                _rx = minX;
                _fallVx = Math.Abs(_fallVx) * 0.55;
            }
            else if (_rx >= maxX)
            {
                _rx = maxX;
                _fallVx = -Math.Abs(_fallVx) * 0.55;
            }

            if (_ry < EdgeMargin)
            {
                _ry = EdgeMargin;
                _fallVy = Math.Max(0.0, _fallVy);
            }

            // Gently look in the direction of horizontal float sway
            if (Math.Abs(effectiveHorizVx) > 22.0)
            {
                _dir = effectiveHorizVx >= 0 ? 1.0 : -1.0;
            }

            // Soft glider-themed ambient particles while floating down
            if (_gliderCanopyActive &&
                now >= _nextGlideParticleSec &&
                !DesktopPetStore.State.LowPowerMode &&
                !DesktopPetStore.State.FocusShieldEnabled)
            {
                _nextGlideParticleSec = now + 0.32 + _rng.NextDouble() * 0.20;
                EmitGlideTrailParticle();
            }

            _hop.Y = 0;
            _walkPhase += dt * 0.95 * _tempoScale;
            var newBottom = _ry + Size;
            var heightAboveFloor = Math.Max(0.0, floorY - newBottom);
            _sprite.SetAirborneFactor(Math.Min(1.0, Math.Max(0.35, heightAboveFloor / 90.0)));
            _sprite.StepMotion(_walkPhase, dt, 0.25, 1.7, airborne: true);
            if (_trickRemaining <= 0) _sprite.AnimateRays((now + _phaseSeed) * 115.0);

            var windBankDeg = PetMotionMath.Clamp(windDriftPxPerSec * 0.22, -12.0, 12.0);
            gliderSwayDeg = tiltDeg * 0.85 + windBankDeg;

            if (newBottom >= floorY)
            {
                _ry = Math.Max(EdgeMargin, floorY - Size);
                _fallVx = 0;
                _fallVy = 0;
                _mode = Mode.Wander;
                _gliderCanopyActive = false;
                _gliderLayer.SetDeployed(false, _activeGlideStyle);

                _squashYSpring.Impulse(-6.0);
                _sprite.ImpulseSecondary(135.0, 0.0);
                _sprite.SetAirborneFactor(0);
                _sprite.SetExpression(PetExpression.Happy);
                _sprite.ClearBadge();
                _reactRemaining = 1.4;
                _nextAutoClimbAllowedSec = now + 24.0 + _rng.NextDouble() * 24.0;

                if (!DesktopPetStore.State.FocusShieldEnabled)
                {
                    if (isRaining)
                    {
                        _particles.EmitWaterSplash(CenterX, _ry + Size - 5.0, 5);
                    }
                    else
                    {
                        _particles.EmitDust(CenterX, _ry + Size - 5.0, 4);
                    }
                    _particles.EmitSparkles(CenterX, _ry + Size * 0.3, 4);
                }

                var leveled = DesktopPetStore.RecordGlideLanded(out var rewarded);
                if (leveled)
                {
                    if (!DesktopPetStore.State.FocusShieldEnabled)
                    {
                        _particles.EmitConfetti(CenterX, _ry, 14);
                    }
                    DesktopSoundService.PlayLevelUp();
                    if (IsLeader)
                    {
                        ShowBubble($"Mendarat mulus! LEVEL UP Lv {DesktopPetStore.State.Level}! 🎉");
                    }
                }
                else if (IsLeader && rewarded)
                {
                    DesktopSoundService.PlayPat();
                    ShowBubble("Mendarat mulus! 🪂 (+6 XP, +3 🪙)");
                }

                gliderSwayDeg = 0.0;
                return 0.0;
            }

            return tiltDeg + windBankDeg * 0.35;
        }

        private void EmitGlideTrailParticle()
        {
            switch (_activeGlideStyle)
            {
                case PetGlider.LeafParachute:
                    _particles.EmitLeaves(CenterX, _ry + 4.0, 1);
                    break;
                case PetGlider.MiniJetpack:
                    _particles.EmitZap(CenterX, _ry + Size * 0.82, 1);
                    break;
                case PetGlider.PartyBalloons:
                    _particles.EmitBubbles(CenterX, _ry - 6.0, 1);
                    break;
                case PetGlider.StarWings:
                    _particles.EmitSparkles(CenterX, _ry + Size * 0.35, 2);
                    break;
                default:
                    _particles.EmitSparkles(CenterX, _ry + 6.0, 1);
                    break;
            }
        }
    }
}
