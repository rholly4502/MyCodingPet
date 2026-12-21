using System;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MyCodingPet.Desktop.Services;
using MyCodingPet.Services;
using MyCodingPet.Visuals;

namespace MyCodingPet.Desktop.Windows
{
    public partial class PixelSkinStudioWindow : Window
    {
        private const int GridRows = 9;
        private const int GridCols = 16;

        private readonly char[,] _cells = new char[GridRows, GridCols];
        private readonly Border[,] _cellBorders = new Border[GridRows, GridCols];
        private readonly PetSprite _previewSprite = new PetSprite(72);
        private readonly Stopwatch _clock = Stopwatch.StartNew();

        private char _activeBrush = 'X';
        private bool _isPainting;
        private bool _isErasing;
        private bool _suppressHexUpdate;
        private bool _renderingHooked;
        private double _walkPhase;
        private double _lastFrameSec;

        private static readonly SolidColorBrush EmptyCellBrush = Freeze(Color.FromRgb(28, 28, 42));
        private static readonly SolidColorBrush GridBorderBrush = Freeze(Color.FromRgb(49, 50, 68));

        public PixelSkinStudioWindow()
        {
            InitializeComponent();
            TryLoadWindowIcon();

            PreviewHost.Content = _previewSprite;
            BuildPixelGrid();
            LoadTemplate(SlimeTemplate);

            Loaded += (_, _) => HookRendering();
            Closed += (_, _) => UnhookRendering();
        }

        private void TryLoadWindowIcon()
        {
            try
            {
                Icon = BitmapFrame.Create(new Uri("pack://application:,,,/Assets/app.ico", UriKind.Absolute));
            }
            catch
            {
                // Non-fatal fallback.
            }
        }

        private void HookRendering()
        {
            if (_renderingHooked) return;
            _renderingHooked = true;
            _lastFrameSec = _clock.Elapsed.TotalSeconds;
            CompositionTarget.Rendering += OnRenderPreview;
        }

        private void UnhookRendering()
        {
            if (!_renderingHooked) return;
            _renderingHooked = false;
            CompositionTarget.Rendering -= OnRenderPreview;
        }

        private void OnRenderPreview(object? sender, EventArgs e)
        {
            var now = _clock.Elapsed.TotalSeconds;
            var dt = Math.Min(0.05, Math.Max(0.001, now - _lastFrameSec));
            _lastFrameSec = now;
            _walkPhase += dt * 1.1;
            _previewSprite.StepMotion(_walkPhase, dt, 0.9, 1.4, airborne: false);
        }

        private void BuildPixelGrid()
        {
            PixelGrid.Children.Clear();
            for (var r = 0; r < GridRows; r++)
            {
                for (var c = 0; c < GridCols; c++)
                {
                    var row = r;
                    var col = c;
                    var cell = new Border
                    {
                        Background = EmptyCellBrush,
                        BorderBrush = GridBorderBrush,
                        BorderThickness = new Thickness(0.5),
                        CornerRadius = new CornerRadius(2),
                        Margin = new Thickness(0.5),
                        Cursor = Cursors.Cross,
                    };

                    cell.MouseLeftButtonDown += (_, e) =>
                    {
                        _isPainting = true;
                        _isErasing = false;
                        PaintCell(row, col, _activeBrush);
                        e.Handled = true;
                    };
                    cell.MouseRightButtonDown += (_, e) =>
                    {
                        _isPainting = false;
                        _isErasing = true;
                        PaintCell(row, col, '.');
                        e.Handled = true;
                    };
                    cell.MouseEnter += (_, e) =>
                    {
                        if (_isPainting && e.LeftButton == MouseButtonState.Pressed)
                        {
                            PaintCell(row, col, _activeBrush);
                        }
                        else if (_isErasing && e.RightButton == MouseButtonState.Pressed)
                        {
                            PaintCell(row, col, '.');
                        }
                    };
                    cell.MouseUp += (_, _) =>
                    {
                        _isPainting = false;
                        _isErasing = false;
                    };

                    _cellBorders[r, c] = cell;
                    PixelGrid.Children.Add(cell);
                }
            }
        }

        private void PaintCell(int r, int c, char token)
        {
            if (_cells[r, c] == token) return;
            _cells[r, c] = token;
            _cellBorders[r, c].Background = GetBrushForToken(token);
            RefreshPreview();
        }

