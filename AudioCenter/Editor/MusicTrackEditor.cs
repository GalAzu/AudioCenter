using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace AudioCenter.Editing
{
    [CustomEditor(typeof(MusicTrack))]
    internal sealed class MusicTrackEditor : Editor
    {
        static readonly string[] PresetNames = { "Reacts…", "Always on", "Rises with intensity", "Only when intense", "Only when calm" };
        readonly List<double> taps = new List<double>();

        MusicTrack Track => (MusicTrack)target;
        SerializedProperty P(string name) => serializedObject.FindProperty(name);
        void Field(string name, string label = null)
        {
            var p = P(name);
            EditorGUILayout.PropertyField(p, new GUIContent(label ?? p.displayName, p.tooltip), true);
        }

        public override bool RequiresConstantRepaint() => Audition.Track == target || Application.isPlaying;

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUIUtility.labelWidth = 130;
            RoomGUI.MuteWarning();
            Transport();
            Tempo();
            Layers();
            using (RoomGUI.CardScope("How it starts"))
            {
                Field("enterSync", "Change on");
                Field("crossfade", "Crossfade (s)");
                Field("layerFade", "Layer fade (s)");
                Field("loop");
                if (!P("loop").boolValue)
                {
                    Field("next", "Then play");
                    Field("orNext", "Or one of these");
                }
            }
            using (RoomGUI.CardScope("Exit cues", "Good moments to leave this track. A track that enters on Next Cue waits for one of these. Markers named \"exit\" in Reaper arrive here."))
            {
                Cues();
            }
            using (RoomGUI.CardScope("Output"))
            {
                Field("bus");
                Field("volumeDb", "Volume (dB)");
                Field("intensityParameter", "Intensity from");
            }
            serializedObject.ApplyModifiedProperties();
        }

        void Transport()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                bool on = Audition.Track == Track;
                GUI.enabled = Track.BodySeconds > 0;
                if (RoomGUI.ColorButton(on ? "Stop" : "▶  Listen", RoomGUI.Accent, GUILayout.Height(34), GUILayout.Width(120)))
                {
                    if (on) Audition.Stop(); else Audition.Play(Track);
                }
                GUI.enabled = true;
                AudioCenterWindow.EditInReaper(Track, null, 34);
                using (new EditorGUILayout.VerticalScope())
                {
                    EditorGUIUtility.labelWidth = 60;
                    Audition.Intensity = EditorGUILayout.Slider("Intensity", Audition.Intensity, 0f, 1f);
                    EditorGUIUtility.labelWidth = 130;
                    double at = Audition.MusicPosition(Track);
                    double beat = Math.Max(0, at) / Track.SecondsPerBeat;
                    GUILayout.Label(at < 0 ? "Move the slider while it plays to hear the layers react."
                        : $"Bar {(int)(beat / Track.beatsPerBar) + 1}, beat {(int)beat % Track.beatsPerBar + 1}", RoomGUI.Note);
                }
            }
        }

        void Tempo()
        {
            using (RoomGUI.CardScope("Tempo"))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    Field("bpm", "BPM");
                    if (GUILayout.Button(new GUIContent("Tap", "Click along with the music"), GUILayout.Width(50))) Tap();
                }
                Field("beatsPerBar", "Beats in a bar");
                double body = Track.BodySeconds;
                if (body <= 0) return;
                double bars = body / Track.SecondsPerBeat / Track.beatsPerBar;
                int whole = Math.Max(1, (int)Math.Round(bars));
                // A quarter of a beat off is audible when the loop comes round.
                if (Math.Abs(bars - whole) * Track.beatsPerBar < 0.05)
                {
                    GUILayout.Label($"The loop is {whole} bars, {RoomGUI.Time(body)}.", RoomGUI.Note);
                    return;
                }
                float fit = (float)(whole * Track.beatsPerBar * 60.0 / body);
                RoomGUI.Message($"The loop is {bars:0.00} bars at this tempo, so changes will drift off the beat. " +
                    $"{whole} bars would be {fit:0.##} BPM.", MessageType.Warning, $"Use {fit:0.##}",
                    () => P("bpm").floatValue = fit);
            }
        }

        void Tap()
        {
            double now = EditorApplication.timeSinceStartup;
            if (taps.Count > 0 && now - taps[taps.Count - 1] > 2) taps.Clear();
            taps.Add(now);
            if (taps.Count > 3)
                P("bpm").floatValue = Mathf.Round((float)(60.0 * (taps.Count - 1) / (now - taps[0])) * 2f) / 2f;
        }

        void Layers()
        {
            using (RoomGUI.CardScope("Layers", "Parts that play together and stay in time, such as pads, bass and drums."))
            {
                Field("intro", "Intro (plays once)");
                GUILayout.Space(4);
                var layers = P("layers");
                for (int i = 0; i < layers.arraySize; i++) if (!LayerRow(layers, i)) break;

                var drop = GUILayoutUtility.GetRect(0, layers.arraySize == 0 ? 64 : 30, GUILayout.ExpandWidth(true));
                EditorGUI.DrawRect(drop, RoomGUI.Well);
                RoomGUI.Outline(drop, RoomGUI.Line);
                GUI.Label(drop, "Drop music files here, one for each layer", RoomGUI.Centered);
                var added = RoomGUI.DropArea(drop);
                if (added == null) return;
                foreach (var clip in added)
                {
                    int i = layers.arraySize++;
                    var p = layers.GetArrayElementAtIndex(i);
                    p.FindPropertyRelative("clip").objectReferenceValue = clip;
                    p.FindPropertyRelative("name").stringValue = ObjectNames.NicifyVariableName(clip.name);
                    p.FindPropertyRelative("volumeDb").floatValue = 0f;
                    p.FindPropertyRelative("intensity").animationCurveValue = AnimationCurve.Constant(0f, 1f, 1f);
                }
            }
        }

        bool LayerRow(SerializedProperty layers, int i)
        {
            var p = layers.GetArrayElementAtIndex(i);
            var clip = p.FindPropertyRelative("clip").objectReferenceValue as AudioClip;
            var layer = i < Track.layers.Count ? Track.layers[i] : null;
            bool muted = layer != null && Audition.Muted.Contains(layer);
            var curve = p.FindPropertyRelative("intensity");
            float open = Mathf.Clamp01(curve.animationCurveValue.Evaluate(Audition.Intensity));

            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PropertyField(p.FindPropertyRelative("name"), GUIContent.none, GUILayout.Width(110));
                EditorGUILayout.PropertyField(p.FindPropertyRelative("clip"), GUIContent.none);
                bool mute = GUILayout.Toggle(muted, new GUIContent("Mute", "Only for listening here"), "Button", GUILayout.Width(48));
                if (mute != muted && layer != null) { if (mute) Audition.Muted.Add(layer); else Audition.Muted.Remove(layer); }
                if (GUILayout.Button("×", GUILayout.Width(22))) { layers.DeleteArrayElementAtIndex(i); return false; }
            }
            Lane(GUILayoutUtility.GetRect(0, 46, GUILayout.ExpandWidth(true)), clip, muted ? 0f : open);
            using (new EditorGUILayout.HorizontalScope())
            {
                int preset = EditorGUILayout.Popup(0, PresetNames, GUILayout.Width(150));
                if (preset > 0) curve.animationCurveValue = Preset(preset);
                EditorGUILayout.PropertyField(curve, GUIContent.none, GUILayout.Height(20));
                EditorGUIUtility.labelWidth = 22;
                EditorGUILayout.PropertyField(p.FindPropertyRelative("volumeDb"), new GUIContent("dB"), GUILayout.Width(170));
                EditorGUIUtility.labelWidth = 130;
            }
            GUILayout.Space(8);
            return true;
        }

        void Cues()
        {
            var exits = P("exits");
            for (int i = 0; i < exits.arraySize; i++)
                using (new EditorGUILayout.HorizontalScope())
                {
                    var cue = exits.GetArrayElementAtIndex(i);
                    float beat = cue.floatValue;
                    int perBar = Mathf.Max(1, Track.beatsPerBar);
                    GUILayout.Label($"Bar {(int)(beat / perBar) + 1}, beat {beat % perBar + 1:0.##}", GUILayout.Width(110));
                    EditorGUIUtility.labelWidth = 80;
                    EditorGUILayout.PropertyField(cue, new GUIContent("Beats in"));
                    EditorGUIUtility.labelWidth = 130;
                    if (cue.floatValue < 0f) cue.floatValue = 0f;
                    if (GUILayout.Button("×", GUILayout.Width(22))) { exits.DeleteArrayElementAtIndex(i); return; }
                }
            double at = Audition.MusicPosition(Track);
            string label = at < 0 ? "Add a cue" : "Add a cue at this bar";
            if (!GUILayout.Button(label, GUILayout.Width(160))) return;
            double bar = Track.SecondsPerBeat * Track.beatsPerBar;
            exits.arraySize++;
            exits.GetArrayElementAtIndex(exits.arraySize - 1).floatValue =
                at < 0 ? 0f : (float)(Math.Round(at / bar) * Track.beatsPerBar);
        }

        static AnimationCurve Preset(int i) => i switch
        {
            1 => AnimationCurve.Constant(0f, 1f, 1f),
            2 => AnimationCurve.Linear(0f, 0f, 1f, 1f),
            3 => new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.6f, 0f), new Keyframe(0.8f, 1f), new Keyframe(1f, 1f)),
            _ => new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.2f, 1f), new Keyframe(0.5f, 0f), new Keyframe(1f, 0f))
        };

        /// <summary>The layer on the bar grid, after the intro, as bright as it is loud.</summary>
        void Lane(Rect rect, AudioClip clip, float open)
        {
            EditorGUI.DrawRect(rect, RoomGUI.Well);
            double intro = Track.IntroSeconds, total = intro + Track.BodySeconds;
            if (total <= 0) return;
            float X(double seconds) => rect.x + (float)(rect.width * seconds / total);
            if (clip != null)
            {
                var color = RoomGUI.Cool;
                color.a = Mathf.Lerp(0.2f, 1f, open);
                RoomGUI.Waveform(new Rect(X(intro), rect.y, X(intro + (double)clip.samples / clip.frequency) - X(intro), rect.height), clip, color);
            }
            double bar = Track.SecondsPerBeat * Track.beatsPerBar;
            int every = Mathf.Max(1, Mathf.CeilToInt((float)(total / bar / 32.0)));
            for (int b = 0; b * bar < total + 0.001; b += every) EditorGUI.DrawRect(new Rect(X(b * bar), rect.y, 1, rect.height), RoomGUI.Line);
            foreach (float cue in Track.exits)
            {
                float x = X(cue * Track.SecondsPerBeat);
                if (x > rect.xMax) continue;
                EditorGUI.DrawRect(new Rect(x, rect.y, 2, rect.height), RoomGUI.Warn);
                EditorGUI.DrawRect(new Rect(x, rect.y, 8, 6), RoomGUI.Warn);
            }
            if (intro > 0) GUI.Label(new Rect(rect.x + 4, rect.y, 60, 16), "Intro", EditorStyles.miniLabel);
            double at = Audition.MusicPosition(Track);
            if (at >= 0) EditorGUI.DrawRect(new Rect(X(at), rect.y, 2, rect.height), RoomGUI.Accent);
        }
    }
}
