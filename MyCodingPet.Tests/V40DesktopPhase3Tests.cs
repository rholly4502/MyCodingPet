using System;
using System.Collections.Generic;
using System.IO;
using MyCodingPet.Services;
using Xunit;

namespace MyCodingPet.Tests
{
    public sealed class V40DesktopPhase3Tests : IDisposable
    {
        private readonly string _tempDir;

        public V40DesktopPhase3Tests()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "MyCodingPetV40P3_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
        }

        public void Dispose()
        {
            try { if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, recursive: true); } catch { }
        }

        [Fact]
        public void PetState_V8ToV9Migration_InitializesAwarenessDefaultsAndSanitizesWatchedRepos()
        {
            var path = Path.Combine(_tempDir, "pet-v8.json");
            File.WriteAllText(path, "{\"SchemaVersion\":8,\"Level\":5,\"Coins\":200,\"DesktopTrampolineEnabled\":true}");
            var state = new PetStateStorage(path).Load();

            Assert.Equal(PetState.CurrentSchemaVersion, state.SchemaVersion);
            Assert.True(state.DesktopMusicReactiveEnabled);
            Assert.True(state.DesktopTypingRhythmEnabled);
            Assert.True(state.DesktopAppContextEnabled);
            Assert.Equal(0, state.TotalFlowCombos);
            Assert.Equal(0, state.TotalMusicVibes);

            // ClampStats deduplicates case-insensitively, trims slashes, and caps at 8 repos
            state.DesktopWatchedGitRepos = new List<string>
            {
                @"C:\Repos\Alpha\",
                @"c:\repos\alpha",
                "   ",
                @"C:\Repos\R2",
                @"C:\Repos\R3",
                @"C:\Repos\R4",
                @"C:\Repos\R5",
                @"C:\Repos\R6",
                @"C:\Repos\R7",
                @"C:\Repos\R8",
                @"C:\Repos\R9",
            };
            state.TotalFlowCombos = -4;
            state.TotalMusicVibes = -2;
            state.ClampStats();

            Assert.Equal(0, state.TotalFlowCombos);
            Assert.Equal(0, state.TotalMusicVibes);
            Assert.Equal(8, state.DesktopWatchedGitRepos!.Count);
            Assert.Equal(@"C:\Repos\Alpha", state.DesktopWatchedGitRepos[0]);
            Assert.DoesNotContain(@"C:\Repos\R9", state.DesktopWatchedGitRepos);
        }

        [Fact]
        public void DesktopAwarenessLogic_ClassifiesAppsAndExtractsNowPlayingAccurately()
        {
            Assert.Equal(AppContextCategory.CodingIde, DesktopAwarenessLogic.ClassifyProcessAndTitle("Code.exe", "Program.cs - MyCodingPet - Visual Studio Code"));
            Assert.Equal(AppContextCategory.CodingIde, DesktopAwarenessLogic.ClassifyProcessAndTitle("rider64", "MyCodingPet"));
            Assert.Equal(AppContextCategory.ChatMeeting, DesktopAwarenessLogic.ClassifyProcessAndTitle("chrome", "Daily Standup - Google Meet - Google Chrome"));
            Assert.Equal(AppContextCategory.MediaMusic, DesktopAwarenessLogic.ClassifyProcessAndTitle("chrome", "Lofi Beats - YouTube Music - Google Chrome"));
            Assert.Equal(AppContextCategory.DesignCreative, DesktopAwarenessLogic.ClassifyProcessAndTitle("Figma", "Desktop v4 UI"));

            // Spotify playing vs paused
            var spPlay = DesktopAwarenessLogic.TryExtractNowPlaying("Spotify", "Nujabes - Feather");
            Assert.True(spPlay.IsPlaying);
            Assert.Equal("Nujabes - Feather", spPlay.TrackTitle);
            Assert.Equal("Spotify", spPlay.SourceApp);

            var spPaused = DesktopAwarenessLogic.TryExtractNowPlaying("Spotify", "Spotify Free");
            Assert.False(spPaused.IsPlaying);

            // YouTube Music browser tab
            var ytm = DesktopAwarenessLogic.TryExtractNowPlaying("msedge", "Midnight City - YouTube Music - Microsoft Edge");
            Assert.True(ytm.IsPlaying);
            Assert.Equal("Midnight City", ytm.TrackTitle);
            Assert.Equal("YouTube Music", ytm.SourceApp);

            // VLC media player
            var vlc = DesktopAwarenessLogic.TryExtractNowPlaying("vlc", "chill_mix.mp3 - VLC media player");
            Assert.True(vlc.IsPlaying);
            Assert.Equal("chill_mix.mp3", vlc.TrackTitle);
        }

        [Fact]
        public void TypingRhythmTracker_RampsUpFlowAndDecaysCleanlyWhenIdle()
        {
            var tracker = new TypingRhythmTracker();
            var t = 10.0;

            // Simulate 20 active typing pulses spaced 0.25s apart (5 seconds of brisk typing)
            for (var i = 0; i < 20; i++)
            {
                t += 0.25;
                tracker.RecordActivityPulse(t);
                tracker.Step(t, 0.25);
            }

            Assert.True(tracker.Intensity >= 0.8);
            Assert.Equal(3, tracker.FlowLevel);
            Assert.True(tracker.SustainedFlowSeconds > 1.5);

            // After 12 seconds of inactivity, window drains cleanly to 0
            tracker.Step(t + 12.0, 1.0);
            Assert.Equal(0.0, tracker.Intensity);
            Assert.Equal(0, tracker.FlowLevel);
        }

        [Fact]
        public void DesktopAwarenessLogic_ParsesGitReflogCommitsAndPushes()
        {
            var commitLine = "abc123 def456 Dev <dev@example.com> 1735000000 +0700\tcommit: feat: add wall climb";
            var evCommit = DesktopAwarenessLogic.ParseGitReflogLine(commitLine, isRemoteRefLog: false);
            Assert.Equal(DesktopGitEventKind.Commit, evCommit.Kind);
            Assert.Equal("feat: add wall climb", evCommit.Summary);

            var pushLine = "abc123 def456 Dev <dev@example.com> 1735000005 +0700\tupdate by push";
            var evPush = DesktopAwarenessLogic.ParseGitReflogLine(pushLine, isRemoteRefLog: true);
            Assert.Equal(DesktopGitEventKind.Push, evPush.Kind);

            var checkoutLine = "abc123 def456 Dev <dev@example.com> 1735000010 +0700\tcheckout: moving from main to feat";
            var evCheckout = DesktopAwarenessLogic.ParseGitReflogLine(checkoutLine, isRemoteRefLog: false);
            Assert.Equal(DesktopGitEventKind.None, evCheckout.Kind);
        }

        [Fact]
        public void PetAchievementCatalog_UnlocksPhase3Achievements()
        {
            var state = new PetState
            {
                TotalMusicVibes = 5,
                TotalFlowCombos = 5,
                TotalCommits = 6,
                TotalPushes = 4,
                Coins = 0,
            };

            var unlocked = PetAchievementCatalog.EvaluateAndUnlock(state, new DateTime(2026, 12, 24, 14, 0, 0));

            Assert.Contains(unlocked, a => a.Id == "music_lover");
            Assert.Contains(unlocked, a => a.Id == "flow_sprinter");
            Assert.Contains(unlocked, a => a.Id == "multi_ide_shipper");
        }
    }
}
