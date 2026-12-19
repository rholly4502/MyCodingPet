using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Adornments;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Text.Formatting;
using Microsoft.VisualStudio.Text.Tagging;
using MyCodingPet.Services;
using MyCodingPet.Visuals;

namespace MyCodingPet.Adornments
{
    /// <summary>
    /// Coordinates the pet party, shared particle canvas, line platforms, live error reactions,
    /// cursor gaze tracking, and VSync-driven adaptive animation loop for a single Visual Studio code editor tab.
    /// </summary>
    internal sealed class EditorPetHost
    {
        private const double FloorMargin = 6.0;
        private const double MinPlatformWidth = 26.0;
        private const double MinPlatformTop = 30.0;
        private const double TypingXpCooldownSec = 4.0;

        private readonly IWpfTextView _view;
        private readonly IAdornmentLayer _layer;
        private readonly ITagAggregator<IErrorTag>? _errorTagAggregator;
        private readonly DispatcherTimer _layoutDebounceTimer;
        private readonly DispatcherTimer _errorCheckTimer;
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private readonly Random _rng = new Random();

        private readonly Canvas _particleCanvas;
        private readonly TranslateTransform _particleCanvasOffset;
        private readonly PetParticleSystem _particles;
        private readonly LinePlatformMap _map = new LinePlatformMap();
        private readonly List<EditorPetAgent> _agents = new List<EditorPetAgent>();
        private readonly Queue<double> _recentEditTimes = new Queue<double>();

        private bool _isRenderingHooked;
        private TimeSpan _lastRenderingTime = TimeSpan.MinValue;
        private double _lastFrameSec;
        private double _throttleAccumulator;
        private double _lastParticleViewportLeft = double.NaN;
        private double _lastParticleViewportTop = double.NaN;

        private double _lastMouseX;
        private double _lastMouseY;
        private double _lastMouseMoveSec = -20.0;
        private double _lastEditSec = -20.0;
        private int _appliedEditorSize = -1;

        private double _lastTypingXpSec = -10.0;
        private double _lastFlowCheerSec = -20.0;
        private double _nextGreetAtSec = 6.0;
        private bool _hadErrorsLastCheck;
        private int _lastErrorLine = -1;
        private double _lastErrorReactSec = -20.0;
        private double _lastWarningMoodSec = -90.0;

        public EditorPetHost(IWpfTextView view, IViewTagAggregatorFactoryService? tagAggregatorFactory = null)
        {
            _view = view ?? throw new ArgumentNullException(nameof(view));
            _layer = _view.GetAdornmentLayer("MyCodingPetOverlay");

            PetStore.Initialize();

            _particleCanvasOffset = new TranslateTransform(0, 0);
            _particleCanvas = new Canvas
            {
                IsHitTestVisible = false,
                ClipToBounds = false,
                RenderTransform = _particleCanvasOffset,
            };
            Canvas.SetLeft(_particleCanvas, 0);
            Canvas.SetTop(_particleCanvas, 0);
            _particles = new PetParticleSystem(_particleCanvas);

            _layer.AddAdornment(
                AdornmentPositioningBehavior.ViewportRelative,
                null,
                "MyCodingPetParticles",
                _particleCanvas,
                null);

            _map.Rebuild(_view, FloorMargin, MinPlatformWidth, MinPlatformTop);
            SyncAgents();

            _layoutDebounceTimer = new DispatcherTimer(DispatcherPriority.Background)
            {
                Interval = TimeSpan.FromMilliseconds(140),
            };
            _layoutDebounceTimer.Tick += (_, _) =>
            {
                _layoutDebounceTimer.Stop();
                RebuildPlatformsAndNotify();
            };

            _errorCheckTimer = new DispatcherTimer(DispatcherPriority.Background)
            {
                Interval = TimeSpan.FromMilliseconds(900),
            };
            _errorCheckTimer.Tick += (_, _) =>
            {
                _errorCheckTimer.Stop();
                CheckVisibleErrors();
            };

            if (tagAggregatorFactory != null)
            {
                _errorTagAggregator = tagAggregatorFactory.CreateTagAggregator<IErrorTag>(_view);
                if (_errorTagAggregator != null)
                {
                    _errorTagAggregator.TagsChanged += OnErrorTagsChanged;
                }
            }

            _view.Caret.PositionChanged += OnCaretPositionChanged;
            _view.TextBuffer.Changed += OnTextBufferChanged;
            _view.LayoutChanged += OnViewLayoutChanged;
            _view.ViewportWidthChanged += OnViewportSizeChanged;
            _view.ViewportHeightChanged += OnViewportSizeChanged;
            _view.VisualElement.IsVisibleChanged += OnVisualElementIsVisibleChanged;
            _view.VisualElement.MouseMove += OnViewMouseMove;
            _view.Closed += OnViewClosed;

            PetEventHub.ActivityOccurred += OnIdeActivity;
            PetStore.Changed += OnStoreChanged;
            PetStore.MilestoneAnnounced += OnMilestoneAnnounced;
            PetStore.FocusStateChanged += OnFocusStateChanged;

            _lastFrameSec = _clock.Elapsed.TotalSeconds;
            UpdateVisibilityAndTimer();
        }

