using System;
using System.Windows.Media;
using MyCodingPet.Desktop.Services;
using MyCodingPet.Services;
using MyCodingPet.Visuals;

namespace MyCodingPet.Desktop.Agents
{
    /// <summary>
    /// Desktop v4.0 Phase 1.5 &amp; Phase 2 agent behaviors:
    /// Window side-climbing (Window Parkour), smooth glide drop from titlebar,
    /// multi-monitor edge entry, Edge Peek, Laser Pointer pounce chase,
    /// falling Snack mid-air jump catch, and Taskbar Mini-Trampoline launch-to-glide.
    /// </summary>
    internal sealed partial class DesktopPetAgent
    {
        private static readonly string[] EdgePeekQuips =
        {
            "👀 Lagi ngapain?",
            "Cilukba! 🫣",
            "Psst... istirahat sebentar yuk 👀",
            "Aku ngintip dulu ya~ ✨",
        };

        private static readonly string[] WindowParkourQuips =
        {
            "Naik ke atas jendela! 🪟🧗",
            "Parkour titlebar!! ✨",
            "Nongkrong di atas sini ah~ 🪟",
        };

        private static readonly string[] TrampolineQuips =
        {
            "BOING!! Terbang tinggi! 🎪✨",
            "Wuuuush!! Trampolin seru! 🤸",
            "Lompat tinggi terus melayang~ 🪂",
        };

        // Window Parkour state
        private int _windowClimbSide = 1;
        private double _windowClimbX;
        private double _windowClimbTargetTopY;
        private double _nextWindowParkourAllowedSec = 14.0;

        // Edge Peek state
        private int _peekWallSide = -1;
        private double _peekUntilSec;
        private double _nextPeekAllowedSec = 18.0;

        // Toybox state (Laser, Snack, Trampoline)
        private double _nextLaserPounceSec;
        private double _snackJumpVy;
        private double _trampolineCooldownUntilSec;
        private double _nextCritterHopSec;

        public bool CanCatchSnack =>
            _mode != Mode.Dragging &&
            _mode != Mode.Falling &&
            _mode != Mode.WallClimbing &&
            _mode != Mode.CeilingCrawling &&
            _mode != Mode.WallPerched &&
            _mode != Mode.WindowSideClimbing;

        public bool CanUseTrampoline =>
            _clock.Elapsed.TotalSeconds >= _trampolineCooldownUntilSec &&
            (_mode == Mode.Wander || _mode == Mode.Zoomies || _mode == Mode.Gliding || _mode == Mode.Falling);

        public void WakeForToy()
        {
            var now = _clock.Elapsed.TotalSeconds;
            _lastActivitySec = now;
            WakeUp();

            if (_mode == Mode.Dancing || _mode == Mode.ApproachingWall || _mode == Mode.EdgePeeking)
            {
                _mode = Mode.Wander;
                _trickRotate.Angle = 0;
            }
            else if (_mode == Mode.WallClimbing ||
                     _mode == Mode.CeilingCrawling ||
                     _mode == Mode.WallPerched ||
                     _mode == Mode.WindowSideClimbing)
            {
                BeginLeapAndGlide(now, showQuip: false);
                return;
            }

            _smallHopRemaining = 0.22;
            _squashYSpring.Impulse(-3.4);
            _sprite.SetExpression(PetExpression.Excited);
        }

        public void EnterFromMonitorEdge(double startX, double floorY, double inwardDir)
        {
            _gliderLayer.ResetImmediate();
            _mode = Mode.Wander;
            _dir = inwardDir >= 0 ? 1.0 : -1.0;
            _visualFlipX = _dir;
            _rx = startX;
            _ry = Math.Max(EdgeMargin, floorY - Size);
            _wallAngleSpring.Snap(0.0);
            _wallRotate.Angle = 0.0;
            _smallHopRemaining = 0.28;
            _squashYSpring.Impulse(-3.8);
            _sprite.SetExpression(PetExpression.Excited);
            _reactRemaining = 1.4;
            ApplyPositions(_owner.OverlayWidth, floorY);
        }

