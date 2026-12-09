using MyCodingPet.Services;
using Xunit;

namespace MyCodingPet.Tests
{
    public sealed class IdeOutputParserTests
    {
        [Fact]
        public void ParseOutputPaneText_DetectsTfsTfvcCheckIn()
        {
            var res = IdeOutputParser.ParseOutputPaneText(
                "Source Control - Team Foundation",
                "Checking in MyCodingPet\\MyFile.cs...\nChangeset 42819 successfully checked in.\n");

            Assert.NotNull(res);
            Assert.Equal(VcsEventKind.TfsCheckIn, res!.Kind);
            Assert.Equal("TFS", res.Source);
            Assert.Equal("Changeset #42819", res.Detail);
        }

        [Fact]
        public void ParseOutputPaneText_DetectsGitAndTfsGitCommitPushAndFailure()
        {
            var commit = IdeOutputParser.ParseOutputPaneText(
                "Source Control - Git",
                "Commit a1b2c3d4e5 created locally on branch main.");
            Assert.NotNull(commit);
            Assert.Equal(VcsEventKind.GitCommit, commit!.Kind);
            Assert.Equal("a1b2c3d", commit.Detail);

            var tfsGitPush = IdeOutputParser.ParseOutputPaneText(
                "Source Control - Git",
                "Pushing main\nTo https://dev.azure.com/org/proj/_git/repo\n   1234567..89abcdef  main -> main\nSuccessfully pushed to origin/main.");
            Assert.NotNull(tfsGitPush);
            Assert.Equal(VcsEventKind.GitPush, tfsGitPush!.Kind);
            Assert.Equal("TFS Git", tfsGitPush.Source);

            var pushFail = IdeOutputParser.ParseOutputPaneText(
                "Source Control - Git",
                "To https://github.com/user/repo.git\n ! [rejected] main -> main (non-fast-forward)\nerror: failed to push some refs");
            Assert.NotNull(pushFail);
            Assert.Equal(VcsEventKind.PushFailed, pushFail!.Kind);
        }

        [Fact]
        public void ParseGitReflogLine_DetectsCommitAndPush()
        {
            var commit = IdeOutputParser.ParseGitReflogLine(
                "HEAD",
                "00000000 a1b2c3d4 John <john@example.com> 1700000000 +0700\tcommit: feat: add v3");
            Assert.NotNull(commit);
            Assert.Equal(VcsEventKind.GitCommit, commit!.Kind);

            var push = IdeOutputParser.ParseGitReflogLine(
                "refs/remotes/origin/main",
                "11111111 22222222 John <john@example.com> 1700000001 +0700\tupdate by push");
            Assert.NotNull(push);
            Assert.Equal(VcsEventKind.GitPush, push!.Kind);
            Assert.Equal("main", push.Detail);
        }

        [Fact]
        public void ParseTestOutput_ParsesVsTestExplorerAndDotnetTest()
        {
            var vsPassed = IdeOutputParser.ParseTestOutput(
                "========== Test run finished: 18 Tests (18 Passed, 0 Failed, 0 Skipped) run in 1.2 sec ==========");
            Assert.NotNull(vsPassed);
            Assert.Equal(18, vsPassed!.Passed);
            Assert.Equal(0, vsPassed.Failed);

            var dotnetFailed = IdeOutputParser.ParseTestOutput(
                "Failed!  - Failed:     2, Passed:    16, Skipped:     1, Total:    19");
            Assert.NotNull(dotnetFailed);
            Assert.Equal(16, dotnetFailed!.Passed);
            Assert.Equal(2, dotnetFailed.Failed);
            Assert.Equal(1, dotnetFailed.Skipped);
        }

        [Fact]
        public void ClassifyException_ReturnsTailoredDetectiveHints()
        {
            Assert.Contains("NullReference", IdeOutputParser.ClassifyException("System.NullReferenceException", null));
            Assert.Contains("Timeout", IdeOutputParser.ClassifyException("System.TimeoutException", null));
            Assert.Contains("SqlException", IdeOutputParser.ClassifyException("System.Data.SqlClient.SqlException", null));
        }
    }
}
