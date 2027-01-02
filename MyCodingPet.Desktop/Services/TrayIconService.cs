using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using MyCodingPet.Services;

namespace MyCodingPet.Desktop.Services
{
    /// <summary>
    /// Windows system tray icon and dynamic context menu for MyCodingPet Desktop.
    /// Shows live pet name + Focus timer tooltip, semantic FocusPhase status dot on the tray icon,
    /// tray balloon notifications when Focus or Break finishes, and quick controls for Focus Studio,
    /// Floating Pet, Click-Through, Focus session, Ambience, Startup, and Exit.
    /// </summary>
    internal sealed class TrayIconService : IDisposable
    {
        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DestroyIcon(IntPtr hIcon);

        private readonly Action _onOpenDashboard;
        private readonly Action _onToggleFloatingPet;
        private readonly Func<bool> _isFloatingPetVisible;
        private readonly Action _onToggleClickThrough;
        private readonly Func<bool> _isClickThrough;
        private readonly Action _onExitApp;

        private readonly Bitmap _baseIconBitmap;
        private readonly ContextMenuStrip _menu;
        private readonly Font _boldMenuFont;
        private readonly NotifyIcon _notifyIcon;

        private Icon? _currentIcon;
        private FocusPhase _renderedPhase = (FocusPhase)(-1);
        private bool _disposed;

        public TrayIconService(
            Action onOpenDashboard,
            Action onToggleFloatingPet,
            Func<bool> isFloatingPetVisible,
            Action onToggleClickThrough,
            Func<bool> isClickThrough,
            Action onExitApp)
        {
            _onOpenDashboard = onOpenDashboard ?? throw new ArgumentNullException(nameof(onOpenDashboard));
            _onToggleFloatingPet = onToggleFloatingPet ?? throw new ArgumentNullException(nameof(onToggleFloatingPet));
            _isFloatingPetVisible = isFloatingPetVisible ?? throw new ArgumentNullException(nameof(isFloatingPetVisible));
            _onToggleClickThrough = onToggleClickThrough ?? throw new ArgumentNullException(nameof(onToggleClickThrough));
            _isClickThrough = isClickThrough ?? throw new ArgumentNullException(nameof(isClickThrough));
            _onExitApp = onExitApp ?? throw new ArgumentNullException(nameof(onExitApp));

            _baseIconBitmap = LoadBaseIconBitmap();
            _menu = new ContextMenuStrip();
            _boldMenuFont = new Font(_menu.Font, FontStyle.Bold);
            _menu.Opening += OnMenuOpening;

            _notifyIcon = new NotifyIcon
            {
                ContextMenuStrip = _menu,
                Visible = false,
            };
            UpdatePhaseIcon(DesktopPetStore.FocusPhase);
            _notifyIcon.Visible = true;
            _notifyIcon.DoubleClick += OnTrayDoubleClick;
            _notifyIcon.BalloonTipClicked += OnBalloonTipClicked;

            DesktopPetStore.Changed += OnStoreChanged;
            DesktopPetStore.FocusStateChanged += OnFocusStateChanged;

            UpdateTooltip();
        }

        private void OnTrayDoubleClick(object? sender, EventArgs e)
        {
            if (_disposed) return;
            _onOpenDashboard();
        }

        private void OnBalloonTipClicked(object? sender, EventArgs e)
        {
            if (_disposed) return;
            _onOpenDashboard();
        }

        private void OnStoreChanged(object? sender, EventArgs e)
        {
            UpdateTooltip();
        }

        private void OnFocusStateChanged(object? sender, DesktopFocusEventArgs e)
        {
            UpdateTooltip();
            UpdatePhaseIcon(e.Snapshot.Phase);

            if (_disposed || DesktopPetStore.State.FocusShieldEnabled)
            {
                return;
            }

            if (e.SessionCompleted)
            {
                var title = e.LeveledUp
                    ? "🍅 Sesi Fokus Selesai · LEVEL UP!"
                    : "🍅 Sesi Fokus Selesai!";
                var body = !string.IsNullOrWhiteSpace(e.Announcement)
                    ? e.Announcement
                    : "Sesi fokus tuntas! Klik untuk membuka Focus Studio.";
                ShowBalloon(title, body);
            }
            else if (e.BreakFinished)
            {
                var body = !string.IsNullOrWhiteSpace(e.Announcement)
                    ? e.Announcement
                    : "Istirahat selesai — siap memulai sesi fokus baru!";
                ShowBalloon("☕ Istirahat Selesai", body);
            }
        }

