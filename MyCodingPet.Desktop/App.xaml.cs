using System;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using MyCodingPet.Desktop.Services;
using MyCodingPet.Desktop.Windows;
using MyCodingPet.Services;

namespace MyCodingPet.Desktop.Services
{
    /// <summary>
    /// Lightweight static host bridge connecting FocusDashboardWindow and FloatingPetWindow
    /// without coupling their implementations.
    /// </summary>
    internal static class DesktopAppHost
    {
        private static Func<string>? _getMonitorLabel;
        private static Action? _cycleMonitor;
        private static Action? _launchDesktopBall;
        private static Action? _triggerWallClimb;
        private static Action? _toggleLaserPointer;
        private static Action<DesktopSnackKind>? _dropDesktopSnack;
        private static Action? _openSkinStudio;
        private static Action? _openRubberDuck;
        private static Action? _openTrophyShowcase;
        private static Action<int>? _spawnSoapBubbles;
        private static Action? _startCongaParade;
        private static Action? _openQuickBar;

        public static event EventHandler? MonitorChanged;

        public static string CurrentMonitorLabel => _getMonitorLabel?.Invoke() ?? "Monitor 1";

        public static string HotkeyHintText => "Hotkey: Ctrl+Alt+Shift+F (Fokus) · P (Pet) · G (Click-Through) · K (Quick Bar)";

        internal static void Configure(
            Func<string> getMonitorLabel,
            Action cycleMonitor,
            Action launchDesktopBall,
            Action triggerWallClimb,
            Action toggleLaserPointer,
            Action<DesktopSnackKind> dropDesktopSnack,
            Action openSkinStudio,
            Action openRubberDuck,
            Action<int>? spawnSoapBubbles = null,
            Action? startCongaParade = null,
            Action? openQuickBar = null,
            Action? openTrophyShowcase = null)
        {
            _getMonitorLabel = getMonitorLabel;
            _cycleMonitor = cycleMonitor;
            _launchDesktopBall = launchDesktopBall;
            _triggerWallClimb = triggerWallClimb;
            _toggleLaserPointer = toggleLaserPointer;
            _dropDesktopSnack = dropDesktopSnack;
            _openSkinStudio = openSkinStudio;
            _openRubberDuck = openRubberDuck;
            _openTrophyShowcase = openTrophyShowcase;
            _spawnSoapBubbles = spawnSoapBubbles;
            _startCongaParade = startCongaParade;
            _openQuickBar = openQuickBar;
        }

        internal static void Reset()
        {
            _getMonitorLabel = null;
            _cycleMonitor = null;
            _launchDesktopBall = null;
            _triggerWallClimb = null;
            _toggleLaserPointer = null;
            _dropDesktopSnack = null;
            _openSkinStudio = null;
            _openRubberDuck = null;
            _openTrophyShowcase = null;
            _spawnSoapBubbles = null;
            _startCongaParade = null;
            _openQuickBar = null;
        }

        public static void NotifyMonitorChanged()
        {
            MonitorChanged?.Invoke(null, EventArgs.Empty);
        }

        public static void CycleMonitor()
        {
            _cycleMonitor?.Invoke();
            NotifyMonitorChanged();
        }

        public static void LaunchDesktopBall()
        {
            _launchDesktopBall?.Invoke();
        }

        public static void TriggerWallClimb()
        {
            _triggerWallClimb?.Invoke();
        }

        public static void ToggleLaserPointer()
        {
            _toggleLaserPointer?.Invoke();
        }

        public static void DropDesktopSnack(DesktopSnackKind kind)
        {
            _dropDesktopSnack?.Invoke(kind);
        }

        public static void OpenPixelSkinStudio()
        {
            _openSkinStudio?.Invoke();
        }

        public static void OpenRubberDuck()
        {
            _openRubberDuck?.Invoke();
        }

        public static void OpenTrophyShowcase()
        {
            _openTrophyShowcase?.Invoke();
        }

        public static void SpawnSoapBubbles(int count = 5)
        {
            _spawnSoapBubbles?.Invoke(count);
        }

