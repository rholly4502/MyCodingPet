using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MyCodingPet.Visuals
{
    /// <summary>
    /// Lightweight WPF particle emitter for hearts, sparkles, dust puffs, confetti, music notes, steam, ideas, and Zzz.
    /// Uses pooled TextBlocks positioned purely via RenderTransform (Translate + Scale + Rotate) to avoid layout thrashing.
    /// </summary>
    internal sealed class PetParticleSystem
    {
        private sealed class PooledVisual
        {
            public TextBlock Block = null!;
            public TranslateTransform Offset = null!;
            public ScaleTransform Scale = null!;
            public RotateTransform Rotate = null!;
        }

        private sealed class Particle
        {
            public PooledVisual Visual = null!;
            public double X;
            public double Y;
            public double Vx;
            public double Vy;
            public double Gravity;
            public double Age;
            public double Lifetime;
            public double Rotation;
            public double RotationSpeed;
            public double SwirlPhase;
            public double SwirlAmp;
        }

        private const int MaxParticles = 52;

        private static readonly Dictionary<Color, SolidColorBrush> BrushCache = new Dictionary<Color, SolidColorBrush>();

        private static readonly Color[] ConfettiColors =
        {
            Color.FromRgb(243, 139, 168), // pink
            Color.FromRgb(166, 227, 161), // green
            Color.FromRgb(137, 180, 250), // blue
            Color.FromRgb(249, 226, 175), // yellow
            Color.FromRgb(217, 119, 87),  // terracotta
            Color.FromRgb(203, 166, 247), // mauve
        };

        private static readonly string[] ConfettiGlyphs = { "★", "●", "✦", "♦", "▲" };
        private static readonly string[] HeartGlyphs = { "♥", "♡", "♥" };
        private static readonly Color[] HeartColors =
        {
            Color.FromRgb(243, 139, 168),
            Color.FromRgb(245, 194, 231),
            Color.FromRgb(235, 111, 146),
        };
        private static readonly string[] SparkleGlyphs = { "✦", "✨", "✧", "⋆" };
        private static readonly Color[] SparkleColors =
        {
            Color.FromRgb(249, 226, 175),
            Color.FromRgb(137, 220, 235),
            Color.FromRgb(238, 148, 116),
        };
        private static readonly string[] DustGlyphs = { "•", "◦", "·" };
        private static readonly Color DustColor = Color.FromArgb(180, 166, 173, 200);
        private static readonly Color[] MusicColors =
        {
            Color.FromRgb(137, 180, 250),
            Color.FromRgb(203, 166, 247),
        };
        private static readonly Color SleepZColor = Color.FromRgb(137, 180, 250);
        private static readonly Color[] ZapColors =
        {
            Color.FromRgb(249, 217, 73),
            Color.FromRgb(249, 226, 175),
        };
        private static readonly string[] LeafGlyphs = { "🍃", "✿", "❀", "✦" };
        private static readonly Color[] LeafColors =
        {
            Color.FromRgb(166, 227, 161),
            Color.FromRgb(245, 194, 231),
            Color.FromRgb(249, 226, 175),
        };
        private static readonly string[] BubbleGlyphs = { "○", "◦", "◌" };
        private static readonly Color[] BubbleColors =
        {
            Color.FromRgb(137, 220, 235),
            Color.FromRgb(148, 226, 213),
            Color.FromRgb(180, 240, 250),
        };
        private static readonly Color FishColor = Color.FromRgb(250, 179, 135);
        private static readonly Color FireflyColor = Color.FromArgb(210, 249, 226, 175);
        private static readonly string[] ErrorGlyphs = { "!", "🐛", "⚡" };
        private static readonly Color[] ErrorColors =
        {
            Color.FromRgb(243, 139, 168),
            Color.FromRgb(235, 111, 146),
            Color.FromRgb(249, 226, 175),
        };
        private static readonly string[] SteamGlyphs = { "💢", "☁", "🔥" };
        private static readonly Color[] SteamColors =
        {
            Color.FromRgb(243, 139, 168),
            Color.FromRgb(250, 179, 135),
            Color.FromRgb(235, 111, 146),
        };
        private static readonly Color IdeaColor = Color.FromRgb(249, 226, 175);

        private readonly Canvas _canvas;
        private readonly List<Particle> _particles = new List<Particle>(MaxParticles);
        private readonly Stack<PooledVisual> _pool = new Stack<PooledVisual>(MaxParticles);
        private readonly Random _rng = new Random();

        public PetParticleSystem(Canvas canvas)
        {
            _canvas = canvas ?? throw new ArgumentNullException(nameof(canvas));
        }

        public bool HasActiveParticles => _particles.Count > 0;

        public void EmitHearts(double x, double y, int count = 4)
        {
            for (var i = 0; i < count; i++)
            {
                Spawn(
                    HeartGlyphs[_rng.Next(HeartGlyphs.Length)],
                    HeartColors[_rng.Next(HeartColors.Length)],
                    fontSize: 9 + _rng.NextDouble() * 4,
                    x: x + (_rng.NextDouble() - 0.5) * 16,
                    y: y - 4,
                    vx: (_rng.NextDouble() - 0.5) * 34,
                    vy: -(28 + _rng.NextDouble() * 26),
                    gravity: 12,
                    lifetime: 0.75 + _rng.NextDouble() * 0.35,
                    swirlAmp: 3.0);
            }
        }

        public void EmitSparkles(double x, double y, int count = 3)
        {
            for (var i = 0; i < count; i++)
            {
                Spawn(
                    SparkleGlyphs[_rng.Next(SparkleGlyphs.Length)],
                    SparkleColors[_rng.Next(SparkleColors.Length)],
                    fontSize: 8 + _rng.NextDouble() * 4,
                    x: x + (_rng.NextDouble() - 0.5) * 18,
                    y: y + (_rng.NextDouble() - 0.5) * 10,
                    vx: (_rng.NextDouble() - 0.5) * 44,
                    vy: -(22 + _rng.NextDouble() * 30),
                    gravity: 18,
                    lifetime: 0.55 + _rng.NextDouble() * 0.30,
                    rotSpeed: (_rng.NextDouble() - 0.5) * 180.0);
            }
        }

        public void EmitDust(double x, double y, int count = 3)
        {
            for (var i = 0; i < count; i++)
            {
                Spawn(
                    DustGlyphs[_rng.Next(DustGlyphs.Length)],
                    DustColor,
                    fontSize: 8 + _rng.NextDouble() * 3,
                    x: x + (_rng.NextDouble() - 0.5) * 10,
                    y: y,
                    vx: (_rng.NextDouble() - 0.5) * 36,
                    vy: -(10 + _rng.NextDouble() * 18),
                    gravity: 20,
                    lifetime: 0.35 + _rng.NextDouble() * 0.20);
            }
        }

        public void EmitConfetti(double x, double y, int count = 10)
        {
            for (var i = 0; i < count; i++)
            {
                Spawn(
                    ConfettiGlyphs[_rng.Next(ConfettiGlyphs.Length)],
                    ConfettiColors[_rng.Next(ConfettiColors.Length)],
                    fontSize: 8 + _rng.NextDouble() * 4,
                    x: x + (_rng.NextDouble() - 0.5) * 12,
                    y: y - 4,
                    vx: (_rng.NextDouble() - 0.5) * 95,
                    vy: -(55 + _rng.NextDouble() * 55),
                    gravity: 135,
                    lifetime: 0.95 + _rng.NextDouble() * 0.45,
                    rotSpeed: (_rng.NextDouble() - 0.5) * 320.0,
                    swirlAmp: 4.5);
            }
        }

        public void EmitMusicNote(double x, double y)
        {
            var glyph = _rng.Next(2) == 0 ? "♪" : "♫";
            var color = MusicColors[_rng.Next(MusicColors.Length)];
            Spawn(
                glyph,
                color,
                fontSize: 10 + _rng.NextDouble() * 2,
                x: x + (_rng.NextDouble() - 0.5) * 12,
                y: y - 4,
                vx: (_rng.NextDouble() - 0.5) * 20,
                vy: -(24 + _rng.NextDouble() * 14),
                gravity: -4,
                lifetime: 0.95,
                rotSpeed: (_rng.NextDouble() - 0.5) * 45.0,
                swirlAmp: 4.0);
        }

        public void EmitSleepZ(double x, double y)
        {
            Spawn(
                _rng.Next(2) == 0 ? "Z" : "z",
                SleepZColor,
                fontSize: 9 + _rng.NextDouble() * 3,
                x: x + 4,
                y: y - 4,
                vx: 10 + _rng.NextDouble() * 8,
                vy: -(16 + _rng.NextDouble() * 8),
                gravity: -2,
                lifetime: 1.25,
                swirlAmp: 3.5);
        }

        public void EmitZap(double x, double y, int count = 4)
        {
            for (var i = 0; i < count; i++)
            {
                Spawn(
                    "⚡",
                    ZapColors[_rng.Next(ZapColors.Length)],
                    fontSize: 9 + _rng.NextDouble() * 4,
                    x: x + (_rng.NextDouble() - 0.5) * 18,
                    y: y - 4,
                    vx: (_rng.NextDouble() - 0.5) * 100,
                    vy: -(30 + _rng.NextDouble() * 40),
                    gravity: 60,
                    lifetime: 0.45 + _rng.NextDouble() * 0.25,
                    rotSpeed: (_rng.NextDouble() - 0.5) * 160.0);
            }
        }

        public void EmitLeaves(double x, double y, int count = 4)
        {
            for (var i = 0; i < count; i++)
            {
                Spawn(
                    LeafGlyphs[_rng.Next(LeafGlyphs.Length)],
                    LeafColors[_rng.Next(LeafColors.Length)],
                    fontSize: 8.5 + _rng.NextDouble() * 3.5,
                    x: x + (_rng.NextDouble() - 0.5) * 20,
                    y: y - 4,
                    vx: (_rng.NextDouble() - 0.5) * 32,
                    vy: -(16 + _rng.NextDouble() * 20),
                    gravity: 16,
                    lifetime: 1.05 + _rng.NextDouble() * 0.55,
                    rotSpeed: (_rng.NextDouble() - 0.5) * 140.0,
                    swirlAmp: 6.5);
            }
        }

        public void EmitBubbles(double x, double y, int count = 3)
        {
            for (var i = 0; i < count; i++)
            {
                Spawn(
                    BubbleGlyphs[_rng.Next(BubbleGlyphs.Length)],
                    BubbleColors[_rng.Next(BubbleColors.Length)],
                    fontSize: 8 + _rng.NextDouble() * 4.5,
                    x: x + (_rng.NextDouble() - 0.5) * 12,
                    y: y - 4,
                    vx: (_rng.NextDouble() - 0.5) * 16,
                    vy: -(22 + _rng.NextDouble() * 20),
                    gravity: -8,
                    lifetime: 0.95 + _rng.NextDouble() * 0.45,
                    swirlAmp: 5.0);
            }
        }

        public void EmitFish(double x, double y)
        {
            var glyph = _rng.Next(2) == 0 ? "🐟" : "🐠";
            var vx = (_rng.Next(2) == 0 ? 1 : -1) * (35 + _rng.NextDouble() * 25);
            Spawn(
                glyph,
                FishColor,
                fontSize: 11,
                x: x,
                y: y - 6,
                vx: vx,
                vy: -(48 + _rng.NextDouble() * 20),
                gravity: 110,
                lifetime: 0.85,
                rotSpeed: vx > 0 ? 40.0 : -40.0);
        }

        public void EmitFirefly(double x, double y)
        {
            Spawn(
                "✦",
                FireflyColor,
                fontSize: 7.5 + _rng.NextDouble() * 2.5,
                x: x,
                y: y,
                vx: (_rng.NextDouble() - 0.5) * 18,
                vy: -(8 + _rng.NextDouble() * 12),
                gravity: -2,
                lifetime: 1.6 + _rng.NextDouble() * 0.8,
                swirlAmp: 7.0);
        }

        public void EmitErrorAlert(double x, double y, int count = 3)
        {
            for (var i = 0; i < count; i++)
            {
                Spawn(
                    ErrorGlyphs[_rng.Next(ErrorGlyphs.Length)],
                    ErrorColors[_rng.Next(ErrorColors.Length)],
                    fontSize: 9 + _rng.NextDouble() * 3.5,
                    x: x + (_rng.NextDouble() - 0.5) * 16,
                    y: y - 6,
                    vx: (_rng.NextDouble() - 0.5) * 52,
                    vy: -(28 + _rng.NextDouble() * 28),
                    gravity: 40,
                    lifetime: 0.65 + _rng.NextDouble() * 0.25,
                    rotSpeed: (_rng.NextDouble() - 0.5) * 90.0);
            }
        }

        public void EmitSteam(double x, double y, int count = 3)
        {
            for (var i = 0; i < count; i++)
            {
                Spawn(
                    SteamGlyphs[_rng.Next(SteamGlyphs.Length)],
                    SteamColors[_rng.Next(SteamColors.Length)],
                    fontSize: 9 + _rng.NextDouble() * 3.5,
                    x: x + (_rng.NextDouble() - 0.5) * 16,
                    y: y - 4,
                    vx: (_rng.NextDouble() - 0.5) * 42,
                    vy: -(38 + _rng.NextDouble() * 24),
                    gravity: -10,
                    lifetime: 0.60 + _rng.NextDouble() * 0.25,
                    rotSpeed: (_rng.NextDouble() - 0.5) * 70.0,
                    swirlAmp: 3.5);
            }
        }

        public void EmitIdeaSpark(double x, double y)
        {
            Spawn(
                "💡",
                IdeaColor,
                fontSize: 12,
                x: x,
                y: y - 8,
                vx: 0,
                vy: -22,
                gravity: 4,
                lifetime: 0.95);

            for (var i = 0; i < 3; i++)
            {
                Spawn(
                    "✦",
                    IdeaColor,
                    fontSize: 8 + _rng.NextDouble() * 2.5,
                    x: x + (_rng.NextDouble() - 0.5) * 12,
                    y: y - 6,
                    vx: (_rng.NextDouble() - 0.5) * 48,
                    vy: -(24 + _rng.NextDouble() * 20),
                    gravity: 12,
                    lifetime: 0.6 + _rng.NextDouble() * 0.25,
                    rotSpeed: (_rng.NextDouble() - 0.5) * 200.0);
            }
        }

        public void Update(double dt, double originX = 0, double originY = 0)
        {
            for (var i = _particles.Count - 1; i >= 0; i--)
            {
                var p = _particles[i];
                p.Age += dt;
                if (p.Age >= p.Lifetime)
                {
                    RecycleParticle(p);
                    _particles.RemoveAt(i);
                    continue;
                }

                p.Vy += p.Gravity * dt;
                p.X += p.Vx * dt;
                p.Y += p.Vy * dt;
                p.Rotation += p.RotationSpeed * dt;

                var progress = p.Age / p.Lifetime;
                p.Visual.Block.Opacity = Math.Max(0.0, 1.0 - progress * progress);

                double scale;
                if (progress < 0.15)
                {
                    scale = 0.55 + 0.53 * (progress / 0.15);
                }
                else if (progress > 0.70)
                {
                    scale = 1.0 - 0.28 * ((progress - 0.70) / 0.30);
                }
                else
                {
                    scale = 1.0;
                }

                var swirlX = p.SwirlAmp > 0.0
                    ? Math.Sin(p.Age * 5.0 + p.SwirlPhase) * p.SwirlAmp
                    : 0.0;

                p.Visual.Scale.ScaleX = scale;
                p.Visual.Scale.ScaleY = scale;
                p.Visual.Rotate.Angle = p.Rotation;
                p.Visual.Offset.X = originX + p.X + swirlX;
                p.Visual.Offset.Y = originY + p.Y;
            }
        }

        public void Clear()
        {
            for (var i = 0; i < _particles.Count; i++)
            {
                RecycleParticle(_particles[i]);
            }
            _particles.Clear();
        }

        private void RecycleParticle(Particle p)
        {
            _canvas.Children.Remove(p.Visual.Block);
            if (_pool.Count < MaxParticles)
            {
                _pool.Push(p.Visual);
            }
        }

        private PooledVisual AcquireVisual()
        {
            if (_pool.Count > 0)
            {
                return _pool.Pop();
            }

            var scale = new ScaleTransform(1, 1);
            var rotate = new RotateTransform(0);
            var offset = new TranslateTransform(0, 0);
            var tg = new TransformGroup();
            tg.Children.Add(scale);
            tg.Children.Add(rotate);
            tg.Children.Add(offset);

            var tb = new TextBlock
            {
                FontWeight = FontWeights.Bold,
                IsHitTestVisible = false,
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = tg,
            };
            Canvas.SetLeft(tb, 0);
            Canvas.SetTop(tb, 0);

            return new PooledVisual
            {
                Block = tb,
                Offset = offset,
                Scale = scale,
                Rotate = rotate,
            };
        }

        private static SolidColorBrush GetFrozenBrush(Color color)
        {
            if (!BrushCache.TryGetValue(color, out var brush))
            {
                brush = new SolidColorBrush(color);
                brush.Freeze();
                BrushCache[color] = brush;
            }
            return brush;
        }

        private void Spawn(
            string glyph,
            Color color,
            double fontSize,
            double x,
            double y,
            double vx,
            double vy,
            double gravity,
            double lifetime,
            double rotSpeed = 0.0,
            double swirlAmp = 0.0)
        {
            if (_particles.Count >= MaxParticles)
            {
                RecycleParticle(_particles[0]);
                _particles.RemoveAt(0);
            }

            var visual = AcquireVisual();
            visual.Block.Text = glyph;
            visual.Block.FontSize = fontSize;
            visual.Block.Foreground = GetFrozenBrush(color);
            visual.Block.Opacity = 1.0;
            visual.Scale.ScaleX = 0.55;
            visual.Scale.ScaleY = 0.55;
            visual.Rotate.Angle = 0;
            visual.Offset.X = x;
            visual.Offset.Y = y;

            _canvas.Children.Add(visual.Block);
            _particles.Add(new Particle
            {
                Visual = visual,
                X = x,
                Y = y,
                Vx = vx,
                Vy = vy,
                Gravity = gravity,
                Age = 0,
                Lifetime = lifetime,
                Rotation = 0.0,
                RotationSpeed = rotSpeed,
                SwirlPhase = _rng.NextDouble() * Math.PI * 2.0,
                SwirlAmp = swirlAmp,
            });
        }
    }
}