        private void ShowBalloon(string title, string body)
        {
            if (_disposed) return;
            try
            {
                _notifyIcon.ShowBalloonTip(4000, title, body, ToolTipIcon.Info);
            }
            catch
            {
                // Ignore balloon notification errors on restricted shells.
            }
        }

        private void OnMenuOpening(object? sender, CancelEventArgs e)
        {
            if (_disposed) return;
            RebuildMenu();
        }

        private void RebuildMenu()
        {
            for (var i = _menu.Items.Count - 1; i >= 0; i--)
            {
                var old = _menu.Items[i];
                _menu.Items.RemoveAt(i);
                old.Dispose();
            }

            var state = DesktopPetStore.State;
            var snap = DesktopPetStore.FocusSnapshot;
            var petName = string.IsNullOrWhiteSpace(state.Name)
                ? PetNames.DefaultName((PetSpecies)state.Species)
                : state.Name;

            var openItem = new ToolStripMenuItem($"🖥 Buka Focus Studio ({petName})")
            {
                Font = _boldMenuFont,
            };
            openItem.Click += (_, _) => _onOpenDashboard();
            _menu.Items.Add(openItem);

            var showcaseItem = new ToolStripMenuItem("🏆 Trophy & Wardrobe");
            showcaseItem.Click += (_, _) => DesktopAppHost.OpenTrophyShowcase();
            _menu.Items.Add(showcaseItem);

            _menu.Items.Add(new ToolStripSeparator());

            var togglePetItem = new ToolStripMenuItem("🐾 Tampilkan Floating Pet")
            {
                Checked = _isFloatingPetVisible(),
                CheckOnClick = false,
            };
            togglePetItem.Click += (_, _) => _onToggleFloatingPet();
            _menu.Items.Add(togglePetItem);

            var clickThroughItem = new ToolStripMenuItem("👻 Click-Through (Tembus Klik)")
            {
                Checked = _isClickThrough(),
                CheckOnClick = false,
            };
            clickThroughItem.Click += (_, _) => _onToggleClickThrough();
            _menu.Items.Add(clickThroughItem);

            var ambienceMenu = new ToolStripMenuItem($"🌧 Ambience: {FocusAmbienceService.ModeLabel}");
            var ambModes = new[]
            {
                (FocusAmbienceMode.Off, "OFF"),
                (FocusAmbienceMode.BrownNoise, "Brown Noise"),
                (FocusAmbienceMode.SoftRain, "Soft Rain"),
                (FocusAmbienceMode.CozyFireplace, "Cozy Fireplace"),
                (FocusAmbienceMode.SoftLoFiHum, "Soft Lo-Fi Hum"),
            };
            for (var i = 0; i < ambModes.Length; i++)
            {
                var (mode, label) = ambModes[i];
                var item = new ToolStripMenuItem(label)
                {
                    Checked = FocusAmbienceService.Mode == mode,
                };
                item.Click += (_, _) => FocusAmbienceService.SetMode(mode);
                ambienceMenu.DropDownItems.Add(item);
            }
            _menu.Items.Add(ambienceMenu);

            var weatherSnap = DesktopWeatherService.GetCurrentSnapshot();
            var weatherMenu = new ToolStripMenuItem($"🌦️ Cuaca Desktop: {DesktopWeatherLogic.ModeEmoji(weatherSnap.Mode)} {DesktopWeatherLogic.ModeShortLabel(weatherSnap.Mode)}");
            var weatherModes = new[]
            {
                (DesktopWeatherMode.Off, "🚫 OFF (Default, 0 koneksi)"),
                (DesktopWeatherMode.AutoAmbience, "🎧 Ikut Ambience"),
                (DesktopWeatherMode.Rain, "🌧 Hujan (Preset)"),
                (DesktopWeatherMode.Snow, "❄️ Salju (Preset)"),
                (DesktopWeatherMode.Sakura, "🌸 Sakura (Preset)"),
                (DesktopWeatherMode.Autumn, "🍃 Daun Gugur (Preset)"),
                (DesktopWeatherMode.LiveCity, $"🌍 Kota Live ({DesktopWeatherLogic.GetCityById(state.DesktopWeatherCityId).DisplayName})"),
            };
            for (var i = 0; i < weatherModes.Length; i++)
            {
                var (wMode, wLabel) = weatherModes[i];
                var wItem = new ToolStripMenuItem(wLabel)
                {
                    Checked = (DesktopWeatherMode)state.DesktopWeatherMode == wMode,
                };
                wItem.Click += (_, _) =>
                {
                    DesktopPetStore.Mutate(s => s.DesktopWeatherMode = (int)wMode);
                    if (wMode == DesktopWeatherMode.LiveCity)
                    {
                        DesktopWeatherService.ForceRefreshLiveCity();
                    }
                };
                weatherMenu.DropDownItems.Add(wItem);
            }
            _menu.Items.Add(weatherMenu);

            var wallClimbItem = new ToolStripMenuItem("🧗 Panjat & Melayang!");
            wallClimbItem.Click += (_, _) => DesktopAppHost.TriggerWallClimb();
            _menu.Items.Add(wallClimbItem);

            var laserItem = new ToolStripMenuItem("🔴 Laser Pointer");
            laserItem.Click += (_, _) => DesktopAppHost.ToggleLaserPointer();
            _menu.Items.Add(laserItem);

            var duckItem = new ToolStripMenuItem("🦆 Tanya Pet (AI)");
            duckItem.Click += (_, _) => DesktopAppHost.OpenRubberDuck();
            _menu.Items.Add(duckItem);

            var quickBarItem = new ToolStripMenuItem("⚡ Quick Bar (Ctrl+Alt+Shift+K)");
            quickBarItem.Click += (_, _) => DesktopAppHost.OpenQuickBar();
            _menu.Items.Add(quickBarItem);

            var secAmbMenu = new ToolStripMenuItem($"🎵 Ambience Layer 2: {FocusAmbienceService.SecondaryModeLabel}");
            for (var i = 0; i < ambModes.Length; i++)
            {
                var (mode, label) = ambModes[i];
                var sItem = new ToolStripMenuItem(label)
                {
                    Checked = FocusAmbienceService.SecondaryMode == mode,
                };
                sItem.Click += (_, _) => FocusAmbienceService.SetSecondaryMode(mode);
                secAmbMenu.DropDownItems.Add(sItem);
            }
            _menu.Items.Add(secAmbMenu);

            var presetMenu = new ToolStripMenuItem("🎛 Preset Mode");
            var pDeep = new ToolStripMenuItem("🎯 Deep Work");
            pDeep.Click += (_, _) => DesktopPetStore.ApplyDeskPreset(DeskPresetMode.DeepWork);
            var pPlay = new ToolStripMenuItem("🎉 Playtime (Party 6)");
            pPlay.Click += (_, _) => DesktopPetStore.ApplyDeskPreset(DeskPresetMode.Playtime);
            var pLight = new ToolStripMenuItem("🔋 Ultra-Light");
            pLight.Click += (_, _) => DesktopPetStore.ApplyDeskPreset(DeskPresetMode.UltraLight);
            presetMenu.DropDownItems.Add(pDeep);
            presetMenu.DropDownItems.Add(pPlay);
            presetMenu.DropDownItems.Add(pLight);
            _menu.Items.Add(presetMenu);

            var perchToggle = new ToolStripMenuItem("🪟 Duduk di Jendela Aktif")
            {
                Checked = state.DesktopWindowPerchEnabled,
            };
            perchToggle.Click += (_, _) => DesktopPetStore.Mutate(s => s.DesktopWindowPerchEnabled = !s.DesktopWindowPerchEnabled);
            _menu.Items.Add(perchToggle);

            var fsToggle = new ToolStripMenuItem("🎬 Auto-Hide Fullscreen")
            {
                Checked = state.DesktopHideInFullscreen,
            };
            fsToggle.Click += (_, _) => DesktopPetStore.Mutate(s => s.DesktopHideInFullscreen = !s.DesktopHideInFullscreen);
            _menu.Items.Add(fsToggle);

            var startupItem = new ToolStripMenuItem("🚀 Jalankan saat Startup")
            {
                Checked = StartupService.IsEnabled(),
                CheckOnClick = false,
            };
            startupItem.Click += (_, _) => StartupService.SetEnabled(!StartupService.IsEnabled());
            _menu.Items.Add(startupItem);

            _menu.Items.Add(new ToolStripSeparator());

            switch (snap.Phase)
            {
                case FocusPhase.Idle:
                {
                    var startItem = new ToolStripMenuItem($"🍅 Mulai Fokus ({state.PomodoroWorkMinutes}m)");
                    startItem.Enabled = state.Enabled;
                    startItem.Click += (_, _) => DesktopPetStore.StartFocus();
                    _menu.Items.Add(startItem);
                    break;
                }
                case FocusPhase.Focusing:
                {
                    var pauseItem = new ToolStripMenuItem($"⏸ Jeda Fokus ({snap.FormattedClock})");
                    pauseItem.Click += (_, _) => DesktopPetStore.PauseFocus();
                    _menu.Items.Add(pauseItem);

                    var extendItem = new ToolStripMenuItem("⏱ Tambah +5 Menit");
                    extendItem.Click += (_, _) => DesktopPetStore.ExtendFocusMinutes(5);
                    _menu.Items.Add(extendItem);

                    var breakItem = new ToolStripMenuItem($"☕ Mulai Break ({state.PomodoroBreakMinutes}m)");
                    breakItem.Click += (_, _) => DesktopPetStore.StartBreak();
                    _menu.Items.Add(breakItem);

                    var stopItem = new ToolStripMenuItem("⏹ Hentikan Fokus");
                    stopItem.Click += (_, _) => DesktopPetStore.StopFocus();
                    _menu.Items.Add(stopItem);
                    break;
                }
                case FocusPhase.Paused:
                {
                    var resumeItem = new ToolStripMenuItem($"▶ Lanjut Fokus ({snap.FormattedClock})");
                    resumeItem.Enabled = state.Enabled;
                    resumeItem.Click += (_, _) => DesktopPetStore.ResumeFocus();
                    _menu.Items.Add(resumeItem);

                    var extendItem = new ToolStripMenuItem("⏱ Tambah +5 Menit");
                    extendItem.Click += (_, _) => DesktopPetStore.ExtendFocusMinutes(5);
                    _menu.Items.Add(extendItem);

                    var breakItem = new ToolStripMenuItem($"☕ Mulai Break ({state.PomodoroBreakMinutes}m)");
                    breakItem.Click += (_, _) => DesktopPetStore.StartBreak();
                    _menu.Items.Add(breakItem);

                    var stopItem = new ToolStripMenuItem("⏹ Hentikan Fokus");
                    stopItem.Click += (_, _) => DesktopPetStore.StopFocus();
                    _menu.Items.Add(stopItem);
                    break;
                }
                case FocusPhase.Overtime:
                {
                    var breakItem = new ToolStripMenuItem($"☕ Mulai Break (Flow {snap.FormattedClock})");
                    breakItem.Click += (_, _) => DesktopPetStore.StartBreak();
                    _menu.Items.Add(breakItem);

                    var stopItem = new ToolStripMenuItem("⏹ Selesai & Simpan Flow");
                    stopItem.Click += (_, _) => DesktopPetStore.StopFocus();
                    _menu.Items.Add(stopItem);
                    break;
                }
                case FocusPhase.Break:
                {
                    var skipItem = new ToolStripMenuItem($"⏭ Lewati Break ({snap.FormattedClock})");
                    skipItem.Click += (_, _) => DesktopPetStore.SkipBreak();
                    _menu.Items.Add(skipItem);

                    var stopItem = new ToolStripMenuItem("⏹ Hentikan Break");
                    stopItem.Click += (_, _) => DesktopPetStore.StopFocus();
                    _menu.Items.Add(stopItem);
                    break;
                }
            }

            _menu.Items.Add(new ToolStripSeparator());

            var exitItem = new ToolStripMenuItem("❌ Keluar MyCodingPet");
            exitItem.Click += (_, _) => _onExitApp();
            _menu.Items.Add(exitItem);
        }

