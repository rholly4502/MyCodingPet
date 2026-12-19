using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Text.Formatting;
using MyCodingPet.Services;
using MyCodingPet.Visuals;

namespace MyCodingPet.Adornments
{
    /// <summary>
    /// Represents a single interactive pet inside the code editor with spring-damped motion,
    /// anticipation before jumps, smooth eye gaze, 4 dance styles, unlockable hats, and IDE/debugger reactions.
    /// </summary>
    internal sealed class EditorPetAgent
    {
        private enum Mode
        {
            Wander,
            Zoomies,
            Dancing,
            AnticipatingJump,
            Jumping,
            Climbing,
            Perched,
            Dragging,
            Falling,
            Sleeping,
        }

        private enum DanceStyle
        {
            BounceGroove,
            SideShuffle,
            SpinHop,
            HappyWiggle,
        }

        private const double WalkSpeedLeaderPxPerSec = 50.0;
        private const double WalkSpeedCompanionPxPerSec = 44.0;
        private const double ZoomieSpeedPxPerSec = 148.0;
        private const double ClimbSpeedPxPerSec = 80.0;
        private const double GravityPxPerSec2 = 820.0;
        private const double IdleReturnToPlatformSec = 5.0;
        private const double SleepAfterIdleSec = 90.0;

        private static readonly string[] TossQuips =
        {
            "Wheee! 🎢",
            "Waduh melayang! 😆",
            "Parkour!! 🤸",
            "Lagi dong! ✨",
        };

        private static readonly string[] LateNightQuips =
        {
            "Sudah malam, jangan lupa minum air & istirahat ☕🌙",
            "Lembur santai ya, stretch bahu 10 detik yuk 🍵",
            "Mode malam aktif! Pelan-pelan aja debug-nya 🌙✨",
        };

        private readonly IWpfTextView _view;
        private readonly IAdornmentLayer _layer;
        private readonly PetParticleSystem _particles;
        private readonly Stopwatch _clock;
        private readonly Random _rng;
        private readonly double _size;

        private readonly double _phaseSeed;
        private readonly double _tempoScale;
        private double _walkPhase;

        private readonly Grid _root;
        private readonly PetSprite _sprite;
        private readonly ScaleTransform _flip;
        private readonly ScaleTransform _squash;
        private readonly RotateTransform _trickRotate;
        private readonly TranslateTransform _hop;
        private readonly TranslateTransform _rootPos;

        private readonly Border _bubble;
        private readonly TextBlock _bubbleText;
        private readonly ScaleTransform _bubbleScale;
        private readonly TranslateTransform _bubblePos;

        // Non-flipped leader-only Focus Pet timer pill
        private readonly Border _focusPill;
        private readonly TextBlock _focusPillText;
        private readonly TranslateTransform _focusPillPos;
        private string _lastFocusPillText = string.Empty;

        private static readonly SolidColorBrush PillFocusBorder = FreezeBrush(Color.FromRgb(250, 179, 135));
        private static readonly SolidColorBrush PillPausedBorder = FreezeBrush(Color.FromRgb(147, 153, 178));
        private static readonly SolidColorBrush PillOvertimeBorder = FreezeBrush(Color.FromRgb(203, 166, 247));
        private static readonly SolidColorBrush PillBreakBorder = FreezeBrush(Color.FromRgb(166, 227, 161));

        private static SolidColorBrush FreezeBrush(Color color)
        {
            var b = new SolidColorBrush(color);
            b.Freeze();
            return b;
        }

        private Mode _mode = Mode.Wander;
        private DanceStyle _danceStyle = DanceStyle.BounceGroove;
        private double _danceOriginX;

        private double _rx;
        private double _ry;
        private double _dir;
        private double _visualFlipX;

        private Spring1D _squashYSpring = new Spring1D(1.0);
        private Spring1D _tiltSpring = new Spring1D(0.0);

        private double _lastActivitySec;
        private double _nextDecisionAtSec;
        private double _nextPauseAtSec;
        private double _pauseUntilSec;
        private bool _wasPaused;
        private double _nextBehaviorAtSec;
        private double _behaviorUntilSec;
        private double _nextNoteEmitSec;
        private double _nextDustEmitSec;
        private double _nextSleepZEmitSec;
        private double _nextAmbientParticleSec;
        private double _nextLateNightQuipSec;

        // Jump anticipation & trajectory
        private double _jumpStartX;
        private double _jumpStartY;
        private double _jumpTargetX;
        private double _jumpTargetY;
        private double _jumpStartSec;
        private double _jumpDurationSec = 0.35;
        private double _anticipateUntilSec;
        private bool _jumpTargetIsPerch;
        private LinePlatform? _jumpTargetPlatform;

        // Climb target
        private LinePlatform? _climbTarget;

        // Perch tracking (leader only)
        private int _perchedLineStartPos = -1;
        private int _perchedLineNumber = -1;
        private double _perchedLineTopRel = -1.0;

        // Drag & toss physics (rate-independent rolling velocity)
        private bool _pointerDown;
        private bool _dragActive;
        private Point _dragStartScreenPos;
        private double _dragGrabOffsetX;
        private double _dragGrabOffsetY;
        private double _lastDragSampleSec;
        private double _fallVx;
        private double _fallVy;
        private bool _hasBouncedOnce;

        // Micro-animations & staggered IDE event queue
        private double _smallHopRemaining;
        private double _reactRemaining;
        private double _trickRemaining;
        private double _trickDuration = 0.6;
        private double _clawdPulseRemaining;
        private double _voltyShakeRemaining;
        private double _bubbleShowAtSec;
        private double _bubbleHideAtSec;
        private double _nextBlinkAtSec;
        private double _blinkUntilSec;
        private double _idleLookX;
        private double _nextIdleLookAtSec;
        private bool _isHovered;
        private bool _debugDetectiveActive;

        private IdeActivityEventArgs? _pendingIdeEvent;
        private double _pendingIdeTriggerSec;

        public PetSpecies Species { get; }
        public bool IsLeader { get; }
        public LinePlatform? CurrentPlatform { get; private set; }
        public double CenterX => _rx + _size * 0.5;
        public double Top => _ry;
        public bool IsSocialReady =>
            _mode == Mode.Wander && !_isHovered && _reactRemaining <= 0 && _trickRemaining <= 0;
        public bool IsSleeping => _mode == Mode.Sleeping;

        public EditorPetAgent(
            IWpfTextView view,
            IAdornmentLayer layer,
            PetParticleSystem particles,
            Stopwatch clock,
            PetSpecies species,
            double size,
            bool isLeader,
            LinePlatform initialPlatform,
            double initialX,
            Random rng)
        {
            _view = view;
            _layer = layer;
            _particles = particles;
            _clock = clock;
            _rng = rng;
            _size = size;

            Species = species;
            IsLeader = isLeader;
            CurrentPlatform = initialPlatform;

            _phaseSeed = rng.NextDouble() * Math.PI * 2.0;
            _tempoScale = 0.90 + rng.NextDouble() * 0.20;
            _walkPhase = _phaseSeed;

            _dir = rng.Next(2) == 0 ? 1.0 : -1.0;
            _visualFlipX = _dir;
            _rx = ClampXForPlatform(initialX, initialPlatform);
            _ry = initialPlatform.Top - _size;

            var now = _clock.Elapsed.TotalSeconds;
            _lastActivitySec = now;
            _nextDecisionAtSec = now + 2.0 + _rng.NextDouble() * 3.0;
            _nextPauseAtSec = now + 4.0 + _rng.NextDouble() * 5.0;
            _nextBehaviorAtSec = now + 15.0 + _rng.NextDouble() * 22.0;
            _nextBlinkAtSec = now + 2.5 + _rng.NextDouble() * 3.5;
            _nextAmbientParticleSec = now + 2.5 + _rng.NextDouble() * 3.0;
            _nextIdleLookAtSec = now + 1.5 + _rng.NextDouble() * 2.5;
            _nextLateNightQuipSec = now + 45.0;

            _sprite = new PetSprite(size);
            _sprite.SetSpecies(species);
            _sprite.SetHat((PetHat)PetStore.State.SelectedHat, _debugDetectiveActive);
            _sprite.SetEvolution(PetNames.GetEvolutionStage(PetStore.State.Level));
            SyncCustomSkin();

            _flip = new ScaleTransform(_dir, 1, size / 2.0, size / 2.0);
            _squash = new ScaleTransform(1, 1, size / 2.0, size);
            _trickRotate = new RotateTransform(0, size / 2.0, size / 2.0);
            _hop = new TranslateTransform(0, 0);
            _rootPos = new TranslateTransform(0, 0);

            var tg = new TransformGroup();
            tg.Children.Add(_flip);
            tg.Children.Add(_squash);
            tg.Children.Add(_trickRotate);
            tg.Children.Add(_hop);
            tg.Children.Add(_rootPos);

            var name = PetNames.DefaultName(species);
            var emoji = PetNames.Emoji(species);
            _root = new Grid
            {
                Width = size,
                Height = size,
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand,
                Opacity = isLeader ? 0.95 : 0.90,
                RenderTransform = tg,
                ToolTip = $"{emoji} {name} — Klik: elus · Double-klik: trik · Drag: lempar · Alt: click-through · Klik kanan: menu",
                ContextMenu = PetContextMenuBuilder.Build(
                    OnFeedFromMenu,
                    StartDance,
                    TriggerSpeciesTrick,
                    OnToggleSleepFromMenu,
                    ShowBubble),
            };
            Canvas.SetLeft(_root, 0);
            Canvas.SetTop(_root, 0);
            _root.Children.Add(_sprite);

            _bubbleScale = new ScaleTransform(1, 1);
            _bubblePos = new TranslateTransform(0, 0);
            var bubbleTg = new TransformGroup();
            bubbleTg.Children.Add(_bubbleScale);
            bubbleTg.Children.Add(_bubblePos);

            var fgBrush = new SolidColorBrush(Color.FromRgb(230, 233, 239));
            fgBrush.Freeze();
            var bgBrush = new SolidColorBrush(Color.FromRgb(49, 50, 68));
            bgBrush.Freeze();
            var bdBrush = new SolidColorBrush(Color.FromRgb(137, 180, 250));
            bdBrush.Freeze();

            _bubbleText = new TextBlock
            {
                FontSize = 10,
                FontFamily = new FontFamily("Segoe UI"),
                Foreground = fgBrush,
                TextWrapping = TextWrapping.NoWrap,
            };
            _bubble = new Border
            {
                Background = bgBrush,
                BorderBrush = bdBrush,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(6, 2, 6, 2),
                Child = _bubbleText,
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false,
                RenderTransformOrigin = new Point(0.5, 1.0),
                RenderTransform = bubbleTg,
            };
            Canvas.SetLeft(_bubble, 0);
            Canvas.SetTop(_bubble, 0);

            _focusPillPos = new TranslateTransform(0, 0);
            var pillBg = FreezeBrush(Color.FromArgb(228, 30, 30, 46));
            var pillFg = FreezeBrush(Color.FromRgb(245, 224, 220));
            _focusPillText = new TextBlock
            {
                FontSize = 9.5,
                FontWeight = FontWeights.SemiBold,
                FontFamily = new FontFamily("Segoe UI"),
                Foreground = pillFg,
                TextWrapping = TextWrapping.NoWrap,
            };
            System.Windows.Documents.Typography.SetNumeralAlignment(_focusPillText, FontNumeralAlignment.Tabular);
            System.Windows.Documents.Typography.SetNumeralStyle(_focusPillText, FontNumeralStyle.Lining);
            _focusPill = new Border
            {
                Background = pillBg,
                BorderBrush = PillFocusBorder,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(5, 1.5, 5, 1.5),
                Child = _focusPillText,
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false,
                RenderTransform = _focusPillPos,
            };
            Canvas.SetLeft(_focusPill, 0);
            Canvas.SetTop(_focusPill, 0);

            _layer.AddAdornment(
                AdornmentPositioningBehavior.ViewportRelative,
                null,
                "MyCodingPetSprite",
                _root,
                null);
            _layer.AddAdornment(
                AdornmentPositioningBehavior.ViewportRelative,
                null,
                "MyCodingPetBubble",
                _bubble,
                null);
            _layer.AddAdornment(
                AdornmentPositioningBehavior.ViewportRelative,
                null,
                "MyCodingPetFocusPill",
                _focusPill,
                null);

            _root.MouseEnter += OnMouseEnter;
            _root.MouseLeave += OnMouseLeave;
            _root.MouseLeftButtonDown += OnPetMouseDown;
            _root.MouseMove += OnPetMouseMove;
            _root.MouseLeftButtonUp += OnPetMouseUp;
            _root.LostMouseCapture += OnPetLostMouseCapture;

            SyncFocusPill(PetStore.FocusSnapshot);
            ApplyPositions();
        }

