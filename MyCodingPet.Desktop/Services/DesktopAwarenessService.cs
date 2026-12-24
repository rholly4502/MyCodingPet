using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using MyCodingPet.Services;
using FormsPowerLineStatus = System.Windows.Forms.PowerLineStatus;
using FormsSystemInfo = System.Windows.Forms.SystemInformation;

namespace MyCodingPet.Desktop.Services
{
    internal readonly struct DesktopAwarenessSnapshot
    {
        public DesktopAwarenessSnapshot(
            AppContextCategory appCategory,
            string activeProcessName,
            bool isMusicPlaying,
            string nowPlayingTrack,
            string nowPlayingSource,
            double typingIntensity,
            int flowLevel)
        {
            AppCategory = appCategory;
            ActiveProcessName = activeProcessName ?? string.Empty;
            IsMusicPlaying = isMusicPlaying;
            NowPlayingTrack = nowPlayingTrack ?? string.Empty;
            NowPlayingSource = nowPlayingSource ?? string.Empty;
            TypingIntensity = typingIntensity;
            FlowLevel = flowLevel;
        }

        public AppContextCategory AppCategory { get; }
        public string ActiveProcessName { get; }
        public bool IsMusicPlaying { get; }
        public string NowPlayingTrack { get; }
        public string NowPlayingSource { get; }
        public double TypingIntensity { get; }
        public int FlowLevel { get; }
    }

    /// <summary>
    /// Privacy-safe desktop awareness service:
    /// 1. Typing Rhythm: polls GetLastInputInfo + GetCursorPos (NO keyboard hook, NEVER reads keys).
    /// 2. Music-Reactive: O(1) cached player window check + background EnumWindows fallback (never stalls UI thread).
    /// 3. App-Context Mood: classifies active foreground app category (IDE, Browser, Music, Meeting, Design).
    /// 4. Cached Battery Status: polled every 15s for adaptive FPS power saving.
    /// </summary>
    internal static class DesktopAwarenessService
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct LASTINPUTINFO
        {
            public uint cbSize;
            public uint dwTime;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int X;
            public int Y;
        }

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetCursorPos(out POINT lpPoint);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

        [DllImport("user32.dll")]
        private static extern int GetWindowTextLength(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        private static readonly Stopwatch Clock = Stopwatch.StartNew();
        private static readonly TypingRhythmTracker RhythmTracker = new TypingRhythmTracker();
        private static readonly ConcurrentDictionary<uint, string> ProcessNameCache = new ConcurrentDictionary<uint, string>();

        private static DispatcherTimer? _pollTimer;
        private static bool _initialized;
        private static int _tickCounter;
        private static int _bgScanInFlight;

        private static bool _hasLastInputSample;
        private static uint _lastInputTime;
        private static int _lastCursorX;
        private static int _lastCursorY;

        // Cached O(1) music player window handle + background scan state
        private static IntPtr _cachedMusicHwnd = IntPtr.Zero;
        private static double _lastFullMusicEnumSec = -99.0;
        private static double _lastBatteryCheckSec = -99.0;
        private static volatile bool _isRunningOnBattery;

        // Background-published foreground/music state
        private static readonly object BgSync = new object();
        private static AppContextCategory _bgAppCategory = AppContextCategory.Unknown;
        private static string _bgActiveProcess = string.Empty;
        private static bool _bgIsMusicPlaying;
        private static string _bgTrackTitle = string.Empty;
        private static string _bgTrackSource = string.Empty;

        private static string _lastNotifiedTrack = string.Empty;
        private static double _lastMusicVibeSec = -999.0;
        private static double _lastFlowCelebrationSec = -999.0;

        public static DesktopAwarenessSnapshot Current { get; private set; }
        public static bool IsRunningOnBattery => _isRunningOnBattery;

        public static event EventHandler<NowPlayingInfo>? MusicTrackChanged;
        public static event EventHandler<int>? FlowComboReached;
        public static event EventHandler? SnapshotUpdated;

        public static void Initialize()
        {
            if (_initialized) return;
            _initialized = true;
            RefreshBatteryStatus();

            _pollTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(250),
            };
            _pollTimer.Tick += OnPollTick;
            _pollTimer.Start();
        }

        public static void Shutdown()
        {
            if (!_initialized) return;
            _initialized = false;

            if (_pollTimer != null)
            {
                _pollTimer.Stop();
                _pollTimer.Tick -= OnPollTick;
                _pollTimer = null;
            }

            RhythmTracker.Reset();
            ProcessNameCache.Clear();
            _cachedMusicHwnd = IntPtr.Zero;
            Current = default;
        }

        private static void RefreshBatteryStatus()
        {
            try
            {
                _isRunningOnBattery = FormsSystemInfo.PowerStatus.PowerLineStatus == FormsPowerLineStatus.Offline;
            }
            catch
            {
                _isRunningOnBattery = false;
            }
        }

