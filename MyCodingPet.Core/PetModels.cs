using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.Serialization;

namespace MyCodingPet.Services
{
    public enum PetSpecies
    {
        Cat = 0,
        Fox = 1,
        Bot = 2,
        Claude = 3,
        ClaudeCode = 4,
        Volty = 5,
        Kuro = 6,
        Sprout = 7,
        Finny = 8,
    }

    public enum CozyTheme
    {
        Meadow = 0,
        Lagoon = 1,
        Midnight = 2,
    }

    public enum PetHat
    {
        None = 0,
        Headphones = 1,
        Ribbon = 2,
        CoolShades = 3,
        DetectiveHat = 4,
        WizardHat = 5,
        Crown = 6,
    }

    public enum EditorPetSize
    {
        Small = 0,
        Medium = 1,
        Large = 2,
    }

    public enum EvolutionStage
    {
        Baby = 0,
        Adult = 1,
        Star = 2,
        Legend = 3,
    }

    public static class PetNames
    {
        private static readonly PetSpecies[] AllSpecies = (PetSpecies[])Enum.GetValues(typeof(PetSpecies));
        private static readonly CozyTheme[] AllThemes = (CozyTheme[])Enum.GetValues(typeof(CozyTheme));
        private static readonly PetHat[] AllHats = (PetHat[])Enum.GetValues(typeof(PetHat));

        public static IReadOnlyList<PetSpecies> SpeciesList => AllSpecies;
        public static IReadOnlyList<CozyTheme> ThemeList => AllThemes;
        public static IReadOnlyList<PetHat> HatList => AllHats;

        public static string DefaultName(PetSpecies species) => species switch
        {
            PetSpecies.Cat => "Mochi",
            PetSpecies.Fox => "Kitsune",
            PetSpecies.Bot => "Byte",
            PetSpecies.Claude => "Claude",
            PetSpecies.ClaudeCode => "Clawd",
            PetSpecies.Volty => "Volty",
            PetSpecies.Kuro => "Kuro",
            PetSpecies.Sprout => "Sprout",
            PetSpecies.Finny => "Finny",
            _ => "Pet",
        };

        public static string Emoji(PetSpecies species) => species switch
        {
            PetSpecies.Cat => "🐱",
            PetSpecies.Fox => "🦊",
            PetSpecies.Bot => "🤖",
            PetSpecies.Claude => "✳",
            PetSpecies.ClaudeCode => "👾",
            PetSpecies.Volty => "⚡",
            PetSpecies.Kuro => "🐈",
            PetSpecies.Sprout => "🌱",
            PetSpecies.Finny => "🤿",
            _ => "🐾",
        };

        public static string ThemeLabel(CozyTheme theme) => theme switch
        {
            CozyTheme.Meadow => "🌾 Meadow",
            CozyTheme.Lagoon => "🌊 Lagoon",
            _ => "🌙 Midnight",
        };

        public static EvolutionStage GetEvolutionStage(int level)
        {
            if (level <= 2) return EvolutionStage.Baby;
            if (level <= 5) return EvolutionStage.Adult;
            if (level <= 9) return EvolutionStage.Star;
            return EvolutionStage.Legend;
        }

        public static string EvolutionLabel(EvolutionStage stage) => stage switch
        {
            EvolutionStage.Baby => "🥚 Baby",
            EvolutionStage.Adult => "🐾 Dewasa",
            EvolutionStage.Star => "✨ Star",
            _ => "👑 Legend",
        };

        public static string EditorSizeLabel(EditorPetSize size) => size switch
        {
            EditorPetSize.Small => "S",
            EditorPetSize.Large => "L",
            _ => "M",
        };

        public static double GetEditorLeaderSizePx(EditorPetSize size) => size switch
        {
            EditorPetSize.Small => 28.0,
            EditorPetSize.Large => 44.0,
            _ => 34.0,
        };

        public static double GetEditorCompanionSizePx(EditorPetSize size) => size switch
        {
            EditorPetSize.Small => 22.0,
            EditorPetSize.Large => 36.0,
            _ => 28.0,
        };

