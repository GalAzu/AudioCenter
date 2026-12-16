using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace AudioCenter.Editing
{
    /// <summary>Shared look and drawing for every Audio Center editor.</summary>
    internal static class RoomGUI
    {
        public static bool Dark => EditorGUIUtility.isProSkin;
        public static Color Accent => Dark ? new Color(1f, 0.49f, 0.36f) : new Color(0.78f, 0.27f, 0.14f);
        public static Color Cool => Dark ? new Color(0.43f, 0.76f, 0.82f) : new Color(0.1f, 0.42f, 0.5f);
        public static Color Good => Dark ? new Color(0.48f, 0.8f, 0.52f) : new Color(0.15f, 0.5f, 0.22f);
        public static Color Warn => Dark ? new Color(0.96f, 0.76f, 0.35f) : new Color(0.62f, 0.42f, 0f);
        public static Color Well => Dark ? new Color(0.13f, 0.13f, 0.14f) : new Color(0.9f, 0.9f, 0.9f);
        public static Color CardColor => Dark ? new Color(0.255f, 0.255f, 0.265f) : new Color(0.83f, 0.83f, 0.83f);
        public static Color Line => Dark ? new Color(1f, 1f, 1f, 0.09f) : new Color(0f, 0f, 0f, 0.13f);
        public static Color Selected => Dark ? new Color(0.43f, 0.76f, 0.82f, 0.2f) : new Color(0.1f, 0.42f, 0.5f, 0.2f);

        static GUIStyle card, heading, note, big, centered, rightNote;
        public static GUIStyle Card => card ??= new GUIStyle
            { padding = new RectOffset(12, 12, 10, 12), margin = new RectOffset(0, 0, 4, 6) };
        public static GUIStyle Heading => heading ??= new GUIStyle(EditorStyles.boldLabel) { fontSize = 13 };
        public static GUIStyle Big => big ??= new GUIStyle(EditorStyles.boldLabel) { fontSize = 20, wordWrap = true };
        public static GUIStyle Note => note ??= new GUIStyle(EditorStyles.wordWrappedLabel) { fontSize = 11 };
        public static GUIStyle RightNote => rightNote ??= new GUIStyle(EditorStyles.label)
            { fontSize = 11, alignment = TextAnchor.MiddleRight };
        public static GUIStyle Centered => centered ??= new GUIStyle(EditorStyles.label)
            { alignment = TextAnchor.MiddleCenter, wordWrap = true };

        public static readonly GUIContent PlayIcon = EditorGUIUtility.IconContent("PlayButton", "|Listen");
        public static readonly GUIContent StopIcon = EditorGUIUtility.IconContent("PreMatQuad", "|Stop");

        // ---------- Layout ----------

        public static IDisposable CardScope(string title, string explain = null)
        {
            var rect = EditorGUILayout.BeginVertical(Card);
            if (Event.current.type == EventType.Repaint) EditorGUI.DrawRect(rect, CardColor);
            if (title != null) GUILayout.Label(title, Heading);
            if (explain != null) { GUILayout.Label(explain, Note); GUILayout.Space(3); }
            return new EndVertical();
        }

        sealed class EndVertical : IDisposable { public void Dispose() => EditorGUILayout.EndVertical(); }

        public static void Message(string text, MessageType type, string button = null, Action action = null)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.HelpBox(text, type);
                if (button != null && GUILayout.Button(button, GUILayout.Width(96), GUILayout.MinHeight(38))) action();
            }
        }

        /// <summary>True while the Audio Center window draws an inspector inside itself, so shared warnings appear once.</summary>
        public static bool Embedded;

        /// <summary>Explains silence that comes from Unity itself and not from the sound.</summary>
        public static void MuteWarning()
        {
            if (!Embedded && EditorUtility.audioMasterMute)
                Message("Unity's Mute Audio is on, so you will hear nothing from the Editor.", MessageType.Warning,
                    "Unmute", () => EditorUtility.audioMasterMute = false);
        }

        /// <summary>The main action of a view. Drawn flat, because tinting Unity's dark button turns the colour muddy.</summary>
        public static bool ColorButton(string text, Color color, params GUILayoutOption[] options)
        {
            var rect = GUILayoutUtility.GetRect(new GUIContent(text), GUI.skin.button, options);
            bool hit = GUI.Button(rect, GUIContent.none);
            if (Event.current.type == EventType.Repaint)
            {
                bool hover = GUI.enabled && rect.Contains(Event.current.mousePosition);
                if (!GUI.enabled) color.a *= 0.4f;
                else if (hover) color = Color.Lerp(color, Color.white, 0.12f);
                GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, color, 0f, 4f);
                MainButton.Draw(rect, text, false, false, false, false);
            }
            return hit;
        }

        static GUIStyle mainButton;
        static GUIStyle MainButton
        {
            get
            {
                if (mainButton != null) return mainButton;
                mainButton = new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleCenter };
                mainButton.normal.textColor = Dark ? new Color(0.12f, 0.07f, 0.05f) : Color.white;
                return mainButton;
            }
        }

        public static void Range(SerializedProperty vector, string label, float low, float high, string unit, string tip = null)
        {
            var rect = EditorGUILayout.GetControlRect();
            var content = EditorGUI.BeginProperty(rect, new GUIContent(label, tip ?? vector.tooltip), vector);
            rect = EditorGUI.PrefixLabel(rect, content);
            var value = vector.vector2Value;
            const float w = 46f;
            var a = new Rect(rect.x, rect.y, w, rect.height);
            var b = new Rect(rect.xMax - w - 26, rect.y, w, rect.height);
            EditorGUI.BeginChangeCheck();
            value.x = EditorGUI.FloatField(a, (float)Math.Round(value.x, 2));
            EditorGUI.MinMaxSlider(new Rect(a.xMax + 6, rect.y, b.x - a.xMax - 12, rect.height), ref value.x, ref value.y, low, high);
            value.y = EditorGUI.FloatField(b, (float)Math.Round(value.y, 2));
            if (EditorGUI.EndChangeCheck())
            {
                value.x = Mathf.Clamp((float)Math.Round(value.x, 2), low, high);
                value.y = Mathf.Clamp((float)Math.Round(value.y, 2), value.x, high);
                vector.vector2Value = value;
            }
            GUI.Label(new Rect(b.xMax + 4, rect.y, 24, rect.height), unit, EditorStyles.miniLabel);
            EditorGUI.EndProperty();
        }

        public static void Range(SerializedProperty vector, string label, int low, int high)
        {
            var rect = EditorGUILayout.GetControlRect();
            var content = EditorGUI.BeginProperty(rect, new GUIContent(label, vector.tooltip), vector);
            rect = EditorGUI.PrefixLabel(rect, content);
            var value = vector.vector2IntValue;
            EditorGUI.BeginChangeCheck();
            value.x = EditorGUI.IntField(new Rect(rect.x, rect.y, 46, rect.height), value.x);
            GUI.Label(new Rect(rect.x + 50, rect.y, 18, rect.height), "to");
            value.y = EditorGUI.IntField(new Rect(rect.x + 70, rect.y, 46, rect.height), value.y);
            if (EditorGUI.EndChangeCheck())
            {
                value.x = Mathf.Clamp(value.x, low, high);
                value.y = Mathf.Clamp(value.y, value.x, high);
                vector.vector2IntValue = value;
            }
            EditorGUI.EndProperty();
        }

        /// <summary>A card that folds away. The summary says what is set inside while it is closed.</summary>
        public static bool Fold(string key, string title, string summary)
        {
            key = "AudioCenter.Fold." + key;
            bool open = SessionState.GetBool(key, false);
            var rect = EditorGUILayout.GetControlRect(false, 20);
            bool now = EditorGUI.Foldout(rect, open, title, true, FoldTitle);
            float w = FoldTitle.CalcSize(new GUIContent(title)).x + 8;
            if (rect.width > w + 40) GUI.Label(new Rect(rect.x + w, rect.y, rect.width - w, rect.height), summary, RightNote);
            if (now != open) SessionState.SetBool(key, now);
            return now;
        }

        static GUIStyle foldTitle;
        static GUIStyle FoldTitle => foldTitle ??= new GUIStyle(EditorStyles.foldout) { fontSize = 13, fontStyle = FontStyle.Bold };

        public static void Outline(Rect r, Color c)
        {
            EditorGUI.DrawRect(new Rect(r.x, r.y, r.width, 1), c);
            EditorGUI.DrawRect(new Rect(r.x, r.yMax - 1, r.width, 1), c);
            EditorGUI.DrawRect(new Rect(r.x, r.y, 1, r.height), c);
            EditorGUI.DrawRect(new Rect(r.xMax - 1, r.y, 1, r.height), c);
        }

        /// <summary>A level bar on a dB scale. Horizontal when wider than tall.</summary>
        public static void Meter(Rect r, float linear)
        {
            EditorGUI.DrawRect(r, Well);
            float db = Decibels.FromLinear(linear);
            float t = Mathf.InverseLerp(-60f, 0f, db);
            var color = db > -1f ? Accent : db > -12f ? Warn : Good;
            EditorGUI.DrawRect(r.width > r.height
                ? new Rect(r.x, r.y, r.width * t, r.height)
                : new Rect(r.x, r.yMax - r.height * t, r.width, r.height * t), color);
        }

        /// <returns>The clips that were dropped, or null.</returns>
        public static List<AudioClip> DropArea(Rect rect)
        {
            var e = Event.current;
            if ((e.type != EventType.DragUpdated && e.type != EventType.DragPerform) || !rect.Contains(e.mousePosition))
                return null;
            var clips = new List<AudioClip>();
            foreach (var item in DragAndDrop.objectReferences)
            {
                if (item is AudioClip clip) clips.Add(clip);
                else if (item is DefaultAsset && AssetDatabase.IsValidFolder(AssetDatabase.GetAssetPath(item)))
                    foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { AssetDatabase.GetAssetPath(item) }))
                        clips.Add(AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(guid)));
            }
            if (clips.Count == 0) return null;
            DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
            e.Use();
            if (e.type != EventType.DragPerform) return null;
            DragAndDrop.AcceptDrag();
            return clips;
        }

        public static string Time(double seconds) =>
            seconds >= 60 ? $"{(int)seconds / 60}:{seconds % 60:00.0}" : $"{seconds:0.00} s";

        // ---------- Waveforms ----------

        const int WaveWidth = 600, WaveHeight = 72;
        static readonly Dictionary<AudioClip, Texture2D> Waves = new Dictionary<AudioClip, Texture2D>();
        static readonly MethodInfo MinMax = typeof(AudioImporter).Assembly.GetType("UnityEditor.AudioUtil")
            ?.GetMethod("GetMinMaxData", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null,
                new[] { typeof(AudioImporter) }, null);

        public static void Waveform(Rect rect, AudioClip clip, Color color, float playhead = -1f)
        {
            if (Event.current.type != EventType.Repaint) return;
            EditorGUI.DrawRect(rect, Well);
            if (clip == null) { GUI.Label(rect, "No clip", Centered); return; }
            if (!Waves.TryGetValue(clip, out var texture) || texture == null) Waves[clip] = texture = BuildWave(clip);
            var old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, texture, ScaleMode.StretchToFill);
            GUI.color = old;
            if (playhead >= 0f)
                EditorGUI.DrawRect(new Rect(rect.x + rect.width * Mathf.Clamp01(playhead), rect.y, 2, rect.height), Accent);
        }

        public static void ForgetWaveforms()
        {
            foreach (var t in Waves.Values) if (t != null) UnityEngine.Object.DestroyImmediate(t);
            Waves.Clear();
        }

        static Texture2D BuildWave(AudioClip clip)
        {
            var peaks = Peaks(clip);
            var pixels = new Color32[WaveWidth * WaveHeight];
            for (int x = 0; x < WaveWidth; x++)
            {
                float half = Mathf.Max(0.6f, peaks[x] * (WaveHeight / 2f - 2f));
                for (int y = 0; y < WaveHeight; y++)
                {
                    float edge = half - Mathf.Abs(y + 0.5f - WaveHeight / 2f);
                    pixels[y * WaveWidth + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(edge + 0.5f) * 255));
                }
            }
            var texture = new Texture2D(WaveWidth, WaveHeight, TextureFormat.RGBA32, false)
                { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        static float[] Peaks(AudioClip clip)
        {
            var peaks = new float[WaveWidth];
            // Unity keeps an overview from import, which also covers streamed clips. The call is internal,
            // so fall back to the samples if a future version removes it.
            float[] data = null;
            try
            {
                var importer = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(clip)) as AudioImporter;
                if (importer != null && MinMax != null) data = MinMax.Invoke(null, new object[] { importer }) as float[];
            }
            catch (TargetInvocationException) { }
            if ((data == null || data.Length == 0) && clip.loadType == AudioClipLoadType.DecompressOnLoad)
            {
                data = new float[clip.samples * clip.channels];
                clip.GetData(data, 0);
            }
            if (data == null || data.Length == 0) return peaks;
            for (int i = 0; i < data.Length; i++)
            {
                int x = (int)((long)i * WaveWidth / data.Length);
                peaks[x] = Mathf.Max(peaks[x], Mathf.Abs(data[i]));
            }
            // A very short clip has fewer values than columns.
            for (int x = 1; x < WaveWidth; x++) if (data.Length < WaveWidth && peaks[x] == 0f) peaks[x] = peaks[x - 1];
            return peaks;
        }
    }

    internal sealed class WaveformCacheReset : AssetPostprocessor
    {
        void OnPostprocessAudio(AudioClip clip) => RoomGUI.ForgetWaveforms();
    }
}
