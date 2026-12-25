using System;
using System.Windows.Media;
using MyCodingPet.Desktop.Services;
using MyCodingPet.Services;
using MyCodingPet.Visuals;

namespace MyCodingPet.Desktop.Agents
{
    /// <summary>
    /// Desktop v4.0 Phase 3 awareness behaviors:
    /// Music-Reactive headphones + rhythmic head-bob, privacy-safe Typing Rhythm bongo-bounce &amp; Flow Combos,
    /// App-Context mood adaptation (IDE / Music / respectful Meeting quietness),
    /// and standalone Multi-IDE Git commit/push celebrations.
    /// </summary>
    internal sealed partial class DesktopPetAgent
    {
        private bool _musicHeadphonesOverride;
        private double _nextMusicNoteSec;
        private double _nextFlowSparkSec;

        public void OnMusicTrackChanged(NowPlayingInfo info)
        {
            if (!DesktopPetStore.State.DesktopMusicReactiveEnabled ||
                DesktopPetStore.State.FocusShieldEnabled ||
                DesktopPetStore.IsQuietFocus ||
                !info.IsPlaying)
            {
                return;
            }

            if (DesktopPetStore.State.DesktopAppContextEnabled &&
                DesktopAwarenessService.Current.AppCategory == AppContextCategory.ChatMeeting)
            {
                return;
            }

            if (_mode == Mode.Sleeping)
            {
                return;
            }

            _smallHopRemaining = 0.24;
            _squashYSpring.Impulse(-3.2);
            if (_reactRemaining <= 0 && !IsClimbingOrGliding)
            {
                _sprite.SetExpression(PetExpression.Cool);
                _sprite.SetBadge("🎧", Color.FromRgb(203, 166, 247));
                _reactRemaining = 2.0;
            }

            if (!DesktopPetStore.State.LowPowerMode)
            {
                _particles.EmitMusicNote(CenterX, _ry);
            }

            if (IsLeader)
            {
                ShowBubble($"🎧 {info.SourceApp}: {info.TrackTitle}");
            }
        }

        public void OnFlowComboReached(int flowLevel, bool leveledUp, bool rewarded)
        {
            if (!DesktopPetStore.State.DesktopTypingRhythmEnabled ||
                DesktopPetStore.State.FocusShieldEnabled ||
                DesktopPetStore.IsQuietFocus)
            {
                return;
            }

            if (_mode == Mode.Sleeping)
            {
                WakeUp();
            }

            _smallHopRemaining = 0.28;
            _squashYSpring.Impulse(-4.4);
            _sprite.SetExpression(PetExpression.Excited);
            _sprite.SetBadge("⌨️", Color.FromRgb(249, 226, 175));
            _reactRemaining = 2.2;

            if (!DesktopPetStore.State.LowPowerMode)
            {
                _particles.EmitSparkles(CenterX, _ry, IsLeader ? 6 : 3);
                if (leveledUp)
                {
                    _particles.EmitConfetti(CenterX, _ry, 12);
                }
            }

            if (!IsLeader) return;

            if (leveledUp)
            {
                DesktopSoundService.PlayLevelUp();
                ShowBubble($"⌨️ Flow Combo! LEVEL UP Lv {DesktopPetStore.State.Level}! 🎉");
            }
            else if (rewarded)
            {
                DesktopSoundService.PlayPat();
                ShowBubble(flowLevel >= 3
                    ? "⌨️ Turbo Flow!! Keren banget! (+8 XP, +3 🪙)"
                    : "⌨️ In The Zone! Semangat terus! (+8 XP, +3 🪙)");
            }
        }

