using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.Serialization;

namespace MyCodingPet.Services
{
    public enum PetQuirkKind
    {
        None = 0,
        BellySlide = 1,
        GhostPhase = 2,
        CatLoaf = 3,
        ShibaHappySpin = 4,
        VoltyStaticDash = 5,
        ByteOledFocus = 6,
        SproutBloom = 7,
        ClawdDebugPulse = 8,
        FinnyBubble = 9,
        FoxSneakyHop = 10,
        RexVisorOverdrive = 11,
    }

    public enum DeskPresetMode
    {
        DeepWork = 0,
        Playtime = 1,
        UltraLight = 2,
    }

    [DataContract]
    public sealed class PetReminderEntry
    {
        [DataMember] public string Id { get; set; } = string.Empty;
        [DataMember] public string DueUtcIso { get; set; } = string.Empty;
        [DataMember] public string Message { get; set; } = string.Empty;
        [DataMember] public bool Fired { get; set; }
    }

    /// <summary>
    /// Pure v4.1 domain helpers (net472;net10.0, zero NuGet):
    /// signature pet quirks, party choreography math, desk presets, sticky reminders,
    /// bubble-pop hit detection, and opt-in heavy-CPU reaction cooldowns.
    /// </summary>
    public static class V41FeaturesLogic
    {
        public const int BubblePopRewardXp = 2;
        public const int BubblePopRewardCoins = 1;
        public const int MaxReminders = 12;
        public const int MaxReminderMessageLength = 80;
        public const double HeavyCpuThresholdPercent = 85.0;
        public const double HeavyCpuCooldownSeconds = 45.0;

        public static PetQuirkKind GetSignatureQuirk(PetSpecies species, bool isNight, bool isZooming)
        {
            return species switch
            {
                PetSpecies.Penguin => PetQuirkKind.BellySlide,
                PetSpecies.Ghost => PetQuirkKind.GhostPhase,
                PetSpecies.Cat => isZooming ? PetQuirkKind.None : PetQuirkKind.CatLoaf,
                PetSpecies.Kuro => isNight ? PetQuirkKind.FoxSneakyHop : PetQuirkKind.CatLoaf,
                PetSpecies.Shiba => PetQuirkKind.ShibaHappySpin,
                PetSpecies.Volty => PetQuirkKind.VoltyStaticDash,
                PetSpecies.Bot => PetQuirkKind.ByteOledFocus,
                PetSpecies.Sprout => isNight ? PetQuirkKind.None : PetQuirkKind.SproutBloom,
                PetSpecies.ClaudeCode => PetQuirkKind.ClawdDebugPulse,
                PetSpecies.Finny => PetQuirkKind.FinnyBubble,
                PetSpecies.Fox => PetQuirkKind.FoxSneakyHop,
                PetSpecies.Rex => PetQuirkKind.RexVisorOverdrive,
                _ => PetQuirkKind.None,
            };
        }

        public static string QuirkBubbleText(PetSpecies species, bool isNight) => species switch
        {
            PetSpecies.Penguin => "Wiii~ meluncur pakai perut! 🐧🧊",
            PetSpecies.Ghost => "Booo! Kaget nggak? 👻✨",
            PetSpecies.Cat => "Mode roti kucing… hangat & nyaman 🍞🐱",
            PetSpecies.Kuro => isNight ? "Mode patroli malam aktif! 🐈‍⬛🌙" : "Meringkuk santai dulu… 🍞🐈‍⬛",
            PetSpecies.Shiba => "Spin bahagia! Ekor ngebut! 🐶🌀",
            PetSpecies.Volty => "Bzzt! Percikan listrik mini! ⚡✨",
            PetSpecies.Bot => "OLED status: fokus 100% 🤖💠",
            PetSpecies.Sprout => "Bunga kecil mekar! Segar banget 🌱🌸",
            PetSpecies.ClaudeCode => "Pulse debug siap berburu bug! 👾✨",
            PetSpecies.Finny => "Blub blub~ meniup gelembung! 🤿🫧",
            PetSpecies.Fox => "Pounce! Lompat diam-diam 🦊🍃",
            PetSpecies.Rex => "RAWR! Visor cyber-dino overdrive! 🦖⚡",
            _ => "✨",
        };

        public static bool SupportsNightGlow(PetSpecies species)
        {
            return species == PetSpecies.Ghost ||
                   species == PetSpecies.Volty ||
                   species == PetSpecies.Bot ||
                   species == PetSpecies.Rex;
        }

        public static string DeskPresetLabel(DeskPresetMode mode) => mode switch
        {
            DeskPresetMode.DeepWork => "🎯 Deep Work",
            DeskPresetMode.Playtime => "🎉 Playtime",
            _ => "🔋 Ultra-Light",
        };

        public static bool ShouldReactHeavyCpu(double cpuPercent, bool isEnabled, double nowSec, double lastReactSec)
        {
            if (!isEnabled || double.IsNaN(cpuPercent) || cpuPercent < HeavyCpuThresholdPercent)
            {
                return false;
            }
            return (nowSec - lastReactSec) >= HeavyCpuCooldownSeconds;
        }