        public static string HatLabel(PetHat hat) => hat switch
        {
            PetHat.Headphones => "🎧 Headphones",
            PetHat.Ribbon => "🎀 Ribbon",
            PetHat.CoolShades => "😎 Shades",
            PetHat.DetectiveHat => "🕵️ Detective",
            PetHat.WizardHat => "🧙 Wizard",
            PetHat.Crown => "👑 Crown",
            _ => "Polos",
        };

        public static string HatEmoji(PetHat hat) => hat switch
        {
            PetHat.Headphones => "🎧",
            PetHat.Ribbon => "🎀",
            PetHat.CoolShades => "😎",
            PetHat.DetectiveHat => "🕵️",
            PetHat.WizardHat => "🧙",
            PetHat.Crown => "👑",
            _ => "🎩",
        };

        public static string HatUnlockHint(PetHat hat) => hat switch
        {
            PetHat.Headphones => "Lv 1",
            PetHat.Ribbon => "Lv 2",
            PetHat.CoolShades => "Lv 3",
            PetHat.DetectiveHat => "Lv 4",
            PetHat.WizardHat => "Lv 5",
            PetHat.Crown => "Lv 7 / 🔥 7d",
            _ => "Lv 1",
        };

        public static int HatPriceCoins(PetHat hat) => hat switch
        {
            PetHat.Ribbon => 40,
            PetHat.CoolShades => 70,
            PetHat.DetectiveHat => 100,
            PetHat.WizardHat => 140,
            PetHat.Crown => 220,
            _ => 0,
        };

        public static bool IsHatUnlocked(PetHat hat, PetState state)
        {
            if (state.PurchasedHats != null && state.PurchasedHats.Contains((int)hat))
            {
                return true;
            }

            return hat switch
            {
                PetHat.None => true,
                PetHat.Headphones => true,
                PetHat.Ribbon => state.Level >= 2,
                PetHat.CoolShades => state.Level >= 3,
                PetHat.DetectiveHat => state.Level >= 4,
                PetHat.WizardHat => state.Level >= 5,
                PetHat.Crown => state.Level >= 7 || state.CodingStreakDays >= 7,
                _ => false,
            };
        }

        public static PetHat? NextLockedBuyableHat(PetState state)
        {
            for (var i = 0; i < AllHats.Length; i++)
            {
                var h = AllHats[i];
                if (!IsHatUnlocked(h, state) && HatPriceCoins(h) > 0)
                {
                    return h;
                }
            }
            return null;
        }

        public static bool TryBuyHat(PetHat hat, PetState state)
        {
            if (IsHatUnlocked(hat, state))
            {
                return false;
            }

            var price = HatPriceCoins(hat);
            if (price <= 0 || state.Coins < price)
            {
                return false;
            }

            state.Coins -= price;
            state.PurchasedHats ??= new List<int>();
            if (!state.PurchasedHats.Contains((int)hat))
            {
                state.PurchasedHats.Add((int)hat);
            }
            state.SelectedHat = (int)hat;
            return true;
        }

        public static PetHat NextUnlockedHat(PetHat current, PetState state)
        {
            var total = AllHats.Length;
            if (total == 0) return PetHat.None;

            var startIndex = Array.IndexOf(AllHats, current);
            if (startIndex < 0) startIndex = 0;

            for (var step = 1; step <= total; step++)
            {
                var candidate = AllHats[(startIndex + step) % total];
                if (IsHatUnlocked(candidate, state))
                {
                    return candidate;
                }
            }
            return PetHat.None;
        }

        public static int CountUnlockedHats(PetState state)
        {
            var count = 0;
            for (var i = 0; i < AllHats.Length; i++)
            {
                var h = AllHats[i];
                if (h != PetHat.None && IsHatUnlocked(h, state))
                {
                    count++;
                }
            }
            return count;
        }

