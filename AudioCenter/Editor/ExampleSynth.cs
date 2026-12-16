using System;
using System.Collections.Generic;
using System.IO;

namespace AudioCenter.Editing
{
    /// <summary>
    /// Makes every example sound and piece of music from maths, so the package carries no audio files
    /// and nobody has to think about licences.
    /// </summary>
    internal static class ExampleSynth
    {
        public const int Rate = 44100;
        const double Tau = Math.PI * 2;

        /// <summary>Mono or interleaved stereo samples.</summary>
        public sealed class Sound
        {
            public float[] data;
            public int channels = 1;
        }

        public static Dictionary<string, Sound> All()
        {
            var all = new Dictionary<string, Sound>();
            for (int i = 1; i <= 4; i++)
            {
                all[$"step_grass_{i:00}"] = Grass(i);
                all[$"step_stone_{i:00}"] = Stone(i);
                all[$"step_wood_{i:00}"] = Wood(i);
            }
            for (int i = 1; i <= 3; i++)
            {
                all[$"hit_{i:00}"] = Hit(i);
                all[$"explosion_{i:00}"] = Explosion(i);
                all[$"bird_{i:00}"] = Bird(i);
                all[$"drip_{i:00}"] = Drip(i);
            }
            all["coin"] = Coin();
            all["ui_click"] = Blip(880, 0.05, 0.4);
            all["ui_hover"] = Blip(1320, 0.03, 0.15);
            all["fire_loop"] = Fire();
            all["wind_loop"] = Wind();
            all["voice_fire"] = Voice(1, "aeoiaeu", 118);
            all["voice_cave"] = Voice(2, "oaeiou", 112);
            all["voice_fight"] = Voice(3, "iaoeai", 126);
            all["stinger"] = Stinger();
            CalmTrack(all);
            BattleTrack(all);
            return all;
        }

        // ---------- Tools ----------

        static float[] Make(double seconds) => new float[(int)(seconds * Rate)];

        static Sound Finish(float[] data, double peak, int channels = 1, bool fadeEdges = true)
        {
            float max = 1e-6f;
            foreach (float s in data) max = Math.Max(max, Math.Abs(s));
            float gain = (float)(peak / max);
            for (int i = 0; i < data.Length; i++) data[i] *= gain;
            // A few milliseconds at each end, so nothing clicks.
            int edge = fadeEdges ? Math.Min(data.Length / 4, 64 * channels) : 0;
            for (int i = 0; i < edge; i++) { data[i] *= i / (float)edge; data[data.Length - 1 - i] *= i / (float)edge; }
            return new Sound { data = data, channels = channels };
        }

        /// <summary>A resonant filter. Returns the low, band or high part.</summary>
        sealed class Filter
        {
            double low, band;
            public double High { get; private set; }
            public double Band => band;
            public double Low(double x, double hz, double damp = 1.0)
            {
                double f = 2 * Math.Sin(Math.PI * Math.Min(hz, Rate / 6.5) / Rate);
                low += f * band;
                High = x - low - damp * band;
                band += f * High;
                return low;
            }
        }

        static double Noise(Random r) => r.NextDouble() * 2 - 1;
        static double Decay(double t, double seconds) => t < 0 ? 0 : Math.Exp(-t * 5 / seconds);
        static double Saw(double phase) => 2 * (phase - Math.Floor(phase + 0.5));
        static double Hz(int midi) => 440 * Math.Pow(2, (midi - 69) / 12.0);

        // ---------- One-shots ----------

        static Sound Grass(int seed)
        {
            var r = new Random(seed);
            var d = Make(0.22);
            Filter a = new Filter(), b = new Filter();
            double centre = 1700 + r.NextDouble() * 900, second = 0.05 + r.NextDouble() * 0.03;
            for (int i = 0; i < d.Length; i++)
            {
                double t = (double)i / Rate, n = Noise(r);
                // Two rustles: heel, then toe. Uneven, like leaves.
                double env = Decay(t, 0.09) + 0.8 * Decay(t - second, 0.12);
                a.Low(n * (r.NextDouble() < 0.5 ? 1 : 0.3), centre, 0.9);
                d[i] = (float)(a.Band * env + b.Low(n, 180) * Decay(t, 0.05) * 1.2);
            }
            return Finish(d, 0.4);
        }

