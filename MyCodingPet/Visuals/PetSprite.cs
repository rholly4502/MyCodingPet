using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using MyCodingPet.Services;

namespace MyCodingPet.Visuals
{
    internal enum PetExpression
    {
        Neutral,
        Happy,
        Blink,
        Wink,
        Love,
        Sad,
        Sweat,
        Sleepy,
        Excited,
        Look,
        TypingFocus,
        Dizzy,
        Thinking,
        Idea,
        Proud,
        Surprised,
        Furious,
        Relieved,
        Cool,
        Shy,
    }

    /// <summary>
    /// Shared scalable, expressive WPF pet sprite used by both the Tool Window and Editor Viewport Adornment.
    /// Features acted face transitions, smooth eye gaze, secondary follow-through springs, breathing,
    /// unlockable hats/accessories, and rich Clawd &amp; companion species rigs.
    /// </summary>
    internal sealed class PetSprite : Grid
    {
        private static readonly double[] ClaudeRayLengths =
        {
            1.00, 0.78, 0.92, 0.70, 1.00, 0.82,
            0.95, 0.72, 0.98, 0.80, 0.90, 0.75,
        };

        private static readonly string[] ClawdMap =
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

        private static readonly Color DarkFaceColor = Color.FromRgb(30, 30, 46);
        private static readonly Color ClawdEyeDark = Color.FromRgb(27, 25, 24);
        private static readonly Color CreamFaceColor = Color.FromRgb(250, 249, 245);
        private static readonly Color DefaultBorderColor = Color.FromRgb(49, 50, 68);
        private static readonly Color TerracottaColor = Color.FromRgb(217, 119, 87);
        private static readonly Color TerracottaHighlight = Color.FromRgb(234, 148, 118);
        private static readonly Color TerracottaShadow = Color.FromRgb(184, 90, 58);

        private static readonly Dictionary<Color, SolidColorBrush> BrushCache = new Dictionary<Color, SolidColorBrush>();
        private static readonly RadialGradientBrush SproutBodyBrush = CreateSproutBodyBrush();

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

        private static RadialGradientBrush CreateSproutBodyBrush()
        {
            var grad = new RadialGradientBrush(
                Color.FromRgb(194, 242, 188),
                Color.FromRgb(140, 217, 134))
            {
                GradientOrigin = new Point(0.38, 0.32),
                Center = new Point(0.5, 0.5),
                RadiusX = 0.65,
                RadiusY = 0.65,
            };
            grad.Freeze();
            return grad;
        }

        private readonly double _size;
        private readonly double _k;

        private readonly Ellipse _shadow;
        private readonly ScaleTransform _shadowScale;

        private readonly Grid _characterRig;
        private readonly RotateTransform _bodyTilt;
        private readonly ScaleTransform _breathScale;

        private readonly Path _tail;
        private readonly RotateTransform _tailWag;
        private readonly Polygon _boltTail;
        private readonly RotateTransform _boltWag;

        private readonly PointCollection _defaultLeftEarPoints;
        private readonly PointCollection _defaultRightEarPoints;
        private readonly PointCollection _voltyLeftEarPoints;
        private readonly PointCollection _voltyRightEarPoints;

        private readonly Polygon _leftEar;
        private readonly Polygon _rightEar;
        private readonly Polygon _leftInnerEar;
        private readonly Polygon _rightInnerEar;
        private readonly Polygon _leftEarTip;
        private readonly Polygon _rightEarTip;
        private readonly RotateTransform _leftEarLag;
        private readonly RotateTransform _rightEarLag;

        private readonly Canvas _botAntennaGroup;
        private readonly Rectangle _botAntenna;
        private readonly Ellipse _botAntennaTip;
        private readonly RotateTransform _botAntennaLag;
        private readonly Border _botVisor;

        // Sprout (Stardew-inspired forest spirit)
        private readonly Canvas _sproutStemGroup;
        private readonly RotateTransform _sproutSway;

        // Finny (Dave the Diver-inspired scuba diver)
        private readonly Canvas _snorkelGroup;
        private readonly Path _snorkelTube;
        private readonly Ellipse _snorkelTip;
        private readonly RotateTransform _snorkelLag;
        private readonly Border _divingMask;

        private readonly Ellipse _leftFoot;
        private readonly Ellipse _rightFoot;
        private readonly TranslateTransform _leftFootOffset;
        private readonly TranslateTransform _rightFootOffset;

        private readonly Border _body;

        private readonly Ellipse _claudeGlow;
        private readonly ScaleTransform _claudePulse;
        private readonly Path _claudeRays;
        private readonly RotateTransform _claudeRaysRotate;
        private readonly ScaleTransform _claudeRaysScale;
        private readonly Ellipse _claudeDisc;

        // Clawd expressive pixel rig
        private readonly Canvas _pixelCanvas;
        private readonly double _clawdPixelSize;
        private readonly double _clawdOffsetY;
        private readonly Rectangle _pixLeftEye;
        private readonly Rectangle _pixRightEye;
        private readonly Rectangle _pixLeftBrow;
        private readonly Rectangle _pixRightBrow;
        private readonly RotateTransform _pixLeftBrowRotate;
        private readonly RotateTransform _pixRightBrowRotate;
        private readonly TextBlock _pixMouth;
        private readonly TranslateTransform _pixEyeGaze;
        private readonly TranslateTransform[] _clawdLegTransforms = new TranslateTransform[4];

        // Shared face overlay + acted transition + gaze
        private readonly Grid _faceGrid;
        private readonly TranslateTransform _faceOffset;
        private readonly ScaleTransform _faceScale;
        private readonly StackPanel _eyesPanel;
        private readonly TranslateTransform _eyeGazeOffset;
        private readonly ScaleTransform _eyeSquintScale;
        private readonly Ellipse _leftBlush;
        private readonly Ellipse _rightBlush;
        private readonly TextBlock _leftEye;
        private readonly TextBlock _rightEye;
        private readonly TextBlock _mouth;
        private readonly TextBlock _badge;

        // Unlockable hats & accessories with follow-through
        private readonly Canvas _hatCanvas;
        private readonly TranslateTransform _hatFollowOffset;
        private readonly RotateTransform _hatFollowTilt;
        private readonly UIElement[] _hatVisuals = new UIElement[(int)PetHat.Crown + 1];

        private PetSpecies _species = PetSpecies.Cat;
        private PetExpression _expression = PetExpression.Neutral;
        private PetSpecies? _appliedExprSpecies;
        private PetExpression? _appliedExpression;
        private PetHat _selectedHat = PetHat.None;
        private bool _detectiveOverride;
        private Color _lastBadgeColor;

        // Gaze & expression take state
        private double _gazeTargetX;
        private double _gazeTargetY;
        private double _gazeX;
        private double _gazeY;
        private double _exprTakeRemaining;

        // Secondary follow-through springs
        private Spring1D _secondaryYSpring = new Spring1D(0.0);
        private Spring1D _secondaryTiltSpring = new Spring1D(0.0);
        private Spring1D _hatBounceSpring = new Spring1D(0.0);
        private Spring1D _hatTiltSpring = new Spring1D(0.0);

        public PetSpecies Species => _species;
        public double SizePx => _size;

        public PetSprite(double size)
        {
            _size = size;
            _k = size / 76.0;

            Width = size;
            Height = size;
            Background = Brushes.Transparent;

            // Dynamic ground shadow
            _shadowScale = new ScaleTransform(1.0, 1.0, 23 * _k, 5 * _k);
            _shadow = new Ellipse
            {
                Width = 46 * _k,
                Height = 10 * _k,
                Fill = Frozen(Color.FromArgb(95, 0, 0, 0)),
                VerticalAlignment = VerticalAlignment.Bottom,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 1.5 * _k),
                RenderTransform = _shadowScale,
                IsHitTestVisible = false,
            };
            Children.Add(_shadow);

            // Rig container for tilt / lean + subtle volume-preserving breathing (no BitmapCache: children animate every frame)
            _bodyTilt = new RotateTransform(0, size / 2.0, size * 0.72);
            _breathScale = new ScaleTransform(1.0, 1.0, size / 2.0, size * 0.92);
            var rigTransform = new TransformGroup();
            rigTransform.Children.Add(_breathScale);
            rigTransform.Children.Add(_bodyTilt);

            _characterRig = new Grid
            {
                Width = size,
                Height = size,
                RenderTransform = rigTransform,
                IsHitTestVisible = false,
            };
            Children.Add(_characterRig);

            // Wagging curved tail (Cat / Fox / Kuro)
            var tailFigure = new PathFigure
            {
                StartPoint = new Point(16 * _k, 56 * _k),
                IsClosed = false,
            };
            tailFigure.Segments.Add(new QuadraticBezierSegment(
                new Point(3 * _k, 48 * _k),
                new Point(7 * _k, 35 * _k),
                true));
            var tailGeom = new PathGeometry();
            tailGeom.Figures.Add(tailFigure);
            tailGeom.Freeze();

            _tailWag = new RotateTransform(0, 16 * _k, 56 * _k);
            _tail = new Path
            {
                Width = size,
                Height = size,
                Data = tailGeom,
                StrokeThickness = Math.Max(2.5, 5.5 * _k),
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                RenderTransform = _tailWag,
                IsHitTestVisible = false,
            };
            _characterRig.Children.Add(_tail);

