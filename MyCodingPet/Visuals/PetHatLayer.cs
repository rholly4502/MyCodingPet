using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using MyCodingPet.Services;

namespace MyCodingPet.Visuals
{
    /// <summary>
    /// Modular vector hats and accessories layer with independent spring follow-through physics.
    /// </summary>
    internal sealed class PetHatLayer : Canvas
    {
        private static readonly Color DefaultBorderColor = Color.FromRgb(49, 50, 68);
        private static readonly Dictionary<Color, SolidColorBrush> BrushCache = new Dictionary<Color, SolidColorBrush>();

        private readonly double _size;
        private readonly double _k;
        private readonly TranslateTransform _followOffset;
        private readonly RotateTransform _followTilt;
        private readonly UIElement[] _hatVisuals = new UIElement[Enum.GetValues(typeof(PetHat)).Length];

        private Spring1D _bounceSpring = new Spring1D(0.0);
        private Spring1D _tiltSpring = new Spring1D(0.0);

        public PetHatLayer(double size)
        {
            _size = size;
            _k = size / 76.0;

            Width = size;
            Height = size;
            IsHitTestVisible = false;

            _followOffset = new TranslateTransform(0, 0);
            _followTilt = new RotateTransform(0, size * 0.5, 22 * _k);
            var tg = new TransformGroup();
            tg.Children.Add(_followTilt);
            tg.Children.Add(_followOffset);
            RenderTransform = tg;

            BuildHatVisuals();
        }

        private static SolidColorBrush Frozen(Color color)
        {
            if (!BrushCache.TryGetValue(color, out var brush))
            {
                brush = new SolidColorBrush(color);
                brush.Freeze();
                BrushCache[color] = brush;
            }
            return brush;
        }

        public void SetHat(PetHat hat, PetSpecies species, bool detectiveOverride)
        {
            var effective = detectiveOverride ? PetHat.DetectiveHat : hat;

            for (var i = 1; i < _hatVisuals.Length; i++)
            {
                if (_hatVisuals[i] != null)
                {
                    _hatVisuals[i].Visibility = i == (int)effective ? Visibility.Visible : Visibility.Collapsed;
                }
            }

            double yOff = 0.0;
            if (effective != PetHat.None)
            {
                yOff = species == PetSpecies.ClaudeCode
                    ? 11.5 * _k
                    : species == PetSpecies.Claude
                        ? (effective == PetHat.CoolShades ? 3.0 : 3.5) * _k
                        : 0.0;
            }
            Margin = new Thickness(0, yOff, 0, 0);
        }

        public void Impulse(double verticalVelocity, double horizontalImpulse)
        {
            _bounceSpring.Impulse(verticalVelocity * 0.9);
            _tiltSpring.Impulse(horizontalImpulse * 0.8);
        }

        public void Step(double dt)
        {
            var hatY = _bounceSpring.Step(0.0, 230.0, 14.0, dt);
            var hatTilt = _tiltSpring.Step(0.0, 175.0, 12.5, dt);
            _followOffset.Y = PetMotionMath.Clamp(hatY * 0.032 * _k, -5.5 * _k, 4.5 * _k);
            _followTilt.Angle = PetMotionMath.Clamp(hatTilt * 0.35, -14.0, 14.0);
        }