        static Sound Stone(int seed)
        {
            var r = new Random(seed + 20);
            var d = Make(0.16);
            var f = new Filter();
            double tone = 1500 + r.NextDouble() * 500;
            for (int i = 0; i < d.Length; i++)
            {
                double t = (double)i / Rate;
                f.Low(Noise(r), tone * 1.6, 0.6);
                d[i] = (float)(f.Band * Decay(t, 0.035) + 0.35 * Math.Sin(Tau * tone * t) * Decay(t, 0.02) +
                    0.8 * Math.Sin(Tau * 130 * t) * Decay(t, 0.05) + f.High * 0.12 * Decay(t - 0.03, 0.07));
            }
            return Finish(d, 0.5);
        }

        static Sound Wood(int seed)
        {
            var r = new Random(seed + 40);
            var d = Make(0.24);
            double tune = 0.92 + r.NextDouble() * 0.16;
            var f = new Filter();
            for (int i = 0; i < d.Length; i++)
            {
                double t = (double)i / Rate;
                d[i] = (float)(Math.Sin(Tau * 142 * tune * t) * Decay(t, 0.16) + 0.6 * Math.Sin(Tau * 265 * tune * t) * Decay(t, 0.1) +
                    0.3 * Math.Sin(Tau * 610 * tune * t) * Decay(t, 0.05) + 0.6 * f.Low(Noise(r), 2200) * Decay(t, 0.02));
            }
            return Finish(d, 0.5);
        }

        static Sound Hit(int seed)
        {
            var r = new Random(seed + 60);
            var d = Make(0.35);
            var f = new Filter();
            double phase = 0, start = 190 + r.NextDouble() * 60;
            for (int i = 0; i < d.Length; i++)
            {
                double t = (double)i / Rate;
                phase += (70 + start * Math.Exp(-t * 30)) / Rate;
                d[i] = (float)(Math.Sin(Tau * phase) * Decay(t, 0.22) + 0.7 * f.Low(Noise(r), 1400) * Decay(t, 0.05));
            }
            return Finish(d, 0.7);
        }

        static Sound Explosion(int seed)
        {
            var r = new Random(seed + 80);
            var d = Make(1.8);
            Filter a = new Filter(), b = new Filter();
            double phase = 0, lumps = 0;
            for (int i = 0; i < d.Length; i++)
            {
                double t = (double)i / Rate;
                if (r.NextDouble() < 12.0 / Rate) lumps = 0.6 + r.NextDouble();
                lumps *= 0.9996;
                phase += (32 + 70 * Math.Exp(-t * 9)) / Rate;
                double body = a.Low(Noise(r), 160 + 3800 * Math.Exp(-t * 4.5), 1.2) * (0.8 + lumps);
                double boom = Math.Sin(Tau * phase) * Decay(t, 1.1) * 1.3;
                d[i] = (float)Math.Tanh(1.6 * (body * Decay(t, 1.5) + boom) + 0.25 * b.Low(Noise(r), 6000) * Decay(t, 0.06));
            }
            return Finish(d, 0.9);
        }

        static Sound Coin()
        {
            var d = Make(0.5);
            for (int i = 0; i < d.Length; i++)
            {
                double t = (double)i / Rate;
                double hz = t < 0.07 ? Hz(83) : Hz(88), env = t < 0.07 ? 1 : Decay(t - 0.07, 0.4);
                d[i] = (float)(env * (Math.Sin(Tau * hz * t) + 0.35 * Math.Sin(Tau * hz * 2 * t) + 0.12 * Math.Sin(Tau * hz * 3.01 * t)));
            }
            return Finish(d, 0.45);
        }

        static Sound Blip(double hz, double seconds, double peak)
        {
            var d = Make(seconds + 0.03);
            for (int i = 0; i < d.Length; i++)
            {
                double t = (double)i / Rate;
                d[i] = (float)((Math.Sin(Tau * hz * t) + 0.3 * Math.Sin(Tau * hz * 2.5 * t)) * Decay(t, seconds));
            }
            return Finish(d, peak);
        }

        static Sound Bird(int seed)
        {
            var r = new Random(seed * 7);
            int notes = 2 + r.Next(4);
            var d = Make(notes * 0.13 + 0.1);
            double phase = 0, centre = 2700 + r.NextDouble() * 1300, sweep = r.NextDouble() < 0.5 ? 900 : -700;
            for (int i = 0; i < d.Length; i++)
            {
                double t = (double)i / Rate;
                int n = (int)(t / 0.13);
                double x = (t - n * 0.13) / 0.09;
                double env = n < notes && x < 1 ? Math.Pow(Math.Sin(Math.PI * x), 2) : 0;
                phase += (centre + sweep * x + 160 * Math.Sin(Tau * 28 * t)) / Rate;
                d[i] = (float)(env * Math.Sin(Tau * phase));
            }
            return Finish(d, 0.3);
        }

