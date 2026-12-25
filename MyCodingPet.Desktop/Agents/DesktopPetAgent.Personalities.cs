using System;
using System.Windows;
using System.Windows.Media;
using MyCodingPet.Desktop.Services;
using MyCodingPet.Services;
using MyCodingPet.Visuals;

namespace MyCodingPet.Desktop.Agents
{
    /// <summary>
    /// v4.1 character personalities, per-pet wardrobe loadouts, night glow,
    /// party choreography (Conga Parade, Nap Huddle, Piggyback Stack),
    /// cardboard box peeking, sticky reminders, and opt-in heavy-CPU reactions.
    /// </summary>
    internal sealed partial class DesktopPetAgent
    {
        private double _nextQuirkCheckSec = 9.0;
        private double _quirkUntilSec;
        private PetQuirkKind _activeQuirk = PetQuirkKind.None;

        private double _partyMoveTargetX;
        private double _partyMoveUntilSec;
        private bool _partyIsHuddle;
        private bool _partyIsConga;

        private DesktopPetAgent? _stackHost;
        private double _stackUntilSec;

        private bool _inCardboardBox;
        private double _boxUntilSec;
        private double _boxCenterX;

        private bool _nightGlowApplied;
        private double _nextNightCheckSec = -1.0;
        private bool _cachedIsNight;
        private double _lastCpuReactSec = -999.0;
        private double _v41WalkIntensity;
        private double _congaLeaderUntilSec;

        public bool IsDisposed { get; private set; }
        public bool IsStacking => _stackHost != null;
        public bool IsInCardboardBox => _inCardboardBox;
        public bool IsAvailableForChoreography =>
            !IsDisposed && _mode == Mode.Wander && !_pointerDown && !_dragActive && !_inCardboardBox && _stackHost == null &&
            !IsClimbingOrGliding && !DesktopPetStore.State.FocusShieldEnabled;

        public void BeginCongaLeader(double durationSec, double now)
        {
            if (_mode == Mode.Sleeping) WakeUp();
            _lastActivitySec = now;
            _congaLeaderUntilSec = now + durationSec;
            if (Math.Abs(_dir) < 0.5) _dir = 1.0;
        }

        public void ApplyPerPetLoadout()
        {
            var state = DesktopPetStore.State;
            if (!_musicHeadphonesOverride)
            {
                _sprite.SetHat(state.GetHatForSpecies(Species), detectiveOverride: false);
            }

            if (_gliderLayer.IsDeployed)
            {
                var eff = PetGliderCatalog.ResolveEffectiveGlider(state.GetGliderForSpecies(Species), Species);
                _gliderLayer.SetDeployed(true, eff);
            }

            _cachedIsNight = RoomWeatherAndUpdateLogic.GetTimeOfDaySlot(DateTime.Now.Hour) == TimeOfDaySlot.Night;
            _nextNightCheckSec = _clock.Elapsed.TotalSeconds + 30.0;
            var glowOn = state.DesktopNightGlowEnabled && _cachedIsNight && !state.LowPowerMode;
            _nightGlowApplied = glowOn;
            _sprite.SetNightGlow(glowOn);
        }

        public void StartCongaFollow(double targetX, double durationSec, double now)
        {
            if (!IsAvailableForChoreography) return;
            _partyIsConga = true;
            _partyIsHuddle = false;
            _partyMoveTargetX = targetX;
            _partyMoveUntilSec = now + durationSec;
            _lastActivitySec = now;
        }

        public void UpdateCongaTarget(double targetX)
        {
            if (_partyIsConga)
            {
                _partyMoveTargetX = targetX;
            }
        }

        public void StartNapHuddle(double targetX, double durationSec, double now)
        {
            if (!IsAvailableForChoreography) return;
            _partyIsHuddle = true;
            _partyIsConga = false;
            _partyMoveTargetX = targetX;
            _partyMoveUntilSec = now + durationSec;
        }

        public void StartPiggybackOn(DesktopPetAgent host, double durationSec, double now)
        {
            if (!IsAvailableForChoreography || host == this || !host.IsAvailableForChoreography) return;
            _stackHost = host;
            _stackUntilSec = now + durationSec;
            _smallHopRemaining = 0.24;
            _sprite.SetExpression(PetExpression.Happy);
            ShowBubble("Tumpuk dulu ya! 😆");
            DesktopSoundService.PlayBounce();
        }

