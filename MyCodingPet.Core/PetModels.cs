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
        // Legacy value 3 (Claude starburst) removed in v4.0 redesign; migrated cleanly to ClaudeCode (4)
        ClaudeCode = 4,
        Volty = 5,
        Kuro = 6,
        Sprout = 7,
        Finny = 8,
        Ghost = 9,
        Penguin = 10,
        Shiba = 11,
        Rex = 12,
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
        Beanie = 7,
        Flower = 8,
        PixelGlasses = 9,
        WinterScarf = 10,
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
            PetSpecies.ClaudeCode => "Clawd",
            PetSpecies.Volty => "Volty",
            PetSpecies.Kuro => "Kuro",
            PetSpecies.Sprout => "Sprout",
            PetSpecies.Finny => "Finny",
            PetSpecies.Ghost => "Boo",
            PetSpecies.Penguin => "Pebble",
            PetSpecies.Shiba => "Boba",
            PetSpecies.Rex => "Rexy",
            _ => "Pet",
        };

        public static string Emoji(PetSpecies species) => species switch
        {
            PetSpecies.Cat => "🐱",
            PetSpecies.Fox => "🦊",
            PetSpecies.Bot => "🤖",
            PetSpecies.ClaudeCode => "👾",
            PetSpecies.Volty => "⚡",
            PetSpecies.Kuro => "🐈",
            PetSpecies.Sprout => "🌱",
            PetSpecies.Finny => "🤿",
            PetSpecies.Ghost => "👻",
            PetSpecies.Penguin => "🐧",
            PetSpecies.Shiba => "🐶",
            PetSpecies.Rex => "🦖",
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
            PetHat.Beanie => "🧢 Beanie",
            PetHat.Flower => "🌸 Flower",
            PetHat.PixelGlasses => "🤓 Pixel Glasses",
            PetHat.WinterScarf => "🧣 Winter Scarf",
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
            PetHat.Beanie => "🧢",
            PetHat.Flower => "🌸",
            PetHat.PixelGlasses => "🤓",
            PetHat.WinterScarf => "🧣",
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
            PetHat.Beanie => "Lv 2",
            PetHat.Flower => "Lv 3",
            PetHat.PixelGlasses => "Lv 4",
            PetHat.WinterScarf => "Lv 5",
            _ => "Lv 1",
        };

        public static int HatPriceCoins(PetHat hat) => hat switch
        {
            PetHat.Ribbon => 40,
            PetHat.CoolShades => 70,
            PetHat.DetectiveHat => 100,
            PetHat.WizardHat => 140,
            PetHat.Crown => 220,
            PetHat.Beanie => 45,
            PetHat.Flower => 55,
            PetHat.PixelGlasses => 85,
            PetHat.WinterScarf => 95,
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
                PetHat.Beanie => state.Level >= 2,
                PetHat.Flower => state.Level >= 3,
                PetHat.PixelGlasses => state.Level >= 4,
                PetHat.WinterScarf => state.Level >= 5,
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

        public static int TotalUnlockableHats => Math.Max(0, AllHats.Length - 1);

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
            PetSpecies.ClaudeCode => new[] { PetSpecies.Cat, PetSpecies.Ghost, PetSpecies.Penguin, PetSpecies.Shiba, PetSpecies.Finny },
            PetSpecies.Volty => new[] { PetSpecies.ClaudeCode, PetSpecies.Cat, PetSpecies.Kuro, PetSpecies.Ghost, PetSpecies.Shiba },
            PetSpecies.Kuro => new[] { PetSpecies.Cat, PetSpecies.Ghost, PetSpecies.Sprout, PetSpecies.Volty, PetSpecies.Penguin },
            PetSpecies.Sprout => new[] { PetSpecies.Cat, PetSpecies.Finny, PetSpecies.Penguin, PetSpecies.Shiba, PetSpecies.ClaudeCode },
            PetSpecies.Finny => new[] { PetSpecies.Penguin, PetSpecies.Sprout, PetSpecies.ClaudeCode, PetSpecies.Fox, PetSpecies.Ghost },
            PetSpecies.Fox => new[] { PetSpecies.Cat, PetSpecies.Shiba, PetSpecies.Sprout, PetSpecies.ClaudeCode, PetSpecies.Ghost },
            PetSpecies.Bot => new[] { PetSpecies.ClaudeCode, PetSpecies.Volty, PetSpecies.Finny, PetSpecies.Penguin, PetSpecies.Ghost },
            PetSpecies.Ghost => new[] { PetSpecies.Kuro, PetSpecies.Cat, PetSpecies.ClaudeCode, PetSpecies.Penguin, PetSpecies.Shiba },
            PetSpecies.Penguin => new[] { PetSpecies.Finny, PetSpecies.Cat, PetSpecies.Sprout, PetSpecies.Shiba, PetSpecies.Ghost },
            PetSpecies.Shiba => new[] { PetSpecies.Cat, PetSpecies.Fox, PetSpecies.Penguin, PetSpecies.Volty, PetSpecies.Ghost },
            PetSpecies.Rex => new[] { PetSpecies.ClaudeCode, PetSpecies.Volty, PetSpecies.Cat, PetSpecies.Ghost, PetSpecies.Shiba },
            _ => new[] { PetSpecies.ClaudeCode, PetSpecies.Ghost, PetSpecies.Penguin, PetSpecies.Shiba, PetSpecies.Sprout },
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

    public enum RoomDecor
    {
        Monstera = 1,
        BookStack = 2,
        AromaCandle = 3,
        MiniAquarium = 4,
        CornerGuitar = 5,
    }

    public static class RoomDecorCatalog
    {
        public const int MaxEquipped = 3;

        public static readonly RoomDecor[] All =
        {
            RoomDecor.Monstera,
            RoomDecor.BookStack,
            RoomDecor.AromaCandle,
            RoomDecor.MiniAquarium,
            RoomDecor.CornerGuitar,
        };

        public static string Emoji(RoomDecor decor) => decor switch
        {
            RoomDecor.Monstera => "🪴",
            RoomDecor.BookStack => "📚",
            RoomDecor.AromaCandle => "🕯️",
            RoomDecor.MiniAquarium => "🐠",
            RoomDecor.CornerGuitar => "🎸",
            _ => "🪴",
        };

        public static string Label(RoomDecor decor) => decor switch
        {
            RoomDecor.Monstera => "🪴 Monstera",
            RoomDecor.BookStack => "📚 Tumpukan Buku",
            RoomDecor.AromaCandle => "🕯️ Lilin Hangat",
            RoomDecor.MiniAquarium => "🐠 Akuarium Mini",
            RoomDecor.CornerGuitar => "🎸 Gitar Sudut",
            _ => "🪴 Monstera",
        };

        public static int PriceCoins(RoomDecor decor) => decor switch
        {
            RoomDecor.Monstera => 30,
            RoomDecor.BookStack => 45,
            RoomDecor.AromaCandle => 60,
            RoomDecor.MiniAquarium => 85,
            RoomDecor.CornerGuitar => 110,
            _ => 0,
        };

        public static bool IsUnlocked(RoomDecor decor, PetState state)
        {
            return state.PurchasedDecors != null && state.PurchasedDecors.Contains((int)decor);
        }

        public static bool IsEquipped(RoomDecor decor, PetState state)
        {
            return state.EquippedDecors != null && state.EquippedDecors.Contains((int)decor);
        }

        public static int CountUnlocked(PetState state)
        {
            var count = 0;
            for (var i = 0; i < All.Length; i++)
            {
                if (IsUnlocked(All[i], state)) count++;
            }
            return count;
        }

        public static RoomDecor? NextLockedDecor(PetState state)
        {
            for (var i = 0; i < All.Length; i++)
            {
                if (!IsUnlocked(All[i], state)) return All[i];
            }
            return null;
        }

        public static bool TryBuyDecor(RoomDecor decor, PetState state)
        {
            if (IsUnlocked(decor, state)) return false;
            var price = PriceCoins(decor);
            if (price <= 0 || state.Coins < price) return false;

            state.Coins -= price;
            state.PurchasedDecors ??= new List<int>();
            state.PurchasedDecors.Add((int)decor);

            state.EquippedDecors ??= new List<int>();
            if (!state.EquippedDecors.Contains((int)decor))
            {
                if (state.EquippedDecors.Count >= MaxEquipped)
                {
                    state.EquippedDecors.RemoveAt(0);
                }
                state.EquippedDecors.Add((int)decor);
            }
            return true;
        }

        public static bool ToggleEquippedDecor(RoomDecor decor, PetState state)
        {
            if (!IsUnlocked(decor, state)) return false;
            state.EquippedDecors ??= new List<int>();
            var id = (int)decor;
            if (state.EquippedDecors.Contains(id))
            {
                state.EquippedDecors.Remove(id);
                return false;
            }

            if (state.EquippedDecors.Count >= MaxEquipped)
            {
                state.EquippedDecors.RemoveAt(0);
            }
            state.EquippedDecors.Add(id);
            return true;
        }
    }

    public enum PetGlider
    {
        Auto = 0,
        LeafParachute = 1,
        CozyUmbrella = 2,
        PartyBalloons = 3,
        MiniJetpack = 4,
        StarWings = 5,
    }

    public static class PetGliderCatalog
    {
        public static readonly PetGlider[] All = (PetGlider[])Enum.GetValues(typeof(PetGlider));

        public static string Emoji(PetGlider glider) => glider switch
        {
            PetGlider.Auto => "✨",
            PetGlider.LeafParachute => "🍃",
            PetGlider.CozyUmbrella => "☂️",
            PetGlider.PartyBalloons => "🎈",
            PetGlider.MiniJetpack => "🚀",
            PetGlider.StarWings => "🪽",
            _ => "🪂",
        };

        public static string Label(PetGlider glider) => glider switch
        {
            PetGlider.Auto => "✨ Auto (Khas Spesies)",
            PetGlider.LeafParachute => "🍃 Parasut Daun",
            PetGlider.CozyUmbrella => "☂️ Payung Cozy",
            PetGlider.PartyBalloons => "🎈 Balon Pesta",
            PetGlider.MiniJetpack => "🚀 Mini Jetpack",
            PetGlider.StarWings => "🪽 Sayap Bintang",
            _ => "✨ Auto",
        };

        public static string UnlockHint(PetGlider glider) => glider switch
        {
            PetGlider.Auto => "Gratis",
            PetGlider.LeafParachute => "Lv 1",
            PetGlider.CozyUmbrella => "Lv 2",
            PetGlider.PartyBalloons => "Lv 3",
            PetGlider.MiniJetpack => "Lv 5",
            PetGlider.StarWings => "Lv 7",
            _ => "Lv 1",
        };

        public static int PriceCoins(PetGlider glider) => glider switch
        {
            PetGlider.CozyUmbrella => 35,
            PetGlider.PartyBalloons => 55,
            PetGlider.MiniJetpack => 90,
            PetGlider.StarWings => 130,
            _ => 0,
        };

        public static bool IsUnlocked(PetGlider glider, PetState state)
        {
            if (state.PurchasedGliders != null && state.PurchasedGliders.Contains((int)glider))
            {
                return true;
            }

            return glider switch
            {
                PetGlider.Auto => true,
                PetGlider.LeafParachute => true,
                PetGlider.CozyUmbrella => state.Level >= 2,
                PetGlider.PartyBalloons => state.Level >= 3,
                PetGlider.MiniJetpack => state.Level >= 5,
                PetGlider.StarWings => state.Level >= 7,
                _ => false,
            };
        }

        public static int CountUnlocked(PetState state)
        {
            var count = 0;
            for (var i = 0; i < All.Length; i++)
            {
                var g = All[i];
                if (g != PetGlider.Auto && IsUnlocked(g, state))
                {
                    count++;
                }
            }
            return count;
        }

        public static PetGlider? NextLockedBuyableGlider(PetState state)
        {
            for (var i = 0; i < All.Length; i++)
            {
                var g = All[i];
                if (!IsUnlocked(g, state) && PriceCoins(g) > 0)
                {
                    return g;
                }
            }
            return null;
        }

        public static bool TryBuyGlider(PetGlider glider, PetState state)
        {
            if (IsUnlocked(glider, state))
            {
                return false;
            }

            var price = PriceCoins(glider);
            if (price <= 0 || state.Coins < price)
            {
                return false;
            }

            state.Coins -= price;
            state.PurchasedGliders ??= new List<int>();
            if (!state.PurchasedGliders.Contains((int)glider))
            {
                state.PurchasedGliders.Add((int)glider);
            }
            state.SelectedGlider = (int)glider;
            return true;
        }

        public static PetGlider NextUnlockedGlider(PetGlider current, PetState state)
        {
            if (All.Length == 0) return PetGlider.Auto;
            var startIndex = Array.IndexOf(All, current);
            if (startIndex < 0) startIndex = 0;

            for (var step = 1; step <= All.Length; step++)
            {
                var candidate = All[(startIndex + step) % All.Length];
                if (IsUnlocked(candidate, state))
                {
                    return candidate;
                }
            }
            return PetGlider.Auto;
        }

        public static PetGlider ResolveEffectiveGlider(PetGlider selected, PetSpecies species)
        {
            if (selected != PetGlider.Auto && Enum.IsDefined(typeof(PetGlider), selected))
            {
                return selected;
            }

            return species switch
            {
                PetSpecies.Sprout => PetGlider.LeafParachute,
                PetSpecies.Finny => PetGlider.PartyBalloons,
                PetSpecies.Bot => PetGlider.MiniJetpack,
                PetSpecies.Volty => PetGlider.MiniJetpack,
                PetSpecies.Rex => PetGlider.MiniJetpack,
                PetSpecies.ClaudeCode => PetGlider.StarWings,
                PetSpecies.Ghost => PetGlider.StarWings,
                PetSpecies.Penguin => PetGlider.PartyBalloons,
                PetSpecies.Shiba => PetGlider.LeafParachute,
                PetSpecies.Fox => PetGlider.LeafParachute,
                PetSpecies.Kuro => PetGlider.CozyUmbrella,
                _ => PetGlider.CozyUmbrella,
            };
        }
    }

    [DataContract]
    public sealed class FocusTaskItem
    {
        [DataMember] public string Id { get; set; } = string.Empty;
        [DataMember] public string Title { get; set; } = string.Empty;
        [DataMember] public bool IsCompleted { get; set; }
    }

    [DataContract]
    public sealed class FocusSessionLogEntry
    {
        [DataMember] public string CompletedAtLocal { get; set; } = string.Empty;
        [DataMember] public int Minutes { get; set; }
        [DataMember] public string Intention { get; set; } = string.Empty;
        [DataMember] public bool CompletedFull { get; set; }
    }

    [DataContract]
    public sealed class PetState
    {
        public const int CurrentSchemaVersion = 13;
        public const int MaxPartySize = 6;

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

            DesktopTargetMonitor = 0;
            DesktopAmbienceMode = 0;
            DesktopAmbienceVolume = 22;
            DesktopAlwaysOnTop = false;
            DesktopClickThrough = false;
            DesktopWindowPerchEnabled = true;
            DesktopHideInFullscreen = true;
            AutoPauseIdleMinutes = 5;
            DailyFocusGoalMinutes = 60;
            PurchasedDecors = null;
            EquippedDecors = null;
            RecentFocusSessions = null;

            DesktopWallClimbEnabled = true;
            SelectedGlider = (int)PetGlider.Auto;
            PurchasedGliders = null;
            TotalWallClimbs = 0;
            TotalGlides = 0;

            DesktopAutoMultiMonitorRoaming = true;
            DesktopTrampolineEnabled = false;
            DesktopCozyEventsEnabled = true;
            TotalSnacksCaught = 0;
            TotalTrampolineBounces = 0;
            TotalWindowParkours = 0;

            DesktopMusicReactiveEnabled = true;
            DesktopTypingRhythmEnabled = true;
            DesktopAppContextEnabled = true;
            DesktopWatchedGitRepos = null;
            TotalFlowCombos = 0;
            TotalMusicVibes = 0;

            DesktopDynamicSkyEnabled = true;
            AiEndpointUrl = "http://localhost:11434/v1/chat/completions";
            AiModelName = "llama3.2";
            AiApiKey = string.Empty;

            DesktopWeatherMode = (int)Services.DesktopWeatherMode.Off;
            DesktopWeatherCityId = "jakarta";
            DesktopAutoBatterySaver = true;

            PerPetHats = null;
            PerPetGliders = null;
            DesktopCardboardBoxEnabled = false;
            DesktopNightGlowEnabled = true;
            DesktopSystemVitalsEnabled = false;
            DesktopSecondaryAmbienceMode = 0;
            DesktopSecondaryAmbienceVolume = 16;
            TotalBubblesPopped = 0;
            PetReminders = null;

            AutoLongBreakEnabled = true;
            FocusTasks = null;
            DailyGoalReachedCount = 0;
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

        // v3.2.0: Desktop persistence, daily focus goal, session log & room decor shop
        [DataMember] public int DesktopTargetMonitor { get; set; } = 0;
        [DataMember] public int DesktopAmbienceMode { get; set; } = 0;
        [DataMember] public int DesktopAmbienceVolume { get; set; } = 22;
        [DataMember] public bool DesktopAlwaysOnTop { get; set; } = false;
        [DataMember] public bool DesktopClickThrough { get; set; } = false;
        [DataMember] public bool DesktopWindowPerchEnabled { get; set; } = true;
        [DataMember] public bool DesktopHideInFullscreen { get; set; } = true;
        [DataMember] public int AutoPauseIdleMinutes { get; set; } = 5;
        [DataMember] public int DailyFocusGoalMinutes { get; set; } = 60;
        [DataMember] public List<int>? PurchasedDecors { get; set; }
        [DataMember] public List<int>? EquippedDecors { get; set; }
        [DataMember] public List<FocusSessionLogEntry>? RecentFocusSessions { get; set; }

        // v4.0-M1: Desktop wall climbing, ceiling crawl & parachute glider shop
        [DataMember] public bool DesktopWallClimbEnabled { get; set; } = true;
        [DataMember] public int SelectedGlider { get; set; } = (int)PetGlider.Auto;
        [DataMember] public List<int>? PurchasedGliders { get; set; }
        [DataMember] public int TotalWallClimbs { get; set; } = 0;
        [DataMember] public int TotalGlides { get; set; } = 0;

        // v4.0-M1.5 & M2: Multi-monitor roaming, window parkour & desktop toybox
        [DataMember] public bool DesktopAutoMultiMonitorRoaming { get; set; } = true;
        [DataMember] public bool DesktopTrampolineEnabled { get; set; } = false;
        [DataMember] public bool DesktopCozyEventsEnabled { get; set; } = true;
        [DataMember] public int TotalSnacksCaught { get; set; } = 0;
        [DataMember] public int TotalTrampolineBounces { get; set; } = 0;
        [DataMember] public int TotalWindowParkours { get; set; } = 0;

        // v4.0-M3: PC & Developer Awareness (Music, Typing Rhythm, App Context, Standalone Git Watcher)
        [DataMember] public bool DesktopMusicReactiveEnabled { get; set; } = true;
        [DataMember] public bool DesktopTypingRhythmEnabled { get; set; } = true;
        [DataMember] public bool DesktopAppContextEnabled { get; set; } = true;
        [DataMember] public List<string>? DesktopWatchedGitRepos { get; set; }
        [DataMember] public int TotalFlowCombos { get; set; } = 0;
        [DataMember] public int TotalMusicVibes { get; set; } = 0;

        // v4.0-M4: Interactive 2.5D Room Weather & Opt-in AI Rubber Duck
        [DataMember] public bool DesktopDynamicSkyEnabled { get; set; } = true;
        [DataMember] public string AiEndpointUrl { get; set; } = "http://localhost:11434/v1/chat/completions";
        [DataMember] public string AiModelName { get; set; } = "llama3.2";
        [DataMember] public string AiApiKey { get; set; } = string.Empty;

        // v4.0-M4.5: Opt-in Desktop Weather (default Off, manual city preset) & Auto Battery Saver
        [DataMember] public int DesktopWeatherMode { get; set; } = (int)Services.DesktopWeatherMode.Off;
        [DataMember] public string DesktopWeatherCityId { get; set; } = "jakarta";
        [DataMember] public bool DesktopAutoBatterySaver { get; set; } = true;

        // v4.1: Per-pet wardrobe, cardboard box, night glow, dual ambience, system vitals, bubble pops & sticky reminders
        [DataMember] public List<string>? PerPetHats { get; set; }
        [DataMember] public List<string>? PerPetGliders { get; set; }
        [DataMember] public bool DesktopCardboardBoxEnabled { get; set; } = false;
        [DataMember] public bool DesktopNightGlowEnabled { get; set; } = true;
        [DataMember] public bool DesktopSystemVitalsEnabled { get; set; } = false;
        [DataMember] public int DesktopSecondaryAmbienceMode { get; set; } = 0;
        [DataMember] public int DesktopSecondaryAmbienceVolume { get; set; } = 16;
        [DataMember] public int TotalBubblesPopped { get; set; } = 0;
        [DataMember] public List<PetReminderEntry>? PetReminders { get; set; }

        // v4.2: Cyber-Dino Rexy, Focus Task Queue, Auto Long Break & Daily Goal Milestone
        [DataMember] public bool AutoLongBreakEnabled { get; set; } = true;
        [DataMember] public List<FocusTaskItem>? FocusTasks { get; set; }
        [DataMember] public int DailyGoalReachedCount { get; set; } = 0;

        public PetHat GetHatForSpecies(PetSpecies species)
        {
            var mapped = V41FeaturesLogic.GetMappedEnumValue(PerPetHats, (int)species);
            if (mapped.HasValue && Enum.IsDefined(typeof(PetHat), mapped.Value))
            {
                var hat = (PetHat)mapped.Value;
                if (PetNames.IsHatUnlocked(hat, this))
                {
                    return hat;
                }
            }
            return Enum.IsDefined(typeof(PetHat), SelectedHat) ? (PetHat)SelectedHat : PetHat.None;
        }

        public void SetHatForSpecies(PetSpecies species, PetHat? hat)
        {
            if (hat.HasValue && Enum.IsDefined(typeof(PetHat), hat.Value) && PetNames.IsHatUnlocked(hat.Value, this))
            {
                PerPetHats = V41FeaturesLogic.SetMappedEnumValue(PerPetHats, (int)species, (int)hat.Value);
            }
            else
            {
                PerPetHats = V41FeaturesLogic.SetMappedEnumValue(PerPetHats, (int)species, null);
            }
        }

        public PetGlider GetGliderForSpecies(PetSpecies species)
        {
            var mapped = V41FeaturesLogic.GetMappedEnumValue(PerPetGliders, (int)species);
            if (mapped.HasValue && Enum.IsDefined(typeof(PetGlider), mapped.Value))
            {
                var glider = (PetGlider)mapped.Value;
                if (PetGliderCatalog.IsUnlocked(glider, this))
                {
                    return glider;
                }
            }
            return Enum.IsDefined(typeof(PetGlider), SelectedGlider) ? (PetGlider)SelectedGlider : PetGlider.Auto;
        }

        public void SetGliderForSpecies(PetSpecies species, PetGlider? glider)
        {
            if (glider.HasValue && Enum.IsDefined(typeof(PetGlider), glider.Value) && PetGliderCatalog.IsUnlocked(glider.Value, this))
            {
                PerPetGliders = V41FeaturesLogic.SetMappedEnumValue(PerPetGliders, (int)species, (int)glider.Value);
            }
            else
            {
                PerPetGliders = V41FeaturesLogic.SetMappedEnumValue(PerPetGliders, (int)species, null);
            }
        }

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
            var list = new List<PetSpecies>(MaxPartySize);
            var leader = Enum.IsDefined(typeof(PetSpecies), Species)
                ? (PetSpecies)Species
                : (Species == 3 ? PetSpecies.ClaudeCode : PetSpecies.Cat);
            list.Add(leader);

            if (PartyMembers != null && PartyMembers.Count > 0)
            {
                foreach (var raw in PartyMembers)
                {
                    var normalized = raw == 3 ? (int)PetSpecies.ClaudeCode : raw;
                    if (Enum.IsDefined(typeof(PetSpecies), normalized))
                    {
                        var sp = (PetSpecies)normalized;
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

            var cap = maxOverride > 0
                ? Math.Min(MaxPartySize, maxOverride)
                : Math.Max(1, Math.Min(MaxPartySize, PartySize));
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
                if (active.Count >= MaxPartySize)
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
            PartySize = Math.Max(1, Math.Min(MaxPartySize, ids.Count));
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
            PartySize = Math.Max(1, Math.Min(MaxPartySize, PartySize));

            if (!Enum.IsDefined(typeof(CozyTheme), Theme))
            {
                Theme = (int)CozyTheme.Meadow;
            }
            if (Species == 3)
            {
                Species = (int)PetSpecies.ClaudeCode;
                if (!CustomNameSet && (string.IsNullOrWhiteSpace(Name) || string.Equals(Name, "Claude", StringComparison.OrdinalIgnoreCase)))
                {
                    Name = PetNames.DefaultName(PetSpecies.ClaudeCode);
                }
            }
            if (!Enum.IsDefined(typeof(PetSpecies), Species))
            {
                Species = (int)PetSpecies.Cat;
            }
            if (PartyMembers != null && PartyMembers.Count > 0)
            {
                var cleanParty = new List<int>(MaxPartySize);
                foreach (var raw in PartyMembers)
                {
                    var norm = raw == 3 ? (int)PetSpecies.ClaudeCode : raw;
                    if (Enum.IsDefined(typeof(PetSpecies), norm) && !cleanParty.Contains(norm))
                    {
                        cleanParty.Add(norm);
                        if (cleanParty.Count >= MaxPartySize) break;
                    }
                }
                PartyMembers = cleanParty;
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
                var cleaned = new List<int>(MaxPartySize) { Species };
                foreach (var raw in PartyMembers)
                {
                    var m = raw == 3 ? (int)PetSpecies.ClaudeCode : raw;
                    if (Enum.IsDefined(typeof(PetSpecies), m) && !cleaned.Contains(m))
                    {
                        cleaned.Add(m);
                        if (cleaned.Count >= MaxPartySize) break;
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

            if (DesktopTargetMonitor < 0) DesktopTargetMonitor = 0;
            DesktopAmbienceMode = Math.Max(0, Math.Min(4, DesktopAmbienceMode));
            DesktopAmbienceVolume = Math.Max(5, Math.Min(100, DesktopAmbienceVolume));
            AutoPauseIdleMinutes = Math.Max(0, Math.Min(60, AutoPauseIdleMinutes));
            DailyFocusGoalMinutes = Math.Max(15, Math.Min(480, DailyFocusGoalMinutes));

            if (PurchasedDecors != null && PurchasedDecors.Count > 0)
            {
                var cleanDecors = new List<int>(PurchasedDecors.Count);
                foreach (var d in PurchasedDecors)
                {
                    if (Enum.IsDefined(typeof(RoomDecor), d) && !cleanDecors.Contains(d))
                    {
                        cleanDecors.Add(d);
                    }
                }
                PurchasedDecors = cleanDecors;
            }

            if (EquippedDecors != null && EquippedDecors.Count > 0)
            {
                var cleanEq = new List<int>(RoomDecorCatalog.MaxEquipped);
                foreach (var d in EquippedDecors)
                {
                    if (Enum.IsDefined(typeof(RoomDecor), d) &&
                        PurchasedDecors != null && PurchasedDecors.Contains(d) &&
                        !cleanEq.Contains(d))
                    {
                        cleanEq.Add(d);
                        if (cleanEq.Count >= RoomDecorCatalog.MaxEquipped) break;
                    }
                }
                EquippedDecors = cleanEq;
            }

            if (RecentFocusSessions != null && RecentFocusSessions.Count > 10)
            {
                RecentFocusSessions = RecentFocusSessions.GetRange(0, 10);
            }

            if (TotalWallClimbs < 0) TotalWallClimbs = 0;
            if (TotalGlides < 0) TotalGlides = 0;
            if (TotalSnacksCaught < 0) TotalSnacksCaught = 0;
            if (TotalTrampolineBounces < 0) TotalTrampolineBounces = 0;
            if (TotalWindowParkours < 0) TotalWindowParkours = 0;
            if (TotalFlowCombos < 0) TotalFlowCombos = 0;
            if (TotalMusicVibes < 0) TotalMusicVibes = 0;
            AiEndpointUrl = string.IsNullOrWhiteSpace(AiEndpointUrl)
                ? "http://localhost:11434/v1/chat/completions"
                : AiEndpointUrl!.Trim();
            AiModelName = string.IsNullOrWhiteSpace(AiModelName)
                ? "llama3.2"
                : AiModelName!.Trim();
            AiApiKey = (AiApiKey ?? string.Empty).Trim();

            if (!Enum.IsDefined(typeof(DesktopWeatherMode), DesktopWeatherMode))
            {
                DesktopWeatherMode = (int)Services.DesktopWeatherMode.Off;
            }
            DesktopWeatherCityId = DesktopWeatherLogic.GetCityById(DesktopWeatherCityId).Id;

            if (DesktopWatchedGitRepos != null && DesktopWatchedGitRepos.Count > 0)
            {
                var cleanRepos = new List<string>(8);
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var raw in DesktopWatchedGitRepos)
                {
                    if (string.IsNullOrWhiteSpace(raw)) continue;
                    var trimmed = raw.Trim().TrimEnd('\\', '/');
                    if (trimmed.Length > 0 && seen.Add(trimmed))
                    {
                        cleanRepos.Add(trimmed);
                        if (cleanRepos.Count >= 8) break;
                    }
                }
                DesktopWatchedGitRepos = cleanRepos;
            }

            if (PurchasedGliders != null && PurchasedGliders.Count > 0)
            {
                var cleanGliders = new List<int>(PurchasedGliders.Count);
                foreach (var g in PurchasedGliders)
                {
                    if (Enum.IsDefined(typeof(PetGlider), g) && !cleanGliders.Contains(g))
                    {
                        cleanGliders.Add(g);
                    }
                }
                PurchasedGliders = cleanGliders;
            }

            if (!Enum.IsDefined(typeof(PetGlider), SelectedGlider) || !PetGliderCatalog.IsUnlocked((PetGlider)SelectedGlider, this))
            {
                SelectedGlider = (int)PetGlider.Auto;
            }

            DesktopSecondaryAmbienceMode = Math.Max(0, Math.Min(4, DesktopSecondaryAmbienceMode));
            DesktopSecondaryAmbienceVolume = Math.Max(5, Math.Min(100, DesktopSecondaryAmbienceVolume));
            if (TotalBubblesPopped < 0) TotalBubblesPopped = 0;

            if (PetReminders != null && PetReminders.Count > 0)
            {
                var cleanReminders = new List<PetReminderEntry>(V41FeaturesLogic.MaxReminders);
                for (var i = 0; i < PetReminders.Count; i++)
                {
                    var r = PetReminders[i];
                    if (r == null || string.IsNullOrWhiteSpace(r.DueUtcIso)) continue;
                    r.Message = V41FeaturesLogic.SanitizeReminderMessage(r.Message);
                    if (r.Message.Length == 0) continue;
                    if (string.IsNullOrWhiteSpace(r.Id)) r.Id = Guid.NewGuid().ToString("N").Substring(0, 8);
                    cleanReminders.Add(r);
                    if (cleanReminders.Count >= V41FeaturesLogic.MaxReminders) break;
                }
                PetReminders = cleanReminders;
            }

            if (DailyGoalReachedCount < 0) DailyGoalReachedCount = 0;
            if (FocusTasks != null && FocusTasks.Count > 0)
            {
                var cleanTasks = new List<FocusTaskItem>(5);
                for (var i = 0; i < FocusTasks.Count; i++)
                {
                    var t = FocusTasks[i];
                    if (t == null) continue;
                    var title = FocusSessionStateMachine.SanitizeIntention(t.Title);
                    if (string.IsNullOrEmpty(title)) continue;
                    cleanTasks.Add(new FocusTaskItem
                    {
                        Id = string.IsNullOrWhiteSpace(t.Id) ? Guid.NewGuid().ToString("N").Substring(0, 8) : t.Id,
                        Title = title,
                        IsCompleted = t.IsCompleted,
                    });
                    if (cleanTasks.Count >= 5) break;
                }
                FocusTasks = cleanTasks;
            }
        }

        public void RecordFocusSessionLog(DateTime localNow, int minutes, string? intention, bool completedFull)
        {
            if (minutes <= 0) return;
            RecentFocusSessions ??= new List<FocusSessionLogEntry>();
            RecentFocusSessions.Insert(0, new FocusSessionLogEntry
            {
                CompletedAtLocal = localNow.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
                Minutes = minutes,
                Intention = FocusSessionStateMachine.SanitizeIntention(intention),
                CompletedFull = completedFull,
            });
            if (RecentFocusSessions.Count > 10)
            {
                RecentFocusSessions.RemoveRange(10, RecentFocusSessions.Count - 10);
            }
        }

        public string BuildTodayStandupSummary(DateTime localNow)
        {
            EnsureDailyQuestsFresh(localNow);
            var dateStr = localNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var pct = DailyFocusGoalMinutes > 0
                ? Math.Min(100, (int)Math.Round(DailyFocusMinutes * 100.0 / DailyFocusGoalMinutes))
                : 0;
            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"MyCodingPet — Ringkasan {dateStr}");
            sb.AppendLine($"- Fokus: {DailyFocusMinutes}/{DailyFocusGoalMinutes}m ({pct}%) · {DailyFocusSessions} sesi · Streak fokus {FocusStreakDays}d");
            sb.AppendLine($"- Aktivitas IDE: Save {TotalSaves} · Build OK {TotalBuildsSucceeded} · Commit/TFS {TotalCommits} · Push {TotalPushes} · Test OK {TotalTestsPassedRuns}");
            sb.AppendLine($"- Coding streak: {CodingStreakDays}d · Level {Level} · Koin {Coins}");

            if (RecentFocusSessions != null && RecentFocusSessions.Count > 0)
            {
                var shown = 0;
                for (var i = 0; i < RecentFocusSessions.Count && shown < 5; i++)
                {
                    var entry = RecentFocusSessions[i];
                    if (entry == null || string.IsNullOrEmpty(entry.CompletedAtLocal) ||
                        !entry.CompletedAtLocal.StartsWith(dateStr, StringComparison.Ordinal))
                    {
                        continue;
                    }
                    if (shown == 0) sb.AppendLine("- Sesi hari ini:");
                    var timePart = entry.CompletedAtLocal.Length >= 16 ? entry.CompletedAtLocal.Substring(11, 5) : entry.CompletedAtLocal;
                    var note = string.IsNullOrWhiteSpace(entry.Intention) ? "Deep focus" : entry.Intention;
                    var tag = entry.CompletedFull ? "tuntas" : "partial";
                    sb.AppendLine($"  • {timePart} ({entry.Minutes}m, {tag}): {note}");
                    shown++;
                }
            }

            if (FocusTasks != null && FocusTasks.Count > 0)
            {
                var doneShown = 0;
                for (var i = 0; i < FocusTasks.Count; i++)
                {
                    var task = FocusTasks[i];
                    if (task == null || !task.IsCompleted || string.IsNullOrWhiteSpace(task.Title)) continue;
                    if (doneShown == 0) sb.AppendLine("- Task selesai:");
                    sb.AppendLine($"  • [x] {task.Title}");
                    doneShown++;
                }
            }
            return sb.ToString().TrimEnd();
        }
    }
}
