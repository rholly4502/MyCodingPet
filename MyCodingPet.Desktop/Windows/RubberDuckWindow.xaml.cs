using System;
using System.Threading;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using MyCodingPet.Desktop.Services;
using MyCodingPet.Services;

namespace MyCodingPet.Desktop.Windows
{
    public partial class RubberDuckWindow : Window
    {
        private CancellationTokenSource? _activeCts;
        private readonly System.Collections.Generic.List<RubberDuckChatMessage> _history = new();

        public RubberDuckWindow()
        {
            InitializeComponent();
            TryLoadWindowIcon();
            LoadConfigFromStore();
            Closed += (_, _) =>
            {
                _activeCts?.Cancel();
                _activeCts?.Dispose();
                _activeCts = null;
            };
        }

        private void TryLoadWindowIcon()
        {
            try
            {
                Icon = BitmapFrame.Create(new Uri("pack://application:,,,/Assets/app.ico", UriKind.Absolute));
            }
            catch
            {
                // Non-fatal fallback
            }
        }

        private void LoadConfigFromStore()
        {
            var state = DesktopPetStore.State;
            var species = (PetSpecies)state.Species;
            var petName = string.IsNullOrWhiteSpace(state.Name) ? PetNames.DefaultName(species) : state.Name;
            HeaderTitleText.Text = $"{PetNames.Emoji(species)} Tanya {petName} (AI Rubber Duck)";

            EndpointBox.Text = state.AiEndpointUrl;
            ModelBox.Text = state.AiModelName;
            ApiKeyBox.Password = state.AiApiKey ?? string.Empty;
        }

        private void SaveConfigToStore()
        {
            var endpoint = (EndpointBox.Text ?? string.Empty).Trim();
            var model = (ModelBox.Text ?? string.Empty).Trim();
            var key = ApiKeyBox.Password ?? string.Empty;
            DesktopPetStore.Mutate(s =>
            {
                s.AiEndpointUrl = endpoint;
                s.AiModelName = model;
                s.AiApiKey = key;
            });
        }

        private void PresetOllama_Click(object sender, RoutedEventArgs e)
        {
            EndpointBox.Text = "http://localhost:11434/v1/chat/completions";
            ModelBox.Text = "llama3.2";
            ApiKeyBox.Password = string.Empty;
            StatusText.Text = "Preset Ollama Lokal diisi (pastikan `ollama serve` berjalan).";
        }

        private void PresetLmStudio_Click(object sender, RoutedEventArgs e)
        {
            EndpointBox.Text = "http://localhost:1234/v1/chat/completions";
            ModelBox.Text = "local-model";
            ApiKeyBox.Password = string.Empty;
            StatusText.Text = "Preset LM Studio lokal diisi.";
        }

        private void PresetOpenAi_Click(object sender, RoutedEventArgs e)
        {
            EndpointBox.Text = "https://api.openai.com/v1/chat/completions";
            ModelBox.Text = "gpt-4o-mini";
            StatusText.Text = "Preset OpenAI diisi — masukkan API Key kamu lalu klik Simpan.";
        }

        private void SaveConfig_Click(object sender, RoutedEventArgs e)
        {
            SaveConfigToStore();
            StatusText.Text = "✅ Konfigurasi endpoint LLM disimpan!";
        }

        private void PasteClipboardError_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (!Clipboard.ContainsText())
                {
                    StatusText.Text = "Clipboard kosong atau bukan teks.";
                    return;
                }

                var raw = Clipboard.GetText();
                if (raw.Length > 2800)
                {
                    raw = raw.Substring(0, 2800) + "\n...(dipotong)";
                }

                var safe = SecretRedactor.Redact(raw, out var count);
                PromptBox.Text = $"Tolong jelaskan penyebab error ini dan cara cepat memperbaikinya:\n\n{safe}";
                StatusText.Text = count > 0
                    ? $"🔒 {count} secret/token otomatis disamarkan dari clipboard!"
                    : "📋 Error dari clipboard ditempel (aman, tidak ada token terdeteksi).";
                PromptBox.Focus();
            }
            catch
            {
                StatusText.Text = "Gagal membaca clipboard.";
            }
        }

        private void ClearChat_Click(object sender, RoutedEventArgs e)
        {
            _history.Clear();
            TranscriptBox.Text = "🦆 Obrolan dibersihkan. Ada bug atau ide yang mau didiskusikan?";
            StatusText.Text = "Chat dibersihkan.";
        }

        private void PromptBox_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter && (Keyboard.Modifiers & ModifierKeys.Shift) != ModifierKeys.Shift)
            {
                e.Handled = true;
                _ = SendPromptAsync();
            }
        }

        private void SendButton_Click(object sender, RoutedEventArgs e)
        {
            _ = SendPromptAsync();
        }

        private async System.Threading.Tasks.Task SendPromptAsync()
        {
            var rawPrompt = (PromptBox.Text ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(rawPrompt)) return;

            SaveConfigToStore();
            var state = DesktopPetStore.State;
            var species = (PetSpecies)state.Species;
            var petName = string.IsNullOrWhiteSpace(state.Name) ? PetNames.DefaultName(species) : state.Name;
            var emoji = PetNames.Emoji(species);

            var displayPrompt = SecretRedactor.Redact(rawPrompt, out var preRedact);
            AppendTranscript($"\n\nKamu:\n{displayPrompt}");
            PromptBox.Text = string.Empty;

            SendButton.IsEnabled = false;
            StatusText.Text = preRedact > 0
                ? $"🔒 {preRedact} secret disamarkan · {petName} sedang berpikir..."
                : $"{emoji} {petName} sedang berpikir...";

            _activeCts?.Cancel();
            _activeCts?.Dispose();
            _activeCts = new CancellationTokenSource();

            var response = await AiRubberDuckService.AskAsync(
                rawPrompt,
                state.AiEndpointUrl,
                state.AiModelName,
                state.AiApiKey,
                species,
                petName,
                _activeCts.Token,
                _history);

            SendButton.IsEnabled = true;

            if (response.Success)
            {
                _history.Add(new RubberDuckChatMessage("user", displayPrompt));
                _history.Add(new RubberDuckChatMessage("assistant", response.Text));
                var trimmed = RubberDuckLogic.TrimConversationHistory(_history, RubberDuckLogic.DefaultMaxHistoryMessages);
                _history.Clear();
                _history.AddRange(trimmed);

                AppendTranscript($"\n\n{emoji} {petName}:\n{response.Text}");
                StatusText.Text = response.RedactedSecretCount > 0
                    ? $"✅ Dijawab ({response.RedactedSecretCount} secret otomatis disamarkan)."
                    : $"✅ Dijawab oleh {petName}!";
                DesktopSoundService.PlayPat();
            }
            else
            {
                AppendTranscript($"\n\n⚠️ {response.Text}");
                StatusText.Text = "Gagal menghubungi LLM — cek pengaturan Endpoint di atas.";
            }
        }

        private void AppendTranscript(string text)
        {
            TranscriptBox.AppendText(text);
            TranscriptBox.ScrollToEnd();
        }
    }
}
