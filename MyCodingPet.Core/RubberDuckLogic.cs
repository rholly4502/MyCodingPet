using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace MyCodingPet.Services
{
    /// <summary>
    /// Redacts sensitive credentials, API keys, tokens, and connection strings from text
    /// before any optional AI Rubber Duck request is sent.
    /// </summary>
    public static class SecretRedactor
    {
        private static readonly (Regex Pattern, string Replacement)[] Rules =
        {
            // OpenAI / Anthropic / Stripe-like secret keys
            (new Regex(@"\b(sk-(?:proj-|ant-)?[A-Za-z0-9_\-]{16,})\b", RegexOptions.Compiled), "[REDACTED_API_KEY]"),
            // GitHub PATs (ghp_, gho_, ghu_, ghs_, github_pat_)
            (new Regex(@"\b(gh[pous]_[A-Za-z0-9]{20,}|github_pat_[A-Za-z0-9_]{20,})\b", RegexOptions.Compiled), "[REDACTED_GH_TOKEN]"),
            // Google / Firebase API keys
            (new Regex(@"\b(AIza[0-9A-Za-z\-_]{25,})\b", RegexOptions.Compiled), "[REDACTED_GOOGLE_KEY]"),
            // Slack tokens
            (new Regex(@"\b(xox[baprs]-[0-9A-Za-z\-]{16,})\b", RegexOptions.Compiled), "[REDACTED_SLACK_TOKEN]"),
            // Bearer / JWT tokens
            (new Regex(@"(?i)(Bearer\s+)[A-Za-z0-9\-_\.=]{16,}", RegexOptions.Compiled), "$1[REDACTED_TOKEN]"),
            (new Regex(@"\beyJ[A-Za-z0-9\-_]{10,}\.[A-Za-z0-9\-_]{10,}\.[A-Za-z0-9\-_]{8,}\b", RegexOptions.Compiled), "[REDACTED_JWT]"),
            // Connection string passwords (Password=..., Pwd=...)
            (new Regex(@"(?i)(Password|Pwd|AccountKey|SharedAccessKey)\s*=\s*[^;\r\n""']+", RegexOptions.Compiled), "$1=[REDACTED]"),
            // URI embedded credentials (postgres://user:pass@host, mongodb+srv://...)
            (new Regex(@"([a-zA-Z][a-zA-Z0-9+\-.]*://[^:/\s@]+:)([^@\s]+)(@)", RegexOptions.Compiled), "$1[REDACTED]$3"),
            // Generic key/secret/token assignments (api_key=..., secret: "...")
            (new Regex(@"(?i)((?:api[_\-]?key|client[_\-]?secret|access[_\-]?token|private[_\-]?key)\s*[:=]\s*[""']?)([^\s""',;}{]{8,})", RegexOptions.Compiled), "$1[REDACTED]"),
        };

        public static string Redact(string? input, out int redactedCount)
        {
            redactedCount = 0;
            if (string.IsNullOrEmpty(input))
            {
                return string.Empty;
            }

            var current = input!;
            for (var i = 0; i < Rules.Length; i++)
            {
                var rule = Rules[i];
                var matches = rule.Pattern.Matches(current).Count;
                if (matches > 0)
                {
                    redactedCount += matches;
                    current = rule.Pattern.Replace(current, rule.Replacement);
                }
            }
            return current;
        }
    }

    public readonly struct RubberDuckChatMessage
    {
        public RubberDuckChatMessage(string role, string content)
        {
            Role = role ?? "user";
            Content = content ?? string.Empty;
        }

        public string Role { get; }
        public string Content { get; }
    }

    /// <summary>
    /// Pure prompt builder and multi-provider JSON response parser (OpenAI-compatible + Ollama native)
    /// for the opt-in AI Rubber Duck pet companion.
    /// </summary>
    public static class RubberDuckLogic
    {
        public const int DefaultMaxHistoryMessages = 6;

        /// <summary>
        /// Keeps at most the latest <paramref name="maxMessages"/> non-empty chat turns
        /// and drops any leading orphan assistant turn so providers receive clean alternating context.
        /// </summary>
        public static List<RubberDuckChatMessage> TrimConversationHistory(
            IReadOnlyList<RubberDuckChatMessage>? history,
            int maxMessages = DefaultMaxHistoryMessages)
        {
            var result = new List<RubberDuckChatMessage>();
            if (history == null || history.Count == 0 || maxMessages <= 0)
            {
                return result;
            }

            var start = Math.Max(0, history.Count - maxMessages);
            for (var i = start; i < history.Count; i++)
            {
                var msg = history[i];
                if (string.IsNullOrWhiteSpace(msg.Content))
                {
                    continue;
                }

                var role = string.Equals(msg.Role, "assistant", StringComparison.OrdinalIgnoreCase)
                    ? "assistant"
                    : "user";
                result.Add(new RubberDuckChatMessage(role, msg.Content.Trim()));
            }

            while (result.Count > 0 && result[0].Role == "assistant")
            {
                result.RemoveAt(0);
            }

            return result;
        }

        public static string BuildSystemPrompt(PetSpecies species, string? customName)
        {
            var name = string.IsNullOrWhiteSpace(customName) ? PetNames.DefaultName(species) : customName!.Trim();
            var persona = species switch
            {
                PetSpecies.ClaudeCode => "maskot coding pixel-art yang tajam, ringkas, dan jago debugging",
                PetSpecies.Ghost => "hantu ramah yang jago memburu bug gaib, race condition, dan memory leak",
                PetSpecies.Penguin => "penguin santai yang tetap berkepala dingin saat debugging error rumit",
                PetSpecies.Shiba => "shiba inu ceria dan suportif yang menjelaskan solusi dengan bahasa paling gampang dipahami",
                PetSpecies.Bot => "robot teknikal yang presisi dan langsung ke akar masalah",
                PetSpecies.Volty => "pet listrik yang bersemangat tinggi dan cepat menemukan bug",
                PetSpecies.Sprout => "roh hutan yang tenang, sabar, dan menenangkan saat debugging",
                PetSpecies.Finny => "penyelam ceria yang suka menyelami stack trace sampai dasar",
                PetSpecies.Fox => "rubah cerdik yang jago melihat edge-case tersembunyi",
                PetSpecies.Kuro => "kucing hitam santai yang memberi saran praktis tanpa ribet",
                _ => "kucing coding yang ramah, suportif, dan suka membantu",
            };

            return $"Kamu adalah {name}, {persona} di aplikasi MyCodingPet Desktop. " +
                   "Jawab dalam bahasa yang sama dengan user (umumnya Bahasa Indonesia santai), singkat, jelas, " +
                   "maksimal 4-6 poin praktis, dan fokus membantu memahami error atau masalah coding.";
        }

        /// <summary>
        /// Extracts assistant reply text from either OpenAI-compatible (/v1/chat/completions)
        /// or Ollama native (/api/chat, /api/generate) JSON payloads.
        /// </summary>
        public static string? ExtractAssistantReply(string? json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;

            // OpenAI-compatible: { "choices": [ { "message": { "content": "..." } } ] }
            // Ollama /api/chat:  { "message": { "content": "..." } }
            // Ollama /api/generate: { "response": "..." }
            // Use lightweight System.Runtime.Serialization.Json-free / regex-free manual scan compatible with both net472 and net10.0
            var content = ExtractJsonStringValue(json!, "\"content\"");
            if (!string.IsNullOrWhiteSpace(content))
            {
                return content!.Trim();
            }

            var response = ExtractJsonStringValue(json!, "\"response\"");
            if (!string.IsNullOrWhiteSpace(response))
            {
                return response!.Trim();
            }

            return null;
        }

        private static string? ExtractJsonStringValue(string json, string keyToken)
        {
            var idx = json.IndexOf(keyToken, StringComparison.Ordinal);
            if (idx < 0) return null;

            var colon = json.IndexOf(':', idx + keyToken.Length);
            if (colon < 0) return null;

            var pos = colon + 1;
            while (pos < json.Length && char.IsWhiteSpace(json[pos])) pos++;
            if (pos >= json.Length || json[pos] != '"') return null;

            pos++; // skip opening quote
            var sb = new System.Text.StringBuilder();
            while (pos < json.Length)
            {
                var ch = json[pos++];
                if (ch == '"')
                {
                    return sb.ToString();
                }
                if (ch == '\\' && pos < json.Length)
                {
                    var esc = json[pos++];
                    switch (esc)
                    {
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'u' when pos + 4 <= json.Length:
                            if (int.TryParse(json.Substring(pos, 4), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out var code))
                            {
                                sb.Append((char)code);
                                pos += 4;
                            }
                            break;
                        default:
                            sb.Append(esc);
                            break;
                    }
                }
                else
                {
                    sb.Append(ch);
                }
            }
            return null;
        }
    }
}