        private static void OnPollTick(object? sender, EventArgs e)
        {
            var state = DesktopPetStore.State;
            if (!state.Enabled)
            {
                return;
            }

            var nowSec = Clock.Elapsed.TotalSeconds;
            _tickCounter++;

            if (nowSec - _lastBatteryCheckSec >= 15.0)
            {
                _lastBatteryCheckSec = nowSec;
                RefreshBatteryStatus();
            }

            // 1. Privacy-safe Typing Rhythm (fast O(1) Win32 calls)
            if (state.DesktopTypingRhythmEnabled)
            {
                PollTypingRhythm(nowSec);
            }
            else if (RhythmTracker.Intensity > 0.0)
            {
                RhythmTracker.Reset();
            }

            // 2. Schedule off-UI-thread Active Window & Music scan every ~1.75s (every 7th tick)
            var detectApp = state.DesktopAppContextEnabled;
            var detectMusic = state.DesktopMusicReactiveEnabled;
            if (_tickCounter % 7 == 1)
            {
                if (detectApp || detectMusic)
                {
                    if (Interlocked.CompareExchange(ref _bgScanInFlight, 1, 0) == 0)
                    {
                        _ = Task.Run(() => RunBackgroundWindowAndMusicScan(detectApp, detectMusic, nowSec));
                    }
                }
                else
                {
                    lock (BgSync)
                    {
                        _bgAppCategory = AppContextCategory.Unknown;
                        _bgActiveProcess = string.Empty;
                        _bgIsMusicPlaying = false;
                        _bgTrackTitle = string.Empty;
                        _bgTrackSource = string.Empty;
                    }
                    _cachedMusicHwnd = IntPtr.Zero;
                }
            }

            AppContextCategory appCat;
            string activeProc;
            bool isMusicPlaying;
            string trackTitle;
            string trackSource;
            lock (BgSync)
            {
                appCat = _bgAppCategory;
                activeProc = _bgActiveProcess;
                isMusicPlaying = _bgIsMusicPlaying;
                trackTitle = _bgTrackTitle;
                trackSource = _bgTrackSource;
            }

            Current = new DesktopAwarenessSnapshot(
                appCategory: appCat,
                activeProcessName: activeProc,
                isMusicPlaying: isMusicPlaying,
                nowPlayingTrack: trackTitle,
                nowPlayingSource: trackSource,
                typingIntensity: RhythmTracker.Intensity,
                flowLevel: RhythmTracker.FlowLevel);

            if (_tickCounter % 7 == 1)
            {
                if (isMusicPlaying && !string.IsNullOrEmpty(trackTitle))
                {
                    if (!string.Equals(trackTitle, _lastNotifiedTrack, StringComparison.Ordinal))
                    {
                        _lastNotifiedTrack = trackTitle;
                        if (nowSec - _lastMusicVibeSec >= 240.0)
                        {
                            _lastMusicVibeSec = nowSec;
                            DesktopPetStore.RecordMusicVibe();
                        }
                        MusicTrackChanged?.Invoke(null, new NowPlayingInfo(true, trackTitle, trackSource));
                    }
                }
                else
                {
                    _lastNotifiedTrack = string.Empty;
                }

                SnapshotUpdated?.Invoke(null, EventArgs.Empty);
            }
        }

        private static void PollTypingRhythm(double nowSec)
        {
            var lii = new LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf<LASTINPUTINFO>() };
            if (!GetLastInputInfo(ref lii) || !GetCursorPos(out var pt))
            {
                RhythmTracker.Step(nowSec, 0.25);
                return;
            }

            if (_hasLastInputSample)
            {
                var inputChanged = lii.dwTime != _lastInputTime;
                var cursorMoved = Math.Abs(pt.X - _lastCursorX) > 2 || Math.Abs(pt.Y - _lastCursorY) > 2;

                if (inputChanged && !cursorMoved)
                {
                    RhythmTracker.RecordActivityPulse(nowSec);
                }
            }

            _hasLastInputSample = true;
            _lastInputTime = lii.dwTime;
            _lastCursorX = pt.X;
            _lastCursorY = pt.Y;

            RhythmTracker.Step(nowSec, 0.25);

