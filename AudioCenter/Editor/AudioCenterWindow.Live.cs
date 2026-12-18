using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace AudioCenter.Editing
{
    internal sealed partial class AudioCenterWindow
    {
        const int HistoryLength = 300;
        readonly int[] history = new int[HistoryLength];
        int historyAt;
        double nextSample;

        void Sample(AudioRunner runner)
        {
            if (EditorApplication.isPaused || EditorApplication.timeSinceStartup < nextSample) return;
            nextSample = EditorApplication.timeSinceStartup + 0.1;
            history[historyAt++ % HistoryLength] = runner.PlayingCount();
        }

        void Live()
        {
            var runner = GameAudio.RunnerOrNull;
            if (runner == null)
            {
                GUILayout.FlexibleSpace();
                GUILayout.Label(Application.isPlaying ? "Waiting for the first sound." : "Press Play to see every sound as it happens.", RoomGUI.Centered);
                GUILayout.FlexibleSpace();
                return;
            }
            using var scroll = new EditorGUILayout.ScrollViewScope(pageScroll);
            pageScroll = scroll.scrollPosition;
            Voices(runner);
            Music(runner);
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUILayout.VerticalScope(GUILayout.Width(position.width * 0.5f - 12))) Events(runner);
                using (new EditorGUILayout.VerticalScope(GUILayout.Width(position.width * 0.5f - 12))) Log(runner);
            }
            Parameters();
        }

        void Voices(AudioRunner runner)
        {
            int max = runner.Settings.maxVoices;
            int waiting = 0;
            foreach (var v in runner.Active) if (v.InUse && v.Waiting && v.Lead == null) waiting++;
            string title = $"{runner.PlayingCount()} of {max} voices" + (waiting > 0 ? $"   ·   {waiting} waiting" : "");
            using (RoomGUI.CardScope(title))
            {
                GUILayout.Label($"Most at once: {runner.PeakVoices}. Unity can play {AudioSettings.GetConfiguration().numRealVoices}.", RoomGUI.Note);
                var r = GUILayoutUtility.GetRect(0, 54, GUILayout.ExpandWidth(true));
                EditorGUI.DrawRect(r, RoomGUI.Well);
                float w = r.width / HistoryLength;
                for (int i = 0; i < HistoryLength; i++)
                {
                    int count = history[(historyAt + i) % HistoryLength];
                    float h = r.height * Mathf.Clamp01((float)count / max);
                    EditorGUI.DrawRect(new Rect(r.x + i * w, r.yMax - h, w, h), count >= max ? RoomGUI.Accent : RoomGUI.Cool);
                }
                GUILayout.Space(4);
                foreach (var v in runner.Active)
                {
                    if (!v.InUse) continue;
                    var row = EditorGUILayout.GetControlRect(false, 18);
                    if (v.Bus != null) EditorGUI.DrawRect(new Rect(row.x, row.y + 1, 4, row.height - 2), v.Bus.color);
                    // Columns shrink when the window is docked narrow, so the meter stays readable.
                    float nameWidth = Mathf.Min(160, row.width * 0.24f);
                    float clipWidth = Mathf.Min(150, row.width * 0.2f);
                    float noteWidth = Mathf.Min(230, row.width * 0.3f);
                    float meterX = 8 + nameWidth + 2 + clipWidth + 5;
                    if (GUI.Button(new Rect(row.x + 8, row.y, nameWidth, row.height), v.Sound.name, EditorStyles.label)) EditorGUIUtility.PingObject(v.Sound);
                    GUI.Label(new Rect(row.x + 10 + nameWidth, row.y, clipWidth, row.height), v.Clip != null ? v.Clip.name : "", EditorStyles.miniLabel);
                    RoomGUI.Meter(new Rect(row.x + meterX, row.y + 5, Mathf.Max(20, row.width - meterX - noteWidth - 5), 8), v.Peak);
                    string flags = (v.Waiting ? "waiting for a voice  " : v.Stopping ? "fading  " : "") + (v.Paused ? "paused  " : "") + (v.Occluded ? "behind wall  " : "");
                    string where = v.Sound.space == SpaceMode.Flat ? "" : $"{v.Distance:0.0} m  ";
                    GUI.Label(new Rect(row.xMax - noteWidth, row.y, noteWidth, row.height), $"{flags}{where}{Decibels.FromLinear(v.Waiting ? v.Wanted : v.Audibility):0.0} dB", RoomGUI.RightNote);
                }
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Stop all sounds", GUILayout.Width(120))) GameAudio.StopAll();
                    if (GUILayout.Button("Unity Profiler", GUILayout.Width(120))) EditorApplication.ExecuteMenuItem("Window/Analysis/Profiler");
                }
            }
        }

        static void Music(AudioRunner runner)
        {
            using (RoomGUI.CardScope("Music"))
            {
                var music = runner.Music;
                if (!music.IsPlaying) { GUILayout.Label("None playing.", RoomGUI.Note); return; }
                var track = music.Track;
                int beat = (int)music.BeatPosition % track.beatsPerBar;
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label($"{track.name}   bar {music.Bar + 1}", EditorStyles.boldLabel, GUILayout.Width(220));
                    for (int i = 0; i < track.beatsPerBar; i++)
                        EditorGUI.DrawRect(GUILayoutUtility.GetRect(16, 16, GUILayout.Width(16)), i == beat ? RoomGUI.Accent : RoomGUI.Well);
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
                    EditorGUI.DrawRect(new Rect(r.x + 150, r.y + 4, r.width - 150, 8), RoomGUI.Well);
                    EditorGUI.DrawRect(new Rect(r.x + 150, r.y + 4, (r.width - 150) * Mathf.Clamp01(deck.layerGain[i]), 8), RoomGUI.Cool);
                }
            }
        }

        static void Events(AudioRunner runner)
        {
            using (RoomGUI.CardScope("Busiest sounds", "Many refusals can mean a limit is too low, or that code plays it every frame."))
                foreach (var pair in runner.Events.Where(p => p.Key != null).OrderByDescending(p => p.Value.plays + p.Value.refused).Take(15))
                {
                    var r = EditorGUILayout.GetControlRect(false, 18);
                    if (GUI.Button(new Rect(r.x, r.y, r.width - 170, r.height), pair.Key.name, EditorStyles.label)) EditorGUIUtility.PingObject(pair.Key);
                    var old = GUI.contentColor;
                    if (pair.Value.refused > pair.Value.plays) GUI.contentColor = RoomGUI.Warn;
                    GUI.Label(new Rect(r.xMax - 170, r.y, 170, r.height), $"{pair.Value.plays} played · {pair.Value.refused} refused", RoomGUI.RightNote);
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
            PlayResult.Waiting => "waits for a free voice",
            _ => "game is paused"
        };

        static void Log(AudioRunner runner)
        {
            using (RoomGUI.CardScope("What just happened"))
            {
                int size = runner.Records.Length;
                for (int i = 0; i < Mathf.Min(14, runner.RecordCount); i++)
                {
                    var record = runner.Records[(runner.RecordCount - 1 - i) % size];
                    if (record.sound == null) continue;
                    var r = EditorGUILayout.GetControlRect(false, 18);
                    var old = GUI.contentColor;
                    if (record.result > PlayResult.PlayedAfterSteal && record.result != PlayResult.Waiting) GUI.contentColor = RoomGUI.Warn;
                    GUI.Label(new Rect(r.x, r.y, r.width * 0.5f, r.height), record.sound.name);
                    GUI.Label(new Rect(r.x + r.width * 0.5f, r.y, r.width * 0.5f, r.height), Explain(record.result), RoomGUI.RightNote);
                    GUI.contentColor = old;
                }
                if (GUILayout.Button("Save as CSV", GUILayout.Width(110))) Export(runner);
            }
        }

        static void Export(AudioRunner runner)
        {
            string path = EditorUtility.SaveFilePanel("Save play log", "", "audio-center-log.csv", "csv");
            if (string.IsNullOrEmpty(path)) return;
            var text = new StringBuilder("time,sound,clip,result\n");
            int count = Mathf.Min(runner.RecordCount, runner.Records.Length);
            for (int i = count; i > 0; i--)
            {
                var r = runner.Records[(runner.RecordCount - i) % runner.Records.Length];
                string Quote(UnityEngine.Object o) => o == null ? "" : "\"" + o.name.Replace("\"", "\"\"") + "\"";
                text.AppendLine($"{r.time.ToString("0.000", CultureInfo.InvariantCulture)},{Quote(r.sound)},{Quote(r.clip)},{r.result}");
            }
            File.WriteAllText(path, text.ToString());
        }

        static void Parameters()
        {
            var all = RoomAssets.All<AudioParameter>();
            if (all.Count == 0) return;
            using (RoomGUI.CardScope("Game values", "Move these to hear how sounds react. The game can overwrite them."))
                foreach (var p in all)
                {
                    float now = GameAudio.GetParameter(p);
                    float value = EditorGUILayout.Slider(p.name, now, p.min, p.max);
                    if (!Mathf.Approximately(now, value)) GameAudio.SetParameter(p, value);
                }
        }
    }
}