        public static PetSpecies[] DefaultCompanions(PetSpecies leader) => leader switch
        {
            PetSpecies.ClaudeCode => new[] { PetSpecies.Claude, PetSpecies.Cat, PetSpecies.Finny },
            PetSpecies.Claude => new[] { PetSpecies.ClaudeCode, PetSpecies.Fox, PetSpecies.Sprout },
            PetSpecies.Volty => new[] { PetSpecies.ClaudeCode, PetSpecies.Cat, PetSpecies.Kuro },
            PetSpecies.Kuro => new[] { PetSpecies.Cat, PetSpecies.Sprout, PetSpecies.Volty },
            PetSpecies.Sprout => new[] { PetSpecies.Cat, PetSpecies.Finny, PetSpecies.ClaudeCode },
            PetSpecies.Finny => new[] { PetSpecies.Sprout, PetSpecies.ClaudeCode, PetSpecies.Fox },
            PetSpecies.Fox => new[] { PetSpecies.Cat, PetSpecies.Sprout, PetSpecies.ClaudeCode },
            PetSpecies.Bot => new[] { PetSpecies.ClaudeCode, PetSpecies.Volty, PetSpecies.Finny },
            _ => new[] { PetSpecies.ClaudeCode, PetSpecies.Sprout, PetSpecies.Finny },
        };
    }

    public sealed class QuestClaimSummary
    {
        public int Count { get; set; }
        public int BonusCoins { get; set; }
        public int BonusXp { get; set; }
        public bool LeveledUp { get; set; }
        public List<string> Titles { get; } = new List<string>();
    }

    [DataContract]
    public sealed class PetState
    {
        public const int CurrentSchemaVersion = 5;

        public PetState()
        {
            SetDefaults(CurrentSchemaVersion);
        }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext _)
        {
            SetDefaults(schemaVersion: 0);
        }

        private void SetDefaults(int schemaVersion)
        {
            SchemaVersion = schemaVersion;
            Enabled = true;
            LowPowerMode = false;
            ReactToErrors = true;
            Name = "Mochi";
            CustomNameSet = false;
            Species = (int)PetSpecies.Cat;
            Level = 1;
            Xp = 0;
            Hunger = 85;
            Happiness = 90;
            Energy = 90;
            TotalSaves = 0;
            TotalBuildsSucceeded = 0;
            TotalBuildsFailed = 0;
            EditorOverlayEnabled = true;
            PerchOnCaretLine = true;
            PartySize = 3;
            PartyMembers = null;
            ClimbCode = true;
            Theme = (int)CozyTheme.Meadow;
            LastActiveDate = string.Empty;
            LastSavedUtc = string.Empty;
            CodingStreakDays = 0;
            SelectedHat = (int)PetHat.None;
            ConsecutiveBuildFails = 0;

            AutoGhostMode = true;
            FocusShieldEnabled = false;
            SoundEffectsEnabled = false;
            EditorSize = (int)EditorPetSize.Medium;
            Coins = 0;
            PurchasedHats = null;
            UnlockedAchievements = null;
            ConsecutiveBuildSuccesses = 0;
            TotalPomodorosCompleted = 0;
            DailyQuestDate = string.Empty;
            DailySavesProgress = 0;
            DailyBuildsProgress = 0;
            DailyPomodorosProgress = 0;
            DailySaveQuestClaimed = false;
            DailyBuildQuestClaimed = false;
            DailyFocusQuestClaimed = false;

            TotalCommits = 0;
            TotalPushes = 0;
            TotalTestsPassedRuns = 0;
            PomodoroWorkMinutes = 25;
            PomodoroBreakMinutes = 5;
            EyeBreakReminderEnabled = true;
            MuteDuringPomodoro = false;
            DecayIntervalMinutes = 1;
            SaveXpValue = 10;
            BuildXpValue = 25;
            ActiveCustomSkinId = string.Empty;
            DailyActivityMap = null;

            TotalFocusMinutes = 0;
            DailyFocusMinutes = 0;
            FocusStreakDays = 0;
            LongestFocusStreakDays = 0;
            LastFocusDate = string.Empty;
            LastFocusIntention = string.Empty;
            SoftOvertimeEnabled = true;
            AutoPauseOnLock = true;
            ShowFocusInStatusBar = true;
        }