        public void LaunchFromTrampoline(double now, bool leveledUp, bool rewarded)
        {
            _lastActivitySec = now;
            WakeUp();
            _trampolineCooldownUntilSec = now + 2.2;
            _gliderLayer.ResetImmediate();

            DesktopToyAndParkourMath.ComputeTrampolineLaunch(_dir, _rng.NextDouble(), out _fallVx, out _fallVy);
            _mode = Mode.TrampolineLaunching;
            _trickDuration = 0.56;
            _trickRemaining = _trickDuration;
            _hop.Y = 0;
            _squashYSpring.Impulse(6.2);
            _sprite.ImpulseSecondary(-140.0, _dir * 22.0);
            _sprite.SetExpression(PetExpression.Excited);
            _sprite.SetBadge("🎪", Color.FromRgb(148, 226, 213));
            _reactRemaining = 2.0;

            DesktopSoundService.PlayPat();

            if (leveledUp)
            {
                if (!DesktopPetStore.State.FocusShieldEnabled)
                {
                    _particles.EmitConfetti(CenterX, _ry, 14);
                }
                DesktopSoundService.PlayLevelUp();
                if (IsLeader)
                {
                    ShowBubble($"BOING!! LEVEL UP Lv {DesktopPetStore.State.Level}! 🎉");
                }
            }
            else if (IsLeader)
            {
                ShowBubble(rewarded
                    ? "BOING!! Terbang tinggi! 🎪 (+6 XP, +3 🪙)"
                    : TrampolineQuips[_rng.Next(TrampolineQuips.Length)]);
            }
        }

        public void OnSnackCaught(DesktopSnackKind kind, bool leveledUp)
        {
            var now = _clock.Elapsed.TotalSeconds;
            _lastActivitySec = now;

            if (_mode == Mode.SnackJumping)
            {
                _mode = Mode.Falling;
                _fallVx = _dir * 35.0;
                _fallVy = 40.0;
                _hasBouncedOnce = true;
            }

            _smallHopRemaining = 0.30;
            _squashYSpring.Impulse(-5.2);
            _sprite.ImpulseSecondary(105.0, 0.0);
            _sprite.SetExpression(kind == DesktopSnackKind.Fish ? PetExpression.Love : PetExpression.Excited);
            _sprite.SetBadge(DesktopToyAndParkourMath.SnackEmoji(kind), Color.FromRgb(249, 226, 175));
            _reactRemaining = 2.4;

            if (!DesktopPetStore.State.FocusShieldEnabled)
            {
                if (kind == DesktopSnackKind.Fish)
                {
                    _particles.EmitHearts(CenterX, _ry, 6);
                }
                else if (kind == DesktopSnackKind.Coffee)
                {
                    _particles.EmitZap(CenterX, _ry, 6);
                }
                else
                {
                    _particles.EmitSparkles(CenterX, _ry, 6);
                }
            }

            // Coffee triggers a fun Espresso Zoomies burst once on the floor!
            if (kind == DesktopSnackKind.Coffee && _mode != Mode.Falling)
            {
                _mode = Mode.Zoomies;
                _behaviorUntilSec = now + 3.2;
            }

            if (leveledUp)
            {
                if (!DesktopPetStore.State.FocusShieldEnabled)
                {
                    _particles.EmitConfetti(CenterX, _ry, 14);
                }
                DesktopSoundService.PlayLevelUp();
                ShowBubble($"Hap! LEVEL UP Lv {DesktopPetStore.State.Level}! 🎉");
            }
            else
            {
                DesktopSoundService.PlayCatch();
                ShowBubble(kind switch
                {
                    DesktopSnackKind.Fish => "Hap! Ikan segar enak banget! 🐟 (+10 XP, +4 🪙)",
                    DesktopSnackKind.Coffee => "Hap! Espresso Zoomies!! ☕⚡ (+10 XP, +4 🪙)",
                    _ => "Hap! Kukis renyah! 🍪 (+8 XP, +3 🪙)",
                });
            }
        }