        public void Dispose()
        {
            if (_root.IsMouseCaptured)
            {
                _root.ReleaseMouseCapture();
            }

            _root.MouseEnter -= OnMouseEnter;
            _root.MouseLeave -= OnMouseLeave;
            _root.MouseLeftButtonDown -= OnPetMouseDown;
            _root.MouseMove -= OnPetMouseMove;
            _root.MouseLeftButtonUp -= OnPetMouseUp;
            _root.LostMouseCapture -= OnPetLostMouseCapture;

            _layer.RemoveAdornment(_root);
            _layer.RemoveAdornment(_bubble);
            _layer.RemoveAdornment(_focusPill);
        }

        public void SetVisible(bool visible)
        {
            _root.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
            if (!visible)
            {
                _bubble.Visibility = Visibility.Collapsed;
                _focusPill.Visibility = Visibility.Collapsed;
            }
            else
            {
                SyncFocusPill(PetStore.FocusSnapshot);
            }
        }

        public void SyncFocusPill(FocusSessionSnapshot snap)
        {
            if (!IsLeader || !snap.IsActive || _root.Visibility != Visibility.Visible)
            {
                _focusPill.Visibility = Visibility.Collapsed;
                _lastFocusPillText = string.Empty;
                return;
            }

            var text = snap.OverlayBadgeText;
            if (!string.Equals(text, _lastFocusPillText, StringComparison.Ordinal))
            {
                _lastFocusPillText = text;
                _focusPillText.Text = text;
                _focusPill.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            }

            _focusPill.BorderBrush = snap.Phase switch
            {
                FocusPhase.Focusing => PillFocusBorder,
                FocusPhase.Paused => PillPausedBorder,
                FocusPhase.Overtime => PillOvertimeBorder,
                FocusPhase.Break => PillBreakBorder,
                _ => PillFocusBorder,
            };
            _focusPill.Visibility = Visibility.Visible;
        }

        public void OnFocusStateUpdated(FocusEventArgs e)
        {
            SyncFocusPill(e.Snapshot);

            if (e.SessionCompleted)
            {
                WakeUp();
                _smallHopRemaining = 0.28;
                _squashYSpring.Impulse(-5.2);
                _reactRemaining = 2.6;
                _sprite.SetExpression(PetExpression.Excited);
                if (!PetStore.State.FocusShieldEnabled)
                {
                    _particles.EmitConfetti(CenterX, _ry, 12);
                    if (IsLeader)
                    {
                        ShowBubble(e.EnteredOvertime
                            ? "🍅 Sesi tuntas! Mode Flow aktif ✨"
                            : "🍅 Sesi tuntas! Waktunya istirahat ☕");
                    }
                }
                return;
            }

            if (e.EnteredBreak)
            {
                WakeUp();
                _reactRemaining = 2.0;
                _sprite.SetExpression(PetExpression.Relieved);
                if (IsLeader && !PetStore.State.FocusShieldEnabled)
                {
                    ShowBubble("☕ Istirahat dulu yuk!");
                }
                return;
            }

            if (e.Snapshot.Phase == FocusPhase.Focusing)
            {
                if (_mode == Mode.Zoomies || _mode == Mode.Dancing)
                {
                    _mode = Mode.Wander;
                }
                if (_reactRemaining <= 0)
                {
                    _sprite.SetExpression(PetExpression.TypingFocus);
                }
            }
            else if (e.Snapshot.Phase == FocusPhase.Break)
            {
                if (_mode == Mode.Zoomies || _mode == Mode.Dancing)
                {
                    _mode = Mode.Wander;
                }
                if (_reactRemaining <= 0)
                {
                    _sprite.SetExpression(PetExpression.Relieved);
                }
            }
        }

        public void OnStoreStateUpdated(LinePlatformMap map)
        {
            _sprite.SetHat((PetHat)PetStore.State.SelectedHat, _debugDetectiveActive);
            _sprite.SetEvolution(PetNames.GetEvolutionStage(PetStore.State.Level));
            SyncCustomSkin();

            if (PetStore.State.FocusShieldEnabled)
            {
                _bubble.Visibility = Visibility.Collapsed;
                if (CurrentPlatform != null && !CurrentPlatform.IsFloor)
                {
                    StartJump(ClampXForPlatform(_rx, map.Floor), map.Floor.Top - _size, map.Floor, false, -1, -1, -1);
                }
                else if (_mode == Mode.Zoomies || _mode == Mode.Dancing)
                {
                    _mode = Mode.Wander;
                }
                return;
            }

            if (!PetStore.State.PerchOnCaretLine &&
                (_mode == Mode.Perched ||
                 ((_mode == Mode.Jumping || _mode == Mode.AnticipatingJump) && _jumpTargetIsPerch)))
            {
                StartJump(ClampXForPlatform(_rx, map.Floor), map.Floor.Top - _size, map.Floor, false, -1, -1, -1);
            }

            if (!PetStore.State.ClimbCode && CurrentPlatform != null && !CurrentPlatform.IsFloor)
            {
                StartJump(ClampXForPlatform(_rx, map.Floor), map.Floor.Top - _size, map.Floor, false, -1, -1, -1);
            }
        }

        public void OnPlatformsRebuilt(LinePlatformMap map)
        {
            if (CurrentPlatform != null)
            {
                if (CurrentPlatform.IsFloor)
                {
                    CurrentPlatform = map.Floor;
                    if (IsGroundedMode())
                    {
                        _ry = map.Floor.Top - _size;
                        _rx = ClampXForPlatform(_rx, map.Floor);
                    }
                }
                else
                {
                    var updated = map.FindByLine(CurrentPlatform.LineNumber);
                    if (updated != null)
                    {
                        CurrentPlatform = updated;
                        if (IsGroundedMode())
                        {
                            _ry = updated.Top - _size;
                            _rx = ClampXForPlatform(_rx, updated);
                        }
                    }
                    else if (IsGroundedMode())
                    {
                        EnterFalling();
                    }
                }
            }

            if ((_mode == Mode.Jumping || _mode == Mode.AnticipatingJump) && _jumpTargetPlatform != null)
            {
                if (_jumpTargetPlatform.IsFloor)
                {
                    _jumpTargetPlatform = map.Floor;
                    _jumpTargetY = map.Floor.Top - _size;
                    _jumpTargetX = ClampXForPlatform(_jumpTargetX, map.Floor);
                }
                else
                {
                    var updatedJump = map.FindByLine(_jumpTargetPlatform.LineNumber);
                    if (updatedJump != null)
                    {
                        _jumpTargetPlatform = updatedJump;
                        _jumpTargetY = updatedJump.Top - _size;
                        _jumpTargetX = ClampXForPlatform(_jumpTargetX, updatedJump);
                    }
                    else
                    {
                        _jumpTargetPlatform = map.Floor;
                        _jumpTargetIsPerch = false;
                        _jumpTargetY = map.Floor.Top - _size;
                        _jumpTargetX = ClampXForPlatform(_jumpTargetX, map.Floor);
                    }
                }
            }

            if (_mode == Mode.Climbing && _climbTarget != null)
            {
                var updatedClimb = map.FindByLine(_climbTarget.LineNumber);
                if (updatedClimb != null)
                {
                    _climbTarget = updatedClimb;
                }
                else
                {
                    EnterFalling();
                }
            }

            ApplyPositions();
        }

        public void OnEditorActivity(bool isTyping, bool flowHype, bool flowCheerNow, LinePlatformMap map)
        {
            if (_mode == Mode.Dragging || _mode == Mode.Falling) return;

            var now = _clock.Elapsed.TotalSeconds;
            _lastActivitySec = now;
            WakeUp();

            if (PetStore.State.FocusShieldEnabled)
            {
                return;
            }

            if (flowCheerNow)
            {
                _particles.EmitSparkles(CenterX, _ry, 5);
                ShowBubble(PetQuipCatalog.FlowQuip(Species, _rng));
            }

            if (!PetStore.State.PerchOnCaretLine)
            {
                if (isTyping && _rng.Next(0, 6) == 0)
                {
                    _particles.EmitSparkles(CenterX, _ry, 2);
                }
                return;
            }

            if (!TryGetPerchTarget(out var tx, out var ty, out var lineStart, out var lineNum, out var lineTopRel))
            {
                return;
            }

            if (_mode == Mode.Wander || _mode == Mode.Zoomies || _mode == Mode.Dancing || _mode == Mode.Climbing)
            {
                StartJump(tx, ty, map.FindByLine(lineNum), true, lineStart, lineNum, lineTopRel);
            }
            else if (_mode == Mode.Perched)
            {
                if (lineStart != _perchedLineStartPos)
                {
                    StartJump(tx, ty, map.FindByLine(lineNum), true, lineStart, lineNum, lineTopRel);
                }
                else if (isTyping)
                {
                    _smallHopRemaining = 0.22;
                    _squashYSpring.Impulse(-3.2);
                    if (_reactRemaining <= 0)
                    {
                        _sprite.SetExpression(flowHype ? PetExpression.Excited : PetExpression.TypingFocus);
                    }
                    if (_rng.Next(0, 4) == 0)
                    {
                        _particles.EmitSparkles(CenterX, _ry + 4, 2);
                    }
                }
            }
            else if (_mode == Mode.Jumping || _mode == Mode.AnticipatingJump)
            {
                if (!_jumpTargetIsPerch || lineStart != _perchedLineStartPos)
                {
                    StartJump(tx, ty, map.FindByLine(lineNum), true, lineStart, lineNum, lineTopRel);
                }
            }
        }

