using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using MyCodingPet.Services;

namespace MyCodingPet.Visuals
{
    /// <summary>
    /// Desktop v4.0 2.5D Vector Chibi Overhaul for PetSprite:
    /// - Rich frozen 2.5D radial gradient body shading & top crown specular gloss
    /// - Layered glossy vector eyes (iris + species-tinted lower glow + twin white catchlights)
    /// - Distinct species silhouettes & accessories (Mochi tabby stripes & whiskers, Kitsune fluffy
    ///   cheeks & white-tipped brush tail, Kuro red collar & golden bell, Volty original lightning
    ///   tuft & spark cheeks, Sprout 5-leaf cape & flower bud, Byte OLED glare & ear-bolts,
    ///   Finny mask glare & dive gauge)
    /// - 3 new 2.5D Chibi species: Boo (Ghost), Pebble (Penguin), and Boba (Shiba)
    /// </summary>
    internal sealed partial class PetSprite
    {
        // Frozen 2.5D radial gradient brushes (zero per-frame allocations)
        private static readonly RadialGradientBrush CatBodyBrush = CreateChibiRadial(
            Color.FromRgb(255, 246, 228), Color.FromRgb(248, 218, 165), Color.FromRgb(226, 181, 121));
        private static readonly RadialGradientBrush FoxBodyBrush = CreateChibiRadial(
            Color.FromRgb(255, 206, 154), Color.FromRgb(250, 146, 78), Color.FromRgb(214, 96, 46));
        private static readonly RadialGradientBrush KuroBodyBrush = CreateChibiRadial(
            Color.FromRgb(96, 100, 128), Color.FromRgb(56, 58, 78), Color.FromRgb(34, 35, 50));
        private static readonly RadialGradientBrush VoltyBodyBrush = CreateChibiRadial(
            Color.FromRgb(255, 244, 163), Color.FromRgb(249, 214, 72), Color.FromRgb(227, 167, 38));
        private static readonly RadialGradientBrush BotBodyBrush = CreateChibiRadial(
            Color.FromRgb(186, 240, 252), Color.FromRgb(120, 202, 236), Color.FromRgb(74, 152, 198));
        private static readonly RadialGradientBrush FinnyBodyBrush = CreateChibiRadial(
            Color.FromRgb(96, 108, 154), Color.FromRgb(59, 66, 97), Color.FromRgb(36, 41, 66));
        private static readonly RadialGradientBrush GhostBodyBrush = CreateChibiRadial(
            Color.FromRgb(255, 255, 255), Color.FromRgb(234, 228, 255), Color.FromRgb(196, 184, 246));
        private static readonly RadialGradientBrush PenguinBodyBrush = CreateChibiRadial(
            Color.FromRgb(98, 118, 168), Color.FromRgb(58, 72, 112), Color.FromRgb(36, 46, 76));
        private static readonly RadialGradientBrush ShibaBodyBrush = CreateChibiRadial(
            Color.FromRgb(255, 226, 178), Color.FromRgb(234, 168, 92), Color.FromRgb(196, 124, 52));
        private static readonly RadialGradientBrush RexBodyBrush = CreateChibiRadial(
            Color.FromRgb(255, 224, 72), Color.FromRgb(255, 196, 12), Color.FromRgb(242, 159, 5));

        // Layered 2.5D rig containers
        private Canvas _chibiBackLayer = null!;
        private Canvas _chibiDetailLayer = null!;
        private Ellipse _bodyCrownGloss = null!;

        // Back-layer species props
        private Canvas _foxFluffyTailGroup = null!;
        private Canvas _shibaTailGroup = null!;
        private Canvas _penguinFlippersGroup = null!;
        private RotateTransform _leftFlipperRotate = null!;
        private RotateTransform _rightFlipperRotate = null!;
        private Canvas _ghostBodyGroup = null!;
        private TranslateTransform _ghostFloatOffset = null!;
        private Ellipse _ghostStarWisp = null!;
        private Polygon _foxLeftEarTip = null!;
        private Polygon _foxRightEarTip = null!;

        // Front-layer species detail groups
        private Canvas _catDetails = null!;
        private Canvas _foxDetails = null!;
        private Canvas _kuroDetails = null!;
        private Canvas _voltyDetails = null!;
        private Canvas _sproutDetails = null!;
        private Canvas _botDetails = null!;
        private Canvas _finnyDetails = null!;
        private Canvas _penguinDetails = null!;
        private Canvas _shibaDetails = null!;
        private Ellipse _botChestLed = null!;

        // Layered glossy vector eyes (shares gaze & squint transform with _eyesPanel)
        private StackPanel _glossyEyesPanel = null!;
        private Canvas _glossyLeftEye = null!;
        private Canvas _glossyRightEye = null!;
        private Ellipse _glossyLeftIris = null!;
        private Ellipse _glossyRightIris = null!;
        private Ellipse _glossyLeftGlow = null!;
        private Ellipse _glossyRightGlow = null!;
        private Polygon _chibiNose = null!;

        private static RadialGradientBrush CreateChibiRadial(Color highlight, Color mid, Color shadow)
        {
            var grad = new RadialGradientBrush
            {
                GradientOrigin = new Point(0.36, 0.26),
                Center = new Point(0.48, 0.48),
                RadiusX = 0.68,
                RadiusY = 0.68,
            };
            grad.GradientStops.Add(new GradientStop(highlight, 0.0));
            grad.GradientStops.Add(new GradientStop(mid, 0.58));
            grad.GradientStops.Add(new GradientStop(shadow, 1.0));
            grad.Freeze();
            return grad;
        }

