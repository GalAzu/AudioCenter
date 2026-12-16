using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace AudioCenter.Editing
{
    /// <summary>The cards for layers, randomness, bursts and movement.</summary>
    internal sealed partial class SoundEventEditor
    {
        // ---------- Layers ----------

        void Layers()
        {
            using (RoomGUI.CardScope(null))
            {
                int count = layers.arraySize;
                if (!RoomGUI.Fold("Layers", "Layers", count == 0 ? "none" : string.Join(", ", Sound.layers.Select(l => l.name)))) return;
                GUILayout.Label("More clips that play together with the ones above, such as a click, a body and a tail. " +
                                "Each layer picks its own clip, so a few files give many combinations.", RoomGUI.Note);
                GUILayout.Space(4);
                for (int i = 0; i < layers.arraySize; i++) if (!Layer(i)) break;

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Add layer", GUILayout.Width(90))) AddLayer();
                    GUILayout.FlexibleSpace();
                    int mixes = Combinations(Sound);
                    if (mixes > 1) GUILayout.Label($"{mixes:N0} different combinations", RoomGUI.Note);
                }
            }
        }

        static int Combinations(SoundEvent sound)
        {
            long total = Mathf.Max(1, sound.clips.Count(c => c?.clip != null));
            foreach (var layer in sound.layers)
            {
                int options = layer.clips.Count(c => c?.clip != null);
                // With a chance below 1, "not at all" is one more option.
                if (!layer.muted && options > 0) total *= options + (layer.chance < 1f ? 1 : 0);
                if (total > 1000000) return 1000000;
            }
            return (int)total;
        }

        void AddLayer()
        {
            int i = layers.arraySize++;
            serializedObject.ApplyModifiedProperties();
            // A new array slot copies the one before it, so start from a clean layer instead.
            Undo.RecordObject(Sound, "Add layer");
            Sound.layers[i] = new SoundLayer { name = "Layer " + (i + 1) };
            EditorUtility.SetDirty(Sound);
            serializedObject.Update();
        }

        bool Layer(int i)
        {
            var layer = layers.GetArrayElementAtIndex(i);
            SerializedProperty L(string name) => layer.FindPropertyRelative(name);
            void LayerField(string name, string label) => EditorGUILayout.PropertyField(L(name), new GUIContent(label, L(name).tooltip));
            var list = L("clips");

            RoomGUI.Outline(EditorGUILayout.GetControlRect(false, 1), RoomGUI.Line);
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PropertyField(L("name"), GUIContent.none);
                L("muted").boolValue = GUILayout.Toggle(L("muted").boolValue, new GUIContent("Mute", "Leaves this layer out, also in the game"), EditorStyles.miniButton, GUILayout.Width(48));
                if (GUILayout.Button(new GUIContent("×", "Remove this layer"), GUILayout.Width(22)))
                {
                    layers.DeleteArrayElementAtIndex(i);
                    return false;
                }
            }
            using (new EditorGUI.DisabledScope(L("muted").boolValue))
            {
                bool weighted = L("order").enumValueIndex != (int)PlayOrder.Sequence;
                float total = 0f;
                for (int c = 0; c < list.arraySize; c++) total += list.GetArrayElementAtIndex(c).FindPropertyRelative("weight").floatValue;
                for (int c = 0; c < list.arraySize; c++) if (!ClipRow(list, c, weighted, total)) break;
                Drop(list, 28);

                RoomGUI.Range(L("volumeDb"), "Volume", -40f, 0f, "dB");
                if (!RoomGUI.Fold($"Layer{i}", "More", "order, pitch, delay, chance, game value")) return true;
                LayerField("order", "Play order");
                RoomGUI.Range(L("pitch"), "Extra pitch", -12f, 12f, "st");
                LayerField("sharePitch", "Follow main pitch");
                RoomGUI.Range(L("delay"), "Delay", 0f, 2f, "s");
                LayerField("chance", "Chance to join");
                if (Sound.loop) LayerField("loop", "Loops too");
                else if (Sound.repeats.y > 1) LayerField("timing", "In a burst");
                LayerField("parameter", "Fade by game value");
                if (L("parameter").objectReferenceValue != null) LayerField("blend", "Level over value");
            }
            return true;
        }

        // ---------- Randomness ----------

        struct Feel
        {
            public string name, tip;
            public float volume, pitch, lowHz;
            public RandomShape shape;
        }

        static readonly Feel[] Feels =
        {
            new Feel { name = "Exact", tip = "Always the same. For UI and music.", lowHz = 22000f },
            new Feel { name = "Subtle", tip = "Barely noticed, but no longer a machine.", volume = 1.5f, pitch = 0.4f, lowHz = 18000f, shape = RandomShape.MostlyMiddle },
            new Feel { name = "Natural", tip = "Footsteps, hits and handling.", volume = 3f, pitch = 1f, lowHz = 12000f, shape = RandomShape.MostlyMiddle },
            new Feel { name = "Wild", tip = "Debris, magic and creatures.", volume = 6f, pitch = 4f, lowHz = 5000f }
        };

        static SoundEvent copied;

        void Randomness()
        {
            using (RoomGUI.CardScope("Randomness", "Small differences stop the ear from noticing that a clip repeats."))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    foreach (var feel in Feels)
                        if (GUILayout.Button(new GUIContent(feel.name, feel.tip), EditorStyles.miniButton)) Apply(feel);
                    GUILayout.Space(8);
                    if (GUILayout.Button(new GUIContent("Copy", "Copies randomness, burst and movement"), EditorStyles.miniButton, GUILayout.Width(44))) Copy();
                    using (new EditorGUI.DisabledScope(copied == null))
                        if (GUILayout.Button(new GUIContent("Paste", "Also works with several sounds selected"), EditorStyles.miniButton, GUILayout.Width(44))) Paste();
                }
                GUILayout.Space(4);
                Field("randomShape", "Spread");
                RoomGUI.Range(P("lowPassHz"), "Cut above", 500f, 22000f, "Hz");
                if (P("space").enumValueIndex != (int)SpaceMode.World3D) RoomGUI.Range(P("pan"), "Left / right", -1f, 1f, "");
                Field("randomStart", "Random start");
                Field("probability", "Chance to play");
                RoomGUI.Range(P("delay"), "Delay", 0f, 5f, "s");
            }
        }

        /// <summary>Keeps the loudest level and the middle of the pitch, and changes only how far values may stray.</summary>
        void Apply(Feel feel)
        {
            serializedObject.ApplyModifiedProperties();
            Undo.RecordObjects(targets, "Randomness: " + feel.name);
            foreach (SoundEvent s in targets)
            {
                float middle = (s.pitch.x + s.pitch.y) / 2f;
                s.volumeDb.x = Mathf.Max(Decibels.Silence, s.volumeDb.y - feel.volume);
                s.pitch = new Vector2(middle - feel.pitch, middle + feel.pitch);
                s.lowPassHz = new Vector2(feel.lowHz, 22000f);
                s.randomShape = feel.shape;
                EditorUtility.SetDirty(s);
            }
            serializedObject.Update();
        }

        void Copy()
        {
            if (copied != null) DestroyImmediate(copied);
            copied = Instantiate(Sound);
            copied.hideFlags = HideFlags.HideAndDontSave;
        }

        void Paste()
        {
            serializedObject.ApplyModifiedProperties();
            var from = new SerializedObject(copied);
            foreach (var t in targets)
            {
                var to = new SerializedObject(t);
                foreach (string name in new[]
                {
                    "volumeDb", "pitch", "randomShape", "lowPassHz", "pan", "randomStart", "probability", "delay", "avoidLast",
                    "repeats", "repeatGap", "repeatSpeedUp", "repeatVolumeDb", "repeatPitch", "drift"
                }) to.CopyFromSerializedProperty(from.FindProperty(name));
                to.ApplyModifiedProperties();
            }
            serializedObject.Update();
        }

        // ---------- Burst and movement ----------

        void Burst()
        {
            if (Sound.loop) return;
            using (RoomGUI.CardScope(null))
            {
                var repeats = Sound.repeats;
                if (!RoomGUI.Fold("Burst", "Burst", repeats.y <= 1 ? "plays once" : repeats.x == repeats.y ? $"{repeats.x} times" : $"{repeats.x} to {repeats.y} times")) return;
                GUILayout.Label("One play repeats by itself. For automatic weapons, bouncing objects, typing and rattles.", RoomGUI.Note);
                RoomGUI.Range(P("repeats"), "Times", 1, SoundRoller.MaxParts);
                if (P("repeats").vector2IntValue.y <= 1) return;
                RoomGUI.Range(P("repeatGap"), "Gap", 0.01f, 1f, "s");
                Field("repeatSpeedUp", "Each gap times");
                Field("repeatVolumeDb", "Level per repeat (dB)");
                Field("repeatPitch", "Pitch per repeat (st)");
            }
        }

        void Movement()
        {
            using (RoomGUI.CardScope(null))
            {
                var drift = P("drift");
                if (!RoomGUI.Fold("Movement", "Movement", Sound.drift.IsOn ? Sound.drift.shape.ToString().ToLower() : "off")) return;
                GUILayout.Label("Slow changes while the sound plays, so a loop stays alive. Press Listen and drag.", RoomGUI.Note);
                void D(string name, string label) =>
                    EditorGUILayout.PropertyField(drift.FindPropertyRelative(name), new GUIContent(label, drift.FindPropertyRelative(name).tooltip));
                D("shape", "Shape");
                D("seconds", "One move takes (s)");
                D("volumeDb", "Level dips by (dB)");
                D("semitones", "Pitch moves by (st)");
                D("lowPassHz", "Darkest point (Hz)");
                if (!Sound.drift.IsOn) return;
                DriftGraph(GUILayoutUtility.GetRect(0, 40, GUILayout.ExpandWidth(true)), Sound.drift);
            }
        }

        static void DriftGraph(Rect rect, SoundDrift drift)
        {
            EditorGUI.DrawRect(rect, RoomGUI.Well);
            if (Event.current.type != EventType.Repaint) return;
            var points = new Vector3[120];
            for (int i = 0; i < points.Length; i++)
            {
                float t = i / (points.Length - 1f);
                points[i] = new Vector3(rect.x + t * rect.width, rect.y + 4 + (rect.height - 8) * drift.Evaluate(t * drift.seconds * 4f, 0.3f));
            }
            Handles.color = RoomGUI.Cool;
            Handles.DrawAAPolyLine(2f, points);
        }

        // ---------- Game values ----------

        /// <summary>Sliders for the game values this sound uses, so reactions can be heard without entering Play mode.</summary>
        void PreviewValues()
        {
            var used = new HashSet<AudioParameter>();
            foreach (var p in Sound.parameters) if (p?.parameter != null) used.Add(p.parameter);
            foreach (var l in Sound.layers) if (l?.parameter != null) used.Add(l.parameter);
            if (used.Count == 0) return;
            GUILayout.Label(Application.isPlaying ? "Game values now" : "Try it: press Listen and move the value", RoomGUI.Note);
            foreach (var p in used)
            {
                float now = Application.isPlaying ? p.Value : Audition.Value(p);
                EditorGUI.BeginChangeCheck();
                now = EditorGUILayout.Slider(p.name, now, p.min, p.max);
                if (!EditorGUI.EndChangeCheck()) continue;
                Audition.SetValue(p, now);
                if (Application.isPlaying) p.Value = now;
            }
            GUILayout.Space(4);
        }
    }
}