        public static void StartCongaParade()
        {
            _startCongaParade?.Invoke();
        }

        public static void OpenQuickBar()
        {
            _openQuickBar?.Invoke();
        }
    }
}

namespace MyCodingPet.Desktop
{
    public partial class App : Application
    {
        private const string SingleInstanceMutexName = @"Local\MyCodingPet.Desktop.SingleInstance";
        private const string ActivateEventName = @"Local\MyCodingPet.Desktop.ActivateEvent";

        private Mutex? _singleInstanceMutex;
        private bool _ownsMutex;
        private EventWaitHandle? _activateEvent;
        private CancellationTokenSource? _activateCts;
        private FloatingPetWindow? _floatingPet;
        private FocusDashboardWindow? _dashboard;
        private PixelSkinStudioWindow? _skinStudio;
        private RubberDuckWindow? _rubberDuck;
        private TrophyShowcaseWindow? _trophyShowcase;
        private QuickActionBarWindow? _quickBar;
        private TrayIconService? _trayIcon;
        private GlobalHotkeyService? _hotkeys;
        private DispatcherTimer? _fullscreenCheckTimer;
        private bool _userHidFloatingPet;
        private bool _hiddenForFullscreen;
        private bool _isExiting;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            try
            {
                _singleInstanceMutex = new Mutex(initiallyOwned: true, SingleInstanceMutexName, out var createdNew);
                _ownsMutex = createdNew;
                if (!createdNew)
                {
                    try
                    {
                        using var existing = EventWaitHandle.OpenExisting(ActivateEventName);
                        existing.Set();
                    }
                    catch
                    {
                        // Ignore if first instance is still booting or shutting down.
                    }
                    Shutdown(0);
                    return;
                }

                _activateEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ActivateEventName);
                _activateCts = new CancellationTokenSource();
                var waitHandles = new WaitHandle[] { _activateEvent, _activateCts.Token.WaitHandle };
                var uiDispatcher = Dispatcher;
                var listener = new Thread(() =>
                {
                    while (true)
                    {
                        try
                        {
                            var idx = WaitHandle.WaitAny(waitHandles);
                            if (idx != 0 || _isExiting) break;
                            uiDispatcher.BeginInvoke(new Action(ShowDashboard));
                        }
                        catch
                        {
                            break;
                        }
                    }
                })
                {
                    IsBackground = true,
                    Name = "MyCodingPet.ActivateListener",
                };
                listener.Start();
            }
            catch
            {
                // Continue launching if mutex creation fails in restricted sessions.
            }

            DesktopPetStore.Initialize();
            FocusAmbienceService.Initialize();
            DesktopAwarenessService.Initialize();
            DesktopGitWatcherService.Initialize();

            _floatingPet = new FloatingPetWindow(ShowDashboard, ExitApp);
            _floatingPet.TargetMonitorChanged += OnFloatingMonitorChanged;
            if (DesktopPetStore.State.DesktopClickThrough)
            {
                _floatingPet.SetClickThrough(true);
            }

