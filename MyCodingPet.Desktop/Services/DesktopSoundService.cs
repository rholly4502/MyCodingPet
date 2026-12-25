using System;
using System.IO;
using System.Media;

namespace MyCodingPet.Desktop.Services
{
    /// <summary>
    /// Synthesizes lightweight in-memory PCM WAV chimes for optional cozy sound feedback.
    /// Muted automatically when Disabled, SoundEffectsEnabled is false, or Focus Shield is active.
    /// </summary>
    internal static class DesktopSoundService
    {
        private sealed class SoundSlot
        {
            private readonly object _sync = new object();
            private readonly MemoryStream _stream;
            private readonly SoundPlayer _player;

            public SoundSlot(byte[] wavBytes)
            {
                _stream = new MemoryStream(wavBytes, writable: false);
                _player = new SoundPlayer(_stream);
                try
                {
                    _player.Load();
                }
                catch
                {
                    // Device may be unavailable; Play() will ignore errors safely.
                }
            }

            public void Play()
            {
                lock (_sync)
                {
                    try
                    {
                        _stream.Position = 0;
                        _player.Play();
                    }
                    catch
                    {
                        // Ignore audio device errors so desktop UI is never affected.
                    }
                }
            }
        }

        private static readonly SoundSlot PatSound = new SoundSlot(BuildChime(new[] { (660.0, 45), (880.0, 55) }, 0.12));
        private static readonly SoundSlot CoinSound = new SoundSlot(BuildChime(new[] { (988.0, 50), (1318.0, 95) }, 0.13));
        private static readonly SoundSlot LevelUpSound = new SoundSlot(BuildChime(new[] { (523.25, 70), (659.25, 70), (783.99, 70), (1046.5, 140) }, 0.16));
        private static readonly SoundSlot PomodoroSound = new SoundSlot(BuildChime(new[] { (587.33, 90), (739.99, 90), (880.0, 160) }, 0.15));
        private static readonly SoundSlot FocusStartSound = new SoundSlot(BuildChime(new[] { (440.0, 65), (587.33, 105) }, 0.12));
        private static readonly SoundSlot BreakReadySound = new SoundSlot(BuildChime(new[] { (659.25, 75), (523.25, 115) }, 0.11));
        private static readonly SoundSlot BounceSound = new SoundSlot(BuildChime(new[] { (392.0, 40), (587.33, 45), (783.99, 70) }, 0.12));
        private static readonly SoundSlot CatchSound = new SoundSlot(BuildChime(new[] { (783.99, 38), (1174.66, 65) }, 0.13));

        public static void PlayPat() => Play(PatSound);
        public static void PlayCoin() => Play(CoinSound);
        public static void PlayLevelUp() => Play(LevelUpSound);
        public static void PlayPomodoroDone() => Play(PomodoroSound);
        public static void PlayFocusStart() => Play(FocusStartSound);
        public static void PlayBreakReady() => Play(BreakReadySound);
        public static void PlayBounce() => Play(BounceSound);
        public static void PlayCatch() => Play(CatchSound);

        private static void Play(SoundSlot slot)
        {
            var state = DesktopPetStore.State;
            if (!state.Enabled || !state.SoundEffectsEnabled || state.FocusShieldEnabled)
            {
                return;
            }

            slot.Play();
        }

        private static byte[] BuildChime((double FreqHz, int DurationMs)[] notes, double volume)
        {
            const int sampleRate = 22050;
            var totalSamples = 0;
            for (var i = 0; i < notes.Length; i++)
            {
                totalSamples += sampleRate * notes[i].DurationMs / 1000;
            }

            var dataBytes = totalSamples * 2;
            using var ms = new MemoryStream(44 + dataBytes);
            using var bw = new BinaryWriter(ms);

            // RIFF WAV header (16-bit mono PCM)
            bw.Write(new[] { 'R', 'I', 'F', 'F' });
            bw.Write(36 + dataBytes);
            bw.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
            bw.Write(16);
            bw.Write((short)1);
            bw.Write((short)1);
            bw.Write(sampleRate);
            bw.Write(sampleRate * 2);
            bw.Write((short)2);
            bw.Write((short)16);
            bw.Write(new[] { 'd', 'a', 't', 'a' });
            bw.Write(dataBytes);

            for (var n = 0; n < notes.Length; n++)
            {
                var (freq, durMs) = notes[n];
                var count = sampleRate * durMs / 1000;
                for (var i = 0; i < count; i++)
                {
                    var t = i / (double)sampleRate;
                    var env = Math.Sin(Math.PI * i / count);
                    var sample = Math.Sin(2.0 * Math.PI * freq * t) * env * volume;
                    var pcm = (short)Math.Max(short.MinValue, Math.Min(short.MaxValue, sample * 32767.0));
                    bw.Write(pcm);
                }
            }

            bw.Flush();
            return ms.ToArray();
        }
    }
}