        public void OnCompanionTypingCheer(bool flowHype)
        {
            _lastActivitySec = _clock.Elapsed.TotalSeconds;
            WakeUp();

            if (_mode == Mode.Wander && _smallHopRemaining <= 0 && _rng.Next(0, 3) == 0)
            {
                _smallHopRemaining = 0.20;
                _squashYSpring.Impulse(-2.6);
            }

            if (flowHype && _rng.Next(0, 4) == 0)
            {
                _particles.EmitSparkles(CenterX, _ry + 2, 2);
            }
        }

        public void CelebrateLevelUp()
        {
            if (PetStore.State.FocusShieldEnabled) return;
            _particles.EmitConfetti(CenterX, _ry, 12);
            _squashYSpring.Impulse(-6.0);
            _sprite.ImpulseSecondary(120, 0);
            PetSoundService.PlayLevelUp();
            ShowBubble($"LEVEL UP! Lv {PetStore.State.Level} 🎉");
        }

        public void CelebrateMilestone(string message)
        {
            if (PetStore.State.FocusShieldEnabled) return;
            _particles.EmitConfetti(CenterX, _ry, 10);
            _squashYSpring.Impulse(-4.8);
            _sprite.SetExpression(PetExpression.Proud);
            _reactRemaining = 2.4;
            ShowBubble(message);
        }

        public void InspectErrorAt(
            int lineNumber,
            double errorX,
            double lineTopY,
            double lineBottomY,
            LinePlatformMap map)
        {
            if (_mode == Mode.Dragging) return;
            _lastActivitySec = _clock.Elapsed.TotalSeconds;
            WakeUp();

            var platform = map.FindByLine(lineNumber);
            if (platform == null && lineTopY >= 24.0 && lineTopY <= map.Floor.Top - 8.0)
            {
                platform = new LinePlatform
                {
                    Left = Math.Max(4.0, errorX - 24.0),
                    Right = Math.Min(Math.Max(80.0, _view.ViewportWidth - 8.0), Math.Max(errorX + 64.0, 120.0)),
                    Top = lineTopY,
                    LineNumber = lineNumber,
                    IsFloor = false,
                };
            }
            platform ??= map.Floor;

            _reactRemaining = 3.2;
            _sprite.SetExpression(_rng.Next(2) == 0 ? PetExpression.Surprised : PetExpression.Sweat);
            _sprite.SetBadge("🐛", Color.FromRgb(243, 139, 168));
            _sprite.SetGazeTarget((errorX - CenterX) / 80.0, (lineTopY - _ry) / 60.0);

            var targetX = ClampXForPlatform(errorX - _size * 0.5, platform);
            var targetY = Math.Max(4.0, platform.Top - _size);
            CurrentPlatform = platform;
            StartJump(targetX, targetY, platform, isPerch: false, -1, -1, -1);

            _particles.EmitErrorAlert(CenterX, _ry, 3);
            ShowBubble($"Ada error di baris {lineNumber + 1}! 🐛");
        }

        public void CelebrateErrorFixed()
        {
            if (_mode == Mode.Dragging) return;
            _lastActivitySec = _clock.Elapsed.TotalSeconds;
            WakeUp();

            _sprite.SetExpression(_rng.Next(2) == 0 ? PetExpression.Relieved : PetExpression.Proud);
            _sprite.SetBadge("✨", Color.FromRgb(166, 227, 161));
            _reactRemaining = 2.0;
            _smallHopRemaining = 0.28;
            _squashYSpring.Impulse(-5.0);
            _particles.EmitSparkles(CenterX, _ry, 4);
            ShowBubble("Error beres! Mantap ✨");
        }

        public void Greet()
        {
            _sprite.SetExpression(PetExpression.Love);
            _sprite.SetBadge("♥", Color.FromRgb(243, 139, 168));
            _reactRemaining = 1.2;
            _smallHopRemaining = 0.24;
            _squashYSpring.Impulse(-3.8);
        }

        public void SocialHighFive(double extraDelay)
        {
            _sprite.SetExpression(PetExpression.Proud);
            _sprite.SetBadge("🙌", Color.FromRgb(249, 226, 175));
            _reactRemaining = 1.3 + extraDelay;
            _smallHopRemaining = 0.28;
            _squashYSpring.Impulse(-5.5);
            _sprite.ImpulseSecondary(95.0, 0);
        }

        public void StartTagChase(double awayDir)
        {
            _dir = awayDir;
            _mode = Mode.Zoomies;
            _behaviorUntilSec = _clock.Elapsed.TotalSeconds + 1.5;
            _sprite.SetExpression(PetExpression.Excited);
            _sprite.SetBadge("⚡", Color.FromRgb(249, 226, 175));
            _reactRemaining = 1.4;
        }

        public void ReactTagged(double lookDir)
        {
            _dir = lookDir;
            _sprite.SetExpression(PetExpression.Surprised);
            _sprite.SetBadge("!", Color.FromRgb(249, 226, 175));
            _reactRemaining = 1.0;
            _smallHopRemaining = 0.22;
            _squashYSpring.Impulse(-4.0);
        }

        public void QueueIdeActivity(IdeActivityEventArgs e, double delaySec)
        {
            if (delaySec <= 0.005)
            {
                OnIdeActivity(e);
                return;
            }
            _pendingIdeEvent = e;
            _pendingIdeTriggerSec = _clock.Elapsed.TotalSeconds + delaySec;
        }

        public void OnIdeActivity(IdeActivityEventArgs e)
        {
            _lastActivitySec = _clock.Elapsed.TotalSeconds;
            WakeUp();

            switch (e.Kind)
            {
                case IdeActivityKind.DocumentSaved:
                    _sprite.SetExpression(PetExpression.Happy);
                    _sprite.SetBadge("★", Color.FromRgb(249, 226, 175));
                    _reactRemaining = 1.5;
                    _smallHopRemaining = 0.28;
                    _squashYSpring.Impulse(-4.2);
                    _particles.EmitSparkles(CenterX, _ry, IsLeader ? 4 : 2);
                    if (IsLeader && e.LeveledUp)
                    {
                        _particles.EmitConfetti(CenterX, _ry, 14);
                        ShowBubble($"LEVEL UP! Lv {PetStore.State.Level} 🎉");
                    }
                    break;

                case IdeActivityKind.BuildStarted:
                    _sprite.SetExpression(PetExpression.TypingFocus);
                    _sprite.SetBadge("⚙", Color.FromRgb(137, 180, 250));
                    _reactRemaining = 1.4;
                    break;

                case IdeActivityKind.BuildSucceeded:
                    _sprite.SetExpression(PetExpression.Excited);
                    _sprite.SetBadge("🎉", Color.FromRgb(166, 227, 161));
                    _reactRemaining = 2.4;
                    _smallHopRemaining = 0.45;
                    _squashYSpring.Impulse(-6.5);
                    _sprite.ImpulseSecondary(130, 0);
                    if (!PetStore.State.FocusShieldEnabled)
                    {
                        _particles.EmitConfetti(CenterX, _ry, IsLeader ? 14 : 7);
                        if (IsLeader)
                        {
                            if (e.LeveledUp) PetSoundService.PlayLevelUp();
                            else PetSoundService.PlayBuildSuccess();

                            ShowBubble(e.LeveledUp
                                ? $"Build hijau & LEVEL UP Lv {PetStore.State.Level}! 🚀"
                                : "Build sukses! 🎉");
                        }
                    }
                    break;

                case IdeActivityKind.BuildFailed:
                    if (PetStore.State.ConsecutiveBuildFails >= 2)
                    {
                        _sprite.SetExpression(PetExpression.Furious);
                        _sprite.SetBadge("💢", Color.FromRgb(243, 139, 168));
                        _reactRemaining = 2.8;
                        _squashYSpring.Impulse(-4.0);
                        _particles.EmitSteam(CenterX, _ry, IsLeader ? 4 : 2);
                        if (IsLeader)
                        {
                            ShowBubble("Grr! Ayo basmi error-nya bareng 🔥");
                        }
                    }
                    else
                    {
                        _sprite.SetExpression(PetExpression.Sweat);
                        _sprite.SetBadge("💧", Color.FromRgb(243, 139, 168));
                        _reactRemaining = 2.4;
                        if (IsLeader)
                        {
                            ShowBubble("Santai, cek Error List 💪");
                        }
                    }
                    break;

                case IdeActivityKind.DebugBreakEntered:
                    _debugDetectiveActive = true;
                    _sprite.SetHat((PetHat)PetStore.State.SelectedHat, detectiveOverride: true);
                    _sprite.SetExpression(PetExpression.Thinking);
                    _sprite.SetBadge("🔍", Color.FromRgb(249, 226, 175));
                    _reactRemaining = 2.6;
                    _squashYSpring.Impulse(-3.0);
                    if (IsLeader)
                    {
                        ShowBubble("Breakpoint! Mode detektif 🔍");
                    }
                    break;

                case IdeActivityKind.DebugRunEntered:
                    _debugDetectiveActive = false;
                    _sprite.SetHat((PetHat)PetStore.State.SelectedHat, detectiveOverride: false);
                    _sprite.SetExpression(PetExpression.Relieved);
                    _sprite.SetBadge("▶", Color.FromRgb(166, 227, 161));
                    _reactRemaining = 1.6;
                    _smallHopRemaining = 0.24;
                    _squashYSpring.Impulse(-4.0);
                    if (IsLeader)
                    {
                        ShowBubble("Lanjut jalan! 🚀");
                    }
                    break;

                case IdeActivityKind.ExceptionThrown:
                    _debugDetectiveActive = true;
                    _sprite.SetHat((PetHat)PetStore.State.SelectedHat, detectiveOverride: true);
                    _sprite.SetExpression(PetExpression.Surprised);
                    _sprite.SetBadge("💥", Color.FromRgb(243, 139, 168));
                    _reactRemaining = 3.0;
                    _squashYSpring.Impulse(-4.2);
                    if (IsLeader && !string.IsNullOrWhiteSpace(e.Detail))
                    {
                        ShowBubble(e.Detail);
                    }
                    break;

                case IdeActivityKind.VcsCommitted:
                    _sprite.SetExpression(PetExpression.Proud);
                    _sprite.SetBadge("📦", Color.FromRgb(166, 227, 161));
                    _reactRemaining = 2.4;
                    _smallHopRemaining = 0.36;
                    _squashYSpring.Impulse(-5.5);
                    if (!PetStore.IsQuietFocus)
                    {
                        _particles.EmitConfetti(CenterX, _ry, IsLeader ? 10 : 5);
                        if (IsLeader)
                        {
                            if (e.LeveledUp) PetSoundService.PlayLevelUp();
                            else PetSoundService.PlayBuildSuccess();

                            var label = string.Equals(e.SecondaryDetail, "TFS", StringComparison.OrdinalIgnoreCase)
                                ? $"TFS Check-in masuk! {e.Detail} 📦✨"
                                : $"Commit masuk! {e.Detail} 📦✨";
                            ShowBubble(label);
                        }
                    }
                    break;

                case IdeActivityKind.VcsPushed:
                    _sprite.SetExpression(PetExpression.Excited);
                    _sprite.SetBadge("🚀", Color.FromRgb(137, 220, 235));
                    _reactRemaining = 2.6;
                    _smallHopRemaining = 0.42;
                    _squashYSpring.Impulse(-6.0);
                    if (!PetStore.IsQuietFocus)
                    {
                        _particles.EmitConfetti(CenterX, _ry, IsLeader ? 12 : 6);
                        if (IsLeader)
                        {
                            PetSoundService.PlayLevelUp();
                            ShowBubble($"Push ke {e.SecondaryDetail} sukses! 🚀🎉");
                        }
                    }
                    break;

                case IdeActivityKind.VcsPushFailed:
                    _sprite.SetExpression(PetExpression.Surprised);
                    _sprite.SetBadge("⚠", Color.FromRgb(249, 226, 175));
                    _reactRemaining = 2.4;
                    if (IsLeader)
                    {
                        ShowBubble("Push gagal, coba pull/sync dulu 💪");
                    }
                    break;

                case IdeActivityKind.TestRunPassed:
                    _sprite.SetExpression(PetExpression.Excited);
                    _sprite.SetBadge("🧪", Color.FromRgb(166, 227, 161));
                    _reactRemaining = 2.4;
                    _smallHopRemaining = 0.40;
                    _squashYSpring.Impulse(-5.8);
                    if (!PetStore.IsQuietFocus)
                    {
                        _particles.EmitConfetti(CenterX, _ry, IsLeader ? 12 : 6);
                        if (IsLeader)
                        {
                            if (e.LeveledUp) PetSoundService.PlayLevelUp();
                            else PetSoundService.PlayBuildSuccess();
                            ShowBubble($"Test hijau! ({e.CountA} passed) 🧪✨");
                        }
                    }
                    break;

                case IdeActivityKind.TestRunFailed:
                    _sprite.SetExpression(PetExpression.Sweat);
                    _sprite.SetBadge("🧪", Color.FromRgb(243, 139, 168));
                    _reactRemaining = 2.6;
                    if (IsLeader)
                    {
                        ShowBubble($"{e.CountB} test merah, yuk debug bareng 🔍");
                    }
                    break;
            }
        }