            DesktopAppHost.Configure(
                getMonitorLabel: () => _floatingPet?.CurrentMonitorLabel ?? "Monitor 1",
                cycleMonitor: () => _floatingPet?.CycleTargetMonitor(),
                launchDesktopBall: () =>
                {
                    if (_floatingPet == null || _isExiting) return;
                    if (!DesktopPetStore.State.Enabled)
                    {
                        DesktopPetStore.Mutate(s => s.Enabled = true);
                    }
                    _userHidFloatingPet = false;
                    _hiddenForFullscreen = false;
                    if (!_floatingPet.IsVisible)
                    {
                        _floatingPet.Show();
                    }
                    _floatingPet.LaunchDesktopBall();
                },
                triggerWallClimb: () =>
                {
                    if (_floatingPet == null || _isExiting) return;
                    if (!DesktopPetStore.State.Enabled)
                    {
                        DesktopPetStore.Mutate(s => s.Enabled = true);
                    }
                    _userHidFloatingPet = false;
                    _hiddenForFullscreen = false;
                    if (!_floatingPet.IsVisible)
                    {
                        _floatingPet.Show();
                    }
                    _floatingPet.TriggerWallClimb();
                },
                toggleLaserPointer: () =>
                {
                    if (_floatingPet == null || _isExiting) return;
                    if (!DesktopPetStore.State.Enabled)
                    {
                        DesktopPetStore.Mutate(s => s.Enabled = true);
                    }
                    _userHidFloatingPet = false;
                    _hiddenForFullscreen = false;
                    if (!_floatingPet.IsVisible)
                    {
                        _floatingPet.Show();
                    }
                    _floatingPet.ToggleLaserPointer();
                },
                dropDesktopSnack: kind =>
                {
                    if (_floatingPet == null || _isExiting) return;
                    if (!DesktopPetStore.State.Enabled)
                    {
                        DesktopPetStore.Mutate(s => s.Enabled = true);
                    }
                    _userHidFloatingPet = false;
                    _hiddenForFullscreen = false;
                    if (!_floatingPet.IsVisible)
                    {
                        _floatingPet.Show();
                    }
                    _floatingPet.DropDesktopSnack(kind);
                },
                openSkinStudio: OpenPixelSkinStudio,
                openRubberDuck: OpenRubberDuck,
                spawnSoapBubbles: count =>
                {
                    if (_floatingPet == null || _isExiting) return;
                    if (!DesktopPetStore.State.Enabled) DesktopPetStore.Mutate(s => s.Enabled = true);
                    _userHidFloatingPet = false;
                    _hiddenForFullscreen = false;
                    if (!_floatingPet.IsVisible) _floatingPet.Show();
                    _floatingPet.SpawnSoapBubbles(count);
                },
                startCongaParade: () =>
                {
                    if (_floatingPet == null || _isExiting) return;
                    if (!DesktopPetStore.State.Enabled) DesktopPetStore.Mutate(s => s.Enabled = true);
                    _userHidFloatingPet = false;
                    _hiddenForFullscreen = false;
                    if (!_floatingPet.IsVisible) _floatingPet.Show();
                    _floatingPet.StartCongaParade();
                },
                openQuickBar: OpenQuickActionBar,
                openTrophyShowcase: OpenTrophyShowcase);

            _dashboard = new FocusDashboardWindow(ToggleFloatingPet, IsFloatingPetVisible);
            _dashboard.Topmost = DesktopPetStore.State.DesktopAlwaysOnTop;
            MainWindow = _dashboard;

            _trayIcon = new TrayIconService(
                onOpenDashboard: ShowDashboard,
                onToggleFloatingPet: ToggleFloatingPet,
                isFloatingPetVisible: IsFloatingPetVisible,
                onToggleClickThrough: ToggleClickThrough,
                isClickThrough: IsClickThrough,
                onExitApp: ExitApp);

            _hotkeys = new GlobalHotkeyService(
                onToggleFocus: ToggleFocusFromHotkey,
                onToggleFloatingPet: ToggleFloatingPet,
                onToggleClickThrough: ToggleClickThrough,
                onOpenQuickBar: OpenQuickActionBar);

            _fullscreenCheckTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            _fullscreenCheckTimer.Tick += OnFullscreenCheckTick;
            _fullscreenCheckTimer.Start();

            DesktopPetStore.Changed += OnStoreChanged;

            if (DesktopPetStore.State.Enabled)
            {
                _floatingPet.Show();
            }

            var startMinimized = false;
            if (e.Args != null)
            {
                for (var i = 0; i < e.Args.Length; i++)
                {
                    var arg = e.Args[i];
                    if (string.Equals(arg, "--minimized", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(arg, "--tray", StringComparison.OrdinalIgnoreCase))
                    {
                        startMinimized = true;
                        break;
                    }
                }
            }

            if (!startMinimized)
            {
                ShowDashboard();
            }
        }