        static Sound Drip(int seed)
        {
            var r = new Random(seed * 13);
            var d = Make(0.9);
            double phase = 0, hz = 900 + r.NextDouble() * 700;
            int[] echoes = { 0, (int)(0.17 * Rate), (int)(0.31 * Rate), (int)(0.47 * Rate) };
            var drop = Make(0.12);
            for (int i = 0; i < drop.Length; i++)
            {
                double t = (double)i / Rate;
                phase += hz * (1 + 5 * t) / Rate;
                drop[i] = (float)(Math.Sin(Tau * phase) * Decay(t, 0.08));
            }
            double gain = 1;
            foreach (int at in echoes)
            {
                for (int i = 0; i < drop.Length; i++) d[at + i] += (float)(drop[i] * gain);
                gain *= 0.42;
            }
            return Finish(d, 0.4);
        }

        static Sound Stinger()
        {
            var d = Make(1.6);
            int[] notes = { 69, 72, 76, 81 };
            for (int n = 0; n < notes.Length; n++)
                for (int i = (int)(n * 0.075 * Rate), start = i; i < d.Length; i++)
                {
                    double t = (double)(i - start) / Rate, hz = Hz(notes[n]);
                    d[i] += (float)((Math.Sin(Tau * hz * t) + 0.4 * Math.Sin(Tau * hz * 2 * t) * Decay(t, 0.4) + 0.15 * Math.Sin(Tau * hz * 4 * t) * Decay(t, 0.15)) * Decay(t, 1.2));
                }
            return Finish(d, 0.6);
        }

        /// <summary>A friendly robot. The captions carry the words.</summary>
        static Sound Voice(int seed, string vowels, double pitch)
        {
            var r = new Random(seed);
            var d = Make(vowels.Length * 0.19 + 0.25);
            Filter a = new Filter(), b = new Filter(), c = new Filter(), hiss = new Filter();
            double phase = 0, f1 = 500, f2 = 1500;
            for (int i = 0; i < d.Length; i++)
            {
                double t = (double)i / Rate;
                int n = Math.Min(vowels.Length - 1, (int)(t / 0.19));
                double x = (t - n * 0.19) / 0.19;
                (double, double) target = vowels[n] switch
                { 'a' => (760, 1250), 'e' => (480, 1900), 'i' => (300, 2300), 'o' => (480, 880), _ => (330, 900) };
                f1 += (target.Item1 - f1) * 0.0012;
                f2 += (target.Item2 - f2) * 0.0012;
                double fall = 1.12 - 0.22 * t / (d.Length / (double)Rate);
                phase += pitch * fall * (1 + 0.04 * Math.Sin(Tau * 5 * t) + 0.06 * Math.Sin(n * 2.1)) / Rate;
                double env = x < 1 ? Math.Min(1, x * 7) * Math.Min(1, (1 - x) * 6 + 0.25) : Decay(t - vowels.Length * 0.19, 0.1) * 0.25;
                double source = Saw(phase) + 0.1 * Noise(r);
                a.Low(source, f1, 0.18);
                b.Low(source, f2, 0.14);
                c.Low(source, 2900, 0.2);
                hiss.Low(Noise(r), 4200, 0.8);
                double consonant = n % 2 == 1 ? hiss.Band * Decay(x * 0.19, 0.04) * 0.5 : 0;
                d[i] = (float)Math.Tanh((a.Band * 0.6 + b.Band * 0.35 + c.Band * 0.14) * env + consonant);
            }
            return Finish(d, 0.75);
        }

        // ---------- Loops ----------

        /// <summary>Folds the extra tail over the start with equal power, so the loop point cannot be heard.</summary>
        static float[] Wrap(float[] source, int frames, int channels)
        {
            int extra = source.Length / channels - frames;
            var d = new float[frames * channels];
            Array.Copy(source, d, d.Length);
            for (int i = 0; i < extra; i++)
                for (int c = 0; c < channels; c++)
                {
                    double x = (double)i / extra * Math.PI / 2;
                    d[i * channels + c] = (float)(source[i * channels + c] * Math.Sin(x) + source[(frames + i) * channels + c] * Math.Cos(x));
                }
            return d;
        }

