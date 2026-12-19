using System;
using System.IO;
using System.Windows.Media;
using System.Windows.Threading;
using MyCodingPet.Services;

namespace MyCodingPet.Desktop.Services
{
    public enum FocusAmbienceMode
    {
        Off = 0,
        BrownNoise = 1,
        SoftRain = 2,
    }

    /// <summary>
    /// Procedural zero-NuGet Focus ambience engine (Brown Noise &amp; Soft Rain) with seamless
    /// 4-second looping PCM WAV synthesis and adaptive volume fading across Focus/Break/Shield states.
    /// Uses WPF MediaPlayer so DesktopSoundService's SoundPlayer chimes mix cleanly on top.
    /// </summary>
    internal static class FocusAmbienceService
    {
        private const int SampleRate = 22050;
        private const int LoopSeconds = 4;
        private const double FocusVolume = 0.22;
        private const double RestVolume = 0.06;

        private static readonly string TempAudioDir = Path.Combine(Path.GetTempPath(), "MyCodingPet");
        private static readonly string BrownWavPath = Path.Combine(TempAudioDir, "ambience_brown.wav");
        private static readonly string RainWavPath = Path.Combine(TempAudioDir, "ambience_rain.wav");

        private static MediaPlayer? _player;
        private static DispatcherTimer? _fadeTimer;
        private static FocusAmbienceMode _mode = FocusAmbienceMode.Off;
        private static FocusAmbienceMode _loadedTrack = FocusAmbienceMode.Off;
        private static double _currentVolume;
        private static double _targetVolume;
        private static bool _isPlaying;
        private static bool _initialized;

        public static FocusAmbienceMode Mode => _mode;

        public static string ModeLabel => _mode switch
        {
            FocusAmbienceMode.BrownNoise => "Brown Noise",
            FocusAmbienceMode.SoftRain => "Soft Rain",
            _ => "OFF",
        };

        public static event EventHandler? ModeChanged;

        public static void Initialize()
        {
            if (_initialized) return;
            _initialized = true;

            _fadeTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
            _fadeTimer.Tick += OnFadeTimerTick;

            DesktopPetStore.Changed += OnStoreChanged;
            DesktopPetStore.FocusStateChanged += OnFocusStateChanged;
        }

        public static FocusAmbienceMode CycleMode()
        {
            var next = _mode switch
            {
                FocusAmbienceMode.Off => FocusAmbienceMode.BrownNoise,
                FocusAmbienceMode.BrownNoise => FocusAmbienceMode.SoftRain,
                _ => FocusAmbienceMode.Off,
            };
            SetMode(next);
            return next;
        }

        public static void SetMode(FocusAmbienceMode mode)
        {
            if (!_initialized) Initialize();
            if (_mode == mode) return;

            _mode = mode;
            UpdatePlaybackAndTargetVolume(forceTrackReload: true);
            ModeChanged?.Invoke(null, EventArgs.Empty);
        }

        public static void Shutdown()
        {
            if (!_initialized) return;
            _initialized = false;

            DesktopPetStore.Changed -= OnStoreChanged;
            DesktopPetStore.FocusStateChanged -= OnFocusStateChanged;

            if (_fadeTimer != null)
            {
                _fadeTimer.Stop();
                _fadeTimer.Tick -= OnFadeTimerTick;
                _fadeTimer = null;
            }

            if (_player != null)
            {
                try
                {
                    _player.MediaEnded -= OnMediaEnded;
                    _player.Stop();
                    _player.Close();
                }
                catch
                {
                    // Ignore audio teardown errors during shutdown.
                }
                _player = null;
            }

            _mode = FocusAmbienceMode.Off;
            _loadedTrack = FocusAmbienceMode.Off;
            _currentVolume = 0.0;
            _targetVolume = 0.0;
            _isPlaying = false;
        }

        private static void OnStoreChanged(object? sender, EventArgs e)
        {
            UpdatePlaybackAndTargetVolume(forceTrackReload: false);
        }

        private static void OnFocusStateChanged(object? sender, DesktopFocusEventArgs e)
        {
            UpdatePlaybackAndTargetVolume(forceTrackReload: false);
        }