        public void EnterCardboardBox(double boxCenterX, double durationSec, double now)
        {
            if (!IsAvailableForChoreography) return;
            _inCardboardBox = true;
            _boxCenterX = boxCenterX;
            _boxUntilSec = now + durationSec;
            _rx = boxCenterX - Size * 0.5;
            _smallHopRemaining = 0.25;
            _sprite.SetExpression(PetExpression.Happy);
            ShowBubble(Species == PetSpecies.Cat || Species == PetSpecies.Kuro
                ? "Kalau muat, aku duduk di kardus! 📦😺"
                : "Ngintip dari kardus! 📦✨");
            DesktopSoundService.PlayPat();
        }

        public void ShowReminderNotification(string message)
        {
            _smallHopRemaining = 0.32;
            _sprite.SetExpression(PetExpression.Idea);
            _sprite.SetBadge("⏰", Color.FromRgb(249, 226, 175));
            _reactRemaining = 4.0;
            ShowBubble($"⏰ Pengingat: {message}");
            DesktopSoundService.PlayBreakReady();
        }

        public void ReactToHeavyCpu(double cpuPercent, double now)
        {
            if (!V41FeaturesLogic.ShouldReactHeavyCpu(
                    cpuPercent,
                    DesktopPetStore.State.DesktopSystemVitalsEnabled,
                    now,
                    _lastCpuReactSec))
            {
                return;
            }

            _lastCpuReactSec = now;
            _sprite.SetExpression(PetExpression.Sweat);
            _sprite.SetBadge("💦", Color.FromRgb(137, 220, 235));
            _reactRemaining = 3.0;
            ShowBubble($"CPU {cpuPercent:0}%! Compile berat nih, semangat PC! 💦");
        }

        public void UpdateCardboardBoxCenterX(double boxCenterX)
        {
            if (_inCardboardBox)
            {
                _boxCenterX = boxCenterX;
                _rx = boxCenterX - Size * 0.5;
            }
        }