        static Sound Fire()
        {
            var r = new Random(5);
            var d = Make(7);
            Filter low = new Filter(), crack = new Filter(), air = new Filter();
            double snap = 0, level = 0;
            for (int i = 0; i < d.Length; i++)
            {
                double t = (double)i / Rate;
                if (r.NextDouble() < 11.0 / Rate) { snap = 1; level = Math.Pow(r.NextDouble(), 2) + 0.1; }
                snap *= 0.994;
                crack.Low(Noise(r) * snap * level, 2600, 0.5);
                air.Low(Noise(r), 900, 1.2);
                d[i] = (float)(low.Low(Noise(r), 220, 1.2) * (0.9 + 0.3 * Math.Sin(Tau * 1.7 * t)) + air.Band * 0.16 + crack.Band * 2.2);
            }
            return Finish(Wrap(d, 6 * Rate, 1), 0.6, 1, false);
        }

        static Sound Wind()
        {
            var r = new Random(9);
            int frames = 12 * Rate, total = 14 * Rate;
            var d = new float[total * 2];
            for (int c = 0; c < 2; c++)
            {
                Filter a = new Filter(), b = new Filter();
                for (int i = 0; i < total; i++)
                {
                    double t = (double)i / Rate, n = Noise(r);
                    double gust = 0.6 + 0.25 * Math.Sin(Tau * t / 6 + c) + 0.15 * Math.Sin(Tau * t / 2.4 + c * 2);
                    a.Low(n, 320 + 260 * gust, 0.7);
                    d[i * 2 + c] = (float)((a.Band + 0.5 * b.Low(n, 130)) * gust);
                }
            }
            return Finish(Wrap(d, frames, 2), 0.35, 2, false);
        }

        // ---------- Music ----------

        /// <summary>A stereo stem. Notes that ring past the end come round to the start, so it loops cleanly.</summary>
        sealed class Stem
        {
            public readonly float[] data;
            readonly int frames, beat;
            readonly bool wraps;
            public Stem(int beats, int samplesPerBeat, bool wraps = true)
            { beat = samplesPerBeat; frames = beats * beat; data = new float[frames * 2]; this.wraps = wraps; }

            public void Add(double atBeat, double seconds, double gain, double pan, Func<double, double> tone)
            {
                int start = (int)Math.Round(atBeat * beat), count = (int)(seconds * Rate);
                double left = gain * Math.Cos((pan + 1) * Math.PI / 4), right = gain * Math.Sin((pan + 1) * Math.PI / 4);
                for (int i = 0; i < count; i++)
                {
                    int at = start + i;
                    if (at >= frames) { if (!wraps) return; at %= frames; }
                    // The last 5 ms fade, so a cut note does not click.
                    double s = tone((double)i / Rate) * Math.Min(1, (count - i) / 220.0);
                    data[at * 2] += (float)(s * left);
                    data[at * 2 + 1] += (float)(s * right);
                }
            }
            public Sound Done(double peak) => Finish(data, peak, 2, false);
        }

        static void Pad(Stem s, double beat, double seconds, int note, double gain, double pan)
        {
            var f = new Filter();
            double hz = Hz(note), p1 = 0, p2 = 0.3, p3 = 0.7;
            s.Add(beat, seconds + 0.9, gain, pan, t =>
            {
                p1 += hz / Rate; p2 += hz * 1.004 / Rate; p3 += hz * 0.996 / Rate;
                double env = Math.Min(1, t / 0.5) * (t > seconds ? Math.Max(0, 1 - (t - seconds) / 0.9) : 1);
                return f.Low(Saw(p1) + Saw(p2) + Saw(p3), 700 + 350 * Math.Sin(t * 1.1), 1.1) * env;
            });
        }

        static void Pluck(Stem s, double beat, int note, double gain, double pan, double length = 0.5, double bright = 1)
        {
            double hz = Hz(note);
            s.Add(beat, length, gain, pan, t => Decay(t, length) * Math.Min(1, t * 500) *
                (Math.Sin(Tau * hz * t) + 0.5 * bright * Math.Sin(Tau * hz * 2 * t) * Decay(t, length * 0.5) + 0.25 * bright * Math.Sin(Tau * hz * 3 * t) * Decay(t, length * 0.3)));
        }