        public void UpdateTooltip()
        {
            if (_disposed) return;

            try
            {
                var state = DesktopPetStore.State;
                var snap = DesktopPetStore.FocusSnapshot;
                var petName = string.IsNullOrWhiteSpace(state.Name)
                    ? PetNames.DefaultName((PetSpecies)state.Species)
                    : state.Name;

                var text = snap.Phase switch
                {
                    FocusPhase.Focusing => $"{petName} · 🍅 {snap.FormattedClock} Fokus",
                    FocusPhase.Paused => $"{petName} · ⏸ {snap.FormattedClock} Dijeda",
                    FocusPhase.Overtime => $"{petName} · ✨ {snap.FormattedClock} Flow",
                    FocusPhase.Break => $"{petName} · ☕ {snap.FormattedClock} Break",
                    _ => state.Enabled
                        ? $"{petName} (Lv {state.Level}) · MyCodingPet"
                        : $"{petName} (Nonaktif) · MyCodingPet",
                };

                // NotifyIcon.Text enforces a hard 63-character maximum on Windows.
                if (text.Length > 63)
                {
                    text = text.Substring(0, 60) + "...";
                }

                _notifyIcon.Text = text;
            }
            catch
            {
                // Ignore tooltip update failures during shutdown.
            }
        }

        private void UpdatePhaseIcon(FocusPhase phase)
        {
            if (_disposed || phase == _renderedPhase) return;

            try
            {
                using var frame = new Bitmap(32, 32, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                using (var g = Graphics.FromImage(frame))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.Clear(Color.Transparent);
                    g.DrawImage(_baseIconBitmap, 0, 0, 32, 32);

                    Color? dotColor = phase switch
                    {
                        FocusPhase.Focusing => Color.FromArgb(255, 250, 179, 135), // Peach #FAB387
                        FocusPhase.Overtime => Color.FromArgb(255, 203, 166, 247), // Mauve #CBA6F7
                        FocusPhase.Break => Color.FromArgb(255, 166, 227, 161),    // Green #A6E3A1
                        FocusPhase.Paused => Color.FromArgb(255, 147, 153, 178),   // Slate #9399B2
                        _ => null,
                    };

                    if (dotColor.HasValue)
                    {
                        using var ringBrush = new SolidBrush(Color.FromArgb(255, 30, 30, 46));
                        using var dotBrush = new SolidBrush(dotColor.Value);
                        g.FillEllipse(ringBrush, 18.5f, 18.5f, 13.0f, 13.0f);
                        g.FillEllipse(dotBrush, 20.5f, 20.5f, 9.0f, 9.0f);
                    }
                }

                var newIcon = BitmapToManagedIcon(frame);
                var previous = _currentIcon;
                _currentIcon = newIcon;
                _renderedPhase = phase;
                _notifyIcon.Icon = newIcon;
                previous?.Dispose();
            }
            catch
            {
                // Ignore icon swap errors.
            }
        }