        private bool StepV41PersonalitiesAndChoreography(in DesktopFrameContext ctx, ref double hopOffset, ref double tiltOffset)
        {
            var now = ctx.Now;
            var dt = ctx.Dt;
            var state = DesktopPetStore.State;
            _v41WalkIntensity = 0.0;

            // Cache time-of-day check every 30s instead of hitting DateTime.Now every frame
            if (now >= _nextNightCheckSec)
            {
                _nextNightCheckSec = now + 30.0;
                _cachedIsNight = RoomWeatherAndUpdateLogic.GetTimeOfDaySlot(DateTime.Now.Hour) == TimeOfDaySlot.Night;
            }
            var isNight = _cachedIsNight;

            var shouldGlow = state.DesktopNightGlowEnabled && isNight && !state.LowPowerMode;
            if (shouldGlow != _nightGlowApplied)
            {
                _nightGlowApplied = shouldGlow;
                _sprite.SetNightGlow(shouldGlow);
            }

            // Cleanly interrupt quirks, box peek, or conga/huddle when toys, drag, or Focus Shield activate
            var interrupted = ctx.SnackActive || ctx.LaserActive || ctx.BallActive || _dragActive || state.FocusShieldEnabled;
            if (interrupted)
            {
                if (_activeQuirk != PetQuirkKind.None) ClearActiveQuirkVisuals();
                if (_inCardboardBox) { _inCardboardBox = false; _ry = ctx.FloorY - Size; }
                _partyIsConga = false;
                _partyIsHuddle = false;
                _congaLeaderUntilSec = 0.0;
                if (_stackHost != null && (_dragActive || state.FocusShieldEnabled))
                {
                    _stackHost = null;
                    _sprite.SetAirborneFactor(0.0);
                }
                return false;
            }

            // Piggyback stack rider positioning
            if (_stackHost != null)
            {
                if (now >= _stackUntilSec || _dragActive || _stackHost.IsDisposed || !_stackHost.IsAvailableForChoreography)
                {
                    _stackHost = null;
                    _fallVy = -140.0;
                    _fallVx = (_rng.NextDouble() - 0.5) * 90.0;
                    _mode = Mode.Falling;
                    return false;
                }

                _rx = _stackHost._rx + (_stackHost.Size - Size) * 0.5;
                _ry = _stackHost._ry - Size * 0.62;
                _dir = _stackHost._dir;
                _sprite.SetAirborneFactor(0.35);
                return true;
            }

            // Cardboard box peek-a-boo (raised so head & eyes peek cleanly above flaps)
            if (_inCardboardBox)
            {
                if (now >= _boxUntilSec || !state.DesktopCardboardBoxEnabled || _dragActive)
                {
                    _inCardboardBox = false;
                    _smallHopRemaining = 0.28;
                    _ry = ctx.FloorY - Size;
                    return false;
                }

                _rx = _boxCenterX - Size * 0.5;
                var peek = Math.Sin(now * 2.6 + _phaseSeed) * 4.5;
                _ry = ctx.FloorY - Size * 0.78 + peek;
                _sprite.SetAirborneFactor(0.0);
                return true;
            }

            // Conga Parade leader marches actively across the taskbar and bounces at screen edges
            if (IsLeader && now < _congaLeaderUntilSec && _mode == Mode.Wander && !_dragActive && !state.FocusShieldEnabled)
            {
                var minX = EdgeMargin;
                var maxX = Math.Max(EdgeMargin, ctx.OverlayWidth - Size - EdgeMargin);
                _rx += _dir * 86.0 * dt;
                if (_rx <= minX) { _rx = minX; _dir = 1.0; }
                else if (_rx >= maxX) { _rx = maxX; _dir = -1.0; }
                _ry = ctx.FloorY - Size;
                hopOffset -= Math.Abs(Math.Sin(now * 9.5 + _phaseSeed)) * 4.0;
                tiltOffset += _dir * 5.0;
                _v41WalkIntensity = 1.25;
                return true;
            }

            // Party choreography (Conga Parade & Nap Huddle)
            if ((_partyIsConga || _partyIsHuddle) && now < _partyMoveUntilSec && _mode == Mode.Wander)
            {
                var dx = _partyMoveTargetX - _rx;
                if (Math.Abs(dx) > 6.0)
                {
                    var speed = _partyIsConga ? 82.0 : 52.0;
                    _dir = dx >= 0 ? 1.0 : -1.0;
                    _rx = PetMotionMath.Clamp(_rx + _dir * speed * dt, EdgeMargin, Math.Max(EdgeMargin, ctx.OverlayWidth - Size - EdgeMargin));
                    _ry = ctx.FloorY - Size;
                    hopOffset -= Math.Abs(Math.Sin(now * 9.5 + _phaseSeed)) * 3.5;
                    tiltOffset += _dir * 4.5;
                    _v41WalkIntensity = _partyIsConga ? 1.2 : 0.9;
                    return true;
                }
                else if (_partyIsHuddle)
                {
                    _mode = Mode.Sleeping;
                    _sprite.SetExpression(PetExpression.Sleepy);
                    _partyIsHuddle = false;
                    return false;
                }
            }
            else if (now >= _partyMoveUntilSec)
            {
                _partyIsConga = false;
                _partyIsHuddle = false;
            }

            // Periodic signature character quirk
            if (_activeQuirk != PetQuirkKind.None && now >= _quirkUntilSec)
            {
                ClearActiveQuirkVisuals();
            }

            if (_activeQuirk == PetQuirkKind.None &&
                now >= _nextQuirkCheckSec &&
                _mode == Mode.Wander &&
                !state.FocusShieldEnabled &&
                !state.LowPowerMode &&
                !DesktopPetStore.IsQuietFocus &&
                !_dragActive)
            {
                _nextQuirkCheckSec = now + 18.0 + _rng.NextDouble() * 14.0;
                var quirk = V41FeaturesLogic.GetSignatureQuirk(Species, isNight, isZooming: false);
                if (quirk != PetQuirkKind.None && _rng.NextDouble() < 0.55)
                {
                    ActivateQuirk(quirk, isNight, now);
                }
            }

            // Step active quirk visual/motion effects
            switch (_activeQuirk)
            {
                case PetQuirkKind.BellySlide:
                    _rx = PetMotionMath.Clamp(_rx + _dir * 128.0 * dt, EdgeMargin, Math.Max(EdgeMargin, ctx.OverlayWidth - Size - EdgeMargin));
                    _ry = ctx.FloorY - Size;
                    tiltOffset += _dir * 14.0;
                    _v41WalkIntensity = 0.0;
                    if (_rng.NextDouble() < 0.25)
                    {
                        _particles.EmitSparkles(CenterX, ctx.FloorY - 4.0, 1);
                    }
                    return true;

                case PetQuirkKind.CatLoaf:
                    _ry = ctx.FloorY - Size;
                    _v41WalkIntensity = 0.0;
                    return true;

                case PetQuirkKind.GhostPhase:
                    var ph = 0.28 + 0.72 * Math.Abs(Math.Cos((_quirkUntilSec - now) * 1.4));
                    _sprite.SetGhostPhaseAlpha(ph);
                    return false;

                case PetQuirkKind.ShibaHappySpin:
                    _trickRotate.Angle = ((_quirkUntilSec - now) * 720.0) % 360.0;
                    hopOffset -= Math.Abs(Math.Sin(now * 14.0)) * 6.0;
                    break;

                case PetQuirkKind.VoltyStaticDash:
                    _rx = PetMotionMath.Clamp(_rx + _dir * 145.0 * dt, EdgeMargin, Math.Max(EdgeMargin, ctx.OverlayWidth - Size - EdgeMargin));
                    _ry = ctx.FloorY - Size;
                    _v41WalkIntensity = 1.65;
                    if (_rng.NextDouble() < 0.22)
                    {
                        _particles.EmitZap(CenterX, _ry + Size * 0.5, 1);
                    }
                    return true;

                case PetQuirkKind.FinnyBubble:
                    if (_rng.NextDouble() < 0.08)
                    {
                        _owner.SpawnSoapBubblesAt(CenterX, _ry + Size * 0.25, 1);
                    }
                    break;

                case PetQuirkKind.FoxSneakyHop:
                    hopOffset -= Math.Abs(Math.Sin(now * 11.0)) * 5.0;
                    break;
            }

            return false;
        }

