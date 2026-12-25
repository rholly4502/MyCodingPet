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

            var targetW = ActualWidth > 20 ? ActualWidth : 480;
            var targetH = ActualHeight > 20 ? ActualHeight : 96;

            Left = Math.Max(screen.Left + 8, Math.Min(screen.Right - targetW - 8, pt.X - targetW * 0.5));
            Top = Math.Max(screen.Top + 8, Math.Min(screen.Bottom - targetH - 8, pt.Y - targetH - 12));

            var sp = (PetSpecies)DesktopPetStore.State.Species;
            var name = string.IsNullOrWhiteSpace(DesktopPetStore.State.Name)
                ? PetNames.DefaultName(sp)
                : DesktopPetStore.State.Name;
            HeaderText.Text = $"{PetNames.Emoji(sp)} {name} · Quick Bar (Ctrl+Alt+Shift+K · Esc tutup)";

            Show();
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
