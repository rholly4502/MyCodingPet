using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Threading;
using MyCodingPet.Services;

namespace MyCodingPet.Desktop.Services
{
    internal sealed class DesktopGitActivityEventArgs : EventArgs
    {
        public DesktopGitActivityEventArgs(
            DesktopGitEventKind kind,
            string repoName,
            string summary,
            bool leveledUp,
            bool rewarded)
        {
            Kind = kind;
            RepoName = repoName;
            Summary = summary;
            LeveledUp = leveledUp;
            Rewarded = rewarded;
        }

        public DesktopGitEventKind Kind { get; }
        public string RepoName { get; }
        public string Summary { get; }
        public bool LeveledUp { get; }
        public bool Rewarded { get; }
    }

    /// <summary>
    /// Standalone Multi-IDE Git Watcher for MyCodingPet Desktop.
    /// Monitors .git/logs/HEAD and .git/logs/refs/remotes/* across user-selected folders
    /// so commits and pushes from VS Code, Cursor, Rider, Neovim, or terminal trigger live pet celebrations.
    /// </summary>
    internal static class DesktopGitWatcherService
    {
        private sealed class WatchedRepoEntry : IDisposable
        {
            public string RepoPath { get; }
            public string RepoName { get; }
            public string LogsDir { get; }
            public FileSystemWatcher Watcher { get; }

            public WatchedRepoEntry(string repoPath, string repoName, string logsDir, FileSystemWatcher watcher)
            {
                RepoPath = repoPath;
                RepoName = repoName;
                LogsDir = logsDir;
                Watcher = watcher;
            }

            public void Dispose()
            {
                try
                {
                    Watcher.EnableRaisingEvents = false;
                    Watcher.Dispose();
                }
                catch
                {
                    // Ignore watcher cleanup issues
                }
            }
        }

        private static readonly Dictionary<string, WatchedRepoEntry> Watchers = new Dictionary<string, WatchedRepoEntry>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, string> LastSeenLines = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> PendingChangedFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly object PendingLock = new object();

        private static Dispatcher? _dispatcher;
        private static DispatcherTimer? _debounceTimer;
        private static bool _initialized;

        public static event EventHandler<DesktopGitActivityEventArgs>? GitActivityDetected;

        public static int ActiveWatcherCount => Watchers.Count;

        public static void Initialize()
        {
            if (_initialized) return;
            _initialized = true;
            _dispatcher = Dispatcher.CurrentDispatcher;

            _debounceTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
            _debounceTimer.Tick += OnDebounceTick;

            DesktopPetStore.Changed += OnStoreChanged;
            SyncWatchers();
        }

        public static void Shutdown()
        {
            if (!_initialized) return;
            _initialized = false;

            DesktopPetStore.Changed -= OnStoreChanged;

            if (_debounceTimer != null)
            {
                _debounceTimer.Stop();
                _debounceTimer.Tick -= OnDebounceTick;
                _debounceTimer = null;
            }

            foreach (var entry in Watchers.Values)
            {
                entry.Dispose();
            }
            Watchers.Clear();
            LastSeenLines.Clear();
            lock (PendingLock)
            {
                PendingChangedFiles.Clear();
            }
            _dispatcher = null;
        }

        public static bool TryResolveGitLogsDir(string? folderPath, out string logsDir, out string repoName)
        {
            logsDir = string.Empty;
            repoName = string.Empty;
            if (string.IsNullOrWhiteSpace(folderPath)) return false;

            try
            {
                var dir = new DirectoryInfo(folderPath);
                for (var depth = 0; depth < 4 && dir != null && dir.Exists; depth++)
                {
                    var dotGitDir = Path.Combine(dir.FullName, ".git");
                    if (Directory.Exists(dotGitDir))
                    {
                        var candidate = Path.Combine(dotGitDir, "logs");
                        if (Directory.Exists(candidate))
                        {
                            logsDir = candidate;
                            repoName = dir.Name;
                            return true;
                        }
                    }
                    else if (File.Exists(dotGitDir))
                    {
                        // Handle git worktree .git file ("gitdir: ...")
                        var content = File.ReadAllText(dotGitDir).Trim();
                        if (content.StartsWith("gitdir:", StringComparison.OrdinalIgnoreCase))
                        {
                            var rawGitDir = content.Substring(7).Trim();
                            var resolvedGitDir = Path.IsPathRooted(rawGitDir)
                                ? rawGitDir
                                : Path.GetFullPath(Path.Combine(dir.FullName, rawGitDir));
                            var candidate = Path.Combine(resolvedGitDir, "logs");
                            if (Directory.Exists(candidate))
                            {
                                logsDir = candidate;
                                repoName = dir.Name;
                                return true;
                            }
                        }
                    }
                    dir = dir.Parent;
                }
            }
            catch
            {
                // Ignore inaccessible paths
            }

            return false;
        }

        private static void OnStoreChanged(object? sender, EventArgs e)
        {
            SyncWatchers();
        }