        public void OnWarningMood(int warningCount, int todoCount)
        {
            if (_mode == Mode.Dragging || _mode == Mode.Sleeping || PetStore.IsQuietFocus) return;
            _sprite.SetExpression(PetExpression.Thinking);
            _sprite.SetBadge("📝", Color.FromRgb(249, 226, 175));
            _reactRemaining = 2.2;
            ShowBubble($"Ada {warningCount} warning & {todoCount} TODO di layar 📝");
        }

        private void SyncCustomSkin()
        {
            if (!IsLeader || string.IsNullOrWhiteSpace(PetStore.State.ActiveCustomSkinId))
            {
                _sprite.SetCustomSkin(null);
                return;
            }

            var skins = CustomSkinLoader.LoadAll();
            CustomPixelPetDefinition? match = null;
            for (var i = 0; i < skins.Count; i++)
            {
                if (string.Equals(skins[i].Id, PetStore.State.ActiveCustomSkinId, StringComparison.Ordinal))
                {
                    match = skins[i];
                    break;
                }
            }
            _sprite.SetCustomSkin(match);
        }

        public void Step(
            double now,
            double dt,
            LinePlatformMap map,
            bool hasMouseGaze = false,
            double mouseX = 0.0,
            double mouseY = 0.0,
            bool recentlyTyped = false)
        {
            // Auto-Ghost & Alt click-through fade
            var baseOpacity = IsLeader ? 0.95 : 0.90;
            var altHeld = (Keyboard.Modifiers & ModifierKeys.Alt) == ModifierKeys.Alt;
            double targetOpacity = baseOpacity;
            if (altHeld)
            {
                _root.IsHitTestVisible = false;
                targetOpacity = 0.22;
            }
            else
            {
                _root.IsHitTestVisible = true;
                if (PetStore.State.AutoGhostMode && _mode != Mode.Dragging && hasMouseGaze)
                {
                    var dx = mouseX - CenterX;
                    var dy = mouseY - (_ry + _size * 0.5);
                    if ((dx * dx + dy * dy) < 6400.0 && (recentlyTyped || !_isHovered))
                    {
                        targetOpacity = 0.30;
                    }
                }
            }
            _root.Opacity = PetMotionMath.Damp(_root.Opacity, targetOpacity, 14.0, dt);
            if (_pendingIdeEvent != null && now >= _pendingIdeTriggerSec)
            {
                var pending = _pendingIdeEvent;
                _pendingIdeEvent = null;
                OnIdeActivity(pending);
            }

            if (_bubble.Visibility == Visibility.Visible && now >= _bubbleHideAtSec)
            {
                _bubble.Visibility = Visibility.Collapsed;
            }

            // Late-night cozy care check (leader only)
            if (IsLeader && _mode != Mode.Sleeping && _mode != Mode.Dragging &&
                _reactRemaining <= 0 && now >= _nextLateNightQuipSec)
            {
                var hour = DateTime.Now.Hour;
                if (hour >= 22 || hour < 5)
                {
                    _nextLateNightQuipSec = now + 720.0;
                    _sprite.SetExpression(PetExpression.Relieved);
                    _sprite.SetBadge("☕", Color.FromRgb(249, 226, 175));
                    _reactRemaining = 2.4;
                    ShowBubble(LateNightQuips[_rng.Next(LateNightQuips.Length)]);
                }
                else
                {
                    _nextLateNightQuipSec = now + 300.0;
                }
            }

            if (_reactRemaining > 0)
            {
                _reactRemaining -= dt;
                if (_reactRemaining <= 0)
                {
                    _reactRemaining = 0;
                    if (_mode != Mode.Sleeping && _mode != Mode.Dragging)
                    {
                        _sprite.ClearBadge();
                        _sprite.SetExpression(_isHovered ? PetExpression.Look : PetExpression.Neutral);
                    }
                }
            }

            // Update smooth eye gaze target (mouse cursor > jump target > movement/idle)
            if (_mode == Mode.Sleeping)
            {
                _sprite.SetGazeTarget(0.0, 0.2);
            }
            else if (hasMouseGaze && Math.Abs(mouseX - CenterX) < 260.0 && Math.Abs(mouseY - (_ry + _size * 0.5)) < 180.0)
            {
                var lookX = PetMotionMath.Clamp((mouseX - CenterX) / 90.0, -1.0, 1.0) * (_visualFlipX >= 0 ? 1.0 : -1.0);
                var lookY = PetMotionMath.Clamp((mouseY - (_ry + _size * 0.5)) / 70.0, -1.0, 1.0);
                _sprite.SetGazeTarget(lookX, lookY);
            }
            else if (_mode == Mode.AnticipatingJump || _mode == Mode.Jumping)
            {
                var lookX = (_jumpTargetX - _rx) >= 0 ? 0.65 : -0.65;
                var lookY = (_jumpTargetY < _ry) ? -0.65 : 0.45;
                _sprite.SetGazeTarget(lookX * (_visualFlipX >= 0 ? 1.0 : -1.0), lookY);
            }
            else if (_wasPaused)
            {
                if (now >= _nextIdleLookAtSec)
                {
                    _nextIdleLookAtSec = now + 1.1 + _rng.NextDouble() * 1.4;
                    _idleLookX = (_rng.NextDouble() - 0.5) * 1.5;
                }
                _sprite.SetGazeTarget(_idleLookX, 0.0);
            }
            else
            {
                _sprite.SetGazeTarget(0.35, 0.0);
            }

            // Smooth spring squash & stretch + Clawd pixel-dance pulses
            var squashTargetY = _mode == Mode.AnticipatingJump ? 0.74 : 1.0;
            if (_clawdPulseRemaining > 0)
            {
                _clawdPulseRemaining = Math.Max(0.0, _clawdPulseRemaining - dt);
                var pulse = Math.Abs(Math.Sin(_clawdPulseRemaining * Math.PI * 3.0 / 0.72));
                var sy = 1.0 - 0.24 * pulse;
                _squashYSpring.Snap(sy);
                _squash.ScaleY = sy;
                _squash.ScaleX = 1.0 + 0.20 * pulse;
            }
            else
            {
                var sy = PetMotionMath.Clamp(_squashYSpring.Step(squashTargetY, 260.0, 16.0, dt), 0.68, 1.32);
                _squash.ScaleY = sy;
                _squash.ScaleX = PetMotionMath.Clamp(2.0 - sy, 0.72, 1.35);
            }

            // Smooth direction flip with subtle turn follow-through
            var prevFlip = _visualFlipX;
            _visualFlipX = PetMotionMath.Damp(_visualFlipX, _dir, 22.0, dt);
            if (Math.Abs(_visualFlipX) < 0.08)
            {
                _visualFlipX = _dir >= 0 ? 0.08 : -0.08;
            }
            if (Math.Sign(prevFlip) != Math.Sign(_visualFlipX))
            {
                _sprite.ImpulseSecondary(0.0, _dir * 12.0);
            }
            _flip.ScaleX = _visualFlipX;

            // Small hop
            var hopOffset = 0.0;
            if (_smallHopRemaining > 0)
            {
                _smallHopRemaining = Math.Max(0.0, _smallHopRemaining - dt);
                var p = 1.0 - (_smallHopRemaining / 0.28);
                hopOffset = -8.5 * Math.Sin(Math.Max(0, Math.Min(1, p)) * Math.PI);
            }

            // Trick spin/backflip
            if (_trickRemaining > 0)
            {
                _trickRemaining = Math.Max(0.0, _trickRemaining - dt);
                var progress = 1.0 - (_trickRemaining / _trickDuration);
                var eased = PetMotionMath.EaseInOutQuad(progress);
                if (Species == PetSpecies.Claude)
                {
                    _sprite.AnimateRays(eased * 720.0);
                    _trickRotate.Angle = 0;
                }
                else
                {
                    _trickRotate.Angle = eased * 360.0 * _dir;
                }
                if (_trickRemaining == 0)
                {
                    _trickRotate.Angle = 0;
                }
            }

            var targetTilt = 0.0;

            switch (_mode)
            {
                case Mode.Wander:
                    targetTilt = StepWander(now, dt, hopOffset, map);
                    break;
                case Mode.Zoomies:
                    targetTilt = StepZoomies(now, dt, hopOffset, map);
                    break;
                case Mode.Dancing:
                    targetTilt = StepDancing(now, dt, map);
                    break;
                case Mode.AnticipatingJump:
                    targetTilt = StepAnticipatingJump(now, dt);
                    break;
                case Mode.Jumping:
                    targetTilt = StepJumping(now, dt);
                    break;
                case Mode.Climbing:
                    targetTilt = StepClimbing(now, dt);
                    break;
                case Mode.Perched:
                    targetTilt = StepPerched(now, dt, hopOffset, map);
                    break;
                case Mode.Dragging:
                    targetTilt = StepDragging(now, dt);
                    break;
                case Mode.Falling:
                    targetTilt = StepFalling(now, dt, map);
                    break;
                case Mode.Sleeping:
                    StepSleeping(now, dt);
                    break;
            }

            // Volty thunder shake override or spring-damped body tilt
            if (_voltyShakeRemaining > 0)
            {
                _voltyShakeRemaining = Math.Max(0.0, _voltyShakeRemaining - dt);
                _sprite.SetTilt(Math.Sin(now * 55.0) * 10.0);
                if (_voltyShakeRemaining == 0)
                {
                    _tiltSpring.Snap(0.0);
                    _sprite.SetTilt(0);
                }
            }
            else
            {
                _sprite.SetTilt(_tiltSpring.Step(targetTilt, 180.0, 15.0, dt));
            }

            // Cozy ambient particles for Finny & Sprout (paused in LowPowerMode or FocusShield)
            if (_mode != Mode.Sleeping && _mode != Mode.Dragging && !PetStore.State.LowPowerMode && !PetStore.State.FocusShieldEnabled && now >= _nextAmbientParticleSec)
            {
                if (Species == PetSpecies.Finny)
                {
                    _nextAmbientParticleSec = now + 3.5 + _rng.NextDouble() * 2.5;
                    _particles.EmitBubbles(CenterX + 4.0 * _dir, _ry + 4.0, 2);
                }
                else if (Species == PetSpecies.Sprout && (_mode == Mode.Wander || _mode == Mode.Jumping || _mode == Mode.Zoomies))
                {
                    _nextAmbientParticleSec = now + 5.0 + _rng.NextDouble() * 3.0;
                    _particles.EmitLeaves(CenterX, _ry + 2.0, 1);
                }
                else
                {
                    _nextAmbientParticleSec = now + 4.0;
                }
            }

            ApplyPositions(now);
        }