        private bool TryStartWindowSideClimb(in DesktopFrameContext ctx, bool isLowStat, bool isCalmFocus)
        {
            if (!ctx.HasWindowPerch ||
                !DesktopPetStore.State.DesktopWindowPerchEnabled ||
                DesktopPetStore.State.FocusShieldEnabled ||
                DesktopPetStore.IsQuietFocus ||
                isLowStat ||
                isCalmFocus ||
                ctx.ReducedMotion ||
                _isHovered ||
                ctx.Now < _nextWindowParkourAllowedSec)
            {
                return false;
            }

            // Only climb from taskbar floor upward onto an elevated foreground window
            if (Math.Abs(ctx.FloorY - ctx.TaskbarFloorY) > 10.0)
            {
                return false;
            }

            if (!DesktopToyAndParkourMath.TryFindWindowSideClimbTarget(
                    CenterX,
                    _ry + Size,
                    ctx.WindowRect,
                    ctx.OverlayWidth,
                    EdgeMargin,
                    Size,
                    out var wallSide,
                    out var climbX,
                    out var targetTopY))
            {
                return false;
            }

            // Must have meaningful climb distance
            if (_ry - targetTopY < 54.0)
            {
                return false;
            }

            // ~34% chance when passing a window's vertical edge
            if (_rng.NextDouble() >= 0.34)
            {
                _nextWindowParkourAllowedSec = ctx.Now + 6.0;
                return false;
            }

            _windowClimbSide = wallSide;
            _windowClimbX = climbX;
            _windowClimbTargetTopY = targetTopY;
            _nextWindowParkourAllowedSec = ctx.Now + 22.0 + _rng.NextDouble() * 18.0;
            _mode = Mode.WindowSideClimbing;
            _dir = _windowClimbSide;
            _rx = _windowClimbX;
            _hop.Y = 0;
            _squashYSpring.Impulse(-3.8);
            _sprite.SetExpression(PetExpression.Excited);
            _sprite.SetBadge("🪟", Color.FromRgb(137, 180, 250));
            _reactRemaining = 1.8;

            if (IsLeader && _rng.NextDouble() < 0.70)
            {
                ShowBubble(WindowParkourQuips[_rng.Next(WindowParkourQuips.Length)]);
            }
            return true;
        }

