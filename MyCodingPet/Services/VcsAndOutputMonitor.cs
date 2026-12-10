using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using EnvDTE;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Threading;

namespace MyCodingPet.Services
{
    /// <summary>
    /// Monitors Visual Studio Output Panes (TFS/TFVC, Git/Azure DevOps, Tests) and .git/logs reflogs
    /// so commits, TFS check-ins, pushes, and test runs trigger live pet reactions and rewards.
    /// </summary>
    internal sealed class VcsAndOutputMonitor : IDisposable
    {
        private readonly Dictionary<string, int> _paneOffsets = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string> _lastReflogLines = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly JoinableTaskFactory _joinableTaskFactory;
        private readonly CancellationToken _disposalToken;
        private FileSystemWatcher? _gitLogsWatcher;
        private string _watchedGitLogsDir = string.Empty;
        private bool _disposed;

        public VcsAndOutputMonitor(JoinableTaskFactory joinableTaskFactory, CancellationToken disposalToken)
        {
            _joinableTaskFactory = joinableTaskFactory ?? throw new ArgumentNullException(nameof(joinableTaskFactory));
            _disposalToken = disposalToken;
        }

        public void AttachToSolution(string? solutionFullName)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            if (_disposed || string.IsNullOrWhiteSpace(solutionFullName))
            {
                DetachGitWatcher();
                return;
            }

            var gitLogsDir = FindGitLogsDirectory(Path.GetDirectoryName(solutionFullName));
            if (string.IsNullOrEmpty(gitLogsDir))
            {
                DetachGitWatcher();
                return;
            }

            if (string.Equals(_watchedGitLogsDir, gitLogsDir, StringComparison.OrdinalIgnoreCase) && _gitLogsWatcher != null)
            {
                return;
            }

            DetachGitWatcher();
            try
            {
                _watchedGitLogsDir = gitLogsDir!;
                _gitLogsWatcher = new FileSystemWatcher(gitLogsDir!)
                {
                    IncludeSubdirectories = true,
                    NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.FileName,
                    EnableRaisingEvents = true,
                };
                _gitLogsWatcher.Changed += OnGitLogChanged;
                _gitLogsWatcher.Created += OnGitLogChanged;
            }
            catch
            {
                DetachGitWatcher();
            }
        }

        public void DetachGitWatcher()
        {
            _watchedGitLogsDir = string.Empty;
            if (_gitLogsWatcher != null)
            {
                _gitLogsWatcher.EnableRaisingEvents = false;
                _gitLogsWatcher.Changed -= OnGitLogChanged;
                _gitLogsWatcher.Created -= OnGitLogChanged;
                _gitLogsWatcher.Dispose();
                _gitLogsWatcher = null;
            }
            _lastReflogLines.Clear();
        }

        public void OnOutputPaneUpdated(OutputWindowPane? pane)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            if (_disposed || pane == null || !PetStore.State.Enabled)
            {
                return;
            }

            string paneName;
            try
            {
                paneName = pane.Name ?? string.Empty;
            }
            catch
            {
                return;
            }

            var isRelevantPane =
                paneName.IndexOf("Team Foundation", StringComparison.OrdinalIgnoreCase) >= 0 ||
                paneName.IndexOf("TFS", StringComparison.OrdinalIgnoreCase) >= 0 ||
                paneName.IndexOf("Git", StringComparison.OrdinalIgnoreCase) >= 0 ||
                paneName.IndexOf("Tests", StringComparison.OrdinalIgnoreCase) >= 0;

            if (!isRelevantPane)
            {
                return;
            }

