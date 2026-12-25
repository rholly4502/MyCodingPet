using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using MyCodingPet.Desktop.Services;
using MyCodingPet.Services;
using MyCodingPet.Visuals;

namespace MyCodingPet.Desktop.Windows
{
    public partial class PixelSkinStudioWindow : Window
    {
        private const int GridRows = PixelSkinStudioHelpers.GridRows;
        private const int GridCols = PixelSkinStudioHelpers.GridCols;
        private const int MaxUndoSteps = 30;

        // 3 animation frames: 0 = Idle, 1 = Walk, 2 = Glide
        private readonly char[][,] _frames = new char[3][,];
        private readonly Stack<char[,]> _undoStack = new Stack<char[,]>();
        private readonly Stack<char[,]> _redoStack = new Stack<char[,]>();
        private readonly Border[,] _cellBorders = new Border[GridRows, GridCols];
        private readonly PetSprite _previewSprite = new PetSprite(72);
        private readonly Stopwatch _clock = Stopwatch.StartNew();

        private int _activeFrameIndex;
        private char _activeBrush = 'X';
        private bool _bucketFillMode;
        private bool _symmetryXEnabled;
        private bool _isPainting;
        private bool _isErasing;
        private bool _suppressHexUpdate;
        private bool _renderingHooked;
        private double _walkPhase;
        private double _lastFrameSec;
        private double _previewThrottleAcc;
        private TimeSpan _lastRenderTime = TimeSpan.MinValue;

        private static readonly SolidColorBrush EmptyCellBrush = Freeze(Color.FromRgb(28, 28, 42));
        private static readonly SolidColorBrush OnionSkinBrush = Freeze(Color.FromArgb(46, 137, 180, 250));
        private static readonly SolidColorBrush GridBorderBrush = Freeze(Color.FromRgb(49, 50, 68));

        private char[,] ActiveCells => _frames[_activeFrameIndex];

