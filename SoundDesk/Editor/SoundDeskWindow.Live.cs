using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace SoundDesk.Editing
{
    internal sealed partial class SoundDeskWindow
    {
        const int HistoryLength = 300;
        readonly int[] history = new int[HistoryLength];
        int historyAt;
        double nextSample;

        void Sample(DeskRunner desk)
        {
            if (EditorApplication.isPaused || EditorApplication.timeSinceStartup < nextSample) return;
            nextSample = EditorApplication.timeSinceStartup + 0.1;
            history[historyAt++ % HistoryLength] = desk.Active.Count;
        }

        void Live()
        {
            var desk = AudioDesk.RunnerOrNull;
            if (desk == null)
            {
                GUILayout.FlexibleSpace();
                GUILayout.Label(Application.isPlaying ? "Waiting for the first sound." : "Press Play to see every sound as it happens.", DeskGUI.Centered);
                GUILayout.FlexibleSpace();
                return;
            }
            using var scroll = new EditorGUILayout.ScrollViewScope(pageScroll);
            pageScroll = scroll.scrollPosition;
            Voices(desk);
            Music(desk);
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUILayout.VerticalScope(GUILayout.Width(position.width * 0.5f - 12))) Events(desk);
                using (new EditorGUILayout.VerticalScope(GUILayout.Width(position.width * 0.5f - 12))) Log(desk);
            }
            Parameters();
        }

        void Voices(DeskRunner desk)
        {
            int max = desk.Settings.maxVoices;
            using (DeskGUI.CardScope($"{desk.Active.Count} of {max} voices"))
            {
                GUILayout.Label($"Most at once: {desk.PeakVoices}. Unity can play {AudioSettings.GetConfiguration().numRealVoices}.", DeskGUI.Note);
                var r = GUILayoutUtility.GetRect(0, 54, GUILayout.ExpandWidth(true));
                EditorGUI.DrawRect(r, DeskGUI.Well);
                float w = r.width / HistoryLength;
                for (int i = 0; i < HistoryLength; i++)
                {
                    int count = history[(historyAt + i) % HistoryLength];
                    float h = r.height * Mathf.Clamp01((float)count / max);
                    EditorGUI.DrawRect(new Rect(r.x + i * w, r.yMax - h, w, h), count >= max ? DeskGUI.Accent : DeskGUI.Cool);
                }
                GUILayout.Space(4);
                foreach (var v in desk.Active)
                {
                    if (!v.InUse) continue;
                    var row = EditorGUILayout.GetControlRect(false, 18);
                    if (v.Bus != null) EditorGUI.DrawRect(new Rect(row.x, row.y + 1, 4, row.height - 2), v.Bus.color);
                    if (GUI.Button(new Rect(row.x + 8, row.y, 160, row.height), v.Sound.name, EditorStyles.label)) EditorGUIUtility.PingObject(v.Sound);
                    GUI.Label(new Rect(row.x + 170, row.y, 150, row.height), v.Clip != null ? v.Clip.name : "", EditorStyles.miniLabel);
                    DeskGUI.Meter(new Rect(row.x + 325, row.y + 5, Mathf.Max(20, row.width - 560), 8), v.Peak);
                    string flags = (v.Stopping ? "fading  " : "") + (v.Paused ? "paused  " : "") + (v.Occluded ? "behind wall  " : "");
                    string where = v.Sound.space == SpaceMode.Flat ? "" : $"{v.Distance:0.0} m  ";
                    GUI.Label(new Rect(row.xMax - 230, row.y, 230, row.height), $"{flags}{where}{Decibels.FromLinear(v.Audibility):0.0} dB", DeskGUI.RightNote);
                }
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Stop all sounds", GUILayout.Width(120))) AudioDesk.StopAll();
                    if (GUILayout.Button("Unity Profiler", GUILayout.Width(120))) EditorApplication.ExecuteMenuItem("Window/Analysis/Profiler");
                }
            }
        }

        static void Music(DeskRunner desk)
        {
            using (DeskGUI.CardScope("Music"))
            {
                var music = desk.Music;
                if (!music.IsPlaying) { GUILayout.Label("None playing.", DeskGUI.Note); return; }
                var track = music.Track;
                int beat = (int)music.BeatPosition % track.beatsPerBar;
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label($"{track.name}   bar {music.Bar + 1}", EditorStyles.boldLabel, GUILayout.Width(220));
                    for (int i = 0; i < track.beatsPerBar; i++)
                        EditorGUI.DrawRect(GUILayoutUtility.GetRect(16, 16, GUILayout.Width(16)), i == beat ? DeskGUI.Accent : DeskGUI.Well);
                    GUILayout.FlexibleSpace();
                }
                GUI.enabled = track.intensityParameter == null;
                music.Intensity = EditorGUILayout.Slider("Intensity", music.Intensity, 0f, 1f);
                GUI.enabled = true;
                var deck = music.Current;
                for (int i = 0; i < deck.layerGain.Count && i < track.layers.Count; i++)
                {
                    var r = EditorGUILayout.GetControlRect(false, 16);
                    GUI.Label(new Rect(r.x, r.y, 140, r.height), track.layers[i].name, EditorStyles.miniLabel);
                    EditorGUI.DrawRect(new Rect(r.x + 150, r.y + 4, r.width - 150, 8), DeskGUI.Well);
                    EditorGUI.DrawRect(new Rect(r.x + 150, r.y + 4, (r.width - 150) * Mathf.Clamp01(deck.layerGain[i]), 8), DeskGUI.Cool);
                }
            }
        }

        static void Events(DeskRunner desk)
        {
            using (DeskGUI.CardScope("Busiest sounds", "Many refusals can mean a limit is too low, or that code plays it every frame."))
                foreach (var pair in desk.Events.Where(p => p.Key != null).OrderByDescending(p => p.Value.plays + p.Value.refused).Take(15))
                {
                    var r = EditorGUILayout.GetControlRect(false, 18);
                    if (GUI.Button(new Rect(r.x, r.y, r.width - 170, r.height), pair.Key.name, EditorStyles.label)) EditorGUIUtility.PingObject(pair.Key);
                    var old = GUI.contentColor;
                    if (pair.Value.refused > pair.Value.plays) GUI.contentColor = DeskGUI.Warn;
                    GUI.Label(new Rect(r.xMax - 170, r.y, 170, r.height), $"{pair.Value.plays} played · {pair.Value.refused} refused", DeskGUI.RightNote);
                    GUI.contentColor = old;
                }
        }

        static string Explain(PlayResult result) => result switch
        {
            PlayResult.Played => "played",
            PlayResult.PlayedAfterSteal => "played, replaced another",
            PlayResult.Cooldown => "too soon after the last",
            PlayResult.Probability => "chance said no",
            PlayResult.OutOfRange => "too far away",
            PlayResult.InstanceLimit => "enough copies playing",
            PlayResult.BusLimit => "bus is full",
            PlayResult.NoFreeVoice => "no free voice",
            PlayResult.NoClip => "has no clip",
            _ => "game is paused"
        };

        static void Log(DeskRunner desk)
        {
            using (DeskGUI.CardScope("What just happened"))
            {
                int size = desk.Records.Length;
                for (int i = 0; i < Mathf.Min(14, desk.RecordCount); i++)
                {
                    var record = desk.Records[(desk.RecordCount - 1 - i) % size];
                    if (record.sound == null) continue;
                    var r = EditorGUILayout.GetControlRect(false, 18);
                    var old = GUI.contentColor;
                    if (record.result > PlayResult.PlayedAfterSteal) GUI.contentColor = DeskGUI.Warn;
                    GUI.Label(new Rect(r.x, r.y, r.width * 0.5f, r.height), record.sound.name);
                    GUI.Label(new Rect(r.x + r.width * 0.5f, r.y, r.width * 0.5f, r.height), Explain(record.result), DeskGUI.RightNote);
                    GUI.contentColor = old;
                }
                if (GUILayout.Button("Save as CSV", GUILayout.Width(110))) Export(desk);
            }
        }

        static void Export(DeskRunner desk)
        {
            string path = EditorUtility.SaveFilePanel("Save play log", "", "sounddesk-log.csv", "csv");
            if (string.IsNullOrEmpty(path)) return;
            var text = new StringBuilder("time,sound,clip,result\n");
            int count = Mathf.Min(desk.RecordCount, desk.Records.Length);
            for (int i = count; i > 0; i--)
            {
                var r = desk.Records[(desk.RecordCount - i) % desk.Records.Length];
                string Quote(UnityEngine.Object o) => o == null ? "" : "\"" + o.name.Replace("\"", "\"\"") + "\"";
                text.AppendLine($"{r.time.ToString("0.000", CultureInfo.InvariantCulture)},{Quote(r.sound)},{Quote(r.clip)},{r.result}");
            }
            File.WriteAllText(path, text.ToString());
        }

        static void Parameters()
        {
            var all = DeskAssets.All<AudioParameter>();
            if (all.Count == 0) return;
            using (DeskGUI.CardScope("Game values", "Move these to hear how sounds react. The game can overwrite them."))
                foreach (var p in all)
                {
                    float now = AudioDesk.GetParameter(p);
                    float value = EditorGUILayout.Slider(p.name, now, p.min, p.max);
                    if (!Mathf.Approximately(now, value)) AudioDesk.SetParameter(p, value);
                }
        }
    }
}