        private void BuildHatVisuals()
        {
            var borderBrush = Frozen(DefaultBorderColor);

            // 1. Headphones
            var hpGroup = new Canvas { Width = _size, Height = _size, Visibility = Visibility.Collapsed, IsHitTestVisible = false };
            var arcFig = new PathFigure { StartPoint = new Point(12 * _k, 38 * _k), IsClosed = false };
            arcFig.Segments.Add(new ArcSegment(new Point(64 * _k, 38 * _k), new Size(27 * _k, 27 * _k), 0, false, SweepDirection.Clockwise, true));
            var arcGeom = new PathGeometry();
            arcGeom.Figures.Add(arcFig);
            arcGeom.Freeze();
            hpGroup.Children.Add(new Path
            {
                Data = arcGeom,
                Stroke = Frozen(Color.FromRgb(137, 180, 250)),
                StrokeThickness = Math.Max(2.0, 3.6 * _k),
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                IsHitTestVisible = false,
            });
            var cupBrush = Frozen(Color.FromRgb(88, 91, 112));
            var cupAccent = Frozen(Color.FromRgb(137, 220, 235));
            var leftCup = new Border
            {
                Width = 8.5 * _k,
                Height = 15 * _k,
                CornerRadius = new CornerRadius(4 * _k),
                Background = cupBrush,
                BorderBrush = cupAccent,
                BorderThickness = new Thickness(Math.Max(1.0, 1.4 * _k)),
                IsHitTestVisible = false,
            };
            SetLeft(leftCup, 7.5 * _k);
            SetTop(leftCup, 32 * _k);
            var rightCup = new Border
            {
                Width = 8.5 * _k,
                Height = 15 * _k,
                CornerRadius = new CornerRadius(4 * _k),
                Background = cupBrush,
                BorderBrush = cupAccent,
                BorderThickness = new Thickness(Math.Max(1.0, 1.4 * _k)),
                IsHitTestVisible = false,
            };
            SetLeft(rightCup, 60 * _k);
            SetTop(rightCup, 32 * _k);
            hpGroup.Children.Add(leftCup);
            hpGroup.Children.Add(rightCup);
            _hatVisuals[(int)PetHat.Headphones] = hpGroup;
            Children.Add(hpGroup);

            // 2. Cute Ribbon
            var ribGroup = new Canvas { Width = _size, Height = _size, Visibility = Visibility.Collapsed, IsHitTestVisible = false };
            var ribBrush = Frozen(Color.FromRgb(243, 139, 168));
            var ribLeft = new Polygon
            {
                Points = new PointCollection
                {
                    new Point(38 * _k, 19 * _k),
                    new Point(25 * _k, 13 * _k),
                    new Point(27 * _k, 23 * _k),
                },
                Fill = ribBrush,
                Stroke = borderBrush,
                StrokeThickness = Math.Max(0.8, 1.1 * _k),
                StrokeLineJoin = PenLineJoin.Round,
            };
            var ribRight = new Polygon
            {
                Points = new PointCollection
                {
                    new Point(38 * _k, 19 * _k),
                    new Point(51 * _k, 13 * _k),
                    new Point(49 * _k, 23 * _k),
                },
                Fill = ribBrush,
                Stroke = borderBrush,
                StrokeThickness = Math.Max(0.8, 1.1 * _k),
                StrokeLineJoin = PenLineJoin.Round,
            };
            var ribKnot = new Ellipse
            {
                Width = 6 * _k,
                Height = 6 * _k,
                Fill = Frozen(Color.FromRgb(245, 194, 231)),
                Stroke = borderBrush,
                StrokeThickness = Math.Max(0.8, 1.0 * _k),
            };
            SetLeft(ribKnot, 35 * _k);
            SetTop(ribKnot, 16 * _k);
            ribGroup.Children.Add(ribLeft);
            ribGroup.Children.Add(ribRight);
            ribGroup.Children.Add(ribKnot);
            _hatVisuals[(int)PetHat.Ribbon] = ribGroup;
            Children.Add(ribGroup);

            // 3. Cool Shades
            var shadesGroup = new Canvas { Width = _size, Height = _size, Visibility = Visibility.Collapsed, IsHitTestVisible = false };
            var frameBrush = Frozen(Color.FromRgb(24, 24, 37));
            var lensBorder = Frozen(Color.FromRgb(137, 220, 235));
            var leftLens = new Border
            {
                Width = 17 * _k,
                Height = 10 * _k,
                CornerRadius = new CornerRadius(2.5 * _k),
                Background = frameBrush,
                BorderBrush = lensBorder,
                BorderThickness = new Thickness(Math.Max(0.8, 1.1 * _k)),
            };
            SetLeft(leftLens, 19 * _k);
            SetTop(leftLens, 32 * _k);
            var rightLens = new Border
            {
                Width = 17 * _k,
                Height = 10 * _k,
                CornerRadius = new CornerRadius(2.5 * _k),
                Background = frameBrush,
                BorderBrush = lensBorder,
                BorderThickness = new Thickness(Math.Max(0.8, 1.1 * _k)),
            };
            SetLeft(rightLens, 40 * _k);
            SetTop(rightLens, 32 * _k);
            var bridge = new Rectangle
            {
                Width = 6 * _k,
                Height = Math.Max(1.5, 2.2 * _k),
                Fill = frameBrush,
            };
            SetLeft(bridge, 35 * _k);
            SetTop(bridge, 35 * _k);
            shadesGroup.Children.Add(leftLens);
            shadesGroup.Children.Add(rightLens);
            shadesGroup.Children.Add(bridge);
            _hatVisuals[(int)PetHat.CoolShades] = shadesGroup;
            Children.Add(shadesGroup);

            // 4. Detective Hat
            var detGroup = new Canvas { Width = _size, Height = _size, Visibility = Visibility.Collapsed, IsHitTestVisible = false };
            var detCloth = Frozen(Color.FromRgb(180, 138, 96));
            var detBand = Frozen(Color.FromRgb(88, 62, 42));
            var detBrim = new Border
            {
                Width = 44 * _k,
                Height = 5.5 * _k,
                CornerRadius = new CornerRadius(2.8 * _k),
                Background = detCloth,
                BorderBrush = borderBrush,
                BorderThickness = new Thickness(Math.Max(0.8, 1.1 * _k)),
            };
            SetLeft(detBrim, 16 * _k);
            SetTop(detBrim, 19 * _k);
            var detDome = new Border
            {
                Width = 28 * _k,
                Height = 12 * _k,
                CornerRadius = new CornerRadius(9 * _k, 9 * _k, 2 * _k, 2 * _k),
                Background = detCloth,
                BorderBrush = borderBrush,
                BorderThickness = new Thickness(Math.Max(0.8, 1.1 * _k)),
            };
            SetLeft(detDome, 24 * _k);
            SetTop(detDome, 9 * _k);
            var detStripe = new Rectangle
            {
                Width = 26 * _k,
                Height = 3.2 * _k,
                Fill = detBand,
            };
            SetLeft(detStripe, 25 * _k);
            SetTop(detStripe, 16.5 * _k);
            detGroup.Children.Add(detDome);
            detGroup.Children.Add(detStripe);
            detGroup.Children.Add(detBrim);
            _hatVisuals[(int)PetHat.DetectiveHat] = detGroup;
            Children.Add(detGroup);

            // 5. Wizard Hat
            var wizGroup = new Canvas { Width = _size, Height = _size, Visibility = Visibility.Collapsed, IsHitTestVisible = false };
            var wizCloth = Frozen(Color.FromRgb(136, 57, 239));
            var wizStar = Frozen(Color.FromRgb(249, 226, 175));
            var wizBrim = new Border
            {
                Width = 46 * _k,
                Height = 5.5 * _k,
                CornerRadius = new CornerRadius(2.8 * _k),
                Background = wizCloth,
                BorderBrush = borderBrush,
                BorderThickness = new Thickness(Math.Max(0.8, 1.1 * _k)),
            };
            SetLeft(wizBrim, 15 * _k);
            SetTop(wizBrim, 19 * _k);
            var wizCone = new Polygon
            {
                Points = new PointCollection
                {
                    new Point(23 * _k, 20 * _k),
                    new Point(42 * _k, 1.5 * _k),
                    new Point(53 * _k, 20 * _k),
                },
                Fill = wizCloth,
                Stroke = borderBrush,
                StrokeThickness = Math.Max(0.8, 1.1 * _k),
                StrokeLineJoin = PenLineJoin.Round,
            };
            var wizBadge = new TextBlock
            {
                Text = "✦",
                FontSize = Math.Max(5.5, 9 * _k),
                Foreground = wizStar,
                IsHitTestVisible = false,
            };
            SetLeft(wizBadge, 34 * _k);
            SetTop(wizBadge, 9.5 * _k);
            wizGroup.Children.Add(wizCone);
            wizGroup.Children.Add(wizBrim);
            wizGroup.Children.Add(wizBadge);
            _hatVisuals[(int)PetHat.WizardHat] = wizGroup;
            Children.Add(wizGroup);

            // 6. Royal Crown
            var crownGroup = new Canvas { Width = _size, Height = _size, Visibility = Visibility.Collapsed, IsHitTestVisible = false };
            var goldBrush = Frozen(Color.FromRgb(249, 217, 73));
            var crownPoly = new Polygon
            {
                Points = new PointCollection
                {
                    new Point(24 * _k, 21 * _k),
                    new Point(22 * _k, 8 * _k),
                    new Point(31 * _k, 14 * _k),
                    new Point(38 * _k, 5 * _k),
                    new Point(45 * _k, 14 * _k),
                    new Point(54 * _k, 8 * _k),
                    new Point(52 * _k, 21 * _k),
                },
                Fill = goldBrush,
                Stroke = Frozen(Color.FromRgb(180, 125, 25)),
                StrokeThickness = Math.Max(0.8, 1.2 * _k),
                StrokeLineJoin = PenLineJoin.Round,
            };
            var gem = new Ellipse
            {
                Width = 4.5 * _k,
                Height = 4.5 * _k,
                Fill = Frozen(Color.FromRgb(243, 139, 168)),
            };
            SetLeft(gem, 35.8 * _k);
            SetTop(gem, 14.5 * _k);
            crownGroup.Children.Add(crownPoly);
            crownGroup.Children.Add(gem);
            _hatVisuals[(int)PetHat.Crown] = crownGroup;
            Children.Add(crownGroup);
        }
    }
}