        public static void SyncWatchers()
        {
            if (!_initialized) return;

            var desired = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var repos = DesktopPetStore.State.DesktopWatchedGitRepos;
            if (DesktopPetStore.State.Enabled && repos != null)
            {
                for (var i = 0; i < repos.Count; i++)
                {
                    if (!string.IsNullOrWhiteSpace(repos[i]))
                    {
                        desired.Add(repos[i]);
                    }
                }
            }

            // Remove watchers no longer configured
            var toRemove = new List<string>();
            foreach (var key in Watchers.Keys)
            {
                if (!desired.Contains(key))
                {
                    toRemove.Add(key);
                }
            }
            for (var i = 0; i < toRemove.Count; i++)
            {
                Watchers[toRemove[i]].Dispose();
                Watchers.Remove(toRemove[i]);
            }

            // Attach new watchers
            foreach (var repoPath in desired)
            {
                if (Watchers.ContainsKey(repoPath)) continue;
                if (!TryResolveGitLogsDir(repoPath, out var logsDir, out var repoName)) continue;

                try
                {
                    SeedExistingReflogs(logsDir);

                    var fsw = new FileSystemWatcher(logsDir)
                    {
                        IncludeSubdirectories = true,
                        NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.FileName,
                        EnableRaisingEvents = true,
                    };
                    fsw.Changed += OnReflogChanged;
                    fsw.Created += OnReflogChanged;
                    Watchers[repoPath] = new WatchedRepoEntry(repoPath, repoName, logsDir, fsw);
                }
                catch
                {
                    // Ignore invalid or restricted directories
                }
            }
        }

        private static void SeedExistingReflogs(string logsDir)
        {
            try
            {
                var headLog = Path.Combine(logsDir, "HEAD");
                if (File.Exists(headLog))
                {
                    LastSeenLines[headLog] = ReadLastNonEmptyLine(headLog);
                }

                var remotesDir = Path.Combine(logsDir, "refs", "remotes");
                if (Directory.Exists(remotesDir))
                {
                    foreach (var file in Directory.EnumerateFiles(remotesDir, "*", SearchOption.AllDirectories))
                    {
                        LastSeenLines[file] = ReadLastNonEmptyLine(file);
                    }
                }
            }
            catch
            {
                // Ignore transient IO issues
            }
        }

        private static void OnReflogChanged(object sender, FileSystemEventArgs e)
        {
            if (!_initialized || string.IsNullOrWhiteSpace(e.FullPath)) return;

            var lower = e.FullPath.ToLowerInvariant();
            var isHead = lower.EndsWith(Path.DirectorySeparatorChar + "head") ||
                         lower.EndsWith("/head");
            var isRemote = lower.Contains($"{Path.DirectorySeparatorChar}refs{Path.DirectorySeparatorChar}remotes{Path.DirectorySeparatorChar}") ||
                           lower.Contains("/refs/remotes/");
            if (!isHead && !isRemote)
            {
                return;
            }

            lock (PendingLock)
            {
                PendingChangedFiles.Add(e.FullPath);
            }

            _dispatcher?.BeginInvoke(new Action(() =>
            {
                if (!_initialized || _debounceTimer == null) return;
                _debounceTimer.Stop();
                _debounceTimer.Start();
            }));
        }

        private static void OnDebounceTick(object? sender, EventArgs e)
        {
            _debounceTimer?.Stop();
            if (!_initialized) return;

            List<string> batch;
            lock (PendingLock)
            {
                if (PendingChangedFiles.Count == 0) return;
                batch = new List<string>(PendingChangedFiles);
                PendingChangedFiles.Clear();
            }

            var dispatcher = _dispatcher;
            _ = System.Threading.Tasks.Task.Run(() =>
            {
                for (var i = 0; i < batch.Count; i++)
                {
                    var filePath = batch[i];
                    var lastLine = ReadLastNonEmptyLine(filePath);
                    if (string.IsNullOrWhiteSpace(lastLine)) continue;

                    lock (PendingLock)
                    {
                        if (LastSeenLines.TryGetValue(filePath, out var prev) &&
                            string.Equals(prev, lastLine, StringComparison.Ordinal))
                        {
                            continue;
                        }
                        LastSeenLines[filePath] = lastLine;
                    }

                    var lower = filePath.ToLowerInvariant();
                    var isRemote = lower.Contains($"{Path.DirectorySeparatorChar}refs{Path.DirectorySeparatorChar}remotes{Path.DirectorySeparatorChar}") ||
                                   lower.Contains("/refs/remotes/");

                    var parsed = DesktopAwarenessLogic.ParseGitReflogLine(lastLine, isRemote);
                    if (parsed.Kind == DesktopGitEventKind.None)
                    {
                        continue;
                    }

                    var repoName = ResolveRepoNameForLogFile(filePath);
                    var isPush = parsed.Kind == DesktopGitEventKind.Push;
                    dispatcher?.BeginInvoke(new Action(() =>
                    {
                        if (!_initialized) return;
                        var leveled = DesktopPetStore.RecordDesktopGitEvent(isPush, out var rewarded);
                        GitActivityDetected?.Invoke(null, new DesktopGitActivityEventArgs(
                            parsed.Kind,
                            repoName,
                            parsed.Summary,
                            leveled,
                            rewarded));
                    }));
                }
            });
        }

        private static string ResolveRepoNameForLogFile(string filePath)
        {
            foreach (var entry in Watchers.Values)
            {
                if (filePath.StartsWith(entry.LogsDir, StringComparison.OrdinalIgnoreCase))
                {
                    return entry.RepoName;
                }
            }
            return "Git";
        }

        private static string ReadLastNonEmptyLine(string path)
        {
            try
            {
                if (!File.Exists(path)) return string.Empty;
                using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                if (fs.Length == 0) return string.Empty;

                // Read only up to the last 4 KB so huge reflogs stay instant
                var readLen = (int)Math.Min(4096, fs.Length);
                fs.Seek(-readLen, SeekOrigin.End);
                using var sr = new StreamReader(fs);
                var tail = sr.ReadToEnd();
                var lines = tail.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                return lines.Length > 0 ? lines[lines.Length - 1].Trim() : string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }
    }
}