        static void Bass(Stem s, double beat, double seconds, int note, double gain, double cutoff)
        {
            var f = new Filter();
            double hz = Hz(note), p = 0;
            s.Add(beat, seconds, gain, 0, t =>
            {
                p += hz / Rate;
                return Math.Min(1, t * 300) * (f.Low(Saw(p), cutoff * (0.6 + Decay(t, 0.3)), 0.8) + 0.5 * Math.Sin(Tau * p)) * Math.Min(1, (seconds - t) * 40);
            });
        }

        static void Kick(Stem s, double beat, double gain)
        {
            double p = 0;
            s.Add(beat, 0.35, gain, 0, t => { p += (48 + 130 * Math.Exp(-t * 38)) / Rate; return Math.Sin(Tau * p) * Decay(t, 0.3); });
        }

        static void Snare(Stem s, double beat, double gain, Random r)
        {
            var f = new Filter();
            s.Add(beat, 0.22, gain, 0.05, t =>
            { f.Low(Noise(r), 2300, 0.9); return f.Band * Decay(t, 0.16) + f.High * 0.3 * Decay(t, 0.1) + 0.6 * Math.Sin(Tau * 190 * t) * Decay(t, 0.08); });
        }

        static void Hat(Stem s, double beat, double gain, Random r, double length = 0.05)
        {
            var f = new Filter();
            s.Add(beat, length * 1.5, gain, 0.25, t => { f.Low(Noise(r), 6500, 0.8); return f.High * Decay(t, length); });
        }

        static void CalmTrack(Dictionary<string, Sound> all)
        {
            const int beat = 26460, beats = 32; // Exactly 100 BPM, 8 bars.
            double bar = 4.0 * beat / Rate;
            int[][] chords = { new[] { 57, 60, 64 }, new[] { 53, 57, 60 }, new[] { 55, 60, 64 }, new[] { 55, 59, 62 } }; // Am F C G
            int[] roots = { 45, 41, 48, 43 };
            Stem pads = new Stem(beats, beat), pulse = new Stem(beats, beat), drums = new Stem(beats, beat), lead = new Stem(beats, beat);
            var r = new Random(100);
            for (int b = 0; b < 8; b++)
            {
                var chord = chords[b % 4];
                for (int n = 0; n < 3; n++) Pad(pads, b * 4, bar, chord[n], 0.2, n * 0.5 - 0.5);
                Pad(pads, b * 4, bar, roots[b % 4], 0.16, 0);

                foreach (double at in new[] { 0, 1.5, 2.5 }) Bass(pulse, b * 4 + at, 0.42, roots[b % 4] - 12, 0.5, 500);
                int[] shape = { 0, 1, 2, 1, 0, 2, 1, 2 };
                for (int e = 0; e < 8; e++) Pluck(pulse, b * 4 + e * 0.5, chord[shape[e]] + 12, 0.16, e % 2 == 0 ? -0.5 : 0.5, 0.45);

                Kick(drums, b * 4, 0.8); Kick(drums, b * 4 + 2.5, 0.6);
                Snare(drums, b * 4 + 1, 0.4, r); Snare(drums, b * 4 + 3, 0.45, r);
                if (b % 4 == 3) Snare(drums, b * 4 + 3.75, 0.25, r);
                for (int e = 0; e < 8; e++) Hat(drums, b * 4 + e * 0.5, e % 2 == 0 ? 0.1 : 0.17, r);
            }
            (double at, int note, double len)[] tune =
            {
                (0, 76, 1.2), (1.5, 74, .5), (2, 72, 1), (3, 69, 1), (4, 72, 1.5), (6, 69, 1.5), (8, 67, 1), (9, 72, 1), (10, 76, 1.8),
                (12, 74, 1.5), (14, 71, 1.5), (16, 76, 1.2), (17.5, 77, .5), (18, 76, 1), (19, 72, 1), (20, 69, 1.5), (22, 72, 1.5),
                (24, 79, 1.5), (25.5, 76, .5), (26, 72, 1.5), (28, 74, 2), (30.5, 71, .5), (31, 74, 1)
            };
            foreach (var (at, note, len) in tune)
            {
                Pluck(lead, at, note, 0.5, 0.15, 0.6 + len * 0.6, 0.6);
                Pluck(lead, at + 0.75, note, 0.14, -0.6, 0.6, 0.4); // Echo on the dotted eighth.
            }
            all["calm_100bpm_pads"] = pads.Done(0.42);
            all["calm_100bpm_pulse"] = pulse.Done(0.45);
            all["calm_100bpm_drums"] = drums.Done(0.55);
            all["calm_100bpm_lead"] = lead.Done(0.38);
        }