        [DataMember] public int SchemaVersion { get; set; } = CurrentSchemaVersion;
        [DataMember] public bool Enabled { get; set; } = true;
        [DataMember] public bool LowPowerMode { get; set; } = false;
        [DataMember] public bool ReactToErrors { get; set; } = true;
        [DataMember] public string Name { get; set; } = "Mochi";
        [DataMember] public bool CustomNameSet { get; set; } = false;
        [DataMember] public int Species { get; set; } = (int)PetSpecies.Cat;
        [DataMember] public int Level { get; set; } = 1;
        [DataMember] public int Xp { get; set; } = 0;
        [DataMember] public int Hunger { get; set; } = 85;
        [DataMember] public int Happiness { get; set; } = 90;
        [DataMember] public int Energy { get; set; } = 90;
        [DataMember] public int TotalSaves { get; set; } = 0;
        [DataMember] public int TotalBuildsSucceeded { get; set; } = 0;
        [DataMember] public int TotalBuildsFailed { get; set; } = 0;
        [DataMember] public bool EditorOverlayEnabled { get; set; } = true;
        [DataMember] public bool PerchOnCaretLine { get; set; } = true;
        [DataMember] public int PartySize { get; set; } = 3;
        [DataMember] public List<int>? PartyMembers { get; set; }
        [DataMember] public bool ClimbCode { get; set; } = true;
        [DataMember] public int Theme { get; set; } = (int)CozyTheme.Meadow;
        [DataMember] public string LastActiveDate { get; set; } = string.Empty;
        [DataMember] public string LastSavedUtc { get; set; } = string.Empty;
        [DataMember] public int CodingStreakDays { get; set; } = 0;
        [DataMember] public int SelectedHat { get; set; } = (int)PetHat.None;
        [DataMember] public int ConsecutiveBuildFails { get; set; } = 0;

        [DataMember] public bool AutoGhostMode { get; set; } = true;
        [DataMember] public bool FocusShieldEnabled { get; set; } = false;
        [DataMember] public bool SoundEffectsEnabled { get; set; } = false;
        [DataMember] public int EditorSize { get; set; } = (int)EditorPetSize.Medium;
        [DataMember] public int Coins { get; set; } = 0;
        [DataMember] public List<int>? PurchasedHats { get; set; }
        [DataMember] public List<string>? UnlockedAchievements { get; set; }
        [DataMember] public int ConsecutiveBuildSuccesses { get; set; } = 0;
        [DataMember] public int TotalPomodorosCompleted { get; set; } = 0;
        [DataMember] public string DailyQuestDate { get; set; } = string.Empty;
        [DataMember] public int DailySavesProgress { get; set; } = 0;
        [DataMember] public int DailyBuildsProgress { get; set; } = 0;
        [DataMember] public int DailyPomodorosProgress { get; set; } = 0;
        [DataMember] public bool DailySaveQuestClaimed { get; set; } = false;
        [DataMember] public bool DailyBuildQuestClaimed { get; set; } = false;
        [DataMember] public bool DailyFocusQuestClaimed { get; set; } = false;

        [DataMember] public int TotalCommits { get; set; } = 0;
        [DataMember] public int TotalPushes { get; set; } = 0;
        [DataMember] public int TotalTestsPassedRuns { get; set; } = 0;
        [DataMember] public int PomodoroWorkMinutes { get; set; } = 25;
        [DataMember] public int PomodoroBreakMinutes { get; set; } = 5;
        [DataMember] public bool EyeBreakReminderEnabled { get; set; } = true;
        [DataMember] public bool MuteDuringPomodoro { get; set; } = false;
        [DataMember] public int DecayIntervalMinutes { get; set; } = 1;
        [DataMember] public int SaveXpValue { get; set; } = 10;
        [DataMember] public int BuildXpValue { get; set; } = 25;
        [DataMember] public string ActiveCustomSkinId { get; set; } = string.Empty;
        [DataMember] public Dictionary<string, int>? DailyActivityMap { get; set; }

        [DataMember] public int TotalFocusMinutes { get; set; } = 0;
        [DataMember] public int DailyFocusMinutes { get; set; } = 0;
        [DataMember] public int FocusStreakDays { get; set; } = 0;
        [DataMember] public int LongestFocusStreakDays { get; set; } = 0;
        [DataMember] public string LastFocusDate { get; set; } = string.Empty;
        [DataMember] public string LastFocusIntention { get; set; } = string.Empty;
        [DataMember] public bool SoftOvertimeEnabled { get; set; } = true;
        [DataMember] public bool AutoPauseOnLock { get; set; } = true;
        [DataMember] public bool ShowFocusInStatusBar { get; set; } = true;

        public int DailyFocusSessions => DailyPomodorosProgress;
        public int XpToNextLevel => 100 + (Level - 1) * 50;