        private double StepWindowSideClimbing(in DesktopFrameContext ctx, out double targetWallAngle)
        {
            // If window disappeared or closed mid-climb, smoothly parachute glide down!
            if (!ctx.HasWindowPerch || !DesktopPetStore.State.DesktopWindowPerchEnabled)
            {
                targetWallAngle = 0.0;
                BeginGlideFromDrop(ctx.Now, showQuip: false);
                return 0.0;
            }

            // Keep tracking the window's live top & side edge as user may nudge it
            _windowClimbTargetTopY = Math.Max(EdgeMargin, ctx.WindowRect.Top - Size);
            var minX = EdgeMargin;
            var maxX = Math.Max(minX + 10.0, ctx.OverlayWidth - Size - EdgeMargin);
            var liveClimbX = _windowClimbSide > 0
                ? PetMotionMath.Clamp(ctx.WindowRect.Left - Size * 0.72, minX, maxX)
                : PetMotionMath.Clamp(ctx.WindowRect.Right - Size * 0.28, minX, maxX);

            _dir = _windowClimbSide;
            targetWallAngle = WallClimbGlideMath.ComputeWallTiltAngle(_windowClimbSide);

            var climbSpeed = WallClimbGlideMath.ClimbSpeedPxPerSec * 1.05 * _tempoScale;
            _ry -= climbSpeed * ctx.Dt;
            _walkPhase += ctx.Dt * 2.1 * _tempoScale;
            var tug = Math.Sin(_walkPhase * 8.5) * 1.6;
            _rx = liveClimbX - _windowClimbSide * tug;
            _hop.Y = 0;

            if (ctx.Now >= _nextClimbStridePulseSec)
            {
                _nextClimbStridePulseSec = ctx.Now + 0.26;
                _squashYSpring.Impulse(1.8);
                if (!DesktopPetStore.State.LowPowerMode && !DesktopPetStore.State.FocusShieldEnabled)
                {
                    _particles.EmitDust(CenterX, _ry + Size * 0.65, 1);
                }
            }

            _sprite.SetAirborneFactor(0.24);
            _sprite.StepMotion(_walkPhase, ctx.Dt, 1.6, 2.1, airborne: false);
            if (_trickRemaining <= 0) _sprite.AnimateRays((ctx.Now + _phaseSeed) * 145.0);

            if (_ry <= _windowClimbTargetTopY)
            {
                // Hop cleanly onto the window titlebar!
                _ry = _windowClimbTargetTopY;
                var hopInwardX = _windowClimbSide > 0
                    ? Math.Min(ctx.WindowRect.Right - Size - 12.0, ctx.WindowRect.Left + 24.0)
                    : Math.Max(ctx.WindowRect.Left + 12.0, ctx.WindowRect.Right - Size - 24.0);
                _rx = PetMotionMath.Clamp(hopInwardX, minX, maxX);
                _dir = _windowClimbSide > 0 ? 1.0 : -1.0;
                _mode = Mode.Wander;
                _smallHopRemaining = 0.28;
                _squashYSpring.Impulse(-5.0);
                _sprite.SetExpression(PetExpression.Proud);
                _reactRemaining = 1.6;

                var leveled = DesktopPetStore.RecordWindowParkour(out var rewarded);
                if (!DesktopPetStore.State.FocusShieldEnabled)
                {
                    _particles.EmitSparkles(CenterX, _ry + Size * 0.25, 5);
                }

                if (leveled)
                {
                    if (!DesktopPetStore.State.FocusShieldEnabled) _particles.EmitConfetti(CenterX, _ry, 12);
                    DesktopSoundService.PlayLevelUp();
                    if (IsLeader) ShowBubble($"Window Parkour! LEVEL UP Lv {DesktopPetStore.State.Level}! 🎉");
                }
                else if (IsLeader && rewarded)
                {
                    DesktopSoundService.PlayPat();
                    ShowBubble("Sampai di atas jendela! 🪟 (+8 XP, +4 🪙)");
                }
            }

            return Math.Sin(_walkPhase * 8.5) * 4.5;
        }

        private void BeginGlideFromDrop(double now, bool showQuip)
        {
            _mode = Mode.Gliding;
            _glideElapsedSec = 0.25; // immediately open canopy so window drops feel super cozy
            _glideSwayPhase = _rng.NextDouble() * Math.PI * 2.0;
            _nextGlideParticleSec = now + 0.30;
            _gliderCanopyActive = false;

            var selected = DesktopPetStore.State.GetGliderForSpecies(Species);
            _activeGlideStyle = PetGliderCatalog.ResolveEffectiveGlider(selected, Species);
            _fallVx = _dir * 65.0;
            _fallVy = 30.0;
            _hop.Y = 0;
            _sprite.SetExpression(PetExpression.Happy);
            _sprite.SetBadge(PetGliderCatalog.Emoji(_activeGlideStyle), Color.FromRgb(137, 220, 235));
            _reactRemaining = 1.8;

            if (showQuip && IsLeader)
            {
                ShowBubble("Turun pelan-pelan pakai glider~ 🪂");
            }
        }

