using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using MyCodingPet.Desktop.Services;
using MyCodingPet.Services;
using MyCodingPet.Visuals;

namespace MyCodingPet.Desktop.Windows
{
    public partial class FocusDashboardWindow : Window
    {
        private enum StageDanceStyle
        {
            BounceGroove,
            SideShuffle,
            SpinHop,
            HappyWiggle,
        }

        private static readonly SolidColorBrush ChipDefaultBg = Freeze(Color.FromRgb(49, 50, 68));
        private static readonly SolidColorBrush ChipDefaultBorder = Freeze(Color.FromRgb(69, 71, 90));
        private static readonly SolidColorBrush ChipActiveBg = Freeze(Color.FromRgb(62, 66, 92));
        private static readonly SolidColorBrush ChipActiveBorder = Freeze(Color.FromRgb(137, 180, 250));
        private static readonly SolidColorBrush ClaudeActiveBorder = Freeze(Color.FromRgb(217, 119, 87));
        private static readonly SolidColorBrush VoltyActiveBorder = Freeze(Color.FromRgb(249, 217, 73));
        private static readonly SolidColorBrush SproutActiveBorder = Freeze(Color.FromRgb(166, 227, 161));
        private static readonly SolidColorBrush FinnyActiveBorder = Freeze(Color.FromRgb(137, 220, 235));

        private static readonly SolidColorBrush PowerOnBg = Freeze(Color.FromRgb(39, 64, 53));
        private static readonly SolidColorBrush PowerOnBorder = Freeze(Color.FromRgb(166, 227, 161));
        private static readonly SolidColorBrush PowerOffBg = Freeze(Color.FromRgb(68, 42, 52));
        private static readonly SolidColorBrush PowerOffBorder = Freeze(Color.FromRgb(243, 139, 168));

        private static readonly Brush MeadowSkyBrush = CreateMeadowSkyBrush();
        private static readonly SolidColorBrush MeadowFloorBg = Freeze(Color.FromRgb(46, 71, 59));
        private static readonly SolidColorBrush MeadowFloorBorder = Freeze(Color.FromRgb(77, 138, 74));
        private static readonly SolidColorBrush MeadowDecorFg = Freeze(Color.FromRgb(166, 227, 161));

        private static readonly Brush LagoonWaterBrush = CreateLagoonWaterBrush();
        private static readonly SolidColorBrush LagoonFloorBg = Freeze(Color.FromRgb(61, 56, 48));
        private static readonly SolidColorBrush LagoonFloorBorder = Freeze(Color.FromRgb(110, 99, 79));
        private static readonly SolidColorBrush LagoonDecorFg = Freeze(Color.FromRgb(137, 220, 235));

        private static readonly SolidColorBrush MidnightBgBrush = Freeze(Color.FromRgb(24, 24, 37));
        private static readonly SolidColorBrush MidnightFloorBg = Freeze(Color.FromRgb(36, 39, 58));
        private static readonly SolidColorBrush MidnightFloorBorder = Freeze(Color.FromRgb(54, 58, 79));
        private static readonly SolidColorBrush MidnightDecorFg = Freeze(Color.FromRgb(147, 153, 178));

        // Semantic Focus Phase accents & atmospheric glows
        private static readonly SolidColorBrush PhaseIdleBrush = Freeze(Color.FromRgb(137, 180, 250));
        private static readonly SolidColorBrush PhaseIdleBg = Freeze(Color.FromRgb(45, 74, 110));
        private static readonly SolidColorBrush PhaseFocusBrush = Freeze(Color.FromRgb(250, 179, 135));
        private static readonly SolidColorBrush PhaseFocusBg = Freeze(Color.FromRgb(92, 62, 48));
        private static readonly SolidColorBrush PhasePausedBrush = Freeze(Color.FromRgb(147, 153, 178));
        private static readonly SolidColorBrush PhasePausedBg = Freeze(Color.FromRgb(58, 61, 78));
        private static readonly SolidColorBrush PhaseOvertimeBrush = Freeze(Color.FromRgb(203, 166, 247));
        private static readonly SolidColorBrush PhaseOvertimeBg = Freeze(Color.FromRgb(74, 56, 98));
        private static readonly SolidColorBrush PhaseBreakBrush = Freeze(Color.FromRgb(166, 227, 161));
        private static readonly SolidColorBrush PhaseBreakBg = Freeze(Color.FromRgb(43, 74, 58));

        private static readonly Brush FocusWarmGlowBrush = CreatePhaseAtmosphereBrush(Color.FromArgb(62, 250, 179, 135), Color.FromArgb(0, 250, 179, 135));
        private static readonly Brush FocusOvertimeGlowBrush = CreatePhaseAtmosphereBrush(Color.FromArgb(66, 203, 166, 247), Color.FromArgb(0, 203, 166, 247));
        private static readonly Brush FocusBreakGlowBrush = CreatePhaseAtmosphereBrush(Color.FromArgb(60, 166, 227, 161), Color.FromArgb(0, 166, 227, 161));

        // Exact WPF thickness-unit circumference for 54px ring with 4.5px stroke
        private const double RingCircumferenceInThicknessUnits = Math.PI * (54.0 - 4.5) / 4.5;

        private readonly Action _onToggleFloatingPet;
        private readonly Func<bool> _isFloatingPetVisible;
        private readonly PetSprite _sprite = new PetSprite(76);
        private readonly PetParticleSystem _particles;
        private readonly DispatcherTimer _quipTimer;
        private readonly DispatcherTimer _napTimer;
        private readonly DispatcherTimer _eyeCareTimer;
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private readonly Random _rng = new Random();
        private readonly DoubleCollection _ringDashArray = new DoubleCollection { 0.0, RingCircumferenceInThicknessUnits + 1.0 };

        private bool _isRenderingHooked;
        private bool _isSubscribed;
        private bool _isCleanedUp;
        private TimeSpan _lastRenderingTime = TimeSpan.MinValue;
        private double _lastFrameSec;
        private double _throttleAccumulator;
        private double _visualRingProgress;
        private double _targetRingProgress;
        private double _visualAtmosphereOpacity;
        private double _targetAtmosphereOpacity;

        private double _petX = 120.0;
        private double _dir = 1.0;
        private double _visualFlipX = 1.0;
        private double _stageWidth = 340.0;
        private double _walkPhase;

        private Spring1D _squashYSpring = new Spring1D(1.0);
        private Spring1D _tiltSpring = new Spring1D(0.0);

        private double _celebrateRemaining;
        private double _danceRemaining;
        private StageDanceStyle _danceStyle = StageDanceStyle.BounceGroove;
        private double _danceOriginX;
        private double _trickRemaining;
        private double _trickDuration = 0.65;
        private double _clawdPulseRemaining;
        private double _voltyShakeRemaining;
        private double _speechPopRemaining;
        private double _nextNoteEmitSec;
        private double _nextSleepZEmitSec;
        private double _nextAmbientStageSec = 1.5;
        private double _nextBlinkAtSec = 3.5;
        private double _blinkUntilSec;

        // Stage mouse gaze
        private bool _hasStageMouse;
        private double _stageMouseX;
        private double _stageMouseY;

        // Interactive bouncing ball mini-game
        private bool _ballActive;
        private double _ballX;
        private double _ballY;
        private double _ballVx;
        private double _ballVy;

        private bool _isNapping;
        private bool _isHovered;
        private bool _editingParty;
        private bool _syncingPresetRadios;
        private double _parallaxNormX;
        private int _lastAppliedTheme = -1;

        public bool AllowClose { get; set; }

        public FocusDashboardWindow(Action onToggleFloatingPet, Func<bool> isFloatingPetVisible)
        {
            _onToggleFloatingPet = onToggleFloatingPet ?? throw new ArgumentNullException(nameof(onToggleFloatingPet));
            _isFloatingPetVisible = isFloatingPetVisible ?? throw new ArgumentNullException(nameof(isFloatingPetVisible));

            _syncingPresetRadios = true;
            InitializeComponent();
            _syncingPresetRadios = false;

            try
            {
                Icon = BitmapFrame.Create(new Uri("pack://application:,,,/Assets/app.ico", UriKind.Absolute));
            }
            catch
            {
                // Fallback cleanly if embedded icon resource is unavailable.
            }

            FocusRingArc.StrokeDashArray = _ringDashArray;
            HotkeyHintText.Text = DesktopAppHost.HotkeyHintText;

            _particles = new PetParticleSystem(ParticleCanvas);
            SpriteHost.Content = _sprite;
            SyncDashboardSpriteVisuals();
            PetBounceTransform.X = _petX;

            _quipTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(40) };
            _quipTimer.Tick += OnQuipTick;

            _napTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
            _napTimer.Tick += OnNapTick;

            _eyeCareTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(20) };
            _eyeCareTimer.Tick += OnEyeCareTick;

            FocusIntentionBox.Text = DesktopPetStore.State.LastFocusIntention;
            FocusIntentionPlaceholder.Visibility = string.IsNullOrEmpty(FocusIntentionBox.Text)
                ? Visibility.Visible
                : Visibility.Collapsed;

            _lastFrameSec = _clock.Elapsed.TotalSeconds;
            SubscribeEvents();
            RefreshUi();
            SyncTimersAndRendering();

            IsVisibleChanged += OnWindowIsVisibleChanged;
            StateChanged += OnWindowStateChanged;
            Activated += OnWindowActivated;
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            if (!AllowClose)
            {
                e.Cancel = true;
                Hide();
                return;
            }

