using System;
using System.Text.RegularExpressions;

namespace MyCodingPet.Services
{
    public enum VcsEventKind
    {
        None = 0,
        GitCommit = 1,
        GitPush = 2,
        TfsCheckIn = 3,
        PushFailed = 4,
    }

    public sealed class VcsEventMatch
    {
        public VcsEventMatch(VcsEventKind kind, string source, string detail = "")
        {
            Kind = kind;
            Source = source;
            Detail = detail;
        }

        public VcsEventKind Kind { get; }
        public string Source { get; }
        public string Detail { get; }
    }

    public sealed class TestRunSummary
    {
        public TestRunSummary(int passed, int failed, int skipped)
        {
            Passed = passed;
            Failed = failed;
            Skipped = skipped;
        }

        public int Passed { get; }
        public int Failed { get; }
        public int Skipped { get; }
    }

    /// <summary>
    /// Pure, unit-testable parser for Visual Studio Output Panes (TFS/TFVC, Git/Azure DevOps, Tests),
    /// Git reflog files (.git/logs/*), and debugger exception classifications.
    /// </summary>
    public static class IdeOutputParser
    {
        private static readonly Regex TfsCheckInRegex = new Regex(
            @"Changeset\s+#?(?<id>\d+)\s+successfully\s+checked\s+in",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex TfsGenericCheckInRegex = new Regex(
            @"successfully\s+checked\s+in",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex GitCommitRegex = new Regex(
            @"Commit\s+(?<hash>[0-9a-fA-F]{6,40})\s+created",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex GitPushFailRegex = new Regex(
            @"failed\s+to\s+push|Updates\s+were\s+rejected|\[rejected\]|non-fast-forward",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex GitPushSuccessRegex = new Regex(
            @"Successfully\s+pushed|Pushing\s+.+completed|(?m)^.*->\s+\S+",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex GitPushTargetRegex = new Regex(
            @"To\s+https?://|To\s+\S+:|Successfully\s+pushed|Pushing",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex VsTestFinishRegex = new Regex(
            @"Test\s+run\s+finished:\s*\d+\s*Tests?\s*\((?<passed>\d+)\s*Passed,\s*(?<failed>\d+)\s*Failed,\s*(?<skipped>\d+)\s*Skipped\)",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex DotnetTestFinishRegex = new Regex(
            @"(?:Passed!|Failed!)\s*-\s*Failed:\s*(?<failed>\d+),\s*Passed:\s*(?<passed>\d+),\s*Skipped:\s*(?<skipped>\d+)",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        public static VcsEventMatch? ParseOutputPaneText(string? paneName, string? text)
        {
            if (string.IsNullOrWhiteSpace(paneName) || string.IsNullOrWhiteSpace(text))
            {
                return null;
            }

            var pane = paneName!;
            var body = text!;

            // 1. TFVC / TFS Source Control Output Pane
            if (pane.IndexOf("Team Foundation", StringComparison.OrdinalIgnoreCase) >= 0 ||
                pane.IndexOf("TFS", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                var m = TfsCheckInRegex.Match(body);
                if (m.Success)
                {
                    return new VcsEventMatch(VcsEventKind.TfsCheckIn, "TFS", "Changeset #" + m.Groups["id"].Value);
                }

                if (TfsGenericCheckInRegex.IsMatch(body))
                {
                    return new VcsEventMatch(VcsEventKind.TfsCheckIn, "TFS", "TFS Check-in");
                }

                return null;
            }

            // 2. Git / TFS-Git / Azure DevOps Output Pane
            if (pane.IndexOf("Git", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                if (GitPushFailRegex.IsMatch(body))
                {
                    return new VcsEventMatch(VcsEventKind.PushFailed, "Git", "Push ditolak");
                }

                if (GitPushSuccessRegex.IsMatch(body) && GitPushTargetRegex.IsMatch(body))
                {
                    var isTfsRemote = body.IndexOf("tfs", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                      body.IndexOf("visualstudio.com", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                      body.IndexOf("dev.azure.com", StringComparison.OrdinalIgnoreCase) >= 0;
                    return new VcsEventMatch(VcsEventKind.GitPush, isTfsRemote ? "TFS Git" : "Git", "Push sukses");
                }

                var commitMatch = GitCommitRegex.Match(body);
                if (commitMatch.Success)
                {
                    var hash = commitMatch.Groups["hash"].Value;
                    var shortHash = hash.Length > 7 ? hash.Substring(0, 7) : hash;
                    return new VcsEventMatch(VcsEventKind.GitCommit, "Git", shortHash);
                }
            }

            return null;
        }

        public static VcsEventMatch? ParseGitReflogLine(string? relativeLogPath, string? line)
        {
            if (string.IsNullOrWhiteSpace(relativeLogPath) || string.IsNullOrWhiteSpace(line))
            {
                return null;
            }

            var normPath = relativeLogPath!.Replace('\\', '/');
            var logLine = line!;

            if (normPath.IndexOf("refs/remotes/", StringComparison.OrdinalIgnoreCase) >= 0 &&
                logLine.IndexOf("\tupdate by push", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                var idx = normPath.LastIndexOf('/');
                var branch = idx >= 0 && idx + 1 < normPath.Length ? normPath.Substring(idx + 1) : "remote";
                return new VcsEventMatch(VcsEventKind.GitPush, "Git", branch);
            }

            if (normPath.EndsWith("HEAD", StringComparison.OrdinalIgnoreCase) &&
                normPath.IndexOf("refs/remotes/", StringComparison.OrdinalIgnoreCase) < 0 &&
                logLine.IndexOf("\tcommit", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return new VcsEventMatch(VcsEventKind.GitCommit, "Git", "Commit");
            }

            return null;
        }

        public static TestRunSummary? ParseTestOutput(string? text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return null;
            }

            var m = VsTestFinishRegex.Match(text!);
            if (!m.Success)
            {
                m = DotnetTestFinishRegex.Match(text!);
            }

            if (!m.Success)
            {
                return null;
            }

            if (int.TryParse(m.Groups["passed"].Value, out var passed) &&
                int.TryParse(m.Groups["failed"].Value, out var failed) &&
                int.TryParse(m.Groups["skipped"].Value, out var skipped))
            {
                return new TestRunSummary(passed, failed, skipped);
            }

            return null;
        }

        public static string ClassifyException(string? exceptionType, string? description)
        {
            var type = exceptionType ?? string.Empty;
            if (type.IndexOf("NullReference", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "NullReference! Cek object yang belum di-init 🔍";
            }
            if (type.IndexOf("Timeout", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "Timeout! Cek koneksi/query yang kelamaan ⏱";
            }
            if (type.IndexOf("SqlException", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "SqlException! Cek query atau parameter DB 🗄";
            }
            if (type.IndexOf("ArgumentNull", StringComparison.OrdinalIgnoreCase) >= 0 ||
                type.IndexOf("ArgumentException", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "Argument invalid! Cek input parameter 🔎";
            }
            if (type.IndexOf("InvalidOperation", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "InvalidOperation! Cek state/urutan eksekusi ⚙";
            }
            if (type.IndexOf("IOException", StringComparison.OrdinalIgnoreCase) >= 0 ||
                type.IndexOf("UnauthorizedAccess", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "I/O atau akses file ditolak! Cek path/lock 📁";
            }
            if (type.IndexOf("IndexOutOfRange", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "IndexOutOfRange! Cek panjang array/list 📏";
            }

            var shortName = type;
            var dot = type.LastIndexOf('.');
            if (dot >= 0 && dot + 1 < type.Length)
            {
                shortName = type.Substring(dot + 1);
            }

            return string.IsNullOrWhiteSpace(shortName)
                ? "Exception tertangkap! Mode detektif 🔍"
                : $"{shortName}! Cek Call Stack & Locals 🔍";
        }
    }
}