        private bool IsGroundedMode()
        {
            return _mode == Mode.Wander ||
                   _mode == Mode.Zoomies ||
                   _mode == Mode.Dancing ||
                   _mode == Mode.Sleeping;
        }

        private double StepWander(double now, double dt, double hopOffset, LinePlatformMap map)
        {
            if (CurrentPlatform == null) CurrentPlatform = map.Floor;

            if (!PetStore.State.ClimbCode && !CurrentPlatform.IsFloor)
            {
                StartJump(ClampXForPlatform(_rx, map.Floor), map.Floor.Top - _size, map.Floor, false, -1, -1, -1);
                return 0.0;
            }

            _ry = CurrentPlatform.Top - _size;
            _sprite.SetAirborneFactor(Math.Min(1.0, Math.Abs(hopOffset) / 16.0));

            var lowHunger = PetStore.State.Hunger < 30;
            var lowEnergy = PetStore.State.Energy < 20;
            var isLowStat = lowHunger || lowEnergy;
            var shieldOn = PetStore.State.FocusShieldEnabled;
            var focusPhase = PetStore.FocusPhase;
            var isCalmFocus = focusPhase == FocusPhase.Focusing || focusPhase == FocusPhase.Break;

            if (shieldOn)
            {
                _hop.Y = 0;
                _walkPhase += dt * 0.55 * _tempoScale;
                _sprite.StepMotion(_walkPhase, dt, 0.0, 0.7, airborne: false);
                if (_trickRemaining <= 0) _sprite.AnimateRays((now + _phaseSeed) * 16.0);
                StepBlink(now);
                return 0.0;
            }

            if (now - _lastActivitySec > SleepAfterIdleSec)
            {
                EnterSleep(now);
                return 0.0;
            }

            // Occasional autonomous zoomies / dance (suppressed when hungry/tired or in Focus/Break calm mode)
            if (!isLowStat && !isCalmFocus && !_isHovered && _reactRemaining <= 0 && now >= _nextBehaviorAtSec)
            {
                _nextBehaviorAtSec = now + 18.0 + _rng.NextDouble() * 20.0;
                var roll = _rng.Next(0, 3);
                if (roll == 0)
                {
                    _mode = Mode.Zoomies;
                    _behaviorUntilSec = now + 2.0 + _rng.NextDouble() * 1.1;
                    _sprite.SetExpression(PetExpression.Excited);
                    return 8.0;
                }
                if (roll == 1)
                {
                    StartDance();
                    return 0.0;
                }
            }

            // Periodic code-platform navigation decision (calmer during Focus)
            if (PetStore.State.ClimbCode && !_isHovered && _reactRemaining <= 0 && now >= _nextDecisionAtSec)
            {
                _nextDecisionAtSec = now + (isCalmFocus ? 7.0 : 2.5) + _rng.NextDouble() * (isCalmFocus ? 6.0 : 2.5);
                if (!isCalmFocus && TryMakePlatformDecision(now, map))
                {
                    return 0.0;
                }
            }

            var isPaused = _isHovered || now < _pauseUntilSec;
            if (!isPaused && now >= _nextPauseAtSec)
            {
                _pauseUntilSec = now + 1.1 + _rng.NextDouble() * 1.3;
                _nextPauseAtSec = _pauseUntilSec + 4.5 + _rng.NextDouble() * 4.5;
                if (_reactRemaining <= 0)
                {
                    if (lowHunger)
                    {
                        _sprite.SetExpression(PetExpression.Sad);
                        _sprite.SetBadge("🍖", Color.FromRgb(249, 226, 175));
                    }
                    else if (lowEnergy)
                    {
                        _sprite.SetExpression(PetExpression.Sleepy);
                        _sprite.SetBadge("💤", Color.FromRgb(137, 180, 250));
                    }
                    else
                    {
                        var exprRoll = _rng.Next(0, 10);
                        if (exprRoll < 3)
                        {
                            _sprite.SetExpression(PetExpression.Wink);
                        }
                        else if (exprRoll < 6)
                        {
                            _sprite.SetExpression(PetExpression.Thinking);
                        }
                        else if (exprRoll == 6)
                        {
                            _sprite.SetExpression(PetExpression.Idea);
                            _particles.EmitIdeaSpark(CenterX, _ry);
                            _squashYSpring.Impulse(-3.5);
                        }
                        else if (exprRoll == 7)
                        {
                            _sprite.SetExpression(PetExpression.Cool);
                        }
                        else if (exprRoll == 8)
                        {
                            _sprite.SetExpression(PetExpression.Proud);
                        }
                        else
                        {
                            _sprite.SetExpression(PetExpression.Look);
                        }
                    }
                }
                isPaused = true;
            }
            else if (_wasPaused && !isPaused && _reactRemaining <= 0)
            {
                _sprite.ClearBadge();
                _sprite.SetExpression(focusPhase == FocusPhase.Focusing
                    ? PetExpression.TypingFocus
                    : focusPhase == FocusPhase.Break
                        ? PetExpression.Relieved
                        : PetExpression.Neutral);
            }
            _wasPaused = isPaused;

            if (isPaused)
            {
                _hop.Y = hopOffset;
                _walkPhase += dt * 0.65 * _tempoScale;
                _sprite.StepMotion(_walkPhase, dt, 0.0, _isHovered ? 2.2 : 0.9, airborne: false);
                if (_trickRemaining <= 0) _sprite.AnimateRays((now + _phaseSeed) * 22.0);
                StepBlink(now);
                return _isHovered ? 6.0 * _dir : 0.0;
            }

            GetPlatformXBounds(CurrentPlatform, out var minX, out var maxX);
            var speedMult = isLowStat || focusPhase == FocusPhase.Focusing
                ? 0.55
                : focusPhase == FocusPhase.Break
                    ? 0.72
                    : 1.0;
            var speed = (IsLeader ? WalkSpeedLeaderPxPerSec : WalkSpeedCompanionPxPerSec) * _tempoScale * speedMult;
            _rx += _dir * speed * dt;

            if (_rx <= minX)
            {
                _rx = minX;
                if (PetStore.State.ClimbCode && _rng.Next(0, 10) < 4 && TryMakePlatformDecision(now, map))
                {
                    return 0.0;
                }
                _dir = 1.0;
            }
            else if (_rx >= maxX)
            {
                _rx = maxX;
                if (PetStore.State.ClimbCode && _rng.Next(0, 10) < 4 && TryMakePlatformDecision(now, map))
                {
                    return 0.0;
                }
                _dir = -1.0;
            }

            _walkPhase += dt * 1.15 * _tempoScale;
            _hop.Y = hopOffset - Math.Abs(Math.Sin(_walkPhase * 8.0)) * 2.6;
            _sprite.StepMotion(_walkPhase, dt, 1.0, 1.3, airborne: false);
            if (_trickRemaining <= 0) _sprite.AnimateRays((now + _phaseSeed) * 40.0);

            StepBlink(now);
            return 3.5;
        }

        private bool TryMakePlatformDecision(double now, LinePlatformMap map)
        {
            if (CurrentPlatform == null) return false;

            var roll = _rng.Next(0, 100);
            if (roll < 40)
            {
                if (_rng.Next(0, 2) == 0) _dir = -_dir;
                return false;
            }

            if (roll < 70)
            {
                var target = map.PickJumpTarget(CurrentPlatform, CenterX, _rng);
                if (target != null)
                {
                    var tx = ClampXForPlatform(_rx, target);
                    StartJump(tx, target.Top - _size, target, false, -1, -1, -1);
                    return true;
                }
            }
            else if (roll < 90)
            {
                var climbTarget = map.PickClimbTarget(CurrentPlatform, CenterX);
                if (climbTarget != null)
                {
                    _climbTarget = climbTarget;
                    _mode = Mode.Climbing;
                    _hop.Y = 0;
                    _nextDustEmitSec = now;
                    _sprite.SetExpression(PetExpression.TypingFocus);
                    return true;
                }

                var jumpTarget = map.PickJumpTarget(CurrentPlatform, CenterX, _rng);
                if (jumpTarget != null)
                {
                    var tx = ClampXForPlatform(_rx, jumpTarget);
                    StartJump(tx, jumpTarget.Top - _size, jumpTarget, false, -1, -1, -1);
                    return true;
                }
            }
            else
            {
                _pauseUntilSec = now + 1.0 + _rng.NextDouble();
                _sprite.SetExpression(_rng.Next(0, 2) == 0 ? PetExpression.Look : PetExpression.Wink);
                return false;
            }

            return false;
        }

