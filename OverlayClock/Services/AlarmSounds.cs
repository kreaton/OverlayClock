using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Media;
using System.Windows.Media;

namespace OverlayClock.Services
{
    /// <summary>The built-in alarm sounds. They are computed here, so the app ships no audio files.</summary>
    public static class AlarmSounds
    {
        public const string Silent = "Silent";
        public const string Default = "Classic beep";

        private const int Rate = 44100;

        // Each entry renders one pass of a sound that is then played in a loop
        private static readonly Dictionary<string, Func<double[]>> Sounds = new()
        {
            [Default] = () => Mix(0.8, Tone(0, 1000, 0.25)),
            ["Digital watch"] = () => Mix(1.0, Enumerable.Range(0, 4).Select(i => Tone(i * 0.125, 2048, 0.07)).ToArray()),
            ["Bell"] = () => Mix(2.4, Struck(0, 660, 0.55, 1, 0.6), Struck(0, 660 * 2.0, 0.4, 1, 0.4),
                                      Struck(0, 660 * 2.76, 0.25, 1, 0.3), Struck(0, 660 * 5.4, 0.12, 1, 0.12)),
            ["Chime"] = () => Mix(2.6, Struck(0, 659.26, 0.5, 2, 0.6), Struck(0.55, 523.25, 0.5, 2, 0.8)),
            ["Marimba"] = () => Mix(1.8, new[] { 523.25, 659.26, 783.99, 1046.5, 783.99, 659.26 }
                                      .Select((f, i) => Struck(i * 0.17, f, 0.14, 4, 0.7)).ToArray()),
            ["Gong"] = () => Mix(4.5, Struck(0, 110, 1.6, 1, 0.6), Struck(0, 163, 1.3, 1, 0.45), Struck(0, 224, 1.0, 1, 0.4),
                                      Struck(0, 311, 0.7, 1, 0.3), Struck(0, 437, 0.4, 1, 0.2)),
            ["Gentle rise"] = () => Mix(4.0, new[] { 392.0, 493.88, 587.33, 783.99 }
                                      .Select((f, i) => Swell(i * 0.7, f, 1.5, 0.45)).ToArray()),
            ["Kitchen timer"] = () => Mix(1.6, Enumerable.Range(0, 22)
                                      .Select(i => Struck(i * 0.045, i % 2 == 0 ? 2350 : 2790, 0.05, 1, 0.6)).ToArray()),
            ["Cuckoo"] = () => Mix(1.6, Swell(0, 783.99, 0.28, 0.8), Swell(0.36, 622.25, 0.5, 0.8)),
        };

        public static IEnumerable<string> Names => Sounds.Keys.Append(Silent);

        /// <summary>True for a sound file's path, false for a built-in sound.</summary>
        public static bool IsFile(string sound) => Path.IsPathFullyQualified(sound);

        /// <summary>Renders a built-in sound as a WAV file in memory. An unknown name gives the default sound.</summary>
        internal static byte[] RenderWav(string name, double volume)
        {
            var samples = Sounds.GetValueOrDefault(name, Sounds[Default])();
            double peak = samples.Max(Math.Abs);
            double gain = 0.8 * short.MaxValue * Math.Clamp(volume, 0, 1) / peak;

            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream);
            int dataSize = samples.Length * 2;
            writer.Write("RIFF"u8); writer.Write(36 + dataSize); writer.Write("WAVE"u8);
            writer.Write("fmt "u8); writer.Write(16);
            writer.Write((short)1); writer.Write((short)1);       // PCM, mono
            writer.Write(Rate); writer.Write(Rate * 2);
            writer.Write((short)2); writer.Write((short)16);
            writer.Write("data"u8); writer.Write(dataSize);
            foreach (double sample in samples) writer.Write((short)(sample * gain));
            writer.Flush();
            return stream.ToArray();
        }

        // ── Synthesis ──────────────────────────────────────────────────────────
        private readonly record struct Note(double Start, double Length, Func<double, double> Sample);

        /// <summary>A steady beep with 5 ms fades, so it doesn't click.</summary>
        private static Note Tone(double start, double frequency, double length) => new(start, length, t =>
            Sine(frequency, t) * Math.Min(1, Math.Min(t, length - t) / 0.005));

        /// <summary>A struck bar or bell: starts loud and dies away, with <paramref name="overtone"/> times the pitch on top.</summary>
        private static Note Struck(double start, double frequency, double decay, double overtone, double level) =>
            new(start, decay * 6, t =>
                level * Math.Min(1, t / 0.003) * Math.Exp(-t / decay)
                * (Sine(frequency, t) + (overtone > 1 ? 0.3 * Math.Exp(-t / decay * 2) * Sine(frequency * overtone, t) : 0)));

        /// <summary>A soft, flute-like note that swells and fades.</summary>
        private static Note Swell(double start, double frequency, double length, double level) => new(start, length, t =>
            level * Math.Pow(Math.Sin(Math.PI * t / length), 0.7) * (Sine(frequency, t) + 0.15 * Sine(frequency * 2, t)));

        private static double Sine(double frequency, double t) => Math.Sin(2 * Math.PI * frequency * t);

        private static double[] Mix(double seconds, params Note[] notes)
        {
            var samples = new double[(int)(seconds * Rate)];
            foreach (var note in notes)
            {
                int first = (int)(note.Start * Rate);
                int count = Math.Min((int)(note.Length * Rate), samples.Length - first);
                for (int i = 0; i < count; i++)
                    samples[first + i] += note.Sample((double)i / Rate);
            }

            // Fade the last 20 ms, so a tail that is cut off by the loop doesn't click
            int fade = Rate / 50;
            for (int i = 0; i < fade; i++)
                samples[^(i + 1)] *= (double)i / fade;
            return samples;
        }
    }

    /// <summary>Loops one alarm sound at a time. Use it from the UI thread.</summary>
    public sealed class AlarmPlayer
    {
        private SoundPlayer? _builtIn;
        private MediaPlayer? _file;

        public void Play(string sound, double volume)
        {
            Stop();
            if (sound == AlarmSounds.Silent) return;

            if (AlarmSounds.IsFile(sound) && File.Exists(sound))
            {
                var player = _file = new MediaPlayer { Volume = Math.Clamp(volume, 0, 1) };
                player.MediaEnded += (_, _) => { player.Position = TimeSpan.Zero; player.Play(); };
                player.MediaFailed += (_, _) =>
                {
                    // An alarm must be heard, so an unplayable file falls back to a built-in sound
                    if (_file == player) Play(AlarmSounds.Default, volume);
                };
                player.Open(new Uri(sound));
                player.Play();
                return;
            }

            try
            {
                _builtIn = new SoundPlayer(new MemoryStream(AlarmSounds.RenderWav(sound, volume)));
                _builtIn.PlayLooping();
            }
            catch (InvalidOperationException)
            {
                // Can't be played; the toast and the flashing face still show the alarm
            }
        }

        public void Stop()
        {
            _builtIn?.Stop();
            _builtIn?.Dispose();
            _builtIn = null;

            var file = _file;
            _file = null;
            file?.Close();
        }
    }
}
