using System;
using System.Collections.Generic;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Text.Formatting;

namespace MyCodingPet.Adornments
{
    internal sealed class LinePlatform
    {
        public double Left { get; set; }
        public double Right { get; set; }
        public double Top { get; set; }
        public int LineNumber { get; set; }
        public bool IsFloor { get; set; }
    }

    /// <summary>
    /// Extracts visible non-empty code lines as walkable/climbable platforms in viewport-relative coordinates.
    /// </summary>
    internal sealed class LinePlatformMap
    {
        public List<LinePlatform> Platforms { get; } = new List<LinePlatform>();

        public LinePlatform Floor { get; private set; } = new LinePlatform
        {
            Left = 4,
            Right = 300,
            Top = 200,
            LineNumber = -1,
            IsFloor = true,
        };

        public void Rebuild(IWpfTextView view, double floorMargin, double minWidth, double minTop)
        {
            Platforms.Clear();

            var vw = view.IsClosed ? 300.0 : Math.Max(40.0, view.ViewportWidth);
            var vh = view.IsClosed ? 200.0 : Math.Max(40.0, view.ViewportHeight);
            var maxRight = Math.Max(12.0, vw - 4.0);
            var floorTop = Math.Max(minTop + 8.0, vh - floorMargin);

            Floor = new LinePlatform
            {
                Left = 4.0,
                Right = maxRight,
                Top = floorTop,
                LineNumber = -1,
                IsFloor = true,
            };

            if (view.IsClosed || view.InLayout)
            {
                Platforms.Add(Floor);
                return;
            }

            try
            {
                foreach (var line in view.TextViewLines)
                {
                    if (line.VisibilityState != VisibilityState.FullyVisible)
                    {
                        continue;
                    }

                    var text = line.Extent.GetText();
                    if (string.IsNullOrWhiteSpace(text))
                    {
                        continue;
                    }

                    var firstNonWs = -1;
                    for (var i = 0; i < text.Length; i++)
                    {
                        if (!char.IsWhiteSpace(text[i]))
                        {
                            firstNonWs = i;
                            break;
                        }
                    }

                    if (firstNonWs < 0)
                    {
                        continue;
                    }

                    var bounds = line.GetCharacterBounds(line.Start + firstNonWs);
                    var left = Math.Max(4.0, Math.Min(maxRight, bounds.Left - view.ViewportLeft));
                    var right = Math.Max(4.0, Math.Min(maxRight, line.TextRight - view.ViewportLeft));
                    var top = line.Top - view.ViewportTop;

                    if (right - left < minWidth || top < minTop || top > Floor.Top - 8.0)
                    {
                        continue;
                    }

                    var lineNumber = line.Start.GetContainingLine().LineNumber;
                    Platforms.Add(new LinePlatform
                    {
                        Left = left,
                        Right = right,
                        Top = top,
                        LineNumber = lineNumber,
                        IsFloor = false,
                    });
                }
            }
            catch (Exception ex) when (
                ex is InvalidOperationException ||
                ex is ObjectDisposedException ||
                ex is ArgumentException)
            {
                // Layout may invalidate mid-iteration; keep floor fallback intact.
            }

            Platforms.Add(Floor);
        }

        public LinePlatform? FindByLine(int lineNumber)
        {
            for (var i = 0; i < Platforms.Count; i++)
            {
                var p = Platforms[i];
                if (!p.IsFloor && p.LineNumber == lineNumber)
                {
                    return p;
                }
            }
            return null;
        }

        public LinePlatform? FindLandingBetween(double xCenter, double prevBottom, double newBottom)
        {
            LinePlatform? best = null;
            for (var i = 0; i < Platforms.Count; i++)
            {
                var p = Platforms[i];
                if (p.Top > prevBottom - 0.5 &&
                    p.Top <= newBottom &&
                    xCenter >= p.Left - 4.0 &&
                    xCenter <= p.Right + 4.0)
                {
                    if (best == null || p.Top < best.Top)
                    {
                        best = p;
                    }
                }
            }

            if (best != null)
            {
                return best;
            }

            return newBottom >= Floor.Top ? Floor : null;
        }

        public LinePlatform? PickJumpTarget(
            LinePlatform from,
            double xCenter,
            Random rng,
            double maxDy = 150.0,
            double maxDx = 220.0)
        {
            var candidates = new List<LinePlatform>();
            for (var i = 0; i < Platforms.Count; i++)
            {
                var p = Platforms[i];
                if (ReferenceEquals(p, from)) continue;

                var dy = Math.Abs(p.Top - from.Top);
                if (dy <= 0.5 || dy > maxDy) continue;

                double gap = 0.0;
                if (xCenter < p.Left) gap = p.Left - xCenter;
                else if (xCenter > p.Right) gap = xCenter - p.Right;

                if (gap <= maxDx)
                {
                    candidates.Add(p);
                }
            }

            if (candidates.Count == 0)
            {
                return null;
            }

            return candidates[rng.Next(candidates.Count)];
        }

        public LinePlatform? PickClimbTarget(LinePlatform from, double xCenter, double maxDy = 180.0)
        {
            LinePlatform? nearest = null;
            for (var i = 0; i < Platforms.Count; i++)
            {
                var p = Platforms[i];
                if (p.IsFloor) continue;

                var dy = from.Top - p.Top;
                if (dy <= 4.0 || dy > maxDy) continue;

                if (xCenter >= p.Left - 6.0 && xCenter <= p.Right + 6.0)
                {
                    if (nearest == null || p.Top > nearest.Top)
                    {
                        nearest = p;
                    }
                }
            }

            return nearest;
        }
    }
}
