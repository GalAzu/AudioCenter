using System.Linq;
using UnityEditor;
using UnityEngine;

namespace AudioCenter.Editing
{
    [CustomEditor(typeof(SoundEvent)), CanEditMultipleObjects]
    internal sealed partial class SoundEventEditor : Editor
    {
        static readonly string[] SpaceNames = { "Flat", "2D world", "3D world" };
        static readonly string[] SpaceHelp =
        {
            "Same level everywhere. For UI, music stings and voice-over.",
            "Pans left and right and fades with distance. For 2D games.",
            "Placed in the world around the listener. For 3D games."
        };

        SerializedProperty clips, parameters, layers;
        bool more;
        int dragHandle;
        float graphScale;

        SoundEvent Sound => (SoundEvent)target;
        SerializedProperty P(string name) => serializedObject.FindProperty(name);
        void Field(string name, string label = null)
        {
            var p = P(name);
            EditorGUILayout.PropertyField(p, new GUIContent(label ?? p.displayName, p.tooltip), true);
        }

        void OnEnable()
        {
            clips = P("clips");
            parameters = P("parameters");
            layers = P("layers");
            more = SessionState.GetBool("AudioCenter.More", false);
        }

        public override bool RequiresConstantRepaint() => Audition.IsPlaying || Application.isPlaying;

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUIUtility.labelWidth = 130;
            RoomGUI.MuteWarning();
            PlayBar();
            if (!serializedObject.isEditingMultipleObjects) { Clips(); Layers(); }
            Tone();
            Randomness();
            Burst();
            Movement();
            Space();
            Limits();
            Parameters();
            Extras();
            serializedObject.ApplyModifiedProperties();
        }

