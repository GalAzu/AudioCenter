using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace AudioCenter.Editing
{
    /// <summary>The main window: library, mixer, live view, project check and REAPER.</summary>
    internal sealed partial class AudioCenterWindow : EditorWindow
    {
        static readonly string[] Tabs = { "Library", "Mixer", "Live", "Check", "Reaper" };
        static readonly (string label, Type type)[] Kinds =
        {
            ("Sounds", typeof(SoundEvent)), ("Music", typeof(MusicTrack)), ("Surfaces", typeof(SurfaceSet)),
            ("Parameters", typeof(AudioParameter)), ("Mix states", typeof(MixState)), ("Banks", typeof(SoundBank))
        };

        [SerializeField] int tab;
        [SerializeField] int kind;
        [SerializeField] string search = "";
        [SerializeField] List<ScriptableObject> picked = new List<ScriptableObject>();
        [SerializeField] Vector2 listScroll, detailScroll, pageScroll;

        List<ScriptableObject> assets;
        Editor detail;
        double nextRepaint;

        [MenuItem("Tools/Audio Center/Open Audio Center %#m", priority = 0)]
        public static void Open() => GetWindow<AudioCenterWindow>("Audio Center");

        public static void Open(int tab)
        {
            var w = GetWindow<AudioCenterWindow>("Audio Center");
            w.tab = tab;
            w.Focus();
        }

        void OnEnable()
        {
            minSize = new Vector2(640, 380);
            titleContent = new GUIContent("Audio Center", EditorGUIUtility.IconContent("AudioSource Icon").image);
            EditorApplication.projectChanged += Refresh;
            ReaperBridge.Changed += Refresh;
            Undo.undoRedoPerformed += Repaint;
        }

        void OnDisable()
        {
            EditorApplication.projectChanged -= Refresh;
            ReaperBridge.Changed -= Refresh;
            Undo.undoRedoPerformed -= Repaint;
            if (detail != null) DestroyImmediate(detail);
            var runner = GameAudio.RunnerOrNull;
            if (runner != null) runner.Metering = false;
        }

        void Refresh() { assets = null; issues = null; silent = null; needsUpdate = null; Repaint(); }

        // Keeps the connection light honest while nothing else redraws.
        void OnInspectorUpdate() { if (tab == 4) Repaint(); }

        void Update()
        {
            var runner = GameAudio.RunnerOrNull;
            if (runner != null) { runner.Metering = true; Sample(runner); }
            if (runner == null && !Audition.IsPlaying) return;
            if (EditorApplication.timeSinceStartup < nextRepaint) return;
            nextRepaint = EditorApplication.timeSinceStartup + 1.0 / 30;
            Repaint();
        }

        void OnGUI()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                tab = GUILayout.Toolbar(tab, Tabs, EditorStyles.toolbarButton, GUILayout.Width(400));
                GUILayout.FlexibleSpace();
                if (Audition.IsPlaying && GUILayout.Button("Stop preview", EditorStyles.toolbarButton)) Audition.Stop();
                if (GUILayout.Button("Setup", EditorStyles.toolbarButton)) SetupWizard.Open();
            }
            RoomGUI.MuteWarning();
            if (tab == 0) Library();
            else if (tab == 1) Mixer();
            else if (tab == 2) Live();
            else if (tab == 3) Check();
            else Reaper();
        }

        // ---------- Library ----------

        void Library()
        {
            var type = Kinds[kind].type;
            assets ??= AssetDatabase.FindAssets("t:" + type.Name)
                .Select(g => AssetDatabase.LoadAssetAtPath<ScriptableObject>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(a => a != null).OrderBy(a => a.name, StringComparer.OrdinalIgnoreCase).ToList();
            picked.RemoveAll(a => a == null);

            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUILayout.VerticalScope(GUILayout.Width(250)))
                {
                    GUILayout.Space(4);
                    EditorGUI.BeginChangeCheck();
                    kind = EditorGUILayout.Popup(kind, Kinds.Select(k => k.label).ToArray());
                    if (EditorGUI.EndChangeCheck()) { assets = null; picked.Clear(); GUIUtility.ExitGUI(); }
                    search = EditorGUILayout.TextField(search, EditorStyles.toolbarSearchField);
                    AssetList(type);
                    if (GUILayout.Button("New " + ObjectNames.NicifyVariableName(type.Name).ToLowerInvariant(), GUILayout.Height(24)))
                        Pick(RoomAssets.Create(type, RoomAssets.FolderFor(type), "New " + ObjectNames.NicifyVariableName(type.Name)));
                    if (kind <= 1) DropFiles();
                    GUILayout.Space(6);
                }
                var line = GUILayoutUtility.GetRect(1, 1, GUILayout.Width(1), GUILayout.ExpandHeight(true));
                EditorGUI.DrawRect(line, RoomGUI.Line);
                using (new EditorGUILayout.VerticalScope()) Detail();
            }
        }

        void Pick(ScriptableObject asset)
        {
            assets = null;
            search = "";
            picked.Clear();
            picked.Add(asset);
            GUIUtility.keyboardControl = 0;
        }

        void AssetList(Type type)
        {
            using var scroll = new EditorGUILayout.ScrollViewScope(listScroll, GUILayout.ExpandHeight(true));
            listScroll = scroll.scrollPosition;
            var shown = assets.Where(a => a != null && (search.Length == 0 || Matches(a))).ToList();
            if (shown.Count == 0)
                GUILayout.Label(search.Length > 0 ? "Nothing matches." : kind <= 1 ? "Nothing here yet. Drop audio files below." : "Nothing here yet.", RoomGUI.Note);
            // Only visible rows are drawn, so a library with thousands of sounds still scrolls smoothly.
            const float h = 24f;
            var area = GUILayoutUtility.GetRect(0, shown.Count * h, GUILayout.ExpandWidth(true));
            int first = Mathf.Max(0, (int)(listScroll.y / h) - 1), last = Mathf.Min(shown.Count, first + (int)(position.height / h) + 3);
            for (int i = first; i < last; i++) Row(new Rect(area.x, area.y + i * h, area.width, h), shown, i);
        }

        bool Matches(ScriptableObject a)
        {
            if (a.name.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return a is SoundEvent s && s.bus != null && s.bus.name.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        void Row(Rect r, List<ScriptableObject> shown, int i)
        {
            var asset = shown[i];
            var bus = asset is SoundEvent s ? s.bus : asset is MusicTrack t ? t.bus : asset as AudioBus;
            if (Event.current.type == EventType.Repaint)
            {
                if (picked.Contains(asset)) EditorGUI.DrawRect(r, RoomGUI.Selected);
                if (bus != null) EditorGUI.DrawRect(new Rect(r.x, r.y + 2, 4, r.height - 4), bus.color);
            }
            bool playable = asset is SoundEvent || asset is MusicTrack;
            if (playable && GUI.Button(new Rect(r.x + 8, r.y + 2, 26, r.height - 4), RoomGUI.PlayIcon)) Listen(asset);
            float x = playable ? r.x + 40 : r.x + 10;
            // Two sounds may share a name in different folders.
            bool twin = i > 0 && shown[i - 1].name == asset.name || i + 1 < shown.Count && shown[i + 1].name == asset.name;
            string label = twin ? $"{asset.name}  ({Path.GetFileName(Path.GetDirectoryName(AssetDatabase.GetAssetPath(asset)))})" : asset.name;
            GUI.Label(new Rect(x, r.y + 3, r.xMax - x - 34, 18), label);
            if (asset is SoundEvent sound)
            {
                var runner = GameAudio.RunnerOrNull;
                int playing = runner != null && runner.Events.TryGetValue(sound, out var state) ? state.playing : 0;
                GUI.Label(new Rect(r.xMax - 34, r.y + 3, 30, 18), playing > 0 ? "▶" + playing : sound.clips.Count.ToString(), RoomGUI.RightNote);
            }
            var e = Event.current;
            if (e.type == EventType.ContextClick && r.Contains(e.mousePosition))
            {
                if (!picked.Contains(asset)) { picked.Clear(); picked.Add(asset); }
                RowMenu();
                e.Use();
            }
            if (e.type != EventType.MouseDown || e.button != 0 || !r.Contains(e.mousePosition)) return;
            if (e.clickCount == 2) EditorGUIUtility.PingObject(asset);
            if (e.control || e.command) { if (!picked.Remove(asset)) picked.Add(asset); }
            else if (e.shift && picked.Count > 0)
            {
                int from = Mathf.Max(0, shown.IndexOf(picked[0]));
                var anchor = picked[0];
                picked.Clear();
                picked.Add(anchor);
                for (int k = Mathf.Min(from, i); k <= Mathf.Max(from, i); k++) if (shown[k] != anchor) picked.Add(shown[k]);
            }
            else { picked.Clear(); picked.Add(asset); detailScroll = Vector2.zero; }
            // Draggable onto components in the scene.
            DragAndDrop.PrepareStartDrag();
            DragAndDrop.objectReferences = picked.ToArray<UnityEngine.Object>();
            GUIUtility.hotControl = 0;
            GUIUtility.keyboardControl = 0;
            e.Use();
        }

        static void Listen(ScriptableObject asset)
        {
            if (asset is SoundEvent sound) Audition.Play(sound);
            else if (asset is MusicTrack track) { if (Audition.Track == track) Audition.Stop(); else Audition.Play(track); }
        }

        internal static IEnumerable<AudioClip> ClipsOf(ScriptableObject asset) =>
            asset is SoundEvent s ? s.clips.Where(c => c != null && c.clip != null).Select(c => c.clip) :
            asset is MusicTrack t ? t.layers.Where(l => l != null && l.clip != null).Select(l => l.clip) : Enumerable.Empty<AudioClip>();

        /// <summary>A button for sounds and music that came from REAPER. Draws nothing for the rest.</summary>
        internal static void EditInReaper(ScriptableObject asset, AudioClip heard, float height)
        {
            var clip = ReaperOrigin.Of(heard) != null && ClipsOf(asset).Contains(heard) ? heard : ClipsOf(asset).FirstOrDefault(c => ReaperOrigin.Of(c) != null);
            if (clip != null && GUILayout.Button(new GUIContent("Edit in REAPER", clip.name), GUILayout.Height(height), GUILayout.Width(110))) ReaperLink.Edit(clip);
        }

        void RowMenu()
        {
            var menu = new GenericMenu();
            menu.AddItem(new GUIContent("Show in Project"), false, () => EditorGUIUtility.PingObject(picked[0]));
            var fromReaper = ClipsOf(picked[0]).FirstOrDefault(c => ReaperOrigin.Of(c) != null);
            if (fromReaper != null) menu.AddItem(new GUIContent("Edit in REAPER"), false, () => ReaperLink.Edit(fromReaper));
            menu.AddItem(new GUIContent("Duplicate"), false, () =>
            {
                foreach (var a in picked.ToList())
                {
                    string path = AssetDatabase.GetAssetPath(a);
                    AssetDatabase.CopyAsset(path, AssetDatabase.GenerateUniqueAssetPath(path));
                }
                Refresh();
            });
            menu.AddSeparator("");
            menu.AddItem(new GUIContent("Move to trash"), false, () =>
            {
                string what = picked.Count == 1 ? $"\"{picked[0].name}\"" : $"{picked.Count} items";
                if (!EditorUtility.DisplayDialog("Move to trash", $"Move {what} to the trash? Objects that use it will be silent.", "Move to trash", "Cancel")) return;
                foreach (var a in picked.ToList()) AssetDatabase.MoveAssetToTrash(AssetDatabase.GetAssetPath(a));
                picked.Clear();
                Refresh();
            });
            menu.ShowAsContext();
        }

        void DropFiles()
        {
            var drop = GUILayoutUtility.GetRect(0, 54, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(drop, RoomGUI.Well);
            RoomGUI.Outline(drop, RoomGUI.Line);
            GUI.Label(drop, "Drop audio files or folders here\nNumbered files become one sound", RoomGUI.Centered);
            var clips = RoomGUI.DropArea(drop);
            if (clips == null) return;
            var made = ClipImport.Plan(clips).Select(g => ClipImport.Create(g, SetupWizard.DefaultSpace) as ScriptableObject).ToList();
            assets = null;
            kind = made.Any(m => m is SoundEvent) ? 0 : 1;
            picked = made.Where(m => m.GetType() == Kinds[kind].type).ToList();
            ShowNotification(new GUIContent($"Created {made.Count}"));
        }

        void Detail()
        {
            if (picked.Count == 0)
            {
                GUILayout.FlexibleSpace();
                GUILayout.Label("Choose something on the left.\nHold Shift or Cmd/Ctrl to edit several at once.", RoomGUI.Centered);
                GUILayout.FlexibleSpace();
                return;
            }
            var targets = picked.ToArray<UnityEngine.Object>();
            if (detail == null || !detail.targets.SequenceEqual(targets))
            {
                if (detail != null) DestroyImmediate(detail);
                detail = Editor.CreateEditor(targets);
            }
            using var scroll = new EditorGUILayout.ScrollViewScope(detailScroll);
            detailScroll = scroll.scrollPosition;
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(8);
                using (new EditorGUILayout.VerticalScope())
                {
                    GUILayout.Space(6);
                    if (picked.Count > 1) GUILayout.Label($"{picked.Count} selected", RoomGUI.Big);
                    else
                    {
                        EditorGUI.BeginChangeCheck();
                        string name = EditorGUILayout.DelayedTextField(picked[0].name, new GUIStyle(EditorStyles.textField) { fontSize = 16, fixedHeight = 26 }, GUILayout.Height(26));
                        if (EditorGUI.EndChangeCheck() && name.Trim().Length > 0)
                        {
                            string error = AssetDatabase.RenameAsset(AssetDatabase.GetAssetPath(picked[0]), name.Trim());
                            if (!string.IsNullOrEmpty(error)) ShowNotification(new GUIContent(error));
                            assets = null;
                        }
                    }
                    GUILayout.Space(6);
                    RoomGUI.Embedded = true;
                    try { detail.OnInspectorGUI(); }
                    finally { RoomGUI.Embedded = false; }
                    GUILayout.Space(12);
                }
                GUILayout.Space(8);
            }
        }

        // ---------- Check ----------

        List<Issue> issues;

        void Check()
        {
            issues ??= ProjectChecker.Run();
            using var scroll = new EditorGUILayout.ScrollViewScope(pageScroll);
            pageScroll = scroll.scrollPosition;
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label(issues.Count == 0 ? "Everything looks good" : $"{issues.Count} to look at", RoomGUI.Big);
                GUILayout.FlexibleSpace();
                var safe = issues.Where(i => i.fix != null && i.fixLabel != null && i.fixLabel != "Open setup").ToList();
                if (safe.Count > 1 && GUILayout.Button($"Fix all {safe.Count}", GUILayout.Width(100), GUILayout.Height(26)))
                {
                    foreach (var i in safe) i.fix();
                    issues = null;
                    GUIUtility.ExitGUI();
                }
                if (GUILayout.Button("Check again", GUILayout.Width(100), GUILayout.Height(26))) { issues = null; GUIUtility.ExitGUI(); }
            }
            foreach (var issue in issues)
                using (RoomGUI.CardScope(null))
                using (new EditorGUILayout.HorizontalScope())
                {
                    var dot = GUILayoutUtility.GetRect(14, 14, GUILayout.Width(14));
                    Handles.color = issue.level == MessageType.Error ? RoomGUI.Accent : issue.level == MessageType.Warning ? RoomGUI.Warn : RoomGUI.Cool;
                    Handles.DrawSolidDisc(new Vector3(dot.x + 5, dot.y + 10), Vector3.forward, 5f);
                    using (new EditorGUILayout.VerticalScope())
                    {
                        GUILayout.Label(issue.title, EditorStyles.boldLabel);
                        GUILayout.Label(issue.detail, RoomGUI.Note);
                    }
                    if (issue.target != null && GUILayout.Button("Show", GUILayout.Width(60), GUILayout.Height(24)))
                    {
                        Selection.activeObject = issue.target;
                        EditorGUIUtility.PingObject(issue.target);
                    }
                    if (issue.fixLabel != null && GUILayout.Button(issue.fixLabel, GUILayout.Width(130), GUILayout.Height(24)))
                    {
                        issue.fix();
                        issues = null;
                        GUIUtility.ExitGUI();
                    }
                }
            LoudnessCard();
            MemoryTable();
        }

        void MemoryTable()
        {
            var clips = ProjectChecker.ClipsInUse(RoomAssets.All<SoundEvent>(), RoomAssets.All<MusicTrack>());
            if (clips.Count == 0) return;
            using (RoomGUI.CardScope("Memory", $"About {clips.Sum(ProjectChecker.Memory) / 1048576f:0.0} MB if all {clips.Count} clips were loaded at once. Estimated. Largest first."))
            {
                var largest = clips.OrderByDescending(ProjectChecker.Memory).Take(12).ToList();
                float most = Mathf.Max(1f, ProjectChecker.Memory(largest[0]));
                foreach (var clip in largest)
                {
                    var r = EditorGUILayout.GetControlRect();
                    if (GUI.Button(new Rect(r.x, r.y, 190, r.height), clip.name, EditorStyles.label)) EditorGUIUtility.PingObject(clip);
                    float w = r.width - 400;
                    EditorGUI.DrawRect(new Rect(r.x + 195, r.y + 4, w * ProjectChecker.Memory(clip) / most, r.height - 8), RoomGUI.Cool);
                    GUI.Label(new Rect(r.xMax - 200, r.y, 200, r.height), $"{ProjectChecker.Memory(clip) / 1024f:0} KB · {ObjectNames.NicifyVariableName(clip.loadType.ToString())}", RoomGUI.RightNote);
                }
            }
        }
    }
}