        private void OnFocusStateChanged(object sender, FocusEventArgs e)
        {
            if (_view.IsClosed) return;
            for (var i = 0; i < _agents.Count; i++)
            {
                _agents[i].OnFocusStateUpdated(e);
            }
        }

        private void OnViewClosed(object sender, EventArgs e)
        {
            UnhookRendering();
            _layoutDebounceTimer.Stop();
            _errorCheckTimer.Stop();

            if (_errorTagAggregator != null)
            {
                _errorTagAggregator.TagsChanged -= OnErrorTagsChanged;
                _errorTagAggregator.Dispose();
            }

            _view.Caret.PositionChanged -= OnCaretPositionChanged;
            _view.TextBuffer.Changed -= OnTextBufferChanged;
            _view.LayoutChanged -= OnViewLayoutChanged;
            _view.ViewportWidthChanged -= OnViewportSizeChanged;
            _view.ViewportHeightChanged -= OnViewportSizeChanged;
            _view.VisualElement.IsVisibleChanged -= OnVisualElementIsVisibleChanged;
            _view.VisualElement.MouseMove -= OnViewMouseMove;
            _view.Closed -= OnViewClosed;

            PetEventHub.ActivityOccurred -= OnIdeActivity;
            PetStore.Changed -= OnStoreChanged;
            PetStore.MilestoneAnnounced -= OnMilestoneAnnounced;
            PetStore.FocusStateChanged -= OnFocusStateChanged;

            for (var i = 0; i < _agents.Count; i++)
            {
                _agents[i].Dispose();
            }
            _agents.Clear();
            _particles.Clear();
        }

        private void HookRendering()
        {
            if (_isRenderingHooked) return;
            _isRenderingHooked = true;
            _lastRenderingTime = TimeSpan.MinValue;
            _throttleAccumulator = 0.0;
            _lastFrameSec = _clock.Elapsed.TotalSeconds;
            CompositionTarget.Rendering += OnCompositionRendering;
        }

        private void UnhookRendering()
        {
            if (!_isRenderingHooked) return;
            _isRenderingHooked = false;
            CompositionTarget.Rendering -= OnCompositionRendering;
        }

        private void OnViewMouseMove(object sender, MouseEventArgs e)
        {
            if (_view.IsClosed || !PetStore.State.Enabled || !PetStore.State.EditorOverlayEnabled) return;
            var pos = e.GetPosition(_view.VisualElement);
            _lastMouseX = pos.X;
            _lastMouseY = pos.Y;
            _lastMouseMoveSec = _clock.Elapsed.TotalSeconds;
        }