            // Lightning-bolt tail (Volty)
            _boltWag = new RotateTransform(0, 14 * _k, 58 * _k);
            _boltTail = new Polygon
            {
                Points = new PointCollection
                {
                    new Point(14 * _k, 58 * _k),
                    new Point(4 * _k, 48 * _k),
                    new Point(10 * _k, 46 * _k),
                    new Point(2 * _k, 34 * _k),
                    new Point(14 * _k, 40 * _k),
                    new Point(10 * _k, 43 * _k),
                    new Point(18 * _k, 52 * _k),
                },
                Fill = Frozen(Color.FromRgb(249, 217, 73)),
                Stroke = Frozen(Color.FromRgb(139, 94, 52)),
                StrokeThickness = Math.Max(1.0, 1.2 * _k),
                StrokeLineJoin = PenLineJoin.Round,
                RenderTransform = _boltWag,
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false,
            };
            _characterRig.Children.Add(_boltTail);

            // Finny snorkel tube behind/beside body with follow-through pivot
            var snorkelFig = new PathFigure
            {
                StartPoint = new Point(58 * _k, 40 * _k),
                IsClosed = false,
            };
            snorkelFig.Segments.Add(new QuadraticBezierSegment(
                new Point(65 * _k, 38 * _k),
                new Point(65 * _k, 18 * _k),
                true));
            var snorkelGeom = new PathGeometry();
            snorkelGeom.Figures.Add(snorkelFig);
            snorkelGeom.Freeze();

            _snorkelLag = new RotateTransform(0, 58 * _k, 40 * _k);
            _snorkelGroup = new Canvas
            {
                Width = size,
                Height = size,
                RenderTransform = _snorkelLag,
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false,
            };
            _snorkelTube = new Path
            {
                Width = size,
                Height = size,
                Data = snorkelGeom,
                Stroke = Frozen(Color.FromRgb(249, 226, 175)),
                StrokeThickness = Math.Max(2.0, 3.6 * _k),
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                IsHitTestVisible = false,
            };
            _snorkelTip = new Ellipse
            {
                Width = 6.5 * _k,
                Height = 6.5 * _k,
                Fill = Frozen(Color.FromRgb(250, 179, 135)),
                IsHitTestVisible = false,
            };
            Canvas.SetLeft(_snorkelTip, 61.8 * _k);
            Canvas.SetTop(_snorkelTip, 14.5 * _k);
            _snorkelGroup.Children.Add(_snorkelTube);
            _snorkelGroup.Children.Add(_snorkelTip);
            _characterRig.Children.Add(_snorkelGroup);

            // Stepping paws / feet
            _leftFootOffset = new TranslateTransform(0, 0);
            _rightFootOffset = new TranslateTransform(0, 0);
            _leftFoot = new Ellipse
            {
                Width = 11 * _k,
                Height = 7 * _k,
                Stroke = Frozen(DefaultBorderColor),
                StrokeThickness = Math.Max(1.0, 1.5 * _k),
                VerticalAlignment = VerticalAlignment.Bottom,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(-14 * _k, 0, 0, 4.5 * _k),
                RenderTransform = _leftFootOffset,
                IsHitTestVisible = false,
            };
            _rightFoot = new Ellipse
            {
                Width = 11 * _k,
                Height = 7 * _k,
                Stroke = Frozen(DefaultBorderColor),
                StrokeThickness = Math.Max(1.0, 1.5 * _k),
                VerticalAlignment = VerticalAlignment.Bottom,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(14 * _k, 0, 0, 4.5 * _k),
                RenderTransform = _rightFootOffset,
                IsHitTestVisible = false,
            };
            _characterRig.Children.Add(_leftFoot);
            _characterRig.Children.Add(_rightFoot);

            // Ear geometries (standard vs Volty long ears) with follow-through pivots
            _defaultLeftEarPoints = new PointCollection
            {
                new Point(14 * _k, 34 * _k),
                new Point(22 * _k, 11 * _k),
                new Point(34 * _k, 26 * _k),
            };
            _defaultRightEarPoints = new PointCollection
            {
                new Point(62 * _k, 34 * _k),
                new Point(54 * _k, 11 * _k),
                new Point(42 * _k, 26 * _k),
            };
            _voltyLeftEarPoints = new PointCollection
            {
                new Point(16 * _k, 36 * _k),
                new Point(12 * _k, 2 * _k),
                new Point(30 * _k, 24 * _k),
            };
            _voltyRightEarPoints = new PointCollection
            {
                new Point(60 * _k, 36 * _k),
                new Point(64 * _k, 2 * _k),
                new Point(46 * _k, 24 * _k),
            };
            _defaultLeftEarPoints.Freeze();
            _defaultRightEarPoints.Freeze();
            _voltyLeftEarPoints.Freeze();
            _voltyRightEarPoints.Freeze();

            _leftEarLag = new RotateTransform(0, 22 * _k, 30 * _k);
            _rightEarLag = new RotateTransform(0, 54 * _k, 30 * _k);

            var earBorderBrush = Frozen(DefaultBorderColor);
            var innerEarBrush = Frozen(Color.FromArgb(165, 243, 139, 168));
            var earTipBrush = Frozen(DarkFaceColor);

            _leftEar = new Polygon
            {
                Points = _defaultLeftEarPoints,
                Stroke = earBorderBrush,
                StrokeThickness = Math.Max(1.0, 1.4 * _k),
                StrokeLineJoin = PenLineJoin.Round,
                RenderTransform = _leftEarLag,
                IsHitTestVisible = false,
            };
            _rightEar = new Polygon
            {
                Points = _defaultRightEarPoints,
                Stroke = earBorderBrush,
                StrokeThickness = Math.Max(1.0, 1.4 * _k),
                StrokeLineJoin = PenLineJoin.Round,
                RenderTransform = _rightEarLag,
                IsHitTestVisible = false,
            };
            _leftInnerEar = new Polygon
            {
                Points = new PointCollection
                {
                    new Point(19 * _k, 30 * _k),
                    new Point(23 * _k, 18 * _k),
                    new Point(30 * _k, 26 * _k),
                },
                Fill = innerEarBrush,
                RenderTransform = _leftEarLag,
                IsHitTestVisible = false,
            };
            _rightInnerEar = new Polygon
            {
                Points = new PointCollection
                {
                    new Point(57 * _k, 30 * _k),
                    new Point(53 * _k, 18 * _k),
                    new Point(46 * _k, 26 * _k),
                },
                Fill = innerEarBrush,
                RenderTransform = _rightEarLag,
                IsHitTestVisible = false,
            };

            _leftEarTip = new Polygon
            {
                Points = new PointCollection
                {
                    new Point(13.5 * _k, 10 * _k),
                    new Point(12 * _k, 2 * _k),
                    new Point(18.5 * _k, 12 * _k),
                },
                Fill = earTipBrush,
                RenderTransform = _leftEarLag,
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false,
            };
            _rightEarTip = new Polygon
            {
                Points = new PointCollection
                {
                    new Point(62.5 * _k, 10 * _k),
                    new Point(64 * _k, 2 * _k),
                    new Point(57.5 * _k, 12 * _k),
                },
                Fill = earTipBrush,
                RenderTransform = _rightEarLag,
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false,
            };

            _characterRig.Children.Add(_leftEar);
            _characterRig.Children.Add(_rightEar);
            _characterRig.Children.Add(_leftInnerEar);
            _characterRig.Children.Add(_rightInnerEar);
            _characterRig.Children.Add(_leftEarTip);
            _characterRig.Children.Add(_rightEarTip);

            // Bot antenna with spring sway
            _botAntennaLag = new RotateTransform(0, 38 * _k, 22 * _k);
            _botAntennaGroup = new Canvas
            {
                Width = size,
                Height = size,
                RenderTransform = _botAntennaLag,
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false,
            };
            var antWidth = Math.Max(2.0, 4.0 * _k);
            _botAntenna = new Rectangle
            {
                Width = antWidth,
                Height = 14 * _k,
                Fill = Frozen(Color.FromRgb(137, 180, 250)),
                IsHitTestVisible = false,
            };
            Canvas.SetLeft(_botAntenna, 38 * _k - antWidth * 0.5);
            Canvas.SetTop(_botAntenna, 8 * _k);

            _botAntennaTip = new Ellipse
            {
                Width = 10 * _k,
                Height = 10 * _k,
                Fill = Frozen(Color.FromRgb(166, 227, 161)),
                Stroke = Frozen(DefaultBorderColor),
                StrokeThickness = Math.Max(0.8, 1.2 * _k),
                IsHitTestVisible = false,
            };
            Canvas.SetLeft(_botAntennaTip, 33 * _k);
            Canvas.SetTop(_botAntennaTip, 3 * _k);
            _botAntennaGroup.Children.Add(_botAntenna);
            _botAntennaGroup.Children.Add(_botAntennaTip);
            _characterRig.Children.Add(_botAntennaGroup);

