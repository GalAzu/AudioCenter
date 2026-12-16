using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace AudioCenter.Editing
{
    /// <summary>Measures how loud a clip sounds, with the filter and gates of ITU-R BS.1770.</summary>
    internal static class Loudness
    {
        public struct Reading
        {
            /// <summary>LUFS over the whole clip, and of its loudest 0.4 seconds. NaN if it could not be read.</summary>
            public float whole, moment;
            public bool Valid => !float.IsNaN(moment) && !float.IsInfinity(moment);
        }

        static readonly Dictionary<AudioClip, (Hash128 hash, Reading reading)> Known = new Dictionary<AudioClip, (Hash128, Reading)>();

        public static Reading Of(AudioClip clip)
        {
            string path = AssetDatabase.GetAssetPath(clip);
            var hash = AssetDatabase.GetAssetDependencyHash(path);
            if (Known.TryGetValue(clip, out var known) && known.hash == hash) return known.reading;
            var reading = new Reading { whole = float.NaN, moment = float.NaN };
            try
            {
                var samples = Samples(clip, path, out int channels, out int rate);
                if (samples != null) reading = Measure(samples, channels, rate);
            }
            catch (IOException) { }
            Known[clip] = (hash, reading);
            return reading;
        }

        static float[] Samples(AudioClip clip, string path, out int channels, out int rate)
        {
            channels = clip.channels;
            rate = clip.frequency;
            if (path.EndsWith(".wav", StringComparison.OrdinalIgnoreCase))
            {
                var wav = WavFile.Read(path);
                if (wav != null)
                {
                    bool fold = clip.channels == 1 && wav.channels > 1;
                    channels = fold ? 1 : wav.channels;
                    rate = wav.rate;
                    var result = new float[wav.Frames * channels];
                    for (int f = 0; f < wav.Frames; f++)
                    {
                        if (!fold) { for (int c = 0; c < channels; c++) result[f * channels + c] = wav.Sample(f, c); continue; }
                        for (int c = 0; c < wav.channels; c++) result[f] += wav.Sample(f, c) / wav.channels;
                    }
                    return result;
                }
            }
            // Unity only hands out the samples of clips that are unpacked when loaded.
            if (clip.loadType != AudioClipLoadType.DecompressOnLoad || !clip.LoadAudioData()) return null;
            if (clip.loadState != AudioDataLoadState.Loaded) return null;
            var data = new float[clip.samples * clip.channels];
            return clip.GetData(data, 0) ? data : null;
        }

        internal static Reading Measure(float[] samples, int channels, int rate)
        {
            int frames = samples.Length / channels, hop = Math.Max(1, rate / 10);
            int hops = Math.Max(4, (frames + hop - 1) / hop);
            var energy = new double[hops]; // Each tenth of a second. Short sounds are followed by silence.
            for (int c = 0; c < channels; c++)
            {
                var shelf = Shelf(rate);
                var low = LowCut(rate);
                // The surround channels of a 5.1 file count a little more and its LFE not at all.
                double weight = channels < 6 || c < 3 ? 1 : c == 3 ? 0 : 1.41;
                for (int f = 0; f < frames; f++)
                {
                    double v = low.Next(shelf.Next(samples[f * channels + c]));
                    energy[f / hop] += weight * v * v;
                }
            }
            var blocks = new double[hops - 3];
            double most = 0;
            for (int i = 0; i < blocks.Length; i++)
            {
                blocks[i] = (energy[i] + energy[i + 1] + energy[i + 2] + energy[i + 3]) / (4.0 * hop);
                most = Math.Max(most, blocks[i]);
            }
            double gate = Average(blocks, Power(-70));
            return new Reading { moment = Lufs(most), whole = Lufs(Average(blocks, Math.Max(Power(-70), gate * 0.1))) };
        }

        static double Average(double[] blocks, double above)
        {
            double sum = 0;
            int count = 0;
            foreach (double b in blocks) if (b > above) { sum += b; count++; }
            return count == 0 ? 0 : sum / count;
        }

        static double Power(double lufs) => Math.Pow(10, (lufs + 0.691) / 10);
        static float Lufs(double power) => power <= 0 ? float.NegativeInfinity : (float)(-0.691 + 10 * Math.Log10(power));

        struct Filter
        {
            public double b0, b1, b2, a1, a2;
            double z1, z2;
            public double Next(double x)
            {
                double y = b0 * x + z1;
                z1 = b1 * x - a1 * y + z2;
                z2 = b2 * x - a2 * y;
                return y;
            }
        }

        static Filter Shelf(int rate)
        {
            double k = Math.Tan(Math.PI * 1681.974450955533 / rate), q = 0.7071752369554196;
            double vh = Math.Pow(10, 3.999843853973347 / 20), vb = Math.Pow(vh, 0.4996667741545416), a0 = 1 + k / q + k * k;
            return new Filter
            {
                b0 = (vh + vb * k / q + k * k) / a0, b1 = 2 * (k * k - vh) / a0, b2 = (vh - vb * k / q + k * k) / a0,
                a1 = 2 * (k * k - 1) / a0, a2 = (1 - k / q + k * k) / a0
            };
        }

        static Filter LowCut(int rate)
        {
            double k = Math.Tan(Math.PI * 38.13547087602444 / rate), q = 0.5003270373238773, a0 = 1 + k / q + k * k;
            return new Filter { b0 = 1, b1 = -2, b2 = 1, a1 = 2 * (k * k - 1) / a0, a2 = (1 - k / q + k * k) / a0 };
        }
    }
}
