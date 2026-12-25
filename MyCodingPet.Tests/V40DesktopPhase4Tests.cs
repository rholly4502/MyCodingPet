using System;
using System.IO;
using MyCodingPet.Services;
using Xunit;

namespace MyCodingPet.Tests
{
    public sealed class V40DesktopPhase4Tests : IDisposable
    {
        private readonly string _tempDir;

        public V40DesktopPhase4Tests()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "MyCodingPetV40P4_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
        }

        public void Dispose()
        {
            try { if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, recursive: true); } catch { }
        }

        [Fact]
        public void PetState_V9ToV10Migration_InitializesPhase4DefaultsAndSanitizesAiConfig()
        {
            var path = Path.Combine(_tempDir, "pet-v9.json");
            File.WriteAllText(path, "{\"SchemaVersion\":9,\"Level\":7,\"Coins\":450,\"DesktopMusicReactiveEnabled\":true}");
            var state = new PetStateStorage(path).Load();

            Assert.Equal(PetState.CurrentSchemaVersion, state.SchemaVersion);
            Assert.True(PetState.CurrentSchemaVersion >= 10);
            Assert.True(state.DesktopDynamicSkyEnabled);
            Assert.Equal("http://localhost:11434/v1/chat/completions", state.AiEndpointUrl);
            Assert.Equal("llama3.2", state.AiModelName);
            Assert.Equal(string.Empty, state.AiApiKey);

            // ClampStats restores defaults when endpoint/model are blank
            state.AiEndpointUrl = "   ";
            state.AiModelName = "";
            state.AiApiKey = "  sk-test-token  ";
            state.ClampStats();

            Assert.Equal("http://localhost:11434/v1/chat/completions", state.AiEndpointUrl);
            Assert.Equal("llama3.2", state.AiModelName);
            Assert.Equal("sk-test-token", state.AiApiKey);
        }

        [Fact]
        public void PixelSkinStudioHelpers_FloodFillAndMirrorHorizontal_TransformGridCorrectly()
        {
            var grid = new char[4, 4]
            {
                { '.', '.', 'X', '.' },
                { '.', '.', 'X', '.' },
                { 'X', 'X', 'X', '.' },
                { '.', '.', '.', '.' },
            };

            // Fill enclosed top-left 2x2 region
            PixelSkinStudioHelpers.FloodFill(grid, 0, 0, 'H');
            Assert.Equal('H', grid[0, 0]);
            Assert.Equal('H', grid[0, 1]);
            Assert.Equal('H', grid[1, 0]);
            Assert.Equal('H', grid[1, 1]);
            // Outside barrier remains '.'
            Assert.Equal('.', grid[0, 3]);
            Assert.Equal('.', grid[3, 0]);

            // Mirror horizontally moves H to right columns
            PixelSkinStudioHelpers.MirrorHorizontal(grid);
            Assert.Equal('H', grid[0, 3]);
            Assert.Equal('H', grid[0, 2]);
            Assert.Equal('X', grid[0, 1]);
            Assert.Equal('.', grid[0, 0]);
        }

        [Fact]
        public void PixelSkinStudioHelpers_QuantizeBgra32AndPetPackRoundtrip_PreserveMultiFrameSkin()
        {
            // Synthesize a 32x18 BGRA32 sprite (2x scale of 16x9) with transparent border and 3 brightness bands
            const int w = 32;
            const int h = 18;
            var pixels = new byte[w * h * 4];

            for (var y = 2; y < 16; y++)
            {
                for (var x = 4; x < 28; x++)
                {
                    var idx = (y * w + x) * 4;
                    if (y < 6)
                    {
                        // Bright highlight band (RGB 240, 200, 160)
                        pixels[idx] = 160;
                        pixels[idx + 1] = 200;
                        pixels[idx + 2] = 240;
                        pixels[idx + 3] = 255;
                    }
                    else if (y < 12)
                    {
                        // Mid body band (RGB 180, 110, 80)
                        pixels[idx] = 80;
                        pixels[idx + 1] = 110;
                        pixels[idx + 2] = 180;
                        pixels[idx + 3] = 255;
                    }
                    else
                    {
                        // Dark shadow band (RGB 90, 45, 30)
                        pixels[idx] = 30;
                        pixels[idx + 1] = 45;
                        pixels[idx + 2] = 90;
                        pixels[idx + 3] = 255;
                    }
                }
            }

            var quantized = PixelSkinStudioHelpers.QuantizeBgra32ToPixelSkin(
                pixels, w, h, out var rows, out var hi, out var body, out var sh);

            Assert.True(quantized);
            Assert.Equal(PixelSkinStudioHelpers.GridRows, rows.Length);
            Assert.All(rows, r => Assert.Equal(PixelSkinStudioHelpers.GridCols, r.Length));
            Assert.Equal('.', rows[0][0]); // transparent corner stays empty
            Assert.Contains(rows, r => r.Contains('H'));
            Assert.Contains(rows, r => r.Contains('X'));
            Assert.Contains(rows, r => r.Contains('S'));
            Assert.StartsWith("#", hi);
            Assert.StartsWith("#", body);
            Assert.StartsWith("#", sh);

            var def = new CustomPixelPetDefinition
            {
                Id = "cyber-slime",
                Name = "Cyber Slime",
                HighlightHex = hi,
                BodyHex = body,
                ShadowHex = sh,
                Rows = rows,
                WalkRows = (string[])rows.Clone(),
                GlideRows = (string[])rows.Clone(),
            };

            var packed = PixelSkinStudioHelpers.SerializePetPack(def);
            Assert.False(string.IsNullOrWhiteSpace(packed));

            var restored = PixelSkinStudioHelpers.DeserializePetPack(packed);
            Assert.NotNull(restored);
            Assert.Equal("cyber-slime", restored!.Id);
            Assert.Equal("Cyber Slime", restored.Name);
            Assert.Equal(9, restored.Rows.Length);
            Assert.NotNull(restored.WalkRows);
            Assert.Equal(9, restored.WalkRows!.Length);
            Assert.NotNull(restored.GlideRows);
            Assert.Equal(9, restored.GlideRows!.Length);
        }

        [Fact]
        public void SecretRedactor_RedactsApiKeysTokensAndConnectionStrings_WhileKeepingStackTrace()
        {
            var raw =
                "System.InvalidOperationException: Auth failed at Line 42\n" +
                "OPENAI=sk-proj-AbCdEfGhIjKlMnOpQrStUvWx123456\n" +
                "GH=ghp_1234567890abcdefghij1234567890abcd\n" +
                "GOOGLE=AIzaSyD1234567890abcdefghijklmnopqr\n" +
                "Auth: Bearer eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiIxMjM0NTY3ODkwIn0.abcdef123456\n" +
                "Conn: Server=db;User=sa;Password=SuperSecret99!;Encrypt=True\n" +
                "Uri: postgres://admin:Hunter2Pass@db.internal:5432/prod";

            var safe = SecretRedactor.Redact(raw, out var count);

            Assert.True(count >= 6);
            Assert.Contains("System.InvalidOperationException: Auth failed at Line 42", safe);
            Assert.DoesNotContain("sk-proj-AbCdEf", safe);
            Assert.DoesNotContain("ghp_1234567890", safe);
            Assert.DoesNotContain("AIzaSyD123456", safe);
            Assert.DoesNotContain("eyJhbGciOiJIUzI1NiJ9", safe);
            Assert.DoesNotContain("SuperSecret99!", safe);
            Assert.DoesNotContain("Hunter2Pass", safe);
            Assert.Contains("[REDACTED_API_KEY]", safe);
            Assert.Contains("[REDACTED_GH_TOKEN]", safe);
            Assert.Contains("[REDACTED_GOOGLE_KEY]", safe);
            Assert.Contains("[REDACTED]", safe);
        }

        [Fact]
        public void RubberDuckLogic_BuildsPersonaPromptAndExtractsOpenAiAndOllamaReplies()
        {
            var prompt = RubberDuckLogic.BuildSystemPrompt(PetSpecies.ClaudeCode, "Neon");
            Assert.Contains("Neon", prompt);
            Assert.Contains("MyCodingPet Desktop", prompt);

            var openAiJson = "{\"id\":\"chatcmpl-1\",\"choices\":[{\"message\":{\"role\":\"assistant\",\"content\":\"Cek null di baris 42\\nTambahkan guard clause.\"}}]}";
            var openAiReply = RubberDuckLogic.ExtractAssistantReply(openAiJson);
            Assert.Equal("Cek null di baris 42\nTambahkan guard clause.", openAiReply);

            var ollamaGenerateJson = "{\"model\":\"llama3.2\",\"response\":\"Coba jalankan \\\"dotnet restore\\\" dulu.\"}";
            var ollamaReply = RubberDuckLogic.ExtractAssistantReply(ollamaGenerateJson);
            Assert.Equal("Coba jalankan \"dotnet restore\" dulu.", ollamaReply);

            Assert.Null(RubberDuckLogic.ExtractAssistantReply("{}"));
        }

        [Fact]
        public void RoomWeatherAndUpdateLogic_ResolvesTimeOfDayDecorAndGitHubReleaseUpdates()
        {
            Assert.Equal(TimeOfDaySlot.Dawn, RoomWeatherAndUpdateLogic.GetTimeOfDaySlot(6));
            Assert.Equal(TimeOfDaySlot.Day, RoomWeatherAndUpdateLogic.GetTimeOfDaySlot(13));
            Assert.Equal(TimeOfDaySlot.Sunset, RoomWeatherAndUpdateLogic.GetTimeOfDaySlot(18));
            Assert.Equal(TimeOfDaySlot.Night, RoomWeatherAndUpdateLogic.GetTimeOfDaySlot(23));

            RoomWeatherAndUpdateLogic.GetDecorInteraction(RoomDecor.MiniAquarium, out var ratio, out var speech);
            Assert.InRange(ratio, 0.05, 0.95);
            Assert.Contains("akuarium", speech, StringComparison.OrdinalIgnoreCase);

            Assert.True(RoomWeatherAndUpdateLogic.IsNewerVersion("4.0.0", "v4.1.0"));
            Assert.False(RoomWeatherAndUpdateLogic.IsNewerVersion("4.0.0", "v4.0.0"));
            Assert.False(RoomWeatherAndUpdateLogic.IsNewerVersion("4.0.0", "v3.9.9"));

            var releaseJson = "{\"tag_name\":\"v4.1.0\",\"name\":\"MyCodingPet Desktop v4.1.0\",\"html_url\":\"https://github.com/rholly4502/MyCodingPet/releases/tag/v4.1.0\"}";
            var info = RoomWeatherAndUpdateLogic.ParseGitHubLatestReleaseJson(releaseJson, "4.0.0");
            Assert.NotNull(info);
            Assert.True(info!.Value.IsNewer);
            Assert.Equal("v4.1.0", info.Value.TagName);
            Assert.Equal("https://github.com/rholly4502/MyCodingPet/releases/tag/v4.1.0", info.Value.HtmlUrl);
        }

        [Fact]
        public void RubberDuckLogic_TrimConversationHistory_KeepsLatestTurnsAndDropsOrphanAssistant()
        {
            var raw = new[]
            {
                new RubberDuckChatMessage("user", "q1"),
                new RubberDuckChatMessage("assistant", "a1"),
                new RubberDuckChatMessage("user", "q2"),
                new RubberDuckChatMessage("assistant", "a2"),
                new RubberDuckChatMessage("user", "q3"),
                new RubberDuckChatMessage("assistant", "a3"),
                new RubberDuckChatMessage("user", "q4"),
                new RubberDuckChatMessage("assistant", "   "),
            };

            // Last 6 items start at q2 (since a3, q4, empty assistant), then empty assistant is skipped
            var trimmed = RubberDuckLogic.TrimConversationHistory(raw, 6);
            Assert.Equal(5, trimmed.Count);
            Assert.Equal("user", trimmed[0].Role);
            Assert.Equal("q2", trimmed[0].Content);
            Assert.Equal("q4", trimmed[4].Content);

            // Odd window starting on assistant drops leading orphan assistant message
            var oddTrimmed = RubberDuckLogic.TrimConversationHistory(
                new[]
                {
                    new RubberDuckChatMessage("user", "q1"),
                    new RubberDuckChatMessage("assistant", "a1"),
                    new RubberDuckChatMessage("user", "q2"),
                    new RubberDuckChatMessage("assistant", "a2"),
                },
                maxMessages: 3);
            Assert.Equal(2, oddTrimmed.Count);
            Assert.Equal("user", oddTrimmed[0].Role);
            Assert.Equal("q2", oddTrimmed[0].Content);
            Assert.Equal("a2", oddTrimmed[1].Content);
        }
    }
}