        private double StepClimbing(double now, double dt)
        {
            if (_climbTarget == null || !PetStore.State.ClimbCode)
            {
                EnterFalling();
                return 0.0;
            }

            var targetY = _climbTarget.Top - _size;
            _ry -= ClimbSpeedPxPerSec * dt;
            _hop.Y = 0;
            _walkPhase += dt * 1.45 * _tempoScale;
            _sprite.SetAirborneFactor(0.15);
            _sprite.StepMotion(_walkPhase, dt, 1.5, 2.0, airborne: false);
            if (_trickRemaining <= 0) _sprite.AnimateRays((now + _phaseSeed) * 120.0);

            if (now >= _nextDustEmitSec)
            {
                _nextDustEmitSec = now + 0.35;
                _particles.EmitDust(CenterX, _ry + _size - 4, 1);
            }

            if (_ry <= targetY)
            {
                _ry = targetY;
                CurrentPlatform = _climbTarget;
                _climbTarget = null;
                _rx = ClampXForPlatform(_rx, CurrentPlatform);
                _squashYSpring.Impulse(-6.0);
                _sprite.ImpulseSecondary(115.0, 0);
                _sprite.SetAirborneFactor(0);
                _particles.EmitDust(CenterX, _ry + _size - 3, 3);
                _mode = Mode.Wander;
                if (_reactRemaining <= 0)
                {
                    _sprite.SetExpression(PetExpression.Neutral);
                }
                return 0.0;
            }

            return Math.Sin((now + _phaseSeed) * 14.0) * 5.0;
        }

        private double StepZoomies(double now, double dt, double hopOffset, LinePlatformMap map)
        {
            if (CurrentPlatform == null) CurrentPlatform = map.Floor;
            _ry = CurrentPlatform.Top - _size;

            if (now >= _behaviorUntilSec)
            {
                _mode = Mode.Wander;
                if (_reactRemaining <= 0)
                {
                    _sprite.ClearBadge();
                    _sprite.SetExpression(PetExpression.Neutral);
                }
                return 0.0;
            }

            GetPlatformXBounds(CurrentPlatform, out var minX, out var maxX);
            if (maxX - minX < 18.0)
            {
                _mode = Mode.Wander;
                return 0.0;
            }

            _rx += _dir * ZoomieSpeedPxPerSec * _tempoScale * dt;
            if (_rx <= minX)
            {
                _rx = minX;
                _dir = 1.0;
                _particles.EmitDust(CenterX, _ry + _size - 4, 3);
            }
            else if (_rx >= maxX)
            {
                _rx = maxX;
                _dir = -1.0;
                _particles.EmitDust(CenterX, _ry + _size - 4, 3);
            }

            if (now >= _nextDustEmitSec)
            {
                _nextDustEmitSec = now + 0.14;
                _particles.EmitDust(_rx + (_dir > 0 ? 4 : _size - 4), _ry + _size - 4, 1);
            }

            _walkPhase += dt * 1.9 * _tempoScale;
            _hop.Y = hopOffset - Math.Abs(Math.Sin(_walkPhase * 9.5)) * 4.5;
            _sprite.SetAirborneFactor(0.2);
            _sprite.StepMotion(_walkPhase, dt, 1.8, 2.5, airborne: false);
            if (_trickRemaining <= 0) _sprite.AnimateRays((now + _phaseSeed) * 210.0);
            return 10.0;
        }

        private double StepDancing(double now, double dt, LinePlatformMap map)
        {
            if (CurrentPlatform == null) CurrentPlatform = map.Floor;
            _ry = CurrentPlatform.Top - _size;

            if (now >= _behaviorUntilSec)
            {
                _mode = Mode.Wander;
                _hop.Y = 0;
                _trickRotate.Angle = 0;
                _rx = ClampXForPlatform(_rx, CurrentPlatform);
                if (_reactRemaining <= 0)
                {
                    _sprite.ClearBadge();
                    _sprite.SetExpression(PetExpression.Neutral);
                }
                return 0.0;
            }

            _walkPhase += dt * 1.4 * _tempoScale;
            var beat = (now + _phaseSeed) * 11.0;
            double tilt = 0.0;

            switch (_danceStyle)
            {
                case DanceStyle.SideShuffle:
                    GetPlatformXBounds(CurrentPlatform, out var minX, out var maxX);
                    var shuffleOffset = Math.Sin(beat * 0.5) * 14.0;
                    _rx = Math.Max(minX, Math.Min(maxX, _danceOriginX + shuffleOffset));
                    _hop.Y = -Math.Abs(Math.Sin(beat)) * 4.5;
                    tilt = Math.Cos(beat * 0.5) * 11.0;
                    break;

                case DanceStyle.SpinHop:
                    _hop.Y = -Math.Abs(Math.Sin(beat * 0.7)) * 9.0;
                    if (Species == PetSpecies.Claude)
                    {
                        _sprite.AnimateRays((now + _phaseSeed) * 320.0);
                    }
                    else if (_trickRemaining <= 0)
                    {
                        _trickRotate.Angle = Math.Sin(beat * 0.35) * 24.0;
                    }
                    tilt = Math.Sin(beat * 0.7) * 8.0;
                    break;

                case DanceStyle.HappyWiggle:
                    _hop.Y = -Math.Abs(Math.Sin(beat * 1.25)) * 4.0;
                    tilt = Math.Sin(beat * 1.25) * 18.0;
                    break;

                default: // BounceGroove
                    _hop.Y = -Math.Abs(Math.Sin(beat)) * 6.5;
                    tilt = Math.Sin(beat * 0.5) * 14.0;
                    break;
            }

            _sprite.SetAirborneFactor(Math.Abs(_hop.Y) / 12.0);
            _sprite.StepMotion(_walkPhase, dt, 1.2, 2.8, airborne: false);
            if (_trickRemaining <= 0 && _danceStyle != DanceStyle.SpinHop)
            {
                _sprite.AnimateRays((now + _phaseSeed) * 140.0);
            }

            if (now >= _nextNoteEmitSec)
            {
                _nextNoteEmitSec = now + 0.55;
                _particles.EmitMusicNote(CenterX, _ry);
            }

            return tilt;
        }

        private double StepAnticipatingJump(double now, double dt)
        {
            _walkPhase += dt * 0.5 * _tempoScale;
            _sprite.StepMotion(_walkPhase, dt, 0.0, 1.8, airborne: false);
            _sprite.SetAirborneFactor(0.0);
            _hop.Y = 0;

            if (now >= _anticipateUntilSec)
            {
                _jumpStartSec = now;
                _mode = Mode.Jumping;
                _squashYSpring.Impulse(5.5);
                _sprite.ImpulseSecondary(-120.0, (_jumpTargetX - _jumpStartX) * 0.45);
                _particles.EmitDust(CenterX, _ry + _size - 4, 2);

                if (_reactRemaining <= 0)
                {
                    _sprite.SetExpression(PetExpression.Excited);
                }
            }

            return -6.0;
        }

        private double StepJumping(double now, double dt)
        {
            var rawT = Math.Min(1.0, (now - _jumpStartSec) / _jumpDurationSec);
            var smoothT = 0.65 * rawT + 0.35 * PetMotionMath.EaseInOutQuad(rawT);
            _rx = _jumpStartX + (_jumpTargetX - _jumpStartX) * smoothT;

            var arc = 22.0 + Math.Min(64.0, Math.Abs(_jumpTargetY - _jumpStartY) * 0.32);
            var lift = arc * 4.0 * rawT * (1.0 - rawT);
            _ry = _jumpStartY + (_jumpTargetY - _jumpStartY) * rawT - lift;
            _hop.Y = 0;

            _walkPhase += dt * 1.4 * _tempoScale;
            _sprite.SetAirborneFactor(Math.Min(1.0, lift / 40.0));
            _sprite.StepMotion(_walkPhase, dt, 0.5, 2.0, airborne: true);
            if (_trickRemaining <= 0) _sprite.AnimateRays((now + _phaseSeed) * 200.0);

            if (rawT >= 1.0)
            {
                _rx = _jumpTargetX;
                _ry = _jumpTargetY;
                _squashYSpring.Impulse(-7.0);
                _sprite.ImpulseSecondary(140.0, 0.0);
                _sprite.SetAirborneFactor(0);
                _particles.EmitDust(CenterX, _ry + _size - 4, 3);

                if (_jumpTargetPlatform != null)
                {
                    CurrentPlatform = _jumpTargetPlatform;
                }

                _mode = _jumpTargetIsPerch ? Mode.Perched : Mode.Wander;
                if (_reactRemaining <= 0)
                {
                    _sprite.SetExpression(_isHovered ? PetExpression.Look : PetExpression.Neutral);
                }
                return 0.0;
            }

            return (0.5 - rawT) * -18.0;
        }

        private double StepPerched(double now, double dt, double hopOffset, LinePlatformMap map)
        {
            if (now - _lastActivitySec > IdleReturnToPlatformSec)
            {
                if (PetStore.State.ClimbCode)
                {
                    var linePlat = FindPlatformForPerch(map);
                    if (linePlat != null)
                    {
                        CurrentPlatform = linePlat;
                        StartJump(ClampXForPlatform(_rx, linePlat), linePlat.Top - _size, linePlat, false, -1, -1, -1);
                        return 0.0;
                    }
                }

                StartJump(ClampXForPlatform(_rx, map.Floor), map.Floor.Top - _size, map.Floor, false, -1, -1, -1);
                return 0.0;
            }

            if (!TryGetPerchTarget(out var tx, out var ty, out var lineStart, out var lineNum, out var lineTopRel))
            {
                StartJump(ClampXForPlatform(_rx, map.Floor), map.Floor.Top - _size, map.Floor, false, -1, -1, -1);
                return 0.0;
            }

            if (lineStart != _perchedLineStartPos)
            {
                StartJump(tx, ty, map.FindByLine(lineNum), true, lineStart, lineNum, lineTopRel);
                return 0.0;
            }

            var deltaX = tx - _rx;
            _rx = PetMotionMath.Damp(_rx, tx, 16.0, dt);
            _ry = ty;
            _hop.Y = hopOffset;

            var moving = Math.Abs(deltaX) > 2.0;
            _walkPhase += dt * (moving ? 1.15 : 0.65) * _tempoScale;
            _sprite.SetAirborneFactor(Math.Min(1.0, Math.Abs(hopOffset) / 14.0));
            _sprite.StepMotion(_walkPhase, dt, moving ? 0.9 : 0.0, 1.4, airborne: false);
            if (_trickRemaining <= 0) _sprite.AnimateRays((now + _phaseSeed) * 50.0);

            StepBlink(now);
            return moving ? Math.Sign(deltaX) * 5.0 : (_isHovered ? 6.0 * _dir : 0.0);
        }

