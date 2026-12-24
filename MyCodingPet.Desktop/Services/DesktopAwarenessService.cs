using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Threading;
using MyCodingPet.Services;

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
    /// 2. Music-Reactive: detects playing tracks from Spotify, YouTube Music, VLC, etc. via visible window titles.
    /// 3. App-Context Mood: classifies active foreground app category (IDE, Browser, Music, Meeting, Design).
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
        private static readonly Dictionary<uint, string> ProcessNameCache = new Dictionary<uint, string>();
        private static readonly StringBuilder TitleBuffer = new StringBuilder(256);

        private static DispatcherTimer? _pollTimer;
        private static bool _initialized;
        private static int _tickCounter;

        private static bool _hasLastInputSample;
        private static uint _lastInputTime;
        private static int _lastCursorX;
        private static int _lastCursorY;

        private static string _lastNotifiedTrack = string.Empty;
        private static double _lastMusicVibeSec = -999.0;
        private static double _lastFlowCelebrationSec = -999.0;

        public static DesktopAwarenessSnapshot Current { get; private set; }

        public static event EventHandler<NowPlayingInfo>? MusicTrackChanged;
        public static event EventHandler<int>? FlowComboReached;
        public static event EventHandler? SnapshotUpdated;

        public static void Initialize()
        {
            if (_initialized) return;
            _initialized = true;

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
            Current = default;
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

            // 1. Privacy-safe Typing Rhythm (GetLastInputInfo changed while cursor stayed still -> keyboard burst)
            if (state.DesktopTypingRhythmEnabled)
            {
                PollTypingRhythm(nowSec);
            }
            else if (RhythmTracker.Intensity > 0.0)
            {
                RhythmTracker.Reset();
            }

            // 2. Active Window App-Context & Music Detection every ~1.75s (every 7th tick)
            var appCat = Current.AppCategory;
            var activeProc = Current.ActiveProcessName;
            var isMusicPlaying = Current.IsMusicPlaying;
            var trackTitle = Current.NowPlayingTrack;
            var trackSource = Current.NowPlayingSource;

            if (_tickCounter % 7 == 1)
            {
                if (ProcessNameCache.Count > 128)
                {
                    ProcessNameCache.Clear();
                }

                if (state.DesktopAppContextEnabled || state.DesktopMusicReactiveEnabled)
                {
                    PollActiveWindowAndMusic(
                        state.DesktopAppContextEnabled,
                        state.DesktopMusicReactiveEnabled,
                        nowSec,
                        out appCat,
                        out activeProc,
                        out isMusicPlaying,
                        out trackTitle,
                        out trackSource);
                }
                else
                {
                    appCat = AppContextCategory.Unknown;
                    activeProc = string.Empty;
                    isMusicPlaying = false;
                    trackTitle = string.Empty;
                    trackSource = string.Empty;
                }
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

        private static void PollActiveWindowAndMusic(
            bool detectAppContext,
            bool detectMusic,
            double nowSec,
            out AppContextCategory appCategory,
            out string activeProcess,
            out bool isMusicPlaying,
            out string trackTitle,
            out string trackSource)
        {
            appCategory = AppContextCategory.Unknown;
            activeProcess = string.Empty;
            isMusicPlaying = false;
            trackTitle = string.Empty;
            trackSource = string.Empty;

            NowPlayingInfo detectedMusic = default;

            try
            {
                var fg = GetForegroundWindow();
                if (fg != IntPtr.Zero)
                {
                    var fgProc = GetProcessNameForWindow(fg);
                    var fgTitle = GetWindowTitleSafe(fg);
                    activeProcess = fgProc;

                    if (detectAppContext)
                    {
                        appCategory = DesktopAwarenessLogic.ClassifyProcessAndTitle(fgProc, fgTitle);
                    }

                    if (detectMusic)
                    {
                        detectedMusic = DesktopAwarenessLogic.TryExtractNowPlaying(fgProc, fgTitle);
                    }
                }

                // If foreground window isn't a music player, scan visible top-level windows for Spotify / YTM / VLC
                if (detectMusic && !detectedMusic.IsPlaying)
                {
                    NowPlayingInfo found = default;
                    EnumWindows((hWnd, _) =>
                    {
                        if (!IsWindowVisible(hWnd)) return true;
                        var len = GetWindowTextLength(hWnd);
                        if (len <= 3 || len > 240) return true;

                        var title = GetWindowTitleSafe(hWnd);
                        if (string.IsNullOrEmpty(title)) return true;

                        var proc = GetProcessNameForWindow(hWnd);
                        var candidate = DesktopAwarenessLogic.TryExtractNowPlaying(proc, title);
                        if (candidate.IsPlaying)
                        {
                            found = candidate;
                            return false; // stop enumeration on first playing track
                        }
                        return true;
                    }, IntPtr.Zero);

                    detectedMusic = found;
                }
            }
            catch
            {
                // Ignore transient Win32 access denied on elevated processes
            }

            if (detectMusic && detectedMusic.IsPlaying)
            {
                isMusicPlaying = true;
                trackTitle = detectedMusic.TrackTitle;
                trackSource = detectedMusic.SourceApp;

                if (!string.Equals(trackTitle, _lastNotifiedTrack, StringComparison.Ordinal))
                {
                    _lastNotifiedTrack = trackTitle;
                    if (nowSec - _lastMusicVibeSec >= 240.0)
                    {
                        _lastMusicVibeSec = nowSec;
                        DesktopPetStore.RecordMusicVibe();
                    }
                    MusicTrackChanged?.Invoke(null, detectedMusic);
                }
            }
            else
            {
                _lastNotifiedTrack = string.Empty;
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

        private static string GetWindowTitleSafe(IntPtr hWnd)
        {
            try
            {
                TitleBuffer.Clear();
                var copied = GetWindowText(hWnd, TitleBuffer, TitleBuffer.Capacity);
                return copied > 0 ? TitleBuffer.ToString(0, copied) : string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }
    }
}
