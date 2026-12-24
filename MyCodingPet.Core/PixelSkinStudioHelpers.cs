using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization.Json;
using System.Text;

namespace MyCodingPet.Services
{
    /// <summary>
    /// Pure image-to-pixel-art quantization, flood fill, horizontal mirroring, and .petpack
    /// serialization helpers for Pixel Skin Studio v2.
    /// </summary>
    public static class PixelSkinStudioHelpers
    {
        public const int GridRows = 9;
        public const int GridCols = 16;

        public static void FloodFill(char[,] grid, int startRow, int startCol, char replacement)
        {
            var rows = grid.GetLength(0);
            var cols = grid.GetLength(1);
            if (startRow < 0 || startRow >= rows || startCol < 0 || startCol >= cols) return;

            var target = grid[startRow, startCol];
            if (target == replacement) return;

            var queue = new Queue<(int R, int C)>();
            queue.Enqueue((startRow, startCol));
            grid[startRow, startCol] = replacement;

            while (queue.Count > 0)
            {
                var (r, c) = queue.Dequeue();
                TryEnqueue(grid, rows, cols, r - 1, c, target, replacement, queue);
                TryEnqueue(grid, rows, cols, r + 1, c, target, replacement, queue);
                TryEnqueue(grid, rows, cols, r, c - 1, target, replacement, queue);
                TryEnqueue(grid, rows, cols, r, c + 1, target, replacement, queue);
            }
        }

        private static void TryEnqueue(
            char[,] grid,
            int rows,
            int cols,
            int r,
            int c,
            char target,
            char replacement,
            Queue<(int R, int C)> queue)
        {
            if (r < 0 || r >= rows || c < 0 || c >= cols) return;
            if (grid[r, c] != target) return;
            grid[r, c] = replacement;
            queue.Enqueue((r, c));
        }

        public static void MirrorHorizontal(char[,] grid)
        {
            var rows = grid.GetLength(0);
            var cols = grid.GetLength(1);
            for (var r = 0; r < rows; r++)
            {
                for (var c = 0; c < cols / 2; c++)
                {
                    var right = cols - 1 - c;
                    var tmp = grid[r, c];
                    grid[r, c] = grid[r, right];
                    grid[r, right] = tmp;
                }
            }
        }

