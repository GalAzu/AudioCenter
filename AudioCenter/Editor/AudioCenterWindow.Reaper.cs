using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace AudioCenter.Editing
{
    internal sealed partial class AudioCenterWindow
    {
        [SerializeField] bool showLevels, showNames;
        bool? needsUpdate;
        System.Collections.Generic.List<SoundEvent> silent;

        void Reaper()
        {
            using var scroll = new EditorGUILayout.ScrollViewScope(pageScroll);
            pageScroll = scroll.scrollPosition;
            ReaperCard(ref needsUpdate);
            Arrivals();
            ToDo();
            Spotting();
            Levels();
            Names();
        }

        /// <summary>Installs and shows the connection. The setup wizard uses it too.</summary>
        internal static void ReaperCard(ref bool? needsUpdate)
        {
            bool found = ReaperLink.Found, installed = ReaperLink.Installed, live = installed && ReaperLink.Listening;
            needsUpdate ??= ReaperLink.NeedsUpdate;
            string title = live ? "REAPER is connected" : installed ? "REAPER is not listening" : found ? "Connect REAPER" : "REAPER was not found";
            string text = live ? "Make a region, give it a name, and press Send in the Audio Center panel. It arrives here by itself."
                : installed ? "Start REAPER. If it is already open, run the action \"Audio Center - Listen for Unity\". The first time, load it from Scripts/AudioCenter in REAPER's folder. Sending from REAPER works without it."
                : found ? "Copies the Audio Center scripts into REAPER. They use nothing but REAPER itself, and your render settings are put back after every send."
                : "Install REAPER and start it once. If yours is a portable install, choose its folder.";
            using (RoomGUI.CardScope(title, text))
            using (new EditorGUILayout.HorizontalScope())
            {
                var dot = GUILayoutUtility.GetRect(16, 26, GUILayout.Width(16));
                Handles.color = live ? RoomGUI.Good : installed ? RoomGUI.Warn : RoomGUI.Line;
                Handles.DrawSolidDisc(new Vector3(dot.x + 7, dot.center.y), Vector3.forward, 5f);
                bool install = false;
                if (found && !installed) install = RoomGUI.ColorButton("Connect REAPER", RoomGUI.Accent, GUILayout.Width(150), GUILayout.Height(26));
                else if (installed && needsUpdate == true) install = RoomGUI.ColorButton("Update the scripts", RoomGUI.Accent, GUILayout.Width(150), GUILayout.Height(26));
                if (install)
                {
                    string error = ReaperLink.Install();
                    needsUpdate = null;
                    EditorUtility.DisplayDialog("REAPER", error ?? "The scripts are in place.\n\nRestart REAPER if you let it listen at startup. Otherwise open the Actions list, choose New action > Load ReaScript, and pick \"Audio Center - Listen for Unity\" in Scripts/AudioCenter.", "OK");
                    GUIUtility.ExitGUI();
                }
                if (GUILayout.Button("Choose folder", GUILayout.Width(110), GUILayout.Height(26)))
                {
                    string folder = EditorUtility.OpenFolderPanel("REAPER's resource folder", found ? ReaperLink.Folder : "", "");
                    if (folder.Length > 0)
                    {
                        if (File.Exists(folder + "/reaper.ini")) ReaperLink.Folder = folder;
                        else EditorUtility.DisplayDialog("Not REAPER's folder", "There is no reaper.ini in that folder. In REAPER, use Options > Show REAPER resource path to find it.", "OK");
                    }
                    needsUpdate = null;
                    GUIUtility.ExitGUI();
                }
                GUILayout.FlexibleSpace();
                if (found) GUILayout.Label(new GUIContent(ReaperLink.Folder, ReaperLink.Folder), RoomGUI.RightNote, GUILayout.MinWidth(0), GUILayout.Height(26));
            }
        }

        static T Load<T>(string guid) where T : UnityEngine.Object =>
            string.IsNullOrEmpty(guid) ? null : AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid));

        void Arrivals()
        {
            using (RoomGUI.CardScope("Arrivals"))
            {
                ReaperBridge.PlayArrivals = EditorGUILayout.ToggleLeft("Play each delivery when it arrives", ReaperBridge.PlayArrivals);
                if (ReaperBridge.Deliveries.Count == 0) { GUILayout.Label("Nothing has arrived since Unity started.", RoomGUI.Note); return; }
                foreach (var d in ReaperBridge.Deliveries.Take(15).ToList())
                {
                    var clip = Load<AudioClip>(d.clip);
                    if (clip == null) continue;
                    var asset = Load<ScriptableObject>(d.asset);
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button(RoomGUI.PlayIcon, GUILayout.Width(28), GUILayout.Height(24))) { if (asset != null) Listen(asset); else Audition.Play(clip); }
                        var wave = GUILayoutUtility.GetRect(110, 24, GUILayout.Width(110));
                        RoomGUI.Waveform(wave, clip, d.isNew ? RoomGUI.Accent : RoomGUI.Cool);
                        if (GUILayout.Button(asset != null ? asset.name : clip.name, EditorStyles.label, GUILayout.Height(24)) && asset != null) Show(asset);
                        GUILayout.FlexibleSpace();
                        if (d.rename.Length > 0 && asset != null && GUILayout.Button($"Rename to \"{d.rename}\"", GUILayout.Height(24)))
                        {
                            string error = AssetDatabase.RenameAsset(AssetDatabase.GetAssetPath(asset), d.rename);
                            if (error.Length > 0) ShowNotification(new GUIContent(error));
                            else { d.rename = ""; ReaperBridge.SaveLog(); }
                            GUIUtility.ExitGUI();
                        }
                        GUILayout.Label($"{d.what} · {d.time}", RoomGUI.RightNote, GUILayout.Width(170), GUILayout.Height(24));
                        if (GUILayout.Button("Edit in REAPER", GUILayout.Width(110), GUILayout.Height(24))) ReaperLink.Edit(clip);
                    }
                }
            }
        }

        void Show(ScriptableObject asset)
        {
            tab = 0;
            kind = asset is MusicTrack ? 1 : 0;
            Pick(asset);
            GUIUtility.ExitGUI();
        }

        void ToDo()
        {
            silent ??= RoomAssets.All<SoundEvent>().Where(s => !s.HasSound).ToList();
            silent.RemoveAll(s => s == null);
            using (RoomGUI.CardScope("Still silent", silent.Count == 0 ? "Every sound in the project has audio."
                : "These sounds have no audio yet. REAPER can make an empty, named region for each one. Fill it, send it, and it lands in the right sound."))
            {
                if (silent.Count == 0) return;
                GUILayout.Label(string.Join(", ", silent.Take(20).Select(s => s.name)) + (silent.Count > 20 ? $" and {silent.Count - 20} more" : ""), RoomGUI.Note);
                using (new EditorGUI.DisabledScope(!ReaperLink.Listening))
                    if (GUILayout.Button($"Make {silent.Count} region{(silent.Count == 1 ? "" : "s")} in REAPER", GUILayout.Width(200), GUILayout.Height(26))) ReaperLink.AskFor(silent);
            }
        }

        void Spotting()
        {
            using (RoomGUI.CardScope("Play session", "Record what plays in the game, then open it in REAPER: one track for each bus, every sound where it was heard."))
            using (new EditorGUILayout.HorizontalScope())
            {
                if (SpottingRecorder.Recording) { if (RoomGUI.ColorButton("Stop", RoomGUI.Accent, GUILayout.Width(100), GUILayout.Height(26))) SpottingRecorder.Stop(); }
                else
                    using (new EditorGUI.DisabledScope(!EditorApplication.isPlaying))
                        if (GUILayout.Button("Record", GUILayout.Width(100), GUILayout.Height(26))) SpottingRecorder.Start();
                int n = SpottingRecorder.Heard.Count;
                GUILayout.Label(SpottingRecorder.Recording ? $"Recording. {n} heard" : n > 0 ? $"{n} sounds" : EditorApplication.isPlaying ? "Ready" : "Enter Play mode first.", GUILayout.Height(26));
                GUILayout.FlexibleSpace();
                using (new EditorGUI.DisabledScope(SpottingRecorder.Recording || n == 0 || !ReaperLink.Listening))
                    if (GUILayout.Button("Open in REAPER", GUILayout.Width(130), GUILayout.Height(26))) ReaperLink.AskToSpot(SpottingRecorder.Heard);
            }
        }

        void Levels()
        {
            using (RoomGUI.CardScope(null))
            {
                showLevels = EditorGUILayout.Foldout(showLevels, "Levels for each kind of sound", true);
                if (!showLevels) return;
                GUILayout.Label("REAPER evens sounds out to these levels when it sends. Music keeps the mix you made, and layers are never changed. The whole team shares these through ProjectSettings/AudioCenterReaper.json.", RoomGUI.Note);
                var levels = ReaperLevels.Current;
                EditorGUI.BeginChangeCheck();
                foreach (var row in levels.rows)
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        GUILayout.Label(row.kind == "ui" ? "UI" : ObjectNames.NicifyVariableName(row.kind), GUILayout.Width(80));
                        row.mode = ReaperLevels.Modes[EditorGUILayout.Popup(Mathf.Max(0, Array.IndexOf(ReaperLevels.Modes, row.mode)), ReaperLevels.ModeNames, GUILayout.Width(180))];
                        using (new EditorGUI.DisabledScope(row.mode == "off"))
                        {
                            row.target = Mathf.Clamp(EditorGUILayout.DelayedFloatField(row.target, GUILayout.Width(50)), -60f, 0f);
                            GUILayout.Label(new GUIContent("no peak over", "A limiter holds peaks under this, in dB"), GUILayout.Width(84));
                            row.ceiling = Mathf.Clamp(EditorGUILayout.DelayedFloatField(row.ceiling, GUILayout.Width(50)), -24f, 0f);
                        }
                        row.channels = EditorGUILayout.Popup(row.channels == 1 ? 0 : 1, new[] { "Mono", "Stereo" }, GUILayout.Width(80)) + 1;
                    }
                if (EditorGUI.EndChangeCheck()) levels.Save();
                if (GUILayout.Button("Back to standard", GUILayout.Width(130))) { GUIUtility.keyboardControl = 0; ReaperLevels.Reset(); GUIUtility.ExitGUI(); }
            }
        }

        void Names()
        {
            using (RoomGUI.CardScope(null))
            {
                showNames = EditorGUILayout.Foldout(showNames, "How to name regions", true);
                if (!showNames) return;
                void Line(string name, string means)
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        GUILayout.Label(name, EditorStyles.boldLabel, GUILayout.Width(190));
                        GUILayout.Label(means, RoomGUI.Note);
                    }
                }
                Line("step_grass_01, _02, _03", "One sound with three variations");
                Line("ui_click", "Goes to the UI bus, with no position");
                Line("vo_guard_hello", "A line of speech");
                Line("amb_forest", "A loop for zones and emitters");
                Line("mus_battle", "Music. Tempo and time signature come from the session");
                Line("mus_battle@drums", "One layer of the music, from the track or folder called drums");
                Line("A marker called loop", "Everything before it in the region plays once, as the intro");
                Line("A marker called exit", "A good moment to leave the music");
            }
        }
    }
}
