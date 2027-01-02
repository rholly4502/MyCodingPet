using System;

namespace MyCodingPet.Services
{
    public enum FocusPhase
    {
        Idle = 0,
        Focusing = 1,
        Paused = 2,
        Overtime = 3,
        Break = 4,
    }

    public sealed class FocusSessionSnapshot
    {
        public FocusSessionSnapshot(
            FocusPhase phase,
            int remainingSeconds,
            int overtimeSeconds,
            int totalSeconds,
            int activeWorkMinutes,
            int activeBreakMinutes,
            string intention)
        {
            Phase = phase;
            RemainingSeconds = Math.Max(0, remainingSeconds);
            OvertimeSeconds = Math.Max(0, overtimeSeconds);
            TotalSeconds = Math.Max(0, totalSeconds);
            ActiveWorkMinutes = Math.Max(0, activeWorkMinutes);
            ActiveBreakMinutes = Math.Max(0, activeBreakMinutes);
            Intention = intention ?? string.Empty;
        }

        public FocusPhase Phase { get; }
        public int RemainingSeconds { get; }
        public int OvertimeSeconds { get; }
        public int TotalSeconds { get; }
        public int ActiveWorkMinutes { get; }
        public int ActiveBreakMinutes { get; }
        public string Intention { get; }

        public bool IsActive => Phase != FocusPhase.Idle;

        public double Progress
        {
            get
            {
                if (Phase == FocusPhase.Idle) return 0.0;
                if (Phase == FocusPhase.Overtime) return 1.0;
                if (TotalSeconds <= 0) return 0.0;
                var done = Math.Max(0, TotalSeconds - RemainingSeconds);
                return Math.Max(0.0, Math.Min(1.0, done / (double)TotalSeconds));
            }
        }

        public string PhaseIcon => Phase switch
        {
            FocusPhase.Focusing => "🍅",
            FocusPhase.Paused => "⏸",
            FocusPhase.Overtime => "✨",
            FocusPhase.Break => "☕",
            _ => "🍅",
        };

        public string FormattedClock
        {
            get
            {
                if (Phase == FocusPhase.Overtime)
                {
                    var om = OvertimeSeconds / 60;
                    var os = OvertimeSeconds % 60;
                    return $"+{om:D2}:{os:D2}";
                }

                var sec = Phase == FocusPhase.Idle ? ActiveWorkMinutes * 60 : RemainingSeconds;
                var m = Math.Max(0, sec) / 60;
                var s = Math.Max(0, sec) % 60;
                return $"{m:D2}:{s:D2}";
            }
        }

        public string OverlayBadgeText => Phase switch
        {
            FocusPhase.Focusing => $"🍅 {FormattedClock}",
            FocusPhase.Paused => $"⏸ {FormattedClock}",
            FocusPhase.Overtime => $"✨ {FormattedClock}",
            FocusPhase.Break => $"☕ {FormattedClock}",
            _ => string.Empty,
        };
    }

    public sealed class FocusTickResult
    {
        public bool StateChanged { get; set; }
        public bool SessionCompleted { get; set; }
        public int CompletedWorkMinutes { get; set; }
        public bool EnteredOvertime { get; set; }
        public bool EnteredBreak { get; set; }
        public bool BreakFinished { get; set; }
    }

    public sealed class FocusStopResult
    {
        public FocusPhase PreviousPhase { get; set; }
        public int PartialFocusMinutes { get; set; }
        public int OvertimeMinutes { get; set; }
    }

    /// <summary>
    /// Pure, UI-independent 5-state focus session machine (Idle, Focusing, Paused, Overtime, Break).
    /// Keeps session durations locked at start so mid-session preset changes never corrupt credited minutes.
    /// </summary>
    public sealed class FocusSessionStateMachine
    {
        public const int MinPartialCreditMinutes = 5;
        public const int MaxIntentionLength = 40;

        private FocusPhase _phase = FocusPhase.Idle;
        private int _remainingSeconds;
        private int _overtimeSeconds;
        private int _totalSeconds;
        private int _activeWorkMinutes = 25;
        private int _activeBreakMinutes = 5;
        private string _intention = string.Empty;
        private int _completedSessionsInCycle;
        private bool _isLongBreakPending;

