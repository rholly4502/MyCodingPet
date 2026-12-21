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
using MyCodingPet.Desktop.Services;
using MyCodingPet.Services;
using MyCodingPet.Visuals;
using FormsScreen = System.Windows.Forms.Screen;

namespace MyCodingPet.Desktop.Windows
{
    /// <summary>
    /// Frameless, transparent, always-on-top Windows Desktop overlay hosting the 1–4 pet party
    /// strolling along the top edge of the Windows taskbar with 60fps VSync spring animation,
    /// multi-monitor WorkArea support, desktop ball-toss mini-game, eye gaze tracking,
    /// drag-and-toss gravity physics with particle trails, Auto-Ghost, click-through mode,
    /// and Focus Pet body-doubling integration.
    /// </summary>
    public partial class FloatingPetWindow : Window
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

        // Cached raw Win32 cursor coordinates so PointFromScreen is skipped when stationary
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

        // Desktop foreground window perching state (leader only)
        private double _nextWindowCheckSec;
        private bool _hasWindowPerch;
        private double _windowPerchTopY;
        private double _windowPerchLeftX;
        private double _windowPerchRightX;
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
            SyncWorkAreaBounds();
            ClampAgentsAndBallToBounds();
        }

        protected override void OnClosed(EventArgs e)
        {
            _isClosed = true;
            UnhookRendering();

            DesktopPetStore.Changed -= OnStoreChanged;
            DesktopPetStore.MilestoneAnnounced -= OnMilestoneAnnounced;
            DesktopPetStore.FocusStateChanged -= OnFocusStateChanged;
            SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
            IsVisibleChanged -= OnWindowIsVisibleChanged;

            ClearDesktopBall();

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

        private double OverlayWidth => ActualWidth > 0 ? ActualWidth : Math.Max(320.0, Width);
        private double OverlayHeight => ActualHeight > 0 ? ActualHeight : Math.Max(200.0, Height);
        private double FloorY => Math.Max(60.0, OverlayHeight - FloorMargin);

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
                _particles.Clear();
                if (_tempAltClickThrough)
                {
                    _tempAltClickThrough = false;
                    ApplyWindowExtendedStyles(effectiveClickThrough: IsClickThrough);
                }
                UnhookRendering();
                return;
            }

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

                    // Spread initial spawns cleanly along the lower-right / lower-center taskbar area
                    var spanStart = Math.Max(EdgeMargin, width * 0.52);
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
            var allSleeping = !_ballActive && _agents.Count > 0;
            for (var i = 0; i < _agents.Count && allSleeping; i++)
            {
                if (!_agents[i].IsSleeping)
                {
                    allSleeping = false;
                }
            }

            if (allSleeping && !_particles.HasActiveParticles)
            {
                return 0.16;
            }

            if (!SystemParameters.ClientAreaAnimation)
            {
                return 0.06;
            }

            if (DesktopPetStore.State.LowPowerMode)
            {
                return 0.04;
            }

            return 0.0;
        }

        private void UpdateGlobalCursorPosition(double now)
        {
            if (!GetCursorPos(out var pt)) return;

            // Zero-overhead early exit when cursor hasn't moved in physical screen pixels
            if (_hasRawCursor && pt.X == _lastRawCursorX && pt.Y == _lastRawCursorY)
            {
                return;
            }

            if (PresentationSource.FromVisual(this) == null) return;

            _lastRawCursorX = pt.X;
            _lastRawCursorY = pt.Y;
            _hasRawCursor = true;

            try
            {
                var local = PointFromScreen(new Point(pt.X, pt.Y));
                var dx = local.X - _lastMouseX;
                var dy = local.Y - _lastMouseY;
                if (!_hasCursorPosition || (dx * dx + dy * dy) > 2.25)
                {
                    _lastMouseX = local.X;
                    _lastMouseY = local.Y;
                    _lastMouseMoveSec = now;
                    _hasCursorPosition = true;
                }
            }
            catch
            {
                // Visual may be detaching during monitor/display change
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

                if (PresentationSource.FromVisual(this)?.CompositionTarget is not { } ct)
                {
                    _hasWindowPerch = false;
                    return;
                }

                var t = ct.TransformFromDevice;
                var tl = t.Transform(new Point(rect.Left, rect.Top));
                var br = t.Transform(new Point(rect.Right, rect.Bottom));

                var relLeft = tl.X - Left;
                var relRight = br.X - Left;
                var relTop = tl.Y - Top;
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

            UpdateWindowPerchTarget(now, overlayWidth, floorY);
            StepDesktopBall(dt, overlayWidth, floorY);
            _particles.Update(dt);

            var hasMouseGaze = _hasCursorPosition && (now - _lastMouseMoveSec) < 4.0;
            var reducedMotion = !SystemParameters.ClientAreaAnimation;
            var ballCenterX = _ballX + DesktopBallDiameter * 0.5;
            var ballCenterY = _ballY + DesktopBallDiameter * 0.5;

            for (var i = 0; i < _agents.Count; i++)
            {
                var agent = _agents[i];
                var agentFloorY = floorY;
                if (agent.IsLeader &&
                    !_ballActive &&
                    _hasWindowPerch &&
                    DesktopPetStore.State.DesktopWindowPerchEnabled &&
                    !DesktopPetStore.State.FocusShieldEnabled &&
                    agent.CenterX >= _windowPerchLeftX &&
                    agent.CenterX <= _windowPerchRightX)
                {
                    agentFloorY = _windowPerchTopY;
                }

                agent.Step(
                    now,
                    dt,
                    overlayWidth,
                    agentFloorY,
                    _hasCursorPosition,
                    hasMouseGaze,
                    _lastMouseX,
                    _lastMouseY,
                    altHeld,
                    IsClickThrough,
                    reducedMotion,
                    _ballActive,
                    ballCenterX,
                    ballCenterY);
            }

            if (_ballActive)
            {
                CheckDesktopBallCatch(floorY);
            }

            // Friendly social interaction when two desktop pets meet on the taskbar
            if (!_ballActive &&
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

        private sealed class DesktopPetAgent
        {
            private enum Mode
            {
                Wander,
                Zoomies,
                Dancing,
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

            private const double WalkSpeedLeaderPxPerSec = 58.0;
            private const double WalkSpeedCompanionPxPerSec = 50.0;
            private const double ZoomieSpeedPxPerSec = 185.0;
            private const double BallChaseLeaderSpeedPxPerSec = 228.0;
            private const double BallChaseCompanionSpeedPxPerSec = 196.0;
            private const double GravityPxPerSec2 = 960.0;
            private const double SleepAfterIdleSec = 90.0;

            private static readonly Size InfiniteMeasureSize = new Size(double.PositiveInfinity, double.PositiveInfinity);

            private static readonly string[] TossQuips =
            {
                "Wheee! 🎢",
                "Waduh melayang! 😆",
                "Parkour desktop!! 🤸",
                "Lagi dong! ✨",
            };

            private static readonly string[] LateNightQuips =
            {
                "Sudah malam, jangan lupa minum air & istirahat ☕🌙",
                "Lembur santai ya, stretch bahu 10 detik yuk 🍵",
                "Mode malam aktif! Pelan-pelan aja kerjanya 🌙✨",
            };

            private static readonly SolidColorBrush PillFocusBorder = FreezeBrush(Color.FromRgb(250, 179, 135));
            private static readonly SolidColorBrush PillPausedBorder = FreezeBrush(Color.FromRgb(147, 153, 178));
            private static readonly SolidColorBrush PillOvertimeBorder = FreezeBrush(Color.FromRgb(203, 166, 247));
            private static readonly SolidColorBrush PillBreakBorder = FreezeBrush(Color.FromRgb(166, 227, 161));
            private static readonly SolidColorBrush PillBgBrush = FreezeBrush(Color.FromArgb(232, 30, 30, 46));
            private static readonly SolidColorBrush PillFgBrush = FreezeBrush(Color.FromRgb(245, 224, 220));
            private static readonly SolidColorBrush BubbleFgBrush = FreezeBrush(Color.FromRgb(230, 233, 239));
            private static readonly SolidColorBrush BubbleBgBrush = FreezeBrush(Color.FromArgb(238, 49, 50, 68));
            private static readonly SolidColorBrush BubbleBdBrush = FreezeBrush(Color.FromRgb(137, 180, 250));

            private static SolidColorBrush FreezeBrush(Color color)
            {
                var brush = new SolidColorBrush(color);
                brush.Freeze();
                return brush;
            }

            private readonly FloatingPetWindow _owner;
            private readonly Canvas _canvas;
            private readonly PetParticleSystem _particles;
            private readonly Stopwatch _clock;
            private readonly Random _rng;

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

            // Non-flipped leader-only Focus Pet timer pill (zero redundant Measure on 1s ticks)
            private readonly Border _focusPill;
            private readonly TextBlock _focusPillText;
            private readonly TranslateTransform _focusPillPos;
            private string _lastFocusPillText = string.Empty;
            private int _lastFocusPillLength = -1;
            private FocusPhase _lastFocusPillPhase = FocusPhase.Idle;
            private string _appliedCustomSkinId = string.Empty;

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
            private double _nextPauseAtSec;
            private double _pauseUntilSec;
            private bool _wasPaused;
            private double _nextBehaviorAtSec;
            private double _behaviorUntilSec;
            private double _nextHopAtSec;
            private double _nextNoteEmitSec;
            private double _nextDustEmitSec;
            private double _nextTossTrailSec;
            private double _nextSleepZEmitSec;
            private double _nextAmbientParticleSec;
            private double _nextLateNightQuipSec;

            // Drag & toss physics
            private bool _pointerDown;
            private bool _dragActive;
            private Point _dragStartPos;
            private double _dragGrabOffsetX;
            private double _dragGrabOffsetY;
            private double _lastDragSampleSec;
            private double _fallVx;
            private double _fallVy;
            private bool _hasBouncedOnce;

            // Micro-animations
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

            public PetSpecies Species { get; }
            public bool IsLeader { get; }
            public double Size { get; }
            public double CenterX => _rx + Size * 0.5;
            public double Top => _ry;
            public bool IsDragging => _mode == Mode.Dragging;
            public bool IsSleeping => _mode == Mode.Sleeping;
            public bool CanCatchBall => _mode != Mode.Dragging && _mode != Mode.Falling;
            public bool IsSocialReady =>
                _mode == Mode.Wander && !_isHovered && _reactRemaining <= 0 && _trickRemaining <= 0;

            public DesktopPetAgent(
                FloatingPetWindow owner,
                Canvas canvas,
                PetParticleSystem particles,
                Stopwatch clock,
                PetSpecies species,
                double size,
                bool isLeader,
                double initialX,
                double floorY,
                Random rng)
            {
                _owner = owner;
                _canvas = canvas;
                _particles = particles;
                _clock = clock;
                _rng = rng;

                Species = species;
                IsLeader = isLeader;
                Size = size;

                _phaseSeed = rng.NextDouble() * Math.PI * 2.0;
                _tempoScale = 0.90 + rng.NextDouble() * 0.20;
                _walkPhase = _phaseSeed;

                _dir = rng.Next(2) == 0 ? 1.0 : -1.0;
                _visualFlipX = _dir;
                _rx = initialX;
                _ry = Math.Max(EdgeMargin, floorY - size);

                var now = _clock.Elapsed.TotalSeconds;
                _lastActivitySec = now;
                _nextPauseAtSec = now + 4.5 + _rng.NextDouble() * 5.0;
                _nextBehaviorAtSec = now + 18.0 + _rng.NextDouble() * 24.0;
                _nextHopAtSec = now + 9.0 + _rng.NextDouble() * 14.0;
                _nextBlinkAtSec = now + 2.5 + _rng.NextDouble() * 3.5;
                _nextAmbientParticleSec = now + 3.0 + _rng.NextDouble() * 3.0;
                _nextIdleLookAtSec = now + 1.5 + _rng.NextDouble() * 2.5;
                _nextLateNightQuipSec = now + 50.0;

                _sprite = new PetSprite(size);
                _sprite.SetSpecies(species);
                _sprite.SetHat((PetHat)DesktopPetStore.State.SelectedHat, detectiveOverride: false);
                _sprite.SetEvolution(PetNames.GetEvolutionStage(DesktopPetStore.State.Level));
                SyncCustomSkin(force: true);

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

                _root = new Grid
                {
                    Width = size,
                    Height = size,
                    Background = Brushes.Transparent,
                    Cursor = Cursors.Hand,
                    Opacity = isLeader ? 0.96 : 0.92,
                    RenderTransform = tg,
                    ToolTip = BuildToolTipText(),
                    ContextMenu = DesktopContextMenuBuilder.Build(
                        _owner._onOpenDashboard,
                        OnFeedFromMenu,
                        () => _owner.LaunchDesktopBall(CenterX),
                        StartDance,
                        TriggerSpeciesTrick,
                        OnToggleSleepFromMenu,
                        () => _owner.TargetMonitorIndex,
                        _owner.SetTargetMonitor,
                        () => _owner.IsClickThrough,
                        () => _owner.SetClickThrough(!_owner.IsClickThrough),
                        () => DesktopPetStore.Mutate(s => s.Enabled = false),
                        _owner._onExitApp,
                        ShowBubble),
                };
                Canvas.SetLeft(_root, 0);
                Canvas.SetTop(_root, 0);
                Panel.SetZIndex(_root, isLeader ? 50 : 40);
                _root.Children.Add(_sprite);

                _bubbleScale = new ScaleTransform(1, 1);
                _bubblePos = new TranslateTransform(0, 0);
                var bubbleTg = new TransformGroup();
                bubbleTg.Children.Add(_bubbleScale);
                bubbleTg.Children.Add(_bubblePos);

                _bubbleText = new TextBlock
                {
                    FontSize = 11.5,
                    FontFamily = new FontFamily("Segoe UI"),
                    Foreground = BubbleFgBrush,
                    TextWrapping = TextWrapping.NoWrap,
                };
                _bubble = new Border
                {
                    Background = BubbleBgBrush,
                    BorderBrush = BubbleBdBrush,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(8, 3, 8, 3),
                    Child = _bubbleText,
                    Visibility = Visibility.Collapsed,
                    IsHitTestVisible = false,
                    RenderTransformOrigin = new Point(0.5, 1.0),
                    RenderTransform = bubbleTg,
                };
                Canvas.SetLeft(_bubble, 0);
                Canvas.SetTop(_bubble, 0);
                Panel.SetZIndex(_bubble, 120);

                _focusPillPos = new TranslateTransform(0, 0);
                _focusPillText = new TextBlock
                {
                    FontSize = 11,
                    FontWeight = FontWeights.SemiBold,
                    FontFamily = new FontFamily("Segoe UI"),
                    Foreground = PillFgBrush,
                    TextWrapping = TextWrapping.NoWrap,
                };
                Typography.SetNumeralAlignment(_focusPillText, FontNumeralAlignment.Tabular);
                Typography.SetNumeralStyle(_focusPillText, FontNumeralStyle.Lining);
                _focusPill = new Border
                {
                    Background = PillBgBrush,
                    BorderBrush = PillFocusBorder,
                    BorderThickness = new Thickness(1.2),
                    CornerRadius = new CornerRadius(9),
                    Padding = new Thickness(7, 2, 7, 2),
                    Child = _focusPillText,
                    Visibility = Visibility.Collapsed,
                    IsHitTestVisible = false,
                    RenderTransform = _focusPillPos,
                };
                Canvas.SetLeft(_focusPill, 0);
                Canvas.SetTop(_focusPill, 0);
                Panel.SetZIndex(_focusPill, 110);

                _canvas.Children.Add(_root);
                _canvas.Children.Add(_focusPill);
                _canvas.Children.Add(_bubble);

                _root.MouseEnter += OnMouseEnter;
                _root.MouseLeave += OnMouseLeave;
                _root.MouseLeftButtonDown += OnPetMouseDown;
                _root.MouseMove += OnPetMouseMove;
                _root.MouseLeftButtonUp += OnPetMouseUp;
                _root.LostMouseCapture += OnPetLostMouseCapture;

                SyncFocusPill(DesktopPetStore.FocusSnapshot);
                ApplyPositions(_owner.OverlayWidth, floorY);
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

                _canvas.Children.Remove(_root);
                _canvas.Children.Remove(_bubble);
                _canvas.Children.Remove(_focusPill);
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
                    SyncFocusPill(DesktopPetStore.FocusSnapshot);
                }
            }

            public void WakeForBall()
            {
                _lastActivitySec = _clock.Elapsed.TotalSeconds;
                WakeUp();
                if (_mode == Mode.Dancing)
                {
                    _mode = Mode.Wander;
                    _trickRotate.Angle = 0;
                }
                _smallHopRemaining = 0.24;
                _squashYSpring.Impulse(-3.4);
                _sprite.SetExpression(PetExpression.Excited);
            }

            public void OnBallCaught(bool leveledUp)
            {
                _lastActivitySec = _clock.Elapsed.TotalSeconds;
                _mode = Mode.Wander;
                _smallHopRemaining = 0.34;
                _squashYSpring.Impulse(-6.0);
                _sprite.ImpulseSecondary(115.0, 0);
                _sprite.SetExpression(PetExpression.Excited);
                _sprite.SetBadge("🎾", Color.FromRgb(249, 226, 175));
                _reactRemaining = 2.0;

                if (!DesktopPetStore.State.FocusShieldEnabled)
                {
                    _particles.EmitSparkles(CenterX, _ry, 7);
                    if (leveledUp)
                    {
                        _particles.EmitConfetti(CenterX, _ry, 14);
                    }
                }

                if (leveledUp)
                {
                    DesktopSoundService.PlayLevelUp();
                    ShowBubble($"Ketangkap! LEVEL UP Lv {DesktopPetStore.State.Level}! 🎉");
                }
                else
                {
                    DesktopSoundService.PlayPat();
                    ShowBubble("Ketangkap!! Seru banget! 🎾 (+15 XP, +5 🪙)");
                }
            }

            public void OnCompanionBallCheer()
            {
                if (_mode == Mode.Dragging || _mode == Mode.Falling) return;
                _smallHopRemaining = 0.22;
                _squashYSpring.Impulse(-3.0);
                _sprite.SetExpression(PetExpression.Happy);
                _reactRemaining = Math.Max(_reactRemaining, 1.1);
            }

            public void OnBoundsChanged(double overlayWidth, double floorY)
            {
                var maxX = Math.Max(EdgeMargin, overlayWidth - Size - EdgeMargin);
                _rx = PetMotionMath.Clamp(_rx, EdgeMargin, maxX);
                if (_mode != Mode.Dragging && _mode != Mode.Falling)
                {
                    _ry = Math.Max(EdgeMargin, floorY - Size);
                }
                else
                {
                    _ry = Math.Min(_ry, Math.Max(EdgeMargin, floorY - Size));
                }

                ApplyPositions(overlayWidth, floorY);
            }

            public void OnStoreStateUpdated()
            {
                _sprite.SetHat((PetHat)DesktopPetStore.State.SelectedHat, detectiveOverride: false);
                _sprite.SetEvolution(PetNames.GetEvolutionStage(DesktopPetStore.State.Level));
                _root.ToolTip = BuildToolTipText();
                SyncCustomSkin(force: false);

                if (DesktopPetStore.State.FocusShieldEnabled)
                {
                    _bubble.Visibility = Visibility.Collapsed;
                    if (_mode == Mode.Zoomies || _mode == Mode.Dancing)
                    {
                        _mode = Mode.Wander;
                    }
                }
            }

            public void SyncFocusPill(FocusSessionSnapshot snap)
            {
                if (!IsLeader || !snap.IsActive || _root.Visibility != Visibility.Visible)
                {
                    _focusPill.Visibility = Visibility.Collapsed;
                    _lastFocusPillText = string.Empty;
                    _lastFocusPillLength = -1;
                    _lastFocusPillPhase = FocusPhase.Idle;
                    return;
                }

                var text = snap.OverlayBadgeText;
                var phaseChanged = snap.Phase != _lastFocusPillPhase;
                var lengthChanged = text.Length != _lastFocusPillLength;

                if (!string.Equals(text, _lastFocusPillText, StringComparison.Ordinal))
                {
                    _lastFocusPillText = text;
                    _focusPillText.Text = text;

                    // Tabular numerals keep identical width across 1s ticks, so only Measure when length/phase changes
                    if (lengthChanged || phaseChanged || _focusPill.DesiredSize.Width <= 0)
                    {
                        _focusPill.Measure(InfiniteMeasureSize);
                    }
                }

                if (phaseChanged || _focusPill.Visibility != Visibility.Visible)
                {
                    _focusPill.BorderBrush = snap.Phase switch
                    {
                        FocusPhase.Focusing => PillFocusBorder,
                        FocusPhase.Paused => PillPausedBorder,
                        FocusPhase.Overtime => PillOvertimeBorder,
                        FocusPhase.Break => PillBreakBorder,
                        _ => PillFocusBorder,
                    };
                }

                _lastFocusPillLength = text.Length;
                _lastFocusPillPhase = snap.Phase;
                _focusPill.Visibility = Visibility.Visible;
            }

            public void OnFocusStateUpdated(DesktopFocusEventArgs e)
            {
                SyncFocusPill(e.Snapshot);

                if (e.SessionCompleted)
                {
                    WakeUp();
                    _smallHopRemaining = 0.30;
                    _squashYSpring.Impulse(-5.4);
                    _reactRemaining = 2.8;
                    _sprite.SetExpression(PetExpression.Excited);
                    if (!DesktopPetStore.State.FocusShieldEnabled)
                    {
                        _particles.EmitConfetti(CenterX, _ry, IsLeader ? 14 : 7);
                        if (IsLeader)
                        {
                            ShowBubble(e.EnteredOvertime
                                ? "🍅 Sesi tuntas! Mode Flow aktif ✨"
                                : "🍅 Sesi tuntas! Waktunya istirahat ☕");
                        }
                    }
                    return;
                }

                if (e.BreakFinished)
                {
                    WakeUp();
                    _smallHopRemaining = 0.24;
                    _squashYSpring.Impulse(-3.6);
                    _reactRemaining = 2.0;
                    _sprite.SetExpression(PetExpression.Happy);
                    if (IsLeader && !DesktopPetStore.State.FocusShieldEnabled)
                    {
                        ShowBubble("☕ Istirahat selesai! Siap fokus lagi?");
                    }
                    return;
                }

                if (e.EnteredBreak)
                {
                    WakeUp();
                    _reactRemaining = 2.2;
                    _sprite.SetExpression(PetExpression.Relieved);
                    if (IsLeader && !DesktopPetStore.State.FocusShieldEnabled)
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
                    if (_reactRemaining <= 0 && _mode != Mode.Sleeping && _mode != Mode.Dragging)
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
                    if (_reactRemaining <= 0 && _mode != Mode.Sleeping && _mode != Mode.Dragging)
                    {
                        _sprite.SetExpression(PetExpression.Relieved);
                    }
                }
            }

            public void CelebrateMilestone(string message)
            {
                if (DesktopPetStore.State.FocusShieldEnabled) return;
                WakeUp();
                _particles.EmitConfetti(CenterX, _ry, 12);
                _squashYSpring.Impulse(-5.0);
                _smallHopRemaining = 0.28;
                _sprite.SetExpression(PetExpression.Proud);
                _reactRemaining = 2.6;
                ShowBubble(message);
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
                _behaviorUntilSec = _clock.Elapsed.TotalSeconds + 1.6;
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

            public void ShowBubble(string text)
            {
                if (DesktopPetStore.State.FocusShieldEnabled) return;
                var now = _clock.Elapsed.TotalSeconds;
                _bubbleText.Text = text;
                _bubble.Visibility = Visibility.Visible;
                _bubble.Measure(InfiniteMeasureSize);
                _bubbleShowAtSec = now;
                _bubbleHideAtSec = now + 2.8;
                ApplyPositions(_owner.OverlayWidth, _owner.FloorY, now);
            }

            public void Step(
                double now,
                double dt,
                double overlayWidth,
                double floorY,
                bool hasCursorPos,
                bool hasMouseGaze,
                double mouseX,
                double mouseY,
                bool altHeld,
                bool clickThroughEnabled,
                bool reducedMotion,
                bool ballActive,
                double ballCenterX,
                double ballCenterY)
            {
                // Opacity: Alt temporary click-through, persistent Click-Through, and Auto-Ghost proximity fade
                var baseOpacity = IsLeader ? 0.96 : 0.92;
                var targetOpacity = baseOpacity;
                var contextMenuOpen = _root.ContextMenu != null && _root.ContextMenu.IsOpen;

                if (altHeld)
                {
                    targetOpacity = 0.22;
                }
                else if (clickThroughEnabled)
                {
                    targetOpacity = 0.65;
                    if (DesktopPetStore.State.AutoGhostMode && hasCursorPos)
                    {
                        var dx = mouseX - CenterX;
                        var dy = mouseY - (_ry + Size * 0.5);
                        var ghostRadius = Size * 1.45;
                        if ((dx * dx + dy * dy) < ghostRadius * ghostRadius)
                        {
                            targetOpacity = 0.24;
                        }
                    }
                }
                else if (DesktopPetStore.State.AutoGhostMode && _mode != Mode.Dragging && !contextMenuOpen && hasCursorPos)
                {
                    var dx = mouseX - CenterX;
                    var dy = mouseY - (_ry + Size * 0.5);
                    var ghostRadius = Size * 1.35;
                    if ((dx * dx + dy * dy) < ghostRadius * ghostRadius)
                    {
                        targetOpacity = _isHovered ? 0.58 : 0.34;
                    }
                }

                _root.IsHitTestVisible = !altHeld && !clickThroughEnabled;
                _root.Opacity = PetMotionMath.Damp(_root.Opacity, targetOpacity, 14.0, dt);

                if (_bubble.Visibility == Visibility.Visible && now >= _bubbleHideAtSec)
                {
                    _bubble.Visibility = Visibility.Collapsed;
                }

                // Late-night cozy care reminder (leader only, never during Focus Shield or quiet focus)
                if (IsLeader &&
                    _mode != Mode.Sleeping &&
                    _mode != Mode.Dragging &&
                    _reactRemaining <= 0 &&
                    !DesktopPetStore.IsQuietFocus &&
                    now >= _nextLateNightQuipSec)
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
                            _sprite.SetExpression(GetRestExpression());
                        }
                    }
                }

                // Smooth eye gaze tracking: tennis ball > desktop mouse cursor > idle look
                if (_mode == Mode.Sleeping)
                {
                    _sprite.SetGazeTarget(0.0, 0.2);
                }
                else if (ballActive)
                {
                    var lookX = PetMotionMath.Clamp((ballCenterX - CenterX) / 110.0, -1.0, 1.0) * (_visualFlipX >= 0 ? 1.0 : -1.0);
                    var lookY = PetMotionMath.Clamp((ballCenterY - (_ry + Size * 0.5)) / 100.0, -1.0, 1.0);
                    _sprite.SetGazeTarget(lookX, lookY);
                }
                else if (hasMouseGaze &&
                         Math.Abs(mouseX - CenterX) < 380.0 &&
                         Math.Abs(mouseY - (_ry + Size * 0.5)) < 280.0)
                {
                    var lookX = PetMotionMath.Clamp((mouseX - CenterX) / 130.0, -1.0, 1.0) * (_visualFlipX >= 0 ? 1.0 : -1.0);
                    var lookY = PetMotionMath.Clamp((mouseY - (_ry + Size * 0.5)) / 110.0, -1.0, 1.0);
                    _sprite.SetGazeTarget(lookX, lookY);
                }
                else if (_wasPaused)
                {
                    if (now >= _nextIdleLookAtSec)
                    {
                        _nextIdleLookAtSec = now + 1.2 + _rng.NextDouble() * 1.5;
                        _idleLookX = (_rng.NextDouble() - 0.5) * 1.5;
                    }
                    _sprite.SetGazeTarget(_idleLookX, 0.0);
                }
                else
                {
                    _sprite.SetGazeTarget(0.35, 0.0);
                }

                // Spring squash & stretch + Clawd pulse dance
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
                    var sy = PetMotionMath.Clamp(_squashYSpring.Step(1.0, 260.0, 16.0, dt), 0.68, 1.32);
                    _squash.ScaleY = sy;
                    _squash.ScaleX = PetMotionMath.Clamp(2.0 - sy, 0.72, 1.35);
                }

                // Smooth direction flip with subtle secondary follow-through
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

                // Small joyful hop
                var hopOffset = 0.0;
                if (_smallHopRemaining > 0)
                {
                    _smallHopRemaining = Math.Max(0.0, _smallHopRemaining - dt);
                    var p = 1.0 - (_smallHopRemaining / 0.30);
                    hopOffset = -12.0 * Math.Sin(PetMotionMath.Clamp(p, 0.0, 1.0) * Math.PI);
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
                if (ballActive && _mode != Mode.Dragging && _mode != Mode.Falling)
                {
                    targetTilt = StepBallChase(now, dt, hopOffset, overlayWidth, floorY, ballCenterX);
                }
                else
                {
                    switch (_mode)
                    {
                        case Mode.Wander:
                            targetTilt = StepWander(now, dt, hopOffset, overlayWidth, floorY, reducedMotion);
                            break;
                        case Mode.Zoomies:
                            targetTilt = StepZoomies(now, dt, hopOffset, overlayWidth, floorY);
                            break;
                        case Mode.Dancing:
                            targetTilt = StepDancing(now, dt, overlayWidth, floorY);
                            break;
                        case Mode.Dragging:
                            targetTilt = StepDragging(now, dt);
                            break;
                        case Mode.Falling:
                            targetTilt = StepFalling(now, dt, overlayWidth, floorY);
                            break;
                        case Mode.Sleeping:
                            StepSleeping(now, dt, floorY);
                            break;
                    }
                }

                // Volty thunder shake override or spring-damped tilt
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

                // Cozy ambient particles for Finny & Sprout (disabled in LowPowerMode, FocusShield, or reduced motion)
                if (_mode != Mode.Sleeping &&
                    _mode != Mode.Dragging &&
                    !DesktopPetStore.State.LowPowerMode &&
                    !DesktopPetStore.State.FocusShieldEnabled &&
                    !reducedMotion &&
                    now >= _nextAmbientParticleSec)
                {
                    if (Species == PetSpecies.Finny)
                    {
                        _nextAmbientParticleSec = now + 3.8 + _rng.NextDouble() * 2.5;
                        _particles.EmitBubbles(CenterX + 6.0 * _dir, _ry + 6.0, 2);
                    }
                    else if (Species == PetSpecies.Sprout && (_mode == Mode.Wander || _mode == Mode.Zoomies))
                    {
                        _nextAmbientParticleSec = now + 5.5 + _rng.NextDouble() * 3.0;
                        _particles.EmitLeaves(CenterX, _ry + 4.0, 1);
                    }
                    else
                    {
                        _nextAmbientParticleSec = now + 4.5;
                    }
                }

                ApplyPositions(overlayWidth, floorY, now);
            }

            private double StepBallChase(
                double now,
                double dt,
                double hopOffset,
                double overlayWidth,
                double floorY,
                double ballCenterX)
            {
                _ry = Math.Max(EdgeMargin, floorY - Size);
                var dx = ballCenterX - CenterX;
                var minX = EdgeMargin;
                var maxX = Math.Max(minX + 10.0, overlayWidth - Size - EdgeMargin);

                var chasing = Math.Abs(dx) > 6.0;
                if (chasing)
                {
                    _dir = dx >= 0 ? 1.0 : -1.0;
                    var speed = (IsLeader ? BallChaseLeaderSpeedPxPerSec : BallChaseCompanionSpeedPxPerSec) * _tempoScale;
                    _rx = PetMotionMath.Clamp(_rx + _dir * speed * dt, minX, maxX);

                    if (now >= _nextDustEmitSec &&
                        !DesktopPetStore.State.LowPowerMode &&
                        !DesktopPetStore.State.FocusShieldEnabled)
                    {
                        _nextDustEmitSec = now + 0.16;
                        _particles.EmitDust(_rx + (_dir > 0 ? 6.0 : Size - 6.0), _ry + Size - 6.0, 1);
                    }
                }

                _walkPhase += dt * (chasing ? 2.0 : 1.3) * _tempoScale;
                var runHop = Math.Abs(Math.Sin(_walkPhase * 9.5)) * (chasing ? 6.5 : 4.0);
                _hop.Y = hopOffset - runHop;
                _sprite.SetAirborneFactor(Math.Min(1.0, runHop / 14.0));
                _sprite.StepMotion(_walkPhase, dt, chasing ? 1.85 : 0.6, 2.8, airborne: false);
                if (_trickRemaining <= 0) _sprite.AnimateRays((now + _phaseSeed) * 220.0);

                return chasing ? 9.5 : 0.0;
            }

            private PetExpression GetRestExpression()
            {
                if (_isHovered) return PetExpression.Look;
                return DesktopPetStore.FocusPhase switch
                {
                    FocusPhase.Focusing => PetExpression.TypingFocus,
                    FocusPhase.Break => PetExpression.Relieved,
                    _ => PetExpression.Neutral,
                };
            }

            private double StepWander(
                double now,
                double dt,
                double hopOffset,
                double overlayWidth,
                double floorY,
                bool reducedMotion)
            {
                _ry = Math.Max(EdgeMargin, floorY - Size);
                _sprite.SetAirborneFactor(Math.Min(1.0, Math.Abs(hopOffset) / 18.0));

                var state = DesktopPetStore.State;
                var lowHunger = state.Hunger < 30;
                var lowEnergy = state.Energy < 20;
                var isLowStat = lowHunger || lowEnergy;
                var shieldOn = state.FocusShieldEnabled;
                var focusPhase = DesktopPetStore.FocusPhase;
                var isCalmFocus = focusPhase == FocusPhase.Focusing || focusPhase == FocusPhase.Break;

                // Focus Shield: calm sitting on taskbar, no bubbles/particles/roaming distractions
                if (shieldOn)
                {
                    _hop.Y = 0;
                    _walkPhase += dt * 0.55 * _tempoScale;
                    _sprite.StepMotion(_walkPhase, dt, 0.0, 0.65, airborne: false);
                    if (_trickRemaining <= 0) _sprite.AnimateRays((now + _phaseSeed) * 16.0);
                    StepBlink(now);
                    return 0.0;
                }

                if (now - _lastActivitySec > SleepAfterIdleSec)
                {
                    EnterSleep(now);
                    return 0.0;
                }

                // Reduced motion (SystemParameters.ClientAreaAnimation == false): gentle calm sitting
                if (reducedMotion)
                {
                    _hop.Y = 0;
                    _walkPhase += dt * 0.5 * _tempoScale;
                    _sprite.StepMotion(_walkPhase, dt, 0.0, 0.6, airborne: false);
                    StepBlink(now);
                    return 0.0;
                }

                // Occasional joyful hop while strolling (suppressed in Focus/Break or low stats)
                if (!isLowStat && !isCalmFocus && !_isHovered && _smallHopRemaining <= 0 && now >= _nextHopAtSec)
                {
                    _nextHopAtSec = now + 10.0 + _rng.NextDouble() * 14.0;
                    _smallHopRemaining = 0.30;
                    _squashYSpring.Impulse(-3.6);
                    if (!state.LowPowerMode)
                    {
                        _particles.EmitDust(CenterX, _ry + Size - 5.0, 2);
                    }
                }

                // Occasional autonomous zoomies / dance (suppressed when hungry/tired or in Focus/Break body-doubling)
                if (!isLowStat && !isCalmFocus && !_isHovered && _reactRemaining <= 0 && now >= _nextBehaviorAtSec)
                {
                    _nextBehaviorAtSec = now + 22.0 + _rng.NextDouble() * 24.0;
                    var roll = _rng.Next(0, 3);
                    if (roll == 0)
                    {
                        _mode = Mode.Zoomies;
                        _behaviorUntilSec = now + 2.2 + _rng.NextDouble() * 1.2;
                        _sprite.SetExpression(PetExpression.Excited);
                        return 8.0;
                    }
                    if (roll == 1)
                    {
                        StartDance();
                        return 0.0;
                    }
                }

                var isPaused = _isHovered || now < _pauseUntilSec;
                if (!isPaused && now >= _nextPauseAtSec)
                {
                    _pauseUntilSec = now + 1.4 + _rng.NextDouble() * 1.8;
                    _nextPauseAtSec = _pauseUntilSec + 5.0 + _rng.NextDouble() * 5.0;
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
                        else if (focusPhase == FocusPhase.Focusing)
                        {
                            _sprite.SetExpression(PetExpression.TypingFocus);
                        }
                        else if (focusPhase == FocusPhase.Break)
                        {
                            _sprite.SetExpression(PetExpression.Relieved);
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
                                if (!state.LowPowerMode)
                                {
                                    _particles.EmitIdeaSpark(CenterX, _ry);
                                }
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
                    _sprite.SetExpression(GetRestExpression());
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

                var minX = EdgeMargin;
                var maxX = Math.Max(minX + 10.0, overlayWidth - Size - EdgeMargin);
                var speedMult = focusPhase == FocusPhase.Focusing
                    ? 0.50
                    : isLowStat
                        ? 0.55
                        : focusPhase == FocusPhase.Break
                            ? 0.70
                            : 1.0;

                var speed = (IsLeader ? WalkSpeedLeaderPxPerSec : WalkSpeedCompanionPxPerSec) * _tempoScale * speedMult;
                _rx += _dir * speed * dt;

                if (_rx <= minX)
                {
                    _rx = minX;
                    _dir = 1.0;
                }
                else if (_rx >= maxX)
                {
                    _rx = maxX;
                    _dir = -1.0;
                }

                _walkPhase += dt * 1.15 * _tempoScale;
                _hop.Y = hopOffset - Math.Abs(Math.Sin(_walkPhase * 8.0)) * 3.0;
                _sprite.StepMotion(_walkPhase, dt, 1.0, 1.3, airborne: false);
                if (_trickRemaining <= 0) _sprite.AnimateRays((now + _phaseSeed) * 40.0);

                StepBlink(now);
                return 3.5;
            }

            private double StepZoomies(double now, double dt, double hopOffset, double overlayWidth, double floorY)
            {
                _ry = Math.Max(EdgeMargin, floorY - Size);

                if (now >= _behaviorUntilSec)
                {
                    _mode = Mode.Wander;
                    if (_reactRemaining <= 0)
                    {
                        _sprite.ClearBadge();
                        _sprite.SetExpression(GetRestExpression());
                    }
                    return 0.0;
                }

                var minX = EdgeMargin;
                var maxX = Math.Max(minX + 20.0, overlayWidth - Size - EdgeMargin);
                _rx += _dir * ZoomieSpeedPxPerSec * _tempoScale * dt;

                if (_rx <= minX)
                {
                    _rx = minX;
                    _dir = 1.0;
                    _particles.EmitDust(CenterX, _ry + Size - 6.0, 3);
                }
                else if (_rx >= maxX)
                {
                    _rx = maxX;
                    _dir = -1.0;
                    _particles.EmitDust(CenterX, _ry + Size - 6.0, 3);
                }

                if (now >= _nextDustEmitSec && !DesktopPetStore.State.LowPowerMode)
                {
                    _nextDustEmitSec = now + 0.14;
                    _particles.EmitDust(_rx + (_dir > 0 ? 6.0 : Size - 6.0), _ry + Size - 6.0, 1);
                }

                _walkPhase += dt * 1.9 * _tempoScale;
                _hop.Y = hopOffset - Math.Abs(Math.Sin(_walkPhase * 9.5)) * 5.5;
                _sprite.SetAirborneFactor(0.22);
                _sprite.StepMotion(_walkPhase, dt, 1.8, 2.5, airborne: false);
                if (_trickRemaining <= 0) _sprite.AnimateRays((now + _phaseSeed) * 210.0);
                return 10.0;
            }

            private double StepDancing(double now, double dt, double overlayWidth, double floorY)
            {
                _ry = Math.Max(EdgeMargin, floorY - Size);

                if (now >= _behaviorUntilSec)
                {
                    _mode = Mode.Wander;
                    _hop.Y = 0;
                    _trickRotate.Angle = 0;
                    if (_reactRemaining <= 0)
                    {
                        _sprite.ClearBadge();
                        _sprite.SetExpression(GetRestExpression());
                    }
                    return 0.0;
                }

                _walkPhase += dt * 1.4 * _tempoScale;
                var beat = (now + _phaseSeed) * 11.0;
                var tilt = 0.0;

                switch (_danceStyle)
                {
                    case DanceStyle.SideShuffle:
                        var minX = EdgeMargin;
                        var maxX = Math.Max(minX + 10.0, overlayWidth - Size - EdgeMargin);
                        var shuffleOffset = Math.Sin(beat * 0.5) * 18.0;
                        _rx = PetMotionMath.Clamp(_danceOriginX + shuffleOffset, minX, maxX);
                        _hop.Y = -Math.Abs(Math.Sin(beat)) * 5.5;
                        tilt = Math.Cos(beat * 0.5) * 11.0;
                        break;

                    case DanceStyle.SpinHop:
                        _hop.Y = -Math.Abs(Math.Sin(beat * 0.7)) * 11.0;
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
                        _hop.Y = -Math.Abs(Math.Sin(beat * 1.25)) * 5.0;
                        tilt = Math.Sin(beat * 1.25) * 18.0;
                        break;

                    default:
                        _hop.Y = -Math.Abs(Math.Sin(beat)) * 8.0;
                        tilt = Math.Sin(beat * 0.5) * 14.0;
                        break;
                }

                _sprite.SetAirborneFactor(Math.Abs(_hop.Y) / 14.0);
                _sprite.StepMotion(_walkPhase, dt, 1.2, 2.8, airborne: false);
                if (_trickRemaining <= 0 && _danceStyle != DanceStyle.SpinHop)
                {
                    _sprite.AnimateRays((now + _phaseSeed) * 140.0);
                }

                if (now >= _nextNoteEmitSec && !DesktopPetStore.State.FocusShieldEnabled)
                {
                    _nextNoteEmitSec = now + 0.55;
                    _particles.EmitMusicNote(CenterX, _ry);
                }

                return tilt;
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

            private double StepFalling(double now, double dt, double overlayWidth, double floorY)
            {
                _fallVy += GravityPxPerSec2 * dt;
                _rx += _fallVx * dt;
                _ry += _fallVy * dt;

                var minX = EdgeMargin;
                var maxX = Math.Max(minX + 10.0, overlayWidth - Size - EdgeMargin);
                if (_rx <= minX)
                {
                    _rx = minX;
                    _fallVx = Math.Abs(_fallVx) * 0.60;
                }
                else if (_rx >= maxX)
                {
                    _rx = maxX;
                    _fallVx = -Math.Abs(_fallVx) * 0.60;
                }

                if (_ry < EdgeMargin)
                {
                    _ry = EdgeMargin;
                    _fallVy = Math.Abs(_fallVy) * 0.40;
                }

                // Subtle sparkle/dust trail along fast desktop toss arcs (throttled ~0.07s)
                var speedSq = _fallVx * _fallVx + _fallVy * _fallVy;
                if (speedSq > 22000.0 &&
                    now >= _nextTossTrailSec &&
                    !DesktopPetStore.State.LowPowerMode &&
                    !DesktopPetStore.State.FocusShieldEnabled)
                {
                    _nextTossTrailSec = now + 0.07;
                    if (_rng.Next(0, 3) == 0)
                    {
                        _particles.EmitSparkles(CenterX, _ry + Size * 0.55, 1);
                    }
                    else
                    {
                        _particles.EmitDust(CenterX, _ry + Size * 0.65, 1);
                    }
                }

                var newBottom = _ry + Size;
                var heightAboveFloor = Math.Max(0.0, floorY - newBottom);
                _walkPhase += dt * 1.1 * _tempoScale;
                _sprite.SetAirborneFactor(Math.Min(1.0, heightAboveFloor / 80.0));
                _sprite.StepMotion(_walkPhase, dt, 0.0, 1.8, airborne: true);
                if (_trickRemaining <= 0) _sprite.AnimateRays((now + _phaseSeed) * 240.0);

                if (newBottom >= floorY)
                {
                    _ry = Math.Max(EdgeMargin, floorY - Size);
                    _squashYSpring.Impulse(-7.8);
                    _sprite.ImpulseSecondary(155.0, 0.0);
                    _particles.EmitDust(CenterX, _ry + Size - 6.0, 5);

                    if (!_hasBouncedOnce && Math.Abs(_fallVy) > 165.0)
                    {
                        _hasBouncedOnce = true;
                        _fallVy = -_fallVy * 0.38;
                        _fallVx *= 0.68;
                    }
                    else
                    {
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

                return PetMotionMath.Clamp(_fallVx * 0.05, -24.0, 24.0);
            }

            private void EnterFalling()
            {
                _mode = Mode.Falling;
                _fallVx = 0;
                _fallVy = 0;
                _hasBouncedOnce = false;
                _nextTossTrailSec = _clock.Elapsed.TotalSeconds;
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
                _sprite.SetExpression(GetRestExpression());
                _squashYSpring.Impulse(-2.5);
            }

            private void StepSleeping(double now, double dt, double floorY)
            {
                _ry = Math.Max(EdgeMargin, floorY - Size);
                _walkPhase += dt * 0.55;
                _hop.Y = Math.Sin((now + _phaseSeed) * 2.0) * 1.4;
                _sprite.SetAirborneFactor(0);
                _sprite.StepMotion(_walkPhase, dt, 0.0, 0.35, airborne: false, sleeping: true);
                _sprite.SetBadge(((int)now % 2 == 0) ? "Zzz" : "zZ", Color.FromRgb(137, 180, 250));

                if (now >= _nextSleepZEmitSec && !DesktopPetStore.State.FocusShieldEnabled)
                {
                    _nextSleepZEmitSec = now + 1.5;
                    _particles.EmitSleepZ(_rx + Size * 0.65, _ry + 6.0);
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
                    _sprite.SetExpression(GetRestExpression());
                }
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
                if (_mode != Mode.Sleeping && _mode != Mode.Dragging && _reactRemaining <= 0)
                {
                    _sprite.SetExpression(GetRestExpression());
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

                    var mods = Keyboard.Modifiers;
                    if ((mods & ModifierKeys.Control) == ModifierKeys.Control)
                    {
                        _owner._onOpenDashboard();
                    }
                    else if ((mods & ModifierKeys.Shift) == ModifierKeys.Shift)
                    {
                        _owner.LaunchDesktopBall(CenterX);
                    }
                    else
                    {
                        TriggerSpeciesTrick();
                    }
                    return;
                }

                _pointerDown = true;
                _dragActive = false;
                _dragStartPos = e.GetPosition(_canvas);
                _dragGrabOffsetX = _dragStartPos.X - _rx;
                _dragGrabOffsetY = _dragStartPos.Y - _ry;
                _lastDragSampleSec = now;
            }

            private void OnPetMouseMove(object sender, MouseEventArgs e)
            {
                if (!_pointerDown || e.LeftButton != MouseButtonState.Pressed) return;

                var now = _clock.Elapsed.TotalSeconds;
                var pos = e.GetPosition(_canvas);
                if (!_dragActive)
                {
                    var dx = pos.X - _dragStartPos.X;
                    var dy = pos.Y - _dragStartPos.Y;
                    if (dx * dx + dy * dy < 36.0) return;

                    _dragActive = true;
                    _mode = Mode.Dragging;
                    _fallVx = 0;
                    _fallVy = 0;
                    _lastDragSampleSec = now;
                    _root.CaptureMouse();
                    _sprite.SetExpression(PetExpression.Dizzy);
                    _sprite.SetBadge("!", Color.FromRgb(249, 226, 175));
                    _sprite.SetAirborneFactor(0.92);
                }

                var maxX = Math.Max(EdgeMargin, _owner.OverlayWidth - Size - EdgeMargin);
                var maxY = Math.Max(EdgeMargin, _owner.FloorY - Size);
                var newX = PetMotionMath.Clamp(pos.X - _dragGrabOffsetX, EdgeMargin, maxX);
                var newY = PetMotionMath.Clamp(pos.Y - _dragGrabOffsetY, EdgeMargin, maxY);

                var dtMove = Math.Max(0.004, now - _lastDragSampleSec);
                _lastDragSampleSec = now;
                var instVx = PetMotionMath.Clamp((newX - _rx) / dtMove, -780.0, 780.0);
                var instVy = PetMotionMath.Clamp((newY - _ry) / dtMove, -680.0, 680.0);

                _fallVx = PetMotionMath.Damp(_fallVx, instVx, 24.0, dtMove);
                _fallVy = PetMotionMath.Damp(_fallVy, instVy, 24.0, dtMove);

                _rx = newX;
                _ry = newY;
                ApplyPositions(_owner.OverlayWidth, _owner.FloorY, now);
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
                    _nextTossTrailSec = _clock.Elapsed.TotalSeconds;
                    _sprite.SetExpression(PetExpression.Excited);
                    _sprite.ClearBadge();
                    ShowBubble(TossQuips[_rng.Next(TossQuips.Length)]);
                    return;
                }

                // Single click = Pat ♥
                _sprite.SetExpression(PetExpression.Love);
                _sprite.SetBadge("♥", Color.FromRgb(243, 139, 168));
                _reactRemaining = 1.5;
                _smallHopRemaining = 0.28;
                _squashYSpring.Impulse(-4.5);
                _sprite.ImpulseSecondary(80.0, 0);
                if (!DesktopPetStore.State.FocusShieldEnabled)
                {
                    _particles.EmitHearts(CenterX, _ry, 5);
                }
                DesktopSoundService.PlayPat();

                var leveled = DesktopPetStore.RecordPat();
                if (leveled)
                {
                    if (!DesktopPetStore.State.FocusShieldEnabled)
                    {
                        _particles.EmitConfetti(CenterX, _ry, 12);
                    }
                    DesktopSoundService.PlayLevelUp();
                    ShowBubble($"LEVEL UP! Lv {DesktopPetStore.State.Level} ♥");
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

                _reactRemaining = 1.5;
                _smallHopRemaining = 0.36;
                _squashYSpring.Impulse(-5.0);
                _sprite.ImpulseSecondary(100.0, 0);
                _sprite.SetExpression(PetExpression.Excited);
                _sprite.SetBadge("✨", Color.FromRgb(249, 226, 175));

                var particlesAllowed = !DesktopPetStore.State.FocusShieldEnabled;

                switch (Species)
                {
                    case PetSpecies.Claude:
                        _trickDuration = 0.72;
                        _trickRemaining = _trickDuration;
                        if (particlesAllowed) _particles.EmitSparkles(CenterX, _ry, 7);
                        ShowBubble("Supernova Spin! ✳");
                        break;

                    case PetSpecies.ClaudeCode:
                        _clawdPulseRemaining = 0.72;
                        if (particlesAllowed) _particles.EmitSparkles(CenterX, _ry, 7);
                        ShowBubble("Claude Code Mode! 👾⚡");
                        break;

                    case PetSpecies.Sprout:
                        _smallHopRemaining = 0.42;
                        if (particlesAllowed) _particles.EmitLeaves(CenterX, _ry, 7);
                        ShowBubble("Forest Bloom! 🌱✿");
                        break;

                    case PetSpecies.Finny:
                        _trickDuration = 0.58;
                        _trickRemaining = _trickDuration;
                        if (particlesAllowed)
                        {
                            _particles.EmitBubbles(CenterX, _ry, 6);
                            _particles.EmitFish(CenterX, _ry);
                        }
                        ShowBubble("Blue Hole Dive! 🤿🐟");
                        break;

                    case PetSpecies.Volty:
                        _voltyShakeRemaining = 0.50;
                        if (particlesAllowed) _particles.EmitZap(CenterX, _ry, 6);
                        ShowBubble("Volty Thunder! ⚡");
                        break;

                    case PetSpecies.Cat:
                        _trickDuration = 0.55;
                        _trickRemaining = _trickDuration;
                        if (particlesAllowed) _particles.EmitSparkles(CenterX, _ry, 6);
                        ShowBubble("Meow Backflip! 🐱");
                        break;

                    case PetSpecies.Kuro:
                        _trickDuration = 0.55;
                        _trickRemaining = _trickDuration;
                        if (particlesAllowed) _particles.EmitSparkles(CenterX, _ry, 6);
                        ShowBubble("Shadow Flip! 🐈");
                        break;

                    case PetSpecies.Fox:
                        _trickDuration = 0.55;
                        _trickRemaining = _trickDuration;
                        _mode = Mode.Zoomies;
                        _behaviorUntilSec = now + 2.2;
                        if (particlesAllowed) _particles.EmitSparkles(CenterX, _ry, 6);
                        ShowBubble("Fox Zoomies! 🦊⚡");
                        break;

                    case PetSpecies.Bot:
                        _trickDuration = 0.55;
                        _trickRemaining = _trickDuration;
                        if (particlesAllowed) _particles.EmitSparkles(CenterX, _ry, 6);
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
                var now = _clock.Elapsed.TotalSeconds;
                _lastActivitySec = now;
                WakeUp();
                var leveled = DesktopPetStore.RecordFeed();
                _sprite.SetExpression(PetExpression.Happy);
                _sprite.SetBadge("🍖", Color.FromRgb(166, 227, 161));
                _reactRemaining = 1.6;
                _smallHopRemaining = 0.28;
                _squashYSpring.Impulse(-4.5);
                if (!DesktopPetStore.State.FocusShieldEnabled)
                {
                    _particles.EmitHearts(CenterX, _ry, 3);
                }
                DesktopSoundService.PlayPat();

                if (leveled)
                {
                    if (!DesktopPetStore.State.FocusShieldEnabled)
                    {
                        _particles.EmitConfetti(CenterX, _ry, 12);
                    }
                    DesktopSoundService.PlayLevelUp();
                    ShowBubble($"LEVEL UP! Lv {DesktopPetStore.State.Level} 🎉");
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
                    _lastActivitySec = _clock.Elapsed.TotalSeconds;
                    WakeUp();
                    ShowBubble("Segar lagi! ☀");
                }
                else
                {
                    EnterSleep(_clock.Elapsed.TotalSeconds);
                }
            }

            private string BuildToolTipText()
            {
                var emoji = PetNames.Emoji(Species);
                var name = IsLeader && !string.IsNullOrWhiteSpace(DesktopPetStore.State.Name)
                    ? DesktopPetStore.State.Name
                    : PetNames.DefaultName(Species);
                return $"{emoji} {name} — Klik: elus · 2x klik: trik · Shift+2x: bola 🎾 · Ctrl+2x: Studio · Drag: lempar · Alt: tembus · Klik kanan: menu";
            }

            private void SyncCustomSkin(bool force)
            {
                var targetId = IsLeader ? (DesktopPetStore.State.ActiveCustomSkinId ?? string.Empty) : string.Empty;
                if (!force && string.Equals(targetId, _appliedCustomSkinId, StringComparison.Ordinal))
                {
                    return;
                }

                _appliedCustomSkinId = targetId;
                if (string.IsNullOrWhiteSpace(targetId))
                {
                    _sprite.SetCustomSkin(null);
                    return;
                }

                var skins = CustomSkinLoader.LoadAll();
                CustomPixelPetDefinition? match = null;
                for (var i = 0; i < skins.Count; i++)
                {
                    if (string.Equals(skins[i].Id, targetId, StringComparison.Ordinal))
                    {
                        match = skins[i];
                        break;
                    }
                }
                _sprite.SetCustomSkin(match);
            }

            private void ApplyPositions(double overlayWidth, double floorY, double now = -1.0)
            {
                _rootPos.X = _rx;
                _rootPos.Y = _ry;

                var pillVisible = _focusPill.Visibility == Visibility.Visible;
                var bubbleVisible = _bubble.Visibility == Visibility.Visible;

                double pillTop = _ry;
                double pillBottom = _ry;

                if (pillVisible)
                {
                    var pw = _focusPill.DesiredSize.Width > 0 ? _focusPill.DesiredSize.Width : 68.0;
                    var ph = _focusPill.DesiredSize.Height > 0 ? _focusPill.DesiredSize.Height : 20.0;

                    var px = _rx + (Size - pw) * 0.5;
                    px = PetMotionMath.Clamp(px, 6.0, Math.Max(6.0, overlayWidth - pw - 6.0));

                    var py = _ry - ph - 4.0;
                    if (py < 6.0)
                    {
                        py = Math.Min(floorY - ph - 2.0, _ry + Size + 4.0);
                    }

                    _focusPillPos.X = px;
                    _focusPillPos.Y = py;
                    var maxOpacity = DesktopPetStore.State.FocusShieldEnabled ? 0.68 : 0.96;
                    _focusPill.Opacity = Math.Min(maxOpacity, _root.Opacity);

                    pillTop = py;
                    pillBottom = py + ph;
                }

                if (bubbleVisible)
                {
                    var bw = _bubble.DesiredSize.Width > 0 ? _bubble.DesiredSize.Width : 120.0;
                    var bh = _bubble.DesiredSize.Height > 0 ? _bubble.DesiredSize.Height : 24.0;

                    var bx = _rx + (Size - bw) * 0.5;
                    bx = PetMotionMath.Clamp(bx, 6.0, Math.Max(6.0, overlayWidth - bw - 6.0));

                    // Never collide with the Focus Pill: stack bubble cleanly above the pill (or below if near top edge)
                    var anchorTop = pillVisible && pillTop < _ry ? pillTop : _ry;
                    var by = anchorTop - bh - 5.0;
                    if (by < 6.0)
                    {
                        var anchorBottom = pillVisible && pillBottom > _ry + Size ? pillBottom : _ry + Size;
                        by = Math.Min(floorY - bh - 2.0, anchorBottom + 5.0);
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
            }
        }
    }
}
