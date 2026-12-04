using System;
using System.Collections.Generic;
using System.IO;
using System.Media;

namespace JUMP_and_RUN
{
    internal enum GameSound { Jump, Dash, Coin, PowerUp, Checkpoint, Death, Success }

    internal static class GameAudio
    {
        private sealed class Clip : IDisposable
        {
            private readonly MemoryStream _stream;
            internal readonly SoundPlayer Player;
            internal Clip(byte[] wave)
            {
                _stream = new MemoryStream(wave, false);
                Player = new SoundPlayer(_stream);
                Player.Load();
            }
            public void Dispose() { Player.Dispose(); _stream.Dispose(); }
        }

        private static readonly Dictionary<GameSound, Clip> Clips = new Dictionary<GameSound, Clip>();
        private static readonly Dictionary<GameSound, long> LastPlayed = new Dictionary<GameSound, long>();
        private static int _cachedVolume = -1;
        internal static bool SuppressPlayback { get; set; }

        internal static void Prepare(int? volumeOverride = null)
        {
            int volume = Math.Max(0, Math.Min(100, volumeOverride ?? AppSettings.Volume));
            if (SuppressPlayback || volume == 0 || _cachedVolume == volume) return;
            Dispose();
            _cachedVolume = volume;
            foreach (GameSound sound in Enum.GetValues(typeof(GameSound)))
            {
                try { Clips.Add(sound, new Clip(CreateWave(sound, volume))); }
                catch { /* Ein fehlendes Audiogerät darf den Spielstart nicht verhindern. */ }
            }
        }

        internal static void Play(GameSound sound, int? volumeOverride = null)
        {
            int volume = Math.Max(0, Math.Min(100, volumeOverride ?? AppSettings.Volume));
            if (SuppressPlayback || volume == 0) return;
            long now = System.Diagnostics.Stopwatch.GetTimestamp();
            if (LastPlayed.TryGetValue(sound, out long previous)
                && (now - previous) / (double)System.Diagnostics.Stopwatch.Frequency < 0.045) return;
            LastPlayed[sound] = now;
            try
            {
                if (_cachedVolume != volume) Prepare(volume);
                if (Clips.TryGetValue(sound, out Clip clip)) clip.Player.Play();
            }
            catch
            {
                // Fehlende Audiogeräte dürfen einen laufenden Run nicht unterbrechen.
            }
        }

        private static byte[] CreateWave(GameSound sound, int volume)
        {
            double start = 440, end = 660, duration = 0.12;
            switch (sound)
            {
                case GameSound.Dash: start = 260; end = 110; duration = 0.09; break;
                case GameSound.Coin: start = 1000; end = 1500; duration = 0.09; break;
                case GameSound.PowerUp: start = 500; end = 1100; duration = 0.18; break;
                case GameSound.Checkpoint: start = 700; end = 1000; duration = 0.20; break;
                case GameSound.Death: start = 360; end = 90; duration = 0.24; break;
                case GameSound.Success: start = 660; end = 1320; duration = 0.22; break;
            }
            const int sampleRate = 22050;
            int count = (int)(duration * sampleRate);
            using (var stream = new MemoryStream(44 + count * 2))
            using (var writer = new BinaryWriter(stream))
            {
                writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); writer.Write(36 + count * 2);
                writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); writer.Write(16);
                writer.Write((short)1); writer.Write((short)1); writer.Write(sampleRate); writer.Write(sampleRate * 2);
                writer.Write((short)2); writer.Write((short)16);
                writer.Write(System.Text.Encoding.ASCII.GetBytes("data")); writer.Write(count * 2);
                double phase = 0;
                double gain = Math.Max(0, Math.Min(100, volume)) / 100.0 * 0.18 * short.MaxValue;
                for (int i = 0; i < count; i++)
                {
                    double t = i / (double)(count - 1);
                    phase += 2 * Math.PI * (start + (end - start) * t) / sampleRate;
                    double envelope = Math.Sin(Math.PI * t);
                    writer.Write((short)(Math.Sin(phase) * envelope * gain));
                }
                return stream.ToArray();
            }
        }

        internal static void Dispose()
        {
            foreach (var clip in Clips.Values) clip.Dispose();
            Clips.Clear();
            _cachedVolume = -1;
        }
    }
}
