using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace AudioCenter.Editing
{
    /// <summary>The level each kind of sound leaves REAPER at. Shared by the team in ProjectSettings.</summary>
    [Serializable]
    internal sealed class ReaperLevels
    {
        [Serializable]
        public sealed class Row
        {
            public string kind, mode;
            public float target, ceiling = -1f;
            public int channels = 2;
        }

        public static readonly string[] Modes = { "off", "momentary", "integrated", "shortterm", "peak", "truepeak", "rms" };
        public static readonly string[] ModeNames = { "Leave as it is", "Loudest moment (LUFS-M)", "Whole sound (LUFS-I)", "Loudest 3 s (LUFS-S)", "Peak", "True peak", "RMS" };

        public Row[] rows;

        const string Master = "ProjectSettings/AudioCenterReaper.json", ForReaper = "Library/AudioCenter/rules.tsv";
        static ReaperLevels current;

        public static ReaperLevels Current
        {
            get
            {
                if (current != null) return current;
                if (File.Exists(Master))
                    try { current = JsonUtility.FromJson<ReaperLevels>(File.ReadAllText(Master)); }
                    catch (ArgumentException) { Debug.LogWarning($"Audio Center: {Master} could not be read, so the standard levels are used."); }
                if (current?.rows == null || current.rows.Length == 0) current = Standard();
                return current;
            }
        }

        public static ReaperLevels Standard() => new ReaperLevels
        {
            rows = new[]
            {
                // One channel for sounds that get their place from the 3D world.
                new Row { kind = "effects", mode = "momentary", target = -16f, channels = SetupWizard.DefaultSpace == SpaceMode.World3D ? 1 : 2 },
                new Row { kind = "ui", mode = "momentary", target = -20f },
                new Row { kind = "voice", mode = "integrated", target = -18f, channels = 1 },
                new Row { kind = "ambience", mode = "integrated", target = -28f },
                new Row { kind = "music", mode = "off", target = -16f }
            }
        };

        public static void Reset() { current = Standard(); current.Save(); }

        public void Save()
        {
            File.WriteAllText(Master, JsonUtility.ToJson(this, true));
            Export();
        }

        /// <summary>Writes the copy that REAPER reads.</summary>
        public void Export()
        {
            var text = new StringBuilder();
            foreach (var r in rows)
                text.AppendFormat(CultureInfo.InvariantCulture, "{0}\t{1}\t{2}\t{3}\t{4}\n", r.kind, r.mode, r.target, r.ceiling, r.channels);
            string now = text.ToString();
            if (File.Exists(ForReaper) && File.ReadAllText(ForReaper) == now) return;
            Directory.CreateDirectory(Path.GetDirectoryName(ForReaper));
            File.WriteAllText(ForReaper, now);
        }
    }
}
