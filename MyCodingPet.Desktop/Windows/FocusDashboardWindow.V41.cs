using System;
using System.Text;
using System.Windows;
using MyCodingPet.Desktop.Services;
using MyCodingPet.Services;

namespace MyCodingPet.Desktop.Windows
{
    /// <summary>
    /// v4.1 FocusDashboardWindow handlers:
    /// Desk Presets, Toybox v2 (Cardboard Box, Bubbles, Conga Parade),
    /// Dual Ambience Layer 2, Night Glow, opt-in System Vitals, and Sticky Reminders.
    /// </summary>
    public partial class FocusDashboardWindow
    {
        private bool _updatingSecAmbienceSlider;

        private void RefreshV41Controls()
        {
            if (CardboardBoxButton == null) return;

            var state = DesktopPetStore.State;
            CardboardBoxButton.Content = state.DesktopCardboardBoxEnabled ? "📦 Kardus: ON" : "📦 Kardus: OFF";
            NightGlowButton.Content = state.DesktopNightGlowEnabled ? "🌙 Glow: ON" : "🌙 Glow: OFF";
            SystemVitalsButton.Content = state.DesktopSystemVitalsEnabled ? "💻 CPU: ON" : "💻 CPU: OFF";

            SecondaryAmbienceButton.Content = $"🎵 Layer2: {FocusAmbienceService.SecondaryModeLabel}";
            _updatingSecAmbienceSlider = true;
            try
            {
                SecondaryAmbienceVolumeSlider.Value = FocusAmbienceService.SecondaryVolumePercent;
                SecondaryAmbienceVolumeText.Text = $"{FocusAmbienceService.SecondaryVolumePercent}%";
            }
            finally
            {
                _updatingSecAmbienceSlider = false;
            }

            if (state.PetReminders == null || state.PetReminders.Count == 0)
            {
                RemindersSummaryText.Text = "Belum ada pengingat aktif.";
            }
            else
            {
                var nowUtc = DateTime.UtcNow;
                var sb = new StringBuilder();
                var shown = 0;
                for (var i = 0; i < state.PetReminders.Count && shown < 4; i++)
                {
                    var r = state.PetReminders[i];
                    if (r == null || r.Fired) continue;
                    if (shown > 0) sb.Append(" · ");
                    sb.Append($"{r.Message} ({V41FeaturesLogic.FormatReminderRemaining(r, nowUtc)})");
                    shown++;
                }
                RemindersSummaryText.Text = shown > 0 ? sb.ToString() : "Belum ada pengingat aktif.";
            }
        }

        private void PresetDeepWork_Click(object sender, RoutedEventArgs e)
        {
            DesktopPetStore.ApplyDeskPreset(DeskPresetMode.DeepWork);
            SetSpeech("Preset 🎯 Deep Work aktif! Fokus tenang, click-through ON, dan ambience menyala.");
        }

        private void PresetPlaytime_Click(object sender, RoutedEventArgs e)
        {
            DesktopPetStore.ApplyDeskPreset(DeskPresetMode.Playtime);
            SetSpeech("Preset 🎉 Playtime aktif! Party 6 pet, trampolin, & kardus cozy siap!");
        }

        private void PresetUltraLight_Click(object sender, RoutedEventArgs e)
        {
            DesktopPetStore.ApplyDeskPreset(DeskPresetMode.UltraLight);
            SetSpeech("Preset 🔋 Ultra-Light aktif! 1 pet mode hemat CPU, cuaca & ambience dimatikan.");
        }

        private void CardboardBoxButton_Click(object sender, RoutedEventArgs e)
        {
            DesktopPetStore.Mutate(s => s.DesktopCardboardBoxEnabled = !s.DesktopCardboardBoxEnabled);
            SetSpeech(DesktopPetStore.State.DesktopCardboardBoxEnabled
                ? "Kardus Cozy ditaruh di taskbar! Klik kardusnya untuk panggil pet ngintip 📦"
                : "Kardus Cozy disimpan.");
        }

        private void SpawnBubblesButton_Click(object sender, RoutedEventArgs e)
        {
            DesktopAppHost.SpawnSoapBubbles(6);
            SetSpeech("Gelembung sabun ditiup! Klik gelembungnya untuk pecahkan (+2 XP, +1 🪙) 🫧");
        }

        private void StartCongaButton_Click(object sender, RoutedEventArgs e)
        {
            if (DesktopPetStore.State.GetActiveParty().Count < 2)
            {
                SetSpeech("Tambahkan minimal 2 pet di Party untuk mulai Conga Parade 🚂");
                return;
            }
            DesktopAppHost.StartCongaParade();
            SetSpeech("🚂 Conga Parade dimulai! Semua pet berbaris mengikuti leader!");
        }

        private void SecondaryAmbienceButton_Click(object sender, RoutedEventArgs e)
        {
            var next = FocusAmbienceService.CycleSecondaryMode();
            RefreshV41Controls();
            SetSpeech(next == FocusAmbienceMode.Off
                ? "Ambience Layer 2 dimatikan."
                : $"Ambience Layer 2: {FocusAmbienceService.SecondaryModeLabel} 🎶");
        }

        private void SecondaryAmbienceVolumeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_updatingSecAmbienceSlider || SecondaryAmbienceVolumeText == null) return;
            var pct = (int)Math.Round(e.NewValue);
            SecondaryAmbienceVolumeText.Text = $"{pct}%";
            FocusAmbienceService.SetSecondaryVolumePercent(pct);
        }

        private void NightGlowButton_Click(object sender, RoutedEventArgs e)
        {
            DesktopPetStore.Mutate(s => s.DesktopNightGlowEnabled = !s.DesktopNightGlowEnabled);
            SetSpeech(DesktopPetStore.State.DesktopNightGlowEnabled
                ? "Night Glow aktif! Boo, Volty, & Byte bersinar lembut saat malam hari 🌙✨"
                : "Night Glow dimatikan.");
        }

        private void SystemVitalsButton_Click(object sender, RoutedEventArgs e)
        {
            DesktopPetStore.Mutate(s => s.DesktopSystemVitalsEnabled = !s.DesktopSystemVitalsEnabled);
            SetSpeech(DesktopPetStore.State.DesktopSystemVitalsEnabled
                ? "Pantau CPU offline aktif! Pet menyemangati jika beban CPU > 85% 💻"
                : "Pantau CPU dimatikan.");
        }

        private void AddReminderButton_Click(object sender, RoutedEventArgs e)
        {
            var msg = (ReminderMessageBox.Text ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(msg))
            {
                SetSpeech("Tulis pesan pengingat dulu ya! Contoh: Standup / Cek PR ⏰");
                return;
            }

            if (!int.TryParse((ReminderMinutesBox.Text ?? string.Empty).Trim(), out var minutes))
            {
                minutes = 15;
            }
            minutes = Math.Max(1, Math.Min(1440, minutes));

            DesktopPetStore.AddReminder(minutes, msg);
            ReminderMessageBox.Text = string.Empty;
            RefreshV41Controls();
            SetSpeech($"⏰ Pengingat disimpan: \"{msg}\" ({minutes} menit dari sekarang)!");
        }

        private void ClearRemindersButton_Click(object sender, RoutedEventArgs e)
        {
            DesktopPetStore.ClearAllReminders();
            RefreshV41Controls();
            SetSpeech("🗑 Semua pengingat aktif dibersihkan.");
        }
    }
}