        public void MigrateIfNeeded()
        {
            if (SchemaVersion < CurrentSchemaVersion)
            {
                SchemaVersion = CurrentSchemaVersion;
            }
            ClampStats();
        }

        public void RecordDailyActivity(DateTime localNow, int weight = 1)
        {
            if (weight <= 0) return;

            DailyActivityMap ??= new Dictionary<string, int>(StringComparer.Ordinal);
            var today = localNow.Date;
            var key = today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            DailyActivityMap[key] = (DailyActivityMap.TryGetValue(key, out var cur) ? cur : 0) + weight;

            if (DailyActivityMap.Count > 35)
            {
                var cutoff = today.AddDays(-35);
                var toRemove = new List<string>();
                foreach (var k in DailyActivityMap.Keys)
                {
                    if (!DateTime.TryParseExact(k, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt) ||
                        dt.Date < cutoff)
                    {
                        toRemove.Add(k);
                    }
                }
                for (var i = 0; i < toRemove.Count; i++)
                {
                    DailyActivityMap.Remove(toRemove[i]);
                }
            }
        }

        public string BuildHeatmapSummary(DateTime localNow, int days = 28)
        {
            var totalDays = Math.Max(7, Math.Min(35, days));
            var chars = new char[totalDays];
            var activeDays = 0;
            var weekScore = 0;

            for (var i = totalDays - 1; i >= 0; i--)
            {
                var day = localNow.Date.AddDays(-i);
                var key = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                var count = 0;
                if (DailyActivityMap != null && DailyActivityMap.TryGetValue(key, out var val))
                {
                    count = val;
                }

                if (count > 0) activeDays++;
                if (i < 7) weekScore += count;

                var idx = totalDays - 1 - i;
                chars[idx] = count <= 0 ? '░' : count < 5 ? '▒' : count < 15 ? '▓' : '█';
            }

            var blockStr = new string(chars);
            return $"{blockStr}\nAktif {activeDays}/{totalDays}h · Skor 7h: {weekScore}";
        }

        public bool AddXp(int amount)
        {
            Xp += Math.Max(0, amount);
            var leveledUp = false;
            while (Xp >= XpToNextLevel)
            {
                Xp -= XpToNextLevel;
                Level++;
                leveledUp = true;
            }
            return leveledUp;
        }

        public void EnsureDailyQuestsFresh(DateTime localNow)
        {
            var todayStr = localNow.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            if (string.Equals(DailyQuestDate, todayStr, StringComparison.Ordinal))
            {
                return;
            }

            DailyQuestDate = todayStr;
            DailySavesProgress = 0;
            DailyBuildsProgress = 0;
            DailyPomodorosProgress = 0;
            DailyFocusMinutes = 0;
            DailySaveQuestClaimed = false;
            DailyBuildQuestClaimed = false;
            DailyFocusQuestClaimed = false;
        }

        public QuestClaimSummary TryClaimCompletedQuests(DateTime localNow)
        {
            EnsureDailyQuestsFresh(localNow);
            var summary = new QuestClaimSummary();

            if (!DailySaveQuestClaimed && DailySavesProgress >= 5)
            {
                DailySaveQuestClaimed = true;
                summary.Count++;
                summary.BonusCoins += 25;
                summary.BonusXp += 15;
                summary.Titles.Add("Quest Harian: 5× Save");
            }

            if (!DailyBuildQuestClaimed && DailyBuildsProgress >= 3)
            {
                DailyBuildQuestClaimed = true;
                summary.Count++;
                summary.BonusCoins += 40;
                summary.BonusXp += 25;
                summary.Titles.Add("Quest Harian: 3× Build Hijau");
            }

            if (!DailyFocusQuestClaimed && DailyPomodorosProgress >= 1)
            {
                DailyFocusQuestClaimed = true;
                summary.Count++;
                summary.BonusCoins += 35;
                summary.BonusXp += 20;
                summary.Titles.Add("Quest Harian: 1× Pomodoro");
            }

            if (summary.Count > 0)
            {
                Coins += summary.BonusCoins;
                summary.LeveledUp = AddXp(summary.BonusXp);
            }

            return summary;
        }