        public PixelSkinStudioWindow()
        {
            for (var i = 0; i < _frames.Length; i++)
            {
                _frames[i] = new char[GridRows, GridCols];
            }

            InitializeComponent();
            TryLoadWindowIcon();

            PreviewHost.Content = _previewSprite;
            BuildPixelGrid();
            LoadTemplateToAllFrames(SlimeTemplate);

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
            if (e is RenderingEventArgs re)
            {
                if (re.RenderingTime == _lastRenderTime) return;
                _lastRenderTime = re.RenderingTime;
            }

            var now = _clock.Elapsed.TotalSeconds;
            var rawDt = Math.Min(0.08, Math.Max(0.0, now - _lastFrameSec));
            _lastFrameSec = now;
            _previewThrottleAcc += rawDt;

            const double minFrameStep = 1.0 / 30.0;
            if (_previewThrottleAcc < minFrameStep) return;

            var dt = Math.Min(0.08, _previewThrottleAcc);
            _previewThrottleAcc = 0.0;
            _walkPhase += dt * 1.1;
            _previewSprite.StepMotion(_walkPhase, dt, 0.9, 1.4, airborne: _activeFrameIndex == 2);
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
                        PushUndoSnapshot();
                        if (_bucketFillMode)
                        {
                            PixelSkinStudioHelpers.FloodFill(ActiveCells, row, col, _activeBrush);
                            RepaintGridVisuals();
                            RefreshPreview();
                        }
                        else
                        {
                            _isPainting = true;
                            _isErasing = false;
                            PaintCellWithSymmetry(row, col, _activeBrush);
                        }
                        e.Handled = true;
                    };
                    cell.MouseRightButtonDown += (_, e) =>
                    {
                        PushUndoSnapshot();
                        _isPainting = false;
                        _isErasing = true;
                        PaintCellWithSymmetry(row, col, '.');
                        e.Handled = true;
                    };
                    cell.MouseEnter += (_, e) =>
                    {
                        if (_isPainting && e.LeftButton == MouseButtonState.Pressed)
                        {
                            PaintCellWithSymmetry(row, col, _activeBrush);
                        }
                        else if (_isErasing && e.RightButton == MouseButtonState.Pressed)
                        {
                            PaintCellWithSymmetry(row, col, '.');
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

        private void PaintCellWithSymmetry(int r, int c, char token)
        {
            var changed = SetCellDirect(r, c, token);
            if (_symmetryXEnabled)
            {
                var mirrorCol = GridCols - 1 - c;
                changed |= SetCellDirect(r, mirrorCol, token);
            }
            if (changed)
            {
                RefreshPreview();
            }
        }

        private bool SetCellDirect(int r, int c, char token)
        {
            if (ActiveCells[r, c] == token) return false;
            ActiveCells[r, c] = token;
            _cellBorders[r, c].Background = GetBrushForToken(token);
            return true;
        }

        private void PushUndoSnapshot()
        {
            var copy = CloneGrid(ActiveCells);
            _undoStack.Push(copy);
            if (_undoStack.Count > MaxUndoSteps)
            {
                var arr = _undoStack.ToArray();
                _undoStack.Clear();
                for (var i = MaxUndoSteps - 1; i >= 0; i--)
                {
                    _undoStack.Push(arr[i]);
                }
            }
            _redoStack.Clear();
        }

        private static char[,] CloneGrid(char[,] src)
        {
            var copy = new char[GridRows, GridCols];
            Array.Copy(src, copy, src.Length);
            return copy;
        }

        private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if ((Keyboard.Modifiers & ModifierKeys.Control) != ModifierKeys.Control) return;
            if (e.Key == Key.Z)
            {
                PerformUndo();
                e.Handled = true;
            }
            else if (e.Key == Key.Y)
            {
                PerformRedo();
                e.Handled = true;
            }
        }

        private void PerformUndo()
        {
            if (_undoStack.Count == 0) return;
            _redoStack.Push(CloneGrid(ActiveCells));
            _frames[_activeFrameIndex] = _undoStack.Pop();
            RepaintGridVisuals();
            RefreshPreview();
            StatusText.Text = "↩ Undo berhasil.";
        }

        private void PerformRedo()
        {
            if (_redoStack.Count == 0) return;
            _undoStack.Push(CloneGrid(ActiveCells));
            _frames[_activeFrameIndex] = _redoStack.Pop();
            RepaintGridVisuals();
            RefreshPreview();
            StatusText.Text = "↪ Redo berhasil.";
        }

        private void Undo_Click(object sender, RoutedEventArgs e) => PerformUndo();
        private void Redo_Click(object sender, RoutedEventArgs e) => PerformRedo();

        private void ToolModeButton_Click(object sender, RoutedEventArgs e)
        {
            _bucketFillMode = !_bucketFillMode;
            ToolModeButton.Content = _bucketFillMode ? "🪣 Bucket Fill" : "✏️ Kuas";
            StatusText.Text = _bucketFillMode
                ? "🪣 Mode Bucket Fill aktif: klik area untuk mengisi warna seragam."
                : "✏️ Mode Kuas aktif.";
        }

        private void SymmetryButton_Click(object sender, RoutedEventArgs e)
        {
            _symmetryXEnabled = !_symmetryXEnabled;
            SymmetryButton.Content = _symmetryXEnabled ? "🪞 Simetri: ON" : "🪞 Simetri: OFF";
            StatusText.Text = _symmetryXEnabled
                ? "🪞 Simetri X aktif: menggambar kiri & kanan sekaligus!"
                : "🪞 Simetri X dimatikan.";
        }

        private void FlipHorizontal_Click(object sender, RoutedEventArgs e)
        {
            PushUndoSnapshot();
            PixelSkinStudioHelpers.MirrorHorizontal(ActiveCells);
            RepaintGridVisuals();
            RefreshPreview();
            StatusText.Text = "⇄ Frame dibalik horizontal.";
        }

        private void FrameTab_Checked(object sender, RoutedEventArgs e)
        {
            if (_cellBorders[0, 0] == null) return;
            var nextIdx = FrameWalkRadio?.IsChecked == true ? 1
                : FrameGlideRadio?.IsChecked == true ? 2
                : 0;
            if (nextIdx == _activeFrameIndex) return;

            _activeFrameIndex = nextIdx;
            _undoStack.Clear();
            _redoStack.Clear();
            RepaintGridVisuals();
            RefreshPreview();
            var label = _activeFrameIndex == 0 ? "Idle" : _activeFrameIndex == 1 ? "Walk" : "Glide";
            StatusText.Text = $"🎞 Sedang mengedit frame: {label}.";
        }

        private void CopyIdleToCurrentFrame_Click(object sender, RoutedEventArgs e)
        {
            if (_activeFrameIndex == 0)
            {
                StatusText.Text = "Pilih tab Walk atau Glide dulu untuk menyalin frame Idle.";
                return;
            }
            PushUndoSnapshot();
            _frames[_activeFrameIndex] = CloneGrid(_frames[0]);
            RepaintGridVisuals();
            RefreshPreview();
            StatusText.Text = "📋 Frame Idle disalin ke frame saat ini!";
        }

        private void ImportPng_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog
            {
                Title = "Pilih Gambar PNG/JPG untuk Diubah Jadi Skin 16×9",
                Filter = "Gambar (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp",
            };
            if (dlg.ShowDialog(this) != true) return;

            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.UriSource = new Uri(dlg.FileName, UriKind.Absolute);
                bmp.EndInit();
                bmp.Freeze();

                var converted = new FormatConvertedBitmap(bmp, PixelFormats.Bgra32, null, 0);
                var w = converted.PixelWidth;
                var h = converted.PixelHeight;
                var stride = w * 4;
                var pixels = new byte[h * stride];
                converted.CopyPixels(pixels, stride, 0);

                if (!PixelSkinStudioHelpers.QuantizeBgra32ToPixelSkin(
                        pixels, w, h,
                        out var rows,
                        out var hiHex,
                        out var bodyHex,
                        out var shadowHex))
                {
                    StatusText.Text = "Gagal mengonversi gambar: pastikan objek terlihat jelas.";
                    return;
                }

                PushUndoSnapshot();
                ApplyRowsToGrid(_frames[_activeFrameIndex], rows);
                SetPalette(hiHex, bodyHex, shadowHex, EyeHexBox?.Text ?? "#1E1E2E");
                RepaintGridVisuals();
                RefreshPreview();
                StatusText.Text = $"🖼️ Gambar '{Path.GetFileName(dlg.FileName)}' dikonversi ke 16×9 + palet otomatis!";
            }
            catch (Exception ex)
            {
                StatusText.Text = $"Gagal membaca gambar: {ex.Message}";
            }
        }