            // Celebrate sustained typing flow (>= 12s at FlowLevel >= 2, max once per 90s)
            if (RhythmTracker.SustainedFlowSeconds >= 12.0 && (nowSec - _lastFlowCelebrationSec) >= 90.0)
            {
                _lastFlowCelebrationSec = nowSec;
                FlowComboReached?.Invoke(null, RhythmTracker.FlowLevel);
            }
        }

        private static void RunBackgroundWindowAndMusicScan(bool detectAppContext, bool detectMusic, double nowSec)
        {
            try
            {
                if (ProcessNameCache.Count > 128)
                {
                    ProcessNameCache.Clear();
                }

                var titleBuf = new StringBuilder(256);
                var appCategory = AppContextCategory.Unknown;
                var activeProcess = string.Empty;
                NowPlayingInfo detectedMusic = default;

                var fg = GetForegroundWindow();
                if (fg != IntPtr.Zero)
                {
                    var fgProc = GetProcessNameForWindow(fg);
                    var fgTitle = GetWindowTitleSafe(fg, titleBuf);
                    activeProcess = fgProc;

                    if (detectAppContext)
                    {
                        appCategory = DesktopAwarenessLogic.ClassifyProcessAndTitle(fgProc, fgTitle);
                    }

                    if (detectMusic)
                    {
                        detectedMusic = DesktopAwarenessLogic.TryExtractNowPlaying(fgProc, fgTitle);
                        if (detectedMusic.IsPlaying)
                        {
                            _cachedMusicHwnd = fg;
                        }
                    }
                }

                // O(1) fast path: check previously discovered music player HWND before running EnumWindows
                if (detectMusic && !detectedMusic.IsPlaying && _cachedMusicHwnd != IntPtr.Zero)
                {
                    if (IsWindowVisible(_cachedMusicHwnd))
                    {
                        var title = GetWindowTitleSafe(_cachedMusicHwnd, titleBuf);
                        var proc = GetProcessNameForWindow(_cachedMusicHwnd);
                        var cachedCandidate = DesktopAwarenessLogic.TryExtractNowPlaying(proc, title);
                        if (cachedCandidate.IsPlaying)
                        {
                            detectedMusic = cachedCandidate;
                        }
                        else if (string.IsNullOrEmpty(proc))
                        {
                            _cachedMusicHwnd = IntPtr.Zero;
                        }
                    }
                    else
                    {
                        _cachedMusicHwnd = IntPtr.Zero;
                    }
                }

                // Throttled background EnumWindows fallback (every 6s when no cached player is active)
                if (detectMusic && !detectedMusic.IsPlaying && (nowSec - _lastFullMusicEnumSec) >= 6.0)
                {
                    _lastFullMusicEnumSec = nowSec;
                    NowPlayingInfo found = default;
                    IntPtr foundHwnd = IntPtr.Zero;

                    EnumWindows((hWnd, _) =>
                    {
                        if (!IsWindowVisible(hWnd)) return true;
                        var len = GetWindowTextLength(hWnd);
                        if (len <= 3 || len > 240) return true;

                        var title = GetWindowTitleSafe(hWnd, titleBuf);
                        if (string.IsNullOrEmpty(title)) return true;

                        var proc = GetProcessNameForWindow(hWnd);
                        var candidate = DesktopAwarenessLogic.TryExtractNowPlaying(proc, title);
                        if (candidate.IsPlaying)
                        {
                            found = candidate;
                            foundHwnd = hWnd;
                            return false;
                        }
                        return true;
                    }, IntPtr.Zero);

                    detectedMusic = found;
                    if (foundHwnd != IntPtr.Zero)
                    {
                        _cachedMusicHwnd = foundHwnd;
                    }
                }

                lock (BgSync)
                {
                    _bgAppCategory = appCategory;
                    _bgActiveProcess = activeProcess;
                    _bgIsMusicPlaying = detectMusic && detectedMusic.IsPlaying;
                    _bgTrackTitle = _bgIsMusicPlaying ? detectedMusic.TrackTitle : string.Empty;
                    _bgTrackSource = _bgIsMusicPlaying ? detectedMusic.SourceApp : string.Empty;
                }
            }
            catch
            {
                // Ignore transient Win32 access denied on elevated processes
            }
            finally
            {
                Interlocked.Exchange(ref _bgScanInFlight, 0);
            }
        }

        private static string GetProcessNameForWindow(IntPtr hWnd)
        {
            GetWindowThreadProcessId(hWnd, out var pid);
            if (pid == 0) return string.Empty;

            if (ProcessNameCache.TryGetValue(pid, out var cached))
            {
                return cached;
            }

            try
            {
                using var proc = Process.GetProcessById((int)pid);
                var name = proc.ProcessName ?? string.Empty;
                ProcessNameCache[pid] = name;
                return name;
            }
            catch
            {
                ProcessNameCache[pid] = string.Empty;
                return string.Empty;
            }
        }

        private static string GetWindowTitleSafe(IntPtr hWnd, StringBuilder buffer)
        {
            try
            {
                buffer.Clear();
                var copied = GetWindowText(hWnd, buffer, buffer.Capacity);
                return copied > 0 ? buffer.ToString(0, copied) : string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }
    }
}