        public List<PetSpecies> GetActiveParty(int maxOverride = 0)
        {
            var list = new List<PetSpecies>(4);
            var leader = (PetSpecies)Species;
            list.Add(leader);

            if (PartyMembers != null && PartyMembers.Count > 0)
            {
                foreach (var raw in PartyMembers)
                {
                    if (Enum.IsDefined(typeof(PetSpecies), raw))
                    {
                        var sp = (PetSpecies)raw;
                        if (!list.Contains(sp))
                        {
                            list.Add(sp);
                        }
                    }
                }
            }
            else
            {
                foreach (var sp in PetNames.DefaultCompanions(leader))
                {
                    if (!list.Contains(sp))
                    {
                        list.Add(sp);
                    }
                }
            }

            var cap = maxOverride > 0 ? Math.Min(4, maxOverride) : Math.Max(1, Math.Min(4, PartySize));
            while (list.Count > cap)
            {
                list.RemoveAt(list.Count - 1);
            }
            return list;
        }

        public bool TogglePartyMember(PetSpecies species)
        {
            if (!Enum.IsDefined(typeof(PetSpecies), species))
            {
                return false;
            }

            var leader = (PetSpecies)Species;
            var active = GetActiveParty();

            if (species == leader)
            {
                return false;
            }

            if (active.Contains(species))
            {
                if (active.Count <= 1) return false;
                active.Remove(species);
            }
            else
            {
                if (active.Count >= 4)
                {
                    active.RemoveAt(active.Count - 1);
                }
                active.Add(species);
            }

            var ids = new List<int>(active.Count);
            foreach (var sp in active)
            {
                ids.Add((int)sp);
            }
            PartyMembers = ids;
            PartySize = Math.Max(1, Math.Min(4, ids.Count));
            return true;
        }

        public void TouchDailyStreak(DateTime? nowOverride = null)
        {
            var today = (nowOverride ?? DateTime.Now).Date;
            var todayStr = today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            if (string.Equals(LastActiveDate, todayStr, StringComparison.Ordinal))
            {
                if (CodingStreakDays < 1) CodingStreakDays = 1;
                return;
            }

            if (DateTime.TryParseExact(
                    LastActiveDate,
                    "yyyy-MM-dd",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out var prev) &&
                (today - prev.Date).Days == 1)
            {
                CodingStreakDays = Math.Max(1, CodingStreakDays + 1);
            }
            else
            {
                CodingStreakDays = 1;
            }
            LastActiveDate = todayStr;
        }

        public void TouchFocusStreak(DateTime? nowOverride = null)
        {
            var today = (nowOverride ?? DateTime.Now).Date;
            var todayStr = today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            if (string.Equals(LastFocusDate, todayStr, StringComparison.Ordinal))
            {
                if (FocusStreakDays < 1) FocusStreakDays = 1;
                if (FocusStreakDays > LongestFocusStreakDays) LongestFocusStreakDays = FocusStreakDays;
                return;
            }

            if (DateTime.TryParseExact(
                    LastFocusDate,
                    "yyyy-MM-dd",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out var prev) &&
                (today - prev.Date).Days == 1)
            {
                FocusStreakDays = Math.Max(1, FocusStreakDays + 1);
            }
            else
            {
                FocusStreakDays = 1;
            }

            LastFocusDate = todayStr;
            if (FocusStreakDays > LongestFocusStreakDays)
            {
                LongestFocusStreakDays = FocusStreakDays;
            }
        }

        public void ApplyOfflineDecay(DateTime utcNow)
        {
            if (!Enabled || string.IsNullOrWhiteSpace(LastSavedUtc))
            {
                return;
            }

            if (!DateTime.TryParse(
                    LastSavedUtc,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.RoundtripKind,
                    out var lastUtc))
            {
                return;
            }

            var elapsed = utcNow - lastUtc;
            if (elapsed.TotalMinutes < 15.0)
            {
                return;
            }

            var ticks = (int)Math.Min(48.0, Math.Floor(elapsed.TotalMinutes / 30.0));
            if (ticks <= 0)
            {
                return;
            }

            const int hungerFloor = 20;
            const int energyFloor = 25;
            if (Hunger > hungerFloor)
            {
                Hunger = Math.Max(hungerFloor, Hunger - ticks * 2);
            }
            if (Energy > energyFloor)
            {
                Energy = Math.Max(energyFloor, Energy - ticks);
            }
        }

