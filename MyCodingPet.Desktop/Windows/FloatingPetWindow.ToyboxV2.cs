using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using MyCodingPet.Desktop.Services;
using MyCodingPet.Services;

namespace MyCodingPet.Desktop.Windows
{
    /// <summary>
    /// v4.1 FloatingPetWindow extensions:
    /// - Cozy Cardboard Box (pets jump inside & peek!)
    /// - Interactive clickable Soap Bubbles (+2 XP, +1 Coin on pop!)
    /// - Party choreography coordinator (Conga Parade, Nap Huddle, Piggyback Stack)
    /// - Sticky Reminder delivery & opt-in offline System Vitals checks
    /// </summary>
    public partial class FloatingPetWindow
    {
        private sealed class SoapBubbleVisual
        {
            public FrameworkElement Shape = null!;
            public TranslateTransform Pos = null!;
            public double BaseX;
            public double Y;
            public double Radius;
            public double SpeedY;
            public double Phase;
            public double Age;
            public double MaxAge;
        }

        private const double CardboardBoxWidth = 74.0;
        private const double CardboardBoxHeight = 46.0;

        private Border? _cardboardBoxVisual;
        private TranslateTransform? _cardboardBoxPos;
        private double _cardboardBoxLeftX;
        private bool _draggingCardboardBox;
        private bool _boxDraggedMoved;
        private Point _boxDragStartPt;
        private double _boxDragStartLeftX;
        private int _lastBoxZIndex = -1;
        private double _nextBoxVisitSec = 16.0;

        private readonly List<SoapBubbleVisual> _soapBubbles = new List<SoapBubbleVisual>(18);
        private double _nextReminderCheckSec = 2.0;
        private double _nextVitalsCheckSec = 5.0;
        private double _nextChoreographySec = 28.0;
        private bool _congaActive;
        private double _congaUntilSec;

        private static readonly SolidColorBrush BoxBodyBrush = FreezeV41Brush(Color.FromRgb(198, 149, 98));
        private static readonly SolidColorBrush BoxBorderBrush = FreezeV41Brush(Color.FromRgb(120, 82, 46));
        private static readonly SolidColorBrush BubbleFillBrush = FreezeV41Brush(Color.FromArgb(62, 180, 230, 255));
        private static readonly SolidColorBrush BubbleStrokeBrush = FreezeV41Brush(Color.FromArgb(190, 245, 250, 255));
        private static readonly SolidColorBrush BubbleGlintBrush = FreezeV41Brush(Color.FromArgb(220, 255, 255, 255));

        private static SolidColorBrush FreezeV41Brush(Color c)
        {
            var b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }

        public void SpawnSoapBubbles(int count = 5)
        {
            if (DesktopPetStore.State.FocusShieldEnabled || _agents.Count == 0) return;
            var leader = _agents[0];
            SpawnSoapBubblesAt(leader.CenterX, leader.Top + leader.Size * 0.25, count);
            DesktopSoundService.PlayPat();
        }

        public void SpawnSoapBubblesAt(double originX, double originY, int count)
        {
            var safeCount = Math.Max(1, Math.Min(8, count));
            for (var i = 0; i < safeCount; i++)
            {
                if (_soapBubbles.Count >= 18) break;

                var radius = 9.0 + _rng.NextDouble() * 8.5;
                var pos = new TranslateTransform(originX - radius, originY - radius);
                var container = new Grid
                {
                    Width = radius * 2.0,
                    Height = radius * 2.0,
                    Cursor = Cursors.Hand,
                    RenderTransform = pos,
                    ToolTip = "Klik untuk pecahkan! (+2 XP, +1 🪙)",
                };
                var ellipse = new Ellipse
                {
                    Width = radius * 2.0,
                    Height = radius * 2.0,
                    Fill = BubbleFillBrush,
                    Stroke = BubbleStrokeBrush,
                    StrokeThickness = 1.4,
                };
                var glintSize = Math.Max(3.2, radius * 0.36);
                var glint = new Ellipse
                {
                    Width = glintSize,
                    Height = glintSize * 0.72,
                    Fill = BubbleGlintBrush,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(radius * 0.42, radius * 0.35, 0, 0),
                    IsHitTestVisible = false,
                };
                container.Children.Add(ellipse);
                container.Children.Add(glint);

                var bubble = new SoapBubbleVisual
                {
                    Shape = container,
                    Pos = pos,
                    BaseX = originX + (_rng.NextDouble() - 0.5) * 44.0,
                    Y = originY - _rng.NextDouble() * 14.0,
                    Radius = radius,
                    SpeedY = 26.0 + _rng.NextDouble() * 20.0,
                    Phase = _rng.NextDouble() * Math.PI * 2.0,
                    Age = 0.0,
                    MaxAge = 8.5 + _rng.NextDouble() * 3.0,
                };

                container.MouseLeftButtonDown += (_, e) =>
                {
                    e.Handled = true;
                    PopBubble(bubble);
                };

                _soapBubbles.Add(bubble);
                OverlayCanvas.Children.Add(container);
            }
        }