        private bool TryStartEdgePeek(double now, int wallSide, bool isLowStat, bool isCalmFocus, bool reducedMotion)
        {
            var state = DesktopPetStore.State;
            if (!state.DesktopCozyEventsEnabled ||
                state.FocusShieldEnabled ||
                DesktopPetStore.IsQuietFocus ||
                isLowStat ||
                isCalmFocus ||
                reducedMotion ||
                _isHovered ||
                now < _nextPeekAllowedSec)
            {
                return false;
            }

            // ~18% chance to peek playfully from the screen edge
            if (_rng.NextDouble() >= 0.18)
            {
                return false;
            }

            _peekWallSide = wallSide < 0 ? -1 : 1;
            _peekUntilSec = now + 2.1 + _rng.NextDouble() * 1.4;
            _nextPeekAllowedSec = now + 32.0 + _rng.NextDouble() * 28.0;
            _mode = Mode.EdgePeeking;
            _dir = -_peekWallSide; // look inward toward user!
            _hop.Y = 0;
            _sprite.SetExpression(PetExpression.Look);
            _sprite.SetBadge("👀", Color.FromRgb(249, 226, 175));
            _reactRemaining = 2.0;

            if (IsLeader && _rng.NextDouble() < 0.75)
            {
                ShowBubble(EdgePeekQuips[_rng.Next(EdgePeekQuips.Length)]);
            }
            return true;
        }

        private double StepEdgePeeking(in DesktopFrameContext ctx, out double targetWallAngle)
        {
            _ry = Math.Max(EdgeMargin, ctx.FloorY - Size);
            var minX = EdgeMargin;
            var maxX = Math.Max(minX + 10.0, ctx.OverlayWidth - Size - EdgeMargin);

            // Tuck ~28% behind the screen bezel and lean inward peeking curiously!
            var peekX = _peekWallSide < 0
                ? -Size * 0.28
                : ctx.OverlayWidth - Size * 0.72;
            _rx = PetMotionMath.Damp(_rx, peekX, 11.0, ctx.Dt);
            _dir = -_peekWallSide;
            targetWallAngle = _peekWallSide < 0 ? 28.0 : -28.0;

            var startledByCursor = false;
            if (ctx.HasCursorPos)
            {
                var cdx = ctx.MouseX - CenterX;
                var cdy = ctx.MouseY - (_ry + Size * 0.45);
                var distSq = cdx * cdx + cdy * cdy;
                _sprite.SetGazeTarget(
                    PetMotionMath.Clamp((cdx / 140.0) * (_visualFlipX >= 0 ? 1.0 : -1.0), -1.0, 1.0),
                    PetMotionMath.Clamp(cdy / 120.0, -1.0, 1.0));
                if (distSq < 92.0 * 92.0)
                {
                    startledByCursor = true;
                }
            }

            _walkPhase += ctx.Dt * 0.8 * _tempoScale;
            _hop.Y = Math.Sin((ctx.Now + _phaseSeed) * 3.2) * 1.8;
            _sprite.SetAirborneFactor(0);
            _sprite.StepMotion(_walkPhase, ctx.Dt, 0.0, 1.4, airborne: false);

            if (startledByCursor || ctx.Now >= _peekUntilSec)
            {
                _rx = _peekWallSide < 0 ? minX : maxX;
                _mode = Mode.Wander;
                _dir = -_peekWallSide;
                _smallHopRemaining = startledByCursor ? 0.30 : 0.24;
                _squashYSpring.Impulse(startledByCursor ? -4.8 : -3.4);
                _sprite.ClearBadge();
                _sprite.SetExpression(startledByCursor ? PetExpression.Shy : PetExpression.Happy);
                _reactRemaining = startledByCursor ? 1.3 : 0.9;
                if (startledByCursor && !DesktopPetStore.State.FocusShieldEnabled)
                {
                    _particles.EmitSparkles(CenterX, _ry + Size * 0.25, 3);
                    if (IsLeader) ShowBubble("Eh! Ketahuan ngintip! 🙈");
                }
            }

            return 0.0;
        }

