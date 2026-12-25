using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;
using MyCodingPet.Desktop.Agents;
using MyCodingPet.Desktop.Services;
using MyCodingPet.Services;
using MyCodingPet.Visuals;
using FormsScreen = System.Windows.Forms.Screen;

namespace MyCodingPet.Desktop.Windows
{
    /// <summary>
    /// Frameless, transparent, always-on-top Windows Desktop overlay hosting the 1–4 pet party
    /// strolling along the top edge of the Windows taskbar with 60fps VSync spring animation,
    /// multi-monitor WorkArea support, desktop ball-toss mini-game, wall climbing &amp; parachute gliding,
    /// eye gaze tracking, drag-and-toss gravity physics, Auto-Ghost, click-through mode,
    /// and Focus Pet body-doubling integration.
    /// </summary>
    public partial class FloatingPetWindow : Window, IDesktopPetHost
    {
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TRANSPARENT = 0x00000020;
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int VK_MENU = 0x12;

        private const double FloorMargin = 4.0;
        private const double EdgeMargin = 12.0;
        private const double DesktopBallDiameter = 24.0;
        private const double DesktopBallGravity = 860.0;

        [StructLayout(LayoutKind.Sequential)]
        private struct NativePoint
        {
            public int X;
            public int Y;
        }

        private const int DWMWA_EXTENDED_FRAME_BOUNDS = 9;

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetWindowRect(IntPtr hWnd, out NativeRect lpRect);