        private void ActivateQuirk(PetQuirkKind quirk, bool isNight, double now)
        {
            _activeQuirk = quirk;
            _quirkUntilSec = now + (quirk == PetQuirkKind.CatLoaf ? 5.2 : 2.6);

            switch (quirk)
            {
                case PetQuirkKind.BellySlide:
                    _sprite.SetBellySlidePose(true);
                    _sprite.SetExpression(PetExpression.Excited);
                    break;

                case PetQuirkKind.CatLoaf:
                    _sprite.SetLoafPose(true);
                    _sprite.SetExpression(PetExpression.Sleepy);
                    break;

                case PetQuirkKind.GhostPhase:
                    _sprite.SetExpression(PetExpression.Wink);
                    break;

                case PetQuirkKind.ShibaHappySpin:
                    _sprite.SetExpression(PetExpression.Love);
                    break;

                case PetQuirkKind.ByteOledFocus:
                    _sprite.SetExpression(PetExpression.TypingFocus);
                    _sprite.SetBadge("💠", Color.FromRgb(137, 220, 235));
                    break;

                case PetQuirkKind.SproutBloom:
                    _sprite.SetExpression(PetExpression.Happy);
                    _sprite.SetBadge("🌸", Color.FromRgb(245, 194, 231));
                    break;

                case PetQuirkKind.ClawdDebugPulse:
                    _clawdPulseRemaining = 1.6;
                    _sprite.SetExpression(PetExpression.Cool);
                    break;

                case PetQuirkKind.VoltyStaticDash:
                    _sprite.SetExpression(PetExpression.Excited);
                    break;
            }

            if (_rng.NextDouble() < 0.35)
            {
                ShowBubble(V41FeaturesLogic.QuirkBubbleText(Species, isNight));
            }
        }

        private void ClearActiveQuirkVisuals()
        {
            _activeQuirk = PetQuirkKind.None;
            _sprite.SetBellySlidePose(false);
            _sprite.SetLoafPose(false);
            _sprite.SetGhostPhaseAlpha(1.0);
            _trickRotate.Angle = 0.0;
        }
    }
}