        public void OnDesktopGitActivity(DesktopGitActivityEventArgs e)
        {
            if (DesktopPetStore.State.FocusShieldEnabled)
            {
                return;
            }

            var now = _clock.Elapsed.TotalSeconds;
            _lastActivitySec = now;
            WakeUp();

            var isPush = e.Kind == DesktopGitEventKind.Push;
            _smallHopRemaining = 0.34;
            _squashYSpring.Impulse(-5.8);
            _sprite.ImpulseSecondary(115.0, 0.0);
            _sprite.SetExpression(PetExpression.Proud);
            _sprite.SetBadge(isPush ? "🚀" : "✅", Color.FromRgb(166, 227, 161));
            _reactRemaining = 3.0;

            if (!DesktopPetStore.State.LowPowerMode)
            {
                _particles.EmitConfetti(CenterX, _ry, IsLeader ? (isPush ? 16 : 12) : 6);
            }

            if (!IsLeader) return;

            if (e.LeveledUp)
            {
                DesktopSoundService.PlayLevelUp();
                ShowBubble($"{(isPush ? "🚀 Push" : "✅ Commit")} di {e.RepoName}! LEVEL UP Lv {DesktopPetStore.State.Level}! 🎉");
            }
            else
            {
                DesktopSoundService.PlayCoin();
                if (isPush)
                {
                    ShowBubble(e.Rewarded
                        ? $"🚀 Push mantap di {e.RepoName}! (+18 XP, +12 🪙)"
                        : $"🚀 Push mantap di {e.RepoName}! ✨");
                }
                else
                {
                    var note = string.IsNullOrWhiteSpace(e.Summary) ? e.RepoName : $"{e.RepoName}: {e.Summary}";
                    ShowBubble(e.Rewarded
                        ? $"✅ Commit! {note} (+15 XP, +10 🪙)"
                        : $"✅ Commit! {note}");
                }
            }
        }

        private void StepAwarenessVisuals(in DesktopFrameContext ctx, ref double hopOffset, ref double targetTilt)
        {
            var state = DesktopPetStore.State;

            // 1. Auto-Headphones when music is playing (only overrides when this pet has PetHat.None)
            var petEffectiveHat = state.GetHatForSpecies(Species);
            var wantHeadphones = state.DesktopMusicReactiveEnabled &&
                                 ctx.IsMusicPlaying &&
                                 petEffectiveHat == PetHat.None &&
                                 _mode != Mode.Sleeping;

            if (wantHeadphones != _musicHeadphonesOverride)
            {
                _musicHeadphonesOverride = wantHeadphones;
                _sprite.SetHat(
                    wantHeadphones ? PetHat.Headphones : petEffectiveHat,
                    detectiveOverride: false);
            }

            if (state.FocusShieldEnabled || ctx.ReducedMotion || _mode != Mode.Wander)
            {
                return;
            }

            // 2. Typing Rhythm / Bongo-Cat Energy bounce when user is actively typing
            if (state.DesktopTypingRhythmEnabled && ctx.TypingIntensity >= 0.30)
            {
                var rate = 9.5 + ctx.TypingIntensity * 8.5;
                var amp = 2.0 + ctx.TypingIntensity * 3.2;
                var bongo = Math.Abs(Math.Sin((ctx.Now + _phaseSeed) * rate)) * amp;
                hopOffset -= bongo;
                targetTilt += Math.Sin((ctx.Now + _phaseSeed) * rate) * (3.0 + ctx.TypingIntensity * 3.5);

                if (_reactRemaining <= 0 && ctx.FlowLevel >= 1)
                {
                    _sprite.SetExpression(PetExpression.TypingFocus);
                }

                if (ctx.FlowLevel >= 2 &&
                    !state.LowPowerMode &&
                    ctx.Now >= _nextFlowSparkSec)
                {
                    _nextFlowSparkSec = ctx.Now + (ctx.FlowLevel >= 3 ? 1.1 : 1.9);
                    _particles.EmitSparkles(CenterX, _ry + 4.0, 1);
                }
                return;
            }

            // 3. Music-Reactive rhythmic head-bob (~112 BPM groove) + occasional floating note
            if (state.DesktopMusicReactiveEnabled && ctx.IsMusicPlaying)
            {
                var beat = (ctx.Now + _phaseSeed) * 5.85;
                var bob = Math.Abs(Math.Sin(beat)) * 3.8;
                hopOffset -= bob;
                targetTilt += Math.Sin(beat * 0.5) * 6.5;

                if (!state.LowPowerMode && ctx.Now >= _nextMusicNoteSec)
                {
                    _nextMusicNoteSec = ctx.Now + 2.4 + _rng.NextDouble() * 1.6;
                    _particles.EmitMusicNote(CenterX, _ry + 2.0);
                }
            }
        }
    }
}