        private void SyncAgents()
        {
            var desiredSpecies = PetStore.State.GetActiveParty();
            var desiredSize = PetStore.State.EditorSize;

            var needsRebuild = _agents.Count != desiredSpecies.Count || _appliedEditorSize != desiredSize;
            if (!needsRebuild)
            {
                for (var i = 0; i < desiredSpecies.Count; i++)
                {
                    if (_agents[i].Species != desiredSpecies[i] || _agents[i].IsLeader != (i == 0))
                    {
                        needsRebuild = true;
                        break;
                    }
                }
            }

            if (!needsRebuild)
            {
                return;
            }

            var forceRebuildAll = _appliedEditorSize != desiredSize;
            _appliedEditorSize = desiredSize;

            // Preserve existing agents where slot + species + role + size match
            var oldAgents = new List<EditorPetAgent>(_agents);
            _agents.Clear();

            var usedOld = new bool[oldAgents.Count];
            var vw = Math.Max(80.0, _view.ViewportWidth);
            var editorSizeEnum = (EditorPetSize)desiredSize;

            for (var i = 0; i < desiredSpecies.Count; i++)
            {
                var sp = desiredSpecies[i];
                var isLeader = i == 0;
                EditorPetAgent? reused = null;

                if (!forceRebuildAll && i < oldAgents.Count && !usedOld[i] &&
                    oldAgents[i].Species == sp && oldAgents[i].IsLeader == isLeader)
                {
                    reused = oldAgents[i];
                    usedOld[i] = true;
                }

                if (reused != null)
                {
                    _agents.Add(reused);
                }
                else
                {
                    var size = isLeader
                        ? PetNames.GetEditorLeaderSizePx(editorSizeEnum)
                        : PetNames.GetEditorCompanionSizePx(editorSizeEnum);
                    var spawnX = 18.0 + _rng.NextDouble() * Math.Max(20.0, vw - size - 36.0);
                    var agent = new EditorPetAgent(
                        _view,
                        _layer,
                        _particles,
                        _clock,
                        sp,
                        size,
                        isLeader,
                        _map.Floor,
                        spawnX,
                        _rng);
                    _agents.Add(agent);
                }
            }

            for (var i = 0; i < oldAgents.Count; i++)
            {
                if (!usedOld[i])
                {
                    oldAgents[i].Dispose();
                }
            }
        }

        private void OnMilestoneAnnounced(object sender, string message)
        {
            if (_view.IsClosed || !PetStore.State.Enabled || !PetStore.State.EditorOverlayEnabled || PetStore.State.FocusShieldEnabled)
            {
                return;
            }

            if (_agents.Count > 0)
            {
                _agents[0].CelebrateMilestone(message);
            }
        }

        private void OnStoreChanged(object sender, EventArgs e)
        {
            if (_view.IsClosed) return;

            SyncAgents();
            for (var i = 0; i < _agents.Count; i++)
            {
                _agents[i].OnStoreStateUpdated(_map);
            }
            UpdateVisibilityAndTimer();
        }

        private void OnVisualElementIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            UpdateVisibilityAndTimer();
        }

        private void UpdateVisibilityAndTimer()
        {
            if (_view.IsClosed)
            {
                UnhookRendering();
                _layoutDebounceTimer.Stop();
                _errorCheckTimer.Stop();
                return;
            }

            var active = PetStore.State.Enabled && PetStore.State.EditorOverlayEnabled;
            _particleCanvas.Visibility = active ? Visibility.Visible : Visibility.Collapsed;
            for (var i = 0; i < _agents.Count; i++)
            {
                _agents[i].SetVisible(active);
            }

            if (!active)
            {
                _particles.Clear();
                UnhookRendering();
                _layoutDebounceTimer.Stop();
                _errorCheckTimer.Stop();
                return;
            }

            if (_view.VisualElement.IsVisible)
            {
                HookRendering();
            }
            else
            {
                UnhookRendering();
            }
        }