        private void PopBubble(SoapBubbleVisual bubble)
        {
            if (!_soapBubbles.Remove(bubble)) return;

            var cx = bubble.Pos.X + bubble.Radius;
            var cy = bubble.Pos.Y + bubble.Radius;
            OverlayCanvas.Children.Remove(bubble.Shape);

            _particles.EmitSparkles(cx, cy, 5);
            var leveled = DesktopPetStore.RecordBubblePop();
            if (leveled)
            {
                DesktopSoundService.PlayLevelUp();
                if (_agents.Count > 0)
                {
                    if (!DesktopPetStore.State.FocusShieldEnabled)
                    {
                        _particles.EmitConfetti(_agents[0].CenterX, _agents[0].Top, 14);
                    }
                    _agents[0].ShowBubble($"🫧 Pop! LEVEL UP Lv {DesktopPetStore.State.Level}! 🎉");
                }
            }
            else
            {
                DesktopSoundService.PlayCatch();
            }
        }

        public void StartCongaParade()
        {
            if (_agents.Count < 2 || DesktopPetStore.State.FocusShieldEnabled) return;
            var now = _clock.Elapsed.TotalSeconds;
            _congaActive = true;
            _congaUntilSec = now + 11.0;

            var leader = _agents[0];
            leader.BeginCongaLeader(11.0, now);
            var maxX = Math.Max(EdgeMargin, OverlayWidth - leader.Size - EdgeMargin);
            var dir = leader.FacingDir >= 0.0 ? 1.0 : -1.0;
            for (var i = 1; i < _agents.Count; i++)
            {
                var target = V41FeaturesLogic.ComputeCongaTargetX((leader.CenterX - leader.Size * 0.5), dir, i, 54.0, EdgeMargin, maxX);
                _agents[i].StartCongaFollow(target, 11.0, now);
            }
            DesktopSoundService.PlayFocusStart();
        }

        private bool _vitalsWasEnabled;

        private void ClearV41ToyboxVisuals()
        {
            for (var i = _soapBubbles.Count - 1; i >= 0; i--)
            {
                OverlayCanvas.Children.Remove(_soapBubbles[i].Shape);
            }
            _soapBubbles.Clear();
            _congaActive = false;
            if (_cardboardBoxVisual != null)
            {
                _cardboardBoxVisual.Visibility = Visibility.Collapsed;
            }
        }