        /// <summary>
        /// Downsamples a raw BGRA32 image buffer into a 16x9 MyCodingPet pixel skin ('.', 'H', 'X', 'S')
        /// and computes matching Highlight, Body, and Shadow hex palette colors automatically.
        /// </summary>
        public static bool QuantizeBgra32ToPixelSkin(
            byte[] bgraPixels,
            int imgWidth,
            int imgHeight,
            out string[] rows,
            out string highlightHex,
            out string bodyHex,
            out string shadowHex)
        {
            rows = Array.Empty<string>();
            highlightHex = "#EE9A7B";
            bodyHex = "#D97757";
            shadowHex = "#A8543A";

            if (bgraPixels == null || imgWidth <= 0 || imgHeight <= 0 || bgraPixels.Length < imgWidth * imgHeight * 4)
            {
                return false;
            }

            var cellR = new double[GridRows, GridCols];
            var cellG = new double[GridRows, GridCols];
            var cellB = new double[GridRows, GridCols];
            var cellLum = new double[GridRows, GridCols];
            var cellOpaque = new bool[GridRows, GridCols];
            var opaqueLums = new List<double>(GridRows * GridCols);

            // Detect uniform corner background color for opaque non-transparent images (e.g., JPEG)
            var cornerAlpha = bgraPixels[3];
            var cornerB = bgraPixels[0];
            var cornerG = bgraPixels[1];
            var cornerR = bgraPixels[2];
            var hasTransparency = false;
            for (var i = 3; i < bgraPixels.Length; i += 4)
            {
                if (bgraPixels[i] < 200)
                {
                    hasTransparency = true;
                    break;
                }
            }

            for (var gr = 0; gr < GridRows; gr++)
            {
                var y0 = (int)Math.Floor(gr * (double)imgHeight / GridRows);
                var y1 = Math.Max(y0 + 1, (int)Math.Floor((gr + 1) * (double)imgHeight / GridRows));
                y1 = Math.Min(imgHeight, y1);

                for (var gc = 0; gc < GridCols; gc++)
                {
                    var x0 = (int)Math.Floor(gc * (double)imgWidth / GridCols);
                    var x1 = Math.Max(x0 + 1, (int)Math.Floor((gc + 1) * (double)imgWidth / GridCols));
                    x1 = Math.Min(imgWidth, x1);

                    double sumR = 0, sumG = 0, sumB = 0;
                    var totalCount = 0;
                    var fgCount = 0;

                    for (var y = y0; y < y1; y++)
                    {
                        var rowOffset = y * imgWidth * 4;
                        for (var x = x0; x < x1; x++)
                        {
                            totalCount++;
                            var idx = rowOffset + x * 4;
                            var b = bgraPixels[idx];
                            var g = bgraPixels[idx + 1];
                            var r = bgraPixels[idx + 2];
                            var a = bgraPixels[idx + 3];

                            if (a < 96) continue;
                            if (!hasTransparency && cornerAlpha >= 200)
                            {
                                var dist = Math.Abs(r - cornerR) + Math.Abs(g - cornerG) + Math.Abs(b - cornerB);
                                if (dist < 36) continue;
                            }

                            fgCount++;
                            sumR += r;
                            sumG += g;
                            sumB += b;
                        }
                    }

                    if (totalCount > 0 && fgCount * 3 >= totalCount)
                    {
                        var avgR = sumR / fgCount;
                        var avgG = sumG / fgCount;
                        var avgB = sumB / fgCount;
                        var lum = 0.299 * avgR + 0.587 * avgG + 0.114 * avgB;

                        cellOpaque[gr, gc] = true;
                        cellR[gr, gc] = avgR;
                        cellG[gr, gc] = avgG;
                        cellB[gr, gc] = avgB;
                        cellLum[gr, gc] = lum;
                        opaqueLums.Add(lum);
                    }
                }
            }

            if (opaqueLums.Count == 0)
            {
                return false;
            }

            opaqueLums.Sort();
            var lowCut = opaqueLums[(int)(opaqueLums.Count * 0.28)];
            var highCut = opaqueLums[Math.Min(opaqueLums.Count - 1, (int)(opaqueLums.Count * 0.72))];

            double hiR = 0, hiG = 0, hiB = 0; int hiN = 0;
            double midR = 0, midG = 0, midB = 0; int midN = 0;
            double loR = 0, loG = 0, loB = 0; int loN = 0;

            rows = new string[GridRows];
            var line = new char[GridCols];

            for (var gr = 0; gr < GridRows; gr++)
            {
                for (var gc = 0; gc < GridCols; gc++)
                {
                    if (!cellOpaque[gr, gc])
                    {
                        line[gc] = '.';
                        continue;
                    }

                    var lum = cellLum[gr, gc];
                    if (lum >= highCut && highCut > lowCut + 4.0)
                    {
                        line[gc] = 'H';
                        hiR += cellR[gr, gc]; hiG += cellG[gr, gc]; hiB += cellB[gr, gc]; hiN++;
                    }
                    else if (lum <= lowCut && highCut > lowCut + 4.0)
                    {
                        line[gc] = 'S';
                        loR += cellR[gr, gc]; loG += cellG[gr, gc]; loB += cellB[gr, gc]; loN++;
                    }
                    else
                    {
                        line[gc] = 'X';
                        midR += cellR[gr, gc]; midG += cellG[gr, gc]; midB += cellB[gr, gc]; midN++;
                    }
                }
                rows[gr] = new string(line);
            }

            if (midN == 0)
            {
                midR = hiR + loR; midG = hiG + loG; midB = hiB + loB; midN = Math.Max(1, hiN + loN);
            }

            var bR = (byte)Math.Round(midR / midN);
            var bG = (byte)Math.Round(midG / midN);
            var bB = (byte)Math.Round(midB / midN);
            bodyHex = $"#{bR:X2}{bG:X2}{bB:X2}";

            highlightHex = hiN > 0
                ? $"#{(byte)Math.Round(hiR / hiN):X2}{(byte)Math.Round(hiG / hiN):X2}{(byte)Math.Round(hiB / hiN):X2}"
                : $"#{(byte)Math.Min(255, bR + 36):X2}{(byte)Math.Min(255, bG + 36):X2}{(byte)Math.Min(255, bB + 36):X2}";

            shadowHex = loN > 0
                ? $"#{(byte)Math.Round(loR / loN):X2}{(byte)Math.Round(loG / loN):X2}{(byte)Math.Round(loB / loN):X2}"
                : $"#{(byte)Math.Max(0, bR - 42):X2}{(byte)Math.Max(0, bG - 42):X2}{(byte)Math.Max(0, bB - 42):X2}";

            return true;
        }

        public static string? SerializePetPack(CustomPixelPetDefinition def)
        {
            if (!CustomSkinLoader.IsValid(def)) return null;
            using var ms = new MemoryStream();
            var serializer = new DataContractJsonSerializer(typeof(CustomPixelPetDefinition));
            serializer.WriteObject(ms, def);
            return Encoding.UTF8.GetString(ms.ToArray());
        }

        public static CustomPixelPetDefinition? DeserializePetPack(string? json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            try
            {
                var bytes = Encoding.UTF8.GetBytes(json);
                using var ms = new MemoryStream(bytes);
                var serializer = new DataContractJsonSerializer(typeof(CustomPixelPetDefinition));
                if (serializer.ReadObject(ms) is CustomPixelPetDefinition def && CustomSkinLoader.IsValid(def))
                {
                    return def;
                }
            }
            catch
            {
                // Ignore malformed .petpack payloads
            }
            return null;
        }
    }
}