        public FocusPhase Phase => _phase;
        public int RemainingSeconds => _remainingSeconds;
        public int OvertimeSeconds => _overtimeSeconds;
        public int TotalSeconds => _totalSeconds;
        public int ActiveWorkMinutes => _activeWorkMinutes;
        public int ActiveBreakMinutes => _activeBreakMinutes;
        public string Intention => _intention;
        public int CompletedSessionsInCycle => _completedSessionsInCycle;
        public bool IsLongBreakPending => _isLongBreakPending;

        public static string SanitizeIntention(string? raw)
        {
            var trimmed = (raw ?? string.Empty).Trim();
            if (trimmed.Length > MaxIntentionLength)
            {
                trimmed = trimmed.Substring(0, MaxIntentionLength).TrimEnd();
            }
            return trimmed;
        }

        public FocusSessionSnapshot StartFocus(int workMinutes, int breakMinutes, string? intention = null)
        {
            _activeWorkMinutes = Math.Max(5, Math.Min(180, workMinutes));
            _activeBreakMinutes = Math.Max(1, Math.Min(30, breakMinutes));
            _totalSeconds = _activeWorkMinutes * 60;
            _remainingSeconds = _totalSeconds;
            _overtimeSeconds = 0;
            _intention = SanitizeIntention(intention);
            _phase = FocusPhase.Focusing;
            return GetSnapshot();
        }

        public FocusStopResult StartBreak(int breakMinutes, bool autoLongBreakEnabled = false)
        {
            var result = new FocusStopResult { PreviousPhase = _phase };
            if (_phase == FocusPhase.Overtime)
            {
                result.OvertimeMinutes = _overtimeSeconds / 60;
            }
            else if (_phase == FocusPhase.Focusing || _phase == FocusPhase.Paused)
            {
                var elapsedMin = Math.Max(0, _totalSeconds - _remainingSeconds) / 60;
                if (elapsedMin >= MinPartialCreditMinutes)
                {
                    result.PartialFocusMinutes = elapsedMin;
                }
            }

            var effectiveBreak = Math.Max(1, Math.Min(30, breakMinutes));
            if (autoLongBreakEnabled && _isLongBreakPending)
            {
                effectiveBreak = Math.Min(30, effectiveBreak * 3);
            }
            _isLongBreakPending = false;
            _activeBreakMinutes = effectiveBreak;
            _totalSeconds = _activeBreakMinutes * 60;
            _remainingSeconds = _totalSeconds;
            _overtimeSeconds = 0;
            _phase = FocusPhase.Break;
            return result;
        }

        public bool Pause()
        {
            if (_phase != FocusPhase.Focusing)
            {
                return false;
            }

            _phase = FocusPhase.Paused;
            return true;
        }

        public bool Resume()
        {
            if (_phase != FocusPhase.Paused)
            {
                return false;
            }

            _phase = FocusPhase.Focusing;
            return true;
        }

        public bool ExtendFocusMinutes(int extraMinutes = 5)
        {
            if (extraMinutes <= 0 || (_phase != FocusPhase.Focusing && _phase != FocusPhase.Paused))
            {
                return false;
            }

            var cappedAdd = Math.Min(extraMinutes, Math.Max(0, 180 - _activeWorkMinutes));
            if (cappedAdd <= 0)
            {
                return false;
            }

            _activeWorkMinutes += cappedAdd;
            _totalSeconds += cappedAdd * 60;
            _remainingSeconds += cappedAdd * 60;
            return true;
        }

        public bool SkipBreak()
        {
            if (_phase != FocusPhase.Break)
            {
                return false;
            }

            _phase = FocusPhase.Idle;
            _remainingSeconds = 0;
            _overtimeSeconds = 0;
            _totalSeconds = 0;
            return true;
        }