        private void ExportPetPack_Click(object sender, RoutedEventArgs e)
        {
            var def = BuildDefinition();
            var json = PixelSkinStudioHelpers.SerializePetPack(def);
            if (string.IsNullOrEmpty(json))
            {
                StatusText.Text = "Gagal ekspor: pastikan semua warna Hex berformat #RRGGBB.";
                return;
            }

            var dlg = new SaveFileDialog
            {
                Title = "Export .petpack Skin",
                FileName = def.Id + ".petpack",
                Filter = "MyCodingPet Skin Pack (*.petpack)|*.petpack|JSON (*.json)|*.json",
            };
            if (dlg.ShowDialog(this) != true) return;

            try
            {
                File.WriteAllText(dlg.FileName, json);
                StatusText.Text = $"📤 .petpack diekspor: {Path.GetFileName(dlg.FileName)}!";
            }
            catch (Exception ex)
            {
                StatusText.Text = $"Gagal ekspor .petpack: {ex.Message}";
            }
        }

        private void ImportPetPack_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog
            {
                Title = "Import .petpack / .json Skin",
                Filter = "Skin Pack (*.petpack;*.json)|*.petpack;*.json",
            };
            if (dlg.ShowDialog(this) != true) return;

            try
            {
                var json = File.ReadAllText(dlg.FileName);
                var def = PixelSkinStudioHelpers.DeserializePetPack(json);
                if (def == null)
                {
                    StatusText.Text = "File .petpack tidak valid atau rusak.";
                    return;
                }

                PushUndoSnapshot();
                NameBox.Text = def.Name;
                EmojiBox.Text = string.IsNullOrWhiteSpace(def.Emoji) ? "🧩" : def.Emoji;
                ApplyRowsToGrid(_frames[0], def.Rows);
                ApplyRowsToGrid(_frames[1], def.WalkRows ?? def.Rows);
                ApplyRowsToGrid(_frames[2], def.GlideRows ?? def.Rows);
                SetPalette(def.HighlightHex, def.BodyHex, def.ShadowHex, def.EyeHex);
                RepaintGridVisuals();
                RefreshPreview();
                StatusText.Text = $"📥 Skin '{def.Name}' dimuat dari .petpack!";
            }
            catch (Exception ex)
            {
                StatusText.Text = $"Gagal impor .petpack: {ex.Message}";
            }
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

