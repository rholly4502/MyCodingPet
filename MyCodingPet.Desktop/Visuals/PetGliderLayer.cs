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
    /// Modular vector glider/parachute overlay rendered behind/above the pet while gliding down
    /// from the top of the monitor. Uses frozen brushes and pure RenderTransform animations
    /// (zero per-frame allocations or layout thrashing).
    /// </summary>
    internal sealed class PetGliderLayer : Canvas
    {
        private static readonly Color BorderColor = Color.FromRgb(49, 50, 68);
        private static readonly Dictionary<Color, SolidColorBrush> BrushCache = new Dictionary<Color, SolidColorBrush>();

        private readonly double _size;
        private readonly double _k;
        private readonly ScaleTransform _deployScale;
        private readonly RotateTransform _swayRotate;
        private readonly TranslateTransform _bobOffset;
        private readonly UIElement[] _gliderVisuals = new UIElement[Enum.GetValues(typeof(PetGlider)).Length];

        // Secondary animated parts for Jetpack flames & StarWings flap
        private readonly ScaleTransform _jetFlameScale;
        private readonly RotateTransform _leftWingFlap;
        private readonly RotateTransform _rightWingFlap;

        private Spring1D _deploySpring = new Spring1D(0.0);
        private Spring1D _swaySpring = new Spring1D(0.0);
        private PetGlider _activeGlider = PetGlider.LeafParachute;
        private bool _deployed;

        public PetGliderLayer(double size)
        {
            _size = size;
            _k = size / 76.0;

            Width = size;
            Height = size;
            ClipToBounds = false;
            IsHitTestVisible = false;
            Visibility = Visibility.Collapsed;

            _deployScale = new ScaleTransform(0.01, 0.01, size * 0.5, size * 0.35);
            _swayRotate = new RotateTransform(0.0, size * 0.5, size * 0.42);
            _bobOffset = new TranslateTransform(0.0, 0.0);

            var tg = new TransformGroup();
            tg.Children.Add(_deployScale);
            tg.Children.Add(_swayRotate);
            tg.Children.Add(_bobOffset);
            RenderTransform = tg;

            _jetFlameScale = new ScaleTransform(1.0, 1.0, 0.5, 0.0);
            _leftWingFlap = new RotateTransform(0.0, 26 * _k, 38 * _k);
            _rightWingFlap = new RotateTransform(0.0, 50 * _k, 38 * _k);

            BuildGliderVisuals();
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

        public bool IsDeployed => _deployed;

        public void SetDeployed(bool deployed, PetGlider effectiveGlider)
        {
            var resolved = effectiveGlider == PetGlider.Auto ? PetGlider.LeafParachute : effectiveGlider;
            if (_activeGlider != resolved)
            {
                _activeGlider = resolved;
                UpdateVisibleGlider();
            }

            if (_deployed == deployed)
            {
                return;
            }

            _deployed = deployed;
            if (_deployed)
            {
                UpdateVisibleGlider();
                Visibility = Visibility.Visible;
                _deploySpring.Impulse(5.5);
            }
        }

        public void ResetImmediate()
        {
            _deployed = false;
            _deploySpring.Snap(0.0);
            _swaySpring.Snap(0.0);
            _deployScale.ScaleX = 0.01;
            _deployScale.ScaleY = 0.01;
            _swayRotate.Angle = 0.0;
            _bobOffset.Y = 0.0;
            Visibility = Visibility.Collapsed;
        }

        public void Step(double now, double dt, double targetSwayDeg)
        {
            if (!_deployed && Visibility == Visibility.Collapsed)
            {
                return;
            }

            var targetScale = _deployed ? 1.0 : 0.0;
            var scale = _deploySpring.Step(targetScale, 240.0, 14.5, dt);
            if (!_deployed && scale <= 0.03)
            {
                ResetImmediate();
                return;
            }

            var clampedScale = PetMotionMath.Clamp(scale, 0.01, 1.24);
            _deployScale.ScaleX = clampedScale;
            _deployScale.ScaleY = clampedScale;

            var sway = _swaySpring.Step(targetSwayDeg, 120.0, 11.0, dt);
            _swayRotate.Angle = PetMotionMath.Clamp(sway, -22.0, 22.0);
            _bobOffset.Y = Math.Sin(now * 5.2) * 1.8 * _k;

            if (_activeGlider == PetGlider.MiniJetpack)
            {
                var flicker = 0.78 + 0.36 * Math.Abs(Math.Sin(now * 34.0));
                _jetFlameScale.ScaleY = flicker;
                _jetFlameScale.ScaleX = 0.90 + 0.16 * Math.Cos(now * 28.0);
            }
            else if (_activeGlider == PetGlider.StarWings)
            {
                var flap = Math.Sin(now * 10.5) * 18.0;
                _leftWingFlap.Angle = -10.0 + flap;
                _rightWingFlap.Angle = 10.0 - flap;
            }
        }

        private void UpdateVisibleGlider()
        {
            for (var i = 1; i < _gliderVisuals.Length; i++)
            {
                if (_gliderVisuals[i] != null)
                {
                    _gliderVisuals[i].Visibility = i == (int)_activeGlider
                        ? Visibility.Visible
                        : Visibility.Collapsed;
                }
            }
        }

        private void BuildGliderVisuals()
        {
            var stroke = Frozen(BorderColor);
            var thinStroke = Math.Max(0.9, 1.3 * _k);

            // 1. Leaf Parachute (cozy giant leaf + vine cords)
            var leafGroup = CreateGroup();
            leafGroup.Children.Add(MakeLine(20 * _k, -14 * _k, 30 * _k, 22 * _k, Frozen(Color.FromRgb(124, 179, 108)), thinStroke));
            leafGroup.Children.Add(MakeLine(56 * _k, -14 * _k, 46 * _k, 22 * _k, Frozen(Color.FromRgb(124, 179, 108)), thinStroke));
            leafGroup.Children.Add(MakeLine(38 * _k, -18 * _k, 38 * _k, 20 * _k, Frozen(Color.FromRgb(124, 179, 108)), thinStroke));

            var leafCanopy = new Path
            {
                Data = BuildLeafGeometry(),
                Fill = Frozen(Color.FromRgb(148, 226, 148)),
                Stroke = stroke,
                StrokeThickness = Math.Max(1.0, 1.5 * _k),
                IsHitTestVisible = false,
            };
            leafGroup.Children.Add(leafCanopy);
            leafGroup.Children.Add(MakeLine(12 * _k, -19 * _k, 64 * _k, -19 * _k, Frozen(Color.FromRgb(92, 168, 98)), Math.Max(1.0, 1.4 * _k)));
            _gliderVisuals[(int)PetGlider.LeafParachute] = leafGroup;
            Children.Add(leafGroup);

            // 2. Cozy Umbrella (pastel canopy + curved handle)
            var umbGroup = CreateGroup();
            umbGroup.Children.Add(MakeLine(38 * _k, -28 * _k, 38 * _k, 26 * _k, Frozen(Color.FromRgb(186, 148, 108)), Math.Max(1.6, 2.2 * _k)));
            var umbDome = new Path
            {
                Data = BuildUmbrellaGeometry(),
                Fill = Frozen(Color.FromRgb(245, 169, 184)),
                Stroke = stroke,
                StrokeThickness = Math.Max(1.0, 1.5 * _k),
                IsHitTestVisible = false,
            };
            var umbStripe = new Path
            {
                Data = BuildUmbrellaStripeGeometry(),
                Fill = Frozen(Color.FromRgb(252, 232, 238)),
                IsHitTestVisible = false,
            };
            umbGroup.Children.Add(umbDome);
            umbGroup.Children.Add(umbStripe);
            var umbTip = new Ellipse
            {
                Width = 5 * _k,
                Height = 5 * _k,
                Fill = Frozen(Color.FromRgb(249, 226, 175)),
                Stroke = stroke,
                StrokeThickness = Math.Max(0.8, 1.0 * _k),
            };
            SetLeft(umbTip, 35.5 * _k);
            SetTop(umbTip, -34 * _k);
            umbGroup.Children.Add(umbTip);
            _gliderVisuals[(int)PetGlider.CozyUmbrella] = umbGroup;
            Children.Add(umbGroup);

            // 3. Party Balloons (3 colorful balloons + strings)
            var balGroup = CreateGroup();
            var stringBrush = Frozen(Color.FromRgb(205, 214, 244));
            balGroup.Children.Add(MakeLine(20 * _k, -16 * _k, 34 * _k, 20 * _k, stringBrush, thinStroke));
            balGroup.Children.Add(MakeLine(38 * _k, -22 * _k, 38 * _k, 20 * _k, stringBrush, thinStroke));
            balGroup.Children.Add(MakeLine(56 * _k, -16 * _k, 42 * _k, 20 * _k, stringBrush, thinStroke));

            AddBalloon(balGroup, 10 * _k, -38 * _k, 20 * _k, 24 * _k, Color.FromRgb(243, 139, 168), stroke);
            AddBalloon(balGroup, 46 * _k, -38 * _k, 20 * _k, 24 * _k, Color.FromRgb(137, 180, 250), stroke);
            AddBalloon(balGroup, 27 * _k, -46 * _k, 22 * _k, 26 * _k, Color.FromRgb(249, 226, 175), stroke);
            _gliderVisuals[(int)PetGlider.PartyBalloons] = balGroup;
            Children.Add(balGroup);

            // 4. Mini Jetpack (twin thrusters + animated flames)
            var jetGroup = CreateGroup();
            var metalBrush = Frozen(Color.FromRgb(166, 173, 200));
            var accentBrush = Frozen(Color.FromRgb(137, 220, 235));
            var flameOuter = Frozen(Color.FromRgb(250, 179, 135));
            var flameInner = Frozen(Color.FromRgb(249, 226, 175));

            AddThruster(jetGroup, 9 * _k, 26 * _k, metalBrush, accentBrush, stroke, flameOuter, flameInner);
            AddThruster(jetGroup, 57 * _k, 26 * _k, metalBrush, accentBrush, stroke, flameOuter, flameInner);
            _gliderVisuals[(int)PetGlider.MiniJetpack] = jetGroup;
            Children.Add(jetGroup);

            // 5. Star Wings (translucent celestial wings with gentle flap)
            var wingGroup = CreateGroup();
            var wingFill = Frozen(Color.FromArgb(215, 249, 226, 175));
            var wingStroke = Frozen(Color.FromRgb(217, 166, 87));

            var leftWing = new Path
            {
                Data = BuildLeftWingGeometry(),
                Fill = wingFill,
                Stroke = wingStroke,
                StrokeThickness = Math.Max(1.0, 1.4 * _k),
                RenderTransform = _leftWingFlap,
                IsHitTestVisible = false,
            };
            var rightWing = new Path
            {
                Data = BuildRightWingGeometry(),
                Fill = wingFill,
                Stroke = wingStroke,
                StrokeThickness = Math.Max(1.0, 1.4 * _k),
                RenderTransform = _rightWingFlap,
                IsHitTestVisible = false,
            };
            wingGroup.Children.Add(leftWing);
            wingGroup.Children.Add(rightWing);
            _gliderVisuals[(int)PetGlider.StarWings] = wingGroup;
            Children.Add(wingGroup);

            UpdateVisibleGlider();
        }

        private Canvas CreateGroup()
        {
            return new Canvas
            {
                Width = _size,
                Height = _size,
                ClipToBounds = false,
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false,
            };
        }

        private static Line MakeLine(double x1, double y1, double x2, double y2, Brush stroke, double thickness)
        {
            return new Line
            {
                X1 = x1,
                Y1 = y1,
                X2 = x2,
                Y2 = y2,
                Stroke = stroke,
                StrokeThickness = thickness,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                IsHitTestVisible = false,
            };
        }

        private void AddBalloon(Canvas parent, double left, double top, double w, double h, Color fill, Brush stroke)
        {
            var ellipse = new Ellipse
            {
                Width = w,
                Height = h,
                Fill = Frozen(fill),
                Stroke = stroke,
                StrokeThickness = Math.Max(0.9, 1.3 * _k),
                IsHitTestVisible = false,
            };
            SetLeft(ellipse, left);
            SetTop(ellipse, top);
            parent.Children.Add(ellipse);

            var shine = new Ellipse
            {
                Width = w * 0.28,
                Height = h * 0.24,
                Fill = Frozen(Color.FromArgb(165, 255, 255, 255)),
                IsHitTestVisible = false,
            };
            SetLeft(shine, left + w * 0.22);
            SetTop(shine, top + h * 0.18);
            parent.Children.Add(shine);
        }

        private void AddThruster(
            Canvas parent,
            double left,
            double top,
            Brush metal,
            Brush accent,
            Brush stroke,
            Brush flameOuter,
            Brush flameInner)
        {
            var pod = new Border
            {
                Width = 10 * _k,
                Height = 22 * _k,
                CornerRadius = new CornerRadius(4 * _k),
                Background = metal,
                BorderBrush = stroke,
                BorderThickness = new Thickness(Math.Max(0.9, 1.3 * _k)),
                IsHitTestVisible = false,
            };
            SetLeft(pod, left);
            SetTop(pod, top);
            parent.Children.Add(pod);

            var stripe = new Rectangle
            {
                Width = 6 * _k,
                Height = 3.5 * _k,
                Fill = accent,
                RadiusX = 1.5 * _k,
                RadiusY = 1.5 * _k,
                IsHitTestVisible = false,
            };
            SetLeft(stripe, left + 2 * _k);
            SetTop(stripe, top + 5 * _k);
            parent.Children.Add(stripe);

            var flameHost = new Canvas
            {
                Width = 10 * _k,
                Height = 16 * _k,
                RenderTransformOrigin = new Point(0.5, 0.0),
                RenderTransform = _jetFlameScale,
                IsHitTestVisible = false,
            };
            SetLeft(flameHost, left);
            SetTop(flameHost, top + 21 * _k);

            var outerFlame = new Polygon
            {
                Points = new PointCollection
                {
                    new Point(1.5 * _k, 0),
                    new Point(8.5 * _k, 0),
                    new Point(5 * _k, 15 * _k),
                },
                Fill = flameOuter,
                IsHitTestVisible = false,
            };
            var innerFlame = new Polygon
            {
                Points = new PointCollection
                {
                    new Point(3 * _k, 0),
                    new Point(7 * _k, 0),
                    new Point(5 * _k, 9 * _k),
                },
                Fill = flameInner,
                IsHitTestVisible = false,
            };
            flameHost.Children.Add(outerFlame);
            flameHost.Children.Add(innerFlame);
            parent.Children.Add(flameHost);
        }

        private Geometry BuildLeafGeometry()
        {
            var fig = new PathFigure { StartPoint = new Point(8 * _k, -14 * _k), IsClosed = true };
            fig.Segments.Add(new QuadraticBezierSegment(new Point(38 * _k, -40 * _k), new Point(68 * _k, -14 * _k), true));
            fig.Segments.Add(new QuadraticBezierSegment(new Point(52 * _k, -6 * _k), new Point(38 * _k, -12 * _k), true));
            fig.Segments.Add(new QuadraticBezierSegment(new Point(24 * _k, -6 * _k), new Point(8 * _k, -14 * _k), true));
            var g = new PathGeometry();
            g.Figures.Add(fig);
            g.Freeze();
            return g;
        }

        private Geometry BuildUmbrellaGeometry()
        {
            var fig = new PathFigure { StartPoint = new Point(7 * _k, -10 * _k), IsClosed = true };
            fig.Segments.Add(new ArcSegment(new Point(69 * _k, -10 * _k), new Size(32 * _k, 24 * _k), 0, false, SweepDirection.Clockwise, true));
            fig.Segments.Add(new QuadraticBezierSegment(new Point(58 * _k, -15 * _k), new Point(48 * _k, -10 * _k), true));
            fig.Segments.Add(new QuadraticBezierSegment(new Point(38 * _k, -15 * _k), new Point(28 * _k, -10 * _k), true));
            fig.Segments.Add(new QuadraticBezierSegment(new Point(18 * _k, -15 * _k), new Point(7 * _k, -10 * _k), true));
            var g = new PathGeometry();
            g.Figures.Add(fig);
            g.Freeze();
            return g;
        }

        private Geometry BuildUmbrellaStripeGeometry()
        {
            var fig = new PathFigure { StartPoint = new Point(28 * _k, -11 * _k), IsClosed = true };
            fig.Segments.Add(new QuadraticBezierSegment(new Point(38 * _k, -33 * _k), new Point(48 * _k, -11 * _k), true));
            fig.Segments.Add(new QuadraticBezierSegment(new Point(38 * _k, -15 * _k), new Point(28 * _k, -11 * _k), true));
            var g = new PathGeometry();
            g.Figures.Add(fig);
            g.Freeze();
            return g;
        }

        private Geometry BuildLeftWingGeometry()
        {
            var fig = new PathFigure { StartPoint = new Point(26 * _k, 38 * _k), IsClosed = true };
            fig.Segments.Add(new QuadraticBezierSegment(new Point(-10 * _k, 14 * _k), new Point(-6 * _k, 34 * _k), true));
            fig.Segments.Add(new QuadraticBezierSegment(new Point(-2 * _k, 48 * _k), new Point(14 * _k, 48 * _k), true));
            fig.Segments.Add(new LineSegment(new Point(26 * _k, 44 * _k), true));
            var g = new PathGeometry();
            g.Figures.Add(fig);
            g.Freeze();
            return g;
        }

        private Geometry BuildRightWingGeometry()
        {
            var fig = new PathFigure { StartPoint = new Point(50 * _k, 38 * _k), IsClosed = true };
            fig.Segments.Add(new QuadraticBezierSegment(new Point(86 * _k, 14 * _k), new Point(82 * _k, 34 * _k), true));
            fig.Segments.Add(new QuadraticBezierSegment(new Point(78 * _k, 48 * _k), new Point(62 * _k, 48 * _k), true));
            fig.Segments.Add(new LineSegment(new Point(50 * _k, 44 * _k), true));
            var g = new PathGeometry();
            g.Figures.Add(fig);
            g.Freeze();
            return g;
        }
    }
}