        private LinePlatform? FindPlatformForPerch(LinePlatformMap map)
        {
            var byLine = map.FindByLine(_perchedLineNumber);
            if (byLine != null) return byLine;

            if (_perchedLineTopRel >= 0)
            {
                for (var i = 0; i < map.Platforms.Count; i++)
                {
                    var p = map.Platforms[i];
                    if (!p.IsFloor && Math.Abs(p.Top - _perchedLineTopRel) < 2.0)
                    {
                        return p;
                    }
                }
            }

            return null;
        }

        private double StepDragging(double now, double dt)
        {
            _hop.Y = 0;
            _walkPhase += dt * 1.2 * _tempoScale;
            _sprite.SetAirborneFactor(0.95);
            _sprite.StepMotion(_walkPhase, dt, 0.0, 2.2, airborne: true);
            if (_trickRemaining <= 0) _sprite.AnimateRays((now + _phaseSeed) * 120.0);
            return Math.Sin((now + _phaseSeed) * 14.0) * 14.0;
        }

        private double StepFalling(double now, double dt, LinePlatformMap map)
        {
            var prevBottom = _ry + _size;

            _fallVy += GravityPxPerSec2 * dt;
            _rx += _fallVx * dt;
            _ry += _fallVy * dt;

            var minX = 6.0;
            var maxX = Math.Max(minX + 4.0, _view.ViewportWidth - _size - 6.0);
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

            var newBottom = _ry + _size;
            var heightAboveFloor = Math.Max(0.0, map.Floor.Top - newBottom);
            _walkPhase += dt * 1.1 * _tempoScale;
            _sprite.SetAirborneFactor(Math.Min(1.0, heightAboveFloor / 60.0));
            _sprite.StepMotion(_walkPhase, dt, 0.0, 1.8, airborne: true);
            if (_trickRemaining <= 0) _sprite.AnimateRays((now + _phaseSeed) * 240.0);

            LinePlatform? landed = null;
            if (_fallVy >= 0)
            {
                if (PetStore.State.ClimbCode)
                {
                    landed = map.FindLandingBetween(CenterX, prevBottom, newBottom);
                }
                else if (newBottom >= map.Floor.Top)
                {
                    landed = map.Floor;
                }
            }

            if (landed == null && newBottom >= map.Floor.Top)
            {
                landed = map.Floor;
            }

            if (landed != null)
            {
                _ry = landed.Top - _size;
                _squashYSpring.Impulse(-7.5);
                _sprite.ImpulseSecondary(150.0, 0.0);
                _particles.EmitDust(CenterX, _ry + _size - 4, 4);

                if (!_hasBouncedOnce && Math.Abs(_fallVy) > 150.0)
                {
                    _hasBouncedOnce = true;
                    _fallVy = -_fallVy * 0.36;
                    _fallVx *= 0.65;
                }
                else
                {
                    CurrentPlatform = landed;
                    _rx = ClampXForPlatform(_rx, landed);
                    _mode = Mode.Wander;
                    _fallVx = 0;
                    _fallVy = 0;
                    _sprite.SetAirborneFactor(0);
                    if (_reactRemaining <= 0)
                    {
                        _sprite.SetExpression(PetExpression.Happy);
                        _reactRemaining = 0.9;
                    }
                    return 0.0;
                }
            }

            return Math.Max(-22.0, Math.Min(22.0, _fallVx * 0.06));
        }

        private void EnterFalling()
        {
            _mode = Mode.Falling;
            _fallVx = 0;
            _fallVy = 0;
            _hasBouncedOnce = false;
            CurrentPlatform = null;
        }

        private void EnterSleep(double now)
        {
            _mode = Mode.Sleeping;
            _hop.Y = 0;
            _tiltSpring.Snap(0.0);
            _sprite.SetTilt(0);
            _sprite.SetAirborneFactor(0);
            _sprite.SetExpression(PetExpression.Sleepy);
            _sprite.SetBadge("Zzz", Color.FromRgb(137, 180, 250));
            _nextSleepZEmitSec = now + 0.5;
        }

        private void WakeUp()
        {
            if (_mode != Mode.Sleeping) return;
            _mode = Mode.Wander;
            _sprite.ClearBadge();
            _sprite.SetExpression(PetExpression.Neutral);
            _squashYSpring.Impulse(-2.5);
        }

        private void StepSleeping(double now, double dt)
        {
            if (CurrentPlatform != null)
            {
                _ry = CurrentPlatform.Top - _size;
            }

            _walkPhase += dt * 0.55;
            _hop.Y = Math.Sin((now + _phaseSeed) * 2.0) * 1.1;
            _sprite.SetAirborneFactor(0);
            _sprite.StepMotion(_walkPhase, dt, 0.0, 0.35, airborne: false, sleeping: true);
            _sprite.SetBadge(((int)now % 2 == 0) ? "Zzz" : "zZ", Color.FromRgb(137, 180, 250));

            if (now >= _nextSleepZEmitSec)
            {
                _nextSleepZEmitSec = now + 1.45;
                _particles.EmitSleepZ(_rx + _size * 0.65, _ry + 4);
            }
        }

        private void StepBlink(double now)
        {
            if (_reactRemaining > 0 || _isHovered) return;

            if (now >= _nextBlinkAtSec)
            {
                _blinkUntilSec = now + 0.14;
                _nextBlinkAtSec = now + 3.0 + _rng.NextDouble() * 3.0;
                _sprite.SetExpression(PetExpression.Blink);
            }
            else if (_blinkUntilSec > 0 && now >= _blinkUntilSec)
            {
                _blinkUntilSec = 0;
                _sprite.SetExpression(PetExpression.Neutral);
            }
        }

        private void StartJump(
            double targetX,
            double targetY,
            LinePlatform? targetPlatform,
            bool isPerch,
            int perchLineStartPos,
            int perchLineNumber,
            double perchLineTopRel)
        {
            _jumpStartX = _rx;
            _jumpStartY = _ry;
            _jumpTargetX = targetPlatform != null ? ClampXForPlatform(targetX, targetPlatform) : targetX;
            _jumpTargetY = targetY;
            _jumpTargetPlatform = targetPlatform;
            _jumpTargetIsPerch = isPerch;
            _perchedLineStartPos = perchLineStartPos;
            _perchedLineNumber = perchLineNumber;
            _perchedLineTopRel = perchLineTopRel;

            var dx = _jumpTargetX - _jumpStartX;
            var dy = _jumpTargetY - _jumpStartY;
            var dist = Math.Sqrt(dx * dx + dy * dy);

            _jumpDurationSec = Math.Max(0.28, Math.Min(0.62, 0.28 + dist / 900.0));
            var now = _clock.Elapsed.TotalSeconds;
            _anticipateUntilSec = now + 0.065;
            _mode = Mode.AnticipatingJump;
            _squashYSpring.Impulse(-3.8);

            if (Math.Abs(dx) > 2.0)
            {
                _dir = dx >= 0 ? 1.0 : -1.0;
            }
        }

        private bool TryGetPerchTarget(
            out double rx,
            out double ry,
            out int lineStartPos,
            out int lineNumber,
            out double lineTopRel)
        {
            rx = 0;
            ry = 0;
            lineStartPos = -1;
            lineNumber = -1;
            lineTopRel = -1.0;

            if (!PetStore.State.PerchOnCaretLine || _view.InLayout || _view.IsClosed)
            {
                return false;
            }

            ITextViewLine? line = null;
            try
            {
                var caretPoint = _view.Caret.Position.BufferPosition;
                line = _view.GetTextViewLineContainingBufferPosition(caretPoint);
            }
            catch
            {
                return false;
            }

            if (line == null || line.VisibilityState != VisibilityState.FullyVisible)
            {
                return false;
            }

            var targetX = Math.Min(line.TextRight + 6.0, _view.ViewportRight - _size - 4.0) - _view.ViewportLeft;
            rx = Math.Max(4.0, targetX);
            ry = line.Bottom - _size - _view.ViewportTop;
            lineStartPos = line.Start.Position;
            lineNumber = line.Start.GetContainingLine().LineNumber;
            lineTopRel = line.Top - _view.ViewportTop;
            return ry >= 0.0;
        }

        private void GetPlatformXBounds(LinePlatform platform, out double minX, out double maxX)
        {
            if (platform.IsFloor)
            {
                minX = 4.0;
                maxX = Math.Max(minX + 4.0, _view.ViewportWidth - _size - 4.0);
                return;
            }

            minX = Math.Max(4.0, platform.Left - _size * 0.3);
            maxX = Math.Max(minX, Math.Min(_view.ViewportWidth - _size - 4.0, platform.Right - _size * 0.7));
        }

        private double ClampXForPlatform(double x, LinePlatform platform)
        {
            GetPlatformXBounds(platform, out var minX, out var maxX);
            return Math.Max(minX, Math.Min(maxX, x));
        }

        private void OnMouseEnter(object sender, MouseEventArgs e)
        {
            _isHovered = true;
            if (_mode != Mode.Sleeping && _mode != Mode.Dragging && _reactRemaining <= 0)
            {
                _sprite.SetExpression(PetExpression.Look);
            }
        }

        private void OnMouseLeave(object sender, MouseEventArgs e)
        {
            _isHovered = false;
            if (_mode != Mode.Sleeping && _mode != Mode.Dragging && _reactRemaining <= 0 &&
                _mode != Mode.Jumping && _mode != Mode.AnticipatingJump)
            {
                _sprite.SetExpression(PetExpression.Neutral);
            }
        }

        private void OnPetMouseDown(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            var now = _clock.Elapsed.TotalSeconds;
            _lastActivitySec = now;
            WakeUp();

            if (e.ClickCount >= 2)
            {
                _pointerDown = false;
                _dragActive = false;
                TriggerSpeciesTrick();
                return;
            }

            _pointerDown = true;
            _dragActive = false;
            _dragStartScreenPos = e.GetPosition(_view.VisualElement);
            _dragGrabOffsetX = _dragStartScreenPos.X - _rx;
            _dragGrabOffsetY = _dragStartScreenPos.Y - _ry;
            _lastDragSampleSec = now;
        }