        private void EnsureCardboardBoxVisual(bool visible, double overlayWidth, double floorY)
        {
            if (!visible)
            {
                if (_cardboardBoxVisual != null)
                {
                    _cardboardBoxVisual.Visibility = Visibility.Collapsed;
                }
                return;
            }

            if (_cardboardBoxVisual == null)
            {
                _cardboardBoxPos = new TranslateTransform(0, 0);
                var boxGrid = new Grid
                {
                    Width = CardboardBoxWidth,
                    Height = CardboardBoxHeight + 10.0,
                };

                // Open top flaps tilted slightly outward
                var leftFlap = new Polygon
                {
                    Points = new PointCollection { new Point(2, 12), new Point(-8, 2), new Point(26, 2), new Point(34, 12) },
                    Fill = FreezeV41Brush(Color.FromRgb(176, 128, 80)),
                    Stroke = BoxBorderBrush,
                    StrokeThickness = 1.6,
                    StrokeLineJoin = PenLineJoin.Round,
                    IsHitTestVisible = false,
                };
                var rightFlap = new Polygon
                {
                    Points = new PointCollection { new Point(40, 12), new Point(48, 2), new Point(CardboardBoxWidth + 8, 2), new Point(CardboardBoxWidth - 2, 12) },
                    Fill = FreezeV41Brush(Color.FromRgb(176, 128, 80)),
                    Stroke = BoxBorderBrush,
                    StrokeThickness = 1.6,
                    StrokeLineJoin = PenLineJoin.Round,
                    IsHitTestVisible = false,
                };

                // Kraft box front body with packing tape strip
                var boxBody = new Border
                {
                    Width = CardboardBoxWidth,
                    Height = CardboardBoxHeight,
                    Background = BoxBodyBrush,
                    BorderBrush = BoxBorderBrush,
                    BorderThickness = new Thickness(2.0),
                    CornerRadius = new CornerRadius(2, 2, 5, 5),
                    VerticalAlignment = VerticalAlignment.Bottom,
                };
                var innerStack = new StackPanel { VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Center };
                var tape = new Border
                {
                    Width = 22.0,
                    Height = 8.0,
                    Background = FreezeV41Brush(Color.FromArgb(205, 232, 206, 152)),
                    CornerRadius = new CornerRadius(0, 0, 2, 2),
                    Margin = new Thickness(0, 0, 0, 6),
                };
                var pawLabel = new TextBlock
                {
                    Text = "🐾",
                    FontSize = 13,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Opacity = 0.55,
                    IsHitTestVisible = false,
                };
                innerStack.Children.Add(tape);
                innerStack.Children.Add(pawLabel);
                boxBody.Child = innerStack;

                boxGrid.Children.Add(leftFlap);
                boxGrid.Children.Add(rightFlap);
                boxGrid.Children.Add(boxBody);

                _cardboardBoxVisual = new Border
                {
                    Width = CardboardBoxWidth,
                    Height = CardboardBoxHeight + 10.0,
                    Background = Brushes.Transparent,
                    Child = boxGrid,
                    RenderTransform = _cardboardBoxPos,
                    ToolTip = "Kardus Cozy — klik untuk panggil pet ngintip, drag untuk geser!",
                    Cursor = Cursors.Hand,
                };
                _cardboardBoxVisual.MouseLeftButtonDown += (_, e) =>
                {
                    e.Handled = true;
                    _draggingCardboardBox = true;
                    _boxDraggedMoved = false;
                    _boxDragStartPt = e.GetPosition(OverlayCanvas);
                    _boxDragStartLeftX = _cardboardBoxLeftX;
                    _cardboardBoxVisual.CaptureMouse();
                };
                _cardboardBoxVisual.MouseMove += (_, e) =>
                {
                    if (!_draggingCardboardBox || e.LeftButton != MouseButtonState.Pressed) return;
                    var dx = e.GetPosition(OverlayCanvas).X - _boxDragStartPt.X;
                    if (Math.Abs(dx) > 4.0) _boxDraggedMoved = true;
                    _cardboardBoxLeftX = Math.Max(EdgeMargin, Math.Min(OverlayWidth - CardboardBoxWidth - EdgeMargin, _boxDragStartLeftX + dx));
                    _cardboardBoxPos!.X = _cardboardBoxLeftX;
                    var newCenterX = _cardboardBoxLeftX + CardboardBoxWidth * 0.5;
                    for (var i = 0; i < _agents.Count; i++)
                    {
                        _agents[i].UpdateCardboardBoxCenterX(newCenterX);
                    }
                };
                _cardboardBoxVisual.MouseLeftButtonUp += (_, e) =>
                {
                    if (!_draggingCardboardBox) return;
                    _draggingCardboardBox = false;
                    if (_cardboardBoxVisual.IsMouseCaptured) _cardboardBoxVisual.ReleaseMouseCapture();
                    e.Handled = true;
                    if (!_boxDraggedMoved)
                    {
                        InvitePetIntoBox(_clock.Elapsed.TotalSeconds);
                    }
                };
                _cardboardBoxVisual.LostMouseCapture += (_, _) =>
                {
                    _draggingCardboardBox = false;
                };
                OverlayCanvas.Children.Add(_cardboardBoxVisual);
                _lastBoxZIndex = 25;
                Panel.SetZIndex(_cardboardBoxVisual, 25);
                _cardboardBoxLeftX = Math.Max(EdgeMargin + 20.0, overlayWidth * 0.22);
            }

            // Place box in front of pet (Z=60) when occupied so pet visibly peeks out, behind pets (Z=25) when empty
            var boxOccupied = false;
            for (var i = 0; i < _agents.Count; i++)
            {
                if (_agents[i].IsInCardboardBox) { boxOccupied = true; break; }
            }
            var targetZ = boxOccupied ? 60 : 25;
            if (targetZ != _lastBoxZIndex)
            {
                _lastBoxZIndex = targetZ;
                Panel.SetZIndex(_cardboardBoxVisual, targetZ);
            }

            _cardboardBoxLeftX = Math.Max(EdgeMargin, Math.Min(overlayWidth - CardboardBoxWidth - EdgeMargin, _cardboardBoxLeftX));
            _cardboardBoxPos!.X = _cardboardBoxLeftX;
            _cardboardBoxPos.Y = floorY - CardboardBoxHeight - 8.0;
            _cardboardBoxVisual.Visibility = Visibility.Visible;
        }