        private void OnFullscreenCheckTick(object? sender, EventArgs e)
        {
            if (_floatingPet == null || _isExiting) return;

            if (!DesktopPetStore.State.Enabled || _userHidFloatingPet)
            {
                _hiddenForFullscreen = false;
                return;
            }

            if (!DesktopPetStore.State.DesktopHideInFullscreen)
            {
                if (_hiddenForFullscreen)
                {
                    _hiddenForFullscreen = false;
                    if (!_floatingPet.IsVisible) _floatingPet.Show();
                }
                return;
            }

            var isFullscreen = SystemActivityService.IsFullscreenOrPresentationActive();
            if (isFullscreen && !_hiddenForFullscreen)
            {
                _hiddenForFullscreen = true;
                if (_floatingPet.IsVisible) _floatingPet.Hide();
            }
            else if (!isFullscreen && _hiddenForFullscreen)
            {
                _hiddenForFullscreen = false;
                if (!_floatingPet.IsVisible) _floatingPet.Show();
            }
        }

        private void OpenPixelSkinStudio()
        {
            if (_isExiting) return;
            if (_skinStudio != null && _skinStudio.IsLoaded)
            {
                if (!_skinStudio.IsVisible) _skinStudio.Show();
                _skinStudio.Activate();
                return;
            }

            _skinStudio = new PixelSkinStudioWindow();
            _skinStudio.Closed += (_, _) => _skinStudio = null;
            if (_dashboard != null && _dashboard.IsVisible)
            {
                _skinStudio.Owner = _dashboard;
            }
            _skinStudio.Show();
        }

        private void OpenTrophyShowcase()
        {
            if (_isExiting) return;
            if (_trophyShowcase != null && _trophyShowcase.IsLoaded)
            {
                if (!_trophyShowcase.IsVisible) _trophyShowcase.Show();
                _trophyShowcase.Activate();
                return;
            }

            _trophyShowcase = new TrophyShowcaseWindow();
            _trophyShowcase.Closed += (_, _) => _trophyShowcase = null;
            if (_dashboard != null && _dashboard.IsVisible)
            {
                _trophyShowcase.Owner = _dashboard;
            }
            _trophyShowcase.Show();
        }

        private void OpenRubberDuck()
        {
            if (_isExiting) return;
            if (_rubberDuck != null && _rubberDuck.IsLoaded)
            {
                if (!_rubberDuck.IsVisible) _rubberDuck.Show();
                _rubberDuck.Activate();
                return;
            }

            _rubberDuck = new RubberDuckWindow();
            _rubberDuck.Closed += (_, _) => _rubberDuck = null;
            if (_dashboard != null && _dashboard.IsVisible)
            {
                _rubberDuck.Owner = _dashboard;
            }
            _rubberDuck.Show();
        }

        private void OpenQuickActionBar()
        {
            if (_isExiting) return;
            if (_quickBar != null && _quickBar.IsLoaded)
            {
                _quickBar.Close();
                _quickBar = null;
                return;
            }

            _quickBar = new QuickActionBarWindow(ShowDashboard, ToggleFocusFromHotkey);
            _quickBar.Closed += (_, _) => _quickBar = null;
            _quickBar.ShowNearCursor();
        }