        public void ClampStats()
        {
            Hunger = Math.Max(0, Math.Min(100, Hunger));
            Happiness = Math.Max(0, Math.Min(100, Happiness));
            Energy = Math.Max(0, Math.Min(100, Energy));
            PartySize = Math.Max(1, Math.Min(4, PartySize));

            if (!Enum.IsDefined(typeof(CozyTheme), Theme))
            {
                Theme = (int)CozyTheme.Meadow;
            }
            if (!Enum.IsDefined(typeof(PetSpecies), Species))
            {
                Species = (int)PetSpecies.Cat;
            }
            if (!Enum.IsDefined(typeof(EditorPetSize), EditorSize))
            {
                EditorSize = (int)EditorPetSize.Medium;
            }
            if (Level < 1) Level = 1;
            if (Xp < 0) Xp = 0;
            if (Coins < 0) Coins = 0;
            if (CodingStreakDays < 0) CodingStreakDays = 0;
            if (ConsecutiveBuildFails < 0) ConsecutiveBuildFails = 0;
            if (ConsecutiveBuildSuccesses < 0) ConsecutiveBuildSuccesses = 0;
            if (TotalPomodorosCompleted < 0) TotalPomodorosCompleted = 0;
            if (DailySavesProgress < 0) DailySavesProgress = 0;
            if (DailyBuildsProgress < 0) DailyBuildsProgress = 0;
            if (DailyPomodorosProgress < 0) DailyPomodorosProgress = 0;
            if (TotalCommits < 0) TotalCommits = 0;
            if (TotalPushes < 0) TotalPushes = 0;
            if (TotalTestsPassedRuns < 0) TotalTestsPassedRuns = 0;
            if (TotalFocusMinutes < 0) TotalFocusMinutes = 0;
            if (DailyFocusMinutes < 0) DailyFocusMinutes = 0;
            if (FocusStreakDays < 0) FocusStreakDays = 0;
            if (LongestFocusStreakDays < FocusStreakDays) LongestFocusStreakDays = FocusStreakDays;

            PomodoroWorkMinutes = Math.Max(5, Math.Min(90, PomodoroWorkMinutes));
            PomodoroBreakMinutes = Math.Max(1, Math.Min(30, PomodoroBreakMinutes));
            DecayIntervalMinutes = Math.Max(1, Math.Min(15, DecayIntervalMinutes));
            SaveXpValue = Math.Max(1, Math.Min(50, SaveXpValue));
            BuildXpValue = Math.Max(5, Math.Min(100, BuildXpValue));
            ActiveCustomSkinId ??= string.Empty;
            LastFocusDate ??= string.Empty;
            LastFocusIntention = FocusSessionStateMachine.SanitizeIntention(LastFocusIntention);

            if (!Enum.IsDefined(typeof(PetHat), SelectedHat) || !PetNames.IsHatUnlocked((PetHat)SelectedHat, this))
            {
                SelectedHat = (int)PetHat.None;
            }

            LastActiveDate ??= string.Empty;
            LastSavedUtc ??= string.Empty;
            DailyQuestDate ??= string.Empty;
            if (string.IsNullOrWhiteSpace(Name))
            {
                Name = PetNames.DefaultName((PetSpecies)Species);
            }

            if (PartyMembers != null && PartyMembers.Count > 0)
            {
                var cleaned = new List<int>(4) { Species };
                foreach (var m in PartyMembers)
                {
                    if (Enum.IsDefined(typeof(PetSpecies), m) && !cleaned.Contains(m))
                    {
                        cleaned.Add(m);
                        if (cleaned.Count >= 4) break;
                    }
                }
                PartyMembers = cleaned;
            }

            if (PurchasedHats != null && PurchasedHats.Count > 0)
            {
                var cleanHats = new List<int>(PurchasedHats.Count);
                foreach (var h in PurchasedHats)
                {
                    if (Enum.IsDefined(typeof(PetHat), h) && !cleanHats.Contains(h))
                    {
                        cleanHats.Add(h);
                    }
                }
                PurchasedHats = cleanHats;
            }
        }
    }
}