        private double StepTrampolineLaunching(in DesktopFrameContext ctx)
        {
            _fallVy += GravityPxPerSec2 * 0.88 * ctx.Dt;
            _rx += _fallVx * ctx.Dt;
            _ry += _fallVy * ctx.Dt;

            var minX = EdgeMargin;
            var maxX = Math.Max(minX + 10.0, ctx.OverlayWidth - Size - EdgeMargin);
            if (_rx <= minX)
            {
                _rx = minX;
                _fallVx = Math.Abs(_fallVx) * 0.65;
            }
            else if (_rx >= maxX)
            {
                _rx = maxX;
                _fallVx = -Math.Abs(_fallVx) * 0.65;
            }

            if (_ry < EdgeMargin + 8.0)
            {
                _ry = EdgeMargin + 8.0;
                _fallVy = 10.0;
            }

            if (ctx.Now >= _nextTossTrailSec && !DesktopPetStore.State.LowPowerMode && !DesktopPetStore.State.FocusShieldEnabled)
            {
                _nextTossTrailSec = ctx.Now + 0.06;
                _particles.EmitSparkles(CenterX, _ry + Size * 0.65, 1);
            }

            _walkPhase += ctx.Dt * 1.5 * _tempoScale;
            _sprite.SetAirborneFactor(1.0);
            _sprite.StepMotion(_walkPhase, ctx.Dt, 0.0, 2.4, airborne: true);
            if (_trickRemaining <= 0) _sprite.AnimateRays((ctx.Now + _phaseSeed) * 280.0);

            // At apex of trampoline launch, pop open parachute glider and float down gracefully!
            if (_fallVy >= -25.0)
            {
                _mode = Mode.Gliding;
                _glideElapsedSec = 0.25;
                _glideSwayPhase = _rng.NextDouble() * Math.PI * 2.0;
                _nextGlideParticleSec = ctx.Now + 0.25;
                _gliderCanopyActive = false;
                var selected = DesktopPetStore.State.GetGliderForSpecies(Species);
                _activeGlideStyle = PetGliderCatalog.ResolveEffectiveGlider(selected, Species);
                _sprite.SetBadge(PetGliderCatalog.Emoji(_activeGlideStyle), Color.FromRgb(137, 220, 235));
            }

            return PetMotionMath.Clamp(_fallVx * 0.06, -22.0, 22.0);
        }

        private double StepLaserChase(in DesktopFrameContext ctx, double hopOffset)
        {
            _ry = Math.Max(EdgeMargin, ctx.FloorY - Size);
            var dx = ctx.LaserX - CenterX;
            var minX = EdgeMargin;
            var maxX = Math.Max(minX + 10.0, ctx.OverlayWidth - Size - EdgeMargin);

            var chasing = Math.Abs(dx) > 10.0;
            if (chasing)
            {
                _dir = dx >= 0 ? 1.0 : -1.0;
                var speed = (IsLeader ? 242.0 : 210.0) * _tempoScale;
                _rx = PetMotionMath.Clamp(_rx + _dir * speed * ctx.Dt, minX, maxX);

                if (ctx.Now >= _nextDustEmitSec &&
                    !DesktopPetStore.State.LowPowerMode &&
                    !DesktopPetStore.State.FocusShieldEnabled)
                {
                    _nextDustEmitSec = ctx.Now + 0.14;
                    _particles.EmitDust(_rx + (_dir > 0 ? 6.0 : Size - 6.0), _ry + Size - 6.0, 1);
                }
            }
            else if (ctx.LaserY < _ry + 18.0 && ctx.Now >= _nextLaserPounceSec)
            {
                // Excited pounce hops trying to catch elevated laser dot!
                _nextLaserPounceSec = ctx.Now + 0.55 + _rng.NextDouble() * 0.35;
                _smallHopRemaining = 0.34;
                _squashYSpring.Impulse(-5.0);
                _sprite.SetExpression(PetExpression.Excited);
            }

            _walkPhase += ctx.Dt * (chasing ? 2.2 : 1.4) * _tempoScale;
            var runHop = Math.Abs(Math.Sin(_walkPhase * 10.0)) * (chasing ? 7.0 : 3.0);
            _hop.Y = hopOffset - runHop;
            _sprite.SetAirborneFactor(Math.Min(1.0, (runHop + Math.Abs(hopOffset)) / 15.0));
            _sprite.StepMotion(_walkPhase, ctx.Dt, chasing ? 1.95 : 0.7, 3.0, airborne: false);
            if (_trickRemaining <= 0) _sprite.AnimateRays((ctx.Now + _phaseSeed) * 250.0);

            return chasing ? 11.0 : 0.0;
        }