        private void BuildChibiBackLayer()
        {
            var borderBrush = Frozen(DefaultBorderColor);
            var stroke = Math.Max(1.0, 1.45 * _k);

            _chibiBackLayer = new Canvas
            {
                Width = _size,
                Height = _size,
                IsHitTestVisible = false,
            };

            // 1. Kitsune lush fluffy orange tail with curved white tip (animated via _tailWag)
            _foxFluffyTailGroup = new Canvas
            {
                Width = _size,
                Height = _size,
                RenderTransform = _tailWag,
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false,
            };
            var foxTailGeom = new PathGeometry();
            var foxFig = new PathFigure { StartPoint = new Point(16 * _k, 58 * _k), IsClosed = true };
            foxFig.Segments.Add(new BezierSegment(new Point(2 * _k, 56 * _k), new Point(1 * _k, 36 * _k), new Point(13 * _k, 31 * _k), true));
            foxFig.Segments.Add(new BezierSegment(new Point(22 * _k, 34 * _k), new Point(23 * _k, 48 * _k), new Point(18 * _k, 57 * _k), true));
            foxTailGeom.Figures.Add(foxFig);
            foxTailGeom.Freeze();
            _foxFluffyTailGroup.Children.Add(new Path
            {
                Width = _size,
                Height = _size,
                Data = foxTailGeom,
                Fill = FoxBodyBrush,
                Stroke = Frozen(Color.FromRgb(118, 56, 30)),
                StrokeThickness = stroke,
                StrokeLineJoin = PenLineJoin.Round,
                IsHitTestVisible = false,
            });
            var foxTipGeom = new PathGeometry();
            var tipFig = new PathFigure { StartPoint = new Point(6 * _k, 40 * _k), IsClosed = true };
            tipFig.Segments.Add(new QuadraticBezierSegment(new Point(7 * _k, 31 * _k), new Point(14 * _k, 31 * _k), true));
            tipFig.Segments.Add(new QuadraticBezierSegment(new Point(17 * _k, 36 * _k), new Point(13 * _k, 41 * _k), true));
            foxTipGeom.Figures.Add(tipFig);
            foxTipGeom.Freeze();
            _foxFluffyTailGroup.Children.Add(new Path
            {
                Width = _size,
                Height = _size,
                Data = foxTipGeom,
                Fill = Frozen(Color.FromRgb(255, 248, 238)),
                IsHitTestVisible = false,
            });
            _chibiBackLayer.Children.Add(_foxFluffyTailGroup);

            // 2. Shiba fluffy curled donut tail (animated via _tailWag)
            _shibaTailGroup = new Canvas
            {
                Width = _size,
                Height = _size,
                RenderTransform = _tailWag,
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false,
            };
            var shibaTailOuter = new Ellipse
            {
                Width = 17 * _k,
                Height = 17 * _k,
                Fill = ShibaBodyBrush,
                Stroke = Frozen(Color.FromRgb(126, 78, 36)),
                StrokeThickness = stroke,
                IsHitTestVisible = false,
            };
            Canvas.SetLeft(shibaTailOuter, 4 * _k);
            Canvas.SetTop(shibaTailOuter, 40 * _k);
            var shibaTailInner = new Ellipse
            {
                Width = 8.5 * _k,
                Height = 8.5 * _k,
                Fill = Frozen(Color.FromRgb(255, 246, 230)),
                IsHitTestVisible = false,
            };
            Canvas.SetLeft(shibaTailInner, 8.2 * _k);
            Canvas.SetTop(shibaTailInner, 44.2 * _k);
            _shibaTailGroup.Children.Add(shibaTailOuter);
            _shibaTailGroup.Children.Add(shibaTailInner);
            _chibiBackLayer.Children.Add(_shibaTailGroup);

            // 3. Penguin animated side flippers
            _penguinFlippersGroup = new Canvas
            {
                Width = _size,
                Height = _size,
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false,
            };
            _leftFlipperRotate = new RotateTransform(16, 15 * _k, 45 * _k);
            _rightFlipperRotate = new RotateTransform(-16, 61 * _k, 45 * _k);
            var leftFlipper = new Ellipse
            {
                Width = 11 * _k,
                Height = 20 * _k,
                Fill = PenguinBodyBrush,
                Stroke = borderBrush,
                StrokeThickness = stroke,
                RenderTransform = _leftFlipperRotate,
                IsHitTestVisible = false,
            };
            Canvas.SetLeft(leftFlipper, 6.5 * _k);
            Canvas.SetTop(leftFlipper, 41 * _k);
            var rightFlipper = new Ellipse
            {
                Width = 11 * _k,
                Height = 20 * _k,
                Fill = PenguinBodyBrush,
                Stroke = borderBrush,
                StrokeThickness = stroke,
                RenderTransform = _rightFlipperRotate,
                IsHitTestVisible = false,
            };
            Canvas.SetLeft(rightFlipper, 58.5 * _k);
            Canvas.SetTop(rightFlipper, 41 * _k);
            _penguinFlippersGroup.Children.Add(leftFlipper);
            _penguinFlippersGroup.Children.Add(rightFlipper);
            _chibiBackLayer.Children.Add(_penguinFlippersGroup);

            // 4. Boo (Ghost) ethereal floating scalloped body + soft glow + hovering star wisp
            // (Floating translation is applied to _characterRig so body, face, hat, and aura stay locked together)
            _ghostBodyGroup = new Canvas
            {
                Width = _size,
                Height = _size,
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false,
            };
            var ghostAuraBrush = new RadialGradientBrush
            {
                GradientOrigin = new Point(0.5, 0.5),
                Center = new Point(0.5, 0.5),
                RadiusX = 0.5,
                RadiusY = 0.5,
            };
            ghostAuraBrush.GradientStops.Add(new GradientStop(Color.FromArgb(95, 180, 190, 254), 0.25));
            ghostAuraBrush.GradientStops.Add(new GradientStop(Color.FromArgb(0, 180, 190, 254), 1.0));
            ghostAuraBrush.Freeze();
            _ghostBodyGroup.Children.Add(new Ellipse
            {
                Width = 66 * _k,
                Height = 66 * _k,
                Fill = ghostAuraBrush,
                Margin = new Thickness(5 * _k, 4 * _k, 0, 0),
                IsHitTestVisible = false,
            });
            // Tiny stubby ghost arms
            var ghostLeftArm = new Ellipse
            {
                Width = 10 * _k,
                Height = 7 * _k,
                Fill = GhostBodyBrush,
                Stroke = Frozen(Color.FromRgb(126, 118, 178)),
                StrokeThickness = stroke,
                RenderTransform = new RotateTransform(-22, 5 * _k, 3.5 * _k),
                IsHitTestVisible = false,
            };
            Canvas.SetLeft(ghostLeftArm, 8 * _k);
            Canvas.SetTop(ghostLeftArm, 43 * _k);
            var ghostRightArm = new Ellipse
            {
                Width = 10 * _k,
                Height = 7 * _k,
                Fill = GhostBodyBrush,
                Stroke = Frozen(Color.FromRgb(126, 118, 178)),
                StrokeThickness = stroke,
                RenderTransform = new RotateTransform(22, 5 * _k, 3.5 * _k),
                IsHitTestVisible = false,
            };
            Canvas.SetLeft(ghostRightArm, 58 * _k);
            Canvas.SetTop(ghostRightArm, 43 * _k);
            _ghostBodyGroup.Children.Add(ghostLeftArm);
            _ghostBodyGroup.Children.Add(ghostRightArm);

            // Scalloped ghost body path (rounded dome + 3 cute wavy bottom wisps)
            var ghostGeom = new PathGeometry();
            var gFig = new PathFigure { StartPoint = new Point(14 * _k, 42 * _k), IsClosed = true };
            gFig.Segments.Add(new BezierSegment(new Point(14 * _k, 16 * _k), new Point(62 * _k, 16 * _k), new Point(62 * _k, 42 * _k), true));
            gFig.Segments.Add(new LineSegment(new Point(62 * _k, 61 * _k), true));
            gFig.Segments.Add(new QuadraticBezierSegment(new Point(56 * _k, 67 * _k), new Point(50 * _k, 60 * _k), true));
            gFig.Segments.Add(new QuadraticBezierSegment(new Point(44 * _k, 55 * _k), new Point(38 * _k, 62 * _k), true));
            gFig.Segments.Add(new QuadraticBezierSegment(new Point(32 * _k, 67 * _k), new Point(26 * _k, 60 * _k), true));
            gFig.Segments.Add(new QuadraticBezierSegment(new Point(20 * _k, 56 * _k), new Point(14 * _k, 61 * _k), true));
            ghostGeom.Figures.Add(gFig);
            ghostGeom.Freeze();
            _ghostBodyGroup.Children.Add(new Path
            {
                Width = _size,
                Height = _size,
                Data = ghostGeom,
                Fill = GhostBodyBrush,
                Stroke = Frozen(Color.FromRgb(126, 118, 178)),
                StrokeThickness = Math.Max(1.2, 1.8 * _k),
                StrokeLineJoin = PenLineJoin.Round,
                IsHitTestVisible = false,
            });

            // Hovering golden wisp spark above Boo's head
            _ghostStarWisp = new Ellipse
            {
                Width = 6.5 * _k,
                Height = 6.5 * _k,
                Fill = Frozen(Color.FromRgb(249, 226, 175)),
                Stroke = Frozen(Color.FromArgb(140, 255, 255, 255)),
                StrokeThickness = Math.Max(0.8, 1.0 * _k),
                IsHitTestVisible = false,
            };
            Canvas.SetLeft(_ghostStarWisp, 48 * _k);
            Canvas.SetTop(_ghostStarWisp, 12 * _k);
            _ghostBodyGroup.Children.Add(_ghostStarWisp);
            _chibiBackLayer.Children.Add(_ghostBodyGroup);

            _characterRig.Children.Add(_chibiBackLayer);
        }

