using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using MyCodingPet.Services;

namespace MyCodingPet.Desktop.Services
{
    internal readonly struct RubberDuckResponse
    {
        public RubberDuckResponse(bool success, string text, int redactedSecretCount)
        {
            Success = success;
            Text = text;
            RedactedSecretCount = redactedSecretCount;
        }

        public bool Success { get; }
        public string Text { get; }
        public int RedactedSecretCount { get; }
    }

    /// <summary>
    /// Opt-in HTTP client for the AI Rubber Duck pet companion.
    /// Automatically redacts tokens, API keys, and connection-string passwords before sending.
    /// Supports local Ollama (/v1/chat/completions or /api/chat), LM Studio, and OpenAI-compatible endpoints.
    /// </summary>
    internal static class AiRubberDuckService
    {
        private static readonly HttpClient Http = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(35),
        };

        public static async Task<RubberDuckResponse> AskAsync(
            string userMessage,
            string endpointUrl,
            string modelName,
            string? apiKey,
            PetSpecies species,
            string? petName,
            CancellationToken ct = default,
            IReadOnlyList<RubberDuckChatMessage>? history = null)
        {
            var safePrompt = SecretRedactor.Redact(userMessage, out var redactedCount).Trim();
            if (string.IsNullOrWhiteSpace(safePrompt))
            {
                return new RubberDuckResponse(false, "Tulis pertanyaan atau tempel error dulu ya! 🦆", 0);
            }

            if (!Uri.TryCreate(endpointUrl?.Trim(), UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                return new RubberDuckResponse(false, "URL endpoint tidak valid. Contoh lokal Ollama: http://localhost:11434/v1/chat/completions", redactedCount);
            }

            var model = string.IsNullOrWhiteSpace(modelName) ? "llama3.2" : modelName.Trim();
            var systemPrompt = RubberDuckLogic.BuildSystemPrompt(species, petName);

            var messages = new List<object>
            {
                new { role = "system", content = systemPrompt },
            };

            if (history != null && history.Count > 0)
            {
                var trimmed = RubberDuckLogic.TrimConversationHistory(history, RubberDuckLogic.DefaultMaxHistoryMessages);
                for (var i = 0; i < trimmed.Count; i++)
                {
                    var turn = trimmed[i];
                    var safeTurn = SecretRedactor.Redact(turn.Content, out var turnRedacted).Trim();
                    redactedCount += turnRedacted;
                    if (string.IsNullOrWhiteSpace(safeTurn))
                    {
                        continue;
                    }

                    var role = string.Equals(turn.Role, "assistant", StringComparison.OrdinalIgnoreCase)
                        ? "assistant"
                        : "user";
                    messages.Add(new { role, content = safeTurn });
                }
            }

            messages.Add(new { role = "user", content = safePrompt });

            var payload = new
            {
                model,
                stream = false,
                temperature = 0.4,
                messages,
            };

            try
            {
                var jsonBody = JsonSerializer.Serialize(payload);
                using var req = new HttpRequestMessage(HttpMethod.Post, uri)
                {
                    Content = new StringContent(jsonBody, Encoding.UTF8, "application/json"),
                };
                if (!string.IsNullOrWhiteSpace(apiKey))
                {
                    req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey.Trim());
                }

                using var res = await Http.SendAsync(req, ct).ConfigureAwait(false);
                var body = await res.Content.ReadAsStringAsync(ct).ConfigureAwait(false);

                if (!res.IsSuccessStatusCode)
                {
                    var preview = body.Length > 180 ? body.Substring(0, 180) + "…" : body;
                    return new RubberDuckResponse(
                        false,
                        $"Endpoint mengembalikan HTTP {(int)res.StatusCode}. Pastikan model '{model}' tersedia & API key benar.\n{preview}",
                        redactedCount);
                }

                var reply = RubberDuckLogic.ExtractAssistantReply(body);
                if (string.IsNullOrWhiteSpace(reply))
                {
                    return new RubberDuckResponse(
                        false,
                        "Respons diterima tapi format pesan tidak dikenali. Gunakan endpoint /v1/chat/completions (Ollama/LM Studio/OpenAI).",
                        redactedCount);
                }

                return new RubberDuckResponse(true, reply!, redactedCount);
            }
            catch (TaskCanceledException)
            {
                return new RubberDuckResponse(false, "Waktu tunggu habis (timeout 35 detik). Coba model lokal yang lebih ringan atau cek koneksi.", redactedCount);
            }
            catch (HttpRequestException ex)
            {
                return new RubberDuckResponse(
                    false,
                    $"Tidak bisa terhubung ke {uri.Host}:{uri.Port}.\nKalau pakai Ollama lokal, pastikan `ollama serve` sudah berjalan!\nDetail: {ex.Message}",
                    redactedCount);
            }
            catch (Exception ex)
            {
                return new RubberDuckResponse(false, $"Terjadi error saat menghubungi AI: {ex.Message}", redactedCount);
            }
        }
    }
}
