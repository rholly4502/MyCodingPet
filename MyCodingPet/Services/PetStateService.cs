using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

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

    public static class PetNames
    {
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

        public static bool IsHatUnlocked(PetHat hat, PetState state) => hat switch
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

        public static PetHat NextUnlockedHat(PetHat current, PetState state)
        {
            var total = (int)PetHat.Crown + 1;
            for (var step = 1; step <= total; step++)
            {
                var candidate = (PetHat)(((int)current + step) % total);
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
            for (var i = 1; i <= (int)PetHat.Crown; i++)
            {
                if (IsHatUnlocked((PetHat)i, state))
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

    [DataContract]
    public sealed class PetState
    {
        public PetState()
        {
            SetDefaults();
        }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext _)
        {
            SetDefaults();
        }

        private void SetDefaults()
        {
            Enabled = true;
            LowPowerMode = false;
            ReactToErrors = true;
            Name = "Mochi";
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
            CodingStreakDays = 0;
            SelectedHat = (int)PetHat.None;
            ConsecutiveBuildFails = 0;
        }

        [DataMember] public bool Enabled { get; set; } = true;
        [DataMember] public bool LowPowerMode { get; set; } = false;
        [DataMember] public bool ReactToErrors { get; set; } = true;
        [DataMember] public string Name { get; set; } = "Mochi";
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
        [DataMember] public int CodingStreakDays { get; set; } = 0;
        [DataMember] public int SelectedHat { get; set; } = (int)PetHat.None;
        [DataMember] public int ConsecutiveBuildFails { get; set; } = 0;

        public int XpToNextLevel => 100 + (Level - 1) * 50;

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

        public List<PetSpecies> GetActiveParty(int maxOverride = 0)
        {
            var list = new List<PetSpecies>(4);
            var leader = (PetSpecies)Species;
            list.Add(leader);

            if (PartyMembers != null && PartyMembers.Count > 0)
            {
                foreach (var raw in PartyMembers)
                {
                    if (raw >= 0 && raw <= (int)PetSpecies.Finny)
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

        public void TouchDailyStreak()
        {
            var today = DateTime.Now.Date;
            var todayStr = today.ToString("yyyy-MM-dd");
            if (string.Equals(LastActiveDate, todayStr, StringComparison.Ordinal))
            {
                if (CodingStreakDays < 1) CodingStreakDays = 1;
                return;
            }

            if (DateTime.TryParse(LastActiveDate, out var prev) && (today - prev.Date).Days == 1)
            {
                CodingStreakDays = Math.Max(1, CodingStreakDays + 1);
            }
            else
            {
                CodingStreakDays = 1;
            }
            LastActiveDate = todayStr;
        }

        public void ClampStats()
        {
            Hunger = Math.Max(0, Math.Min(100, Hunger));
            Happiness = Math.Max(0, Math.Min(100, Happiness));
            Energy = Math.Max(0, Math.Min(100, Energy));
            PartySize = Math.Max(1, Math.Min(4, PartySize));
            Theme = Math.Max(0, Math.Min(2, Theme));
            if (Species < 0 || Species > (int)PetSpecies.Finny) Species = (int)PetSpecies.Cat;
            if (Level < 1) Level = 1;
            if (Xp < 0) Xp = 0;
            if (CodingStreakDays < 0) CodingStreakDays = 0;
            if (ConsecutiveBuildFails < 0) ConsecutiveBuildFails = 0;
            SelectedHat = Math.Max(0, Math.Min((int)PetHat.Crown, SelectedHat));
            if (!PetNames.IsHatUnlocked((PetHat)SelectedHat, this))
            {
                SelectedHat = (int)PetHat.None;
            }
            LastActiveDate ??= string.Empty;

            if (PartyMembers != null && PartyMembers.Count > 0)
            {
                var cleaned = new List<int>(4) { Species };
                foreach (var m in PartyMembers)
                {
                    if (m >= 0 && m <= (int)PetSpecies.Finny && !cleaned.Contains(m))
                    {
                        cleaned.Add(m);
                        if (cleaned.Count >= 4) break;
                    }
                }
                PartyMembers = cleaned;
            }
        }
    }

    public static class PetStateService
    {
        private static readonly string StateDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "MyCodingPet");

        private static readonly string StateFilePath = Path.Combine(StateDirectory, "pet-state.json");

        public static PetState Load()
        {
            try
            {
                if (!File.Exists(StateFilePath))
                {
                    return new PetState();
                }

                using (var stream = File.OpenRead(StateFilePath))
                {
                    var serializer = new DataContractJsonSerializer(typeof(PetState));
                    var state = serializer.ReadObject(stream) as PetState ?? new PetState();
                    state.ClampStats();
                    return state;
                }
            }
            catch
            {
                return new PetState();
            }
        }

        public static void Save(PetState state)
        {
            try
            {
                state.ClampStats();
                Directory.CreateDirectory(StateDirectory);
                using (var stream = File.Create(StateFilePath))
                {
                    var serializer = new DataContractJsonSerializer(typeof(PetState));
                    serializer.WriteObject(stream, state);
                }
            }
            catch
            {
                // Ignore disk I/O errors so Visual Studio UI is never disrupted.
            }
        }
    }
}
