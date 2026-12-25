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
        CozyFireplace = 3,
        SoftLoFiHum = 4,
    }

    /// <summary>
    /// Procedural zero-NuGet Focus ambience engine (Brown Noise, Soft Rain, Cozy Fireplace, Soft Lo-Fi Hum)
    /// with seamless 4-second looping PCM WAV synthesis, persisted volume slider, and adaptive volume fading
    /// across Focus/Break/Shield states. Uses WPF MediaPlayer so DesktopSoundService's SoundPlayer chimes mix cleanly on top.
    /// </summary>
    internal static class FocusAmbienceService
    {
        private const int SampleRate = 22050;
        private const int LoopSeconds = 4;

        private static readonly string TempAudioDir = Path.Combine(Path.GetTempPath(), "MyCodingPet");
        private static readonly string BrownWavPath = Path.Combine(TempAudioDir, "ambience_brown.wav");
        private static readonly string RainWavPath = Path.Combine(TempAudioDir, "ambience_rain.wav");
        private static readonly string FireplaceWavPath = Path.Combine(TempAudioDir, "ambience_fireplace.wav");
        private static readonly string LoFiWavPath = Path.Combine(TempAudioDir, "ambience_lofi.wav");

        private static MediaPlayer? _player;
        private static MediaPlayer? _secondaryPlayer;
        private static DispatcherTimer? _fadeTimer;
        private static FocusAmbienceMode _mode = FocusAmbienceMode.Off;
        private static FocusAmbienceMode _loadedTrack = FocusAmbienceMode.Off;
        private static FocusAmbienceMode _secondaryMode = FocusAmbienceMode.Off;
        private static FocusAmbienceMode _secondaryLoadedTrack = FocusAmbienceMode.Off;
        private static int _volumePercent = 22;
        private static int _secondaryVolumePercent = 16;
        private static double _currentVolume;
        private static double _targetVolume;
        private static double _secondaryCurrentVolume;
        private static double _secondaryTargetVolume;
        private static bool _isPlaying;
        private static bool _secondaryIsPlaying;
        private static bool _initialized;

        public static FocusAmbienceMode Mode => _mode;
        public static FocusAmbienceMode SecondaryMode => _secondaryMode;
        public static int VolumePercent => _volumePercent;
        public static int SecondaryVolumePercent => _secondaryVolumePercent;

        public static string FormatModeLabel(FocusAmbienceMode mode) => mode switch
        {
            FocusAmbienceMode.BrownNoise => "Brown Noise",
            FocusAmbienceMode.SoftRain => "Soft Rain",
            FocusAmbienceMode.CozyFireplace => "Fireplace",
            FocusAmbienceMode.SoftLoFiHum => "Lo-Fi Hum",
            _ => "OFF",
        };

        public static string ModeLabel => FormatModeLabel(_mode);
        public static string SecondaryModeLabel => FormatModeLabel(_secondaryMode);

        public static event EventHandler? ModeChanged;

        public static void Initialize()
        {
            if (_initialized) return;
            _initialized = true;

            _volumePercent = Math.Max(5, Math.Min(100, DesktopPetStore.State.DesktopAmbienceVolume));
            var savedMode = DesktopPetStore.State.DesktopAmbienceMode;
            _mode = Enum.IsDefined(typeof(FocusAmbienceMode), savedMode)
                ? (FocusAmbienceMode)savedMode
                : FocusAmbienceMode.Off;

            _secondaryVolumePercent = Math.Max(5, Math.Min(100, DesktopPetStore.State.DesktopSecondaryAmbienceVolume));
            var savedSecMode = DesktopPetStore.State.DesktopSecondaryAmbienceMode;
            _secondaryMode = Enum.IsDefined(typeof(FocusAmbienceMode), savedSecMode)
                ? (FocusAmbienceMode)savedSecMode
                : FocusAmbienceMode.Off;

            _fadeTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
            _fadeTimer.Tick += OnFadeTimerTick;

            DesktopPetStore.Changed += OnStoreChanged;
            DesktopPetStore.FocusStateChanged += OnFocusStateChanged;

            if (_mode != FocusAmbienceMode.Off || _secondaryMode != FocusAmbienceMode.Off)
            {
                UpdatePlaybackAndTargetVolume(forceTrackReload: true);
            }
        }

        public static FocusAmbienceMode CycleMode()
        {
            var next = _mode switch
            {
                FocusAmbienceMode.Off => FocusAmbienceMode.BrownNoise,
                FocusAmbienceMode.BrownNoise => FocusAmbienceMode.SoftRain,
                FocusAmbienceMode.SoftRain => FocusAmbienceMode.CozyFireplace,
                FocusAmbienceMode.CozyFireplace => FocusAmbienceMode.SoftLoFiHum,
                _ => FocusAmbienceMode.Off,
            };
            SetMode(next);
            return next;
        }

        public static FocusAmbienceMode CycleSecondaryMode()
        {
            var next = _secondaryMode switch
            {
                FocusAmbienceMode.Off => FocusAmbienceMode.CozyFireplace,
                FocusAmbienceMode.CozyFireplace => FocusAmbienceMode.SoftRain,
                FocusAmbienceMode.SoftRain => FocusAmbienceMode.BrownNoise,
                FocusAmbienceMode.BrownNoise => FocusAmbienceMode.SoftLoFiHum,
                _ => FocusAmbienceMode.Off,
            };
            SetSecondaryMode(next);
            return next;
        }

        public static void SetMode(FocusAmbienceMode mode)
        {
            if (!_initialized) Initialize();
            if (_mode == mode) return;

            _mode = mode;
            if (DesktopPetStore.State.DesktopAmbienceMode != (int)mode)
            {
                DesktopPetStore.Mutate(s => s.DesktopAmbienceMode = (int)mode);
            }
            UpdatePlaybackAndTargetVolume(forceTrackReload: true);
            ModeChanged?.Invoke(null, EventArgs.Empty);
        }

        public static void SetSecondaryMode(FocusAmbienceMode mode)
        {
            if (!_initialized) Initialize();
            if (_secondaryMode == mode) return;

            _secondaryMode = mode;
            if (DesktopPetStore.State.DesktopSecondaryAmbienceMode != (int)mode)
            {
                DesktopPetStore.Mutate(s => s.DesktopSecondaryAmbienceMode = (int)mode);
            }
            UpdatePlaybackAndTargetVolume(forceTrackReload: true);
            ModeChanged?.Invoke(null, EventArgs.Empty);
        }

        public static void SetVolumePercent(int percent)
        {
            if (!_initialized) Initialize();
            var clamped = Math.Max(5, Math.Min(100, percent));
            if (_volumePercent == clamped) return;

            _volumePercent = clamped;
            if (DesktopPetStore.State.DesktopAmbienceVolume != clamped)
            {
                DesktopPetStore.Mutate(s => s.DesktopAmbienceVolume = clamped);
            }
            UpdatePlaybackAndTargetVolume(forceTrackReload: false);
            ModeChanged?.Invoke(null, EventArgs.Empty);
        }

        public static void SetSecondaryVolumePercent(int percent)
        {
            if (!_initialized) Initialize();
            var clamped = Math.Max(5, Math.Min(100, percent));
            if (_secondaryVolumePercent == clamped) return;

            _secondaryVolumePercent = clamped;
            if (DesktopPetStore.State.DesktopSecondaryAmbienceVolume != clamped)
            {
                DesktopPetStore.Mutate(s => s.DesktopSecondaryAmbienceVolume = clamped);
            }
            UpdatePlaybackAndTargetVolume(forceTrackReload: false);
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

            if (_secondaryPlayer != null)
            {
                try
                {
                    _secondaryPlayer.MediaEnded -= OnSecondaryMediaEnded;
                    _secondaryPlayer.Stop();
                    _secondaryPlayer.Close();
                }
                catch
                {
                    // Ignore audio teardown errors during shutdown.
                }
                _secondaryPlayer = null;
            }

            _mode = FocusAmbienceMode.Off;
            _loadedTrack = FocusAmbienceMode.Off;
            _secondaryMode = FocusAmbienceMode.Off;
            _secondaryLoadedTrack = FocusAmbienceMode.Off;
            _currentVolume = 0.0;
            _targetVolume = 0.0;
            _secondaryCurrentVolume = 0.0;
            _secondaryTargetVolume = 0.0;
            _isPlaying = false;
            _secondaryIsPlaying = false;
        }

        private static void OnStoreChanged(object? sender, EventArgs e)
        {
            if (!_initialized) return;
            var state = DesktopPetStore.State;
            var desiredMode = Enum.IsDefined(typeof(FocusAmbienceMode), state.DesktopAmbienceMode)
                ? (FocusAmbienceMode)state.DesktopAmbienceMode
                : FocusAmbienceMode.Off;
            var desiredSecMode = Enum.IsDefined(typeof(FocusAmbienceMode), state.DesktopSecondaryAmbienceMode)
                ? (FocusAmbienceMode)state.DesktopSecondaryAmbienceMode
                : FocusAmbienceMode.Off;

            var trackChanged = desiredMode != _mode || desiredSecMode != _secondaryMode;
            _mode = desiredMode;
            _secondaryMode = desiredSecMode;
            _volumePercent = Math.Max(5, Math.Min(100, state.DesktopAmbienceVolume));
            _secondaryVolumePercent = Math.Max(5, Math.Min(100, state.DesktopSecondaryAmbienceVolume));

            UpdatePlaybackAndTargetVolume(forceTrackReload: trackChanged);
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
            var isFocusActive = phase == FocusPhase.Focusing || phase == FocusPhase.Overtime;

            var muted = _mode == FocusAmbienceMode.Off ||
                        !state.Enabled ||
                        state.FocusShieldEnabled;
            var focusVol = _volumePercent / 100.0;
            _targetVolume = muted ? 0.0 : (isFocusActive ? focusVol : focusVol * 0.28);

            var secMuted = _secondaryMode == FocusAmbienceMode.Off ||
                           !state.Enabled ||
                           state.FocusShieldEnabled;
            var secVol = _secondaryVolumePercent / 100.0;
            _secondaryTargetVolume = secMuted ? 0.0 : (isFocusActive ? secVol : secVol * 0.28);

            if (!muted)
            {
                EnsureTrackLoadedAndPlaying(forceTrackReload);
            }
            if (!secMuted)
            {
                EnsureSecondaryTrackLoadedAndPlaying(forceTrackReload);
            }

            if (Math.Abs(_currentVolume - _targetVolume) > 0.002 ||
                Math.Abs(_secondaryCurrentVolume - _secondaryTargetVolume) > 0.002)
            {
                _fadeTimer?.Start();
            }
            else
            {
                if (muted && _isPlaying) PausePlayer();
                if (secMuted && _secondaryIsPlaying) PauseSecondaryPlayer();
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

        private static void EnsureSecondaryTrackLoadedAndPlaying(bool forceReload)
        {
            try
            {
                var path = EnsureWavFileExists(_secondaryMode);
                if (string.IsNullOrEmpty(path)) return;

                if (_secondaryPlayer == null)
                {
                    _secondaryPlayer = new MediaPlayer();
                    _secondaryPlayer.MediaEnded += OnSecondaryMediaEnded;
                    _secondaryPlayer.Volume = 0.0;
                    _secondaryCurrentVolume = 0.0;
                }

                if (forceReload || _secondaryLoadedTrack != _secondaryMode)
                {
                    _secondaryPlayer.Stop();
                    _secondaryPlayer.Open(new Uri(path, UriKind.Absolute));
                    _secondaryPlayer.Position = TimeSpan.Zero;
                    _secondaryPlayer.Volume = _secondaryCurrentVolume;
                    _secondaryLoadedTrack = _secondaryMode;
                    _secondaryIsPlaying = false;
                }

                if (!_secondaryIsPlaying)
                {
                    _secondaryPlayer.Play();
                    _secondaryIsPlaying = true;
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

        private static void PauseSecondaryPlayer()
        {
            if (_secondaryPlayer == null) return;
            try
            {
                _secondaryPlayer.Volume = 0.0;
                _secondaryCurrentVolume = 0.0;
                if (_secondaryIsPlaying)
                {
                    _secondaryPlayer.Pause();
                    _secondaryIsPlaying = false;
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

        private static void OnSecondaryMediaEnded(object? sender, EventArgs e)
        {
            if (!_initialized || _secondaryPlayer == null || !_secondaryIsPlaying || _secondaryMode == FocusAmbienceMode.Off)
            {
                return;
            }

            try
            {
                _secondaryPlayer.Position = TimeSpan.Zero;
                _secondaryPlayer.Play();
            }
            catch
            {
                // Ignore loop restart failures.
            }
        }

        private static void OnFadeTimerTick(object? sender, EventArgs e)
        {
            if (!_initialized)
            {
                _fadeTimer?.Stop();
                return;
            }

            var settled = true;

            if (_player != null)
            {
                var diff = _targetVolume - _currentVolume;
                if (Math.Abs(diff) <= 0.015)
                {
                    _currentVolume = _targetVolume;
                }
                else
                {
                    _currentVolume += Math.Sign(diff) * Math.Min(Math.Abs(diff), 0.025);
                    settled = false;
                }

                try { _player.Volume = Math.Max(0.0, Math.Min(1.0, _currentVolume)); } catch { }
                if (_targetVolume <= 0.001 && _currentVolume <= 0.001)
                {
                    PausePlayer();
                }
            }

            if (_secondaryPlayer != null)
            {
                var diff2 = _secondaryTargetVolume - _secondaryCurrentVolume;
                if (Math.Abs(diff2) <= 0.015)
                {
                    _secondaryCurrentVolume = _secondaryTargetVolume;
                }
                else
                {
                    _secondaryCurrentVolume += Math.Sign(diff2) * Math.Min(Math.Abs(diff2), 0.025);
                    settled = false;
                }

                try { _secondaryPlayer.Volume = Math.Max(0.0, Math.Min(1.0, _secondaryCurrentVolume)); } catch { }
                if (_secondaryTargetVolume <= 0.001 && _secondaryCurrentVolume <= 0.001)
                {
                    PauseSecondaryPlayer();
                }
            }

            if (settled)
            {
                _fadeTimer?.Stop();
            }
        }

        private static string EnsureWavFileExists(FocusAmbienceMode mode)
        {
            var path = mode switch
            {
                FocusAmbienceMode.BrownNoise => BrownWavPath,
                FocusAmbienceMode.SoftRain => RainWavPath,
                FocusAmbienceMode.CozyFireplace => FireplaceWavPath,
                FocusAmbienceMode.SoftLoFiHum => LoFiWavPath,
                _ => string.Empty,
            };
            if (string.IsNullOrEmpty(path)) return string.Empty;

            try
            {
                if (File.Exists(path) && new FileInfo(path).Length > 1024)
                {
                    return path;
                }

                Directory.CreateDirectory(TempAudioDir);
                var samples = mode switch
                {
                    FocusAmbienceMode.BrownNoise => SynthesizeBrownNoise(),
                    FocusAmbienceMode.SoftRain => SynthesizeSoftRain(),
                    FocusAmbienceMode.CozyFireplace => SynthesizeCozyFireplace(),
                    FocusAmbienceMode.SoftLoFiHum => SynthesizeSoftLoFiHum(),
                    _ => Array.Empty<float>(),
                };
                if (samples.Length == 0) return string.Empty;
                WritePcmWav(path, samples);
                return path;
            }
            catch
            {
                return string.Empty;
            }
        }

        private static float[] SynthesizeCozyFireplace()
        {
            const int count = SampleRate * LoopSeconds;
            const int fadeLen = SampleRate / 4;
            var raw = new float[count + fadeLen];
            var rng = new Random(7711);

            double rumble = 0.0, lp = 0.0;
            for (var i = 0; i < raw.Length; i++)
            {
                var white = rng.NextDouble() * 2.0 - 1.0;
                rumble = (rumble + 0.025 * white) / 1.015;
                lp += 0.07 * (rumble - lp);
                var swell = 0.72 + 0.28 * Math.Sin(2.0 * Math.PI * i / count);
                raw[i] = (float)(lp * 0.95 * swell);
            }

            // Gentle wood crackles
            for (var c = 0; c < 48; c++)
            {
                var start = rng.Next(0, raw.Length - 420);
                var len = 70 + rng.Next(0, 180);
                var amp = 0.14 + rng.NextDouble() * 0.18;
                for (var j = 0; j < len && start + j < raw.Length; j++)
                {
                    var env = Math.Exp(-j / (len * 0.18));
                    var pop = (rng.NextDouble() * 2.0 - 1.0) * env * amp;
                    raw[start + j] += (float)pop;
                }
            }

            return ApplySeamlessLoopCrossfade(raw, count, fadeLen);
        }

        private static float[] SynthesizeSoftLoFiHum()
        {
            const int count = SampleRate * LoopSeconds;
            const int fadeLen = SampleRate / 4;
            var raw = new float[count + fadeLen];
            var freqs = new[] { 130.81, 164.81, 196.00, 246.94 }; // Warm Cmaj7 pad

            for (var i = 0; i < raw.Length; i++)
            {
                var t = i / (double)SampleRate;
                var breath = 0.68 + 0.32 * Math.Sin(2.0 * Math.PI * t / LoopSeconds);
                double sum = 0.0;
                for (var f = 0; f < freqs.Length; f++)
                {
                    var wobble = 1.0 + 0.002 * Math.Sin(2.0 * Math.PI * (0.25 + f * 0.07) * t);
                    sum += Math.Sin(2.0 * Math.PI * freqs[f] * wobble * t) * (f == 0 ? 0.38 : 0.20);
                }
                raw[i] = (float)(sum * breath * 0.24);
            }

            return ApplySeamlessLoopCrossfade(raw, count, fadeLen);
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