        public FocusStopResult Stop()
        {
            var result = new FocusStopResult { PreviousPhase = _phase };
            if (_phase == FocusPhase.Focusing || _phase == FocusPhase.Paused)
            {
                var elapsedMin = Math.Max(0, _totalSeconds - _remainingSeconds) / 60;
                if (elapsedMin >= MinPartialCreditMinutes)
                {
                    result.PartialFocusMinutes = elapsedMin;
                }
            }
            else if (_phase == FocusPhase.Overtime)
            {
                result.OvertimeMinutes = _overtimeSeconds / 60;
            }

            _phase = FocusPhase.Idle;
            _remainingSeconds = 0;
            _overtimeSeconds = 0;
            _totalSeconds = 0;
            return result;
        }

        public FocusTickResult Tick(bool softOvertimeEnabled, bool autoLongBreakEnabled = false)
        {
            var res = new FocusTickResult();
            switch (_phase)
            {
                case FocusPhase.Focusing:
                    _remainingSeconds = Math.Max(0, _remainingSeconds - 1);
                    res.StateChanged = true;
                    if (_remainingSeconds <= 0)
                    {
                        res.SessionCompleted = true;
                        res.CompletedWorkMinutes = _activeWorkMinutes;
                        _completedSessionsInCycle++;
                        _isLongBreakPending = autoLongBreakEnabled && (_completedSessionsInCycle % 4 == 0);
                        if (softOvertimeEnabled)
                        {
                            _phase = FocusPhase.Overtime;
                            _overtimeSeconds = 0;
                            res.EnteredOvertime = true;
                        }
                        else
                        {
                            var effectiveBreak = _isLongBreakPending
                                ? Math.Min(30, _activeBreakMinutes * 3)
                                : _activeBreakMinutes;
                            _isLongBreakPending = false;
                            _phase = FocusPhase.Break;
                            _activeBreakMinutes = effectiveBreak;
                            _totalSeconds = _activeBreakMinutes * 60;
                            _remainingSeconds = _totalSeconds;
                            _overtimeSeconds = 0;
                            res.EnteredBreak = true;
                        }
                    }
                    break;

                case FocusPhase.Overtime:
                    _overtimeSeconds++;
                    res.StateChanged = true;
                    break;

                case FocusPhase.Break:
                    _remainingSeconds = Math.Max(0, _remainingSeconds - 1);
                    res.StateChanged = true;
                    if (_remainingSeconds <= 0)
                    {
                        _phase = FocusPhase.Idle;
                        _totalSeconds = 0;
                        res.BreakFinished = true;
                    }
                    break;
            }

            return res;
        }

        public FocusSessionSnapshot GetSnapshot(int idlePreviewWorkMinutes = 0, int idlePreviewBreakMinutes = 0)
        {
            if (_phase == FocusPhase.Idle && idlePreviewWorkMinutes > 0)
            {
                var w = Math.Max(5, Math.Min(180, idlePreviewWorkMinutes));
                var b = idlePreviewBreakMinutes > 0 ? Math.Max(1, Math.Min(30, idlePreviewBreakMinutes)) : _activeBreakMinutes;
                return new FocusSessionSnapshot(FocusPhase.Idle, w * 60, 0, w * 60, w, b, _intention);
            }

            return new FocusSessionSnapshot(
                _phase,
                _remainingSeconds,
                _overtimeSeconds,
                _totalSeconds,
                _activeWorkMinutes,
                _activeBreakMinutes,
                _intention);
        }

        public LiveFocusRecord ExportLiveRecord(DateTime utcNow, int processId)
        {
            var utc = utcNow.Kind == DateTimeKind.Utc ? utcNow : utcNow.ToUniversalTime();
            var startedUtc = _phase == FocusPhase.Overtime
                ? utc.AddSeconds(-_overtimeSeconds)
                : utc;
            var endsUtc = (_phase == FocusPhase.Focusing || _phase == FocusPhase.Break)
                ? utc.AddSeconds(_remainingSeconds)
                : utc;

            return new LiveFocusRecord
            {
                Phase = (int)_phase,
                PhaseStartedUtc = startedUtc.ToString("O", System.Globalization.CultureInfo.InvariantCulture),
                PhaseEndsUtc = endsUtc.ToString("O", System.Globalization.CultureInfo.InvariantCulture),
                TotalSeconds = _totalSeconds,
                RemainingWhenPaused = _phase == FocusPhase.Paused ? _remainingSeconds : 0,
                ActiveWorkMinutes = _activeWorkMinutes,
                ActiveBreakMinutes = _activeBreakMinutes,
                Intention = _intention,
                OwnerProcessId = processId,
                UpdatedUtc = utc.ToString("O", System.Globalization.CultureInfo.InvariantCulture),
            };
        }