        private void InvitePetIntoBox(double now)
        {
            if (_agents.Count == 0 || !DesktopPetStore.State.DesktopCardboardBoxEnabled) return;
            var centerX = _cardboardBoxLeftX + CardboardBoxWidth * 0.5;
            for (var i = 0; i < _agents.Count; i++)
            {
                if (_agents[i].IsAvailableForChoreography)
                {
                    _agents[i].EnterCardboardBox(centerX, 6.0, now);
                    break;
                }
            }
        }

        private void StepV41ToyboxAndAssistants(double now, double dt, double overlayWidth, double floorY)
        {
            var state = DesktopPetStore.State;

            // Cardboard box presence & occasional autonomous visit
            EnsureCardboardBoxVisual(state.DesktopCardboardBoxEnabled && state.Enabled, overlayWidth, floorY);
            if (state.DesktopCardboardBoxEnabled && !state.FocusShieldEnabled && now >= _nextBoxVisitSec)
            {
                _nextBoxVisitSec = now + 26.0 + _rng.NextDouble() * 18.0;
                InvitePetIntoBox(now);
            }

            // Soap bubble drift & expiry
            for (var i = _soapBubbles.Count - 1; i >= 0; i--)
            {
                var b = _soapBubbles[i];
                b.Age += dt;
                b.Y -= b.SpeedY * dt;
                var sway = Math.Sin(b.Age * 2.4 + b.Phase) * 14.0;
                b.Pos.X = b.BaseX + sway - b.Radius;
                b.Pos.Y = b.Y - b.Radius;

                if (b.Age >= b.MaxAge || b.Y < -30.0)
                {
                    OverlayCanvas.Children.Remove(b.Shape);
                    _soapBubbles.RemoveAt(i);
                }
            }

            // Update active Conga Parade targets following the leader's actual facing direction
            if (_congaActive)
            {
                if (now >= _congaUntilSec || _agents.Count < 2)
                {
                    _congaActive = false;
                }
                else
                {
                    var leader = _agents[0];
                    var maxX = Math.Max(EdgeMargin, overlayWidth - leader.Size - EdgeMargin);
                    var dir = leader.FacingDir >= 0.0 ? 1.0 : -1.0;
                    for (var i = 1; i < _agents.Count; i++)
                    {
                        var target = V41FeaturesLogic.ComputeCongaTargetX((leader.CenterX - leader.Size * 0.5), dir, i, 54.0, EdgeMargin, maxX);
                        _agents[i].UpdateCongaTarget(target);
                    }
                }
            }
            else if (_agents.Count >= 2 && !state.FocusShieldEnabled && !state.LowPowerMode && now >= _nextChoreographySec)
            {
                _nextChoreographySec = now + 52.0 + _rng.NextDouble() * 28.0;
                var isNight = RoomWeatherAndUpdateLogic.GetTimeOfDaySlot(DateTime.Now.Hour) == TimeOfDaySlot.Night;
                if (isNight && _rng.NextDouble() < 0.45)
                {
                    var anchor = _agents[0].CenterX - _agents[0].Size * 0.5;
                    var maxX = Math.Max(EdgeMargin, overlayWidth - 76.0 - EdgeMargin);
                    for (var i = 0; i < _agents.Count; i++)
                    {
                        var tx = V41FeaturesLogic.ComputeHuddleTargetX(anchor, i, _agents.Count, 38.0, EdgeMargin, maxX);
                        _agents[i].StartNapHuddle(tx, 10.0, now);
                    }
                }
                else if (_rng.NextDouble() < 0.35)
                {
                    var host = _agents[0];
                    var rider = _agents[1];
                    if (V41FeaturesLogic.CanStackPair(host.CenterX, rider.CenterX, 160.0))
                    {
                        rider.StartPiggybackOn(host, 6.5, now);
                    }
                }
            }

            // Sticky Reminders check (~2s)
            if (now >= _nextReminderCheckSec)
            {
                _nextReminderCheckSec = now + 2.0;
                var due = DesktopPetStore.PopDueReminders();
                if (due.Count > 0 && _agents.Count > 0)
                {
                    for (var i = 0; i < due.Count; i++)
                    {
                        _agents[0].ShowReminderNotification(due[i].Message);
                    }
                }
            }

            // Opt-in offline System Vitals check (~5s) with clean baseline reset on OFF -> ON
            if (state.DesktopSystemVitalsEnabled && !_vitalsWasEnabled)
            {
                SystemVitalsService.ResetBaseline();
            }
            _vitalsWasEnabled = state.DesktopSystemVitalsEnabled;

            if (state.DesktopSystemVitalsEnabled && now >= _nextVitalsCheckSec)
            {
                _nextVitalsCheckSec = now + 5.0;
                var (cpu, _) = SystemVitalsService.Sample();
                if (_agents.Count > 0)
                {
                    _agents[0].ReactToHeavyCpu(cpu, now);
                }
            }
        }
    }
}
