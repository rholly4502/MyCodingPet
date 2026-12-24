using System;
using System.Collections.Generic;

namespace MyCodingPet.Services
{
    public enum AppContextCategory
    {
        Unknown = 0,
        CodingIde = 1,
        Browser = 2,
        MediaMusic = 3,
        ChatMeeting = 4,
        DesignCreative = 5,
    }

    public enum DesktopGitEventKind
    {
        None = 0,
        Commit = 1,
        Push = 2,
    }

    public readonly struct NowPlayingInfo
    {
        public NowPlayingInfo(bool isPlaying, string trackTitle, string sourceApp)
        {
            IsPlaying = isPlaying;
            TrackTitle = trackTitle ?? string.Empty;
            SourceApp = sourceApp ?? string.Empty;
        }

        public bool IsPlaying { get; }
        public string TrackTitle { get; }
        public string SourceApp { get; }
    }

    public readonly struct DesktopGitEvent
    {
        public DesktopGitEvent(DesktopGitEventKind kind, string summary)
        {
            Kind = kind;
            Summary = summary ?? string.Empty;
        }

        public DesktopGitEventKind Kind { get; }
        public string Summary { get; }
    }

    /// <summary>
    /// Pure, privacy-safe classification and parsing helpers for Desktop v4.0 Phase 3:
    /// active application category detection, media player Now-Playing title parsing,
    /// zero-keylogger typing rhythm calculation, and standalone Git reflog parsing.
    /// </summary>
    public static class DesktopAwarenessLogic
    {
        private static readonly HashSet<string> IdeProcesses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "code", "code - insiders", "devenv", "rider64", "rider", "idea64", "webstorm64",
            "pycharm64", "goland64", "clion64", "cursor", "windsurf", "zed", "nvim",
            "windowsterminal", "wt", "powershell", "pwsh", "cmd", "mintty", "sublime_text",
        };