        [DllImport("dwmapi.dll")]
        private static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out NativeRect pvAttribute, int cbAttribute);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetCursorPos(out NativePoint lpPoint);

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);

        private readonly Action _onOpenDashboard;
        private readonly Action _onExitApp;
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private readonly Random _rng = new Random();
        private readonly PetParticleSystem _particles;
        private readonly List<DesktopPetAgent> _agents = new List<DesktopPetAgent>();

        private bool _isClosed;
        private bool _isRenderingHooked;
        private bool _tempAltClickThrough;
        private TimeSpan _lastRenderingTime = TimeSpan.MinValue;
        private double _lastFrameSec;
        private double _throttleAccumulator;
        private int _appliedSize = -1;

        // Cached raw Win32 cursor coordinates & DPI transform so PresentationSource/PointFromScreen is skipped
        private bool _hasCachedDpiTransform;
        private Matrix _cachedTransformFromDevice = Matrix.Identity;
        private bool _hasRawCursor;
        private int _lastRawCursorX;
        private int _lastRawCursorY;
        private double _lastMouseX = -1000.0;
        private double _lastMouseY = -1000.0;
        private double _lastMouseMoveSec = -20.0;
        private bool _hasCursorPosition;
        private double _nextGreetAtSec = 8.0;

        // Desktop taskbar ball-toss mini-game state
        private bool _ballActive;
        private double _ballX;
        private double _ballY;
        private double _ballVx;
        private double _ballVy;
        private double _ballAngle;
        private double _ballAge;

        // Desktop foreground window perching & parkour state (full party supported)
        private double _nextWindowCheckSec;
        private bool _hasWindowPerch;
        private double _windowPerchTopY;
        private double _windowPerchLeftX;
        private double _windowPerchRightX;
        private DesktopRectDip _windowPerchRect;
        private IntPtr _ownHwnd;

        public bool IsClickThrough { get; private set; }
        public int TargetMonitorIndex { get; private set; }

        public event EventHandler? TargetMonitorChanged;

        public string CurrentMonitorLabel
        {
            get
            {
                var count = GetMonitorCount();
                var clamped = count > 0 ? Math.Max(0, Math.Min(TargetMonitorIndex, count - 1)) : 0;
                return count > 1 ? $"Monitor {clamped + 1}/{count}" : "Monitor 1";
            }
        }

        public FloatingPetWindow(Action onOpenDashboard, Action onExitApp)
        {
            _onOpenDashboard = onOpenDashboard ?? throw new ArgumentNullException(nameof(onOpenDashboard));
            _onExitApp = onExitApp ?? throw new ArgumentNullException(nameof(onExitApp));

            InitializeComponent();

            _particles = new PetParticleSystem(ParticleCanvas);
            TargetMonitorIndex = Math.Max(0, DesktopPetStore.State.DesktopTargetMonitor);

            SyncWorkAreaBounds();
            SyncAgents();

            DesktopPetStore.Changed += OnStoreChanged;
            DesktopPetStore.MilestoneAnnounced += OnMilestoneAnnounced;
            DesktopPetStore.FocusStateChanged += OnFocusStateChanged;
            DesktopAwarenessService.MusicTrackChanged += OnMusicTrackChanged;
            DesktopAwarenessService.FlowComboReached += OnFlowComboReached;
            DesktopGitWatcherService.GitActivityDetected += OnGitActivityDetected;
            DesktopWeatherService.WeatherUpdated += OnWeatherUpdated;
            SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
            IsVisibleChanged += OnWindowIsVisibleChanged;

            _lastFrameSec = _clock.Elapsed.TotalSeconds;
            UpdateOverlayActiveState();
        }

        public void SetClickThrough(bool enabled)
        {
            var changed = IsClickThrough != enabled;
            IsClickThrough = enabled;
            _tempAltClickThrough = false;
            ApplyWindowExtendedStyles(effectiveClickThrough: IsClickThrough);

            if (changed && _agents.Count > 0 && IsVisible && DesktopPetStore.State.Enabled)
            {
                _agents[0].ShowBubble(enabled
                    ? "🖱 Click-Through: ON (ubah di Tray)"
                    : "🖱 Click-Through: OFF ✨");
            }
        }

        public void SetTargetMonitor(int index)
        {
            if (_isClosed) return;

            var screens = FormsScreen.AllScreens;
            if (screens == null || screens.Length == 0)
            {
                TargetMonitorIndex = 0;
                SyncWorkAreaBounds();
                ClampAgentsAndBallToBounds();
                return;
            }

            var clamped = ((index % screens.Length) + screens.Length) % screens.Length;
            var changed = TargetMonitorIndex != clamped;
            TargetMonitorIndex = clamped;
            if (DesktopPetStore.State.DesktopTargetMonitor != clamped)
            {
                DesktopPetStore.Mutate(s => s.DesktopTargetMonitor = clamped);
            }

            SyncWorkAreaBounds();
            ClampAgentsAndBallToBounds();
            _hasRawCursor = false;

            TargetMonitorChanged?.Invoke(this, EventArgs.Empty);

            if (changed && _agents.Count > 0 && IsVisible && DesktopPetStore.State.Enabled)
            {
                _agents[0].ShowBubble($"🖥 Pindah ke {CurrentMonitorLabel}!");
            }
        }

        public void CycleTargetMonitor()
        {
            var count = GetMonitorCount();
            if (count <= 1)
            {
                SetTargetMonitor(0);
                return;
            }

            SetTargetMonitor((TargetMonitorIndex + 1) % count);
        }

        public void LaunchDesktopBall(double? startX = null)
        {
            if (_isClosed || !IsVisible || !DesktopPetStore.State.Enabled)
            {
                return;
            }

            var width = OverlayWidth;
            var floorY = FloorY;
            var minBallX = EdgeMargin + 16.0;
            var maxBallX = Math.Max(minBallX + 20.0, width - EdgeMargin - DesktopBallDiameter - 16.0);

            var launchX = startX.HasValue
                ? PetMotionMath.Clamp(startX.Value, minBallX, maxBallX)
                : minBallX + (maxBallX - minBallX) * (0.22 + _rng.NextDouble() * 0.56);

            var launchY = Math.Max(
                EdgeMargin + 24.0,
                floorY - Math.Min(320.0, Math.Max(140.0, OverlayHeight * 0.36)));

            // Bias horizontal toss velocity away from screen edges so the ball arcs toward center
            var towardCenter = launchX < width * 0.30
                ? 1.0
                : launchX > width * 0.70
                    ? -1.0
                    : (_rng.Next(2) == 0 ? 1.0 : -1.0);

            _ballX = launchX;
            _ballY = launchY;
            _ballVx = towardCenter * (190.0 + _rng.NextDouble() * 160.0);
            _ballVy = -(170.0 + _rng.NextDouble() * 110.0);
            _ballAngle = 0.0;
            _ballAge = 0.0;
            _ballActive = true;

            DesktopBallPos.X = _ballX;
            DesktopBallPos.Y = _ballY;
            DesktopBallRotate.Angle = 0.0;
            DesktopToyBall.Visibility = Visibility.Visible;

            if (!DesktopPetStore.State.FocusShieldEnabled)
            {
                _particles.EmitSparkles(_ballX + DesktopBallDiameter * 0.5, _ballY + DesktopBallDiameter * 0.5, 4);
            }

            for (var i = 0; i < _agents.Count; i++)
            {
                _agents[i].WakeForBall();
            }
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            _ownHwnd = new WindowInteropHelper(this).Handle;
            ApplyWindowExtendedStyles(effectiveClickThrough: IsClickThrough || _tempAltClickThrough);
            SyncWorkAreaBounds();
            ClampAgentsAndBallToBounds();
        }

        protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
        {
            base.OnDpiChanged(oldDpi, newDpi);
            if (_isClosed) return;
            _hasRawCursor = false;
            _hasCachedDpiTransform = false;
            SyncWorkAreaBounds();
            ClampAgentsAndBallToBounds();
        }

        private bool TryGetTransformFromDevice(out Matrix transform)
        {
            if (_hasCachedDpiTransform)
            {
                transform = _cachedTransformFromDevice;
                return true;
            }

            if (PresentationSource.FromVisual(this)?.CompositionTarget is { } compositionTarget)
            {
                _cachedTransformFromDevice = compositionTarget.TransformFromDevice;
                _hasCachedDpiTransform = true;
                transform = _cachedTransformFromDevice;
                return true;
            }

            transform = Matrix.Identity;
            return false;
        }

        protected override void OnClosed(EventArgs e)
        {
            _isClosed = true;
            UnhookRendering();

            DesktopPetStore.Changed -= OnStoreChanged;
            DesktopWeatherService.WeatherUpdated -= OnWeatherUpdated;
            DesktopPetStore.MilestoneAnnounced -= OnMilestoneAnnounced;
            DesktopPetStore.FocusStateChanged -= OnFocusStateChanged;
            DesktopAwarenessService.MusicTrackChanged -= OnMusicTrackChanged;
            DesktopAwarenessService.FlowComboReached -= OnFlowComboReached;
            DesktopGitWatcherService.GitActivityDetected -= OnGitActivityDetected;
            SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
            IsVisibleChanged -= OnWindowIsVisibleChanged;

            ClearDesktopBall();
            ClearToyboxItems();

            for (var i = 0; i < _agents.Count; i++)
            {
                _agents[i].Dispose();
            }
            _agents.Clear();
            _particles.Clear();

            base.OnClosed(e);
        }

        private static int GetMonitorCount()
        {
            var screens = FormsScreen.AllScreens;
            return screens?.Length ?? 0;
        }

        private static int FindPrimaryMonitorIndex(FormsScreen[] screens)
        {
            for (var i = 0; i < screens.Length; i++)
            {
                if (screens[i].Primary)
                {
                    return i;
                }
            }
            return 0;
        }

        private void ApplyWindowExtendedStyles(bool effectiveClickThrough)
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd == IntPtr.Zero) return;

            var exStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
            exStyle |= WS_EX_TOOLWINDOW;
            if (effectiveClickThrough)
            {
                exStyle |= WS_EX_TRANSPARENT;
            }
            else
            {
                exStyle &= ~WS_EX_TRANSPARENT;
            }

            SetWindowLong(hwnd, GWL_EXSTYLE, exStyle);
        }

        private void SyncWorkAreaBounds()
        {
            var screens = FormsScreen.AllScreens;
            if (screens == null || screens.Length == 0)
            {
                var fallback = SystemParameters.WorkArea;
                if (fallback.Width > 0 && fallback.Height > 0)
                {
                    Left = fallback.Left;
                    Top = fallback.Top;
                    Width = fallback.Width;
                    Height = fallback.Height;
                }
                return;
            }

            if (TargetMonitorIndex < 0 || TargetMonitorIndex >= screens.Length)
            {
                TargetMonitorIndex = FindPrimaryMonitorIndex(screens);
            }

            var targetScreen = screens[TargetMonitorIndex];
            var area = targetScreen.WorkingArea;

            if (PresentationSource.FromVisual(this)?.CompositionTarget is { } compositionTarget)
            {
                var transform = compositionTarget.TransformFromDevice;
                _cachedTransformFromDevice = transform;
                _hasCachedDpiTransform = true;
                var topLeft = transform.Transform(new Point(area.Left, area.Top));
                var bottomRight = transform.Transform(new Point(area.Right, area.Bottom));
                var dipWidth = Math.Max(200.0, bottomRight.X - topLeft.X);
                var dipHeight = Math.Max(120.0, bottomRight.Y - topLeft.Y);

                Left = topLeft.X;
                Top = topLeft.Y;
                Width = dipWidth;
                Height = dipHeight;
                return;
            }

            if (targetScreen.Primary)
            {
                var workArea = SystemParameters.WorkArea;
                if (workArea.Width > 0 && workArea.Height > 0)
                {
                    Left = workArea.Left;
                    Top = workArea.Top;
                    Width = workArea.Width;
                    Height = workArea.Height;
                    return;
                }
            }

            var dpi = VisualTreeHelper.GetDpi(this);
            var scaleX = dpi.DpiScaleX > 0 ? dpi.DpiScaleX : 1.0;
            var scaleY = dpi.DpiScaleY > 0 ? dpi.DpiScaleY : 1.0;
            Left = area.Left / scaleX;
            Top = area.Top / scaleY;
            Width = Math.Max(200.0, area.Width / scaleX);
            Height = Math.Max(120.0, area.Height / scaleY);
        }

        private void ClampAgentsAndBallToBounds()
        {
            var w = OverlayWidth;
            var floorY = FloorY;
            for (var i = 0; i < _agents.Count; i++)
            {
                _agents[i].OnBoundsChanged(w, floorY);
            }

            if (_ballActive)
            {
                var maxBallX = Math.Max(EdgeMargin, w - DesktopBallDiameter - EdgeMargin);
                var ballFloorY = Math.Max(EdgeMargin, floorY - DesktopBallDiameter);
                _ballX = PetMotionMath.Clamp(_ballX, EdgeMargin, maxBallX);
                _ballY = PetMotionMath.Clamp(_ballY, EdgeMargin, ballFloorY);
                DesktopBallPos.X = _ballX;
                DesktopBallPos.Y = _ballY;
            }
        }

        private void ClearDesktopBall()
        {
            _ballActive = false;
            DesktopToyBall.Visibility = Visibility.Collapsed;
        }

        public double OverlayWidth => ActualWidth > 0 ? ActualWidth : Math.Max(320.0, Width);
        public double OverlayHeight => ActualHeight > 0 ? ActualHeight : Math.Max(200.0, Height);
        public double FloorY => Math.Max(60.0, OverlayHeight - FloorMargin);
        public double EdgeMarginPx => EdgeMargin;

        public void OpenDashboard() => _onOpenDashboard();
        public void ExitApp() => _onExitApp();

        public void TriggerWallClimb(int? preferredWallSide = null)
        {
            if (_isClosed || !IsVisible || !DesktopPetStore.State.Enabled || _agents.Count == 0)
            {
                return;
            }

            _agents[0].TriggerWallClimbNow(preferredWallSide);
        }

        private void OnDisplaySettingsChanged(object? sender, EventArgs e)
        {
            if (_isClosed) return;

            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (_isClosed) return;

                var screens = FormsScreen.AllScreens;
                if (screens != null && screens.Length > 0 && TargetMonitorIndex >= screens.Length)
                {
                    TargetMonitorIndex = FindPrimaryMonitorIndex(screens);
                    TargetMonitorChanged?.Invoke(this, EventArgs.Empty);
                }

                _hasRawCursor = false;
                _hasCachedDpiTransform = false;
                SyncWorkAreaBounds();
                ClampAgentsAndBallToBounds();
            }));
        }

        private void OnWindowIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (IsVisible && !_isClosed)
            {
                _hasRawCursor = false;
                SyncWorkAreaBounds();
                ClampAgentsAndBallToBounds();
            }
            UpdateOverlayActiveState();
        }

        private void OnStoreChanged(object? sender, EventArgs e)
        {
            if (_isClosed) return;

            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action(() => OnStoreChanged(sender, e)));
                return;
            }

            InvalidateWeatherSnapshotCache();
            if (IsClickThrough != DesktopPetStore.State.DesktopClickThrough)
            {
                SetClickThrough(DesktopPetStore.State.DesktopClickThrough);
            }

            SyncAgents();
            for (var i = 0; i < _agents.Count; i++)
            {
                _agents[i].OnStoreStateUpdated();
            }
            UpdateOverlayActiveState();
        }

        private void OnMilestoneAnnounced(object? sender, string message)
        {
            if (_isClosed || !IsVisible || !DesktopPetStore.State.Enabled || DesktopPetStore.State.FocusShieldEnabled)
            {
                return;
            }

            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action(() => OnMilestoneAnnounced(sender, message)));
                return;
            }

            if (_agents.Count > 0)
            {
                _agents[0].CelebrateMilestone(message);
            }
        }

        private void OnFocusStateChanged(object? sender, DesktopFocusEventArgs e)
        {
            if (_isClosed) return;

            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action(() => OnFocusStateChanged(sender, e)));
                return;
            }

            for (var i = 0; i < _agents.Count; i++)
            {
                _agents[i].OnFocusStateUpdated(e);
            }
        }

        private void OnMusicTrackChanged(object? sender, NowPlayingInfo info)
        {
            if (_isClosed || !IsVisible || !DesktopPetStore.State.Enabled) return;
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action(() => OnMusicTrackChanged(sender, info)));
                return;
            }

            for (var i = 0; i < _agents.Count; i++)
            {
                _agents[i].OnMusicTrackChanged(info);
            }
        }

        private void OnFlowComboReached(object? sender, int flowLevel)
        {
            if (_isClosed || !IsVisible || !DesktopPetStore.State.Enabled) return;
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action(() => OnFlowComboReached(sender, flowLevel)));
                return;
            }

            var leveled = DesktopPetStore.RecordFlowCombo(out var rewarded);
            for (var i = 0; i < _agents.Count; i++)
            {
                _agents[i].OnFlowComboReached(flowLevel, leveled, rewarded);
            }
        }

        private void OnGitActivityDetected(object? sender, DesktopGitActivityEventArgs e)
        {
            if (_isClosed || !IsVisible || !DesktopPetStore.State.Enabled) return;
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action(() => OnGitActivityDetected(sender, e)));
                return;
            }

            for (var i = 0; i < _agents.Count; i++)
            {
                _agents[i].OnDesktopGitActivity(e);
            }
        }

        private void UpdateOverlayActiveState()
        {
            if (_isClosed)
            {
                UnhookRendering();
                return;
            }

            var enabled = DesktopPetStore.State.Enabled;
            OverlayCanvas.Visibility = enabled ? Visibility.Visible : Visibility.Collapsed;
            ParticleCanvas.Visibility = enabled ? Visibility.Visible : Visibility.Collapsed;

            for (var i = 0; i < _agents.Count; i++)
            {
                _agents[i].SetVisible(enabled);
            }

            if (!enabled || !IsVisible)
            {
                ClearDesktopBall();
                ClearToyboxItems();
                ClearV41ToyboxVisuals();
                _particles.Clear();
                if (_tempAltClickThrough)
                {
                    _tempAltClickThrough = false;
                    ApplyWindowExtendedStyles(effectiveClickThrough: IsClickThrough);
                }
                UnhookRendering();
                return;
            }

            SyncTrampolineLayout(OverlayWidth, FloorY);
            HookRendering();
        }

        private void HookRendering()
        {
            if (_isRenderingHooked || _isClosed) return;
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

        private void SyncAgents()
        {
            var desiredSpecies = DesktopPetStore.State.GetActiveParty();
            var desiredSize = DesktopPetStore.State.EditorSize;

            var needsRebuild = _agents.Count != desiredSpecies.Count || _appliedSize != desiredSize;
            if (!needsRebuild)
            {
                for (var i = 0; i < desiredSpecies.Count; i++)
                {
                    if (_agents[i].Species != desiredSpecies[i] || _agents[i].IsLeader != (i == 0))
                    {
                        needsRebuild = true;
                        break;
                    }
                }
            }

            if (!needsRebuild)
            {
                return;
            }

            var forceRebuildAll = _appliedSize != desiredSize;
            _appliedSize = desiredSize;

            var oldAgents = new List<DesktopPetAgent>(_agents);
            _agents.Clear();

            var usedOld = new bool[oldAgents.Count];
            var sizeEnum = (EditorPetSize)desiredSize;
            var width = OverlayWidth;
            var floorY = FloorY;
            var count = Math.Max(1, desiredSpecies.Count);

            for (var i = 0; i < desiredSpecies.Count; i++)
            {
                var sp = desiredSpecies[i];
                var isLeader = i == 0;
                DesktopPetAgent? reused = null;

                if (!forceRebuildAll && i < oldAgents.Count && !usedOld[i] &&
                    oldAgents[i].Species == sp && oldAgents[i].IsLeader == isLeader)
                {
                    reused = oldAgents[i];
                    usedOld[i] = true;
                }

                if (reused != null)
                {
                    _agents.Add(reused);
                }
                else
                {
                    var size = isLeader
                        ? GetDesktopLeaderSizePx(sizeEnum)
                        : GetDesktopCompanionSizePx(sizeEnum);

                    // Spread initial spawns cleanly across the taskbar area (wider for 4–6 pets)
                    var startRatio = count >= 5 ? 0.14 : count == 4 ? 0.30 : 0.52;
                    var spanStart = Math.Max(EdgeMargin, width * startRatio);
                    var spanEnd = Math.Max(spanStart + 40.0, width - size - EdgeMargin - 24.0);
                    var slotRatio = count == 1 ? 0.65 : i / (double)(count - 1);
                    var jitter = (_rng.NextDouble() - 0.5) * 32.0;
                    var spawnX = PetMotionMath.Clamp(
                        spanStart + (spanEnd - spanStart) * slotRatio + jitter,
                        EdgeMargin,
                        Math.Max(EdgeMargin, width - size - EdgeMargin));

                    var agent = new DesktopPetAgent(
                        this,
                        OverlayCanvas,
                        _particles,
                        _clock,
                        sp,
                        size,
                        isLeader,
                        spawnX,
                        floorY,
                        _rng);
                    _agents.Add(agent);
                }
            }

            for (var i = 0; i < oldAgents.Count; i++)
            {
                if (!usedOld[i])
                {
                    oldAgents[i].Dispose();
                }
            }

            // Keep particle layer above sprites so hearts/confetti never render behind pets
            Panel.SetZIndex(ParticleCanvas, 200);
        }

        private static double GetDesktopLeaderSizePx(EditorPetSize size) => size switch
        {
            EditorPetSize.Small => 56.0,
            EditorPetSize.Large => 92.0,
            _ => 72.0,
        };

        private static double GetDesktopCompanionSizePx(EditorPetSize size) => size switch
        {
            EditorPetSize.Small => 46.0,
            EditorPetSize.Large => 76.0,
            _ => 60.0,
        };

        private double GetTargetThrottleSeconds()
        {
            var allSleeping = !_ballActive && !_laserActive && !_snackActive && !_critterActive && _soapBubbles.Count == 0 && !_congaActive && _agents.Count > 0;
            for (var i = 0; i < _agents.Count && allSleeping; i++)
            {
                if (!_agents[i].IsSleeping)
                {
                    allSleeping = false;
                }
            }

            var state = DesktopPetStore.State;
            var onBattery = state.DesktopAutoBatterySaver && DesktopAwarenessService.IsRunningOnBattery;
            var isQuietOrCalm = state.FocusShieldEnabled || DesktopPetStore.IsQuietFocus;

            return DesktopWeatherLogic.ComputeAdaptiveFrameIntervalSeconds(
                allSleeping: allSleeping,
                hasActiveParticles: _particles.HasActiveParticles,
                reducedMotion: !SystemParameters.ClientAreaAnimation,
                lowPowerMode: state.LowPowerMode,
                isQuietOrCalm: isQuietOrCalm,
                onBattery: onBattery);
        }

        private void UpdateGlobalCursorPosition(double now)
        {
            if (!GetCursorPos(out var pt)) return;

            // Zero-overhead early exit when cursor hasn't moved in physical screen pixels
            if (_hasRawCursor && pt.X == _lastRawCursorX && pt.Y == _lastRawCursorY)
            {
                return;
            }

            if (!TryGetTransformFromDevice(out var transform)) return;

            _lastRawCursorX = pt.X;
            _lastRawCursorY = pt.Y;
            _hasRawCursor = true;

            var dip = transform.Transform(new Point(pt.X, pt.Y));
            var localX = dip.X - Left;
            var localY = dip.Y - Top;
            var dx = localX - _lastMouseX;
            var dy = localY - _lastMouseY;
            if (!_hasCursorPosition || (dx * dx + dy * dy) > 4.0)
            {
                _lastMouseX = localX;
                _lastMouseY = localY;
                _lastMouseMoveSec = now;
                _hasCursorPosition = true;
            }
        }

        private static bool IsAltKeyPressed()
        {
            return (GetAsyncKeyState(VK_MENU) & 0x8000) != 0
                || (Keyboard.Modifiers & ModifierKeys.Alt) == ModifierKeys.Alt;
        }

        private void StepDesktopBall(double dt, double overlayWidth, double floorY)
        {
            if (!_ballActive) return;

            _ballAge += dt;
            if (_ballAge > 18.0)
            {
                ClearDesktopBall();
                return;
            }

            _ballVy += DesktopBallGravity * dt;
            _ballX += _ballVx * dt;
            _ballY += _ballVy * dt;
            _ballAngle += _ballVx * dt * 1.15;

            var minBallX = EdgeMargin;
            var maxBallX = Math.Max(minBallX + 10.0, overlayWidth - DesktopBallDiameter - EdgeMargin);
            if (_ballX <= minBallX)
            {
                _ballX = minBallX;
                _ballVx = Math.Abs(_ballVx) * 0.76;
            }
            else if (_ballX >= maxBallX)
            {
                _ballX = maxBallX;
                _ballVx = -Math.Abs(_ballVx) * 0.76;
            }

            if (_ballY < EdgeMargin)
            {
                _ballY = EdgeMargin;
                _ballVy = Math.Abs(_ballVy) * 0.50;
            }

            var ballFloorY = Math.Max(EdgeMargin, floorY - DesktopBallDiameter);
            if (_ballY >= ballFloorY)
            {
                _ballY = ballFloorY;
                if (Math.Abs(_ballVy) > 70.0)
                {
                    _ballVy = -_ballVy * 0.62;
                    if (!DesktopPetStore.State.LowPowerMode && !DesktopPetStore.State.FocusShieldEnabled)
                    {
                        _particles.EmitDust(_ballX + DesktopBallDiameter * 0.5, floorY - 3.0, 2);
                    }
                }
                else
                {
                    _ballVy = 0.0;
                }
                _ballVx *= Math.Pow(0.68, dt * 10.0);
            }

            DesktopBallPos.X = _ballX;
            DesktopBallPos.Y = _ballY;
            DesktopBallRotate.Angle = _ballAngle;
        }

        private void UpdateWindowPerchTarget(double now, double overlayWidth, double floorY)
        {
            if (now < _nextWindowCheckSec) return;
            _nextWindowCheckSec = now + 0.45;

            if (!DesktopPetStore.State.DesktopWindowPerchEnabled || DesktopPetStore.State.FocusShieldEnabled || _ballActive)
            {
                _hasWindowPerch = false;
                return;
            }

            try
            {
                var fg = GetForegroundWindow();
                if (fg == IntPtr.Zero || fg == _ownHwnd || !IsWindowVisible(fg) || IsIconic(fg))
                {
                    _hasWindowPerch = false;
                    return;
                }

                NativeRect rect;
                var dwmOk = DwmGetWindowAttribute(fg, DWMWA_EXTENDED_FRAME_BOUNDS, out rect, Marshal.SizeOf(typeof(NativeRect))) == 0;
                if (!dwmOk && !GetWindowRect(fg, out rect))
                {
                    _hasWindowPerch = false;
                    return;
                }

                if (!TryGetTransformFromDevice(out var t))
                {
                    _hasWindowPerch = false;
                    return;
                }

                var tl = t.Transform(new Point(rect.Left, rect.Top));
                var br = t.Transform(new Point(rect.Right, rect.Bottom));

                var relLeft = tl.X - Left;
                var relRight = br.X - Left;
                var relTop = tl.Y - Top;
                var relBottom = br.Y - Top;
                var winWidth = relRight - relLeft;

                // Ignore tiny windows, maximized windows touching the top edge, or off-monitor windows
                if (winWidth < 180.0 || relTop < 68.0 || relTop > floorY - 80.0 || relRight < 80.0 || relLeft > overlayWidth - 80.0)
                {
                    _hasWindowPerch = false;
                    return;
                }

                _windowPerchTopY = relTop;
                _windowPerchLeftX = Math.Max(EdgeMargin, relLeft + 18.0);
                _windowPerchRightX = Math.Min(overlayWidth - EdgeMargin, relRight - 18.0);
                _windowPerchRect = new DesktopRectDip(relLeft, relTop, relRight, Math.Min(floorY, relBottom));
                _hasWindowPerch = (_windowPerchRightX - _windowPerchLeftX) >= 90.0;
            }
            catch
            {
                _hasWindowPerch = false;
            }
        }

        private void CheckDesktopBallCatch(double floorY)
        {
            if (!_ballActive || _ballAge < 0.35) return;

            var ballCenterX = _ballX + DesktopBallDiameter * 0.5;
            var ballBottomY = _ballY + DesktopBallDiameter;

            for (var i = 0; i < _agents.Count; i++)
            {
                var agent = _agents[i];
                if (!agent.CanCatchBall) continue;

                var catchDist = agent.Size * 0.45 + 14.0;
                if (Math.Abs(agent.CenterX - ballCenterX) < catchDist &&
                    ballBottomY >= floorY - agent.Size * 0.85)
                {
                    ClearDesktopBall();
                    var leveled = DesktopPetStore.RecordBallCatch();
                    agent.OnBallCaught(leveled);

                    for (var j = 0; j < _agents.Count; j++)
                    {
                        if (j != i)
                        {
                            _agents[j].OnCompanionBallCheer();
                        }
                    }
                    return;
                }
            }
        }

        private void OnCompositionRendering(object? sender, EventArgs e)
        {
            if (_isClosed || !IsVisible || !DesktopPetStore.State.Enabled)
            {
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

            UpdateGlobalCursorPosition(now);

            var anyDragging = false;
            for (var i = 0; i < _agents.Count; i++)
            {
                if (_agents[i].IsDragging)
                {
                    anyDragging = true;
                    break;
                }
            }

            var altHeld = !anyDragging && IsAltKeyPressed();
            if (!IsClickThrough && altHeld != _tempAltClickThrough)
            {
                _tempAltClickThrough = altHeld;
                ApplyWindowExtendedStyles(effectiveClickThrough: _tempAltClickThrough);
            }

            var overlayWidth = OverlayWidth;
            var floorY = FloorY;
            var reducedMotion = !SystemParameters.ClientAreaAnimation;

            UpdateWindowPerchTarget(now, overlayWidth, floorY);
            StepDesktopBall(dt, overlayWidth, floorY);
            StepToyboxAndEvents(now, dt, overlayWidth, floorY, reducedMotion);
            StepV41ToyboxAndAssistants(now, dt, overlayWidth, floorY);
            _particles.Update(dt);

            var hasMouseGaze = _hasCursorPosition && (now - _lastMouseMoveSec) < 4.0;
            var ballCenterX = _ballX + DesktopBallDiameter * 0.5;
            var ballCenterY = _ballY + DesktopBallDiameter * 0.5;
            var snackCenterX = _snackX + DesktopSnackDiameter * 0.5;
            var snackCenterY = _snackY + DesktopSnackDiameter * 0.5;

            var aware = DesktopAwarenessService.Current;
            StepDesktopWeather(now, overlayWidth, floorY, reducedMotion, out var weatherVisual, out var windDrift);

            for (var i = 0; i < _agents.Count; i++)
            {
                var agent = _agents[i];
                var agentFloorY = floorY;

                // Full party (leader + companions) can perch on the active foreground window titlebar!
                if (!_ballActive &&
                    !_laserActive &&
                    !_snackActive &&
                    _hasWindowPerch &&
                    DesktopPetStore.State.DesktopWindowPerchEnabled &&
                    !DesktopPetStore.State.FocusShieldEnabled &&
                    agent.CenterX >= _windowPerchLeftX &&
                    agent.CenterX <= _windowPerchRightX &&
                    (!agent.IsClimbingOrGliding || (agent.Top + agent.Size) <= _windowPerchTopY + 14.0))
                {
                    agentFloorY = _windowPerchTopY;
                }

                var frameCtx = new DesktopFrameContext(
                    now: now,
                    dt: dt,
                    overlayWidth: overlayWidth,
                    floorY: agentFloorY,
                    taskbarFloorY: floorY,
                    hasWindowPerch: _hasWindowPerch,
                    windowRect: _windowPerchRect,
                    hasCursorPos: _hasCursorPosition,
                    hasMouseGaze: hasMouseGaze,
                    mouseX: _lastMouseX,
                    mouseY: _lastMouseY,
                    altHeld: altHeld,
                    clickThroughEnabled: IsClickThrough,
                    reducedMotion: reducedMotion,
                    ballActive: _ballActive,
                    ballCenterX: ballCenterX,
                    ballCenterY: ballCenterY,
                    laserActive: _laserActive,
                    laserX: _laserX,
                    laserY: _laserY,
                    snackActive: _snackActive,
                    snackKind: _snackKind,
                    snackCenterX: snackCenterX,
                    snackCenterY: snackCenterY,
                    critterActive: _critterActive,
                    critterX: _critterX + 9.0,
                    critterY: _critterY + 9.0,
                    isMusicPlaying: aware.IsMusicPlaying,
                    typingIntensity: aware.TypingIntensity,
                    flowLevel: aware.FlowLevel,
                    appCategory: aware.AppCategory,
                    weatherVisual: weatherVisual,
                    windDriftPxPerSec: windDrift);

                agent.Step(in frameCtx);
            }

            if (_ballActive)
            {
                CheckDesktopBallCatch(floorY);
            }

            if (_snackActive)
            {
                CheckDesktopSnackCatch();
            }

            // Friendly social interaction when two desktop pets meet
            if (!_ballActive &&
                !_laserActive &&
                !_snackActive &&
                _agents.Count > 1 &&
                !DesktopPetStore.IsQuietFocus &&
                !DesktopPetStore.State.FocusShieldEnabled &&
                !reducedMotion &&
                now >= _nextGreetAtSec)
            {
                CheckSocialGreet(now);
            }
        }

        private void CheckSocialGreet(double now)
        {
            var hour = DateTime.Now.Hour;
            var isLateNight = hour >= 22 || hour < 5;

            for (var i = 0; i < _agents.Count; i++)
            {
                var a = _agents[i];
                if (!a.IsSocialReady) continue;

                for (var j = i + 1; j < _agents.Count; j++)
                {
                    var b = _agents[j];
                    if (!b.IsSocialReady) continue;

                    var meetDistance = (a.Size + b.Size) * 0.42;
                    if (Math.Abs(a.CenterX - b.CenterX) < meetDistance)
                    {
                        var midX = (a.CenterX + b.CenterX) * 0.5;
                        var topY = Math.Min(a.Top, b.Top);

                        if (isLateNight && _rng.NextDouble() < 0.35)
                        {
                            a.SocialContagiousYawn(isInitiator: true);
                            b.SocialContagiousYawn(isInitiator: false);
                            _particles.EmitSleepZ(midX, topY);
                            _nextGreetAtSec = now + 14.0;
                            return;
                        }

                        var roll = _rng.Next(0, 3);

                        if (roll == 0)
                        {
                            a.Greet();
                            b.Greet();
                            _particles.EmitHearts(midX, topY, 3);
                        }
                        else if (roll == 1)
                        {
                            a.SocialHighFive(0.0);
                            b.SocialHighFive(0.08);
                            _particles.EmitSparkles(midX, topY, 4);
                        }
                        else
                        {
                            var dirA = a.CenterX <= b.CenterX ? -1.0 : 1.0;
                            a.StartTagChase(dirA);
                            b.ReactTagged(-dirA);
                            _particles.EmitDust(midX, topY + Math.Min(a.Size, b.Size) - 6.0, 3);
                        }

                        _nextGreetAtSec = now + 11.0;
                        return;
                    }
                }
            }
        }

    }
}
