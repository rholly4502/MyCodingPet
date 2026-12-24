using System;

namespace MyCodingPet.Services
{
    public enum TimeOfDaySlot
    {
        Dawn = 0,
        Day = 1,
        Sunset = 2,
        Night = 3,
    }

    public readonly struct ReleaseUpdateInfo
    {
        public ReleaseUpdateInfo(string tagName, string htmlUrl, string title, bool isNewer)
        {
            TagName = tagName ?? string.Empty;
            HtmlUrl = htmlUrl ?? string.Empty;
            Title = title ?? string.Empty;
            IsNewer = isNewer;
        }

        public string TagName { get; }
        public string HtmlUrl { get; }
        public string Title { get; }
        public bool IsNewer { get; }
    }

    /// <summary>
    /// Pure helpers for Interactive 2.5D Room decor interactions, real-time sky time-of-day slots,
    /// and SemVer GitHub Releases update version comparison.
    /// </summary>
    public static class RoomWeatherAndUpdateLogic
    {
        public static TimeOfDaySlot GetTimeOfDaySlot(int localHour)
        {
            if (localHour >= 5 && localHour < 8) return TimeOfDaySlot.Dawn;
            if (localHour >= 8 && localHour < 17) return TimeOfDaySlot.Day;
            if (localHour >= 17 && localHour < 20) return TimeOfDaySlot.Sunset;
            return TimeOfDaySlot.Night;
        }

        public static string TimeOfDayLabel(TimeOfDaySlot slot) => slot switch
        {
            TimeOfDaySlot.Dawn => "🌅 Subuh",
            TimeOfDaySlot.Day => "☀️ Siang",
            TimeOfDaySlot.Sunset => "🌇 Senja",
            _ => "🌙 Malam",
        };

        /// <summary>
        /// Returns a target X anchor ratio (0..1) on the 2.5D stage and cozy reaction message
        /// when the pet visits an equipped RoomDecor prop.
        /// </summary>
        public static void GetDecorInteraction(
            RoomDecor decor,
            out double stageXRatio,
            out string speech)
        {
            switch (decor)
            {
                case RoomDecor.Monstera:
                    stageXRatio = 0.14;
                    speech = "🪴 Daun Monstera ini makin segar! Hijau bikin adem mata~";
                    break;
                case RoomDecor.BookStack:
                    stageXRatio = 0.24;
                    speech = "📚 Baca catatan sebentar... banyak ilmu baru hari ini!";
                    break;
                case RoomDecor.AromaCandle:
                    stageXRatio = 0.34;
                    speech = "🕯️ Lilin hangatnya wangi & menenangkan banget~ ✨";
                    break;
                case RoomDecor.MiniAquarium:
                    stageXRatio = 0.78;
                    speech = "🐠 Ikan di akuariumnya berenang lincah! Blub blub~";
                    break;
                case RoomDecor.CornerGuitar:
                    stageXRatio = 0.68;
                    speech = "🎸 Jreng~ main gitar akustik santai di pojok kamar! 🎶";
                    break;
                default:
                    stageXRatio = 0.50;
                    speech = "✨ Kamar 2.5D makin cozy!";
                    break;
            }
        }

        public static bool IsNewerVersion(string? currentVersion, string? latestTag)
        {
            if (!TryParseSemVer(currentVersion, out var cur) || !TryParseSemVer(latestTag, out var latest))
            {
                return false;
            }
            return latest > cur;
        }

        public static bool TryParseSemVer(string? raw, out Version version)
        {
            version = new Version(0, 0, 0);
            if (string.IsNullOrWhiteSpace(raw)) return false;

            var cleaned = raw!.Trim();
            if (cleaned.StartsWith("v", StringComparison.OrdinalIgnoreCase))
            {
                cleaned = cleaned.Substring(1);
            }

            var dashIdx = cleaned.IndexOf('-');
            if (dashIdx >= 0) cleaned = cleaned.Substring(0, dashIdx);
            var plusIdx = cleaned.IndexOf('+');
            if (plusIdx >= 0) cleaned = cleaned.Substring(0, plusIdx);

            var parts = cleaned.Split('.');
            if (parts.Length < 2 || parts.Length > 4) return false;
            if (!int.TryParse(parts[0], out var major) || major < 0) return false;
            if (!int.TryParse(parts[1], out var minor) || minor < 0) return false;
            var patch = 0;
            if (parts.Length >= 3 && (!int.TryParse(parts[2], out patch) || patch < 0)) return false;

            version = new Version(major, minor, patch);
            return true;
        }

        public static ReleaseUpdateInfo? ParseGitHubLatestReleaseJson(string? json, string currentVersion)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;

            var tag = ExtractSimpleJsonField(json!, "\"tag_name\"");
            var url = ExtractSimpleJsonField(json!, "\"html_url\"");
            var name = ExtractSimpleJsonField(json!, "\"name\"");

            if (string.IsNullOrWhiteSpace(tag)) return null;
            var newer = IsNewerVersion(currentVersion, tag);
            return new ReleaseUpdateInfo(
                tag!,
                string.IsNullOrWhiteSpace(url) ? "https://github.com/rholly4502/MyCodingPet/releases" : url!,
                string.IsNullOrWhiteSpace(name) ? tag! : name!,
                newer);
        }

        private static string? ExtractSimpleJsonField(string json, string keyToken)
        {
            var idx = json.IndexOf(keyToken, StringComparison.Ordinal);
            if (idx < 0) return null;
            var colon = json.IndexOf(':', idx + keyToken.Length);
            if (colon < 0) return null;
            var pos = colon + 1;
            while (pos < json.Length && char.IsWhiteSpace(json[pos])) pos++;
            if (pos >= json.Length || json[pos] != '"') return null;
            pos++;
            var end = pos;
            while (end < json.Length && json[end] != '"')
            {
                if (json[end] == '\\' && end + 1 < json.Length) end++;
                end++;
            }
            return end < json.Length ? json.Substring(pos, end - pos) : null;
        }
    }
}