        private void BuildChibiDetailLayer()
        {
            var stroke = Math.Max(0.9, 1.25 * _k);

            // Add blooming pastel-pink flower bud onto Sprout's existing swaying stem group!
            var petalBrush = Frozen(Color.FromRgb(245, 194, 231));
            var petalDark = Frozen(Color.FromRgb(243, 139, 168));
            var budCenter = new Ellipse
            {
                Width = 6.5 * _k,
                Height = 6.5 * _k,
                Fill = petalDark,
                Stroke = Frozen(Color.FromRgb(166, 77, 114)),
                StrokeThickness = Math.Max(0.7, 0.9 * _k),
                IsHitTestVisible = false,
            };
            Canvas.SetLeft(budCenter, 37.5 * _k);
            Canvas.SetTop(budCenter, 3.2 * _k);
            var budLeft = new Ellipse
            {
                Width = 5.0 * _k,
                Height = 5.0 * _k,
                Fill = petalBrush,
                IsHitTestVisible = false,
            };
            Canvas.SetLeft(budLeft, 35.0 * _k);
            Canvas.SetTop(budLeft, 4.5 * _k);
            var budRight = new Ellipse
            {
                Width = 5.0 * _k,
                Height = 5.0 * _k,
                Fill = petalBrush,
                IsHitTestVisible = false,
            };
            Canvas.SetLeft(budRight, 41.2 * _k);
            Canvas.SetTop(budRight, 4.5 * _k);
            _sproutStemGroup.Children.Add(budLeft);
            _sproutStemGroup.Children.Add(budRight);
            _sproutStemGroup.Children.Add(budCenter);

            _chibiDetailLayer = new Canvas
            {
                Width = _size,
                Height = _size,
                IsHitTestVisible = false,
            };

            // Subtle 2.5D top-left specular gloss arc (adds instant plush depth to all chibi bodies)
            _bodyCrownGloss = new Ellipse
            {
                Width = 20 * _k,
                Height = 8 * _k,
                Fill = Frozen(Color.FromArgb(95, 255, 255, 255)),
                RenderTransform = new RotateTransform(-14, 10 * _k, 4 * _k),
                IsHitTestVisible = false,
            };
            Canvas.SetLeft(_bodyCrownGloss, 21 * _k);
            Canvas.SetTop(_bodyCrownGloss, 25.5 * _k);
            _chibiDetailLayer.Children.Add(_bodyCrownGloss);

            // 1. Mochi (Cat): cream belly, 3 caramel forehead tabby stripes, tail stripes, delicate whiskers
            _catDetails = CreateDetailGroup();
            AddEllipse(_catDetails, 24 * _k, 16 * _k, 26 * _k, 50 * _k, Color.FromArgb(205, 255, 250, 240));
            var tabbyBrush = Frozen(Color.FromRgb(198, 134, 78));
            AddRoundedBar(_catDetails, 3.2 * _k, 9.5 * _k, 36.4 * _k, 23.5 * _k, tabbyBrush, 0);
            AddRoundedBar(_catDetails, 2.6 * _k, 7.2 * _k, 31.2 * _k, 24.5 * _k, tabbyBrush, -14);
            AddRoundedBar(_catDetails, 2.6 * _k, 7.2 * _k, 42.2 * _k, 24.5 * _k, tabbyBrush, 14);
            AddWhiskers(_catDetails, Color.FromRgb(138, 104, 78));
            // Subtle tabby stripes on curved tail base
            AddRoundedBar(_catDetails, 5.2 * _k, 2.3 * _k, 5.6 * _k, 42.0 * _k, tabbyBrush, -18);
            AddRoundedBar(_catDetails, 5.2 * _k, 2.3 * _k, 6.8 * _k, 48.0 * _k, tabbyBrush, -28);
            _chibiDetailLayer.Children.Add(_catDetails);

            // 2. Kitsune (Fox): fluffy white cheek tufts + white chest ruff + dark espresso ear tips
            _foxDetails = CreateDetailGroup();
            var foxCream = Color.FromRgb(255, 248, 236);
            AddEllipse(_foxDetails, 15 * _k, 9.5 * _k, 12.5 * _k, 44.5 * _k, foxCream);
            AddEllipse(_foxDetails, 15 * _k, 9.5 * _k, 48.5 * _k, 44.5 * _k, foxCream);
            AddEllipse(_foxDetails, 24 * _k, 15 * _k, 26 * _k, 51 * _k, foxCream);
            // Tiny center chest tuft highlight
            AddEllipse(_foxDetails, 10 * _k, 8 * _k, 33 * _k, 49 * _k, Color.FromArgb(235, 255, 252, 245));
            var foxEarTipBrush = Frozen(Color.FromRgb(74, 42, 28));
            _foxLeftEarTip = new Polygon
            {
                Points = new PointCollection
                {
                    new Point(18.5 * _k, 20.5 * _k),
                    new Point(22 * _k, 11 * _k),
                    new Point(27.2 * _k, 18.0 * _k),
                },
                Fill = foxEarTipBrush,
                RenderTransform = _leftEarLag,
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false,
            };
            _foxRightEarTip = new Polygon
            {
                Points = new PointCollection
                {
                    new Point(57.5 * _k, 20.5 * _k),
                    new Point(54 * _k, 11 * _k),
                    new Point(48.8 * _k, 18.0 * _k),
                },
                Fill = foxEarTipBrush,
                RenderTransform = _rightEarLag,
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false,
            };
            _characterRig.Children.Add(_foxLeftEarTip);
            _characterRig.Children.Add(_foxRightEarTip);
            _chibiDetailLayer.Children.Add(_foxDetails);

            // 3. Kuro (Black Cat): silver-dark whiskers + crimson-red collar + golden bell (nudged cleanly below mouth)
            _kuroDetails = CreateDetailGroup();
            AddWhiskers(_kuroDetails, Color.FromRgb(147, 153, 178));
            var collar = new Rectangle
            {
                Width = 34 * _k,
                Height = 4.4 * _k,
                RadiusX = 2.2 * _k,
                RadiusY = 2.2 * _k,
                Fill = Frozen(Color.FromRgb(224, 68, 86)),
                Stroke = Frozen(Color.FromRgb(110, 26, 40)),
                StrokeThickness = Math.Max(0.7, 0.9 * _k),
                IsHitTestVisible = false,
            };
            Canvas.SetLeft(collar, 21 * _k);
            Canvas.SetTop(collar, 59.8 * _k);
            _kuroDetails.Children.Add(collar);
            var bell = new Ellipse
            {
                Width = 7.4 * _k,
                Height = 7.4 * _k,
                Fill = Frozen(Color.FromRgb(249, 217, 73)),
                Stroke = Frozen(Color.FromRgb(145, 98, 28)),
                StrokeThickness = Math.Max(0.8, 1.0 * _k),
                IsHitTestVisible = false,
            };
            Canvas.SetLeft(bell, 34.3 * _k);
            Canvas.SetTop(bell, 61.0 * _k);
            _kuroDetails.Children.Add(bell);
            AddEllipse(_kuroDetails, 2.3 * _k, 1.9 * _k, 35.9 * _k, 62.4 * _k, Color.FromArgb(220, 255, 255, 255));
            _chibiDetailLayer.Children.Add(_kuroDetails);

            // 4. Volty (Original electric spark creature): cream tummy, amber forehead lightning tuft, cyan ear-bolt accents
            _voltyDetails = CreateDetailGroup();
            AddEllipse(_voltyDetails, 22 * _k, 14 * _k, 27 * _k, 51 * _k, Color.FromArgb(185, 255, 250, 218));
            var tuft = new Polygon
            {
                Points = new PointCollection
                {
                    new Point(33 * _k, 25 * _k),
                    new Point(38 * _k, 15.5 * _k),
                    new Point(39.5 * _k, 21.5 * _k),
                    new Point(44 * _k, 17.5 * _k),
                    new Point(42 * _k, 25.5 * _k),
                },
                Fill = Frozen(Color.FromRgb(255, 198, 42)),
                Stroke = Frozen(Color.FromRgb(139, 94, 52)),
                StrokeThickness = Math.Max(0.8, 1.1 * _k),
                StrokeLineJoin = PenLineJoin.Round,
                IsHitTestVisible = false,
            };
            _voltyDetails.Children.Add(tuft);
            // Subtle cyan spark dots inside Volty's glowing cheeks
            AddEllipse(_voltyDetails, 3.2 * _k, 3.2 * _k, 18.5 * _k, 45.5 * _k, Color.FromArgb(190, 255, 245, 180));
            AddEllipse(_voltyDetails, 3.2 * _k, 3.2 * _k, 54.0 * _k, 45.5 * _k, Color.FromArgb(190, 255, 245, 180));
            _chibiDetailLayer.Children.Add(_voltyDetails);

            // 5. Sprout (Forest Spirit): 5-leaf layered leaf-cape collar around neck!
            _sproutDetails = CreateDetailGroup();
            var capeLeafFill = Frozen(Color.FromRgb(126, 206, 118));
            var capeLeafLight = Frozen(Color.FromRgb(166, 227, 161));
            var capeStroke = Frozen(Color.FromRgb(64, 122, 62));
            var leafCoords = new (double X, double Y, double Angle, bool Light)[]
            {
                (17.5, 56.5, -34, false),
                (25.5, 59.0, -16, true),
                (34.5, 59.6, 0, false),
                (43.5, 59.0, 16, true),
                (51.5, 56.5, 34, false),
            };
            for (var i = 0; i < leafCoords.Length; i++)
            {
                var lc = leafCoords[i];
                var leaf = new Ellipse
                {
                    Width = 10.5 * _k,
                    Height = 6.2 * _k,
                    Fill = lc.Light ? capeLeafLight : capeLeafFill,
                    Stroke = capeStroke,
                    StrokeThickness = Math.Max(0.7, 0.95 * _k),
                    RenderTransform = new RotateTransform(lc.Angle, 5.25 * _k, 3.1 * _k),
                    IsHitTestVisible = false,
                };
                Canvas.SetLeft(leaf, lc.X * _k);
                Canvas.SetTop(leaf, lc.Y * _k);
                _sproutDetails.Children.Add(leaf);
            }
            _chibiDetailLayer.Children.Add(_sproutDetails);

            // 6. Byte (Bot): metallic ear-bolt pods + OLED diagonal glare + chest status LED bar
            _botDetails = CreateDetailGroup();
            var podBrush = Frozen(Color.FromRgb(88, 152, 204));
            var podStroke = Frozen(DefaultBorderColor);
            var leftPod = new Rectangle
            {
                Width = 5.5 * _k,
                Height = 14 * _k,
                RadiusX = 2.5 * _k,
                RadiusY = 2.5 * _k,
                Fill = podBrush,
                Stroke = podStroke,
                StrokeThickness = stroke,
                IsHitTestVisible = false,
            };
            Canvas.SetLeft(leftPod, 7.5 * _k);
            Canvas.SetTop(leftPod, 36 * _k);
            var rightPod = new Rectangle
            {
                Width = 5.5 * _k,
                Height = 14 * _k,
                RadiusX = 2.5 * _k,
                RadiusY = 2.5 * _k,
                Fill = podBrush,
                Stroke = podStroke,
                StrokeThickness = stroke,
                IsHitTestVisible = false,
            };
            Canvas.SetLeft(rightPod, 63 * _k);
            Canvas.SetTop(rightPod, 36 * _k);
            _botDetails.Children.Add(leftPod);
            _botDetails.Children.Add(rightPod);
            // Crisp diagonal OLED glass glare across visor
            AddRoundedBar(_botDetails, 2.0 * _k, 11.5 * _k, 23.0 * _k, 33.0 * _k, Frozen(Color.FromArgb(88, 255, 255, 255)), 24);
            AddRoundedBar(_botDetails, 1.3 * _k, 8.0 * _k, 27.0 * _k, 34.5 * _k, Frozen(Color.FromArgb(62, 255, 255, 255)), 24);
            // Chest LED status indicator
            var chestPlate = new Rectangle
            {
                Width = 22 * _k,
                Height = 6.5 * _k,
                RadiusX = 3 * _k,
                RadiusY = 3 * _k,
                Fill = Frozen(Color.FromRgb(49, 50, 68)),
                IsHitTestVisible = false,
            };
            Canvas.SetLeft(chestPlate, 27 * _k);
            Canvas.SetTop(chestPlate, 58.2 * _k);
            _botDetails.Children.Add(chestPlate);
            _botChestLed = new Ellipse
            {
                Width = 4.2 * _k,
                Height = 4.2 * _k,
                Fill = Frozen(Color.FromRgb(166, 227, 161)),
                IsHitTestVisible = false,
            };
            Canvas.SetLeft(_botChestLed, 30 * _k);
            Canvas.SetTop(_botChestLed, 59.3 * _k);
            _botDetails.Children.Add(_botChestLed);
            AddRoundedBar(_botDetails, 9 * _k, 2.2 * _k, 36.5 * _k, 60.3 * _k, Frozen(Color.FromRgb(137, 220, 235)), 0);
            _chibiDetailLayer.Children.Add(_botDetails);

            // 7. Finny (Scuba Diver): crisp diagonal mask glare + gold chest dive-gauge dial
            _finnyDetails = CreateDetailGroup();
            AddRoundedBar(_finnyDetails, 2.2 * _k, 11 * _k, 24 * _k, 32 * _k, Frozen(Color.FromArgb(145, 255, 255, 255)), 24);
            AddRoundedBar(_finnyDetails, 1.4 * _k, 8 * _k, 28 * _k, 33.5 * _k, Frozen(Color.FromArgb(115, 255, 255, 255)), 24);
            var gauge = new Ellipse
            {
                Width = 9 * _k,
                Height = 9 * _k,
                Fill = Frozen(Color.FromRgb(137, 220, 235)),
                Stroke = Frozen(Color.FromRgb(249, 217, 73)),
                StrokeThickness = Math.Max(1.0, 1.4 * _k),
                IsHitTestVisible = false,
            };
            Canvas.SetLeft(gauge, 33.5 * _k);
            Canvas.SetTop(gauge, 56.5 * _k);
            _finnyDetails.Children.Add(gauge);
            _chibiDetailLayer.Children.Add(_finnyDetails);

            // 8. Pebble (Penguin): heart-shaped snow-white face/tummy, orange beak, cozy red winter scarf!
            _penguinDetails = CreateDetailGroup();
            var snowWhite = Color.FromRgb(248, 250, 255);
            AddEllipse(_penguinDetails, 22 * _k, 20 * _k, 17 * _k, 31 * _k, snowWhite);
            AddEllipse(_penguinDetails, 22 * _k, 20 * _k, 37 * _k, 31 * _k, snowWhite);
            AddEllipse(_penguinDetails, 34 * _k, 27 * _k, 21 * _k, 39 * _k, snowWhite);
            // Cozy crimson scarf + fluttering tail (nudged below beak/mouth)
            var scarf = new Rectangle
            {
                Width = 38 * _k,
                Height = 5.6 * _k,
                RadiusX = 2.8 * _k,
                RadiusY = 2.8 * _k,
                Fill = Frozen(Color.FromRgb(230, 74, 96)),
                Stroke = Frozen(Color.FromRgb(130, 32, 48)),
                StrokeThickness = Math.Max(0.7, 0.95 * _k),
                IsHitTestVisible = false,
            };
            Canvas.SetLeft(scarf, 19 * _k);
            Canvas.SetTop(scarf, 57.5 * _k);
            _penguinDetails.Children.Add(scarf);
            var scarfTail = new Rectangle
            {
                Width = 6.2 * _k,
                Height = 10.5 * _k,
                RadiusX = 2.4 * _k,
                RadiusY = 2.4 * _k,
                Fill = Frozen(Color.FromRgb(243, 102, 120)),
                Stroke = Frozen(Color.FromRgb(130, 32, 48)),
                StrokeThickness = Math.Max(0.7, 0.9 * _k),
                RenderTransform = new RotateTransform(-14, 3 * _k, 0),
                IsHitTestVisible = false,
            };
            Canvas.SetLeft(scarfTail, 46.5 * _k);
            Canvas.SetTop(scarfTail, 59.5 * _k);
            _penguinDetails.Children.Add(scarfTail);
            // Cute golden-orange rounded penguin beak (positioned cleanly between glossy eyes and scarf)
            var beak = new Polygon
            {
                Points = new PointCollection
                {
                    new Point(34.2 * _k, 43.8 * _k),
                    new Point(41.8 * _k, 43.8 * _k),
                    new Point(38 * _k, 49.0 * _k),
                },
                Fill = Frozen(Color.FromRgb(250, 179, 80)),
                Stroke = Frozen(Color.FromRgb(168, 96, 26)),
                StrokeThickness = Math.Max(0.7, 0.95 * _k),
                StrokeLineJoin = PenLineJoin.Round,
                IsHitTestVisible = false,
            };
            _penguinDetails.Children.Add(beak);
            _chibiDetailLayer.Children.Add(_penguinDetails);

            // 9. Boba (Shiba Inu): cream cheeks/belly, twin cream maro eyebrow dots, teal coder bandana!
            _shibaDetails = CreateDetailGroup();
            var shibaCream = Color.FromRgb(255, 246, 228);
            AddEllipse(_shibaDetails, 16 * _k, 10 * _k, 13 * _k, 43.5 * _k, shibaCream);
            AddEllipse(_shibaDetails, 16 * _k, 10 * _k, 47 * _k, 43.5 * _k, shibaCream);
            AddEllipse(_shibaDetails, 28 * _k, 18 * _k, 24 * _k, 48 * _k, shibaCream);
            // Iconic twin cream Shiba eyebrow dots (maro)
            AddEllipse(_shibaDetails, 4.6 * _k, 3.2 * _k, 25.5 * _k, 31.8 * _k, shibaCream);
            AddEllipse(_shibaDetails, 4.6 * _k, 3.2 * _k, 45.8 * _k, 31.8 * _k, shibaCream);
            // Cozy teal bandana around neck (nudged cleanly below mouth)
            var bandana = new Polygon
            {
                Points = new PointCollection
                {
                    new Point(22 * _k, 59.0 * _k),
                    new Point(54 * _k, 59.0 * _k),
                    new Point(38 * _k, 67.2 * _k),
                },
                Fill = Frozen(Color.FromRgb(116, 199, 190)),
                Stroke = Frozen(Color.FromRgb(48, 114, 110)),
                StrokeThickness = Math.Max(0.8, 1.0 * _k),
                StrokeLineJoin = PenLineJoin.Round,
                IsHitTestVisible = false,
            };
            _shibaDetails.Children.Add(bandana);
            _chibiDetailLayer.Children.Add(_shibaDetails);

            _characterRig.Children.Add(_chibiDetailLayer);
        }