        private static void UpdatePlaybackAndTargetVolume(bool forceTrackReload)
        {
            if (!_initialized) return;

            var state = DesktopPetStore.State;
            var phase = DesktopPetStore.FocusPhase;

            var muted = _mode == FocusAmbienceMode.Off ||
                        !state.Enabled ||
                        state.FocusShieldEnabled;

            _targetVolume = muted
                ? 0.0
                : (phase == FocusPhase.Focusing || phase == FocusPhase.Overtime)
                    ? FocusVolume
                    : RestVolume;

            if (!muted)
            {
                EnsureTrackLoadedAndPlaying(forceTrackReload);
            }

            if (Math.Abs(_currentVolume - _targetVolume) > 0.002)
            {
                _fadeTimer?.Start();
            }
            else if (muted && _isPlaying)
            {
                PausePlayer();
            }
        }

        private static void EnsureTrackLoadedAndPlaying(bool forceReload)
        {
            try
            {
                var path = EnsureWavFileExists(_mode);
                if (string.IsNullOrEmpty(path)) return;

                if (_player == null)
                {
                    _player = new MediaPlayer();
                    _player.MediaEnded += OnMediaEnded;
                    _player.Volume = 0.0;
                    _currentVolume = 0.0;
                }

                if (forceReload || _loadedTrack != _mode)
                {
                    _player.Stop();
                    _player.Open(new Uri(path, UriKind.Absolute));
                    _player.Position = TimeSpan.Zero;
                    _player.Volume = _currentVolume;
                    _loadedTrack = _mode;
                    _isPlaying = false;
                }

                if (!_isPlaying)
                {
                    _player.Play();
                    _isPlaying = true;
                }
            }
            catch
            {
                // Ignore media playback errors so desktop UI is never disrupted.
            }
        }

        private static void PausePlayer()
        {
            if (_player == null) return;
            try
            {
                _player.Volume = 0.0;
                _currentVolume = 0.0;
                if (_isPlaying)
                {
                    _player.Pause();
                    _isPlaying = false;
                }
            }
            catch
            {
                // Ignore pause failures.
            }
        }

        private static void OnMediaEnded(object? sender, EventArgs e)
        {
            if (!_initialized || _player == null || !_isPlaying || _mode == FocusAmbienceMode.Off)
            {
                return;
            }

            try
            {
                _player.Position = TimeSpan.Zero;
                _player.Play();
            }
            catch
            {
                // Ignore loop restart failures.
            }
        }

        private static void OnFadeTimerTick(object? sender, EventArgs e)
        {
            if (!_initialized || _player == null)
            {
                _fadeTimer?.Stop();
                return;
            }

            var diff = _targetVolume - _currentVolume;
            if (Math.Abs(diff) <= 0.015)
            {
                _currentVolume = _targetVolume;
                _fadeTimer?.Stop();
            }
            else
            {
                _currentVolume += Math.Sign(diff) * Math.Min(Math.Abs(diff), 0.025);
            }

            try
            {
                _player.Volume = Math.Max(0.0, Math.Min(1.0, _currentVolume));
            }
            catch
            {
                // Ignore volume update failures.
            }

            if (_targetVolume <= 0.001 && _currentVolume <= 0.001)
            {
                PausePlayer();
                _fadeTimer?.Stop();
            }
        }

        private static string EnsureWavFileExists(FocusAmbienceMode mode)
        {
            var path = mode == FocusAmbienceMode.BrownNoise ? BrownWavPath : RainWavPath;
            try
            {
                if (File.Exists(path) && new FileInfo(path).Length > 1024)
                {
                    return path;
                }

                Directory.CreateDirectory(TempAudioDir);
                var samples = mode == FocusAmbienceMode.BrownNoise
                    ? SynthesizeBrownNoise()
                    : SynthesizeSoftRain();
                WritePcmWav(path, samples);
                return path;
            }
            catch
            {
                return string.Empty;
            }
        }