        private double StepSnackChase(in DesktopFrameContext ctx, double hopOffset)
        {
            var minX = EdgeMargin;
            var maxX = Math.Max(minX + 10.0, ctx.OverlayWidth - Size - EdgeMargin);
            var dx = ctx.SnackCenterX - CenterX;

            if (_mode == Mode.SnackJumping)
            {
                _snackJumpVy += GravityPxPerSec2 * ctx.Dt;
                _rx = PetMotionMath.Clamp(_rx + PetMotionMath.Clamp(dx * 2.4, -140.0, 140.0) * ctx.Dt, minX, maxX);
                _ry += _snackJumpVy * ctx.Dt;

                _hop.Y = 0;
                _walkPhase += ctx.Dt * 1.4 * _tempoScale;
                _sprite.SetAirborneFactor(0.95);
                _sprite.StepMotion(_walkPhase, ctx.Dt, 0.3, 2.2, airborne: true);

                if (_ry + Size >= ctx.FloorY)
                {
                    _ry = Math.Max(EdgeMargin, ctx.FloorY - Size);
                    _mode = Mode.Wander;
                    _snackJumpVy = 0;
                    _squashYSpring.Impulse(-5.2);
                    _particles.EmitDust(CenterX, _ry + Size - 5.0, 3);
                }

                return PetMotionMath.Clamp(dx * 0.08, -16.0, 16.0);
            }

            _ry = Math.Max(EdgeMargin, ctx.FloorY - Size);
            if (Math.Abs(dx) > 10.0)
            {
                _dir = dx >= 0 ? 1.0 : -1.0;
                var speed = (IsLeader ? 236.0 : 204.0) * _tempoScale;
                _rx = PetMotionMath.Clamp(_rx + _dir * speed * ctx.Dt, minX, maxX);
            }

            // Leap up for a mid-air catch when snack gets within jumping reach!
            var heightAbovePet = _ry - ctx.SnackCenterY;
            if (Math.Abs(dx) < 52.0 && heightAbovePet > 12.0 && heightAbovePet < 145.0)
            {
                _mode = Mode.SnackJumping;
                _snackJumpVy = -475.0;
                _squashYSpring.Impulse(5.0);
                _sprite.SetExpression(PetExpression.Excited);
                if (!DesktopPetStore.State.LowPowerMode && !DesktopPetStore.State.FocusShieldEnabled)
                {
                    _particles.EmitDust(CenterX, _ry + Size - 5.0, 3);
                }
                return 0.0;
            }

            _walkPhase += ctx.Dt * 2.0 * _tempoScale;
            var runHop = Math.Abs(Math.Sin(_walkPhase * 9.5)) * 6.0;
            _hop.Y = hopOffset - runHop;
            _sprite.SetAirborneFactor(Math.Min(1.0, runHop / 14.0));
            _sprite.StepMotion(_walkPhase, ctx.Dt, 1.85, 2.8, airborne: false);
            return Math.Abs(dx) > 10.0 ? 9.5 : 0.0;
        }
    }
}
