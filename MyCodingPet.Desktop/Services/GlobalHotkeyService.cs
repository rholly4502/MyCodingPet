using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace MyCodingPet.Desktop.Services
{
    /// <summary>
    /// Registers optional global Win32 hotkeys on a lightweight message-only HwndSource:
    /// - Ctrl+Alt+Shift+F: Toggle Focus state (Start / Pause / Resume / Break / Skip)
    /// - Ctrl+Alt+Shift+P: Toggle Floating Pet visibility
    /// - Ctrl+Alt+Shift+G: Toggle Floating Pet click-through mode
    /// Gracefully ignores individual hotkey conflicts and cleanly unregisters all IDs on Dispose.
    /// </summary>
    internal sealed class GlobalHotkeyService : IDisposable
    {
        private const int WmHotKey = 0x0312;
        private const uint ModAlt = 0x0001;
        private const uint ModControl = 0x0002;
        private const uint ModShift = 0x0004;
        private const uint ModNoRepeat = 0x4000;

        private const uint VkF = 0x46;
        private const uint VkP = 0x50;
        private const uint VkG = 0x47;
        private const uint VkK = 0x4B;

        private const int HotkeyFocusId = 0x5101;
        private const int HotkeyTogglePetId = 0x5102;
        private const int HotkeyClickThroughId = 0x5103;
        private const int HotkeyQuickBarId = 0x5104;

        private static readonly IntPtr HwndMessage = new IntPtr(-3);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        private readonly Action _onToggleFocus;
        private readonly Action _onToggleFloatingPet;
        private readonly Action _onToggleClickThrough;
        private readonly Action? _onOpenQuickBar;
        private readonly List<int> _registeredIds = new List<int>(4);

        private HwndSource? _hwndSource;
        private bool _disposed;

        public GlobalHotkeyService(
            Action onToggleFocus,
            Action onToggleFloatingPet,
            Action onToggleClickThrough,
            Action? onOpenQuickBar = null)
        {
            _onToggleFocus = onToggleFocus ?? throw new ArgumentNullException(nameof(onToggleFocus));
            _onToggleFloatingPet = onToggleFloatingPet ?? throw new ArgumentNullException(nameof(onToggleFloatingPet));
            _onToggleClickThrough = onToggleClickThrough ?? throw new ArgumentNullException(nameof(onToggleClickThrough));
            _onOpenQuickBar = onOpenQuickBar;

            InitializeMessageWindow();
        }

        private void InitializeMessageWindow()
        {
            try
            {
                var parameters = new HwndSourceParameters("MyCodingPetDesktopHotkeys")
                {
                    Width = 0,
                    Height = 0,
                    PositionX = 0,
                    PositionY = 0,
                    WindowStyle = 0,
                    ParentWindow = HwndMessage,
                };

                _hwndSource = new HwndSource(parameters);
                _hwndSource.AddHook(WndProc);

                const uint modifiers = ModControl | ModAlt | ModShift | ModNoRepeat;
                TryRegister(HotkeyFocusId, modifiers, VkF);
                TryRegister(HotkeyTogglePetId, modifiers, VkP);
                TryRegister(HotkeyClickThroughId, modifiers, VkG);
                if (_onOpenQuickBar != null)
                {
                    TryRegister(HotkeyQuickBarId, modifiers, VkK);
                }
            }
            catch
            {
                // Non-fatal if Win32 message-only window cannot be created in restricted sessions.
            }
        }

        private void TryRegister(int id, uint modifiers, uint vk)
        {
            if (_hwndSource == null || _hwndSource.Handle == IntPtr.Zero) return;

            try
            {
                if (RegisterHotKey(_hwndSource.Handle, id, modifiers, vk))
                {
                    _registeredIds.Add(id);
                }
            }
            catch
            {
                // Ignore hotkey registration conflicts with other applications.
            }
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WmHotKey && !_disposed)
            {
                switch (wParam.ToInt32())
                {
                    case HotkeyFocusId:
                        _onToggleFocus();
                        handled = true;
                        break;

                    case HotkeyTogglePetId:
                        _onToggleFloatingPet();
                        handled = true;
                        break;

                    case HotkeyClickThroughId:
                        _onToggleClickThrough();
                        handled = true;
                        break;

                    case HotkeyQuickBarId:
                        _onOpenQuickBar?.Invoke();
                        handled = true;
                        break;
                }
            }

            return IntPtr.Zero;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            var source = _hwndSource;
            _hwndSource = null;

            if (source != null)
            {
                var handle = source.Handle;
                for (var i = 0; i < _registeredIds.Count; i++)
                {
                    try
                    {
                        if (handle != IntPtr.Zero)
                        {
                            UnregisterHotKey(handle, _registeredIds[i]);
                        }
                    }
                    catch
                    {
                        // Ignore cleanup errors during shutdown.
                    }
                }
                _registeredIds.Clear();

                try
                {
                    source.RemoveHook(WndProc);
                    source.Dispose();
                }
                catch
                {
                    // Ignore HwndSource disposal errors.
                }
            }
        }
    }
}