        public static bool IsBubbleHit(double clickX, double clickY, double bubbleCenterX, double bubbleCenterY, double radius)
        {
            var r = Math.Max(8.0, radius + 6.0);
            var dx = clickX - bubbleCenterX;
            var dy = clickY - bubbleCenterY;
            return (dx * dx + dy * dy) <= (r * r);
        }

        public static double ComputeCongaTargetX(
            double leaderX,
            double leaderDir,
            int followerOrderIndex,
            double spacingPx,
            double minX,
            double maxX)
        {
            var dir = leaderDir >= 0.0 ? 1.0 : -1.0;
            var order = Math.Max(1, followerOrderIndex);
            var raw = leaderX - dir * spacingPx * order;
            return Math.Max(minX, Math.Min(maxX, raw));
        }

        public static double ComputeHuddleTargetX(
            double anchorX,
            int slotIndex,
            int totalPets,
            double spacingPx,
            double minX,
            double maxX)
        {
            if (totalPets <= 1)
            {
                return Math.Max(minX, Math.Min(maxX, anchorX));
            }
            var centeredOffset = (slotIndex - (totalPets - 1) * 0.5) * spacingPx;
            return Math.Max(minX, Math.Min(maxX, anchorX + centeredOffset));
        }

        public static bool CanStackPair(double baseCenterX, double riderCenterX, double maxDistancePx)
        {
            return Math.Abs(baseCenterX - riderCenterX) <= Math.Max(12.0, maxDistancePx);
        }

        public static string SanitizeReminderMessage(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
            var trimmed = raw!.Replace('\r', ' ').Replace('\n', ' ').Trim();
            return trimmed.Length > MaxReminderMessageLength
                ? trimmed.Substring(0, MaxReminderMessageLength).TrimEnd()
                : trimmed;
        }

        public static PetReminderEntry CreateReminder(DateTime utcNow, int delayMinutes, string message)
        {
            var safeDelay = Math.Max(1, Math.Min(24 * 60, delayMinutes));
            var safeMessage = SanitizeReminderMessage(message);
            if (safeMessage.Length == 0) safeMessage = "Waktunya cek tugas!";
            return new PetReminderEntry
            {
                Id = Guid.NewGuid().ToString("N").Substring(0, 8),
                DueUtcIso = utcNow.AddMinutes(safeDelay).ToString("o", CultureInfo.InvariantCulture),
                Message = safeMessage,
                Fired = false,
            };
        }

        public static List<PetReminderEntry> CollectDueReminders(IReadOnlyList<PetReminderEntry>? entries, DateTime utcNow)
        {
            var due = new List<PetReminderEntry>();
            if (entries == null || entries.Count == 0) return due;

            for (var i = 0; i < entries.Count; i++)
            {
                var item = entries[i];
                if (item == null || item.Fired) continue;
                if (DateTime.TryParse(
                        item.DueUtcIso,
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.RoundtripKind,
                        out var dueUtc) &&
                    dueUtc <= utcNow)
                {
                    due.Add(item);
                }
            }
            return due;
        }

        public static string FormatReminderRemaining(PetReminderEntry entry, DateTime utcNow)
        {
            if (entry == null) return string.Empty;
            if (entry.Fired) return "selesai";
            if (!DateTime.TryParse(
                    entry.DueUtcIso,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.RoundtripKind,
                    out var dueUtc))
            {
                return "?";
            }

            var diff = dueUtc - utcNow;
            if (diff.TotalSeconds <= 0) return "sekarang";
            if (diff.TotalMinutes < 1) return $"{Math.Max(1, (int)Math.Ceiling(diff.TotalSeconds))}d";
            if (diff.TotalHours < 1) return $"{(int)Math.Ceiling(diff.TotalMinutes)}m";
            return $"{(int)Math.Floor(diff.TotalHours)}j {diff.Minutes}m";
        }

        public static int? GetMappedEnumValue(List<string>? map, int speciesKey)
        {
            if (map == null || map.Count == 0) return null;
            var prefix = speciesKey.ToString(CultureInfo.InvariantCulture) + ":";
            for (var i = 0; i < map.Count; i++)
            {
                var row = map[i];
                if (row != null && row.StartsWith(prefix, StringComparison.Ordinal))
                {
                    if (int.TryParse(row.Substring(prefix.Length), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
                    {
                        return parsed;
                    }
                }
            }
            return null;
        }

        public static List<string> SetMappedEnumValue(List<string>? map, int speciesKey, int? value)
        {
            var list = map != null ? new List<string>(map) : new List<string>();
            var prefix = speciesKey.ToString(CultureInfo.InvariantCulture) + ":";
            for (var i = list.Count - 1; i >= 0; i--)
            {
                if (list[i] == null || list[i].StartsWith(prefix, StringComparison.Ordinal))
                {
                    list.RemoveAt(i);
                }
            }

            if (value.HasValue)
            {
                list.Add(prefix + value.Value.ToString(CultureInfo.InvariantCulture));
            }
            return list;
        }
    }
}