        private void ToggleFocusFromHotkey()
        {
            if (_isExiting) return;

            switch (DesktopPetStore.FocusPhase)
            {
                case FocusPhase.Idle:
                    DesktopPetStore.StartFocus();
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

        private void ShowDashboard()
        {
            if (_dashboard == null || _isExiting) return;

            if (!_dashboard.IsVisible)
            {
                _dashboard.Show();
            }

            if (_dashboard.WindowState == WindowState.Minimized)
            {
                _dashboard.WindowState = WindowState.Normal;
            }

            _dashboard.Activate();
        }

        private void OnFloatingMonitorChanged(object? sender, EventArgs e)
        {
            DesktopAppHost.NotifyMonitorChanged();
        }

        private void OnStoreChanged(object? sender, EventArgs e)
        {
            if (_floatingPet == null || _isExiting) return;

            if (!DesktopPetStore.State.Enabled)
            {
                if (_floatingPet.IsVisible)
                {
                    _floatingPet.Hide();
                }
            }
            else if (!_userHidFloatingPet && !_floatingPet.IsVisible)
            {
                _floatingPet.Show();
            }
        }

        private bool IsFloatingPetVisible()
        {
            return _floatingPet != null && _floatingPet.IsVisible && DesktopPetStore.State.Enabled;
        }

        private void ToggleFloatingPet()
        {
            if (_floatingPet == null || _isExiting) return;

            if (IsFloatingPetVisible())
            {
                _userHidFloatingPet = true;
                _floatingPet.Hide();
            }
            else
            {
                _userHidFloatingPet = false;
                if (!DesktopPetStore.State.Enabled)
                {
                    DesktopPetStore.Mutate(s => s.Enabled = true);
                }

                if (!_floatingPet.IsVisible)
                {
                    _floatingPet.Show();
                }
            }

            _trayIcon?.UpdateTooltip();
        }

        private bool IsClickThrough()
        {
            return _floatingPet?.IsClickThrough ?? false;
        }

        private void ToggleClickThrough()
        {
            if (_floatingPet == null || _isExiting) return;
            var next = !_floatingPet.IsClickThrough;
            _floatingPet.SetClickThrough(next);
            DesktopPetStore.Mutate(s => s.DesktopClickThrough = next);
        }

        private void ExitApp()
        {
            if (_isExiting) return;
            _isExiting = true;

            if (_dashboard != null)
            {
                _dashboard.AllowClose = true;
            }

            Shutdown();
        }

        protected override void OnExit(ExitEventArgs e)
        {
            _isExiting = true;
            DesktopPetStore.Changed -= OnStoreChanged;

            if (_fullscreenCheckTimer != null)
            {
                _fullscreenCheckTimer.Stop();
                _fullscreenCheckTimer.Tick -= OnFullscreenCheckTick;
                _fullscreenCheckTimer = null;
            }

            try
            {
                _activateCts?.Cancel();
                _activateCts?.Dispose();
                _activateCts = null;
                _activateEvent?.Dispose();
                _activateEvent = null;
            }
            catch
            {
                // Ignore activation listener teardown errors.
            }

            try
            {
                if (_skinStudio != null && _skinStudio.IsLoaded)
                {
                    _skinStudio.Close();
                }
            }
            catch
            {
                // Ignore skin studio close errors.
            }

            try
            {
                if (_rubberDuck != null && _rubberDuck.IsLoaded)
                {
                    _rubberDuck.Close();
                }
                if (_quickBar != null && _quickBar.IsLoaded)
                {
                    _quickBar.Close();
                }
                if (_trophyShowcase != null && _trophyShowcase.IsLoaded)
                {
                    _trophyShowcase.Close();
                }
            }
            catch
            {
                // Ignore rubber duck window close errors.
            }

            _hotkeys?.Dispose();
            _hotkeys = null;

            DesktopGitWatcherService.Shutdown();
            DesktopAwarenessService.Shutdown();
            FocusAmbienceService.Shutdown();
            DesktopAppHost.Reset();

            try
            {
                if (_dashboard != null)
                {
                    _dashboard.AllowClose = true;
                    if (_dashboard.IsLoaded)
                    {
                        _dashboard.Close();
                    }
                }
            }
            catch
            {
                // Ignore window close errors during shutdown.
            }

            try
            {
                if (_floatingPet != null)
                {
                    _floatingPet.TargetMonitorChanged -= OnFloatingMonitorChanged;
                    if (_floatingPet.IsLoaded)
                    {
                        _floatingPet.Close();
                    }
                }
            }
            catch
            {
                // Ignore overlay close errors during shutdown.
            }

            _trayIcon?.Dispose();
            _trayIcon = null;

            DesktopPetStore.Shutdown();

            if (_singleInstanceMutex != null)
            {
                try
                {
                    if (_ownsMutex)
                    {
                        _singleInstanceMutex.ReleaseMutex();
                    }
                }
                catch
                {
                    // Ignore mutex release errors.
                }

                _singleInstanceMutex.Dispose();
                _singleInstanceMutex = null;
                _ownsMutex = false;
            }

            base.OnExit(e);
        }
    }
}
