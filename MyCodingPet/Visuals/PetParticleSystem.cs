using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MyCodingPet.Visuals
{
    /// <summary>
    /// Lightweight zero-GC WPF particle emitter for hearts, sparkles, dust puffs, confetti, music notes, steam, ideas, and Zzz.
    /// Uses a fixed pool of TextBlocks permanently mounted in the Canvas (toggled via Visibility without removing children)
    /// and positioned purely via RenderTransform (Translate + Scale + Rotate) to avoid layout thrashing and GC churn.
    /// </summary>
    internal sealed class PetParticleSystem
    {
        private struct ParticleSlot
        {
            public bool Active;
            public TextBlock? Block;
            public TranslateTransform? Offset;
            public ScaleTransform? Scale;
            public RotateTransform? Rotate;
            public string? LastGlyph;
            public Color LastColor;
            public double LastFontSize;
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

        private const int MaxParticles = 64;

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
        private readonly ParticleSlot[] _slots = new ParticleSlot[MaxParticles];
        private int _activeCount;
        private int _nextSearchIndex;
        private readonly Random _rng = new Random();

        public PetParticleSystem(Canvas canvas)
        {
            _canvas = canvas ?? throw new ArgumentNullException(nameof(canvas));
        }

        public bool HasActiveParticles => _activeCount > 0;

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

        public void EmitRainDrop(double x, double y, double windVx = -38.0)
        {
            Spawn(
                "|",
                Color.FromArgb(168, 137, 220, 235),
                fontSize: 10.5 + _rng.NextDouble() * 2.5,
                x: x,
                y: y,
                vx: windVx + (_rng.NextDouble() - 0.5) * 10.0,
                vy: 230.0 + _rng.NextDouble() * 90.0,
                gravity: 65.0,
                lifetime: 1.05 + _rng.NextDouble() * 0.35,
                rotSpeed: 0.0);
        }

        public void EmitSnowflake(double x, double y, double windVx = 10.0)
        {
            var glyph = _rng.Next(2) == 0 ? "❄" : "·";
            Spawn(
                glyph,
                Color.FromArgb(205, 226, 236, 255),
                fontSize: glyph == "❄" ? 9.5 + _rng.NextDouble() * 3.0 : 12.0,
                x: x,
                y: y,
                vx: windVx + (_rng.NextDouble() - 0.5) * 14.0,
                vy: 34.0 + _rng.NextDouble() * 22.0,
                gravity: 2.0,
                lifetime: 2.6 + _rng.NextDouble() * 1.1,
                rotSpeed: (_rng.NextDouble() - 0.5) * 65.0,
                swirlAmp: 8.5);
        }

        public void EmitSakuraPetal(double x, double y, double windVx = 22.0)
        {
            var glyph = _rng.Next(2) == 0 ? "🌸" : "❀";
            var color = _rng.Next(2) == 0
                ? Color.FromArgb(215, 245, 194, 231)
                : Color.FromArgb(205, 243, 139, 168);
            Spawn(
                glyph,
                color,
                fontSize: 9.0 + _rng.NextDouble() * 3.0,
                x: x,
                y: y,
                vx: windVx + (_rng.NextDouble() - 0.5) * 16.0,
                vy: 38.0 + _rng.NextDouble() * 22.0,
                gravity: 4.0,
                lifetime: 2.5 + _rng.NextDouble() * 1.1,
                rotSpeed: (_rng.NextDouble() - 0.5) * 115.0,
                swirlAmp: 10.0);
        }

        public void EmitAutumnLeaf(double x, double y, double windVx = 26.0)
        {
            var glyph = _rng.Next(2) == 0 ? "🍂" : "🍁";
            var color = _rng.Next(2) == 0
                ? Color.FromArgb(220, 250, 179, 135)
                : Color.FromArgb(215, 217, 119, 87);
            Spawn(
                glyph,
                color,
                fontSize: 9.5 + _rng.NextDouble() * 3.0,
                x: x,
                y: y,
                vx: windVx + (_rng.NextDouble() - 0.5) * 18.0,
                vy: 42.0 + _rng.NextDouble() * 24.0,
                gravity: 6.0,
                lifetime: 2.4 + _rng.NextDouble() * 1.0,
                rotSpeed: (_rng.NextDouble() - 0.5) * 140.0,
                swirlAmp: 9.0);
        }

        public void EmitWaterSplash(double x, double y, int count = 3)
        {
            for (var i = 0; i < count; i++)
            {
                Spawn(
                    "◦",
                    Color.FromArgb(190, 137, 220, 235),
                    fontSize: 7.5 + _rng.NextDouble() * 2.5,
                    x: x + (_rng.NextDouble() - 0.5) * 14.0,
                    y: y,
                    vx: (_rng.NextDouble() - 0.5) * 52.0,
                    vy: -(24.0 + _rng.NextDouble() * 24.0),
                    gravity: 95.0,
                    lifetime: 0.36 + _rng.NextDouble() * 0.16);
            }
        }

        public void EmitPawPrint(double x, double y)
        {
            Spawn(
                "🐾",
                Color.FromArgb(125, 205, 214, 244),
                fontSize: 8.5,
                x: x,
                y: y,
                vx: 0.0,
                vy: -2.0,
                gravity: 0.0,
                lifetime: 0.85);
        }

        public void EmitShootingStar(double x, double y)
        {
            Spawn(
                "✦",
                Color.FromArgb(235, 249, 226, 175),
                fontSize: 10.5,
                x: x,
                y: y,
                vx: -145.0,
                vy: 48.0,
                gravity: 4.0,
                lifetime: 0.72,
                rotSpeed: 220.0);
        }

        public void Update(double dt, double originX = 0, double originY = 0)
        {
            if (_activeCount == 0)
            {
                return;
            }

            for (var i = 0; i < _slots.Length; i++)
            {
                ref var p = ref _slots[i];
                if (!p.Active)
                {
                    continue;
                }

                p.Age += dt;
                if (p.Age >= p.Lifetime)
                {
                    p.Active = false;
                    _activeCount--;
                    p.Block!.Visibility = Visibility.Collapsed;
                    continue;
                }

                p.Vy += p.Gravity * dt;
                p.X += p.Vx * dt;
                p.Y += p.Vy * dt;
                p.Rotation += p.RotationSpeed * dt;

                var progress = p.Age / p.Lifetime;
                p.Block!.Opacity = Math.Max(0.0, 1.0 - progress * progress);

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

                p.Scale!.ScaleX = scale;
                p.Scale.ScaleY = scale;
                p.Rotate!.Angle = p.Rotation;
                p.Offset!.X = originX + p.X + swirlX;
                p.Offset.Y = originY + p.Y;
            }
        }

        public void Clear()
        {
            if (_activeCount == 0)
            {
                return;
            }

            for (var i = 0; i < _slots.Length; i++)
            {
                ref var p = ref _slots[i];
                if (p.Active)
                {
                    p.Active = false;
                    p.Block!.Visibility = Visibility.Collapsed;
                }
            }
            _activeCount = 0;
        }

        private void EnsureSlotVisual(ref ParticleSlot slot)
        {
            if (slot.Block != null)
            {
                return;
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
                Visibility = Visibility.Collapsed,
            };
            Canvas.SetLeft(tb, 0);
            Canvas.SetTop(tb, 0);
            _canvas.Children.Add(tb);

            slot.Block = tb;
            slot.Offset = offset;
            slot.Scale = scale;
            slot.Rotate = rotate;
        }

        private int AllocateSlotIndex()
        {
            if (_activeCount < MaxParticles)
            {
                for (var n = 0; n < MaxParticles; n++)
                {
                    var idx = (_nextSearchIndex + n) % MaxParticles;
                    if (!_slots[idx].Active)
                    {
                        _nextSearchIndex = (idx + 1) % MaxParticles;
                        return idx;
                    }
                }
            }

            // Pool is full: reuse the particle closest to expiration in place (zero removals, zero allocations).
            var bestIdx = 0;
            var bestRatio = -1.0;
            for (var i = 0; i < MaxParticles; i++)
            {
                var ratio = _slots[i].Lifetime > 0.0
                    ? _slots[i].Age / _slots[i].Lifetime
                    : 1.0;
                if (ratio > bestRatio)
                {
                    bestRatio = ratio;
                    bestIdx = i;
                }
            }
            return bestIdx;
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
            var idx = AllocateSlotIndex();
            ref var slot = ref _slots[idx];
            var wasActive = slot.Active;

            EnsureSlotVisual(ref slot);

            var tb = slot.Block!;
            if (!string.Equals(slot.LastGlyph, glyph, StringComparison.Ordinal))
            {
                tb.Text = glyph;
                slot.LastGlyph = glyph;
            }
            if (Math.Abs(slot.LastFontSize - fontSize) > 0.05)
            {
                tb.FontSize = fontSize;
                slot.LastFontSize = fontSize;
            }
            if (slot.LastColor != color)
            {
                tb.Foreground = GetFrozenBrush(color);
                slot.LastColor = color;
            }

            tb.Opacity = 1.0;
            slot.Scale!.ScaleX = 0.55;
            slot.Scale.ScaleY = 0.55;
            slot.Rotate!.Angle = 0;
            slot.Offset!.X = x;
            slot.Offset.Y = y;

            slot.X = x;
            slot.Y = y;
            slot.Vx = vx;
            slot.Vy = vy;
            slot.Gravity = gravity;
            slot.Age = 0;
            slot.Lifetime = lifetime;
            slot.Rotation = 0.0;
            slot.RotationSpeed = rotSpeed;
            slot.SwirlPhase = _rng.NextDouble() * Math.PI * 2.0;
            slot.SwirlAmp = swirlAmp;

            if (!wasActive)
            {
                slot.Active = true;
                _activeCount++;
                tb.Visibility = Visibility.Visible;
            }
        }
    }
}