        void PlayBar()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUI.enabled = Sound.HasSound;
                if (RoomGUI.ColorButton("▶  Listen", RoomGUI.Accent, GUILayout.Height(30), GUILayout.Width(104)))
                    foreach (var t in targets) Audition.Play((SoundEvent)t);
                GUI.enabled = true;
                if (targets.Length == 1 && !Sound.loop && Sound.container == null &&
                    GUILayout.Button(new GUIContent("× 10", "Plays ten in a row, to hear how much they differ"), GUILayout.Height(30), GUILayout.Width(44)))
                    Audition.PlayMany(Sound, 10);
                if (GUILayout.Button("Stop", GUILayout.Height(30), GUILayout.Width(50))) Audition.Stop();
                if (targets.Length == 1) AudioCenterWindow.EditInReaper(Sound, Audition.LastClip, 30);
                GUILayout.Label(Sound.HasSound
                    ? string.IsNullOrEmpty(Audition.LastNote) ? "Click again to hear the next variation." : Audition.LastNote
                    : "Drop audio files below to start.", RoomGUI.Note, GUILayout.Height(30));
            }
        }

        void Clips()
        {
            using (RoomGUI.CardScope("Clips"))
            {
                if (Sound.container != null)
                    EditorGUILayout.HelpBox("A Random Container is set under Extras, so these clips are not used.", MessageType.Info);
                var order = P("order");
                bool weighted = order.enumValueIndex != (int)PlayOrder.Sequence;
                float total = Sound.clips.Where(c => c != null && c.clip != null).Sum(c => Mathf.Max(0f, c.weight));
                for (int i = 0; i < clips.arraySize; i++) if (!ClipRow(clips, i, weighted, total)) break;

                Drop(clips, clips.arraySize == 0 ? 64 : 30);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (clips.arraySize > 1) Field("order", "Play order");
                    else GUILayout.FlexibleSpace();
                    if (GUILayout.Button("Add empty", GUILayout.Width(80))) Add(clips, null);
                }
                if (order.enumValueIndex == (int)PlayOrder.RandomNoRepeat && clips.arraySize > 2)
                    EditorGUILayout.IntSlider(P("avoidLast"), 1, Mathf.Min(16, clips.arraySize - 1),
                        new GUIContent("Do not repeat last", P("avoidLast").tooltip));
            }
        }

        static void Drop(SerializedProperty list, float height)
        {
            var drop = GUILayoutUtility.GetRect(0, height, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(drop, RoomGUI.Well);
            RoomGUI.Outline(drop, RoomGUI.Line);
            GUI.Label(drop, "Drop audio files here", RoomGUI.Centered);
            var added = RoomGUI.DropArea(drop);
            if (added != null) foreach (var clip in added) Add(list, clip);
            GUILayout.Space(4);
        }

        static void Add(SerializedProperty list, AudioClip clip)
        {
            int i = list.arraySize++;
            var p = list.GetArrayElementAtIndex(i);
            p.FindPropertyRelative("clip").objectReferenceValue = clip;
            p.FindPropertyRelative("weight").floatValue = 1f;
            p.FindPropertyRelative("volumeDb").floatValue = 0f;
        }

        static bool ClipRow(SerializedProperty list, int i, bool weighted, float total)
        {
            var p = list.GetArrayElementAtIndex(i);
            var clipProperty = p.FindPropertyRelative("clip");
            var weight = p.FindPropertyRelative("weight");
            var clip = clipProperty.objectReferenceValue as AudioClip;

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(RoomGUI.PlayIcon, GUILayout.Width(30), GUILayout.Height(40)))
                    Audition.Play(clip, p.FindPropertyRelative("volumeDb").floatValue);
                var wave = GUILayoutUtility.GetRect(60, 40, GUILayout.ExpandWidth(true));
                RoomGUI.Waveform(wave, clip, RoomGUI.Cool, Audition.Playhead(clip));
                if (clip != null)
                    GUI.Label(new Rect(wave.x + 4, wave.y, wave.width - 8, 14), RoomGUI.Time(clip.length), EditorStyles.miniLabel);
                using (new EditorGUILayout.VerticalScope(GUILayout.Width(190)))
                {
                    EditorGUILayout.PropertyField(clipProperty, GUIContent.none);
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        EditorGUIUtility.labelWidth = 22;
                        EditorGUILayout.PropertyField(p.FindPropertyRelative("volumeDb"), new GUIContent("dB", "Trim for this clip"), GUILayout.Width(70));
                        EditorGUIUtility.labelWidth = 46;
                        GUI.enabled = weighted;
                        EditorGUILayout.PropertyField(weight, new GUIContent("Weight", "Higher plays more often"), GUILayout.Width(80));
                        GUI.enabled = true;
                        EditorGUIUtility.labelWidth = 130;
                        GUILayout.Label(weighted && total > 0f ? $"{weight.floatValue / total * 100f:0}%" : "", EditorStyles.miniLabel);
                    }
                }
                if (GUILayout.Button(new GUIContent("×", "Remove"), GUILayout.Width(22), GUILayout.Height(40)))
                {
                    list.DeleteArrayElementAtIndex(i);
                    return false;
                }
            }
            GUILayout.Space(3);
            return true;
        }

        void Tone()
        {
            using (RoomGUI.CardScope("Sound"))
            {
                Field("bus");
                RoomGUI.Range(P("volumeDb"), "Volume", -40f, 0f, "dB");
                RoomGUI.Range(P("pitch"), "Pitch", -12f, 12f, "st");
                Field("loop");
                Field("fadeIn", "Fade in (s)");
                Field("fadeOut", "Fade out (s)");
            }
        }

        void Space()
        {
            using (RoomGUI.CardScope("Where it is heard"))
            {
                var space = P("space");
                EditorGUI.showMixedValue = space.hasMultipleDifferentValues;
                EditorGUI.BeginChangeCheck();
                int mode = GUILayout.Toolbar(space.enumValueIndex, SpaceNames, GUILayout.Height(24));
                if (EditorGUI.EndChangeCheck()) space.enumValueIndex = mode;
                EditorGUI.showMixedValue = false;
                GUILayout.Label(SpaceHelp[Mathf.Clamp(space.enumValueIndex, 0, 2)], RoomGUI.Note);
                if (space.enumValueIndex == 0) return;

                GUILayout.Space(4);
                DistanceGraph();
                Field("falloff");
                Field("minDistance", "Full level within");
                Field("maxDistance", "Silent beyond");
                Field("occlusion", "Muffled by walls");
                Field("farLowPassHz", "Far away, cut above");
                if (space.enumValueIndex == (int)SpaceMode.World3D)
                {
                    Field("spread");
                    Field("doppler");
                    Field("reverbZoneMix", "Reverb zones");
                }
            }
        }

        /// <summary>Level over distance. Drag the two handles. In Play mode, dots show the copies playing now.</summary>
        void DistanceGraph()
        {
            var min = P("minDistance");
            var max = P("maxDistance");
            var rect = GUILayoutUtility.GetRect(0, 110, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(rect, RoomGUI.Well);
            if (dragHandle == 0) graphScale = Mathf.Max(1f, max.floatValue * 1.25f);
            var plot = new Rect(rect.x + 8, rect.y + 10, rect.width - 16, rect.height - 30);
            float X(float distance) => plot.x + plot.width * Mathf.Clamp01(distance / graphScale);

            var e = Event.current;
            int id = GUIUtility.GetControlID(FocusType.Passive);
            if (e.type == EventType.MouseDown && rect.Contains(e.mousePosition) && e.button == 0)
            {
                dragHandle = Mathf.Abs(e.mousePosition.x - X(min.floatValue)) < Mathf.Abs(e.mousePosition.x - X(max.floatValue)) ? 1 : 2;
                GUIUtility.hotControl = id;
                e.Use();
            }
            else if (e.type == EventType.MouseDrag && GUIUtility.hotControl == id)
            {
                float d = Mathf.Max(0.01f, (e.mousePosition.x - plot.x) / plot.width * graphScale);
                d = Mathf.Round(d * 10f) / 10f;
                if (dragHandle == 1) min.floatValue = Mathf.Clamp(d, 0.1f, max.floatValue - 0.1f);
                else max.floatValue = Mathf.Max(d, min.floatValue + 0.1f);
                e.Use();
            }
            else if (e.type == EventType.MouseUp && GUIUtility.hotControl == id)
            {
                GUIUtility.hotControl = 0;
                dragHandle = 0;
                e.Use();
            }
            EditorGUIUtility.AddCursorRect(rect, MouseCursor.ResizeHorizontal);
            if (e.type != EventType.Repaint) return;

            var falloff = (Falloff)P("falloff").enumValueIndex;
            float Level(float d) => Attenuation.Evaluate(falloff, min.floatValue, max.floatValue, d);
            var points = new Vector3[80];
            for (int i = 0; i < points.Length; i++)
            {
                float d = graphScale * i / (points.Length - 1);
                points[i] = new Vector3(X(d), plot.yMax - plot.height * Level(d));
            }
            Handles.color = RoomGUI.Cool;
            Handles.DrawAAPolyLine(3f, points);
            foreach (float d in new[] { min.floatValue, max.floatValue })
            {
                EditorGUI.DrawRect(new Rect(X(d) - 1, plot.y, 2, plot.height), RoomGUI.Accent);
                GUI.Label(new Rect(X(d) - 30, plot.yMax + 2, 60, 16), $"{d:0.#} m", EditorStyles.centeredGreyMiniLabel);
            }
            var runner = GameAudio.RunnerOrNull;
            if (runner == null) return;
            Handles.color = RoomGUI.Warn;
            foreach (var v in runner.Active)
                if (v.InUse && !v.Waiting && v.Sound == Sound)
                    Handles.DrawSolidDisc(new Vector3(X(v.Distance), plot.yMax - plot.height * Level(v.Distance)), Vector3.forward, 4f);
        }

        void Limits()
        {
            using (RoomGUI.CardScope("Limits", "Keeps busy moments clear. The defaults suit most sounds."))
            {
                Field("maxInstances", "Copies at once");
                if (P("maxInstances").intValue > 0) Field("whenFull", "When full");
                Field("cooldown", "Gap between plays (s)");
                Field("priority");
            }
        }

        void Parameters()
        {
            using (RoomGUI.CardScope("Reacts to the game", "Let a game value such as speed or health change this sound."))
            {
                for (int i = 0; i < parameters.arraySize; i++)
                {
                    var p = parameters.GetArrayElementAtIndex(i);
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        EditorGUILayout.PropertyField(p.FindPropertyRelative("parameter"), GUIContent.none);
                        var t = p.FindPropertyRelative("target");
                        EditorGUI.BeginChangeCheck();
                        EditorGUILayout.PropertyField(t, GUIContent.none, GUILayout.Width(110));
                        // Each target uses other units, so an old curve would be nonsense.
                        if (EditorGUI.EndChangeCheck())
                            p.FindPropertyRelative("curve").animationCurveValue = DefaultCurve((ParameterTarget)t.enumValueIndex);
                        EditorGUILayout.PropertyField(p.FindPropertyRelative("curve"), GUIContent.none, GUILayout.MinWidth(60), GUILayout.Height(22));
                        if (GUILayout.Button("×", GUILayout.Width(22))) { parameters.DeleteArrayElementAtIndex(i); break; }
                    }
                }
                PreviewValues();
                if (GUILayout.Button("Add reaction", GUILayout.Width(110)))
                {
                    int i = parameters.arraySize++;
                    var p = parameters.GetArrayElementAtIndex(i);
                    p.FindPropertyRelative("parameter").objectReferenceValue = null;
                    p.FindPropertyRelative("target").enumValueIndex = (int)ParameterTarget.PitchSemitones;
                    p.FindPropertyRelative("curve").animationCurveValue = DefaultCurve(ParameterTarget.PitchSemitones);
                }
            }
        }

        static AnimationCurve DefaultCurve(ParameterTarget t) => t switch
        {
            ParameterTarget.VolumeDb => AnimationCurve.Linear(0f, -40f, 1f, 0f),
            ParameterTarget.LowPassHz => AnimationCurve.EaseInOut(0f, 500f, 1f, 22000f),
            _ => AnimationCurve.Linear(0f, 0f, 1f, 12f)
        };

        void Extras()
        {
            using (RoomGUI.CardScope(null))
            {
                EditorGUI.BeginChangeCheck();
                more = EditorGUILayout.Foldout(more, "Extras: captions, slow motion, container", true);
                if (EditorGUI.EndChangeCheck()) SessionState.SetBool("AudioCenter.More", more);
                if (!more) return;
                Field("caption");
                Field("followTimeScale", "Follow slow motion");
                Field("skipOutOfRange", "Skip when too far");
                Field("container", "Random Container");
            }
        }
    }
}
