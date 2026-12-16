using System;
using System.IO;
using System.Text;

namespace AudioCenter.Editing
{
    /// <summary>Reads PCM and float WAV files, cuts them on an exact sample, and writes 24-bit files.</summary>
    internal sealed class WavFile
    {
        public int channels, rate, bits;
        public bool isFloat;
        byte[] data;
        int start;

        public int Frames { get; private set; }
        int FrameBytes => channels * bits / 8;

        /// <summary>Null if the file is not a WAV this can read.</summary>
        public static WavFile Read(string path)
        {
            var b = File.ReadAllBytes(path);
            if (b.Length < 44 || Tag(b, 0) != "RIFF" || Tag(b, 8) != "WAVE") return null;
            var wav = new WavFile { data = b };
            int format = 0;
            for (long at = 12; at + 8 <= b.Length;)
            {
                string id = Tag(b, (int)at);
                long size = BitConverter.ToUInt32(b, (int)at + 4), body = at + 8;
                if (id == "fmt " && body + 16 <= b.Length)
                {
                    format = BitConverter.ToUInt16(b, (int)body);
                    wav.channels = BitConverter.ToUInt16(b, (int)body + 2);
                    wav.rate = BitConverter.ToInt32(b, (int)body + 4);
                    wav.bits = BitConverter.ToUInt16(b, (int)body + 14);
                    // "Extensible" files keep the real format at the start of their sub-format.
                    if (format == 0xFFFE && size >= 26 && body + 26 <= b.Length) format = BitConverter.ToUInt16(b, (int)body + 24);
                }
                else if (id == "data")
                {
                    wav.isFloat = format == 3;
                    bool known = format == 1 && (wav.bits == 16 || wav.bits == 24 || wav.bits == 32) || format == 3 && wav.bits == 32;
                    if (!known || wav.channels < 1 || wav.rate < 1) return null;
                    wav.start = (int)body;
                    wav.Frames = (int)(Math.Min(size, b.Length - body) / wav.FrameBytes);
                    return wav;
                }
                at = body + size + (size & 1);
            }
            return null;
        }

        static string Tag(byte[] b, int at) => Encoding.ASCII.GetString(b, at, 4);

        public float Sample(int frame, int channel)
        {
            int i = start + frame * FrameBytes + channel * bits / 8;
            if (isFloat) return BitConverter.ToSingle(data, i);
            if (bits == 16) return BitConverter.ToInt16(data, i) / 32768f;
            if (bits == 24) return ((data[i] << 8 | data[i + 1] << 16 | data[i + 2] << 24) >> 8) / 8388608f;
            return BitConverter.ToInt32(data, i) / 2147483648f;
        }

        /// <summary>Copies part of the file without touching a single sample.</summary>
        public void SavePart(string path, int from, int count)
        {
            using var w = new BinaryWriter(File.Create(path));
            int bytes = count * FrameBytes;
            Header(w, channels, rate, bits, isFloat, bytes);
            w.Write(data, start + from * FrameBytes, bytes);
            if ((bytes & 1) == 1) w.Write((byte)0);
        }

        /// <summary>Adds files together into one 24-bit file.</summary>
        public static void SaveSum(string path, WavFile[] parts, int count)
        {
            int channels = 1;
            foreach (var p in parts) channels = Math.Max(channels, p.channels);
            using var w = new BinaryWriter(File.Create(path));
            int bytes = count * channels * 3;
            Header(w, channels, parts[0].rate, 24, false, bytes);
            for (int f = 0; f < count; f++)
                for (int c = 0; c < channels; c++)
                {
                    float sum = 0f;
                    foreach (var p in parts) if (f < p.Frames) sum += p.Sample(f, Math.Min(c, p.channels - 1));
                    int v = (int)Math.Round(Math.Max(-1f, Math.Min(1f, sum)) * 8388607.0);
                    w.Write((byte)v); w.Write((byte)(v >> 8)); w.Write((byte)(v >> 16));
                }
            if ((bytes & 1) == 1) w.Write((byte)0);
        }

        static void Header(BinaryWriter w, int channels, int rate, int bits, bool isFloat, int bytes)
        {
            w.Write(Encoding.ASCII.GetBytes("RIFF"));
            w.Write(36 + bytes + (bytes & 1));
            w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            w.Write(16);
            w.Write((short)(isFloat ? 3 : 1));
            w.Write((short)channels);
            w.Write(rate);
            w.Write(rate * channels * bits / 8);
            w.Write((short)(channels * bits / 8));
            w.Write((short)bits);
            w.Write(Encoding.ASCII.GetBytes("data"));
            w.Write(bytes);
        }
    }
}