        private static Bitmap LoadBaseIconBitmap()
        {
            // 1. Primary source: WPF resource Assets/app.ico (multi-frame Nano Banana icon)
            try
            {
                var info = System.Windows.Application.GetResourceStream(
                    new Uri("pack://application:,,,/Assets/app.ico", UriKind.Absolute));
                if (info?.Stream != null)
                {
                    using var stream = info.Stream;
                    using var icon = new Icon(stream, 32, 32);
                    return icon.ToBitmap();
                }
            }
            catch
            {
                // Fall back to embedded PNG resource.
            }

            // 2. Fallback: embedded high-res icon.png
            try
            {
                var asm = Assembly.GetExecutingAssembly();
                using var stream = asm.GetManifestResourceStream("MyCodingPet.Desktop.icon.png");
                if (stream != null)
                {
                    using var src = new Bitmap(stream);
                    var scaled = new Bitmap(32, 32, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                    using var g = Graphics.FromImage(scaled);
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.Clear(Color.Transparent);
                    g.DrawImage(src, 0, 0, 32, 32);
                    return scaled;
                }
            }
            catch
            {
                // Fall back to programmatically drawn pixel-art Clawd icon.
            }

            return DrawFallbackClawdBitmap();
        }

        private static Bitmap DrawFallbackClawdBitmap()
        {
            var bmp = new Bitmap(32, 32, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using var g = Graphics.FromImage(bmp);
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.SmoothingMode = SmoothingMode.None;
            g.Clear(Color.FromArgb(255, 30, 30, 46));

            using var borderPen = new Pen(Color.FromArgb(255, 217, 119, 87), 2);
            g.DrawRectangle(borderPen, 1, 1, 29, 29);

            using var hlBrush = new SolidBrush(Color.FromArgb(255, 234, 148, 118));
            using var bodyBrush = new SolidBrush(Color.FromArgb(255, 217, 119, 87));
            using var shBrush = new SolidBrush(Color.FromArgb(255, 184, 90, 58));
            using var eyeBrush = new SolidBrush(Color.FromArgb(255, 27, 25, 24));

            string[] rows =
            {
                "...HHHHHHHHHH...",
                "..HXXXXXXXXXXH..",
                "..XXXXXXXXXXXX..",
                "XXXXXXXXXXXXXXXX",
                "XXXXXXXXXXXXXXXX",
                "..XXXXXXXXXXXX..",
                "..SSSSSSSSSSSS..",
                "...S.S....S.S...",
                "...S.S....S.S...",
            };

            const int px = 1;
            const int ox = 8;
            const int oy = 11;
            for (var r = 0; r < rows.Length; r++)
            {
                var row = rows[r];
                for (var c = 0; c < row.Length; c++)
                {
                    var ch = row[c];
                    if (ch == '.') continue;
                    var b = ch == 'H' ? hlBrush : ch == 'S' ? shBrush : bodyBrush;
                    g.FillRectangle(b, ox + c * px, oy + r * px, px, px);
                }
            }

            g.FillRectangle(eyeBrush, ox + 5 * px, oy + 2 * px, px, px * 2);
            g.FillRectangle(eyeBrush, ox + 10 * px, oy + 2 * px, px, px * 2);
            return bmp;
        }

        private static Icon BitmapToManagedIcon(Bitmap bitmap)
        {
            var hIcon = bitmap.GetHicon();
            try
            {
                using var wrapped = Icon.FromHandle(hIcon);
                return (Icon)wrapped.Clone();
            }
            finally
            {
                DestroyIcon(hIcon);
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            DesktopPetStore.Changed -= OnStoreChanged;
            DesktopPetStore.FocusStateChanged -= OnFocusStateChanged;

            try
            {
                _notifyIcon.DoubleClick -= OnTrayDoubleClick;
                _notifyIcon.BalloonTipClicked -= OnBalloonTipClicked;
                _notifyIcon.Visible = false;
                _notifyIcon.ContextMenuStrip = null;
                _notifyIcon.Dispose();
            }
            catch
            {
                // Ignore tray disposal errors.
            }

            try
            {
                _menu.Opening -= OnMenuOpening;
                _menu.Dispose();
            }
            catch
            {
                // Ignore menu disposal errors.
            }

            try
            {
                _boldMenuFont.Dispose();
            }
            catch
            {
                // Ignore font disposal errors.
            }

            try
            {
                _currentIcon?.Dispose();
                _currentIcon = null;
            }
            catch
            {
                // Ignore icon disposal errors.
            }

            try
            {
                _baseIconBitmap.Dispose();
            }
            catch
            {
                // Ignore bitmap disposal errors.
            }
        }
    }
}