            string tail;
            try
            {
                var doc = pane.TextDocument;
                if (doc == null) return;

                var endPt = doc.EndPoint;
                var totalLen = endPt.AbsoluteCharOffset;
                var prevOffset = _paneOffsets.TryGetValue(paneName, out var oldOff) ? oldOff : 0;
                if (totalLen < prevOffset) prevOffset = 0;
                if (totalLen == prevOffset) return;

                var startOffset = Math.Max(1, Math.Max(prevOffset, totalLen - 2048));
                var editPt = doc.CreateEditPoint();
                editPt.MoveToAbsoluteOffset(startOffset);
                tail = editPt.GetText(endPt);
                _paneOffsets[paneName] = totalLen;
            }
            catch
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(tail))
            {
                return;
            }

            if (paneName.IndexOf("Tests", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                var testSummary = IdeOutputParser.ParseTestOutput(tail);
                if (testSummary != null)
                {
                    var leveled = PetStore.ApplyTestRunResult(testSummary.Passed, testSummary.Failed);
                    if (testSummary.Failed > 0)
                    {
                        PetEventHub.Publish(
                            IdeActivityKind.TestRunFailed,
                            $"{testSummary.Failed} failed",
                            countA: testSummary.Passed,
                            countB: testSummary.Failed);
                    }
                    else if (testSummary.Passed > 0)
                    {
                        PetEventHub.Publish(
                            IdeActivityKind.TestRunPassed,
                            $"{testSummary.Passed} passed",
                            leveledUp: leveled,
                            countA: testSummary.Passed,
                            countB: testSummary.Failed);
                    }
                }
                return;
            }

            var vcs = IdeOutputParser.ParseOutputPaneText(paneName, tail);
            if (vcs != null)
            {
                DispatchVcsMatch(vcs);
            }
        }

        private void OnGitLogChanged(object sender, FileSystemEventArgs e)
        {
            if (_disposed || !PetStore.State.Enabled || string.IsNullOrEmpty(_watchedGitLogsDir))
            {
                return;
            }

            var fullPath = e.FullPath;
            if (string.IsNullOrWhiteSpace(fullPath) || Directory.Exists(fullPath))
            {
                return;
            }

            var lastLine = ReadLastNonEmptyLine(fullPath);
            if (string.IsNullOrWhiteSpace(lastLine))
            {
                return;
            }

            lock (_lastReflogLines)
            {
                if (_lastReflogLines.TryGetValue(fullPath, out var prev) &&
                    string.Equals(prev, lastLine, StringComparison.Ordinal))
                {
                    return;
                }
                _lastReflogLines[fullPath] = lastLine!;
            }

            var relPath = fullPath.StartsWith(_watchedGitLogsDir, StringComparison.OrdinalIgnoreCase)
                ? fullPath.Substring(_watchedGitLogsDir.Length).TrimStart('\\', '/')
                : fullPath;

            var match = IdeOutputParser.ParseGitReflogLine(relPath, lastLine);
            if (match == null)
            {
                return;
            }

            _joinableTaskFactory.RunAsync(async () =>
            {
                await _joinableTaskFactory.SwitchToMainThreadAsync(_disposalToken);
                if (!_disposed && !_disposalToken.IsCancellationRequested && PetStore.State.Enabled)
                {
                    DispatchVcsMatch(match);
                }
            }).Task.FileAndForget("MyCodingPet/VcsReflogDispatch");
        }

        private static void DispatchVcsMatch(VcsEventMatch match)
        {
            if (!PetStore.TryApplyVcsActivity(match.Kind, out var leveledUp))
            {
                return;
            }

            switch (match.Kind)
            {
                case VcsEventKind.TfsCheckIn:
                case VcsEventKind.GitCommit:
                    PetEventHub.Publish(
                        IdeActivityKind.VcsCommitted,
                        match.Detail,
                        leveledUp: leveledUp,
                        secondaryDetail: match.Source);
                    break;

                case VcsEventKind.GitPush:
                    PetEventHub.Publish(
                        IdeActivityKind.VcsPushed,
                        match.Detail,
                        leveledUp: leveledUp,
                        secondaryDetail: match.Source);
                    break;

                case VcsEventKind.PushFailed:
                    PetEventHub.Publish(
                        IdeActivityKind.VcsPushFailed,
                        match.Detail,
                        secondaryDetail: match.Source);
                    break;
            }
        }

        private static string? FindGitLogsDirectory(string? startDir)
        {
            var dir = startDir;
            for (var depth = 0; depth < 8 && !string.IsNullOrEmpty(dir); depth++)
            {
                var candidate = Path.Combine(dir!, ".git", "logs");
                if (Directory.Exists(candidate))
                {
                    return candidate;
                }
                dir = Path.GetDirectoryName(dir);
            }
            return null;
        }

        private static string? ReadLastNonEmptyLine(string path)
        {
            try
            {
                using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using var sr = new StreamReader(fs);
                string? last = null;
                string? line;
                while ((line = sr.ReadLine()) != null)
                {
                    if (!string.IsNullOrWhiteSpace(line))
                    {
                        last = line;
                    }
                }
                return last;
            }
            catch
            {
                return null;
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            DetachGitWatcher();
            _paneOffsets.Clear();
        }
    }
}
