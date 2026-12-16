using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace AudioCenter.Editing
{
    internal sealed partial class AudioCenterWindow
    {
        const float Uneven = 2f, Outlier = 6f;

        sealed class Level { public SoundEvent sound; public float loudest, quietest, offset; public string bus; }

        List<Level> levels;
        int unread;

        void LoudnessCard()
        {
            using (RoomGUI.CardScope("Loudness", "How loud each sound is in its loudest moment, as heard from close by and before the mixer. The line is the middle of its bus."))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button(levels == null ? "Measure" : "Measure again", GUILayout.Width(120), GUILayout.Height(24))) { Measure(); GUIUtility.ExitGUI(); }
                    if (levels != null)
                    {
                        levels.RemoveAll(l => l.sound == null);
                        int uneven = levels.Count(l => l.loudest - l.quietest > Uneven);
                        GUILayout.Label($"{levels.Count} measured" + (unread > 0 ? $", {unread} clips could not be read" : "") + (uneven > 0 ? $", {uneven} with uneven variations" : ""), GUILayout.Height(24));
                    }
                }
                if (levels == null || levels.Count == 0) return;
                foreach (var bus in levels.GroupBy(l => l.bus))
                {
                    GUILayout.Space(4);
                    GUILayout.Label(bus.Key, EditorStyles.boldLabel);
                    foreach (var l in bus.OrderByDescending(l => Mathf.Abs(l.offset)).Take(15)) Row(l);
                }
            }
        }

        void Row(Level l)
        {
            bool far = Mathf.Abs(l.offset) > Outlier, uneven = l.loudest - l.quietest > Uneven;
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(RoomGUI.PlayIcon, GUILayout.Width(28))) Audition.Play(l.sound);
                if (GUILayout.Button(l.sound.name, EditorStyles.label, GUILayout.Width(150))) Show(l.sound);
                var r = GUILayoutUtility.GetRect(60, 18, GUILayout.ExpandWidth(true));
                EditorGUI.DrawRect(r, RoomGUI.Well);
                // Twelve dB to each side of the middle.
                float X(float db) => r.x + r.width * Mathf.Clamp01((db + 12f) / 24f);
                float low = X(l.offset - (l.loudest - l.quietest)), high = X(l.offset);
                EditorGUI.DrawRect(new Rect(Mathf.Min(low, r.xMax - 4), r.y + 4, Mathf.Max(4, high - low), r.height - 8), far || uneven ? RoomGUI.Warn : RoomGUI.Cool);
                EditorGUI.DrawRect(new Rect(X(0), r.y, 1, r.height), RoomGUI.Line);
                GUILayout.Label($"{l.loudest:0.0} LUFS", RoomGUI.RightNote, GUILayout.Width(80));
                GUILayout.Label(far ? l.offset > 0 ? "much louder" : "much quieter" : "", GUILayout.Width(84));
                using (new EditorGUI.DisabledScope(!uneven))
                    if (GUILayout.Button(new GUIContent("Even out", "Lowers the louder variations to the quietest one"), GUILayout.Width(70))) { EvenOut(l.sound); Measure(); GUIUtility.ExitGUI(); }
            }
        }

        static bool Counts(ClipEntry c) => c != null && c.clip != null && c.weight > 0f;

        void Measure()
        {
            levels = new List<Level>();
            unread = 0;
            var sounds = RoomAssets.All<SoundEvent>().Where(s => s.container == null && s.clips.Any(Counts)).ToList();
            try
            {
                for (int i = 0; i < sounds.Count; i++)
                {
                    var s = sounds[i];
                    if (EditorUtility.DisplayCancelableProgressBar("Measuring loudness", s.name, (float)i / sounds.Count)) break;
                    var heard = new List<float>();
                    foreach (var c in s.clips.Where(Counts))
                    {
                        var reading = Loudness.Of(c.clip);
                        if (reading.Valid) heard.Add(reading.moment + c.volumeDb + (s.volumeDb.x + s.volumeDb.y) / 2f); else unread++;
                    }
                    if (heard.Count > 0) levels.Add(new Level { sound = s, loudest = heard.Max(), quietest = heard.Min(), bus = s.bus == null ? "No bus" : s.bus.name });
                }
            }
            finally { EditorUtility.ClearProgressBar(); }
            foreach (var bus in levels.GroupBy(l => l.bus))
            {
                var sorted = bus.Select(l => l.loudest).OrderBy(v => v).ToList();
                float middle = (sorted[(sorted.Count - 1) / 2] + sorted[sorted.Count / 2]) / 2f;
                foreach (var l in bus) l.offset = l.loudest - middle;
            }
        }

        static void EvenOut(SoundEvent sound)
        {
            var read = sound.clips.Where(Counts).Select(c => (entry: c, reading: Loudness.Of(c.clip))).Where(c => c.reading.Valid).ToList();
            float quietest = read.Min(c => c.reading.moment);
            Undo.RecordObject(sound, "Even out variations");
            foreach (var c in read) c.entry.volumeDb = Mathf.Clamp(quietest - c.reading.moment, -24f, 0f);
            EditorUtility.SetDirty(sound);
        }
    }
}