        private double GetTargetThrottleSeconds()
        {
            var allSleeping = _agents.Count > 0;
            for (var i = 0; i < _agents.Count; i++)
            {
                if (!_agents[i].IsSleeping)
                {
                    allSleeping = false;
                    break;
                }
            }

            if (allSleeping && !_particles.HasActiveParticles)
            {
                return 0.16;
            }

            if (PetStore.State.LowPowerMode)
            {
                return 0.038;
            }

            return 0.0;
        }

        private void OnViewLayoutChanged(object sender, TextViewLayoutChangedEventArgs e)
        {
            SchedulePlatformRebuild();
        }

        private void OnViewportSizeChanged(object sender, EventArgs e)
        {
            SchedulePlatformRebuild();
        }

        private void SchedulePlatformRebuild()
        {
            if (_view.IsClosed || !PetStore.State.Enabled || !PetStore.State.EditorOverlayEnabled) return;
            _layoutDebounceTimer.Stop();
            _layoutDebounceTimer.Start();
        }

        private void OnErrorTagsChanged(object sender, TagsChangedEventArgs e)
        {
            if (_view.IsClosed ||
                !PetStore.State.Enabled ||
                !PetStore.State.EditorOverlayEnabled ||
                !PetStore.State.ReactToErrors)
            {
                return;
            }

            _errorCheckTimer.Stop();
            _errorCheckTimer.Start();
        }