        private void PixelGrid_MouseLeave(object sender, MouseEventArgs e)
        {
            _isPainting = false;
            _isErasing = false;
        }

        private void Brush_Checked(object sender, RoutedEventArgs e)
        {
            if (BrushH?.IsChecked == true) _activeBrush = 'H';
            else if (BrushX?.IsChecked == true) _activeBrush = 'X';
            else if (BrushS?.IsChecked == true) _activeBrush = 'S';
            else if (BrushDot?.IsChecked == true) _activeBrush = '.';
        }

        private void HexColor_Changed(object sender, TextChangedEventArgs e)
        {
            if (_suppressHexUpdate || _cellBorders[0, 0] == null) return;
            RepaintGridVisuals();
            RefreshPreview();
        }

        private void SetPalette(string hi, string body, string shadow, string eye)
        {
            _suppressHexUpdate = true;
            try
            {
                HighlightHexBox.Text = hi;
                BodyHexBox.Text = body;
                ShadowHexBox.Text = shadow;
                EyeHexBox.Text = eye;
            }
            finally
            {
                _suppressHexUpdate = false;
            }
            RepaintGridVisuals();
            RefreshPreview();
        }

        private void PaletteTerracotta_Click(object sender, RoutedEventArgs e) => SetPalette("#EE9A7B", "#D97757", "#A8543A", "#1E1E2E");
        private void PaletteMint_Click(object sender, RoutedEventArgs e) => SetPalette("#C2F2BC", "#8CD986", "#4D8A4A", "#1E1E2E");
        private void PaletteLavender_Click(object sender, RoutedEventArgs e) => SetPalette("#E5C7FF", "#CBA6F7", "#8839EF", "#1E1E2E");
        private void PaletteSky_Click(object sender, RoutedEventArgs e) => SetPalette("#B4D7FF", "#89B4FA", "#4A72B8", "#1E1E2E");

        private void TemplateSlime_Click(object sender, RoutedEventArgs e) => LoadTemplate(SlimeTemplate);
        private void TemplateKitten_Click(object sender, RoutedEventArgs e) => LoadTemplate(KittenTemplate);
        private void TemplateGhost_Click(object sender, RoutedEventArgs e) => LoadTemplate(GhostTemplate);
        private void TemplateClear_Click(object sender, RoutedEventArgs e) => LoadTemplate(EmptyTemplate);

        private void LoadTemplate(string[] rows)
        {
            for (var r = 0; r < GridRows; r++)
            {
                var line = r < rows.Length ? rows[r] : string.Empty;
                for (var c = 0; c < GridCols; c++)
                {
                    var ch = c < line.Length ? line[c] : '.';
                    _cells[r, c] = (ch == 'H' || ch == 'X' || ch == 'S') ? ch : '.';
                }
            }
            RepaintGridVisuals();
            RefreshPreview();
        }

        private void RepaintGridVisuals()
        {
            for (var r = 0; r < GridRows; r++)
            {
                for (var c = 0; c < GridCols; c++)
                {
                    _cellBorders[r, c].Background = GetBrushForToken(_cells[r, c]);
                }
            }
        }

        private Brush GetBrushForToken(char token)
        {
            return token switch
            {
                'H' => ParseBrushOrFallback(HighlightHexBox?.Text, Color.FromRgb(238, 154, 123)),
                'X' => ParseBrushOrFallback(BodyHexBox?.Text, Color.FromRgb(217, 119, 87)),
                'S' => ParseBrushOrFallback(ShadowHexBox?.Text, Color.FromRgb(168, 84, 58)),
                _ => EmptyCellBrush,
            };
        }