        private static float[] SynthesizeBrownNoise()
        {
            const int count = SampleRate * LoopSeconds;
            const int fadeLen = SampleRate / 4; // 250ms seamless wrap crossfade
            var raw = new float[count + fadeLen];
            var rng = new Random(1337);

            double brown = 0.0;
            double lp = 0.0;
            for (var i = 0; i < raw.Length; i++)
            {
                var white = rng.NextDouble() * 2.0 - 1.0;
                brown = (brown + 0.032 * white) / 1.018;
                brown = Math.Max(-1.0, Math.Min(1.0, brown));
                lp += 0.14 * (brown - lp);
                raw[i] = (float)(lp * 0.85);
            }

            return ApplySeamlessLoopCrossfade(raw, count, fadeLen);
        }

        private static float[] SynthesizeSoftRain()
        {
            const int count = SampleRate * LoopSeconds;
            const int fadeLen = SampleRate / 4;
            var raw = new float[count + fadeLen];
            var rng = new Random(4242);

            // Soft airy pink-ish rain bed (3-stage Paul Kellet approximation)
            double b0 = 0, b1 = 0, b2 = 0, lp = 0;
            for (var i = 0; i < raw.Length; i++)
            {
                var white = rng.NextDouble() * 2.0 - 1.0;
                b0 = 0.99765 * b0 + white * 0.0990460;
                b1 = 0.96300 * b1 + white * 0.2965164;
                b2 = 0.57000 * b2 + white * 1.0526913;
                var pink = (b0 + b1 + b2 + white * 0.1848) * 0.085;
                lp += 0.35 * (pink - lp);
                raw[i] = (float)lp;
            }

            // Gentle distant raindrop pitter-patter impulses
            const int dropCount = 95;
            for (var d = 0; d < dropCount; d++)
            {
                var start = rng.Next(0, raw.Length - 800);
                var freq = 850.0 + rng.NextDouble() * 1450.0;
                var amp = 0.035 + rng.NextDouble() * 0.055;
                var len = 220 + rng.Next(0, 360);
                for (var j = 0; j < len && start + j < raw.Length; j++)
                {
                    var env = Math.Exp(-j / (len * 0.28)) * Math.Sin(Math.PI * Math.Min(1.0, j / 14.0));
                    var tone = Math.Sin(2.0 * Math.PI * freq * j / SampleRate);
                    raw[start + j] += (float)(tone * env * amp);
                }
            }

            return ApplySeamlessLoopCrossfade(raw, count, fadeLen);
        }

        private static float[] ApplySeamlessLoopCrossfade(float[] raw, int count, int fadeLen)
        {
            var output = new float[count];
            Array.Copy(raw, 0, output, 0, count);

            // Blend the tail overflow seamlessly into the start of the buffer
            for (var i = 0; i < fadeLen; i++)
            {
                var t = i / (double)fadeLen;
                var fadeIn = Math.Sin(t * Math.PI * 0.5);
                var fadeOut = Math.Cos(t * Math.PI * 0.5);
                output[i] = (float)(output[i] * fadeIn + raw[count + i] * fadeOut);
            }

            return output;
        }

        private static void WritePcmWav(string path, float[] samples)
        {
            var dataBytes = samples.Length * 2;
            var tmpPath = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var fs = File.Create(tmpPath))
                using (var bw = new BinaryWriter(fs))
                {
                    bw.Write(new[] { 'R', 'I', 'F', 'F' });
                    bw.Write(36 + dataBytes);
                    bw.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
                    bw.Write(16);
                    bw.Write((short)1);
                    bw.Write((short)1);
                    bw.Write(SampleRate);
                    bw.Write(SampleRate * 2);
                    bw.Write((short)2);
                    bw.Write((short)16);
                    bw.Write(new[] { 'd', 'a', 't', 'a' });
                    bw.Write(dataBytes);

                    for (var i = 0; i < samples.Length; i++)
                    {
                        var clamped = Math.Max(-1.0, Math.Min(1.0, samples[i]));
                        bw.Write((short)(clamped * 32767.0));
                    }
                    bw.Flush();
                }

                if (File.Exists(path))
                {
                    File.Delete(path);
                }
                File.Move(tmpPath, path);
            }
            catch
            {
                try
                {
                    if (File.Exists(tmpPath)) File.Delete(tmpPath);
                }
                catch
                {
                    // Ignore temp file cleanup errors.
                }
            }
        }
    }
}