        private void CheckVisibleErrors()
        {
            if (_view.IsClosed ||
                _view.InLayout ||
                _errorTagAggregator == null ||
                !PetStore.State.Enabled ||
                !PetStore.State.EditorOverlayEnabled ||
                !PetStore.State.ReactToErrors ||
                PetStore.IsQuietFocus)
            {
                return;
            }

            var errorCount = 0;
            var warningCount = 0;
            var todoCount = 0;
            var firstLineNum = -1;
            var firstX = 0.0;
            var firstTopY = 0.0;
            var firstBottomY = 0.0;

            try
            {
                var lines = _view.TextViewLines;
                if (lines == null || !lines.IsValid || lines.Count == 0)
                {
                    return;
                }

                var visibleSpan = lines.FormattedSpan;
                foreach (var mappingTag in _errorTagAggregator.GetTags(visibleSpan))
                {
                    var errorType = mappingTag.Tag?.ErrorType;
                    if (!IsSevereErrorType(errorType))
                    {
                        if (string.Equals(errorType, PredefinedErrorTypeNames.Warning, StringComparison.OrdinalIgnoreCase))
                        {
                            warningCount++;
                        }
                        continue;
                    }

                    var spans = mappingTag.Span.GetSpans(_view.TextSnapshot);
                    if (spans.Count == 0) continue;

                    var errStart = spans[0].Start;
                    var viewLine = _view.GetTextViewLineContainingBufferPosition(errStart);
                    if (viewLine == null || viewLine.VisibilityState == VisibilityState.Unattached)
                    {
                        continue;
                    }

                    errorCount++;
                    if (firstLineNum < 0)
                    {
                        firstLineNum = errStart.GetContainingLine().LineNumber;
                        var bounds = viewLine.GetCharacterBounds(errStart);
                        firstX = bounds.Left - _view.ViewportLeft;
                        firstTopY = viewLine.Top - _view.ViewportTop;
                        firstBottomY = viewLine.Bottom - _view.ViewportTop;
                    }
                }

                for (var i = 0; i < lines.Count; i++)
                {
                    var lineText = lines[i].Extent.GetText();
                    if (lineText.IndexOf("TODO", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        lineText.IndexOf("FIXME", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        todoCount++;
                    }
                }
            }
            catch
            {
                return;
            }

            if (errorCount > 0 && firstLineNum >= 0)
            {
                _hadErrorsLastCheck = true;
                var now = _clock.Elapsed.TotalSeconds;
                var cooldown = firstLineNum != _lastErrorLine ? 5.0 : 18.0;
                if (now - _lastErrorReactSec >= cooldown && _agents.Count > 0)
                {
                    _lastErrorLine = firstLineNum;
                    _lastErrorReactSec = now;
                    var responder = _agents.Count > 1 ? _agents[1] : _agents[0];
                    responder.InspectErrorAt(firstLineNum, firstX, firstTopY, firstBottomY, _map);
                }
            }
            else if (errorCount == 0 && _hadErrorsLastCheck)
            {
                _hadErrorsLastCheck = false;
                _lastErrorLine = -1;
                if (_agents.Count > 0)
                {
                    _agents[0].CelebrateErrorFixed();
                }
            }
            else if (errorCount == 0 && (warningCount + todoCount) >= 5 && _agents.Count > 0)
            {
                var now = _clock.Elapsed.TotalSeconds;
                if (now - _lastWarningMoodSec >= 90.0)
                {
                    _lastWarningMoodSec = now;
                    _agents[0].OnWarningMood(warningCount, todoCount);
                }
            }
        }

        private static bool IsSevereErrorType(string? errorType)
        {
            return string.Equals(errorType, PredefinedErrorTypeNames.SyntaxError, StringComparison.OrdinalIgnoreCase)
                || string.Equals(errorType, PredefinedErrorTypeNames.CompilerError, StringComparison.OrdinalIgnoreCase)
                || string.Equals(errorType, PredefinedErrorTypeNames.OtherError, StringComparison.OrdinalIgnoreCase);
        }

        private void RebuildPlatformsAndNotify()
        {
            if (_view.IsClosed || _view.InLayout) return;

            _map.Rebuild(_view, FloorMargin, MinPlatformWidth, MinPlatformTop);
            for (var i = 0; i < _agents.Count; i++)
            {
                _agents[i].OnPlatformsRebuilt(_map);
            }
        }

        private void OnCaretPositionChanged(object sender, CaretPositionChangedEventArgs e)
        {
            if (!CanReactToEditorInput()) return;

            var flowHype = _recentEditTimes.Count >= 10;
            if (_agents.Count > 0)
            {
                _agents[0].OnEditorActivity(isTyping: false, flowHype: flowHype, flowCheerNow: false, _map);
            }
        }

        private void OnTextBufferChanged(object sender, TextContentChangedEventArgs e)
        {
            if (!CanReactToEditorInput()) return;

            var now = _clock.Elapsed.TotalSeconds;
            _lastEditSec = now;
            _recentEditTimes.Enqueue(now);
            while (_recentEditTimes.Count > 0 && now - _recentEditTimes.Peek() > 3.0)
            {
                _recentEditTimes.Dequeue();
            }

            var flowHype = _recentEditTimes.Count >= 10;
            var flowCheerNow = false;
            if (_recentEditTimes.Count >= 12 && now - _lastFlowCheerSec >= 18.0)
            {
                _lastFlowCheerSec = now;
                flowCheerNow = true;
            }

            var leveledUp = false;
            if (now - _lastTypingXpSec >= TypingXpCooldownSec)
            {
                _lastTypingXpSec = now;
                leveledUp = PetStore.AddXp(1);
            }

            if (_agents.Count > 0)
            {
                _agents[0].OnEditorActivity(isTyping: true, flowHype: flowHype, flowCheerNow: flowCheerNow, _map);
                if (leveledUp)
                {
                    _agents[0].CelebrateLevelUp();
                }
            }

            for (var i = 1; i < _agents.Count; i++)
            {
                _agents[i].OnCompanionTypingCheer(flowHype);
            }
        }

        private bool CanReactToEditorInput()
        {
            return !_view.IsClosed
                && !_view.InLayout
                && _view.HasAggregateFocus
                && PetStore.State.Enabled
                && PetStore.State.EditorOverlayEnabled;
        }

        private void OnIdeActivity(object sender, IdeActivityEventArgs e)
        {
            if (_view.IsClosed || !PetStore.State.Enabled || !PetStore.State.EditorOverlayEnabled) return;

            for (var i = 0; i < _agents.Count; i++)
            {
                _agents[i].QueueIdeActivity(e, i * 0.09);
            }
        }

        private void OnCompositionRendering(object sender, EventArgs e)
        {
            if (_view.IsClosed ||
                _view.InLayout ||
                !PetStore.State.Enabled ||
                !PetStore.State.EditorOverlayEnabled ||
                !_view.VisualElement.IsVisible)
            {
                return;
            }

            if (e is RenderingEventArgs re)
            {
                if (re.RenderingTime == _lastRenderingTime)
                {
                    return;
                }
                _lastRenderingTime = re.RenderingTime;
            }

            var now = _clock.Elapsed.TotalSeconds;
            var frameDt = Math.Max(0.0, now - _lastFrameSec);
            _lastFrameSec = now;
            _throttleAccumulator += frameDt;

            var targetInterval = GetTargetThrottleSeconds();
            if (targetInterval > 0.0 && _throttleAccumulator < targetInterval)
            {
                return;
            }

            var dt = Math.Min(0.08, Math.Max(0.001, _throttleAccumulator));
            _throttleAccumulator = 0.0;

            var vpLeft = _view.ViewportLeft;
            var vpTop = _view.ViewportTop;
            if (Math.Abs(vpLeft - _lastParticleViewportLeft) > 0.01 ||
                Math.Abs(vpTop - _lastParticleViewportTop) > 0.01)
            {
                _lastParticleViewportLeft = vpLeft;
                _lastParticleViewportTop = vpTop;
                _particleCanvasOffset.X = vpLeft;
                _particleCanvasOffset.Y = vpTop;
            }

            _particles.Update(dt);

            var hasMouseGaze = (now - _lastMouseMoveSec) < 3.5;
            var recentlyTyped = (now - _lastEditSec) < 2.2;
            for (var i = 0; i < _agents.Count; i++)
            {
                _agents[i].Step(now, dt, _map, hasMouseGaze, _lastMouseX, _lastMouseY, recentlyTyped);
            }

            // Friendly social interaction when two pets meet on the same platform
            if (_agents.Count > 1 && !PetStore.IsQuietFocus && now >= _nextGreetAtSec)
            {
                CheckSocialGreet(now);
            }
        }

        private void CheckSocialGreet(double now)
        {
            for (var i = 0; i < _agents.Count; i++)
            {
                var a = _agents[i];
                if (!a.IsSocialReady) continue;

                for (var j = i + 1; j < _agents.Count; j++)
                {
                    var b = _agents[j];
                    if (!b.IsSocialReady) continue;

                    var samePlatform = ReferenceEquals(a.CurrentPlatform, b.CurrentPlatform) ||
                        (a.CurrentPlatform != null && b.CurrentPlatform != null &&
                         a.CurrentPlatform.IsFloor && b.CurrentPlatform.IsFloor);

                    if (samePlatform && Math.Abs(a.CenterX - b.CenterX) < 20.0)
                    {
                        var midX = (a.CenterX + b.CenterX) * 0.5;
                        var topY = Math.Min(a.Top, b.Top);
                        var roll = _rng.Next(0, 3);

                        if (roll == 0)
                        {
                            a.Greet();
                            b.Greet();
                            _particles.EmitHearts(midX, topY, 3);
                        }
                        else if (roll == 1)
                        {
                            a.SocialHighFive(0.0);
                            b.SocialHighFive(0.08);
                            _particles.EmitSparkles(midX, topY, 4);
                        }
                        else
                        {
                            var dirA = a.CenterX <= b.CenterX ? -1.0 : 1.0;
                            a.StartTagChase(dirA);
                            b.ReactTagged(-dirA);
                            _particles.EmitDust(midX, topY + 26.0, 3);
                        }

                        _nextGreetAtSec = now + 9.0;
                        return;
                    }
                }
            }
        }
    }
}