        private void TemplateSlime_Click(object sender, RoutedEventArgs e) { PushUndoSnapshot(); ApplyRowsToGrid(ActiveCells, SlimeTemplate); RepaintGridVisuals(); RefreshPreview(); }
        private void TemplateKitten_Click(object sender, RoutedEventArgs e) { PushUndoSnapshot(); ApplyRowsToGrid(ActiveCells, KittenTemplate); RepaintGridVisuals(); RefreshPreview(); }
        private void TemplateGhost_Click(object sender, RoutedEventArgs e) { PushUndoSnapshot(); ApplyRowsToGrid(ActiveCells, GhostTemplate); RepaintGridVisuals(); RefreshPreview(); }
        private void TemplateClear_Click(object sender, RoutedEventArgs e) { PushUndoSnapshot(); ApplyRowsToGrid(ActiveCells, EmptyTemplate); RepaintGridVisuals(); RefreshPreview(); }

        private void LoadTemplateToAllFrames(string[] rows)
        {
            for (var f = 0; f < _frames.Length; f++)
            {
                ApplyRowsToGrid(_frames[f], rows);
            }
            RepaintGridVisuals();
            RefreshPreview();
        }

        private static void ApplyRowsToGrid(char[,] target, string[] rows)
        {
            for (var r = 0; r < GridRows; r++)
            {
                var line = r < rows.Length ? rows[r] : string.Empty;
                for (var c = 0; c < GridCols; c++)
                {
                    var ch = c < line.Length ? line[c] : '.';
                    target[r, c] = (ch == 'H' || ch == 'X' || ch == 'S') ? ch : '.';
                }
            }
        }

        private static string[] ExtractRowsFromGrid(char[,] src)
        {
            var rows = new string[GridRows];
            var chars = new char[GridCols];
            for (var r = 0; r < GridRows; r++)
            {
                for (var c = 0; c < GridCols; c++)
                {
                    chars[c] = src[r, c];
                }
                rows[r] = new string(chars);
            }
            return rows;
        }

        private void RepaintGridVisuals()
        {
            var grid = ActiveCells;
            var showOnion = _activeFrameIndex != 0;
            var idleGrid = _frames[0];
            for (var r = 0; r < GridRows; r++)
            {
                for (var c = 0; c < GridCols; c++)
                {
                    var token = grid[r, c];
                    _cellBorders[r, c].Background = token == '.' && showOnion && idleGrid[r, c] != '.'
                        ? OnionSkinBrush
                        : GetBrushForToken(token);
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

        private CustomPixelPetDefinition BuildDefinition(int? previewFrameOverride = null)
        {
            var rawName = (NameBox?.Text ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(rawName)) rawName = "MyPixelPet";
            var id = Regex.Replace(rawName.ToLowerInvariant(), @"[^a-z0-9]+", "-").Trim('-');
            if (string.IsNullOrEmpty(id)) id = "custom-pet";

            var primaryFrame = previewFrameOverride.HasValue ? _frames[previewFrameOverride.Value] : _frames[0];

            return new CustomPixelPetDefinition
            {
                Id = id,
                Name = rawName,
                Emoji = string.IsNullOrWhiteSpace(EmojiBox?.Text) ? "🧩" : EmojiBox.Text.Trim(),
                HighlightHex = NormalizeHex(HighlightHexBox?.Text, "#EE9A7B"),
                BodyHex = NormalizeHex(BodyHexBox?.Text, "#D97757"),
                ShadowHex = NormalizeHex(ShadowHexBox?.Text, "#A8543A"),
                EyeHex = NormalizeHex(EyeHexBox?.Text, "#1E1E2E"),
                Rows = ExtractRowsFromGrid(primaryFrame),
                WalkRows = ExtractRowsFromGrid(_frames[1]),
                GlideRows = ExtractRowsFromGrid(_frames[2]),
                Quips = new[]
                {
                    $"Hai! Aku {rawName}, buatanmu sendiri! 🎨",
                    "Keren banget kan pixel art 16×9 v2 ini! ✨",
                },
            };
        }

        private void RefreshPreview()
        {
            var def = BuildDefinition(_activeFrameIndex);
            if (CustomSkinLoader.IsValid(def))
            {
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