        private void OnPetMouseMove(object sender, MouseEventArgs e)
        {
            if (!_pointerDown || e.LeftButton != MouseButtonState.Pressed) return;

            var now = _clock.Elapsed.TotalSeconds;
            var pos = e.GetPosition(_view.VisualElement);
            if (!_dragActive)
            {
                var dx = pos.X - _dragStartScreenPos.X;
                var dy = pos.Y - _dragStartScreenPos.Y;
                if (dx * dx + dy * dy < 36.0) return;

                _dragActive = true;
                _mode = Mode.Dragging;
                CurrentPlatform = null;
                _fallVx = 0;
                _fallVy = 0;
                _lastDragSampleSec = now;
                _root.CaptureMouse();
                _sprite.SetExpression(PetExpression.Dizzy);
                _sprite.SetBadge("!", Color.FromRgb(249, 226, 175));
                _sprite.SetAirborneFactor(0.9);
            }

            var maxX = Math.Max(4.0, _view.ViewportWidth - _size - 4.0);
            var maxY = Math.Max(4.0, _view.ViewportHeight - _size - 6.0);
            var newX = Math.Max(4.0, Math.Min(maxX, pos.X - _dragGrabOffsetX));
            var newY = Math.Max(4.0, Math.Min(maxY, pos.Y - _dragGrabOffsetY));

            var dtMove = Math.Max(0.004, now - _lastDragSampleSec);
            _lastDragSampleSec = now;
            var instVx = PetMotionMath.Clamp((newX - _rx) / dtMove, -520.0, 520.0);
            var instVy = PetMotionMath.Clamp((newY - _ry) / dtMove, -460.0, 460.0);

            // Rate-independent exponential velocity smoothing so 1000Hz & 125Hz mice toss identically
            _fallVx = PetMotionMath.Damp(_fallVx, instVx, 24.0, dtMove);
            _fallVy = PetMotionMath.Damp(_fallVy, instVy, 24.0, dtMove);

            _rx = newX;
            _ry = newY;
            ApplyPositions(now);
        }

        private void OnPetMouseUp(object sender, MouseButtonEventArgs e)
        {
            if (!_pointerDown) return;
            _pointerDown = false;

            if (_dragActive)
            {
                _dragActive = false;
                if (_root.IsMouseCaptured)
                {
                    _root.ReleaseMouseCapture();
                }

                _mode = Mode.Falling;
                _hasBouncedOnce = false;
                _sprite.SetExpression(PetExpression.Excited);
                _sprite.ClearBadge();
                ShowBubble(TossQuips[_rng.Next(TossQuips.Length)]);
                return;
            }

            // Single click = Pat!
            _sprite.SetExpression(PetExpression.Love);
            _sprite.SetBadge("♥", Color.FromRgb(243, 139, 168));
            _reactRemaining = 1.5;
            _smallHopRemaining = 0.26;
            _squashYSpring.Impulse(-4.5);
            _sprite.ImpulseSecondary(80.0, 0);
            _particles.EmitHearts(CenterX, _ry, 5);
            PetSoundService.PlayPat();

            var leveled = PetStore.RecordPat();

            if (leveled)
            {
                _particles.EmitConfetti(CenterX, _ry, 12);
                PetSoundService.PlayLevelUp();
                ShowBubble($"LEVEL UP! Lv {PetStore.State.Level} ♥");
            }
        }

        private void OnPetLostMouseCapture(object sender, MouseEventArgs e)
        {
            if (_dragActive)
            {
                _pointerDown = false;
                _dragActive = false;
                EnterFalling();
                _sprite.ClearBadge();
            }
        }

        private void TriggerSpeciesTrick()
        {
            var now = _clock.Elapsed.TotalSeconds;
            _lastActivitySec = now;
            WakeUp();

            _reactRemaining = 1.4;
            _smallHopRemaining = 0.36;
            _squashYSpring.Impulse(-5.0);
            _sprite.ImpulseSecondary(100.0, 0);
            _sprite.SetExpression(PetExpression.Excited);
            _sprite.SetBadge("✨", Color.FromRgb(249, 226, 175));

            switch (Species)
            {
                case PetSpecies.Claude:
                    _trickDuration = 0.72;
                    _trickRemaining = _trickDuration;
                    _particles.EmitSparkles(CenterX, _ry, 7);
                    ShowBubble("Supernova Spin! ✳");
                    break;

                case PetSpecies.ClaudeCode:
                    _clawdPulseRemaining = 0.72;
                    _particles.EmitSparkles(CenterX, _ry, 7);
                    ShowBubble("Claude Code Mode! 👾⚡");
                    break;

                case PetSpecies.Sprout:
                    _smallHopRemaining = 0.42;
                    _particles.EmitLeaves(CenterX, _ry, 7);
                    ShowBubble("Forest Bloom! 🌱✿");
                    break;

                case PetSpecies.Finny:
                    _trickDuration = 0.58;
                    _trickRemaining = _trickDuration;
                    _particles.EmitBubbles(CenterX, _ry, 6);
                    _particles.EmitFish(CenterX, _ry);
                    ShowBubble("Blue Hole Dive! 🤿🐟");
                    break;

                case PetSpecies.Volty:
                    _voltyShakeRemaining = 0.5;
                    _particles.EmitZap(CenterX, _ry, 6);
                    ShowBubble("Volty Thunder! ⚡");
                    break;

                case PetSpecies.Cat:
                    _trickDuration = 0.55;
                    _trickRemaining = _trickDuration;
                    _particles.EmitSparkles(CenterX, _ry, 6);
                    ShowBubble("Meow Backflip! 🐱");
                    break;

                case PetSpecies.Kuro:
                    _trickDuration = 0.55;
                    _trickRemaining = _trickDuration;
                    _particles.EmitSparkles(CenterX, _ry, 6);
                    ShowBubble("Shadow Flip! 🐈");
                    break;

                case PetSpecies.Fox:
                    _trickDuration = 0.55;
                    _trickRemaining = _trickDuration;
                    _mode = Mode.Zoomies;
                    _behaviorUntilSec = now + 2.2;
                    _particles.EmitSparkles(CenterX, _ry, 6);
                    ShowBubble("Fox Zoomies! 🦊⚡");
                    break;

                case PetSpecies.Bot:
                    _trickDuration = 0.55;
                    _trickRemaining = _trickDuration;
                    _particles.EmitSparkles(CenterX, _ry, 6);
                    ShowBubble("Turbo Hover! 🤖");
                    break;
            }
        }

        private void StartDance()
        {
            var now = _clock.Elapsed.TotalSeconds;
            _lastActivitySec = now;
            WakeUp();
            _mode = Mode.Dancing;
            _danceStyle = (DanceStyle)_rng.Next(0, 4);
            _danceOriginX = _rx;
            _behaviorUntilSec = now + 4.2;
            _nextNoteEmitSec = now;
            _sprite.SetExpression(PetExpression.Happy);
            _sprite.SetBadge("♪", Color.FromRgb(203, 166, 247));
            _reactRemaining = 4.2;
            _squashYSpring.Impulse(-3.5);
            ShowBubble(_danceStyle switch
            {
                DanceStyle.SideShuffle => "Side shuffle! 🕺",
                DanceStyle.SpinHop => "Spin & groove! 💫",
                DanceStyle.HappyWiggle => "Wiggle dance! 🎶",
                _ => "Happy dance! 🎶",
            });
        }

        private void OnFeedFromMenu()
        {
            WakeUp();
            var leveled = PetStore.RecordFeed();
            _sprite.SetExpression(PetExpression.Happy);
            _sprite.SetBadge("🍖", Color.FromRgb(166, 227, 161));
            _reactRemaining = 1.6;
            _smallHopRemaining = 0.28;
            _squashYSpring.Impulse(-4.5);
            _particles.EmitHearts(CenterX, _ry, 3);
            PetSoundService.PlayPat();
            if (leveled)
            {
                _particles.EmitConfetti(CenterX, _ry, 12);
                PetSoundService.PlayLevelUp();
                ShowBubble($"LEVEL UP! Lv {PetStore.State.Level} 🎉");
            }
            else
            {
                ShowBubble("Nyam nyam! Makasih 🍖");
            }
        }

        private void OnToggleSleepFromMenu()
        {
            if (_mode == Mode.Sleeping)
            {
                WakeUp();
                ShowBubble("Segar lagi! ☀");
            }
            else
            {
                EnterSleep(_clock.Elapsed.TotalSeconds);
            }
        }

        private void ShowBubble(string text)
        {
            if (PetStore.State.FocusShieldEnabled) return;
            var now = _clock.Elapsed.TotalSeconds;
            _bubbleText.Text = text;
            _bubble.Visibility = Visibility.Visible;
            _bubble.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            _bubbleShowAtSec = now;
            _bubbleHideAtSec = now + 2.6;
            ApplyPositions(now);
        }

        private void ApplyPositions(double now = -1.0)
        {
            if (_view.IsClosed) return;

            _rootPos.X = _view.ViewportLeft + _rx;
            _rootPos.Y = _view.ViewportTop + _ry;

            if (_bubble.Visibility == Visibility.Visible)
            {
                var bw = _bubble.DesiredSize.Width > 0 ? _bubble.DesiredSize.Width : 95.0;
                var bh = _bubble.DesiredSize.Height > 0 ? _bubble.DesiredSize.Height : 20.0;

                var bx = _view.ViewportLeft + _rx + (_size - bw) / 2.0;
                bx = Math.Max(_view.ViewportLeft + 4.0, Math.Min(_view.ViewportRight - bw - 4.0, bx));

                var by = _view.ViewportTop + _ry - bh - 4.0;
                if (by < _view.ViewportTop + 4.0)
                {
                    by = _view.ViewportTop + _ry + _size + 4.0;
                }

                _bubblePos.X = bx;
                _bubblePos.Y = by;

                if (now >= 0.0)
                {
                    var age = Math.Max(0.0, now - _bubbleShowAtSec);
                    var popScale = age < 0.14
                        ? 0.72 + 0.28 * PetMotionMath.EaseOutBack(age / 0.14)
                        : 1.0;
                    _bubbleScale.ScaleX = popScale;
                    _bubbleScale.ScaleY = popScale;

                    var rem = _bubbleHideAtSec - now;
                    _bubble.Opacity = rem < 0.18
                        ? Math.Max(0.0, rem / 0.18)
                        : Math.Min(1.0, age / 0.08);
                }
            }

            if (_focusPill.Visibility == Visibility.Visible)
            {
                var pw = _focusPill.DesiredSize.Width > 0 ? _focusPill.DesiredSize.Width : 58.0;
                var ph = _focusPill.DesiredSize.Height > 0 ? _focusPill.DesiredSize.Height : 18.0;

                var px = _view.ViewportLeft + _rx + (_size - pw) / 2.0;
                px = Math.Max(_view.ViewportLeft + 4.0, Math.Min(_view.ViewportRight - pw - 4.0, px));

                var bubbleActive = _bubble.Visibility == Visibility.Visible;
                var py = bubbleActive
                    ? _view.ViewportTop + _ry + _size + 3.0
                    : _view.ViewportTop + _ry - ph - 3.0;

                if (py < _view.ViewportTop + 4.0)
                {
                    py = _view.ViewportTop + _ry + _size + 3.0;
                }
                else if (py + ph > _view.ViewportBottom - 2.0)
                {
                    py = _view.ViewportTop + _ry - ph - 3.0;
                }

                _focusPillPos.X = px;
                _focusPillPos.Y = py;
                var maxOpacity = PetStore.State.FocusShieldEnabled ? 0.65 : 0.95;
                _focusPill.Opacity = Math.Min(maxOpacity, _root.Opacity);
            }
        }
    }
}
