using System;
using System.Collections.Generic;

namespace MyCodingPet.Services
{
    public sealed class PetAchievement
    {
        public PetAchievement(string id, string title, string emoji, string description, int coinReward)
        {
            Id = id;
            Title = title;
            Emoji = emoji;
            Description = description;
            CoinReward = coinReward;
        }

        public string Id { get; }
        public string Title { get; }
        public string Emoji { get; }
        public string Description { get; }
        public int CoinReward { get; }
    }

    public static class PetAchievementCatalog
    {
        private static readonly PetAchievement[] Items =
        {
            new PetAchievement("first_save", "First Commit-Free Save", "💾", "Simpan file pertama kali", 15),
            new PetAchievement("save_50", "Ctrl+S Artisan", "✍", "50 kali save produktif", 35),
            new PetAchievement("save_100", "Century Saver", "📚", "100 kali save produktif", 60),
            new PetAchievement("build_streak_5", "Green Streak", "🟢", "5× build hijau beruntun", 45),
            new PetAchievement("build_25", "Build Master", "🏗", "25× total build sukses", 75),
            new PetAchievement("streak_7", "Weekly Habit", "🔥", "7 hari coding streak", 100),
            new PetAchievement("focus_3", "Deep Focus", "🍅", "Selesaikan 3 sesi Pomodoro", 60),
            new PetAchievement("night_owl", "Night Owl", "🦉", "Ngoding antara jam 23:00–04:59", 30),
            new PetAchievement("vcs_hero", "Ship It!", "🚀", "5× commit/TFS check-in atau push", 50),
            new PetAchievement("test_champion", "Test Champion", "🧪", "5× test run lulus semua", 60),
            new PetAchievement("first_focus", "First Deep Dive", "🍅", "Selesaikan 1 sesi fokus Pomodoro", 20),
            new PetAchievement("focus_60min_day", "Hour of Flow", "⏳", "Kumpulkan 60 menit fokus dalam sehari", 50),
            new PetAchievement("focus_streak_3", "Focus Rhythm", "🔥", "3 hari focus streak berturut-turut", 45),
            new PetAchievement("focus_streak_7", "Zen Master", "🧘", "7 hari focus streak berturut-turut", 120),
            new PetAchievement("sky_climber", "Sky Climber", "🧗", "Panjat tepi monitor 5 kali", 35),
            new PetAchievement("glide_ace", "Paraglider Ace", "🪂", "Melayang turun dari puncak layar 10 kali", 60),
            new PetAchievement("snack_catcher", "Mid-Air Foodie", "🍪", "Tangkap 5 camilan jatuh di udara", 40),
            new PetAchievement("bounce_master", "Trampoline Star", "🎪", "Lompat di trampolin taskbar 5 kali", 45),
            new PetAchievement("window_parkour", "Window Ninja", "🪟", "Panjat sisi jendela aplikasi 3 kali", 50),
            new PetAchievement("music_lover", "Beat Buddy", "🎧", "Nikmati 5 sesi musik bareng pet", 40),
            new PetAchievement("flow_sprinter", "Keyboard Flow", "⌨️", "Capai ritme ketik In The Zone 5 kali", 45),
            new PetAchievement("multi_ide_shipper", "Desktop Shipper", "🚀", "Lakukan 10 commit/push (VS atau Git Watcher)", 65),
            new PetAchievement("bubble_popper", "Bubble Popper", "🫧", "Pecahkan 15 gelembung sabun di desktop", 40),
            new PetAchievement("full_squad", "Full Squad", "🎉", "Aktifkan party penuh 6 pet bersamaan", 50),
            new PetAchievement("hat_collector", "Kolektor Topi", "🎩", "Buka seluruh topi & aksesori pet", 120),
            new PetAchievement("decor_collector", "Decor Collector", "🪴", "Koleksi 3 dekorasi ruangan", 65),
            new PetAchievement("daily_goal_hit", "Daily Goal Hero", "🎯", "Capai target fokus harian", 55),
        };

        public static IReadOnlyList<PetAchievement> All => Items;

        public static List<PetAchievement> EvaluateAndUnlock(PetState state, DateTime localNow)
        {
            state.UnlockedAchievements ??= new List<string>();
            var unlockedNow = new List<PetAchievement>();

            for (var i = 0; i < Items.Length; i++)
            {
                var item = Items[i];
                if (state.UnlockedAchievements.Contains(item.Id))
                {
                    continue;
                }

                if (IsSatisfied(item.Id, state, localNow))
                {
                    state.UnlockedAchievements.Add(item.Id);
                    state.Coins += item.CoinReward;
                    unlockedNow.Add(item);
                }
            }

            return unlockedNow;
        }

        private static bool IsSatisfied(string id, PetState s, DateTime localNow) => id switch
        {
            "first_save" => s.TotalSaves >= 1,
            "save_50" => s.TotalSaves >= 50,
            "save_100" => s.TotalSaves >= 100,
            "build_streak_5" => s.ConsecutiveBuildSuccesses >= 5,
            "build_25" => s.TotalBuildsSucceeded >= 25,
            "streak_7" => s.CodingStreakDays >= 7,
            "focus_3" => s.TotalPomodorosCompleted >= 3,
            "night_owl" => s.TotalSaves >= 1 && (localNow.Hour >= 23 || localNow.Hour < 5),
            "vcs_hero" => (s.TotalCommits + s.TotalPushes) >= 5,
            "test_champion" => s.TotalTestsPassedRuns >= 5,
            "first_focus" => s.TotalPomodorosCompleted >= 1,
            "focus_60min_day" => s.DailyFocusMinutes >= 60,
            "focus_streak_3" => s.FocusStreakDays >= 3,
            "focus_streak_7" => s.FocusStreakDays >= 7,
            "sky_climber" => s.TotalWallClimbs >= 5,
            "glide_ace" => s.TotalGlides >= 10,
            "snack_catcher" => s.TotalSnacksCaught >= 5,
            "bounce_master" => s.TotalTrampolineBounces >= 5,
            "window_parkour" => s.TotalWindowParkours >= 3,
            "music_lover" => s.TotalMusicVibes >= 5,
            "flow_sprinter" => s.TotalFlowCombos >= 5,
            "multi_ide_shipper" => (s.TotalCommits + s.TotalPushes) >= 10,
            "bubble_popper" => s.TotalBubblesPopped >= 15,
            "full_squad" => s.GetActiveParty().Count >= PetState.MaxPartySize,
            "hat_collector" => PetNames.CountUnlockedHats(s) >= PetNames.TotalUnlockableHats,
            "decor_collector" => RoomDecorCatalog.CountUnlocked(s) >= 3,
            "daily_goal_hit" => s.DailyGoalReachedCount >= 1,
            _ => false,
        };
    }
}