            // Sprout swaying leaf stem
            _sproutSway = new RotateTransform(0, 38 * _k, 24 * _k);
            _sproutStemGroup = new Canvas
            {
                Width = size,
                Height = size,
                RenderTransform = _sproutSway,
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false,
            };
            var stemFig = new PathFigure
            {
                StartPoint = new Point(38 * _k, 26 * _k),
                IsClosed = false,
            };
            stemFig.Segments.Add(new QuadraticBezierSegment(
                new Point(37 * _k, 16 * _k),
                new Point(40 * _k, 10 * _k),
                true));
            var stemGeom = new PathGeometry();
            stemGeom.Figures.Add(stemFig);
            stemGeom.Freeze();
            _sproutStemGroup.Children.Add(new Path
            {
                Width = size,
                Height = size,
                Data = stemGeom,
                Stroke = Frozen(Color.FromRgb(104, 176, 100)),
                StrokeThickness = Math.Max(1.6, 2.8 * _k),
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                IsHitTestVisible = false,
            });
            var leafFill = Frozen(Color.FromRgb(166, 227, 161));
            var leafStroke = Frozen(Color.FromRgb(77, 138, 74));
            var mainLeaf = new Ellipse
            {
                Width = 14 * _k,
                Height = 7 * _k,
                Fill = leafFill,
                Stroke = leafStroke,
                StrokeThickness = Math.Max(0.9, 1.2 * _k),
                RenderTransform = new RotateTransform(-22, 7 * _k, 3.5 * _k),
                IsHitTestVisible = false,
            };
            Canvas.SetLeft(mainLeaf, 38 * _k);
            Canvas.SetTop(mainLeaf, 7 * _k);
            _sproutStemGroup.Children.Add(mainLeaf);

            var buddyLeaf = new Ellipse
            {
                Width = 9 * _k,
                Height = 5 * _k,
                Fill = leafFill,
                Stroke = leafStroke,
                StrokeThickness = Math.Max(0.8, 1.0 * _k),
                RenderTransform = new RotateTransform(25, 4.5 * _k, 2.5 * _k),
                IsHitTestVisible = false,
            };
            Canvas.SetLeft(buddyLeaf, 30 * _k);
            Canvas.SetTop(buddyLeaf, 11 * _k);
            _sproutStemGroup.Children.Add(buddyLeaf);
            _characterRig.Children.Add(_sproutStemGroup);

            // Standard body (Cat / Fox / Bot / Volty / Kuro / Sprout / Finny)
            _body = new Border
            {
                Width = 54 * _k,
                Height = 45 * _k,
                CornerRadius = new CornerRadius(22 * _k),
                BorderBrush = earBorderBrush,
                BorderThickness = new Thickness(Math.Max(1.2, 2 * _k)),
                VerticalAlignment = VerticalAlignment.Bottom,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 8.5 * _k),
                IsHitTestVisible = false,
            };
            _characterRig.Children.Add(_body);