        private CustomPixelPetDefinition BuildDefinition()
        {
            var rawName = (NameBox?.Text ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(rawName)) rawName = "MyPixelPet";
            var id = Regex.Replace(rawName.ToLowerInvariant(), @"[^a-z0-9]+", "-").Trim('-');
            if (string.IsNullOrEmpty(id)) id = "custom-pet";

            var rows = new string[GridRows];
            var chars = new char[GridCols];
            for (var r = 0; r < GridRows; r++)
            {
                for (var c = 0; c < GridCols; c++)
                {
                    chars[c] = _cells[r, c];
                }
                rows[r] = new string(chars);
            }

            return new CustomPixelPetDefinition
            {
                Id = id,
                Name = rawName,
                Emoji = string.IsNullOrWhiteSpace(EmojiBox?.Text) ? "🧩" : EmojiBox.Text.Trim(),
                HighlightHex = NormalizeHex(HighlightHexBox?.Text, "#EE9A7B"),
                BodyHex = NormalizeHex(BodyHexBox?.Text, "#D97757"),
                ShadowHex = NormalizeHex(ShadowHexBox?.Text, "#A8543A"),
                EyeHex = NormalizeHex(EyeHexBox?.Text, "#1E1E2E"),
                Rows = rows,
                Quips = new[]
                {
                    $"Hai! Aku {rawName}, buatanmu sendiri! 🎨",
                    "Keren banget kan pixel art 16×9 ini! ✨",
                },
            };
        }

        private void RefreshPreview()
        {
            var def = BuildDefinition();
            if (CustomSkinLoader.IsValid(def))
            {
                // Change preview id briefly so PetSprite redraws immediately
                def.Id = "preview-" + _clock.ElapsedTicks;
                _previewSprite.SetCustomSkin(def);
                StatusText.Text = "Live preview aktif · siap disimpan.";
            }
        }

        private void SaveAndUse_Click(object sender, RoutedEventArgs e)
        {
            var def = BuildDefinition();
            var savedPath = CustomSkinLoader.SaveSkin(def);
            if (string.IsNullOrEmpty(savedPath))
            {
                StatusText.Text = "Gagal menyimpan: pastikan semua warna Hex berformat #RRGGBB.";
                return;
            }

            DesktopPetStore.Mutate(s => s.ActiveCustomSkinId = def.Id);
            StatusText.Text = $"✅ Tersimpan & aktif: {def.Emoji} {def.Name} ({def.Id}.json)!";
        }

        private void Close_Click(object sender, RoutedEventArgs e) => Close();

        private static string NormalizeHex(string? hex, string fallback)
        {
            var clean = (hex ?? string.Empty).Trim();
            return CustomSkinLoader.IsValidHexColor(clean) ? clean.ToUpperInvariant() : fallback;
        }

        private static SolidColorBrush ParseBrushOrFallback(string? hex, Color fallback)
        {
            if (!string.IsNullOrWhiteSpace(hex) && CustomSkinLoader.IsValidHexColor(hex))
            {
                try
                {
                    if (ColorConverter.ConvertFromString(hex!.Trim()) is Color c)
                    {
                        return Freeze(c);
                    }
                }
                catch { }
            }
            return Freeze(fallback);
        }

        private static SolidColorBrush Freeze(Color c)
        {
            var b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }

        private static readonly string[] SlimeTemplate =
        {
            ".....HHHHHH.....",
            "...HHXXXXXXHH...",
            "..HXXXXXXXXXXH..",
            ".XXXXXXXXXXXXXX.",
            ".XXXXXXXXXXXXXX.",
            ".XXXXXXXXXXXXXX.",
            "..SSSSSSSSSSSS..",
            "...SS......SS...",
            "................",
        };

        private static readonly string[] KittenTemplate =
        {
            "..HH........HH..",
            "..HXXHHHHHHXXH..",
            "..XXXXXXXXXXXX..",
            ".XXXXXXXXXXXXXX.",
            ".XXXXXXXXXXXXXX.",
            "..XXXXXXXXXXXX..",
            "..SSSSSSSSSSSS..",
            "...S.S....S.S...",
            "...S.S....S.S...",
        };

        private static readonly string[] GhostTemplate =
        {
            "....HHHHHHHH....",
            "...HXXXXXXXXH...",
            "..XXXXXXXXXXXX..",
            "..XXXXXXXXXXXX..",
            "..XXXXXXXXXXXX..",
            "..XXXXXXXXXXXX..",
            "..SSSSSSSSSSSS..",
            "..S.S..SS..S.S..",
            "................",
        };

        private static readonly string[] EmptyTemplate =
        {
            "................",
            "................",
            "................",
            "................",
            "................",
            "................",
            "................",
            "................",
            "................",
        };
    }
}
