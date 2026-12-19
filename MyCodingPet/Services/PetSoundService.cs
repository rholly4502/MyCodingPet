using System;
using System.IO;
using System.Media;

namespace MyCodingPet.Services
{
    /// <summary>
    /// Synthesizes ultra-lightweight in-memory PCM WAV chimes for optional cozy sound feedback (default OFF).
    /// Muted automatically when Disabled or Focus Shield is active.
    /// </summary>
    internal static class PetSoundService
    {
        private static readonly byte[] PatWav = BuildChime(new[] { (660.0, 45), (880.0, 55) }, 0.12);
        private static readonly byte[] CoinWav = BuildChime(new[] { (988.0, 50), (1318.0, 95) }, 0.13);
        private static readonly byte[] BuildSuccessWav = BuildChime(new[] { (523.25, 65), (659.25, 65), (783.99, 110) }, 0.14);
        private static readonly byte[] LevelUpWav = BuildChime(new[] { (523.25, 70), (659.25, 70), (783.99, 70), (1046.5, 140) }, 0.16);
        private static readonly byte[] PomodoroWav = BuildChime(new[] { (587.33, 90), (739.99, 90), (880.0, 160) }, 0.15);
        private static readonly byte[] FocusStartWav = BuildChime(new[] { (440.0, 65), (587.33, 105) }, 0.12);
        private static readonly byte[] BreakReadyWav = BuildChime(new[] { (659.25, 75), (523.25, 115) }, 0.11);

        public static void PlayPat() => Play(PatWav);
        public static void PlayCoin() => Play(CoinWav);
        public static void PlayBuildSuccess() => Play(BuildSuccessWav);
        public static void PlayLevelUp() => Play(LevelUpWav);
        public static void PlayPomodoroDone() => Play(PomodoroWav);
        public static void PlayFocusStart() => Play(FocusStartWav);
        public static void PlayBreakReady() => Play(BreakReadyWav);

        private static void Play(byte[] wavBytes)
        {
            if (!PetStore.State.Enabled || !PetStore.State.SoundEffectsEnabled || PetStore.State.FocusShieldEnabled)
            {
                return;
            }

            try
            {
                using var ms = new MemoryStream(wavBytes, writable: false);
                using var player = new SoundPlayer(ms);
                player.Play();
            }
            catch
            {
                // Ignore audio device errors so VS UI is never affected.
            }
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