        public bool ImportLiveRecord(LiveFocusRecord? record, DateTime utcNow, bool softOvertimeEnabled)
        {
            if (record == null || !Enum.IsDefined(typeof(FocusPhase), record.Phase))
            {
                return false;
            }

            var utc = utcNow.Kind == DateTimeKind.Utc ? utcNow : utcNow.ToUniversalTime();
            var targetPhase = (FocusPhase)record.Phase;
            _activeWorkMinutes = Math.Max(5, Math.Min(180, record.ActiveWorkMinutes > 0 ? record.ActiveWorkMinutes : 25));
            _activeBreakMinutes = Math.Max(1, Math.Min(30, record.ActiveBreakMinutes > 0 ? record.ActiveBreakMinutes : 5));
            _intention = SanitizeIntention(record.Intention);

            DateTime.TryParse(
                record.PhaseStartedUtc,
                System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.RoundtripKind,
                out var startedUtc);
            DateTime.TryParse(
                record.PhaseEndsUtc,
                System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.RoundtripKind,
                out var endsUtc);

            switch (targetPhase)
            {
                case FocusPhase.Idle:
                    _phase = FocusPhase.Idle;
                    _remainingSeconds = 0;
                    _overtimeSeconds = 0;
                    _totalSeconds = 0;
                    return true;

                case FocusPhase.Paused:
                    _phase = FocusPhase.Paused;
                    _totalSeconds = Math.Max(record.TotalSeconds, _activeWorkMinutes * 60);
                    _remainingSeconds = Math.Max(0, Math.Min(_totalSeconds, record.RemainingWhenPaused));
                    _overtimeSeconds = 0;
                    return true;

                case FocusPhase.Focusing:
                {
                    var rem = endsUtc > DateTime.MinValue
                        ? (int)Math.Ceiling((endsUtc.ToUniversalTime() - utc).TotalSeconds)
                        : _activeWorkMinutes * 60;
                    _totalSeconds = Math.Max(record.TotalSeconds, _activeWorkMinutes * 60);
                    if (rem > 0)
                    {
                        _phase = FocusPhase.Focusing;
                        _remainingSeconds = Math.Min(_totalSeconds, rem);
                        _overtimeSeconds = 0;
                    }
                    else if (softOvertimeEnabled)
                    {
                        _phase = FocusPhase.Overtime;
                        _remainingSeconds = 0;
                        _overtimeSeconds = Math.Max(0, -rem);
                    }
                    else
                    {
                        _phase = FocusPhase.Idle;
                        _remainingSeconds = 0;
                        _overtimeSeconds = 0;
                        _totalSeconds = 0;
                    }
                    return true;
                }

                case FocusPhase.Overtime:
                {
                    var over = startedUtc > DateTime.MinValue
                        ? (int)Math.Max(0, (utc - startedUtc.ToUniversalTime()).TotalSeconds)
                        : 0;
                    _phase = FocusPhase.Overtime;
                    _totalSeconds = Math.Max(record.TotalSeconds, _activeWorkMinutes * 60);
                    _remainingSeconds = 0;
                    _overtimeSeconds = over;
                    return true;
                }

                case FocusPhase.Break:
                {
                    var rem = endsUtc > DateTime.MinValue
                        ? (int)Math.Ceiling((endsUtc.ToUniversalTime() - utc).TotalSeconds)
                        : 0;
                    if (rem > 0)
                    {
                        _phase = FocusPhase.Break;
                        _totalSeconds = Math.Max(record.TotalSeconds, _activeBreakMinutes * 60);
                        _remainingSeconds = Math.Min(_totalSeconds, rem);
                        _overtimeSeconds = 0;
                    }
                    else
                    {
                        _phase = FocusPhase.Idle;
                        _remainingSeconds = 0;
                        _overtimeSeconds = 0;
                        _totalSeconds = 0;
                    }
                    return true;
                }

                default:
                    return false;
            }
        }
    }
}