        private void BuildGlossyEyesAndNose(TransformGroup sharedEyeTransform)
        {
            _glossyLeftEye = CreateGlossyEyeVisual(out _glossyLeftIris, out _glossyLeftGlow);
            _glossyLeftEye.Margin = new Thickness(0, 0, 10 * _k, 0);
            _glossyRightEye = CreateGlossyEyeVisual(out _glossyRightIris, out _glossyRightGlow);

            _glossyEyesPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 12.5 * _k, 0, 0),
                RenderTransform = sharedEyeTransform,
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false,
            };
            _glossyEyesPanel.Children.Add(_glossyLeftEye);
            _glossyEyesPanel.Children.Add(_glossyRightEye);
            _faceGrid.Children.Add(_glossyEyesPanel);

            // Cute tiny chibi nose (shown on Cat, Fox, Kuro, Volty, Shiba)
            _chibiNose = new Polygon
            {
                Points = new PointCollection
                {
                    new Point(0, 0),
                    new Point(4.2 * _k, 0),
                    new Point(2.1 * _k, 2.6 * _k),
                },
                Fill = Frozen(Color.FromRgb(235, 130, 148)),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 0, 16.5 * _k),
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false,
            };
            _faceGrid.Children.Add(_chibiNose);
        }

        private Canvas CreateGlossyEyeVisual(out Ellipse iris, out Ellipse lowerGlow)
        {
            var d = 10.6 * _k;
            var eyeCanvas = new Canvas
            {
                Width = d,
                Height = d,
                IsHitTestVisible = false,
            };

            iris = new Ellipse
            {
                Width = d,
                Height = d,
                Fill = Frozen(Color.FromRgb(32, 28, 38)),
                Stroke = Frozen(Color.FromArgb(200, 20, 18, 28)),
                StrokeThickness = Math.Max(0.6, 0.8 * _k),
                IsHitTestVisible = false,
            };
            eyeCanvas.Children.Add(iris);

            lowerGlow = new Ellipse
            {
                Width = d * 0.62,
                Height = d * 0.36,
                Fill = Frozen(Color.FromRgb(186, 134, 82)),
                IsHitTestVisible = false,
            };
            Canvas.SetLeft(lowerGlow, d * 0.19);
            Canvas.SetTop(lowerGlow, d * 0.56);
            eyeCanvas.Children.Add(lowerGlow);

            // Large upper-left white catchlight
            var bigSpark = new Ellipse
            {
                Width = d * 0.36,
                Height = d * 0.36,
                Fill = Brushes.White,
                IsHitTestVisible = false,
            };
            Canvas.SetLeft(bigSpark, d * 0.16);
            Canvas.SetTop(bigSpark, d * 0.14);
            eyeCanvas.Children.Add(bigSpark);

            // Tiny lower-right secondary catchlight
            var smallSpark = new Ellipse
            {
                Width = d * 0.17,
                Height = d * 0.17,
                Fill = Frozen(Color.FromArgb(225, 255, 255, 255)),
                IsHitTestVisible = false,
            };
            Canvas.SetLeft(smallSpark, d * 0.64);
            Canvas.SetTop(smallSpark, d * 0.64);
            eyeCanvas.Children.Add(smallSpark);

            return eyeCanvas;
        }

        private void HideAllChibiDetails()
        {
            _bodyCrownGloss.Visibility = Visibility.Collapsed;
            _foxFluffyTailGroup.Visibility = Visibility.Collapsed;
            _foxLeftEarTip.Visibility = Visibility.Collapsed;
            _foxRightEarTip.Visibility = Visibility.Collapsed;
            _shibaTailGroup.Visibility = Visibility.Collapsed;
            _penguinFlippersGroup.Visibility = Visibility.Collapsed;
            _ghostBodyGroup.Visibility = Visibility.Collapsed;
            _catDetails.Visibility = Visibility.Collapsed;
            _foxDetails.Visibility = Visibility.Collapsed;
            _kuroDetails.Visibility = Visibility.Collapsed;
            _voltyDetails.Visibility = Visibility.Collapsed;
            _sproutDetails.Visibility = Visibility.Collapsed;
            _botDetails.Visibility = Visibility.Collapsed;
            _finnyDetails.Visibility = Visibility.Collapsed;
            _penguinDetails.Visibility = Visibility.Collapsed;
            _shibaDetails.Visibility = Visibility.Collapsed;
            _glossyEyesPanel.Visibility = Visibility.Collapsed;
            _chibiNose.Visibility = Visibility.Collapsed;
            _ghostFloatOffset.Y = 0.0;
        }

        private void ApplyChibiSpeciesStyle(PetSpecies species)
        {
            HideAllChibiDetails();

            if (species == PetSpecies.ClaudeCode || species == PetSpecies.Rex || _customSkinId.Length > 0)
            {
                return;
            }

            _bodyCrownGloss.Visibility = (species == PetSpecies.Bot || species == PetSpecies.Finny)
                ? Visibility.Collapsed
                : Visibility.Visible;

            var irisColor = species switch
            {
                // Glowing cyan OLED eyes on Byte's dark visor for crisp contrast
                PetSpecies.Bot => Color.FromRgb(42, 184, 224),
                PetSpecies.Kuro => Color.FromRgb(26, 48, 36),
                PetSpecies.Ghost => Color.FromRgb(42, 34, 72),
                _ => Color.FromRgb(36, 26, 28),
            };
            var glowColor = species switch
            {
                PetSpecies.Kuro => Color.FromRgb(122, 240, 168),
                PetSpecies.Bot => Color.FromRgb(175, 246, 255),
                PetSpecies.Ghost => Color.FromRgb(180, 190, 254),
                PetSpecies.Sprout => Color.FromRgb(130, 212, 126),
                PetSpecies.Finny => Color.FromRgb(116, 199, 236),
                PetSpecies.Penguin => Color.FromRgb(124, 160, 222),
                PetSpecies.Volty => Color.FromRgb(236, 162, 62),
                _ => Color.FromRgb(198, 134, 78),
            };
            var irisStroke = species == PetSpecies.Bot
                ? Frozen(Color.FromArgb(220, 165, 243, 252))
                : Frozen(Color.FromArgb(200, 20, 18, 28));
            _glossyLeftIris.Fill = Frozen(irisColor);
            _glossyRightIris.Fill = Frozen(irisColor);
            _glossyLeftIris.Stroke = irisStroke;
            _glossyRightIris.Stroke = irisStroke;
            _glossyLeftGlow.Fill = Frozen(glowColor);
            _glossyRightGlow.Fill = Frozen(glowColor);

            var noseVisible = species == PetSpecies.Cat ||
                              species == PetSpecies.Fox ||
                              species == PetSpecies.Kuro ||
                              species == PetSpecies.Volty ||
                              species == PetSpecies.Shiba;
            _chibiNose.Visibility = noseVisible ? Visibility.Visible : Visibility.Collapsed;
            if (noseVisible)
            {
                _chibiNose.Fill = species == PetSpecies.Fox || species == PetSpecies.Shiba
                    ? Frozen(Color.FromRgb(64, 42, 34))
                    : Frozen(Color.FromRgb(235, 130, 148));
            }

            switch (species)
            {
                case PetSpecies.Cat:
                    _catDetails.Visibility = Visibility.Visible;
                    break;
                case PetSpecies.Fox:
                    _foxFluffyTailGroup.Visibility = Visibility.Visible;
                    _foxLeftEarTip.Visibility = Visibility.Visible;
                    _foxRightEarTip.Visibility = Visibility.Visible;
                    _foxDetails.Visibility = Visibility.Visible;
                    break;
                case PetSpecies.Kuro:
                    _kuroDetails.Visibility = Visibility.Visible;
                    break;
                case PetSpecies.Volty:
                    _voltyDetails.Visibility = Visibility.Visible;
                    break;
                case PetSpecies.Sprout:
                    _sproutDetails.Visibility = Visibility.Visible;
                    break;
                case PetSpecies.Bot:
                    _botDetails.Visibility = Visibility.Visible;
                    break;
                case PetSpecies.Finny:
                    _finnyDetails.Visibility = Visibility.Visible;
                    break;
                case PetSpecies.Ghost:
                    _ghostBodyGroup.Visibility = Visibility.Visible;
                    break;
                case PetSpecies.Penguin:
                    _penguinFlippersGroup.Visibility = Visibility.Visible;
                    _penguinDetails.Visibility = Visibility.Visible;
                    break;
                case PetSpecies.Shiba:
                    _shibaTailGroup.Visibility = Visibility.Visible;
                    _shibaDetails.Visibility = Visibility.Visible;
                    break;
            }
        }

        private void SyncGlossyEyesForExpression(PetExpression expression)
        {
            if (_species == PetSpecies.ClaudeCode || _species == PetSpecies.Rex || _customSkinId.Length > 0)
            {
                _glossyEyesPanel.Visibility = Visibility.Collapsed;
                return;
            }

            // Use lush layered glossy vector eyes for open-eyed expressions;
            // fall back to styled text arcs/symbols for closed/cartoon expressions (^ ^, - -, ♥, ★, @, > <)
            var useGlossy = expression == PetExpression.Neutral ||
                            expression == PetExpression.Look ||
                            expression == PetExpression.TypingFocus ||
                            expression == PetExpression.Thinking ||
                            expression == PetExpression.Surprised ||
                            expression == PetExpression.Shy;

            _glossyEyesPanel.Visibility = useGlossy ? Visibility.Visible : Visibility.Collapsed;
            _eyesPanel.Visibility = useGlossy ? Visibility.Collapsed : Visibility.Visible;

            if (useGlossy)
            {
                var yMargin = (_species == PetSpecies.Bot || _species == PetSpecies.Finny) ? 10.5 * _k : 12.0 * _k;
                _glossyEyesPanel.Margin = new Thickness(0, yMargin, 0, 0);
            }
        }

        private void StepChibiMotion(double phaseSec, double walkIntensity, bool airborne, bool sleeping)
        {
            if (_species == PetSpecies.Ghost)
            {
                var bobAmp = sleeping ? 1.8 : 3.6;
                var bobSpeed = sleeping ? 2.2 : 3.6;
                var bob = Math.Sin(phaseSec * bobSpeed);
                // Moves _characterRig (body + face + hat + aura) together cleanly
                _ghostFloatOffset.Y = (bob * bobAmp - 2.0) * _k;
                _ghostStarWisp.Opacity = 0.55 + 0.45 * Math.Sin(phaseSec * 5.2);
                if (!airborne)
                {
                    var hoverScale = 0.88 + 0.12 * bob;
                    _shadowScale.ScaleX = hoverScale;
                    _shadowScale.ScaleY = hoverScale;
                    _shadow.Opacity = 0.65 + 0.18 * bob;
                }
            }
            else if (_species == PetSpecies.Penguin)
            {
                _ghostFloatOffset.Y = 0.0;
                var flapAmp = airborne ? 26.0 : (walkIntensity > 0.08 ? 16.0 * walkIntensity : 5.0);
                var flapWave = Math.Sin(phaseSec * (airborne ? 14.0 : 9.0)) * flapAmp;
                _leftFlipperRotate.Angle = 18.0 + flapWave;
                _rightFlipperRotate.Angle = -18.0 - flapWave;
            }
            else if (_ghostFloatOffset.Y != 0.0)
            {
                _ghostFloatOffset.Y = 0.0;
            }
        }

        private Canvas CreateDetailGroup() => new Canvas
        {
            Width = _size,
            Height = _size,
            Visibility = Visibility.Collapsed,
            IsHitTestVisible = false,
        };

        private void AddEllipse(Canvas parent, double w, double h, double left, double top, Color color)
        {
            var el = new Ellipse
            {
                Width = w,
                Height = h,
                Fill = Frozen(color),
                IsHitTestVisible = false,
            };
            Canvas.SetLeft(el, left);
            Canvas.SetTop(el, top);
            parent.Children.Add(el);
        }

        private void AddRoundedBar(Canvas parent, double w, double h, double left, double top, Brush fill, double angle)
        {
            var rect = new Rectangle
            {
                Width = w,
                Height = h,
                RadiusX = Math.Min(w, h) * 0.5,
                RadiusY = Math.Min(w, h) * 0.5,
                Fill = fill,
                RenderTransform = angle != 0 ? new RotateTransform(angle, w * 0.5, h * 0.5) : null,
                IsHitTestVisible = false,
            };
            Canvas.SetLeft(rect, left);
            Canvas.SetTop(rect, top);
            parent.Children.Add(rect);
        }

        private void AddWhiskers(Canvas parent, Color color)
        {
            var brush = Frozen(color);
            var th = Math.Max(0.8, 1.05 * _k);
            var lines = new (double X1, double Y1, double X2, double Y2)[]
            {
                (8.5, 45.5, 17.5, 46.8),
                (9.0, 50.0, 17.5, 49.5),
                (58.5, 46.8, 67.5, 45.5),
                (58.5, 49.5, 67.0, 50.0),
            };
            for (var i = 0; i < lines.Length; i++)
            {
                var l = lines[i];
                parent.Children.Add(new Line
                {
                    X1 = l.X1 * _k,
                    Y1 = l.Y1 * _k,
                    X2 = l.X2 * _k,
                    Y2 = l.Y2 * _k,
                    Stroke = brush,
                    StrokeThickness = th,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round,
                    IsHitTestVisible = false,
                });
            }
        }
    }
}
