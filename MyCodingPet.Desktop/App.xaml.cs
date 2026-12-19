using System;
using System.Threading;
using System.Windows;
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

        public static event EventHandler? MonitorChanged;

        public static string CurrentMonitorLabel => _getMonitorLabel?.Invoke() ?? "Monitor 1";

        public static string HotkeyHintText => "Hotkey: Ctrl+Alt+Shift+F (Fokus) · P (Pet) · G (Click-Through)";

        internal static void Configure(
            Func<string> getMonitorLabel,
            Action cycleMonitor,
            Action launchDesktopBall)
        {
            _getMonitorLabel = getMonitorLabel;
            _cycleMonitor = cycleMonitor;
            _launchDesktopBall = launchDesktopBall;
        }

        internal static void Reset()
        {
            _getMonitorLabel = null;
            _cycleMonitor = null;
            _launchDesktopBall = null;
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
    }
}

namespace MyCodingPet.Desktop
{
    public partial class App : Application
    {
        private const string SingleInstanceMutexName = @"Local\MyCodingPet.Desktop.SingleInstance";

        private Mutex? _singleInstanceMutex;
        private bool _ownsMutex;
        private FloatingPetWindow? _floatingPet;
        private FocusDashboardWindow? _dashboard;
        private TrayIconService? _trayIcon;
        private GlobalHotkeyService? _hotkeys;
        private bool _userHidFloatingPet;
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
                    MessageBox.Show(
                        "MyCodingPet Desktop sudah berjalan di system tray (pojok kanan bawah taskbar).\nKlik dua kali ikon tray untuk membuka Focus Studio.",
                        "MyCodingPet Desktop",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                    Shutdown(0);
                    return;
                }
            }
            catch
            {
                // Continue launching if mutex creation fails in restricted sessions.
            }

            DesktopPetStore.Initialize();
            FocusAmbienceService.Initialize();

            _floatingPet = new FloatingPetWindow(ShowDashboard, ExitApp);
            _floatingPet.TargetMonitorChanged += OnFloatingMonitorChanged;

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
                    if (!_floatingPet.IsVisible)
                    {
                        _floatingPet.Show();
                    }
                    _floatingPet.LaunchDesktopBall();
                });

            _dashboard = new FocusDashboardWindow(ToggleFloatingPet, IsFloatingPetVisible);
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
                onToggleClickThrough: ToggleClickThrough);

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
            _floatingPet.SetClickThrough(!_floatingPet.IsClickThrough);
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

            _hotkeys?.Dispose();
            _hotkeys = null;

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