            // Bot visor screen
            _botVisor = new Border
            {
                Width = 42 * _k,
                Height = 20 * _k,
                CornerRadius = new CornerRadius(6 * _k),
                Background = Frozen(DarkFaceColor),
                VerticalAlignment = VerticalAlignment.Bottom,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 24 * _k),
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false,
            };
            _characterRig.Children.Add(_botVisor);

            // Finny aqua diving mask (placed behind _faceGrid so eyes render crisply inside!)
            var maskGlass = new LinearGradientBrush(
                Color.FromRgb(137, 220, 235),
                Color.FromRgb(116, 199, 236),
                new Point(0, 0),
                new Point(1, 1));
            maskGlass.Freeze();
            _divingMask = new Border
            {
                Width = 44 * _k,
                Height = 21 * _k,
                CornerRadius = new CornerRadius(9 * _k),
                Background = maskGlass,
                BorderBrush = Frozen(Color.FromRgb(249, 217, 73)),
                BorderThickness = new Thickness(Math.Max(1.5, 2.4 * _k)),
                VerticalAlignment = VerticalAlignment.Bottom,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 24 * _k),
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false,
                Child = new Ellipse
                {
                    Width = 7 * _k,
                    Height = 3.5 * _k,
                    Fill = Frozen(Color.FromArgb(170, 255, 255, 255)),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(4 * _k, 2.5 * _k, 0, 0),
                    IsHitTestVisible = false,
                },
            };
            _characterRig.Children.Add(_divingMask);

            // Claude & Clawd warm radial glow aura
            var center = size / 2.0;
            var glowBrush = new RadialGradientBrush
            {
                GradientOrigin = new Point(0.5, 0.5),
                Center = new Point(0.5, 0.5),
                RadiusX = 0.5,
                RadiusY = 0.5,
            };
            glowBrush.GradientStops.Add(new GradientStop(Color.FromArgb(105, 217, 119, 87), 0.25));
            glowBrush.GradientStops.Add(new GradientStop(Color.FromArgb(0, 217, 119, 87), 1.0));
            glowBrush.Freeze();

            _claudePulse = new ScaleTransform(1.0, 1.0, center, center);
            _claudeGlow = new Ellipse
            {
                Width = size,
                Height = size,
                Fill = glowBrush,
                RenderTransform = _claudePulse,
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false,
            };
            _characterRig.Children.Add(_claudeGlow);

            var rInner = 0.15 * size;
            var rOuterMax = 0.45 * size;
            var rayGroup = new GeometryGroup();
            for (var i = 0; i < ClaudeRayLengths.Length; i++)
            {
                var rad = i * 30.0 * Math.PI / 180.0;
                var rOuter = rOuterMax * ClaudeRayLengths[i];
                var p1 = new Point(center + rInner * Math.Cos(rad), center + rInner * Math.Sin(rad));
                var p2 = new Point(center + rOuter * Math.Cos(rad), center + rOuter * Math.Sin(rad));
                rayGroup.Children.Add(new LineGeometry(p1, p2));
            }
            rayGroup.Freeze();

            _claudeRaysRotate = new RotateTransform(0, center, center);
            _claudeRaysScale = new ScaleTransform(1.0, 1.0, center, center);
            var rayTransform = new TransformGroup();
            rayTransform.Children.Add(_claudeRaysScale);
            rayTransform.Children.Add(_claudeRaysRotate);

            _claudeRays = new Path
            {
                Width = size,
                Height = size,
                Data = rayGroup,
                Stroke = Frozen(TerracottaColor),
                StrokeThickness = Math.Max(2.2, 0.095 * size),
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                RenderTransform = rayTransform,
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false,
            };

            var discBrush = new RadialGradientBrush(TerracottaHighlight, TerracottaColor)
            {
                GradientOrigin = new Point(0.38, 0.35),
                Center = new Point(0.5, 0.5),
                RadiusX = 0.65,
                RadiusY = 0.65,
            };
            discBrush.Freeze();
            _claudeDisc = new Ellipse
            {
                Width = 0.42 * size,
                Height = 0.42 * size,
                Fill = discBrush,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false,
            };
            _characterRig.Children.Add(_claudeRays);
            _characterRig.Children.Add(_claudeDisc);

            // Clawd (2-tone shaded Claude Code pixel mascot with expressive eyes, brows & mouth)
            _pixelCanvas = new Canvas
            {
                Width = size,
                Height = size,
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false,
            };
            _clawdPixelSize = size / 16.0;
            _clawdOffsetY = size - 2.5 * _k - ClawdMap.Length * _clawdPixelSize;
            for (var i = 0; i < _clawdLegTransforms.Length; i++)
            {
                _clawdLegTransforms[i] = new TranslateTransform(0, 0);
            }

            var clawdHighlightBrush = Frozen(TerracottaHighlight);
            var clawdBodyBrush = Frozen(TerracottaColor);
            var clawdShadowBrush = Frozen(TerracottaShadow);
            var legColMap = new[] { 3, 5, 10, 12 };

            for (var row = 0; row < ClawdMap.Length; row++)
            {
                var line = ClawdMap[row];
                for (var col = 0; col < line.Length; col++)
                {
                    var cell = line[col];
                    if (cell == '.') continue;

                    var fill = cell switch
                    {
                        'H' => clawdHighlightBrush,
                        'S' => clawdShadowBrush,
                        _ => clawdBodyBrush,
                    };

                    var px = new Rectangle
                    {
                        Width = _clawdPixelSize + 0.35,
                        Height = _clawdPixelSize + 0.35,
                        Fill = fill,
                        IsHitTestVisible = false,
                    };

                    if (row >= 7)
                    {
                        var legIdx = Array.IndexOf(legColMap, col);
                        if (legIdx >= 0)
                        {
                            px.RenderTransform = _clawdLegTransforms[legIdx];
                        }
                    }

                    Canvas.SetLeft(px, col * _clawdPixelSize);
                    Canvas.SetTop(px, _clawdOffsetY + row * _clawdPixelSize);
                    _pixelCanvas.Children.Add(px);
                }
            }

            _pixEyeGaze = new TranslateTransform(0, 0);
            var clawdEyeBrush = Frozen(ClawdEyeDark);
            _pixLeftEye = new Rectangle
            {
                Width = _clawdPixelSize * 1.15,
                Height = _clawdPixelSize * 2.1,
                Fill = clawdEyeBrush,
                RenderTransform = _pixEyeGaze,
                IsHitTestVisible = false,
            };
            _pixRightEye = new Rectangle
            {
                Width = _clawdPixelSize * 1.15,
                Height = _clawdPixelSize * 2.1,
                Fill = clawdEyeBrush,
                RenderTransform = _pixEyeGaze,
                IsHitTestVisible = false,
            };
            Canvas.SetLeft(_pixLeftEye, 5 * _clawdPixelSize);
            Canvas.SetTop(_pixLeftEye, _clawdOffsetY + 2 * _clawdPixelSize);
            Canvas.SetLeft(_pixRightEye, 10 * _clawdPixelSize);
            Canvas.SetTop(_pixRightEye, _clawdOffsetY + 2 * _clawdPixelSize);

            _pixLeftBrowRotate = new RotateTransform(0, _clawdPixelSize * 0.9, _clawdPixelSize * 0.25);
            _pixRightBrowRotate = new RotateTransform(0, _clawdPixelSize * 0.9, _clawdPixelSize * 0.25);
            var leftBrowGroup = new TransformGroup();
            leftBrowGroup.Children.Add(_pixLeftBrowRotate);
            leftBrowGroup.Children.Add(_pixEyeGaze);
            var rightBrowGroup = new TransformGroup();
            rightBrowGroup.Children.Add(_pixRightBrowRotate);
            rightBrowGroup.Children.Add(_pixEyeGaze);

            _pixLeftBrow = new Rectangle
            {
                Width = _clawdPixelSize * 1.8,
                Height = Math.Max(1.0, _clawdPixelSize * 0.45),
                Fill = clawdEyeBrush,
                RenderTransform = leftBrowGroup,
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false,
            };
            _pixRightBrow = new Rectangle
            {
                Width = _clawdPixelSize * 1.8,
                Height = Math.Max(1.0, _clawdPixelSize * 0.45),
                Fill = clawdEyeBrush,
                RenderTransform = rightBrowGroup,
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false,
            };
            Canvas.SetLeft(_pixLeftBrow, 4.6 * _clawdPixelSize);
            Canvas.SetTop(_pixLeftBrow, _clawdOffsetY + 1.2 * _clawdPixelSize);
            Canvas.SetLeft(_pixRightBrow, 9.6 * _clawdPixelSize);
            Canvas.SetTop(_pixRightBrow, _clawdOffsetY + 1.2 * _clawdPixelSize);

            _pixMouth = new TextBlock
            {
                Text = "ω",
                FontSize = Math.Max(5.0, _clawdPixelSize * 1.9),
                FontWeight = FontWeights.Bold,
                Foreground = clawdEyeBrush,
                RenderTransform = _pixEyeGaze,
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false,
            };
            Canvas.SetLeft(_pixMouth, 7.0 * _clawdPixelSize);
            Canvas.SetTop(_pixMouth, _clawdOffsetY + 3.8 * _clawdPixelSize);

            _pixelCanvas.Children.Add(_pixLeftEye);
            _pixelCanvas.Children.Add(_pixRightEye);
            _pixelCanvas.Children.Add(_pixLeftBrow);
            _pixelCanvas.Children.Add(_pixRightBrow);
            _pixelCanvas.Children.Add(_pixMouth);

            _characterRig.Children.Add(_pixelCanvas);

            // Shared face overlay with gaze & expression take transforms
            _eyeGazeOffset = new TranslateTransform(0, 0);
            _eyeSquintScale = new ScaleTransform(1.0, 1.0, 12 * _k, 6 * _k);
            var eyePanelTransform = new TransformGroup();
            eyePanelTransform.Children.Add(_eyeSquintScale);
            eyePanelTransform.Children.Add(_eyeGazeOffset);

            _leftEye = new TextBlock
            {
                Text = "●",
                FontSize = Math.Max(6.0, 10 * _k),
                Margin = new Thickness(0, 0, 12 * _k, 0),
                IsHitTestVisible = false,
            };
            _rightEye = new TextBlock
            {
                Text = "●",
                FontSize = Math.Max(6.0, 10 * _k),
                IsHitTestVisible = false,
            };
            _eyesPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 13 * _k, 0, 0),
                RenderTransform = eyePanelTransform,
                IsHitTestVisible = false,
            };
            _eyesPanel.Children.Add(_leftEye);
            _eyesPanel.Children.Add(_rightEye);

            var defaultBlush = Frozen(Color.FromArgb(145, 243, 139, 168));
            _leftBlush = new Ellipse
            {
                Width = 7.5 * _k,
                Height = 4.2 * _k,
                Fill = defaultBlush,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(6 * _k, 8 * _k, 0, 0),
                IsHitTestVisible = false,
            };
            _rightBlush = new Ellipse
            {
                Width = 7.5 * _k,
                Height = 4.2 * _k,
                Fill = defaultBlush,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 8 * _k, 6 * _k, 0),
                IsHitTestVisible = false,
            };

            _mouth = new TextBlock
            {
                Text = "ω",
                FontSize = Math.Max(6.5, 11 * _k),
                FontWeight = FontWeights.Bold,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 0, 7 * _k),
                IsHitTestVisible = false,
            };

            _faceOffset = new TranslateTransform(0, 0);
            _faceScale = new ScaleTransform(1.0, 1.0, 25 * _k, 21 * _k);
            var faceTransform = new TransformGroup();
            faceTransform.Children.Add(_faceScale);
            faceTransform.Children.Add(_faceOffset);

            _faceGrid = new Grid
            {
                Width = 50 * _k,
                Height = 42 * _k,
                VerticalAlignment = VerticalAlignment.Bottom,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 10 * _k),
                RenderTransform = faceTransform,
                IsHitTestVisible = false,
            };
            _faceGrid.Children.Add(_eyesPanel);
            _faceGrid.Children.Add(_leftBlush);
            _faceGrid.Children.Add(_rightBlush);
            _faceGrid.Children.Add(_mouth);
            _characterRig.Children.Add(_faceGrid);

            // Unlockable Hats & Accessories Layer (with follow-through physics)
            _hatFollowOffset = new TranslateTransform(0, 0);
            _hatFollowTilt = new RotateTransform(0, size * 0.5, 22 * _k);
            var hatTransform = new TransformGroup();
            hatTransform.Children.Add(_hatFollowTilt);
            hatTransform.Children.Add(_hatFollowOffset);

            _hatCanvas = new Canvas
            {
                Width = size,
                Height = size,
                RenderTransform = hatTransform,
                IsHitTestVisible = false,
            };
            BuildHatVisuals();
            _characterRig.Children.Add(_hatCanvas);

            // Floating reaction badge
            _badge = new TextBlock
            {
                Text = string.Empty,
                FontSize = Math.Max(9.5, 14 * _k),
                FontWeight = FontWeights.Bold,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 0, 1 * _k, 0),
                IsHitTestVisible = false,
            };
            Children.Add(_badge);

            SetSpecies(PetSpecies.Cat);
            SetExpression(PetExpression.Neutral);
            SetHat(PetHat.None);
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
            Canvas.SetLeft(leftCup, 7.5 * _k);
            Canvas.SetTop(leftCup, 32 * _k);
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
            Canvas.SetLeft(rightCup, 60 * _k);
            Canvas.SetTop(rightCup, 32 * _k);
            hpGroup.Children.Add(leftCup);
            hpGroup.Children.Add(rightCup);
            _hatVisuals[(int)PetHat.Headphones] = hpGroup;
            _hatCanvas.Children.Add(hpGroup);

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
            Canvas.SetLeft(ribKnot, 35 * _k);
            Canvas.SetTop(ribKnot, 16 * _k);
            ribGroup.Children.Add(ribLeft);
            ribGroup.Children.Add(ribRight);
            ribGroup.Children.Add(ribKnot);
            _hatVisuals[(int)PetHat.Ribbon] = ribGroup;
            _hatCanvas.Children.Add(ribGroup);

            // 3. Cool Shades (positioned over eyes!)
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
            Canvas.SetLeft(leftLens, 19 * _k);
            Canvas.SetTop(leftLens, 32 * _k);
            var rightLens = new Border
            {
                Width = 17 * _k,
                Height = 10 * _k,
                CornerRadius = new CornerRadius(2.5 * _k),
                Background = frameBrush,
                BorderBrush = lensBorder,
                BorderThickness = new Thickness(Math.Max(0.8, 1.1 * _k)),
            };
            Canvas.SetLeft(rightLens, 40 * _k);
            Canvas.SetTop(rightLens, 32 * _k);
            var bridge = new Rectangle
            {
                Width = 6 * _k,
                Height = Math.Max(1.5, 2.2 * _k),
                Fill = frameBrush,
            };
            Canvas.SetLeft(bridge, 35 * _k);
            Canvas.SetTop(bridge, 35 * _k);
            shadesGroup.Children.Add(leftLens);
            shadesGroup.Children.Add(rightLens);
            shadesGroup.Children.Add(bridge);
            _hatVisuals[(int)PetHat.CoolShades] = shadesGroup;
            _hatCanvas.Children.Add(shadesGroup);

            // 4. Detective Hat (Deerstalker/Fedora)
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
            Canvas.SetLeft(detBrim, 16 * _k);
            Canvas.SetTop(detBrim, 19 * _k);
            var detDome = new Border
            {
                Width = 28 * _k,
                Height = 12 * _k,
                CornerRadius = new CornerRadius(9 * _k, 9 * _k, 2 * _k, 2 * _k),
                Background = detCloth,
                BorderBrush = borderBrush,
                BorderThickness = new Thickness(Math.Max(0.8, 1.1 * _k)),
            };
            Canvas.SetLeft(detDome, 24 * _k);
            Canvas.SetTop(detDome, 9 * _k);
            var detStripe = new Rectangle
            {
                Width = 26 * _k,
                Height = 3.2 * _k,
                Fill = detBand,
            };
            Canvas.SetLeft(detStripe, 25 * _k);
            Canvas.SetTop(detStripe, 16.5 * _k);
            detGroup.Children.Add(detDome);
            detGroup.Children.Add(detStripe);
            detGroup.Children.Add(detBrim);
            _hatVisuals[(int)PetHat.DetectiveHat] = detGroup;
            _hatCanvas.Children.Add(detGroup);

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
            Canvas.SetLeft(wizBrim, 15 * _k);
            Canvas.SetTop(wizBrim, 19 * _k);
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
            Canvas.SetLeft(wizBadge, 34 * _k);
            Canvas.SetTop(wizBadge, 9.5 * _k);
            wizGroup.Children.Add(wizCone);
            wizGroup.Children.Add(wizBrim);
            wizGroup.Children.Add(wizBadge);
            _hatVisuals[(int)PetHat.WizardHat] = wizGroup;
            _hatCanvas.Children.Add(wizGroup);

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
            Canvas.SetLeft(gem, 35.8 * _k);
            Canvas.SetTop(gem, 14.5 * _k);
            crownGroup.Children.Add(crownPoly);
            crownGroup.Children.Add(gem);
            _hatVisuals[(int)PetHat.Crown] = crownGroup;
            _hatCanvas.Children.Add(crownGroup);
        }

        public void SetHat(PetHat hat, bool detectiveOverride = false)
        {
            _selectedHat = hat;
            _detectiveOverride = detectiveOverride;
            var effective = detectiveOverride ? PetHat.DetectiveHat : hat;

            for (var i = 1; i < _hatVisuals.Length; i++)
            {
                if (_hatVisuals[i] != null)
                {
                    _hatVisuals[i].Visibility = i == (int)effective ? Visibility.Visible : Visibility.Collapsed;
                }
            }

            UpdateHatSpeciesOffset(effective);
        }

        private void UpdateHatSpeciesOffset(PetHat effective)
        {
            double yOff = 0.0;
            if (effective == PetHat.CoolShades)
            {
                yOff = _species == PetSpecies.ClaudeCode
                    ? 11.5 * _k
                    : _species == PetSpecies.Claude
                        ? 3.0 * _k
                        : 0.0;
            }
            else if (effective != PetHat.None)
            {
                yOff = _species == PetSpecies.ClaudeCode
                    ? 11.5 * _k
                    : _species == PetSpecies.Claude
                        ? 3.5 * _k
                        : 0.0;
            }
            _hatCanvas.Margin = new Thickness(0, yOff, 0, 0);
        }

        public void SetSpecies(PetSpecies species)
        {
            _species = species;
            var isClaude = species == PetSpecies.Claude;
            var isClawd = species == PetSpecies.ClaudeCode;
            var isVolty = species == PetSpecies.Volty;
            var isBot = species == PetSpecies.Bot;
            var isSprout = species == PetSpecies.Sprout;
            var isFinny = species == PetSpecies.Finny;
            var hasCurvedTail = species == PetSpecies.Cat || species == PetSpecies.Fox || species == PetSpecies.Kuro;

            _claudeGlow.Visibility = (isClaude || isClawd) ? Visibility.Visible : Visibility.Collapsed;
            _claudeRays.Visibility = isClaude ? Visibility.Visible : Visibility.Collapsed;
            _claudeDisc.Visibility = isClaude ? Visibility.Visible : Visibility.Collapsed;
            _pixelCanvas.Visibility = isClawd ? Visibility.Visible : Visibility.Collapsed;
            _body.Visibility = (isClaude || isClawd) ? Visibility.Collapsed : Visibility.Visible;
            _faceGrid.Visibility = isClawd ? Visibility.Collapsed : Visibility.Visible;
            _botVisor.Visibility = isBot ? Visibility.Visible : Visibility.Collapsed;
            _tail.Visibility = hasCurvedTail ? Visibility.Visible : Visibility.Collapsed;
            _boltTail.Visibility = isVolty ? Visibility.Visible : Visibility.Collapsed;
            _leftFoot.Visibility = (isClaude || isClawd) ? Visibility.Collapsed : Visibility.Visible;
            _rightFoot.Visibility = (isClaude || isClawd) ? Visibility.Collapsed : Visibility.Visible;
            _leftEarTip.Visibility = isVolty ? Visibility.Visible : Visibility.Collapsed;
            _rightEarTip.Visibility = isVolty ? Visibility.Visible : Visibility.Collapsed;
            _sproutStemGroup.Visibility = isSprout ? Visibility.Visible : Visibility.Collapsed;
            _divingMask.Visibility = isFinny ? Visibility.Visible : Visibility.Collapsed;
            _snorkelGroup.Visibility = isFinny ? Visibility.Visible : Visibility.Collapsed;

            if (isClawd)
            {
                _leftEar.Visibility = Visibility.Collapsed;
                _rightEar.Visibility = Visibility.Collapsed;
                _leftInnerEar.Visibility = Visibility.Collapsed;
                _rightInnerEar.Visibility = Visibility.Collapsed;
                _botAntennaGroup.Visibility = Visibility.Collapsed;
            }
            else if (isClaude)
            {
                _leftEar.Visibility = Visibility.Collapsed;
                _rightEar.Visibility = Visibility.Collapsed;
                _leftInnerEar.Visibility = Visibility.Collapsed;
                _rightInnerEar.Visibility = Visibility.Collapsed;
                _botAntennaGroup.Visibility = Visibility.Collapsed;

                _faceGrid.Width = 0.42 * _size;
                _faceGrid.Height = 0.42 * _size;
                _faceGrid.VerticalAlignment = VerticalAlignment.Center;
                _faceGrid.Margin = new Thickness(0);

                _eyesPanel.Margin = new Thickness(0, 8 * _k, 0, 0);
                _leftEye.FontSize = Math.Max(5.2, 7.5 * _k);
                _rightEye.FontSize = Math.Max(5.2, 7.5 * _k);
                _leftEye.Margin = new Thickness(0, 0, 7 * _k, 0);

                _mouth.FontSize = Math.Max(5.5, 8.5 * _k);
                _mouth.Margin = new Thickness(0, 0, 0, 4 * _k);

                _leftBlush.Visibility = Visibility.Collapsed;
                _rightBlush.Visibility = Visibility.Collapsed;

                var creamBrush = Frozen(CreamFaceColor);
                _leftEye.Foreground = creamBrush;
                _rightEye.Foreground = creamBrush;
                _mouth.Foreground = creamBrush;
            }
            else
            {
                _leftEar.Points = isVolty ? _voltyLeftEarPoints : _defaultLeftEarPoints;
                _rightEar.Points = isVolty ? _voltyRightEarPoints : _defaultRightEarPoints;

                _body.Width = 54 * _k;
                _body.Height = 45 * _k;
                _leftFoot.Width = 11 * _k;
                _leftFoot.Height = 7 * _k;
                _rightFoot.Width = 11 * _k;
                _rightFoot.Height = 7 * _k;

                _faceGrid.Width = 50 * _k;
                _faceGrid.Height = 42 * _k;
                _faceGrid.VerticalAlignment = VerticalAlignment.Bottom;
                _faceGrid.Margin = new Thickness(0, 0, 0, 10 * _k);

                _eyesPanel.Margin = new Thickness(0, (isBot || isFinny) ? 11 * _k : 13 * _k, 0, 0);
                _leftEye.FontSize = Math.Max(6.0, 10 * _k);
                _rightEye.FontSize = Math.Max(6.0, 10 * _k);
                _leftEye.Margin = new Thickness(0, 0, 12 * _k, 0);

                _mouth.FontSize = Math.Max(6.5, 11 * _k);
                _mouth.Margin = new Thickness(0, 0, 0, isFinny ? 5 * _k : 7 * _k);

                _leftBlush.Width = (isVolty ? 9.5 : 7.5) * _k;
                _leftBlush.Height = (isVolty ? 7.0 : 4.2) * _k;
                _rightBlush.Width = (isVolty ? 9.5 : 7.5) * _k;
                _rightBlush.Height = (isVolty ? 7.0 : 4.2) * _k;
                _leftBlush.Visibility = (isBot || isFinny) ? Visibility.Collapsed : Visibility.Visible;
                _rightBlush.Visibility = (isBot || isFinny) ? Visibility.Collapsed : Visibility.Visible;

                var defaultBorder = Frozen(DefaultBorderColor);
                _body.BorderBrush = defaultBorder;
                _leftEar.Stroke = defaultBorder;
                _rightEar.Stroke = defaultBorder;
                _leftFoot.Stroke = defaultBorder;
                _rightFoot.Stroke = defaultBorder;

                var eyeBrush = isBot
                    ? Frozen(Color.FromRgb(137, 220, 235))
                    : species == PetSpecies.Kuro
                        ? Frozen(Color.FromRgb(166, 227, 161))
                        : Frozen(DarkFaceColor);
                var mouthBrush = (species == PetSpecies.Kuro || isFinny)
                    ? Frozen(Color.FromRgb(245, 224, 220))
                    : Frozen(DarkFaceColor);
                _leftEye.Foreground = eyeBrush;
                _rightEye.Foreground = eyeBrush;
                _mouth.Foreground = mouthBrush;

                switch (species)
                {
                    case PetSpecies.Cat:
                        var catBrush = Frozen(Color.FromRgb(249, 226, 175));
                        var catPaw = Frozen(Color.FromRgb(242, 205, 148));
                        _body.Background = catBrush;
                        _body.CornerRadius = new CornerRadius(22 * _k);
                        _leftEar.Fill = catBrush;
                        _rightEar.Fill = catBrush;
                        _tail.Stroke = catBrush;
                        _leftFoot.Fill = catPaw;
                        _rightFoot.Fill = catPaw;
                        _leftEar.Visibility = Visibility.Visible;
                        _rightEar.Visibility = Visibility.Visible;
                        _leftInnerEar.Visibility = Visibility.Visible;
                        _rightInnerEar.Visibility = Visibility.Visible;
                        _botAntennaGroup.Visibility = Visibility.Collapsed;
                        break;

                    case PetSpecies.Fox:
                        var foxBrush = Frozen(Color.FromRgb(250, 179, 135));
                        var foxEarBrush = Frozen(Color.FromRgb(235, 111, 146));
                        var foxPaw = Frozen(Color.FromRgb(232, 143, 101));
                        _body.Background = foxBrush;
                        _body.CornerRadius = new CornerRadius(20 * _k);
                        _leftEar.Fill = foxEarBrush;
                        _rightEar.Fill = foxEarBrush;
                        _tail.Stroke = foxBrush;
                        _leftFoot.Fill = foxPaw;
                        _rightFoot.Fill = foxPaw;
                        _leftEar.Visibility = Visibility.Visible;
                        _rightEar.Visibility = Visibility.Visible;
                        _leftInnerEar.Visibility = Visibility.Visible;
                        _rightInnerEar.Visibility = Visibility.Visible;
                        _botAntennaGroup.Visibility = Visibility.Collapsed;
                        break;

                    case PetSpecies.Bot:
                        var botBrush = Frozen(Color.FromRgb(137, 220, 235));
                        var botFoot = Frozen(Color.FromRgb(116, 199, 236));
                        _body.Background = botBrush;
                        _body.CornerRadius = new CornerRadius(10 * _k);
                        _leftFoot.Fill = botFoot;
                        _rightFoot.Fill = botFoot;
                        _leftEar.Visibility = Visibility.Collapsed;
                        _rightEar.Visibility = Visibility.Collapsed;
                        _leftInnerEar.Visibility = Visibility.Collapsed;
                        _rightInnerEar.Visibility = Visibility.Collapsed;
                        _botAntennaGroup.Visibility = Visibility.Visible;
                        break;

                    case PetSpecies.Volty:
                        var voltyBrush = Frozen(Color.FromRgb(249, 217, 73));
                        var voltyBorder = Frozen(Color.FromRgb(139, 94, 52));
                        var voltyPaw = Frozen(Color.FromRgb(232, 194, 58));
                        _body.Background = voltyBrush;
                        _body.BorderBrush = voltyBorder;
                        _body.CornerRadius = new CornerRadius(22 * _k);
                        _leftEar.Fill = voltyBrush;
                        _rightEar.Fill = voltyBrush;
                        _leftEar.Stroke = voltyBorder;
                        _rightEar.Stroke = voltyBorder;
                        _leftFoot.Fill = voltyPaw;
                        _rightFoot.Fill = voltyPaw;
                        _leftFoot.Stroke = voltyBorder;
                        _rightFoot.Stroke = voltyBorder;
                        _leftEar.Visibility = Visibility.Visible;
                        _rightEar.Visibility = Visibility.Visible;
                        _leftInnerEar.Visibility = Visibility.Collapsed;
                        _rightInnerEar.Visibility = Visibility.Collapsed;
                        _botAntennaGroup.Visibility = Visibility.Collapsed;
                        break;

                    case PetSpecies.Kuro:
                        var kuroBrush = Frozen(Color.FromRgb(69, 71, 90));
                        var kuroBorder = Frozen(Color.FromRgb(108, 112, 134));
                        var kuroPaw = Frozen(Color.FromRgb(88, 91, 112));
                        _body.Background = kuroBrush;
                        _body.BorderBrush = kuroBorder;
                        _body.CornerRadius = new CornerRadius(22 * _k);
                        _leftEar.Fill = kuroBrush;
                        _rightEar.Fill = kuroBrush;
                        _leftEar.Stroke = kuroBorder;
                        _rightEar.Stroke = kuroBorder;
                        _tail.Stroke = kuroBrush;
                        _leftFoot.Fill = kuroPaw;
                        _rightFoot.Fill = kuroPaw;
                        _leftFoot.Stroke = kuroBorder;
                        _rightFoot.Stroke = kuroBorder;
                        _leftEar.Visibility = Visibility.Visible;
                        _rightEar.Visibility = Visibility.Visible;
                        _leftInnerEar.Visibility = Visibility.Visible;
                        _rightInnerEar.Visibility = Visibility.Visible;
                        _botAntennaGroup.Visibility = Visibility.Collapsed;
                        break;

                    case PetSpecies.Sprout:
                        var sproutBorder = Frozen(Color.FromRgb(77, 138, 74));
                        var sproutFoot = Frozen(Color.FromRgb(104, 176, 100));
                        _body.Width = 50 * _k;
                        _body.Height = 48 * _k;
                        _body.Background = SproutBodyBrush;
                        _body.BorderBrush = sproutBorder;
                        _body.CornerRadius = new CornerRadius(25 * _k);
                        _leftFoot.Fill = sproutFoot;
                        _rightFoot.Fill = sproutFoot;
                        _leftFoot.Stroke = sproutBorder;
                        _rightFoot.Stroke = sproutBorder;
                        _leftEar.Visibility = Visibility.Collapsed;
                        _rightEar.Visibility = Visibility.Collapsed;
                        _leftInnerEar.Visibility = Visibility.Collapsed;
                        _rightInnerEar.Visibility = Visibility.Collapsed;
                        _botAntennaGroup.Visibility = Visibility.Collapsed;
                        break;

                    case PetSpecies.Finny:
                        var suitBrush = Frozen(Color.FromRgb(59, 66, 97));
                        var finnyTrim = Frozen(Color.FromRgb(249, 217, 73));
                        _body.Width = 52 * _k;
                        _body.Height = 45 * _k;
                        _body.Background = suitBrush;
                        _body.BorderBrush = finnyTrim;
                        _body.CornerRadius = new CornerRadius(20 * _k);
                        _leftFoot.Width = 14 * _k;
                        _leftFoot.Height = 7.5 * _k;
                        _rightFoot.Width = 14 * _k;
                        _rightFoot.Height = 7.5 * _k;
                        _leftFoot.Fill = finnyTrim;
                        _rightFoot.Fill = finnyTrim;
                        _leftFoot.Stroke = defaultBorder;
                        _rightFoot.Stroke = defaultBorder;
                        _leftEar.Visibility = Visibility.Collapsed;
                        _rightEar.Visibility = Visibility.Collapsed;
                        _leftInnerEar.Visibility = Visibility.Collapsed;
                        _rightInnerEar.Visibility = Visibility.Collapsed;
                        _botAntennaGroup.Visibility = Visibility.Collapsed;
                        break;
                }
            }

            SetHat(_selectedHat, _detectiveOverride);
            SetExpression(_expression);
        }

        public void SetGazeTarget(double lookX, double lookY)
        {
            _gazeTargetX = PetMotionMath.Clamp(lookX, -1.0, 1.0);
            _gazeTargetY = PetMotionMath.Clamp(lookY, -1.0, 1.0);
        }

        public void ImpulseSecondary(double verticalVelocity, double horizontalImpulse)
        {
            _secondaryYSpring.Impulse(verticalVelocity);
            _secondaryTiltSpring.Impulse(horizontalImpulse);
            _hatBounceSpring.Impulse(verticalVelocity * 0.9);
            _hatTiltSpring.Impulse(horizontalImpulse * 0.8);
        }

        public void SetExpression(PetExpression expression)
        {
            if (_appliedExpression == expression && _appliedExprSpecies == _species)
            {
                return;
            }

            var prev = _appliedExpression;
            _expression = expression;
            _appliedExpression = expression;
            _appliedExprSpecies = _species;

            if (prev.HasValue && prev.Value != expression &&
                expression != PetExpression.Blink && prev.Value != PetExpression.Blink)
            {
                _exprTakeRemaining = 0.085;
            }

            if (_species == PetSpecies.ClaudeCode)
            {
                ApplyClawdExpression(expression);
                return;
            }

            var neutralMouth = _species == PetSpecies.Bot ? "─" : "ω";

            if (_species == PetSpecies.Volty)
            {
                _leftBlush.Fill = Frozen(Color.FromArgb(235, 243, 139, 139));
                _rightBlush.Fill = Frozen(Color.FromArgb(235, 243, 139, 139));
            }
            else
            {
                var isWarm = expression == PetExpression.Love
                    || expression == PetExpression.Happy
                    || expression == PetExpression.Excited
                    || expression == PetExpression.Shy
                    || expression == PetExpression.Proud;
                var blushAlpha = _species == PetSpecies.Kuro
                    ? (byte)(isWarm ? 110 : 65)
                    : (byte)(expression == PetExpression.Shy ? 245 : isWarm ? 220 : 130);
                var blushBrush = Frozen(Color.FromArgb(blushAlpha, 243, 139, 168));
                _leftBlush.Fill = blushBrush;
                _rightBlush.Fill = blushBrush;
            }

            if (_species == PetSpecies.Bot)
            {
                var ledColor = expression switch
                {
                    PetExpression.Happy or PetExpression.Excited or PetExpression.Love or PetExpression.Idea or PetExpression.Proud or PetExpression.Relieved
                        => Color.FromRgb(166, 227, 161),
                    PetExpression.Sad or PetExpression.Sweat or PetExpression.Dizzy or PetExpression.Furious
                        => Color.FromRgb(243, 139, 168),
                    PetExpression.Sleepy or PetExpression.Thinking
                        => Color.FromRgb(249, 226, 175),
                    _ => Color.FromRgb(137, 180, 250),
                };
                _botAntennaTip.Fill = Frozen(ledColor);
            }

            switch (expression)
            {
                case PetExpression.Neutral:
                    _leftEye.Text = "●";
                    _rightEye.Text = "●";
                    _mouth.Text = neutralMouth;
                    break;
                case PetExpression.Happy:
                    _leftEye.Text = "^";
                    _rightEye.Text = "^";
                    _mouth.Text = "ω";
                    break;
                case PetExpression.Blink:
                    _leftEye.Text = "–";
                    _rightEye.Text = "–";
                    _mouth.Text = neutralMouth;
                    break;
                case PetExpression.Wink:
                    _leftEye.Text = "^";
                    _rightEye.Text = "●";
                    _mouth.Text = "ω";
                    break;
                case PetExpression.Love:
                    _leftEye.Text = "♥";
                    _rightEye.Text = "♥";
                    _mouth.Text = "ω";
                    break;
                case PetExpression.Sad:
                    _leftEye.Text = ">";
                    _rightEye.Text = "<";
                    _mouth.Text = "︵";
                    break;
                case PetExpression.Sweat:
                    _leftEye.Text = "•";
                    _rightEye.Text = "•";
                    _mouth.Text = "﹏";
                    break;
                case PetExpression.Sleepy:
                    _leftEye.Text = "–";
                    _rightEye.Text = "–";
                    _mouth.Text = "o";
                    break;
                case PetExpression.Excited:
                    _leftEye.Text = "★";
                    _rightEye.Text = "★";
                    _mouth.Text = "▽";
                    break;
                case PetExpression.Look:
                    _leftEye.Text = "◕";
                    _rightEye.Text = "◕";
                    _mouth.Text = "o";
                    break;
                case PetExpression.TypingFocus:
                    _leftEye.Text = "◉";
                    _rightEye.Text = "◉";
                    _mouth.Text = neutralMouth;
                    break;
                case PetExpression.Dizzy:
                    _leftEye.Text = "@";
                    _rightEye.Text = "@";
                    _mouth.Text = "﹏";
                    break;
                case PetExpression.Thinking:
                    _leftEye.Text = "◔";
                    _rightEye.Text = "◔";
                    _mouth.Text = "~";
                    break;
                case PetExpression.Idea:
                    _leftEye.Text = "✦";
                    _rightEye.Text = "✦";
                    _mouth.Text = "◡";
                    break;
                case PetExpression.Proud:
                    _leftEye.Text = "︶";
                    _rightEye.Text = "︶";
                    _mouth.Text = "ᴗ";
                    break;
                case PetExpression.Surprised:
                    _leftEye.Text = "◎";
                    _rightEye.Text = "◎";
                    _mouth.Text = "O";
                    break;
                case PetExpression.Furious:
                    _leftEye.Text = "◣";
                    _rightEye.Text = "◢";
                    _mouth.Text = "Д";
                    break;
                case PetExpression.Relieved:
                    _leftEye.Text = "◡";
                    _rightEye.Text = "◡";
                    _mouth.Text = "ω";
                    break;
                case PetExpression.Cool:
                    _leftEye.Text = "▀";
                    _rightEye.Text = "▀";
                    _mouth.Text = "‿";
                    break;
                case PetExpression.Shy:
                    _leftEye.Text = "◕";
                    _rightEye.Text = "◕";
                    _mouth.Text = "ω";
                    break;
            }
        }

        private void ApplyClawdExpression(PetExpression expression)
        {
            var p = _clawdPixelSize;
            var eyeColor = expression switch
            {
                PetExpression.Love or PetExpression.Shy => Color.FromRgb(243, 139, 168),
                PetExpression.Sad or PetExpression.Sweat or PetExpression.Dizzy => Color.FromRgb(137, 180, 250),
                PetExpression.Furious => Color.FromRgb(255, 85, 85),
                PetExpression.Idea or PetExpression.Excited => Color.FromRgb(249, 226, 175),
                PetExpression.Cool => Color.FromRgb(137, 220, 235),
                _ => ClawdEyeDark,
            };
            var eyeBrush = Frozen(eyeColor);
            _pixLeftEye.Fill = eyeBrush;
            _pixRightEye.Fill = eyeBrush;
            _pixLeftBrow.Fill = eyeBrush;
            _pixRightBrow.Fill = eyeBrush;
            _pixMouth.Foreground = eyeBrush;

            var hLeft = p * 2.1;
            var hRight = p * 2.1;
            var topLeft = 2.0;
            var topRight = 2.0;

            switch (expression)
            {
                case PetExpression.Blink:
                case PetExpression.Sleepy:
                    hLeft = hRight = Math.Max(1.0, p * 0.55);
                    topLeft = topRight = 3.0;
                    break;
                case PetExpression.Wink:
                    hLeft = p * 2.1;
                    topLeft = 2.0;
                    hRight = Math.Max(1.0, p * 0.55);
                    topRight = 3.0;
                    break;
                case PetExpression.Happy:
                case PetExpression.Excited:
                case PetExpression.Proud:
                case PetExpression.Relieved:
                case PetExpression.Cool:
                    hLeft = hRight = p * 1.1;
                    topLeft = topRight = 2.3;
                    break;
                case PetExpression.Surprised:
                    hLeft = hRight = p * 2.4;
                    topLeft = topRight = 1.7;
                    break;
                case PetExpression.Furious:
                    hLeft = hRight = p * 1.7;
                    topLeft = topRight = 2.2;
                    break;
            }

            _pixLeftEye.Height = hLeft;
            _pixRightEye.Height = hRight;
            Canvas.SetTop(_pixLeftEye, _clawdOffsetY + topLeft * p);
            Canvas.SetTop(_pixRightEye, _clawdOffsetY + topRight * p);

            // Expressive pixel brows
            var showBrows = expression == PetExpression.Furious
                || expression == PetExpression.Sad
                || expression == PetExpression.Thinking
                || expression == PetExpression.Surprised
                || expression == PetExpression.Proud;
            _pixLeftBrow.Visibility = showBrows ? Visibility.Visible : Visibility.Collapsed;
            _pixRightBrow.Visibility = showBrows ? Visibility.Visible : Visibility.Collapsed;

            if (showBrows)
            {
                switch (expression)
                {
                    case PetExpression.Furious:
                        _pixLeftBrowRotate.Angle = 24.0;
                        _pixRightBrowRotate.Angle = -24.0;
                        break;
                    case PetExpression.Sad:
                        _pixLeftBrowRotate.Angle = -20.0;
                        _pixRightBrowRotate.Angle = 20.0;
                        break;
                    case PetExpression.Thinking:
                        _pixLeftBrowRotate.Angle = 6.0;
                        _pixRightBrowRotate.Angle = -16.0;
                        break;
                    case PetExpression.Surprised:
                        _pixLeftBrowRotate.Angle = -14.0;
                        _pixRightBrowRotate.Angle = 14.0;
                        break;
                    case PetExpression.Proud:
                        _pixLeftBrowRotate.Angle = -8.0;
                        _pixRightBrowRotate.Angle = 8.0;
                        break;
                }
            }

            // Expressive pixel mouth accent
            var mouthGlyph = expression switch
            {
                PetExpression.Happy or PetExpression.Love or PetExpression.Relieved or PetExpression.Shy => "ω",
                PetExpression.Excited or PetExpression.Idea => "▽",
                PetExpression.Surprised => "o",
                PetExpression.Furious => "Д",
                PetExpression.Proud or PetExpression.Cool => "◡",
                _ => string.Empty,
            };
            if (mouthGlyph.Length > 0)
            {
                _pixMouth.Text = mouthGlyph;
                _pixMouth.Visibility = Visibility.Visible;
            }
            else
            {
                _pixMouth.Visibility = Visibility.Collapsed;
            }
        }

        public void SetBadge(string text, Color color)
        {
            if (string.Equals(_badge.Text, text, StringComparison.Ordinal) && _lastBadgeColor == color)
            {
                return;
            }
            _lastBadgeColor = color;
            _badge.Text = text;
            _badge.Foreground = Frozen(color);
        }

        public void ClearBadge()
        {
            if (_badge.Text.Length > 0)
            {
                _badge.Text = string.Empty;
            }
        }

        /// <summary>
        /// Drives walking paw/leg alternation, tail wagging, breathing, gaze smoothing,
        /// expression take transitions, and secondary follow-through springs.
        /// </summary>
        public void StepMotion(
            double phaseSec,
            double dt,
            double walkIntensity,
            double tailSpeed = 1.0,
            bool airborne = false,
            bool sleeping = false)
        {
            // 1. Subtle volume-preserving breathing
            var breathSpeed = sleeping ? 2.1 : 3.4;
            var breathAmp = sleeping ? 0.032 : (walkIntensity > 0.1 ? 0.012 : 0.022);
            var breathWave = Math.Sin(phaseSec * breathSpeed);
            _breathScale.ScaleY = 1.0 + breathWave * breathAmp;
            _breathScale.ScaleX = 1.0 - breathWave * (breathAmp * 0.65);

            // 2. Smooth eye gaze lead + subtle expression take transition
            _gazeX = PetMotionMath.Damp(_gazeX, _gazeTargetX, 14.0, dt);
            _gazeY = PetMotionMath.Damp(_gazeY, _gazeTargetY, 14.0, dt);

            var gxPx = _gazeX * 2.4 * _k;
            var gyPx = _gazeY * 1.5 * _k;
            _eyeGazeOffset.X = gxPx;
            _eyeGazeOffset.Y = gyPx;
            _pixEyeGaze.X = gxPx * 0.65;
            _pixEyeGaze.Y = gyPx * 0.65;

            if (_exprTakeRemaining > 0.0)
            {
                _exprTakeRemaining = Math.Max(0.0, _exprTakeRemaining - dt);
                var p = 1.0 - (_exprTakeRemaining / 0.085);
                if (p < 0.35)
                {
                    var sq = p / 0.35;
                    _eyeSquintScale.ScaleY = 1.0 - 0.42 * sq;
                    _faceScale.ScaleY = 1.0 - 0.06 * sq;
                    _faceScale.ScaleX = 1.0 + 0.06 * sq;
                }
                else
                {
                    var pop = (p - 0.35) / 0.65;
                    var over = Math.Sin(pop * Math.PI);
                    _eyeSquintScale.ScaleY = 1.0 + 0.14 * over;
                    _faceScale.ScaleY = 1.0 + 0.08 * over;
                    _faceScale.ScaleX = 1.0 - 0.04 * over;
                }
                _faceOffset.Y = -Math.Sin(p * Math.PI) * 1.4 * _k;
            }
            else
            {
                _eyeSquintScale.ScaleY = 1.0;
                _faceScale.ScaleX = 1.0;
                _faceScale.ScaleY = 1.0;
                _faceOffset.Y = 0.0;
            }

            // 3. Secondary follow-through springs (ears, antenna, snorkel, hats)
            var secY = _secondaryYSpring.Step(0.0, 210.0, 14.0, dt);
            var secTilt = _secondaryTiltSpring.Step(0.0, 170.0, 12.0, dt);
            var earAngle = PetMotionMath.Clamp(secY * 0.16 + secTilt * 0.35, -18.0, 18.0);
            _leftEarLag.Angle = -earAngle;
            _rightEarLag.Angle = earAngle * 0.85;
            _botAntennaLag.Angle = PetMotionMath.Clamp(secTilt * 0.65 + Math.Sin(phaseSec * 3.8) * 3.5, -20.0, 20.0);
            _snorkelLag.Angle = PetMotionMath.Clamp(secTilt * 0.45 + Math.Sin(phaseSec * 3.0) * 2.5, -15.0, 15.0);

            var hatY = _hatBounceSpring.Step(0.0, 230.0, 14.0, dt);
            var hatTilt = _hatTiltSpring.Step(0.0, 175.0, 12.5, dt);
            _hatFollowOffset.Y = PetMotionMath.Clamp(hatY * 0.032 * _k, -5.5 * _k, 4.5 * _k);
            _hatFollowTilt.Angle = PetMotionMath.Clamp(hatTilt * 0.35, -14.0, 14.0);

            // 4. Tail wag, sprout sway, legs & glow pulse
            if (_tail.Visibility == Visibility.Visible)
            {
                var wagAmp = walkIntensity > 0.1 ? 14.0 : 8.0;
                _tailWag.Angle = Math.Sin(phaseSec * 6.5 * tailSpeed) * wagAmp + secTilt * 0.25;
            }

            if (_boltTail.Visibility == Visibility.Visible)
            {
                var wagAmp = walkIntensity > 0.1 ? 15.0 : 10.0;
                _boltWag.Angle = Math.Sin(phaseSec * 6.5 * 1.4 * tailSpeed) * wagAmp + secTilt * 0.25;
            }

            if (_sproutStemGroup.Visibility == Visibility.Visible)
            {
                _sproutSway.Angle = Math.Sin(phaseSec * (4.5 + walkIntensity * 3.5)) * (7.0 + walkIntensity * 7.0) + secTilt * 0.4;
            }

            if (_species == PetSpecies.ClaudeCode)
            {
                if (airborne)
                {
                    var airLift = -_clawdPixelSize * 0.6;
                    for (var i = 0; i < _clawdLegTransforms.Length; i++)
                    {
                        _clawdLegTransforms[i].Y = airLift;
                    }
                }
                else if (walkIntensity > 0.05)
                {
                    var phase = phaseSec * (12.0 + 4.0 * walkIntensity);
                    var lift = _clawdPixelSize * 0.8 * walkIntensity;
                    var a = -Math.Max(0.0, Math.Sin(phase)) * lift;
                    var b = -Math.Max(0.0, Math.Sin(phase + Math.PI)) * lift;
                    _clawdLegTransforms[0].Y = a;
                    _clawdLegTransforms[2].Y = a;
                    _clawdLegTransforms[1].Y = b;
                    _clawdLegTransforms[3].Y = b;
                }
                else
                {
                    for (var i = 0; i < _clawdLegTransforms.Length; i++)
                    {
                        _clawdLegTransforms[i].Y = 0;
                    }
                }
            }
            else if (_leftFoot.Visibility == Visibility.Visible)
            {
                if (airborne)
                {
                    _leftFootOffset.X = -1.5 * _k;
                    _leftFootOffset.Y = -2.5 * _k;
                    _rightFootOffset.X = 1.5 * _k;
                    _rightFootOffset.Y = -2.5 * _k;
                }
                else if (walkIntensity > 0.05)
                {
                    var phase = phaseSec * (11.0 + 5.0 * walkIntensity);
                    var strideX = 3.2 * _k * walkIntensity;
                    var liftY = 2.6 * _k * walkIntensity;
                    _leftFootOffset.X = Math.Sin(phase) * strideX;
                    _leftFootOffset.Y = -Math.Max(0, Math.Cos(phase)) * liftY;
                    _rightFootOffset.X = Math.Sin(phase + Math.PI) * strideX;
                    _rightFootOffset.Y = -Math.Max(0, Math.Cos(phase + Math.PI)) * liftY;
                }
                else
                {
                    _leftFootOffset.X = 0;
                    _leftFootOffset.Y = 0;
                    _rightFootOffset.X = 0;
                    _rightFootOffset.Y = 0;
                }
            }

            if (_species == PetSpecies.Claude || _species == PetSpecies.ClaudeCode)
            {
                var pulse = 1.0 + Math.Sin(phaseSec * (2.6 + walkIntensity * 2.5)) * 0.075;
                _claudePulse.ScaleX = pulse;
                _claudePulse.ScaleY = pulse;
                if (_species == PetSpecies.Claude)
                {
                    var rayScale = 1.0 + Math.Sin(phaseSec * 3.2) * 0.035;
                    _claudeRaysScale.ScaleX = rayScale;
                    _claudeRaysScale.ScaleY = rayScale;
                }
            }
        }

        public void SetTilt(double degrees)
        {
            _bodyTilt.Angle = degrees;
        }

        public void SetAirborneFactor(double factor)
        {
            var clamped = Math.Max(0.0, Math.Min(1.0, factor));
            var scale = 1.0 - 0.55 * clamped;
            _shadowScale.ScaleX = scale;
            _shadowScale.ScaleY = scale;
            _shadow.Opacity = 1.0 - 0.72 * clamped;
        }

        public void AnimateRays(double degrees)
        {
            if (_species != PetSpecies.Claude) return;
            _claudeRaysRotate.Angle = degrees % 360.0;
        }
    }
}
