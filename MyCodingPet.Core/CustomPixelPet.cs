using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text.RegularExpressions;

namespace MyCodingPet.Services
{
    /// <summary>
    /// Safe data-only 16x9 pixel-art pet skin loaded from JSON without any executable code.
    /// Characters in Rows: '.' (transparent), 'H' (highlight), 'X' (body), 'S' (shadow).
    /// </summary>
    [DataContract]
    public sealed class CustomPixelPetDefinition
    {
        [DataMember] public string Id { get; set; } = string.Empty;
        [DataMember] public string Name { get; set; } = string.Empty;
        [DataMember] public string Emoji { get; set; } = "🧩";
        [DataMember] public string HighlightHex { get; set; } = "#A6E3A1";
        [DataMember] public string BodyHex { get; set; } = "#74C7EC";
        [DataMember] public string ShadowHex { get; set; } = "#585B70";
        [DataMember] public string EyeHex { get; set; } = "#1E1E2E";
        [DataMember] public string[] Rows { get; set; } = Array.Empty<string>();
        [DataMember] public string[]? WalkRows { get; set; }
        [DataMember] public string[]? GlideRows { get; set; }
        [DataMember] public string[]? Quips { get; set; }
    }

    public static class CustomSkinLoader
    {
        private const int MaxFileBytes = 32768;
        private static readonly Regex HexColorRegex = new Regex("^#[0-9A-Fa-f]{6}$", RegexOptions.Compiled);

        public static string DefaultSkinsDirectory => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "MyCodingPet",
            "skins");

        public static bool IsValidHexColor(string? hex)
        {
            return !string.IsNullOrWhiteSpace(hex) && HexColorRegex.IsMatch(hex!.Trim());
        }

        public static bool IsValid(CustomPixelPetDefinition? def)
        {
            if (def == null ||
                string.IsNullOrWhiteSpace(def.Id) ||
                string.IsNullOrWhiteSpace(def.Name) ||
                def.Rows == null ||
                def.Rows.Length < 6 ||
                def.Rows.Length > 12)
            {
                return false;
            }

            if (!IsValidHexColor(def.HighlightHex) ||
                !IsValidHexColor(def.BodyHex) ||
                !IsValidHexColor(def.ShadowHex) ||
                !IsValidHexColor(def.EyeHex))
            {
                return false;
            }

            var width = def.Rows[0]?.Length ?? 0;
            if (width < 8 || width > 20)
            {
                return false;
            }

            for (var r = 0; r < def.Rows.Length; r++)
            {
                var row = def.Rows[r];
                if (row == null || row.Length != width)
                {
                    return false;
                }

                for (var c = 0; c < row.Length; c++)
                {
                    var ch = row[c];
                    if (ch != '.' && ch != 'H' && ch != 'X' && ch != 'S')
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        public static List<CustomPixelPetDefinition> LoadAll(string? directory = null)
        {
            var dir = string.IsNullOrWhiteSpace(directory) ? DefaultSkinsDirectory : directory!;
            var result = new List<CustomPixelPetDefinition>();
            if (!Directory.Exists(dir))
            {
                return result;
            }

            string[] files;
            try
            {
                files = Directory.GetFiles(dir, "*.json");
            }
            catch
            {
                return result;
            }

            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            var serializer = new DataContractJsonSerializer(typeof(CustomPixelPetDefinition));

            for (var i = 0; i < files.Length; i++)
            {
                try
                {
                    var info = new FileInfo(files[i]);
                    if (!info.Exists || info.Length > MaxFileBytes)
                    {
                        continue;
                    }

                    using var stream = File.OpenRead(files[i]);
                    if (serializer.ReadObject(stream) is CustomPixelPetDefinition def && IsValid(def))
                    {
                        result.Add(def);
                    }
                }
                catch
                {
                    // Skip invalid or unreadable skin JSON files safely.
                }
            }

            return result;
        }

        public static string EnsureSampleSkin(string? directory = null)
        {
            var dir = string.IsNullOrWhiteSpace(directory) ? DefaultSkinsDirectory : directory!;
            Directory.CreateDirectory(dir);

            var existing = Directory.GetFiles(dir, "*.json");
            if (existing.Length == 0)
            {
                var sample = new CustomPixelPetDefinition
                {
                    Id = "pixel-slime",
                    Name = "Slimey",
                    Emoji = "🟢",
                    HighlightHex = "#C2F2BC",
                    BodyHex = "#8CD986",
                    ShadowHex = "#4D8A4A",
                    EyeHex = "#1E1E2E",
                    Rows = new[]
                    {
                        ".....HHHHHH.....",
                        "...HHXXXXXXHH...",
                        "..HXXXXXXXXXXH..",
                        ".XXXXXXXXXXXXXX.",
                        ".XXXXXXXXXXXXXX.",
                        ".XXXXXXXXXXXXXX.",
                        "..SSSSSSSSSSSS..",
                        "...SS......SS...",
                        "................",
                    },
                    Quips = new[]
                    {
                        "Bloop bloop~ siap bantu debug! 🟢",
                        "Custom skin JSON aktif! 🧩✨",
                    },
                };

                var samplePath = Path.Combine(dir, "sample-slime.json");
                using var stream = File.Create(samplePath);
                var serializer = new DataContractJsonSerializer(typeof(CustomPixelPetDefinition));
                serializer.WriteObject(stream, sample);
            }

            return dir;
        }

        public static string? SaveSkin(CustomPixelPetDefinition def, string? directory = null)
        {
            if (!IsValid(def))
            {
                return null;
            }

            var dir = string.IsNullOrWhiteSpace(directory) ? DefaultSkinsDirectory : directory!;
            Directory.CreateDirectory(dir);

            var safeId = Regex.Replace(def.Id.Trim().ToLowerInvariant(), @"[^a-z0-9\-_]", "-").Trim('-');
            if (string.IsNullOrEmpty(safeId))
            {
                safeId = "custom-pet";
            }
            def.Id = safeId;

            var targetPath = Path.Combine(dir, safeId + ".json");
            var tempPath = $"{targetPath}.{Guid.NewGuid():N}.tmp";
            try
            {
                using (var stream = File.Create(tempPath))
                {
                    var serializer = new DataContractJsonSerializer(typeof(CustomPixelPetDefinition));
                    serializer.WriteObject(stream, def);
                    stream.Flush();
                }

                if (File.Exists(targetPath))
                {
                    File.Replace(tempPath, targetPath, destinationBackupFileName: null, ignoreMetadataErrors: true);
                }
                else
                {
                    File.Move(tempPath, targetPath);
                }
                return targetPath;
            }
            catch
            {
                try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
                return null;
            }
        }
    }
}