        private static readonly HashSet<string> BrowserProcesses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "chrome", "msedge", "firefox", "brave", "opera", "vivaldi", "arc",
        };

        private static readonly HashSet<string> MusicProcesses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "spotify", "applemusic", "music.ui", "vlc", "foobar2000", "musicbee", "aimp", "tidal",
        };

        private static readonly HashSet<string> MeetingProcesses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "teams", "ms-teams", "zoom", "discord", "slack", "whatsapp", "webex", "skype",
        };

        private static readonly HashSet<string> DesignProcesses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "figma", "photoshop", "illustrator", "blender", "aseprite", "krita", "gimp",
        };

        public static AppContextCategory ClassifyProcessAndTitle(string? processName, string? windowTitle)
        {
            var proc = NormalizeProcessName(processName);
            var title = (windowTitle ?? string.Empty).Trim();

            if (string.IsNullOrEmpty(proc))
            {
                return AppContextCategory.Unknown;
            }

            if (IdeProcesses.Contains(proc))
            {
                return AppContextCategory.CodingIde;
            }

            if (MusicProcesses.Contains(proc))
            {
                return AppContextCategory.MediaMusic;
            }

            if (MeetingProcesses.Contains(proc))
            {
                return AppContextCategory.ChatMeeting;
            }

            if (DesignProcesses.Contains(proc))
            {
                return AppContextCategory.DesignCreative;
            }

            if (BrowserProcesses.Contains(proc))
            {
                // Detect browser-based meetings or music streaming tabs cleanly from title suffix
                if (ContainsIgnoreCase(title, "Google Meet") ||
                    ContainsIgnoreCase(title, "Zoom Meeting") ||
                    ContainsIgnoreCase(title, "Microsoft Teams"))
                {
                    return AppContextCategory.ChatMeeting;
                }

                if (ContainsIgnoreCase(title, "YouTube Music") ||
                    ContainsIgnoreCase(title, "Spotify") ||
                    ContainsIgnoreCase(title, "SoundCloud"))
                {
                    return AppContextCategory.MediaMusic;
                }

                return AppContextCategory.Browser;
            }

            return AppContextCategory.Unknown;
        }

        /// <summary>
        /// Attempts to extract a currently playing track title from a media player or music tab window title.
        /// For Spotify desktop, paused state shows "Spotify" / "Spotify Free" / "Spotify Premium" while
        /// active playback shows "Artist - Track Title".
        /// </summary>
        public static NowPlayingInfo TryExtractNowPlaying(string? processName, string? windowTitle)
        {
            var proc = NormalizeProcessName(processName);
            var title = (windowTitle ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(proc) || string.IsNullOrEmpty(title))
            {
                return default;
            }

            if (string.Equals(proc, "spotify", StringComparison.OrdinalIgnoreCase))
            {
                if (string.Equals(title, "Spotify", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(title, "Spotify Free", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(title, "Spotify Premium", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(title, "Advertisement", StringComparison.OrdinalIgnoreCase))
                {
                    return default;
                }

                if (title.Contains(" - ") || title.Contains(" – "))
                {
                    return new NowPlayingInfo(true, TruncateTrack(title), "Spotify");
                }
                return default;
            }

            if (string.Equals(proc, "vlc", StringComparison.OrdinalIgnoreCase))
            {
                const string suffix = " - VLC media player";
                if (title.EndsWith(suffix, StringComparison.OrdinalIgnoreCase) && title.Length > suffix.Length)
                {
                    var track = title.Substring(0, title.Length - suffix.Length).Trim();
                    if (!string.IsNullOrEmpty(track))
                    {
                        return new NowPlayingInfo(true, TruncateTrack(track), "VLC");
                    }
                }
                return default;
            }

            if (string.Equals(proc, "foobar2000", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(proc, "musicbee", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(proc, "aimp", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(proc, "tidal", StringComparison.OrdinalIgnoreCase))
            {
                if (title.Contains(" - ") || title.Contains(" – "))
                {
                    return new NowPlayingInfo(true, TruncateTrack(title), proc);
                }
                return default;
            }

            if (BrowserProcesses.Contains(proc))
            {
                var cleaned = StripBrowserSuffix(title);
                if (TryStripMusicTabSuffix(cleaned, " - YouTube Music", out var ytm))
                {
                    return new NowPlayingInfo(true, TruncateTrack(ytm), "YouTube Music");
                }
                if (TryStripMusicTabSuffix(cleaned, " | Spotify", out var spWeb) ||
                    TryStripMusicTabSuffix(cleaned, " - Spotify", out spWeb))
                {
                    if (!string.Equals(spWeb, "Spotify", StringComparison.OrdinalIgnoreCase) &&
                        !ContainsIgnoreCase(spWeb, "Web Player"))
                    {
                        return new NowPlayingInfo(true, TruncateTrack(spWeb), "Spotify Web");
                    }
                }
                if (TryStripMusicTabSuffix(cleaned, " | SoundCloud", out var sc) ||
                    TryStripMusicTabSuffix(cleaned, " - SoundCloud", out sc))
                {
                    return new NowPlayingInfo(true, TruncateTrack(sc), "SoundCloud");
                }
            }

            return default;
        }

        /// <summary>
        /// Parses a single line from .git/logs/HEAD or .git/logs/refs/remotes/* into a Commit or Push event.
        /// </summary>
        public static DesktopGitEvent ParseGitReflogLine(string? line, bool isRemoteRefLog)
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                return default;
            }

            var tabIdx = line!.IndexOf('\t');
            var msg = tabIdx >= 0 && tabIdx + 1 < line.Length
                ? line.Substring(tabIdx + 1).Trim()
                : line.Trim();

            if (string.IsNullOrEmpty(msg))
            {
                return default;
            }

            if (isRemoteRefLog &&
                (msg.StartsWith("update by push", StringComparison.OrdinalIgnoreCase) ||
                 msg.StartsWith("push", StringComparison.OrdinalIgnoreCase)))
            {
                return new DesktopGitEvent(DesktopGitEventKind.Push, "Git Push");
            }

            if (msg.StartsWith("commit:", StringComparison.OrdinalIgnoreCase) ||
                msg.StartsWith("commit (initial):", StringComparison.OrdinalIgnoreCase) ||
                msg.StartsWith("commit (amend):", StringComparison.OrdinalIgnoreCase) ||
                msg.StartsWith("commit (merge):", StringComparison.OrdinalIgnoreCase))
            {
                var colon = msg.IndexOf(':');
                var summary = colon >= 0 && colon + 1 < msg.Length
                    ? TruncateTrack(msg.Substring(colon + 1).Trim(), 36)
                    : "Git Commit";
                return new DesktopGitEvent(DesktopGitEventKind.Commit, summary);
            }

            return default;
        }

        private static string NormalizeProcessName(string? processName)
        {
            if (string.IsNullOrWhiteSpace(processName)) return string.Empty;
            var p = processName!.Trim();
            if (p.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                p = p.Substring(0, p.Length - 4);
            }
            return p;
        }

        private static string StripBrowserSuffix(string title)
        {
            string[] suffixes =
            {
                " - Google Chrome",
                " - Microsoft​ Edge",
                " - Microsoft Edge",
                " — Mozilla Firefox",
                " - Mozilla Firefox",
                " - Brave",
                " - Opera",
                " - Vivaldi",
            };

            for (var i = 0; i < suffixes.Length; i++)
            {
                if (title.EndsWith(suffixes[i], StringComparison.OrdinalIgnoreCase))
                {
                    return title.Substring(0, title.Length - suffixes[i].Length).Trim();
                }
            }
            return title;
        }

        private static bool TryStripMusicTabSuffix(string text, string suffix, out string track)
        {
            track = string.Empty;
            if (!text.EndsWith(suffix, StringComparison.OrdinalIgnoreCase) || text.Length <= suffix.Length)
            {
                return false;
            }
            track = text.Substring(0, text.Length - suffix.Length).Trim();
            return !string.IsNullOrEmpty(track);
        }

        private static bool ContainsIgnoreCase(string text, string needle)
        {
            return text.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static string TruncateTrack(string text, int maxLen = 42)
        {
            if (string.IsNullOrEmpty(text) || text.Length <= maxLen) return text;
            return text.Substring(0, maxLen - 1).TrimEnd() + "…";
        }
    }

    /// <summary>
    /// Privacy-safe rolling-window typing rhythm tracker.
    /// Stores ONLY monotonic timestamps of non-mouse input bursts (zero key codes or characters),
    /// producing a smooth 0..1 intensity and discrete flow combo level (0..3).
    /// </summary>
    public sealed class TypingRhythmTracker
    {
        private const double WindowSeconds = 10.0;
        private readonly Queue<double> _pulseTimes = new Queue<double>(64);

        public double Intensity { get; private set; }
        public int FlowLevel { get; private set; }
        public double SustainedFlowSeconds { get; private set; }

        public void RecordActivityPulse(double nowSec)
        {
            _pulseTimes.Enqueue(nowSec);
            Prune(nowSec);
            Recompute(dt: 0.0);
        }

        public void Step(double nowSec, double dt)
        {
            Prune(nowSec);
            Recompute(Math.Max(0.0, Math.Min(1.0, dt)));
        }

        public void Reset()
        {
            _pulseTimes.Clear();
            Intensity = 0.0;
            FlowLevel = 0;
            SustainedFlowSeconds = 0.0;
        }

        private void Prune(double nowSec)
        {
            var cutoff = nowSec - WindowSeconds;
            while (_pulseTimes.Count > 0 && _pulseTimes.Peek() < cutoff)
            {
                _pulseTimes.Dequeue();
            }
        }

        private void Recompute(double dt)
        {
            // At ~4 Hz polling, 24 pulses in 10s = sustained rapid typing (~1.0 intensity)
            var count = _pulseTimes.Count;
            Intensity = Math.Max(0.0, Math.Min(1.0, count / 22.0));

            FlowLevel = count >= 18 ? 3
                : count >= 12 ? 2
                : count >= 5 ? 1
                : 0;

            if (FlowLevel >= 2)
            {
                SustainedFlowSeconds += dt;
            }
            else if (dt > 0.0)
            {
                SustainedFlowSeconds = Math.Max(0.0, SustainedFlowSeconds - dt * 1.5);
            }
        }
    }
}