            CleanupResources();
            base.OnClosing(e);
        }

        protected override void OnClosed(EventArgs e)
        {
            CleanupResources();
            base.OnClosed(e);
        }

        private void CleanupResources()
        {
            if (_isCleanedUp) return;
            _isCleanedUp = true;

            UnhookRendering();
            _quipTimer.Stop();
            _napTimer.Stop();
            _eyeCareTimer.Stop();

            IsVisibleChanged -= OnWindowIsVisibleChanged;
            StateChanged -= OnWindowStateChanged;
            Activated -= OnWindowActivated;

            if (_isSubscribed)
            {
                DesktopPetStore.Changed -= OnStoreChanged;
                DesktopPetStore.MilestoneAnnounced -= OnMilestoneAnnounced;
                DesktopPetStore.FocusStateChanged -= OnFocusStateChanged;
                DesktopAppHost.MonitorChanged -= OnDesktopMonitorChanged;
                FocusAmbienceService.ModeChanged -= OnAmbienceModeChanged;
                DesktopWeatherService.WeatherUpdated -= OnWeatherUpdated;
                _isSubscribed = false;
            }

            DesktopPetStore.SaveNow();
        }

        private void SubscribeEvents()
        {
            if (_isSubscribed) return;
            DesktopPetStore.Changed += OnStoreChanged;
            DesktopPetStore.MilestoneAnnounced += OnMilestoneAnnounced;
            DesktopPetStore.FocusStateChanged += OnFocusStateChanged;
            DesktopAppHost.MonitorChanged += OnDesktopMonitorChanged;
            FocusAmbienceService.ModeChanged += OnAmbienceModeChanged;
            DesktopWeatherService.WeatherUpdated += OnWeatherUpdated;
            _isSubscribed = true;
        }

        private void OnWindowActivated(object? sender, EventArgs e)
        {
            RefreshDesktopButtons();
        }

        private void OnDesktopMonitorChanged(object? sender, EventArgs e)
        {
            RefreshDesktopButtons();
        }

        private void OnAmbienceModeChanged(object? sender, EventArgs e)
        {
            RefreshDesktopButtons();
        }

        private void OnWindowIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (IsVisible && WindowState != WindowState.Minimized)
            {
                _lastFrameSec = _clock.Elapsed.TotalSeconds;
                SyncDashboardSpriteVisuals();
                RefreshUi();
                SyncTimersAndRendering();
            }
            else
            {
                UnhookRendering();
                _quipTimer.Stop();
            }
        }

        private void OnWindowStateChanged(object? sender, EventArgs e)
        {
            if (WindowState == WindowState.Minimized || !IsVisible)
            {
                UnhookRendering();
                _quipTimer.Stop();
            }
            else
            {
                _lastFrameSec = _clock.Elapsed.TotalSeconds;
                RefreshUi();
                SyncTimersAndRendering();
            }
        }

        private void HookRendering()
        {
            if (_isRenderingHooked) return;
            _isRenderingHooked = true;
            _lastRenderingTime = TimeSpan.MinValue;
            _throttleAccumulator = 0.0;
            _lastFrameSec = _clock.Elapsed.TotalSeconds;
            CompositionTarget.Rendering += OnCompositionRendering;
        }

        private void UnhookRendering()
        {
            if (!_isRenderingHooked) return;
            _isRenderingHooked = false;
            CompositionTarget.Rendering -= OnCompositionRendering;
        }

        private bool ShouldRenderFrames =>
            DesktopPetStore.State.Enabled &&
            IsVisible &&
            WindowState != WindowState.Minimized;

        private void SyncTimersAndRendering()
        {
            if (!DesktopPetStore.State.Enabled)
            {
                UnhookRendering();
                _quipTimer.Stop();
                _napTimer.Stop();
                _eyeCareTimer.Stop();
                _particles.Clear();
                PausedBanner.Visibility = Visibility.Visible;
                PetStage.Opacity = 0.25;
                return;
            }

            PausedBanner.Visibility = Visibility.Collapsed;
            PetStage.Opacity = 1.0;

            if (ShouldRenderFrames)
            {
                HookRendering();
                if (!_quipTimer.IsEnabled) _quipTimer.Start();
            }
            else
            {
                UnhookRendering();
                _quipTimer.Stop();
            }

            if (_isNapping && !_napTimer.IsEnabled) _napTimer.Start();
            else if (!_isNapping && _napTimer.IsEnabled) _napTimer.Stop();

            if (DesktopPetStore.State.EyeBreakReminderEnabled && !_eyeCareTimer.IsEnabled) _eyeCareTimer.Start();
            else if (!DesktopPetStore.State.EyeBreakReminderEnabled && _eyeCareTimer.IsEnabled) _eyeCareTimer.Stop();
        }

        private void OnFocusStateChanged(object? sender, DesktopFocusEventArgs e)
        {
            if (e.SessionCompleted)
            {
                WakeUpIfNapping();
                if (!DesktopPetStore.State.FocusShieldEnabled && ShouldRenderFrames)
                {
                    _particles.EmitConfetti(_petX + 38, 74, 16);
                }
                TriggerReaction("🍅", Color.FromRgb(166, 227, 161), PetExpression.Excited, 2.5);
            }
            else if (e.EnteredBreak)
            {
                WakeUpIfNapping();
                TriggerReaction("☕", Color.FromRgb(166, 227, 161), PetExpression.Relieved, 2.2);
            }
            else if (e.Snapshot.Phase == FocusPhase.Focusing && !string.IsNullOrEmpty(e.Announcement))
            {
                WakeUpIfNapping();
                _sprite.SetExpression(PetExpression.TypingFocus);
            }

            if (!string.IsNullOrEmpty(e.Announcement))
            {
                SetSpeech(e.Announcement);
            }

            RefreshFocusUi(e.Snapshot);
            RefreshUiMoodAndStats();
        }

        private void OnMilestoneAnnounced(object? sender, string message)
        {
            if (!DesktopPetStore.State.Enabled || DesktopPetStore.State.FocusShieldEnabled) return;
            if (ShouldRenderFrames)
            {
                _particles.EmitConfetti(_petX + 38, 76, 12);
            }
            TriggerReaction("🏆", Color.FromRgb(249, 226, 175), PetExpression.Proud, 2.5);
            SetSpeech(message);
            RefreshUi();
        }

        private void SyncDashboardSpriteVisuals()
        {
            var state = DesktopPetStore.State;
            var sp = (PetSpecies)state.Species;
            _sprite.SetSpecies(sp);
            _sprite.SetHat(state.GetHatForSpecies(sp), detectiveOverride: false);
            _sprite.SetEvolution(PetNames.GetEvolutionStage(state.Level));
            var isNight = RoomWeatherAndUpdateLogic.GetTimeOfDaySlot(DateTime.Now.Hour) == TimeOfDaySlot.Night;
            _sprite.SetNightGlow(state.DesktopNightGlowEnabled && isNight && !state.LowPowerMode);
            SyncCustomSkin();
        }

        private void OnStoreChanged(object? sender, EventArgs e)
        {
            SyncDashboardSpriteVisuals();
            RefreshUi();
            SyncTimersAndRendering();
        }

        private double GetTargetThrottleSeconds()
        {
            var state = DesktopPetStore.State;
            var sleeping = _isNapping && !_ballActive && _trickRemaining <= 0 && _speechPopRemaining <= 0;
            var onBattery = state.DesktopAutoBatterySaver && DesktopAwarenessService.IsRunningOnBattery;
            var isQuietOrCalm = state.FocusShieldEnabled || DesktopPetStore.IsQuietFocus;

            return DesktopWeatherLogic.ComputeAdaptiveFrameIntervalSeconds(
                allSleeping: sleeping,
                hasActiveParticles: _particles.HasActiveParticles,
                reducedMotion: !SystemParameters.ClientAreaAnimation,
                lowPowerMode: state.LowPowerMode,
                isQuietOrCalm: isQuietOrCalm,
                onBattery: onBattery);
        }

        private void PetStage_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            _stageWidth = Math.Max(160, e.NewSize.Width);
            var maxX = Math.Max(8, _stageWidth - PetSpriteContainer.Width - 8);
            if (_petX > maxX)
            {
                _petX = maxX;
                PetBounceTransform.X = _petX;
            }
        }

        private void PetStage_MouseMove(object sender, MouseEventArgs e)
        {
            var pt = e.GetPosition(PetStage);
            _hasStageMouse = true;
            _stageMouseX = pt.X;
            _stageMouseY = pt.Y;
        }

        private void PetStage_MouseLeave(object sender, MouseEventArgs e)
        {
            _hasStageMouse = false;
        }

        private void PetStage_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            var pt = e.GetPosition(PetStage);
            LaunchBall(pt.X, Math.Min(120, Math.Max(18, pt.Y)));
        }

        private void LaunchBall(double targetX, double startY)
        {
            WakeUpIfNapping();
            if (DesktopPetStore.State.Energy < 10)
            {
                SetSpeech("Aku capek banget nih... klik Nap dulu ya 💤");
                return;
            }

            _danceRemaining = 0;
            _ballActive = true;
            _ballX = Math.Max(12, Math.Min(_stageWidth - 26, targetX));
            _ballY = startY;
            _ballVx = (_ballX > _petX + 38 ? 1 : -1) * (55 + _rng.NextDouble() * 55);
            _ballVy = -(140 + _rng.NextDouble() * 70);

            ToyBall.Visibility = Visibility.Visible;
            ToyBallTransform.X = _ballX;
            ToyBallTransform.Y = _ballY;

            _squashYSpring.Impulse(-3.8);
            _sprite.SetExpression(PetExpression.Excited);
            _sprite.SetBadge("!", Color.FromRgb(249, 226, 175));
            SetSpeech("Wih bola! Kejaaar!! 🎾");
        }

        private void OnCompositionRendering(object? sender, EventArgs e)
        {
            if (!ShouldRenderFrames)
            {
                UnhookRendering();
                return;
            }

            if (e is RenderingEventArgs re)
            {
                if (re.RenderingTime == _lastRenderingTime)
                {
                    return;
                }
                _lastRenderingTime = re.RenderingTime;
            }

            var now = _clock.Elapsed.TotalSeconds;
            var frameDt = Math.Max(0.0, now - _lastFrameSec);
            _lastFrameSec = now;
            _throttleAccumulator += frameDt;

            var targetInterval = GetTargetThrottleSeconds();
            if (targetInterval > 0.0 && _throttleAccumulator < targetInterval)
            {
                return;
            }

            var dt = Math.Min(0.08, Math.Max(0.001, _throttleAccumulator));
            _throttleAccumulator = 0.0;

            _particles.Update(dt);

            var allowAmbientMotion = !DesktopPetStore.State.LowPowerMode && SystemParameters.ClientAreaAnimation;

            // Zero-GC 60fps Focus Progress Ring damping (mutates reusable DoubleCollection in place)
            if (Math.Abs(_targetRingProgress - _visualRingProgress) > 0.0005)
            {
                if (!allowAmbientMotion)
                {
                    _visualRingProgress = _targetRingProgress;
                }
                else
                {
                    _visualRingProgress = PetMotionMath.Damp(_visualRingProgress, _targetRingProgress, 10.0, dt);
                    if (Math.Abs(_targetRingProgress - _visualRingProgress) <= 0.0005)
                    {
                        _visualRingProgress = _targetRingProgress;
                    }
                }
                ApplyVisualRingProgress();
            }

            // Smooth atmospheric focus glow cross-fade
            if (Math.Abs(_targetAtmosphereOpacity - _visualAtmosphereOpacity) > 0.002)
            {
                if (!allowAmbientMotion)
                {
                    _visualAtmosphereOpacity = _targetAtmosphereOpacity;
                }
                else
                {
                    _visualAtmosphereOpacity = PetMotionMath.Damp(_visualAtmosphereOpacity, _targetAtmosphereOpacity, 5.5, dt);
                    if (Math.Abs(_targetAtmosphereOpacity - _visualAtmosphereOpacity) <= 0.002)
                    {
                        _visualAtmosphereOpacity = _targetAtmosphereOpacity;
                    }
                }
                FocusAtmosphereOverlay.Opacity = _visualAtmosphereOpacity;
            }

            // Gentle breathing warm glow on Desk Lamp during Focusing / Overtime
            if (FocusDeskLampProp.Visibility == Visibility.Visible)
            {
                var phaseNow = DesktopPetStore.FocusPhase;
                if (allowAmbientMotion && (phaseNow == FocusPhase.Focusing || phaseNow == FocusPhase.Overtime))
                {
                    FocusDeskLampGlow.Opacity = 0.30 + 0.08 * Math.Sin(now * 2.1);
                }
                else
                {
                    FocusDeskLampGlow.Opacity = phaseNow == FocusPhase.Paused ? 0.22 : 0.30;
                }
            }

            // Subtle drifting & fading coffee steam wave during Break
            if (BreakCupProp.Visibility == Visibility.Visible)
            {
                if (allowAmbientMotion)
                {
                    var steamCycle = (now * 0.42) % 1.0;
                    BreakSteamTransform.Y = -steamCycle * 11.0;
                    BreakSteamTransform.X = Math.Sin(now * 3.0) * 2.2;
                    BreakSteamText.Opacity = Math.Sin(steamCycle * Math.PI) * 0.72;
                }
                else
                {
                    BreakSteamTransform.X = 0.0;
                    BreakSteamTransform.Y = 0.0;
                    BreakSteamText.Opacity = 0.55;
                }
            }

            // Speech bubble subtle pop-in settle
            if (_speechPopRemaining > 0.0)
            {
                _speechPopRemaining = Math.Max(0.0, _speechPopRemaining - dt);
                var p = 1.0 - (_speechPopRemaining / 0.16);
                var scale = 0.94 + 0.06 * PetMotionMath.EaseOutBack(p);
                SpeechScale.ScaleX = scale;
                SpeechScale.ScaleY = scale;
                if (_speechPopRemaining == 0.0)
                {
                    SpeechScale.ScaleX = 1.0;
                    SpeechScale.ScaleY = 1.0;
                }
            }

            // Cozy ambient stage particles (disabled in LowPowerMode or FocusShield)
            if (!DesktopPetStore.State.LowPowerMode && !DesktopPetStore.State.FocusShieldEnabled && now >= _nextAmbientStageSec)
            {
                _nextAmbientStageSec = now + 1.8 + _rng.NextDouble() * 1.4;
                var theme = (CozyTheme)DesktopPetStore.State.Theme;
                if (theme == CozyTheme.Meadow)
                {
                    var rx = 16.0 + _rng.NextDouble() * Math.Max(40.0, _stageWidth - 32.0);
                    var ry = 32.0 + _rng.NextDouble() * 94.0;
                    if (_rng.Next(0, 3) == 0)
                        _particles.EmitLeaves(rx, ry, 1);
                    else
                        _particles.EmitFirefly(rx, ry);
                }
                else if (theme == CozyTheme.Lagoon)
                {
                    var rx = 16.0 + _rng.NextDouble() * Math.Max(40.0, _stageWidth - 32.0);
                    _particles.EmitBubbles(rx, 136.0, 2);
                }

                if (!_isNapping && DesktopPetStore.State.Species == (int)PetSpecies.Finny)
                {
                    _particles.EmitBubbles(_petX + 38.0 + 18.0 * _dir, 88.0, 1);
                }
            }

            // Spring squash recovery & Clawd pixel-dance pulses
            if (_clawdPulseRemaining > 0)
            {
                _clawdPulseRemaining = Math.Max(0.0, _clawdPulseRemaining - dt);
                var pulse = Math.Abs(Math.Sin(_clawdPulseRemaining * Math.PI * 3.0 / 0.72));
                var sy = 1.0 - 0.24 * pulse;
                _squashYSpring.Snap(sy);
                PetSquashTransform.ScaleY = sy;
                PetSquashTransform.ScaleX = 1.0 + 0.20 * pulse;
            }
            else
            {
                var sy = PetMotionMath.Clamp(_squashYSpring.Step(1.0, 260.0, 16.0, dt), 0.70, 1.32);
                PetSquashTransform.ScaleY = sy;
                PetSquashTransform.ScaleX = PetMotionMath.Clamp(2.0 - sy, 0.72, 1.35);
            }

            // Smooth direction flip with turn follow-through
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
            PetFlipTransform.ScaleX = _visualFlipX;

            // Eye gaze tracking (ball > stage cursor > movement)
            if (_isNapping)
            {
                _sprite.SetGazeTarget(0.0, 0.25);
            }
            else if (_ballActive)
            {
                var bx = (_ballX + 8.0) - (_petX + 38.0);
                var by = _ballY - 106.0;
                _sprite.SetGazeTarget((bx / 75.0) * (_visualFlipX >= 0 ? 1.0 : -1.0), by / 55.0);
            }
            else if (_hasStageMouse)
            {
                var mx = _stageMouseX - (_petX + 38.0);
                var my = _stageMouseY - 108.0;
                _sprite.SetGazeTarget((mx / 90.0) * (_visualFlipX >= 0 ? 1.0 : -1.0), my / 60.0);
            }
            else
            {
                _sprite.SetGazeTarget(0.35, 0.0);
            }

            // Trick spin/backflip
            if (_trickRemaining > 0)
            {
                _trickRemaining = Math.Max(0.0, _trickRemaining - dt);
                var p = 1.0 - (_trickRemaining / _trickDuration);
                var eased = PetMotionMath.EaseInOutQuad(p);
                PetTrickRotate.Angle = eased * 360.0 * _dir;
                if (_trickRemaining == 0)
                {
                    PetTrickRotate.Angle = 0;
                }
            }

            // 3-plane 2.5D parallax (z-far 0.2x, z-mid 0.6x, z-near 1.3x opposing)
            var allowParallax = !DesktopPetStore.State.LowPowerMode && SystemParameters.ClientAreaAnimation;
            ParallaxNearLayer.Visibility = allowParallax ? Visibility.Visible : Visibility.Collapsed;
            if (allowParallax)
            {
                var targetNorm = _hasStageMouse
                    ? ((_stageMouseX / Math.Max(160.0, _stageWidth)) - 0.5) * 2.0
                    : (((_petX + 38.0) / Math.Max(160.0, _stageWidth)) - 0.5) * 1.1;
                targetNorm = PetMotionMath.Clamp(targetNorm, -1.0, 1.0);
                _parallaxNormX = PetMotionMath.Damp(_parallaxNormX, targetNorm, 7.0, dt);
                ParallaxFarTransform.X = _parallaxNormX * 2.6;
                ParallaxMidTransform.X = _parallaxNormX * 6.5;
                ParallaxNearTransform.X = -_parallaxNormX * 10.0;
            }
            else if (Math.Abs(_parallaxNormX) > 0.001)
            {
                _parallaxNormX = 0.0;
                ParallaxFarTransform.X = 0.0;
                ParallaxMidTransform.X = 0.0;
                ParallaxNearTransform.X = 0.0;
            }

            var targetTilt = 0.0;

            if (_isNapping)
            {
                _walkPhase += dt * 0.55;
                PetBounceTransform.Y = Math.Sin(now * 2.2) * 1.8;
                _sprite.SetAirborneFactor(0);
                _sprite.StepMotion(_walkPhase, dt, 0.0, 0.35, airborne: false, sleeping: true);
                _sprite.SetBadge(((int)now % 2 == 0) ? "Zzz" : "zZ", Color.FromRgb(137, 180, 250));
                if (now >= _nextSleepZEmitSec)
                {
                    _nextSleepZEmitSec = now + 1.3;
                    _particles.EmitSleepZ(_petX + 54, 78);
                }
            }
            else if (_ballActive)
            {
                targetTilt = StepBallChase(now, dt);
            }
            else if (_danceRemaining > 0)
            {
                _danceRemaining = Math.Max(0.0, _danceRemaining - dt);
                _walkPhase += dt * 1.45;
                var beat = now * 11.5;
                double lift;

                switch (_danceStyle)
                {
                    case StageDanceStyle.SideShuffle:
                        var maxStageX = Math.Max(10.0, _stageWidth - PetSpriteContainer.Width - 10.0);
                        _petX = Math.Max(10.0, Math.Min(maxStageX, _danceOriginX + Math.Sin(beat * 0.5) * 18.0));
                        PetBounceTransform.X = _petX;
                        lift = Math.Abs(Math.Sin(beat)) * 6.5;
                        targetTilt = Math.Cos(beat * 0.5) * 12.0;
                        break;

                    case StageDanceStyle.SpinHop:
                        lift = Math.Abs(Math.Sin(beat * 0.7)) * 13.0;
                        if (_trickRemaining <= 0)
                        {
                            PetTrickRotate.Angle = Math.Sin(beat * 0.35) * 24.0;
                        }
                        targetTilt = Math.Sin(beat * 0.7) * 8.0;
                        break;

                    case StageDanceStyle.HappyWiggle:
                        lift = Math.Abs(Math.Sin(beat * 1.25)) * 6.0;
                        targetTilt = Math.Sin(beat * 1.25) * 18.0;
                        break;

                    default:
                        lift = Math.Abs(Math.Sin(beat)) * 11.0;
                        targetTilt = Math.Sin(beat * 0.5) * 14.0;
                        break;
                }

                PetBounceTransform.Y = -lift;
                _sprite.SetAirborneFactor(lift / 18.0);
                _sprite.StepMotion(_walkPhase, dt, 1.2, 2.8, airborne: false);
                if (_trickRemaining <= 0 && _danceStyle != StageDanceStyle.SpinHop)
                {
                    _sprite.AnimateRays(now * 145.0);
                }

                if (now >= _nextNoteEmitSec)
                {
                    _nextNoteEmitSec = now + 0.5;
                    _particles.EmitMusicNote(_petX + 38, 76);
                }

                if (_danceRemaining == 0)
                {
                    PetTrickRotate.Angle = 0;
                    _sprite.ClearBadge();
                    _sprite.SetExpression(PetExpression.Neutral);
                }
            }
            else if (_celebrateRemaining > 0)
            {
                _celebrateRemaining = Math.Max(0.0, _celebrateRemaining - dt);
                _walkPhase += dt * 1.3;
                var lift = Math.Abs(Math.Sin(now * 13.0)) * 16.0;
                PetBounceTransform.Y = -lift;
                _sprite.SetAirborneFactor(lift / 20.0);
                targetTilt = Math.Sin(now * 13.0) * 6.0;
                _sprite.StepMotion(_walkPhase, dt, 0.8, 2.5, airborne: lift > 6.0);
                if (_trickRemaining <= 0) _sprite.AnimateRays(now * 180.0);

                if (_celebrateRemaining == 0)
                {
                    _sprite.SetAirborneFactor(0);
                    _sprite.ClearBadge();
                    _sprite.SetExpression(_isHovered ? PetExpression.Look : PetExpression.Neutral);
                }
            }
            else if (_isHovered)
            {
                _walkPhase += dt * 0.7;
                PetBounceTransform.Y = 0;
                targetTilt = 6.0 * _dir;
                _sprite.SetAirborneFactor(0);
                _sprite.StepMotion(_walkPhase, dt, 0.0, 2.2, airborne: false);
                if (_trickRemaining <= 0) _sprite.AnimateRays(now * 25.0);
            }
            else
            {
                var focusPhase = DesktopPetStore.FocusPhase;
                var walkSpeed = focusPhase == FocusPhase.Focusing
                    ? 16.0
                    : focusPhase == FocusPhase.Break
                        ? 24.0
                        : 46.0;

                var maxX = Math.Max(10.0, _stageWidth - PetSpriteContainer.Width - 10.0);
                var visitedDecor = StepStageWeatherAndDecorVisit(now, dt, maxX, focusPhase);
                if (!visitedDecor)
                {
                    _petX += _dir * walkSpeed * dt;
                    if (_petX <= 10.0)
                    {
                        _petX = 10.0;
                        _dir = 1.0;
                    }
                    else if (_petX >= maxX)
                    {
                        _petX = maxX;
                        _dir = -1.0;
                    }

                    PetBounceTransform.X = _petX;
                    _walkPhase += dt * (focusPhase == FocusPhase.Focusing ? 0.55 : 1.1);
                    var walkBob = focusPhase == FocusPhase.Focusing
                        ? Math.Abs(Math.Sin(_walkPhase * 5.0)) * 1.6
                        : Math.Abs(Math.Sin(_walkPhase * 8.0)) * 4.0;
                    PetBounceTransform.Y = -walkBob;
                    targetTilt = focusPhase == FocusPhase.Focusing ? 1.5 : 3.5;
                    _sprite.SetAirborneFactor(walkBob / 16.0);
                    _sprite.StepMotion(_walkPhase, dt, focusPhase == FocusPhase.Focusing ? 0.45 : 1.0, 1.3, airborne: false);
                }
                else
                {
                    targetTilt = _decorVisitWalking ? 3.2 : 0.0;
                }
                if (_trickRemaining <= 0) _sprite.AnimateRays(now * (focusPhase == FocusPhase.Focusing ? 18.0 : 40.0));

                var restExpr = focusPhase == FocusPhase.Focusing
                    ? PetExpression.TypingFocus
                    : focusPhase == FocusPhase.Break
                        ? PetExpression.Relieved
                        : focusPhase == FocusPhase.Overtime
                            ? PetExpression.Cool
                            : PetExpression.Neutral;

                if (now >= _nextBlinkAtSec)
                {
                    _blinkUntilSec = now + 0.14;
                    _nextBlinkAtSec = now + 3.0 + _rng.NextDouble() * 3.0;
                    _sprite.SetExpression(PetExpression.Blink);
                }
                else if (_blinkUntilSec > 0 && now >= _blinkUntilSec)
                {
                    _blinkUntilSec = 0;
                    _sprite.SetExpression(restExpr);
                }
                else if (_blinkUntilSec == 0 && focusPhase != FocusPhase.Idle)
                {
                    _sprite.SetExpression(restExpr);
                }
            }

            // Volty shake override or spring-damped body tilt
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
        }

        private double StepBallChase(double now, double dt)
        {
            const double floorBallY = 132.0;

            _ballVy += 680.0 * dt;
            _ballX += _ballVx * dt;
            _ballY += _ballVy * dt;

            if (_ballX <= 8.0)
            {
                _ballX = 8.0;
                _ballVx = Math.Abs(_ballVx) * 0.72;
            }
            else if (_ballX >= _stageWidth - 24.0)
            {
                _ballX = _stageWidth - 24.0;
                _ballVx = -Math.Abs(_ballVx) * 0.72;
            }

            if (_ballY >= floorBallY)
            {
                _ballY = floorBallY;
                _ballVy = Math.Abs(_ballVy) > 55.0 ? -_ballVy * 0.56 : 0;
                _ballVx *= 0.90;
            }

            ToyBallTransform.X = _ballX;
            ToyBallTransform.Y = _ballY;

            var petCenterX = _petX + PetSpriteContainer.Width / 2.0;
            var dx = (_ballX + 8.0) - petCenterX;
            if (Math.Abs(dx) > 4.0)
            {
                _dir = dx >= 0 ? 1.0 : -1.0;
                _petX += _dir * 165.0 * dt;
                _petX = Math.Max(8.0, Math.Min(_stageWidth - PetSpriteContainer.Width - 8.0, _petX));
                PetBounceTransform.X = _petX;
            }

            _walkPhase += dt * 1.85;
            var hop = Math.Abs(Math.Sin(_walkPhase * 8.5)) * 7.0;
            PetBounceTransform.Y = -hop;
            _sprite.SetAirborneFactor(hop / 16.0);
            _sprite.StepMotion(_walkPhase, dt, 1.8, 2.8, airborne: false);
            _sprite.AnimateRays(now * 210.0);

            if (Math.Abs(dx) < 22.0 && _ballY > floorBallY - 28.0)
            {
                _ballActive = false;
                ToyBall.Visibility = Visibility.Collapsed;
                _squashYSpring.Impulse(-6.0);
                _sprite.ImpulseSecondary(110.0, 0);

                var leveled = DesktopPetStore.RecordBallCatch();

                _particles.EmitSparkles(_petX + 38, 82, 7);
                if (leveled)
                {
                    _particles.EmitConfetti(_petX + 38, 80, 14);
                    DesktopSoundService.PlayLevelUp();
                }
                else
                {
                    DesktopSoundService.PlayPat();
                }

                TriggerReaction("🎾", Color.FromRgb(249, 226, 175), PetExpression.Excited, 1.7);
                SetSpeech(leveled
                    ? $"Ketangkap! LEVEL UP ke Level {DesktopPetStore.State.Level}! 🎉"
                    : "Ketangkap!! Seru banget mainnya! (+15 XP, +5 🪙)");
                return 0.0;
            }

            return 9.0;
        }

        private void OnNapTick(object? sender, EventArgs e)
        {
            if (!_isNapping)
            {
                _napTimer.Stop();
                return;
            }

            DesktopPetStore.Mutate(s => s.Energy += 12);
            if (DesktopPetStore.State.Energy >= 100)
            {
                _isNapping = false;
                _napTimer.Stop();
                NapButton.Content = "💤 Nap";
                SetSpeech("Segar lagi! Ayo lanjut fokus!");
                _sprite.SetExpression(PetExpression.Neutral);
                _sprite.ClearBadge();
                RefreshUi();
            }
        }

        private void OnQuipTick(object? sender, EventArgs e)
        {
            if (_isNapping || _ballActive || DesktopPetStore.State.FocusShieldEnabled || !ShouldRenderFrames) return;

            var species = (PetSpecies)DesktopPetStore.State.Species;
            if (DesktopPetStore.State.Hunger < 30)
            {
                SetSpeech(PetQuipCatalog.LowHungerQuip(species));
            }
            else if (DesktopPetStore.State.Energy < 20)
            {
                SetSpeech(PetQuipCatalog.LowEnergyQuip(species));
            }
            else if (_rng.Next(0, 3) == 0)
            {
                SetSpeech(PetQuipCatalog.IdleQuip(species, _rng));
            }
        }

        private void OnEyeCareTick(object? sender, EventArgs e)
        {
            if (!DesktopPetStore.State.Enabled || !DesktopPetStore.State.EyeBreakReminderEnabled || DesktopPetStore.IsQuietFocus)
            {
                return;
            }

            TriggerReaction("👀", Color.FromRgb(137, 220, 235), PetExpression.Relieved, 3.0);
            SetSpeech("👀 Aturan 20-20-20: lihat objek jauh 20 detik, minum air, & stretch bahu yuk! 💧");
        }

        private void PetSpriteContainer_MouseEnter(object sender, MouseEventArgs e)
        {
            _isHovered = true;
            if (!_isNapping && _celebrateRemaining <= 0 && _danceRemaining <= 0 && !_ballActive)
            {
                _sprite.SetExpression(PetExpression.Look);
            }
        }

        private void PetSpriteContainer_MouseLeave(object sender, MouseEventArgs e)
        {
            _isHovered = false;
            if (!_isNapping && _celebrateRemaining <= 0 && _danceRemaining <= 0 && !_ballActive)
            {
                _sprite.SetExpression(PetExpression.Neutral);
            }
        }

        private void PetSpriteContainer_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            WakeUpIfNapping();

            if (e.ClickCount >= 2)
            {
                var sp = (PetSpecies)DesktopPetStore.State.Species;
                _squashYSpring.Impulse(-5.0);
                _sprite.ImpulseSecondary(100.0, 0);
                if (sp == PetSpecies.ClaudeCode)
                {
                    _clawdPulseRemaining = 0.72;
                    _particles.EmitSparkles(_petX + 38, 80, 8);
                    TriggerReaction("✨", Color.FromRgb(249, 226, 175), PetExpression.Excited, 1.5);
                    SetSpeech("Claude Code Mode! 👾⚡");
                }
                else if (sp == PetSpecies.Sprout)
                {
                    _particles.EmitLeaves(_petX + 38, 80, 8);
                    TriggerReaction("✿", Color.FromRgb(166, 227, 161), PetExpression.Happy, 1.5);
                    SetSpeech("Forest Bloom! 🌱✿");
                }
                else if (sp == PetSpecies.Finny)
                {
                    _trickDuration = 0.58;
                    _trickRemaining = _trickDuration;
                    _particles.EmitBubbles(_petX + 38, 80, 7);
                    _particles.EmitFish(_petX + 38, 80);
                    TriggerReaction("🐟", Color.FromRgb(137, 220, 235), PetExpression.Excited, 1.6);
                    SetSpeech("Blue Hole Dive! 🤿🐟");
                }
                else if (sp == PetSpecies.Volty)
                {
                    _voltyShakeRemaining = 0.5;
                    _particles.EmitZap(_petX + 38, 80, 6);
                    TriggerReaction("⚡", Color.FromRgb(249, 217, 73), PetExpression.Excited, 1.5);
                    SetSpeech("Volty Thunder!! ⚡");
                }
                else
                {
                    _trickDuration = 0.55;
                    _trickRemaining = _trickDuration;
                    _particles.EmitSparkles(_petX + 38, 80, 8);
                    TriggerReaction("✨", Color.FromRgb(249, 226, 175), PetExpression.Excited, 1.5);
                    SetSpeech(sp switch
                    {
                        PetSpecies.Ghost => "Booo!! Putaran arwah melayang 360°!! 👻✨",
                        PetSpecies.Penguin => "Kwek! Seluncur & flip es mulus!! 🐧❄️",
                        PetSpecies.Shiba => "Woof! Backflip Boba si Shiba!! 🐶✨",
                        _ => "Ta-da! Trik spesial buat kamu! ✨",
                    });
                }
                return;
            }

            var leveled = DesktopPetStore.RecordPat();
            _squashYSpring.Impulse(-4.6);
            _sprite.ImpulseSecondary(85.0, 0);
            _particles.EmitHearts(_petX + 38, 80, 6);
            if (leveled)
            {
                _particles.EmitConfetti(_petX + 38, 78, 14);
                DesktopSoundService.PlayLevelUp();
            }
            else
            {
                DesktopSoundService.PlayPat();
            }

            TriggerReaction("♥", Color.FromRgb(243, 139, 168), PetExpression.Love, 1.4);
            SetSpeech(leveled
                ? $"Hehe makasih elusannya! LEVEL UP ke Level {DesktopPetStore.State.Level}! ♥"
                : "Hehe, enak banget dielus! Semangat fokusnya ♥ (+5 XP, +2 🪙)");
        }

        private void FeedButton_Click(object sender, RoutedEventArgs e)
        {
            WakeUpIfNapping();
            var leveled = DesktopPetStore.RecordFeed();
            _squashYSpring.Impulse(-4.8);
            _particles.EmitHearts(_petX + 38, 82, 4);
            if (leveled)
            {
                _particles.EmitConfetti(_petX + 38, 78, 14);
                DesktopSoundService.PlayLevelUp();
            }
            else
            {
                DesktopSoundService.PlayPat();
            }

            TriggerReaction("🍖", Color.FromRgb(166, 227, 161), PetExpression.Happy, 1.5);
            SetSpeech(leveled
                ? $"Nyam nyam! Kenyang dan LEVEL UP ke Level {DesktopPetStore.State.Level}!"
                : "Nyam nyam! Makasih makanannya! (+8 XP, +2 🪙)");
        }

        private void PlayButton_Click(object sender, RoutedEventArgs e)
        {
            var throwX = _petX > _stageWidth / 2.0 ? 28.0 : Math.Max(40.0, _stageWidth - 42.0);
            LaunchBall(throwX, 46.0);
        }

        private void DanceButton_Click(object sender, RoutedEventArgs e)
        {
            WakeUpIfNapping();
            _ballActive = false;
            ToyBall.Visibility = Visibility.Collapsed;
            _danceStyle = (StageDanceStyle)_rng.Next(0, 4);
            _danceOriginX = _petX;
            _danceRemaining = 4.2;
            _nextNoteEmitSec = _clock.Elapsed.TotalSeconds;
            _squashYSpring.Impulse(-3.6);
            _sprite.SetExpression(PetExpression.Happy);
            _sprite.SetBadge("♪", Color.FromRgb(203, 166, 247));
            DesktopPetStore.Mutate(s => s.Happiness += 8);
            SetSpeech(_danceStyle switch
            {
                StageDanceStyle.SideShuffle => "Side shuffle time! 🕺✨",
                StageDanceStyle.SpinHop => "Spin & groove time! 💫🎶",
                StageDanceStyle.HappyWiggle => "Happy wiggle dance! 🎶",
                _ => "Happy dance time! 🎶✨",
            });
        }

        private void NapButton_Click(object sender, RoutedEventArgs e)
        {
            _isNapping = !_isNapping;
            if (_isNapping)
            {
                _ballActive = false;
                ToyBall.Visibility = Visibility.Collapsed;
                _danceRemaining = 0;
                _celebrateRemaining = 0;
                _napTimer.Start();
                _nextSleepZEmitSec = _clock.Elapsed.TotalSeconds + 0.4;
                NapButton.Content = "☀ Wake Up";
                _sprite.SetExpression(PetExpression.Sleepy);
                SetSpeech("Zzz... tidur sebentar buat isi energi...");
            }
            else
            {
                _napTimer.Stop();
                NapButton.Content = "💤 Nap";
                _sprite.SetExpression(PetExpression.Neutral);
                _sprite.ClearBadge();
                SetSpeech("Halo! Aku sudah bangun lagi!");
            }

            RefreshUi();
        }

        private void HatButton_Click(object sender, RoutedEventArgs e)
        {
            var next = PetNames.NextUnlockedHat((PetHat)DesktopPetStore.State.SelectedHat, DesktopPetStore.State);
            DesktopPetStore.Mutate(s =>
            {
                s.SelectedHat = (int)next;
                s.SetHatForSpecies((PetSpecies)s.Species, null);
            });
            _squashYSpring.Impulse(-3.5);
            _sprite.ImpulseSecondary(65.0, 0);
            _particles.EmitSparkles(_petX + 38, 70, 4);

            var unlocked = PetNames.CountUnlockedHats(DesktopPetStore.State);
            var totalHats = PetNames.TotalUnlockableHats;
            SetSpeech(next == PetHat.None
                ? $"Topi dilepas ({unlocked}/{totalHats} terbuka)."
                : $"Pakai {PetNames.HatLabel(next)}! ({unlocked}/{totalHats} terbuka — naik Level/Streak buat buka lainnya!)");
        }

        private void SelectCat_Click(object sender, RoutedEventArgs e) => SelectSpecies(PetSpecies.Cat, PetNames.DefaultName(PetSpecies.Cat));
        private void SelectFox_Click(object sender, RoutedEventArgs e) => SelectSpecies(PetSpecies.Fox, PetNames.DefaultName(PetSpecies.Fox));
        private void SelectBot_Click(object sender, RoutedEventArgs e) => SelectSpecies(PetSpecies.Bot, PetNames.DefaultName(PetSpecies.Bot));
        private void SelectGhost_Click(object sender, RoutedEventArgs e) => SelectSpecies(PetSpecies.Ghost, PetNames.DefaultName(PetSpecies.Ghost));
        private void SelectPenguin_Click(object sender, RoutedEventArgs e) => SelectSpecies(PetSpecies.Penguin, PetNames.DefaultName(PetSpecies.Penguin));
        private void SelectShiba_Click(object sender, RoutedEventArgs e) => SelectSpecies(PetSpecies.Shiba, PetNames.DefaultName(PetSpecies.Shiba));
        private void SelectRex_Click(object sender, RoutedEventArgs e) => SelectSpecies(PetSpecies.Rex, PetNames.DefaultName(PetSpecies.Rex));
        private void SelectClawd_Click(object sender, RoutedEventArgs e) => SelectSpecies(PetSpecies.ClaudeCode, PetNames.DefaultName(PetSpecies.ClaudeCode));
        private void SelectVolty_Click(object sender, RoutedEventArgs e) => SelectSpecies(PetSpecies.Volty, PetNames.DefaultName(PetSpecies.Volty));
        private void SelectKuro_Click(object sender, RoutedEventArgs e) => SelectSpecies(PetSpecies.Kuro, PetNames.DefaultName(PetSpecies.Kuro));
        private void SelectSprout_Click(object sender, RoutedEventArgs e) => SelectSpecies(PetSpecies.Sprout, PetNames.DefaultName(PetSpecies.Sprout));
        private void SelectFinny_Click(object sender, RoutedEventArgs e) => SelectSpecies(PetSpecies.Finny, PetNames.DefaultName(PetSpecies.Finny));

        private void SelectSpecies(PetSpecies species, string defaultName)
        {
            if (_editingParty)
            {
                TogglePartyMemberFromUi(species);
                return;
            }

            WakeUpIfNapping();
            DesktopPetStore.Mutate(s =>
            {
                s.Species = (int)species;
                if (!s.CustomNameSet)
                {
                    s.Name = defaultName;
                }
            });
            _squashYSpring.Impulse(-4.5);
            switch (species)
            {
                case PetSpecies.Volty:
                    _particles.EmitZap(_petX + 38, 82, 6);
                    break;
                case PetSpecies.Sprout:
                    _particles.EmitLeaves(_petX + 38, 82, 7);
                    break;
                case PetSpecies.Finny:
                    _particles.EmitBubbles(_petX + 38, 82, 6);
                    _particles.EmitFish(_petX + 38, 82);
                    break;
                case PetSpecies.Rex:
                    _particles.EmitZap(_petX + 38, 82, 5);
                    _particles.EmitSparkles(_petX + 38, 82, 5);
                    break;
                default:
                    _particles.EmitSparkles(_petX + 38, 82, 7);
                    break;
            }
            TriggerReaction("✨", Color.FromRgb(137, 180, 250), PetExpression.Happy, 1.3);
            SetSpeech(species switch
            {
                PetSpecies.Ghost => "Booo~ aku Boo, siap melayang jaga bug bareng kamu! 👻",
                PetSpecies.Penguin => "Kwek! Aku Pebble, tetap adem & fokus di desktop 🐧❄️",
                PetSpecies.Shiba => "Woof! Aku Boba si Shiba, ayo semangat ngoding! 🐶✨",
                PetSpecies.ClaudeCode => "Beep boop! Aku Clawd 👾",
                PetSpecies.Volty => "Volty siap nyetrum bug! ⚡",
                PetSpecies.Kuro => "Meow~ Aku Kuro 🐈",
                PetSpecies.Sprout => "Halo! Aku Sprout, yuk panen progres bersih 🌱",
                PetSpecies.Finny => "Blub blub! Aku Finny, siap menemani di desktop 🤿",
                PetSpecies.Rex => "RAWR! Aku Rexy si cyber-dino, siap melibas bug! 🦖",
                _ => $"Halo! Aku {defaultName}, partner fokus barumu!",
            });
        }

        private void SpeciesChip_RightClick(object sender, MouseButtonEventArgs e)
        {
            if (sender is FrameworkElement fe &&
                fe.Tag is string tagStr &&
                int.TryParse(tagStr, out var spInt) &&
                Enum.IsDefined(typeof(PetSpecies), spInt))
            {
                e.Handled = true;
                TogglePartyMemberFromUi((PetSpecies)spInt);
            }
        }

        private void TogglePartyMemberFromUi(PetSpecies species)
        {
            if (species == (PetSpecies)DesktopPetStore.State.Species)
            {
                SetSpeech("Pet utama ★ selalu ikut party! Klik pet lain untuk atur anggota party.");
                return;
            }

            DesktopPetStore.Mutate(s => s.TogglePartyMember(species));
            var count = DesktopPetStore.State.GetActiveParty().Count;
            SetSpeech($"Party diupdate ({count}/{PetState.MaxPartySize} pet) — {PetNames.DefaultName(species)} diatur!");
        }

        private void PowerButton_Click(object sender, RoutedEventArgs e)
        {
            var enabled = DesktopPetStore.ToggleEnabled();
            SetSpeech(enabled
                ? "MyCodingPet aktif kembali! Ayo lanjut fokus 🚀"
                : "MyCodingPet dimatikan (OFF). Semua animasi & pet melayang dijeda agar hemat CPU.");
        }

        private void PartyButton_Click(object sender, RoutedEventArgs e)
        {
            DesktopPetStore.Mutate(s =>
            {
                var next = (s.PartySize % PetState.MaxPartySize) + 1;
                s.PartySize = next;
                if (s.PartyMembers != null && next > s.PartyMembers.Count)
                {
                    foreach (var comp in PetNames.DefaultCompanions((PetSpecies)s.Species))
                    {
                        var id = (int)comp;
                        if (!s.PartyMembers.Contains(id))
                        {
                            s.PartyMembers.Add(id);
                            if (s.PartyMembers.Count >= next) break;
                        }
                    }
                }
            });
            SetSpeech(DesktopPetStore.State.PartySize == 1
                ? "Mode solo: 1 pet menemani di desktop."
                : $"Party rame-rame! Sekarang ada {DesktopPetStore.State.PartySize} pet menemani! 🎉");
        }

        private void PickPartyButton_Click(object sender, RoutedEventArgs e)
        {
            _editingParty = !_editingParty;
            RefreshUi();
            SetSpeech(_editingParty
                ? $"Mode Pilih Party aktif! Klik karakter mana saja di atas (maks {PetState.MaxPartySize}) lalu klik Selesai."
                : $"Party tersimpan ({DesktopPetStore.State.GetActiveParty().Count} pet)!");
        }

        private void ThemeButton_Click(object sender, RoutedEventArgs e)
        {
            DesktopPetStore.Mutate(s => s.Theme = (s.Theme + 1) % 3);
            var theme = (CozyTheme)DesktopPetStore.State.Theme;
            SetSpeech(theme switch
            {
                CozyTheme.Meadow => "Suasana lembah sore ala Stardew Valley 🌾✿",
                CozyTheme.Lagoon => "Menyelam santai di Blue Hole 🌊🤿",
                _ => "Langit malam tenang penuh bintang 🌙✦",
            });
        }

        private void FocusIntentionBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            FocusIntentionPlaceholder.Visibility = string.IsNullOrEmpty(FocusIntentionBox.Text)
                ? Visibility.Visible
                : Visibility.Collapsed;
        }

        private void FocusIntentionBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter && DesktopPetStore.FocusPhase == FocusPhase.Idle)
            {
                StartFocusFromUi();
                e.Handled = true;
            }
        }

        private void Preset15Radio_Checked(object sender, RoutedEventArgs e)
        {
            if (_syncingPresetRadios) return;
            DesktopPetStore.SetPomodoroPreset(15, 3);
            SetSpeech("⏱ Preset Fokus: 15m fokus / 3m istirahat.");
        }

        private void Preset25Radio_Checked(object sender, RoutedEventArgs e)
        {
            if (_syncingPresetRadios) return;
            DesktopPetStore.SetPomodoroPreset(25, 5);
            SetSpeech("⏱ Preset Fokus: 25m fokus / 5m istirahat.");
        }

        private void Preset50Radio_Checked(object sender, RoutedEventArgs e)
        {
            if (_syncingPresetRadios) return;
            DesktopPetStore.SetPomodoroPreset(50, 10);
            SetSpeech("⏱ Preset Fokus: 50m fokus / 10m istirahat.");
        }

        private void StartFocusFromUi()
        {
            if (!DesktopPetStore.State.Enabled)
            {
                SetSpeech("Nyalakan MyCodingPet (⏻) dulu untuk menjalankan Focus Studio.");
                return;
            }

            WakeUpIfNapping();
            DesktopPetStore.StartFocus(FocusIntentionBox.Text);
        }

        private void FocusPrimaryButton_Click(object sender, RoutedEventArgs e)
        {
            if (!DesktopPetStore.State.Enabled)
            {
                SetSpeech("Nyalakan MyCodingPet (⏻) dulu untuk menjalankan Focus Studio.");
                return;
            }

            switch (DesktopPetStore.FocusPhase)
            {
                case FocusPhase.Idle:
                    StartFocusFromUi();
                    break;
                case FocusPhase.Focusing:
                    DesktopPetStore.PauseFocus();
                    break;
                case FocusPhase.Paused:
                    DesktopPetStore.ResumeFocus();
                    break;
                case FocusPhase.Overtime:
                    DesktopPetStore.StartBreak();
                    break;
                case FocusPhase.Break:
                    DesktopPetStore.SkipBreak();
                    break;
            }
        }

        private void FocusQuickBreakButton_Click(object sender, RoutedEventArgs e)
        {
            if (!DesktopPetStore.State.Enabled) return;
            WakeUpIfNapping();
            DesktopPetStore.StartBreak();
        }

        private void FocusExtendButton_Click(object sender, RoutedEventArgs e)
        {
            DesktopPetStore.ExtendFocusMinutes(5);
        }

        private void FocusStopButton_Click(object sender, RoutedEventArgs e)
        {
            DesktopPetStore.StopFocus();
        }

        private void BreakEyeButton_Click(object sender, RoutedEventArgs e)
        {
            if (_eyeCareTimer.IsEnabled)
            {
                _eyeCareTimer.Stop();
                _eyeCareTimer.Start();
            }
            TriggerReaction("👀", Color.FromRgb(137, 220, 235), PetExpression.Relieved, 2.2);
            SetSpeech("👀 Mantap! Lihat jauh 20 detik bikin mata segar · timer 20-20-20 direset.");
        }

        private void BreakWaterButton_Click(object sender, RoutedEventArgs e)
        {
            TriggerReaction("💧", Color.FromRgb(137, 220, 235), PetExpression.Happy, 2.0);
            SetSpeech("💧 Minum segelas air putih dulu yuk, biar tetap fokus!");
        }

        private void BreakStretchButton_Click(object sender, RoutedEventArgs e)
        {
            _squashYSpring.Impulse(-3.2);
            TriggerReaction("🤸", Color.FromRgb(166, 227, 161), PetExpression.Happy, 2.0);
            SetSpeech("🤸 Stretch bahu & pergelangan tangan 10 detik — mantap!");
        }

        private void FloatingPetButton_Click(object sender, RoutedEventArgs e)
        {
            _onToggleFloatingPet();
            var visible = _isFloatingPetVisible();
            RefreshDesktopButtons();
            SetSpeech(visible
                ? "🐾 Pet melayang di desktop ditampilkan! Drag & lempar aku di layar ✨"
                : "🐾 Pet melayang di desktop disembunyikan. Kamu bisa tampilkan lagi kapan saja.");
        }

        private void TopmostButton_Click(object sender, RoutedEventArgs e)
        {
            Topmost = !Topmost;
            DesktopPetStore.Mutate(s => s.DesktopAlwaysOnTop = Topmost);
            RefreshDesktopButtons();
            SetSpeech(Topmost
                ? "📌 Focus Studio dikunci selalu di atas jendela lain."
                : "📌 Focus Studio kembali ke mode jendela normal.");
        }

        private void MonitorButton_Click(object sender, RoutedEventArgs e)
        {
            DesktopAppHost.CycleMonitor();
            RefreshDesktopButtons();
            SetSpeech($"🖥 Pet melayang dipindahkan ke {DesktopAppHost.CurrentMonitorLabel}!");
        }

        private void DesktopBallButton_Click(object sender, RoutedEventArgs e)
        {
            if (!DesktopPetStore.State.Enabled)
            {
                SetSpeech("Nyalakan MyCodingPet (⏻) dulu untuk melempar bola di desktop.");
                return;
            }

            DesktopAppHost.LaunchDesktopBall();
            SetSpeech("🎾 Bola dilempar ke taskbar desktop! Lihat party-mu mengejarnya!");
        }

        private void StartupButton_Click(object sender, RoutedEventArgs e)
        {
            var next = !StartupService.IsEnabled();
            var ok = StartupService.SetEnabled(next);
            RefreshDesktopButtons();
            if (!ok)
            {
                SetSpeech("⚠ Gagal mengubah pengaturan Startup Windows.");
                return;
            }

            SetSpeech(next
                ? "🚀 Startup ON: MyCodingPet Desktop otomatis jalan di system tray saat Windows menyala."
                : "🚀 Startup OFF: MyCodingPet Desktop tidak dijalankan otomatis saat startup.");
        }

        private void AmbienceButton_Click(object sender, RoutedEventArgs e)
        {
            var mode = FocusAmbienceService.CycleMode();
            RefreshDesktopButtons();
            SetSpeech(mode switch
            {
                FocusAmbienceMode.BrownNoise => "🌧 Ambience: Brown Noise lembut aktif (otomatis mengecil saat Break).",
                FocusAmbienceMode.SoftRain => "🌧 Ambience: Soft Rain aktif — suasana hujan cozy untuk fokus!",
                FocusAmbienceMode.CozyFireplace => "🔥 Ambience: Cozy Fireplace aktif — suara api unggun hangat!",
                FocusAmbienceMode.SoftLoFiHum => "🌙 Ambience: Soft Lo-Fi Hum aktif — pad tenang untuk deep focus!",
                _ => "🔇 Focus Ambience dimatikan.",
            });
        }

        private void FocusShieldButton_Click(object sender, RoutedEventArgs e)
        {
            DesktopPetStore.Mutate(s => s.FocusShieldEnabled = !s.FocusShieldEnabled);
            if (DesktopPetStore.State.FocusShieldEnabled)
            {
                _particles.Clear();
                SetSpeech("🛡 Mode Fokus Tenang aktif — pet duduk manis tanpa gangguan.");
            }
            else
            {
                SetSpeech("🛡 Mode Fokus Tenang dimatikan. Pet siap beraksi lagi! ✨");
            }
        }

        private void AutoGhostButton_Click(object sender, RoutedEventArgs e)
        {
            DesktopPetStore.Mutate(s => s.AutoGhostMode = !s.AutoGhostMode);
            SetSpeech(DesktopPetStore.State.AutoGhostMode
                ? "👻 Auto-Ghost ON: pet otomatis memudar saat kursor mendekat."
                : "👻 Auto-Ghost OFF: pet selalu tampil penuh.");
        }

        private void SoundButton_Click(object sender, RoutedEventArgs e)
        {
            DesktopPetStore.Mutate(s => s.SoundEffectsEnabled = !s.SoundEffectsEnabled);
            if (DesktopPetStore.State.SoundEffectsEnabled)
            {
                DesktopSoundService.PlayPat();
                SetSpeech("🔊 Suara Cozy aktif! Chime lembut saat elus, fokus selesai, & level up.");
            }
            else
            {
                SetSpeech("🔇 Suara Cozy dimatikan.");
            }
        }

        private void EditorSizeButton_Click(object sender, RoutedEventArgs e)
        {
            DesktopPetStore.Mutate(s => s.EditorSize = (s.EditorSize + 1) % 3);
            var sizeLabel = PetNames.EditorSizeLabel((EditorPetSize)DesktopPetStore.State.EditorSize);
            SetSpeech($"📐 Ukuran pet desktop & editor diubah ke {sizeLabel}!");
        }

        private void EyeCareButton_Click(object sender, RoutedEventArgs e)
        {
            DesktopPetStore.Mutate(s => s.EyeBreakReminderEnabled = !s.EyeBreakReminderEnabled);
            SetSpeech(DesktopPetStore.State.EyeBreakReminderEnabled
                ? "👀 Pengingat mata 20-20-20 aktif tiap 20 menit!"
                : "👀 Pengingat mata 20-20-20 dimatikan.");
        }

        private void LowPowerButton_Click(object sender, RoutedEventArgs e)
        {
            DesktopPetStore.Mutate(s => s.LowPowerMode = !s.LowPowerMode);
            SetSpeech(DesktopPetStore.State.LowPowerMode
                ? "⚡ Mode Ringan aktif (~25 fps, tanpa partikel latar & parallax)."
                : "✨ Mode Normal aktif (60 fps VSync & efek penuh).");
        }

        private void AmbienceVolumeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (AmbienceVolumeText == null) return;
            var pct = (int)Math.Round(e.NewValue);
            AmbienceVolumeText.Text = $"{pct}%";
            FocusAmbienceService.SetVolumePercent(pct);
        }

        private int _nextSnackKindIndex;

        private void WallClimbNowButton_Click(object sender, RoutedEventArgs e)
        {
            DesktopAppHost.TriggerWallClimb();
            SetSpeech("🧗 Pet meluncur ke tepi monitor untuk memanjat lalu melayang turun! 🪂");
        }

        private void LaserPointerButton_Click(object sender, RoutedEventArgs e)
        {
            DesktopAppHost.ToggleLaserPointer();
            SetSpeech("🔴 Laser Pointer di-toggle! Gerakkan kursor biar party mengejarnya (Esc untuk matikan).");
        }

        private void DropSnackButton_Click(object sender, RoutedEventArgs e)
        {
            var kind = (DesktopSnackKind)(_nextSnackKindIndex % 3);
            _nextSnackKindIndex++;
            DesktopAppHost.DropDesktopSnack(kind);
            SetSpeech($"Jatuhkan {DesktopToyAndParkourMath.SnackLabel(kind)}!");
        }

        private void TrampolineToggleButton_Click(object sender, RoutedEventArgs e)
        {
            DesktopPetStore.Mutate(s => s.DesktopTrampolineEnabled = !s.DesktopTrampolineEnabled);
            SetSpeech(DesktopPetStore.State.DesktopTrampolineEnabled
                ? "🎪 Trampolin Taskbar ON! Pet yang lewat akan mental tinggi lalu melayang turun!"
                : "🎪 Trampolin Taskbar OFF.");
        }

        private void AutoMonitorToggleButton_Click(object sender, RoutedEventArgs e)
        {
            DesktopPetStore.Mutate(s => s.DesktopAutoMultiMonitorRoaming = !s.DesktopAutoMultiMonitorRoaming);
            SetSpeech(DesktopPetStore.State.DesktopAutoMultiMonitorRoaming
                ? "🖥 Auto-Monitor ON: pet bisa menyebrang otomatis antar monitor bersebelahan!"
                : "🖥 Auto-Monitor OFF: pet tetap di monitor pilihanmu.");
        }

        private void CozyEventsToggleButton_Click(object sender, RoutedEventArgs e)
        {
            DesktopPetStore.Mutate(s => s.DesktopCozyEventsEnabled = !s.DesktopCozyEventsEnabled);
            SetSpeech(DesktopPetStore.State.DesktopCozyEventsEnabled
                ? "🦋 Event Cozy ON: pet sesekali ngintip di tepi layar & ada kupu-kupu/kunang-kunang!"
                : "🦋 Event Cozy OFF.");
        }

        private void MusicReactiveButton_Click(object sender, RoutedEventArgs e)
        {
            DesktopPetStore.Mutate(s => s.DesktopMusicReactiveEnabled = !s.DesktopMusicReactiveEnabled);
            SetSpeech(DesktopPetStore.State.DesktopMusicReactiveEnabled
                ? "🎧 Reaksi Musik ON: pet pakai headphones & head-bob saat kamu putar lagu!"
                : "🎧 Reaksi Musik OFF.");
        }

        private void TypingRhythmButton_Click(object sender, RoutedEventArgs e)
        {
            DesktopPetStore.Mutate(s => s.DesktopTypingRhythmEnabled = !s.DesktopTypingRhythmEnabled);
            SetSpeech(DesktopPetStore.State.DesktopTypingRhythmEnabled
                ? "⌨️ Ritme Ketik ON (Anti-Keylogger): pet ikut semangat saat kamu ngebut ngetik!"
                : "⌨️ Ritme Ketik OFF.");
        }

        private void AppContextButton_Click(object sender, RoutedEventArgs e)
        {
            DesktopPetStore.Mutate(s => s.DesktopAppContextEnabled = !s.DesktopAppContextEnabled);
            SetSpeech(DesktopPetStore.State.DesktopAppContextEnabled
                ? "🧠 App Mood ON: pet menyesuaikan gaya untuk IDE, Musik, dan tenang saat Meeting."
                : "🧠 App Mood OFF.");
        }

        private void GitWatcherButton_Click(object sender, RoutedEventArgs e)
        {
            using var dlg = new System.Windows.Forms.FolderBrowserDialog
            {
                Description = "Pilih folder repositori Git (yang punya .git) untuk dipantau oleh MyCodingPet Desktop:",
                UseDescriptionForTitle = true,
                ShowNewFolderButton = false,
            };

            if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK || string.IsNullOrWhiteSpace(dlg.SelectedPath))
            {
                return;
            }

            if (!DesktopGitWatcherService.TryResolveGitLogsDir(dlg.SelectedPath, out _, out var repoName))
            {
                SetSpeech("Folder itu belum memiliki .git/logs (lakukan minimal 1 commit dulu atau pilih root repo Git).");
                return;
            }

            if (DesktopPetStore.AddWatchedGitRepo(dlg.SelectedPath))
            {
                DesktopSoundService.PlayPat();
                SetSpeech($"📂 Git Watcher aktif untuk repo '{repoName}'! Commit & push akan dirayakan otomatis 🚀");
            }
            else
            {
                SetSpeech($"📂 Repo '{repoName}' sudah dipantau oleh Git Watcher.");
            }
        }

        private void WallClimbToggleButton_Click(object sender, RoutedEventArgs e)
        {
            DesktopPetStore.Mutate(s => s.DesktopWallClimbEnabled = !s.DesktopWallClimbEnabled);
            SetSpeech(DesktopPetStore.State.DesktopWallClimbEnabled
                ? "🧗 Panjat Layar ON: pet bisa memanjat tepi kiri/kanan monitor lalu melayang turun!"
                : "🧗 Panjat Layar OFF: pet tetap berjalan santai di bawah.");
        }

        private void GliderShopButton_Click(object sender, RoutedEventArgs e)
        {
            var state = DesktopPetStore.State;
            var nextLocked = PetGliderCatalog.NextLockedBuyableGlider(state);
            if (nextLocked.HasValue && state.Coins >= PetGliderCatalog.PriceCoins(nextLocked.Value))
            {
                if (DesktopPetStore.TryBuyOrSelectGlider(nextLocked.Value, out var buyMsg))
                {
                    DesktopSoundService.PlayCoin();
                    _particles.EmitSparkles(_petX + 38, 72, 6);
                }
                SetSpeech(buyMsg);
                return;
            }

            var current = (PetGlider)state.SelectedGlider;
            var nextUnlocked = PetGliderCatalog.NextUnlockedGlider(current, state);
            DesktopPetStore.TryBuyOrSelectGlider(nextUnlocked, out var msg);
            if (nextLocked.HasValue)
            {
                msg += $" (Buka berikutnya: {PetGliderCatalog.Emoji(nextLocked.Value)} {PetGliderCatalog.UnlockHint(nextLocked.Value)} / {PetGliderCatalog.PriceCoins(nextLocked.Value)}🪙)";
            }
            SetSpeech(msg);
        }

        private void WindowPerchButton_Click(object sender, RoutedEventArgs e)
        {
            DesktopPetStore.Mutate(s => s.DesktopWindowPerchEnabled = !s.DesktopWindowPerchEnabled);
            SetSpeech(DesktopPetStore.State.DesktopWindowPerchEnabled
                ? "🪟 Window Perch ON: pet leader bisa duduk di atas jendela aktif!"
                : "🪟 Window Perch OFF: pet tetap jalan santai di taskbar.");
        }

        private void FullscreenHideButton_Click(object sender, RoutedEventArgs e)
        {
            DesktopPetStore.Mutate(s => s.DesktopHideInFullscreen = !s.DesktopHideInFullscreen);
            SetSpeech(DesktopPetStore.State.DesktopHideInFullscreen
                ? "🎬 Auto-Hide Fullscreen ON: pet ngumpet otomatis saat nonton/presentasi/game."
                : "🎬 Auto-Hide Fullscreen OFF: pet tetap tampil selalu.");
        }

        private void IdlePauseButton_Click(object sender, RoutedEventArgs e)
        {
            DesktopPetStore.Mutate(s =>
            {
                s.AutoPauseIdleMinutes = s.AutoPauseIdleMinutes switch
                {
                    0 => 5,
                    5 => 10,
                    _ => 0,
                };
            });
            SetSpeech(DesktopPetStore.State.AutoPauseIdleMinutes > 0
                ? $"💤 Auto-Pause Idle aktif: fokus jeda otomatis setelah {DesktopPetStore.State.AutoPauseIdleMinutes} menit tanpa aktivitas."
                : "💤 Auto-Pause Idle dimatikan.");
        }

        private void CycleGoalButton_Click(object sender, RoutedEventArgs e)
        {
            DesktopPetStore.Mutate(s =>
            {
                s.DailyFocusGoalMinutes = s.DailyFocusGoalMinutes switch
                {
                    30 => 60,
                    60 => 90,
                    90 => 120,
                    _ => 30,
                };
            });
            SetSpeech($"🎯 Target fokus harian diubah ke {DesktopPetStore.State.DailyFocusGoalMinutes} menit!");
        }

        private void CopyStandupButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var summary = DesktopPetStore.State.BuildTodayStandupSummary(DateTime.Now);
                Clipboard.SetText(summary);
                SetSpeech("📋 Ringkasan hari ini disalin ke clipboard! Siap ditempel buat standup.");
            }
            catch
            {
                SetSpeech("Gagal menyalin ringkasan ke clipboard.");
            }
        }

        private void DecorShopButton_Click(object sender, RoutedEventArgs e)
        {
            var state = DesktopPetStore.State;
            var nextLocked = RoomDecorCatalog.NextLockedDecor(state);
            RoomDecor target;
            if (nextLocked.HasValue && state.Coins >= RoomDecorCatalog.PriceCoins(nextLocked.Value))
            {
                target = nextLocked.Value;
            }
            else if (RoomDecorCatalog.CountUnlocked(state) > 0)
            {
                // Cycle equipping the first unlocked decor not yet equipped (or toggle first unlocked)
                target = RoomDecor.Monstera;
                for (var i = 0; i < RoomDecorCatalog.All.Length; i++)
                {
                    var d = RoomDecorCatalog.All[i];
                    if (RoomDecorCatalog.IsUnlocked(d, state))
                    {
                        target = d;
                        if (!RoomDecorCatalog.IsEquipped(d, state)) break;
                    }
                }
            }
            else if (nextLocked.HasValue)
            {
                target = nextLocked.Value;
            }
            else
            {
                return;
            }

            if (DesktopPetStore.TryBuyOrToggleDecor(target, out var msg))
            {
                DesktopSoundService.PlayCoin();
                _particles.EmitSparkles(_petX + 38, 72, 6);
            }
            SetSpeech(msg);
        }

        private void OpenSkinStudioButton_Click(object sender, RoutedEventArgs e)
        {
            DesktopAppHost.OpenPixelSkinStudio();
        }

        private void SoftOvertimeButton_Click(object sender, RoutedEventArgs e)
        {
            DesktopPetStore.Mutate(s => s.SoftOvertimeEnabled = !s.SoftOvertimeEnabled);
            SetSpeech(DesktopPetStore.State.SoftOvertimeEnabled
                ? "✨ Soft Overtime ON: saat timer habis, lanjut +mm:ss agar flow kerja tidak terpotong."
                : "✨ Soft Overtime OFF: otomatis masuk istirahat saat timer fokus selesai.");
        }

        private void AutoPauseLockButton_Click(object sender, RoutedEventArgs e)
        {
            DesktopPetStore.Mutate(s => s.AutoPauseOnLock = !s.AutoPauseOnLock);
            SetSpeech(DesktopPetStore.State.AutoPauseOnLock
                ? "🔒 Auto-Jeda saat Lock ON: timer fokus otomatis jeda saat Windows dikunci/sleep."
                : "🔒 Auto-Jeda saat Lock OFF: timer tetap berjalan walau layar terkunci.");
        }

        private void ToggleRoamingButton_Click(object sender, RoutedEventArgs e)
        {
            DesktopPetStore.Mutate(s => s.EditorOverlayEnabled = !s.EditorOverlayEnabled);
            SetSpeech(DesktopPetStore.State.EditorOverlayEnabled
                ? "🏃 Overlay pet di editor Visual Studio aktif (sinkron otomatis)."
                : "⏸ Overlay pet di editor Visual Studio dimatikan (sinkron otomatis).");
        }

        private void BuyHatButton_Click(object sender, RoutedEventArgs e)
        {
            var nextBuyable = PetNames.NextLockedBuyableHat(DesktopPetStore.State);
            if (!nextBuyable.HasValue)
            {
                SetSpeech("Semua topi sudah terbuka! 🎉");
                return;
            }

            var target = nextBuyable.Value;
            var price = PetNames.HatPriceCoins(target);
            var bought = false;
            DesktopPetStore.Mutate(s => bought = PetNames.TryBuyHat(target, s));
            if (bought)
            {
                DesktopSoundService.PlayCoin();
                _particles.EmitConfetti(_petX + 38, 70, 12);
                SetSpeech($"🛒 Berhasil beli {PetNames.HatLabel(target)} seharga {price} 🪙!");
            }
            else
            {
                SetSpeech($"Koin belum cukup untuk {PetNames.HatLabel(target)} (butuh {price} 🪙, punya {DesktopPetStore.State.Coins} 🪙).");
            }
        }

        private void CustomSkinButton_Click(object sender, RoutedEventArgs e)
        {
            var skins = CustomSkinLoader.LoadAll();
            if (skins.Count == 0)
            {
                var dir = CustomSkinLoader.EnsureSampleSkin();
                skins = CustomSkinLoader.LoadAll(dir);
            }

            if (skins.Count == 0)
            {
                SetSpeech("Belum ada custom skin JSON valid di folder skins.");
                return;
            }

            var currentId = DesktopPetStore.State.ActiveCustomSkinId;
            var curIdx = -1;
            for (var i = 0; i < skins.Count; i++)
            {
                if (string.Equals(skins[i].Id, currentId, StringComparison.Ordinal))
                {
                    curIdx = i;
                    break;
                }
            }

            var nextId = curIdx + 1 < skins.Count ? skins[curIdx + 1].Id : string.Empty;
            var nextName = curIdx + 1 < skins.Count ? $"{skins[curIdx + 1].Emoji} {skins[curIdx + 1].Name}" : "Bawaan";
            DesktopPetStore.Mutate(s => s.ActiveCustomSkinId = nextId);
            SetSpeech(string.IsNullOrEmpty(nextId)
                ? "🧩 Kembali ke sprite bawaan!"
                : $"🧩 Custom skin aktif: {nextName}!");
        }

        private void OpenSkinsFolderButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var dir = CustomSkinLoader.EnsureSampleSkin();
                Process.Start(new ProcessStartInfo("explorer.exe", dir) { UseShellExecute = true });
                SetSpeech("📁 Folder skins dibuka! Edit/tambah JSON 16×9 di situ lalu klik 🧩 Skin.");
            }
            catch
            {
                SetSpeech("Gagal membuka folder skins.");
            }
        }

        private void ExportSaveButton_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new SaveFileDialog
            {
                Title = "Export MyCodingPet Save",
                Filter = "JSON files (*.json)|*.json",
                FileName = $"mycodingpet-backup-{DateTime.Now:yyyyMMdd}.json",
            };
            if (dlg.ShowDialog(this) == true)
            {
                SetSpeech(DesktopPetStore.ExportState(dlg.FileName)
                    ? "💾 Backup progres berhasil di-export!"
                    : "Gagal meng-export file backup.");
            }
        }

        private void ImportSaveButton_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog
            {
                Title = "Import MyCodingPet Save",
                Filter = "JSON files (*.json)|*.json",
            };
            if (dlg.ShowDialog(this) == true)
            {
                SetSpeech(DesktopPetStore.ImportState(dlg.FileName)
                    ? "📂 Progres berhasil dipulihkan! Selamat datang kembali ✨"
                    : "File JSON tidak valid atau gagal dibaca.");
            }
        }

        private void RenameButton_Click(object sender, RoutedEventArgs e)
        {
            RenameBox.Text = DesktopPetStore.State.Name;
            PetTitleText.Visibility = Visibility.Collapsed;
            RenameButton.Visibility = Visibility.Collapsed;
            RenameBox.Visibility = Visibility.Visible;
            RenameBox.Focus();
            RenameBox.SelectAll();
        }

        private void RenameBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                CommitRename();
                e.Handled = true;
            }
            else if (e.Key == Key.Escape)
            {
                CancelRename();
                e.Handled = true;
            }
        }

        private void RenameBox_LostFocus(object sender, RoutedEventArgs e)
        {
            if (RenameBox.Visibility == Visibility.Visible)
            {
                CommitRename();
            }
        }

        private void CommitRename()
        {
            var newName = (RenameBox.Text ?? string.Empty).Trim();
            RenameBox.Visibility = Visibility.Collapsed;
            PetTitleText.Visibility = Visibility.Visible;
            RenameButton.Visibility = Visibility.Visible;

            if (newName.Length > 0 && newName.Length <= 24)
            {
                DesktopPetStore.Mutate(s =>
                {
                    s.Name = newName;
                    s.CustomNameSet = true;
                });
                SetSpeech($"Yeay! Mulai sekarang panggil aku {newName} ✨");
            }
        }

        private void CancelRename()
        {
            RenameBox.Visibility = Visibility.Collapsed;
            PetTitleText.Visibility = Visibility.Visible;
            RenameButton.Visibility = Visibility.Visible;
        }

        private void WakeUpIfNapping()
        {
            if (!_isNapping) return;
            _isNapping = false;
            _napTimer.Stop();
            NapButton.Content = "💤 Nap";
            _sprite.SetExpression(PetExpression.Neutral);
            _sprite.ClearBadge();
        }

        private void TriggerReaction(string symbol, Color color, PetExpression expression, double durationSec)
        {
            _sprite.SetBadge(symbol, color);
            _sprite.SetExpression(expression);
            _celebrateRemaining = durationSec;
        }

        private void SetSpeech(string text)
        {
            SpeechText.Text = text;
            _speechPopRemaining = 0.16;
        }

        private void SyncCustomSkin()
        {
            var activeId = DesktopPetStore.State.ActiveCustomSkinId;
            if (string.IsNullOrWhiteSpace(activeId))
            {
                _sprite.SetCustomSkin(null);
                return;
            }

            var skins = CustomSkinLoader.LoadAll();
            CustomPixelPetDefinition? match = null;
            for (var i = 0; i < skins.Count; i++)
            {
                if (string.Equals(skins[i].Id, activeId, StringComparison.Ordinal))
                {
                    match = skins[i];
                    break;
                }
            }
            _sprite.SetCustomSkin(match);
        }

        private void RefreshDesktopButtons()
        {
            var floatingVisible = _isFloatingPetVisible();
            FloatingPetButton.Content = floatingVisible ? "🐾 Pet Desktop: ON" : "🐾 Pet Desktop: OFF";
            FloatingPetButton.BorderBrush = floatingVisible ? PowerOnBorder : ChipDefaultBorder;

            TopmostButton.Content = Topmost ? "📌 Di Atas: ON" : "📌 Di Atas: OFF";
            TopmostButton.BorderBrush = Topmost ? ChipActiveBorder : ChipDefaultBorder;

            MonitorButton.Content = $"🖥 {DesktopAppHost.CurrentMonitorLabel}";

            var startupOn = StartupService.IsEnabled();
            StartupButton.Content = startupOn ? "🚀 Startup: ON" : "🚀 Startup: OFF";
            StartupButton.BorderBrush = startupOn ? PowerOnBorder : ChipDefaultBorder;

            var ambienceMode = FocusAmbienceService.Mode;
            AmbienceButton.Content = ambienceMode == FocusAmbienceMode.Off
                ? "🌧 Ambience: OFF"
                : $"🌧 {FocusAmbienceService.ModeLabel}";
            AmbienceButton.BorderBrush = ambienceMode != FocusAmbienceMode.Off ? ChipActiveBorder : ChipDefaultBorder;

            var vol = FocusAmbienceService.VolumePercent;
            if (Math.Abs(AmbienceVolumeSlider.Value - vol) > 0.5)
            {
                AmbienceVolumeSlider.Value = vol;
            }
            AmbienceVolumeText.Text = $"{vol}%";
        }

        private void ApplyVisualRingProgress()
        {
            if (_visualRingProgress <= 0.001)
            {
                FocusRingArc.Visibility = Visibility.Collapsed;
                _ringDashArray[0] = 0.0;
            }
            else
            {
                FocusRingArc.Visibility = Visibility.Visible;
                _ringDashArray[0] = RingCircumferenceInThicknessUnits * Math.Min(1.0, _visualRingProgress);
            }
        }

        private void RefreshFocusUi(FocusSessionSnapshot snap)
        {
            var state = DesktopPetStore.State;
            FocusClockText.Text = snap.FormattedClock;
            FocusRingIcon.Text = snap.PhaseIcon;
            FocusStatsText.Text = $"Hari ini: {state.DailyFocusSessions} sesi · {state.DailyFocusMinutes}m · 🔥 {state.FocusStreakDays}d";

            _targetRingProgress = Math.Max(0.0, Math.Min(1.0, snap.Progress));
            if (!ShouldRenderFrames || snap.Phase == FocusPhase.Idle || state.LowPowerMode || !SystemParameters.ClientAreaAnimation)
            {
                _visualRingProgress = _targetRingProgress;
                ApplyVisualRingProgress();
            }

            SolidColorBrush accent;
            SolidColorBrush ctaBg;
            string phaseText;
            switch (snap.Phase)
            {
                case FocusPhase.Focusing:
                    accent = PhaseFocusBrush;
                    ctaBg = PhaseFocusBg;
                    phaseText = string.IsNullOrEmpty(snap.Intention) ? "Sedang fokus" : $"Fokus · {snap.Intention}";
                    FocusPrimaryButton.Content = "⏸ Jeda";
                    FocusPresetContainer.Visibility = Visibility.Collapsed;
                    FocusQuickBreakButton.Visibility = Visibility.Collapsed;
                    FocusExtendButton.Visibility = Visibility.Visible;
                    FocusStopButton.Visibility = Visibility.Visible;
                    BreakRitualBar.Visibility = Visibility.Collapsed;
                    FocusDeskLampProp.Visibility = Visibility.Visible;
                    BreakCupProp.Visibility = Visibility.Collapsed;
                    FocusAtmosphereOverlay.Background = FocusWarmGlowBrush;
                    _targetAtmosphereOpacity = 1.0;
                    break;

                case FocusPhase.Paused:
                    accent = PhasePausedBrush;
                    ctaBg = PhasePausedBg;
                    phaseText = "Dijeda · santai";
                    FocusPrimaryButton.Content = "▶ Lanjut";
                    FocusPresetContainer.Visibility = Visibility.Collapsed;
                    FocusQuickBreakButton.Visibility = Visibility.Collapsed;
                    FocusExtendButton.Visibility = Visibility.Visible;
                    FocusStopButton.Visibility = Visibility.Visible;
                    BreakRitualBar.Visibility = Visibility.Collapsed;
                    FocusDeskLampProp.Visibility = Visibility.Visible;
                    BreakCupProp.Visibility = Visibility.Collapsed;
                    FocusAtmosphereOverlay.Background = FocusWarmGlowBrush;
                    _targetAtmosphereOpacity = 0.35;
                    break;

                case FocusPhase.Overtime:
                    accent = PhaseOvertimeBrush;
                    ctaBg = PhaseOvertimeBg;
                    phaseText = "Mode Flow ✨";
                    FocusPrimaryButton.Content = "☕ Mulai Break";
                    FocusPresetContainer.Visibility = Visibility.Collapsed;
                    FocusQuickBreakButton.Visibility = Visibility.Collapsed;
                    FocusExtendButton.Visibility = Visibility.Collapsed;
                    FocusStopButton.Visibility = Visibility.Visible;
                    BreakRitualBar.Visibility = Visibility.Collapsed;
                    FocusDeskLampProp.Visibility = Visibility.Visible;
                    BreakCupProp.Visibility = Visibility.Collapsed;
                    FocusAtmosphereOverlay.Background = FocusOvertimeGlowBrush;
                    _targetAtmosphereOpacity = 1.0;
                    break;

                case FocusPhase.Break:
                    accent = PhaseBreakBrush;
                    ctaBg = PhaseBreakBg;
                    phaseText = "Istirahat sejenak";
                    FocusPrimaryButton.Content = "⏭ Lewati Break";
                    FocusPresetContainer.Visibility = Visibility.Collapsed;
                    FocusQuickBreakButton.Visibility = Visibility.Collapsed;
                    FocusExtendButton.Visibility = Visibility.Collapsed;
                    FocusStopButton.Visibility = Visibility.Visible;
                    BreakRitualBar.Visibility = Visibility.Visible;
                    FocusDeskLampProp.Visibility = Visibility.Collapsed;
                    BreakCupProp.Visibility = Visibility.Visible;
                    FocusAtmosphereOverlay.Background = FocusBreakGlowBrush;
                    _targetAtmosphereOpacity = 1.0;
                    break;

                default:
                    accent = PhaseIdleBrush;
                    ctaBg = PhaseIdleBg;
                    phaseText = $"Siap fokus {state.PomodoroWorkMinutes}m";
                    FocusPrimaryButton.Content = "🍅 Mulai Fokus";
                    FocusPresetContainer.Visibility = Visibility.Visible;
                    FocusQuickBreakButton.Visibility = Visibility.Visible;
                    FocusExtendButton.Visibility = Visibility.Collapsed;
                    FocusStopButton.Visibility = Visibility.Collapsed;
                    BreakRitualBar.Visibility = Visibility.Collapsed;
                    FocusDeskLampProp.Visibility = Visibility.Collapsed;
                    BreakCupProp.Visibility = Visibility.Collapsed;
                    _targetAtmosphereOpacity = 0.0;
                    break;
            }

            if (!ShouldRenderFrames || state.LowPowerMode || !SystemParameters.ClientAreaAnimation)
            {
                _visualAtmosphereOpacity = _targetAtmosphereOpacity;
                FocusAtmosphereOverlay.Opacity = _visualAtmosphereOpacity;
            }

            FocusRingArc.Stroke = accent;
            FocusPhaseLabel.Text = phaseText;
            FocusPhaseLabel.Foreground = accent;
            FocusPrimaryButton.Background = ctaBg;
            FocusPrimaryButton.BorderBrush = accent;
            FocusCardBorder.BorderBrush = snap.IsActive ? accent : ChipDefaultBorder;

            _syncingPresetRadios = true;
            try
            {
                if (state.PomodoroWorkMinutes <= 15) Preset15Radio.IsChecked = true;
                else if (state.PomodoroWorkMinutes >= 45) Preset50Radio.IsChecked = true;
                else Preset25Radio.IsChecked = true;
            }
            finally
            {
                _syncingPresetRadios = false;
            }
        }

        private void RefreshUi()
        {
            var state = DesktopPetStore.State;
            var species = (PetSpecies)state.Species;
            PetTitleText.Text = $"{state.Name} ({species})";
            LevelText.Text = $"LVL {state.Level}";

            PowerButton.Content = state.Enabled ? "⏻ ON" : "⏻ OFF";
            PowerButton.Background = state.Enabled ? PowerOnBg : PowerOffBg;
            PowerButton.BorderBrush = state.Enabled ? PowerOnBorder : PowerOffBorder;

            var stage = PetNames.GetEvolutionStage(state.Level);
            EvolutionText.Text = PetNames.EvolutionLabel(stage);
            CoinsText.Text = $"🪙 {state.Coins}";
            _sprite.SetEvolution(stage);

            RefreshUiMoodAndStats();

            XpBar.Maximum = state.XpToNextLevel;
            XpBar.Value = state.Xp;
            XpText.Text = $"{state.Xp} / {state.XpToNextLevel} XP";

            HungerBar.Value = state.Hunger;
            HungerText.Text = $"{state.Hunger}%";

            HappinessBar.Value = state.Happiness;
            HappinessText.Text = $"{state.Happiness}%";

            EnergyBar.Value = state.Energy;
            EnergyText.Text = $"{state.Energy}%";

            ActivityCounterText.Text =
                $"Saves: {state.TotalSaves}  ·  Build OK: {state.TotalBuildsSucceeded}  ·  🔥 {state.CodingStreakDays}d";

            var activeParty = state.GetActiveParty();
            PartyButton.Content = $"👥 Party: {activeParty.Count}";
            PickPartyButton.Content = _editingParty ? "✅ Selesai" : "✨ Pilih Party";
            PickPartyButton.BorderBrush = _editingParty ? PowerOnBorder : ChipDefaultBorder;

            var hat = (PetHat)state.SelectedHat;
            var unlockedCount = PetNames.CountUnlockedHats(state);
            var totalHatsCount = PetNames.TotalUnlockableHats;
            HatButton.Content = hat == PetHat.None
                ? $"🎩 Topi ({unlockedCount}/{totalHatsCount})"
                : $"{PetNames.HatEmoji(hat)} ({unlockedCount}/{totalHatsCount})";

            RefreshDesktopButtons();
            FocusShieldButton.Content = state.FocusShieldEnabled ? "🛡 Tenang: ON" : "🛡 Tenang: OFF";
            AutoGhostButton.Content = state.AutoGhostMode ? "👻 Ghost: ON" : "👻 Ghost: OFF";
            SoundButton.Content = state.SoundEffectsEnabled ? "🔊 Suara: ON" : "🔇 Suara: OFF";
            EditorSizeButton.Content = $"📐 Ukuran: {PetNames.EditorSizeLabel((EditorPetSize)state.EditorSize)}";
            EyeCareButton.Content = state.EyeBreakReminderEnabled ? "👀 20m: ON" : "👀 20m: OFF";
            LowPowerButton.Content = state.LowPowerMode ? "⚡ Ringan: ON" : "⚡ Ringan: OFF";
            SoftOvertimeButton.Content = state.SoftOvertimeEnabled ? "✨ Flow: ON" : "✨ Flow: OFF";
            AutoPauseLockButton.Content = state.AutoPauseOnLock ? "🔒 Kunci: ON" : "🔒 Kunci: OFF";
            ToggleRoamingButton.Content = state.EditorOverlayEnabled ? "🏃 VS Pet: ON" : "⏸ VS Pet: OFF";

            state.EnsureDailyQuestsFresh(DateTime.Now);
            var qSave = state.DailySaveQuestClaimed ? "✅" : $"{Math.Min(5, state.DailySavesProgress)}/5";
            var qBuild = state.DailyBuildQuestClaimed ? "✅" : $"{Math.Min(3, state.DailyBuildsProgress)}/3";
            var qFocus = state.DailyFocusQuestClaimed ? "✅" : $"{Math.Min(1, state.DailyPomodorosProgress)}/1";
            DailyQuestsText.Text = $"Quest Hari Ini · Save {qSave} · Build {qBuild} · Fokus {qFocus}";

            var nextBuy = PetNames.NextLockedBuyableHat(state);
            if (nextBuy.HasValue)
            {
                var price = PetNames.HatPriceCoins(nextBuy.Value);
                BuyHatButton.Content = $"🛒 Beli {PetNames.HatLabel(nextBuy.Value)} ({price} 🪙)";
                BuyHatButton.IsEnabled = state.Coins >= price;
            }
            else
            {
                BuyHatButton.Content = "🎉 Semua Topi Sudah Terbuka!";
                BuyHatButton.IsEnabled = false;
            }

            var achCount = state.UnlockedAchievements?.Count ?? 0;
            AchievementsText.Text = $"🏆 Achievement: {achCount}/{PetAchievementCatalog.All.Count} · 📦 Commit/TFS: {state.TotalCommits} · 🚀 Push: {state.TotalPushes} · 🧪 Test OK: {state.TotalTestsPassedRuns}";

            FocusDashboardSummaryText.Text =
                $"🍅 Fokus hari ini: {state.DailyFocusSessions} sesi · {state.DailyFocusMinutes}m · Total: {state.TotalFocusMinutes}m · Streak: {state.FocusStreakDays}d (rekor {state.LongestFocusStreakDays}d)";

            var goal = Math.Max(15, state.DailyFocusGoalMinutes);
            var goalPct = Math.Min(100, (int)Math.Round(state.DailyFocusMinutes * 100.0 / goal));
            DailyGoalText.Text = $"Target Harian: {state.DailyFocusMinutes} / {goal}m ({goalPct}%)";
            CycleGoalButton.Content = $"🎯 {goal}m";
            DailyGoalBar.Maximum = goal;
            DailyGoalBar.Value = Math.Min(goal, state.DailyFocusMinutes);

            if (state.RecentFocusSessions != null && state.RecentFocusSessions.Count > 0)
            {
                var sb = new System.Text.StringBuilder();
                var take = Math.Min(5, state.RecentFocusSessions.Count);
                for (var i = 0; i < take; i++)
                {
                    var item = state.RecentFocusSessions[i];
                    var timePart = item.CompletedAtLocal.Length >= 16 ? item.CompletedAtLocal.Substring(11, 5) : item.CompletedAtLocal;
                    var note = string.IsNullOrWhiteSpace(item.Intention) ? "Deep focus" : item.Intention;
                    if (i > 0) sb.Append('\n');
                    sb.Append($"• {timePart} · {item.Minutes}m · {note}");
                }
                RecentSessionsText.Text = sb.ToString();
            }
            else
            {
                RecentSessionsText.Text = "Belum ada sesi fokus hari ini.";
            }

            var decorUnlocked = RoomDecorCatalog.CountUnlocked(state);
            var nextDecor = RoomDecorCatalog.NextLockedDecor(state);
            DecorShopButton.Content = nextDecor.HasValue
                ? $"🪴 Beli {RoomDecorCatalog.Emoji(nextDecor.Value)} ({RoomDecorCatalog.PriceCoins(nextDecor.Value)}🪙)"
                : $"🪴 Pajang Dekor ({decorUnlocked}/5)";

            DecorMonsteraProp.Visibility = RoomDecorCatalog.IsEquipped(RoomDecor.Monstera, state) ? Visibility.Visible : Visibility.Collapsed;
            DecorBooksProp.Visibility = RoomDecorCatalog.IsEquipped(RoomDecor.BookStack, state) ? Visibility.Visible : Visibility.Collapsed;
            DecorCandleProp.Visibility = RoomDecorCatalog.IsEquipped(RoomDecor.AromaCandle, state) ? Visibility.Visible : Visibility.Collapsed;
            DecorAquariumProp.Visibility = RoomDecorCatalog.IsEquipped(RoomDecor.MiniAquarium, state) ? Visibility.Visible : Visibility.Collapsed;
            DecorGuitarProp.Visibility = RoomDecorCatalog.IsEquipped(RoomDecor.CornerGuitar, state) ? Visibility.Visible : Visibility.Collapsed;

            WallClimbToggleButton.Content = state.DesktopWallClimbEnabled ? "🧗 Panjat: ON" : "🧗 Panjat: OFF";
            TrampolineToggleButton.Content = state.DesktopTrampolineEnabled ? "🎪 Trampolin: ON" : "🎪 Trampolin: OFF";
            AutoMonitorToggleButton.Content = state.DesktopAutoMultiMonitorRoaming ? "🖥 Auto-Mon: ON" : "🖥 Auto-Mon: OFF";
            CozyEventsToggleButton.Content = state.DesktopCozyEventsEnabled ? "🦋 Cozy: ON" : "🦋 Cozy: OFF";
            MusicReactiveButton.Content = state.DesktopMusicReactiveEnabled ? "🎧 Musik: ON" : "🎧 Musik: OFF";
            TypingRhythmButton.Content = state.DesktopTypingRhythmEnabled ? "⌨️ Ketik: ON" : "⌨️ Ketik: OFF";
            AppContextButton.Content = state.DesktopAppContextEnabled ? "🧠 App Mood: ON" : "🧠 App Mood: OFF";
            var repoCount = state.DesktopWatchedGitRepos?.Count ?? 0;
            GitWatcherButton.Content = $"📂 +Repo Git ({repoCount})";

            var aware = DesktopAwarenessService.Current;
            var musicTag = aware.IsMusicPlaying ? $"🎧 {aware.NowPlayingSource}: {aware.NowPlayingTrack}" : "🎧 Musik: diam";
            var flowTag = aware.FlowLevel >= 2 ? $"⌨️ Flow Lv{aware.FlowLevel}" : aware.FlowLevel == 1 ? "⌨️ Mengetik" : "⌨️ Santai";
            AwarenessStatusText.Text = $"{musicTag} · {flowTag} · 📂 Git: {repoCount} repo";

            DynamicSkyButton.Content = state.DesktopDynamicSkyEnabled ? "🌤 Langit: ON" : "🌤 Langit: OFF";
            var weatherMode = (DesktopWeatherMode)state.DesktopWeatherMode;
            var weatherCity = DesktopWeatherLogic.GetCityById(state.DesktopWeatherCityId);
            WeatherModeButton.Content = $"{DesktopWeatherLogic.ModeEmoji(weatherMode)} Cuaca: {DesktopWeatherLogic.ModeShortLabel(weatherMode)}";
            WeatherCityButton.Content = $"📍 {weatherCity.DisplayName.Split(',')[0]}";
            BatterySaverButton.Content = state.DesktopAutoBatterySaver ? "🔋 Baterai: ON" : "🔋 Baterai: OFF";
            RefreshDynamicSkyAndWeather(_clock.Elapsed.TotalSeconds);
            RefreshV41Controls();

            var nextGlider = PetGliderCatalog.NextLockedBuyableGlider(state);
            if (nextGlider.HasValue && state.Coins >= PetGliderCatalog.PriceCoins(nextGlider.Value))
            {
                GliderShopButton.Content = $"🪂 Beli {PetGliderCatalog.Emoji(nextGlider.Value)} ({PetGliderCatalog.PriceCoins(nextGlider.Value)}🪙)";
            }
            else
            {
                var curGlider = (PetGlider)state.SelectedGlider;
                GliderShopButton.Content = $"🪂 {PetGliderCatalog.Emoji(curGlider)} Glider";
            }

            WindowPerchButton.Content = state.DesktopWindowPerchEnabled ? "🪟 Window: ON" : "🪟 Window: OFF";
            FullscreenHideButton.Content = state.DesktopHideInFullscreen ? "🎬 Fullscr: ON" : "🎬 Fullscr: OFF";
            IdlePauseButton.Content = state.AutoPauseIdleMinutes > 0 ? $"💤 Idle: {state.AutoPauseIdleMinutes}m" : "💤 Idle: OFF";

            HeatmapText.Text = state.BuildHeatmapSummary(DateTime.Now, 28);
            CustomSkinButton.Content = string.IsNullOrWhiteSpace(state.ActiveCustomSkinId)
                ? "🧩 Skin: Bawaan"
                : $"🧩 {state.ActiveCustomSkinId}";

            RefreshFocusUi(DesktopPetStore.FocusSnapshot);

            var cozyTheme = (CozyTheme)state.Theme;
            ThemeButton.Content = $"🎨 {PetNames.ThemeLabel(cozyTheme)}";
            ApplyTheme(cozyTheme);

            UpdateChip(CatChip, PetSpecies.Cat, "Mochi", species, activeParty, ChipActiveBorder);
            UpdateChip(FoxChip, PetSpecies.Fox, "Fox", species, activeParty, ChipActiveBorder);
            UpdateChip(BotChip, PetSpecies.Bot, "Bot", species, activeParty, ChipActiveBorder);
            UpdateChip(ClawdChip, PetSpecies.ClaudeCode, "Clawd", species, activeParty, ClaudeActiveBorder);
            UpdateChip(VoltyChip, PetSpecies.Volty, "Volty", species, activeParty, VoltyActiveBorder);
            UpdateChip(KuroChip, PetSpecies.Kuro, "Kuro", species, activeParty, ChipActiveBorder);
            UpdateChip(SproutChip, PetSpecies.Sprout, "Sprout", species, activeParty, SproutActiveBorder);
            UpdateChip(FinnyChip, PetSpecies.Finny, "Finny", species, activeParty, FinnyActiveBorder);
            UpdateChip(GhostChip, PetSpecies.Ghost, "Boo", species, activeParty, ChipActiveBorder);
            UpdateChip(PenguinChip, PetSpecies.Penguin, "Pebble", species, activeParty, FinnyActiveBorder);
            UpdateChip(ShibaChip, PetSpecies.Shiba, "Boba", species, activeParty, VoltyActiveBorder);
            UpdateChip(RexChip, PetSpecies.Rex, "Rexy", species, activeParty, VoltyActiveBorder);
            RefreshFocusTasksUi(state);
        }

        private void ApplyTheme(CozyTheme theme)
        {
            if (_lastAppliedTheme == (int)theme) return;
            _lastAppliedTheme = (int)theme;

            switch (theme)
            {
                case CozyTheme.Meadow:
                    StageBorder.Background = MeadowSkyBrush;
                    StageFloor.Background = MeadowFloorBg;
                    StageFloor.BorderBrush = MeadowFloorBorder;
                    StageDecorText.Text = "🌾    ✿          🌱     ❀";
                    StageDecorText.Foreground = MeadowDecorFg;
                    break;

                case CozyTheme.Lagoon:
                    StageBorder.Background = LagoonWaterBrush;
                    StageFloor.Background = LagoonFloorBg;
                    StageFloor.BorderBrush = LagoonFloorBorder;
                    StageDecorText.Text = "🪸    🫧         🌿     🐚";
                    StageDecorText.Foreground = LagoonDecorFg;
                    break;

                default:
                    StageBorder.Background = MidnightBgBrush;
                    StageFloor.Background = MidnightFloorBg;
                    StageFloor.BorderBrush = MidnightFloorBorder;
                    StageDecorText.Text = "✦      ✧         ⋆";
                    StageDecorText.Foreground = MidnightDecorFg;
                    break;
            }
        }

        private void UpdateChip(
            Button chip,
            PetSpecies chipSpecies,
            string shortLabel,
            PetSpecies leader,
            List<PetSpecies> activeParty,
            Brush leaderBorder)
        {
            var isLeader = chipSpecies == leader;
            var inParty = activeParty.Contains(chipSpecies);
            var emoji = PetNames.Emoji(chipSpecies);

            if (_editingParty)
            {
                var mark = isLeader ? "★" : inParty ? "☑" : "☐";
                chip.Content = $"{mark} {shortLabel}";
            }
            else if (isLeader)
            {
                chip.Content = $"{emoji} {shortLabel} ★";
            }
            else if (inParty)
            {
                chip.Content = $"{emoji} {shortLabel} ●";
            }
            else
            {
                chip.Content = $"{emoji} {shortLabel}";
            }

            chip.Background = (isLeader || inParty) ? ChipActiveBg : ChipDefaultBg;
            chip.BorderBrush = isLeader ? leaderBorder : inParty ? ChipActiveBorder : ChipDefaultBorder;
        }

        private void RefreshUiMoodAndStats()
        {
            var state = DesktopPetStore.State;
            var phase = DesktopPetStore.FocusPhase;
            var mood = !state.Enabled
                ? "Paused · Mode Hemat (OFF)"
                : state.FocusShieldEnabled
                    ? "Fokus Tenang (Shield) 🛡"
                    : phase == FocusPhase.Focusing
                        ? "Sedang Fokus · Menemani 🍅"
                        : phase == FocusPhase.Overtime
                            ? "Mode Flow · Hebat! ✨"
                            : phase == FocusPhase.Break
                                ? "Istirahat Santai ☕"
                                : _isNapping
                                    ? "Sleeping · Recharging"
                                    : state.Hunger < 30
                                        ? "Hungry · Need food"
                                        : state.Happiness >= 70
                                            ? "Happy · Ready to focus"
                                            : "Okay · Pat me!";
            MoodText.Text = $"Mood: {mood}";
        }

        private static Brush CreatePhaseAtmosphereBrush(Color top, Color bottom)
        {
            var brush = new LinearGradientBrush
            {
                StartPoint = new Point(0.5, 0.0),
                EndPoint = new Point(0.5, 1.0),
            };
            brush.GradientStops.Add(new GradientStop(top, 0.0));
            brush.GradientStops.Add(new GradientStop(bottom, 1.0));
            brush.Freeze();
            return brush;
        }

        private static SolidColorBrush Freeze(Color color)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }

        private static Brush CreateMeadowSkyBrush()
        {
            var brush = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(0, 1),
            };
            brush.GradientStops.Add(new GradientStop(Color.FromRgb(36, 41, 62), 0.0));
            brush.GradientStops.Add(new GradientStop(Color.FromRgb(58, 61, 92), 0.55));
            brush.GradientStops.Add(new GradientStop(Color.FromRgb(94, 75, 86), 1.0));
            brush.Freeze();
            return brush;
        }

        private static Brush CreateLagoonWaterBrush()
        {
            var brush = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(0, 1),
            };
            brush.GradientStops.Add(new GradientStop(Color.FromRgb(13, 37, 63), 0.0));
            brush.GradientStops.Add(new GradientStop(Color.FromRgb(19, 64, 102), 0.55));
            brush.GradientStops.Add(new GradientStop(Color.FromRgb(26, 94, 122), 1.0));
            brush.Freeze();
            return brush;
        }
    }
}
