using System;
using System.Windows;
using System.Windows.Input;
using MyCodingPet.Desktop.Services;
using MyCodingPet.Services;

namespace MyCodingPet.Desktop.Windows
{
    public partial class QuickActionBarWindow : Window
    {
        private readonly Action _openDashboard;
        private readonly Action _toggleFocus;
        private bool _closing;

        public QuickActionBarWindow(Action openDashboard, Action toggleFocus)
        {
            InitializeComponent();
            _openDashboard = openDashboard;
            _toggleFocus = toggleFocus;
        }

        public void ShowNearCursor()
        {
            var pt = System.Windows.Forms.Cursor.Position;
            var screen = System.Windows.Forms.Screen.FromPoint(pt).WorkingArea;

            var sp = (PetSpecies)DesktopPetStore.State.Species;
            var name = string.IsNullOrWhiteSpace(DesktopPetStore.State.Name)
                ? PetNames.DefaultName(sp)
                : DesktopPetStore.State.Name;
            HeaderText.Text = $"{PetNames.Emoji(sp)} {name} · Quick Bar (Ctrl+Alt+Shift+K · Esc tutup)";

            // Position roughly first so Windows chooses the right monitor/DPI before final clamp
            Left = pt.X - 240;
            Top = pt.Y - 110;
            Show();
            UpdateLayout();

            double scaleX = 1.0;
            double scaleY = 1.0;
            try
            {
                var source = PresentationSource.FromVisual(this);
                if (source?.CompositionTarget != null)
                {
                    var m = source.CompositionTarget.TransformToDevice;
                    if (m.M11 > 0.1) scaleX = m.M11;
                    if (m.M22 > 0.1) scaleY = m.M22;
                }
                else
                {
                    var dpi = System.Windows.Media.VisualTreeHelper.GetDpi(this);
                    if (dpi.DpiScaleX > 0.1) scaleX = dpi.DpiScaleX;
                    if (dpi.DpiScaleY > 0.1) scaleY = dpi.DpiScaleY;
                }
            }
            catch
            {
                // Fallback to 1.0 DPI scale if visual handle unavailable.
            }

            var cursorX = pt.X / scaleX;
            var cursorY = pt.Y / scaleY;
            var areaLeft = screen.Left / scaleX;
            var areaTop = screen.Top / scaleY;
            var areaRight = screen.Right / scaleX;
            var areaBottom = screen.Bottom / scaleY;

            var targetW = ActualWidth > 20 ? ActualWidth : 480;
            var targetH = ActualHeight > 20 ? ActualHeight : 96;

            Left = Math.Max(areaLeft + 8, Math.Min(areaRight - targetW - 8, cursorX - targetW * 0.5));
            Top = Math.Max(areaTop + 8, Math.Min(areaBottom - targetH - 8, cursorY - targetH - 12));
            Activate();
        }

        private void SafeClose()
        {
            if (_closing) return;
            _closing = true;
            Close();
        }

        private void OnWindowKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                SafeClose();
            }
        }

        private void OnWindowDeactivated(object? sender, EventArgs e)
        {
            SafeClose();
        }

        private void Close_Click(object sender, RoutedEventArgs e) => SafeClose();

        private void Snack_Click(object sender, RoutedEventArgs e)
        {
            var kinds = new[] { DesktopSnackKind.Cookie, DesktopSnackKind.Fish, DesktopSnackKind.Coffee };
            var pick = kinds[Math.Abs(Environment.TickCount) % kinds.Length];
            DesktopAppHost.DropDesktopSnack(pick);
            SafeClose();
        }

        private void Laser_Click(object sender, RoutedEventArgs e)
        {
            DesktopAppHost.ToggleLaserPointer();
            SafeClose();
        }

        private void Climb_Click(object sender, RoutedEventArgs e)
        {
            DesktopAppHost.TriggerWallClimb();
            SafeClose();
        }

        private void Bubble_Click(object sender, RoutedEventArgs e)
        {
            DesktopAppHost.SpawnSoapBubbles(6);
            SafeClose();
        }

        private void Conga_Click(object sender, RoutedEventArgs e)
        {
            DesktopAppHost.StartCongaParade();
            SafeClose();
        }

        private void Focus_Click(object sender, RoutedEventArgs e)
        {
            _toggleFocus();
            SafeClose();
        }

        private void Duck_Click(object sender, RoutedEventArgs e)
        {
            DesktopAppHost.OpenRubberDuck();
            SafeClose();
        }

        private void PresetDeep_Click(object sender, RoutedEventArgs e)
        {
            DesktopPetStore.ApplyDeskPreset(DeskPresetMode.DeepWork);
            SafeClose();
        }

        private void PresetPlay_Click(object sender, RoutedEventArgs e)
        {
            DesktopPetStore.ApplyDeskPreset(DeskPresetMode.Playtime);
            SafeClose();
        }

        private void PresetLight_Click(object sender, RoutedEventArgs e)
        {
            DesktopPetStore.ApplyDeskPreset(DeskPresetMode.UltraLight);
            SafeClose();
        }

        private void Box_Click(object sender, RoutedEventArgs e)
        {
            DesktopPetStore.Mutate(s => s.DesktopCardboardBoxEnabled = !s.DesktopCardboardBoxEnabled);
            SafeClose();
        }

        private void Studio_Click(object sender, RoutedEventArgs e)
        {
            _openDashboard();
            SafeClose();
        }
    }
}