        static void BattleTrack(Dictionary<string, Sound> all)
        {
            const int beat = 18900, beats = 32; // Exactly 140 BPM, 8 bars.
            int[][] chords = { new[] { 62, 65, 69 }, new[] { 58, 62, 65 }, new[] { 60, 64, 67 }, new[] { 57, 61, 64 } }; // Dm Bb C A
            int[] roots = { 38, 34, 36, 33 };
            Stem drive = new Stem(beats, beat), stabs = new Stem(beats, beat), lead = new Stem(beats, beat), intro = new Stem(8, beat, false);
            var r = new Random(140);
            for (int b = 0; b < 8; b++)
            {
                var chord = chords[b / 2 % 4];
                int root = roots[b / 2 % 4];
                foreach (double at in new[] { 0, 0.75, 1.5, 2, 2.75, 3.5 }) Kick(drive, b * 4 + at, at == 0 ? 0.95 : 0.7);
                Snare(drive, b * 4 + 1, 0.6, r); Snare(drive, b * 4 + 3, 0.65, r);
                if (b % 4 == 3) for (int e = 0; e < 4; e++) Snare(drive, b * 4 + 3 + e * 0.25, 0.3 + e * 0.08, r);
                for (int e = 0; e < 8; e++)
                {
                    Hat(drive, b * 4 + e * 0.5, 0.16, r, 0.04);
                    Bass(drive, b * 4 + e * 0.5, 0.19, e == 7 ? root + 12 : root, 0.5, 750);
                }
                foreach (double at in new[] { 0, 0.5, 1.5, 2.25, 3 })
                    for (int n = 0; n < 3; n++) Bass(stabs, b * 4 + at, 0.16, chord[n], 0.2, 2200);
            }
            (double at, int note, double len)[] tune =
            {
                (0, 74, 2), (2, 77, 1), (3, 76, 1), (4, 74, 1.5), (5.5, 72, .5), (6, 74, 2), (8, 70, 2), (10, 74, 1), (11, 77, 1), (12, 74, 3.5),
                (16, 72, 2), (18, 76, 1), (19, 79, 1), (20, 76, 2), (22, 72, 2), (24, 73, 2), (26, 76, 1), (27, 79, 1), (28, 81, 3.5)
            };
            foreach (var (at, note, len) in tune) Lead(lead, at, len * beat / Rate, note);
            for (int e = 0; e < 16; e++) Snare(intro, e * 0.5, 0.12 + e * 0.03, r);
            for (int b = 0; b < 8; b += 2) Kick(intro, b, 0.9);
            for (int n = 0; n < 3; n++) Pad(intro, 0, 2.6, chords[3][n] - 12, 0.2, n * 0.5 - 0.5);
            all["battle_140bpm_drive"] = drive.Done(0.6);
            all["battle_140bpm_stabs"] = stabs.Done(0.36);
            all["battle_140bpm_lead"] = lead.Done(0.36);
            all["battle_140bpm_intro"] = intro.Done(0.5);
        }

        static void Lead(Stem s, double beat, double seconds, int note)
        {
            var f = new Filter();
            double hz = Hz(note), p1 = 0, p2 = 0;
            s.Add(beat, seconds, 0.4, -0.1, t =>
            {
                double wobble = 1 + 0.006 * Math.Sin(Tau * 5.5 * t) * Math.Min(1, t * 3);
                p1 += hz * wobble / Rate; p2 += hz * 1.006 * wobble / Rate;
                return f.Low(Saw(p1) + Saw(p2), 2600, 0.9) * Math.Min(1, t * 80) * Math.Min(1, (seconds - t) * 25);
            });
        }

        // ---------- File ----------

        public static void WriteWav(string path, Sound sound)
        {
            using var w = new BinaryWriter(File.Create(path));
            int bytes = sound.data.Length * 2;
            w.Write(new[] { 'R', 'I', 'F', 'F' }); w.Write(36 + bytes); w.Write(new[] { 'W', 'A', 'V', 'E' });
            w.Write(new[] { 'f', 'm', 't', ' ' }); w.Write(16); w.Write((short)1); w.Write((short)sound.channels);
            w.Write(Rate); w.Write(Rate * sound.channels * 2); w.Write((short)(sound.channels * 2)); w.Write((short)16);
            w.Write(new[] { 'd', 'a', 't', 'a' }); w.Write(bytes);
            foreach (float s in sound.data) w.Write((short)(Math.Max(-1f, Math.Min(1f, s)) * 32767));
        }
    }
}
