using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace AudioCenter.Editing
{
    /// <summary>First-time setup in five short steps. Every step can be skipped and repeated.</summary>
    internal sealed class SetupWizard : EditorWindow
    {
        static readonly string[] Steps = { "Your game", "Mixer", "Your audio", "REAPER", "Try it" };
        const string SeenKey = "AudioCenter.WizardSeen", SpaceKey = "AudioCenter.DefaultSpace";

        [SerializeField] int step;
        [SerializeField] bool duckMusic = true;
        [SerializeField] bool[] optional = { true, true, true };
        [SerializeField] List<AudioClip> clips = new List<AudioClip>();
        [SerializeField] string done = "";
        Vector2 scroll;
        List<ClipImport.Group> plan;
        bool? needsUpdate;

        /// <summary>What new sounds use. Chosen in step one and kept for each project.</summary>
        public static SpaceMode DefaultSpace
        {
            get => int.TryParse(EditorUserSettings.GetConfigValue(SpaceKey), out int v) ? (SpaceMode)v
                : EditorSettings.defaultBehaviorMode == EditorBehaviorMode.Mode2D ? SpaceMode.World2D : SpaceMode.World3D;
            set => EditorUserSettings.SetConfigValue(SpaceKey, ((int)value).ToString());
        }

        [InitializeOnLoadMethod]
        static void OpenOnce()
        {
            if (Application.isBatchMode) return;
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (EditorUserSettings.GetConfigValue(SeenKey) == "1" || RoomAssets.Settings != null) return;
                EditorUserSettings.SetConfigValue(SeenKey, "1");
                Open();
            };
        }

        [MenuItem("Tools/Audio Center/Setup", priority = 1)]
        public static void Open()
        {
            var w = GetWindow<SetupWizard>(true, "Audio Center setup");
            w.minSize = new Vector2(600, 520);
            w.ShowUtility();
        }

        void OnGUI()
        {
            GUILayout.Space(12);
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(16);
                for (int i = 0; i < Steps.Length; i++)
                {
                    var r = GUILayoutUtility.GetRect(0, 26, GUILayout.ExpandWidth(true));
                    GUI.Label(new Rect(r.x, r.y, r.width, 18), $"{i + 1}  {Steps[i]}", i == step ? EditorStyles.boldLabel : EditorStyles.label);
                    EditorGUI.DrawRect(new Rect(r.x, r.yMax - 4, r.width - 6, 3), i <= step ? RoomGUI.Accent : RoomGUI.Line);
                    if (GUI.Button(r, GUIContent.none, GUIStyle.none)) step = i;
                }
                GUILayout.Space(16);
            }
            GUILayout.Space(10);
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(16);
                using (var view = new EditorGUILayout.ScrollViewScope(scroll))
                {
                    scroll = view.scrollPosition;
                    if (step == 0) Game(); else if (step == 1) Mixer(); else if (step == 2) Audio(); else if (step == 3) Reaper(); else Try();
                }
                GUILayout.Space(16);
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(16);
                GUI.enabled = step > 0;
                if (GUILayout.Button("Back", GUILayout.Width(90), GUILayout.Height(30))) step--;
                GUI.enabled = true;
                GUILayout.FlexibleSpace();
                if (step < Steps.Length - 1 ? RoomGUI.ColorButton(step == 1 ? "Create and continue" : "Continue", RoomGUI.Accent, GUILayout.Width(160), GUILayout.Height(30))
                                            : RoomGUI.ColorButton("Open Audio Center", RoomGUI.Accent, GUILayout.Width(160), GUILayout.Height(30)))
                    Next();
                GUILayout.Space(16);
            }
            GUILayout.Space(12);
        }

        void Next()
        {
            if (step == 1) CreateMixer(optional[0], optional[1], optional[2], duckMusic);
            if (step == 2) CreateSounds();
            if (step < Steps.Length - 1) { step++; scroll = Vector2.zero; }
            else { AudioCenterWindow.Open(0); Close(); }
            GUIUtility.ExitGUI();
        }

        void Game()
        {
            GUILayout.Label("What kind of game is it?", RoomGUI.Big);
            GUILayout.Label("This only sets the starting point for new sounds. You can mix both in one project.", RoomGUI.Note);
            GUILayout.Space(10);
            using (new EditorGUILayout.HorizontalScope())
            {
                Choice("2D", "Sounds pan left and right and fade with distance.\n\nPlatformers, top-down, puzzle", SpaceMode.World2D);
                Choice("3D", "Sounds come from all around, with distance and walls.\n\nFirst and third person, open world", SpaceMode.World3D);
            }
        }

        static void Choice(string title, string text, SpaceMode mode)
        {
            var r = GUILayoutUtility.GetRect(100, 170, GUILayout.ExpandWidth(true));
            r.width -= 8;
            bool on = DefaultSpace == mode;
            EditorGUI.DrawRect(r, on ? RoomGUI.Selected : RoomGUI.CardColor);
            RoomGUI.Outline(r, on ? RoomGUI.Cool : RoomGUI.Line);
            GUI.Label(new Rect(r.x + 16, r.y + 14, r.width - 32, 30), title, RoomGUI.Big);
            GUI.Label(new Rect(r.x + 16, r.y + 52, r.width - 32, 110), text, EditorStyles.wordWrappedLabel);
            if (GUI.Button(r, GUIContent.none, GUIStyle.none)) DefaultSpace = mode;
        }

        void Mixer()
        {
            GUILayout.Label("Your mixer", RoomGUI.Big);
            GUILayout.Label("A bus is a group of sounds with one volume. Players get a slider for each.", RoomGUI.Note);
            GUILayout.Space(8);
            if (RoomAssets.Settings != null)
                EditorGUILayout.HelpBox("This project already has a mixer. Anything missing is added. Nothing is replaced.", MessageType.Info);
            using (RoomGUI.CardScope(null))
            {
                GUI.enabled = false;
                EditorGUILayout.ToggleLeft("Master, Music and Effects", true);
                GUI.enabled = true;
                optional[0] = EditorGUILayout.ToggleLeft("Dialogue", optional[0]);
                optional[1] = EditorGUILayout.ToggleLeft("Ambience", optional[1]);
                optional[2] = EditorGUILayout.ToggleLeft("UI, which keeps playing while the game is paused", optional[2]);
                GUILayout.Space(6);
                GUI.enabled = optional[0];
                duckMusic = EditorGUILayout.ToggleLeft("Lower the music while someone speaks", duckMusic);
                GUI.enabled = true;
            }
            GUILayout.Label("Files go in Assets/AudioCenter. Unity's voice limit is raised if it is too low.", RoomGUI.Note);
        }

        /// <summary>Adds what is missing and keeps what is there, so it is safe to run again.</summary>
        internal static AudioCenterSettings CreateMixer(bool dialogue, bool ambience, bool ui, bool duck)
        {
            var settings = RoomAssets.Settings;
            if (settings == null)
                settings = RoomAssets.Create<AudioCenterSettings>(RoomAssets.Root + "/Resources", AudioCenterSettings.ResourceName);
            AudioBus Bus(string name, Color color, AudioBus parent, bool pauses = true)
            {
                var bus = settings.buses.FirstOrDefault(b => b != null && b.name == name);
                if (bus != null) return bus;
                bus = RoomAssets.Create<AudioBus>(RoomAssets.FolderFor(typeof(AudioBus)), name, b =>
                { b.color = color; b.parent = parent; b.pausesWithGame = pauses; });
                settings.buses.Add(bus);
                return bus;
            }
            var master = Bus("Master", new Color(0.62f, 0.62f, 0.66f), null);
            var music = Bus("Music", new Color(0.36f, 0.66f, 0.72f), master);
            var effects = Bus("Effects", new Color(0.93f, 0.46f, 0.33f), master);
            if (ambience) Bus("Ambience", new Color(0.46f, 0.69f, 0.42f), master);
            if (dialogue)
            {
                var voice = Bus("Dialogue", new Color(0.91f, 0.72f, 0.31f), master);
                if (duck && music.ducking.All(d => d.whenPlaying != voice))
                {
                    music.ducking.Add(new DuckRule { whenPlaying = voice });
                    EditorUtility.SetDirty(music);
                }
            }
            if (ui) Bus("UI", new Color(0.68f, 0.53f, 0.82f), master, false);
            if (settings.defaultBus == null) settings.defaultBus = effects;
            if (settings.musicBus == null) settings.musicBus = music;
            if (ProjectChecker.RealVoices < settings.maxVoices + 8) ProjectChecker.SetRealVoices(settings.maxVoices + 8);
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            return settings;
        }

        void Audio()
        {
            GUILayout.Label("Bring in your audio", RoomGUI.Big);
            GUILayout.Label("Step_01, Step_02 and Step_03 become one sound with three variations. Long files become music, and stems of equal length become its layers.", RoomGUI.Note);
            GUILayout.Space(8);
            var drop = GUILayoutUtility.GetRect(0, 80, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(drop, RoomGUI.Well);
            RoomGUI.Outline(drop, RoomGUI.Line);
            GUI.Label(drop, "Drag audio files or folders here from the Project window", RoomGUI.Centered);
            var added = RoomGUI.DropArea(drop);
            if (added != null) { clips = clips.Union(added).ToList(); plan = null; }
            if (clips.Count == 0) { GUILayout.Label("Nothing yet? Continue, and use the example sounds.", RoomGUI.Note); return; }
            plan ??= ClipImport.Plan(clips);
            using (RoomGUI.CardScope($"{plan.Count(g => g.include)} to create"))
                foreach (var group in plan)
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        group.include = EditorGUILayout.Toggle(group.include, GUILayout.Width(18));
                        if (GUILayout.Button(RoomGUI.PlayIcon, GUILayout.Width(28))) Audition.Play(group.clips[0]);
                        group.name = EditorGUILayout.TextField(group.name);
                        group.music = EditorGUILayout.Popup(group.music ? 1 : 0, new[] { "Sound", "Music" }, GUILayout.Width(70)) == 1;
                        GUILayout.Label($"{group.clips.Count} file{(group.clips.Count == 1 ? "" : "s")}", GUILayout.Width(56));
                    }
            if (GUILayout.Button("Clear", GUILayout.Width(70))) { clips.Clear(); plan = null; }
        }

        void CreateSounds()
        {
            if (clips.Count == 0) return;
            plan ??= ClipImport.Plan(clips);
            int count = 0;
            foreach (var group in plan.Where(g => g.include)) { ClipImport.Create(group, DefaultSpace); count++; }
            AssetDatabase.SaveAssets();
            done = $"Created {count} from your files.";
            clips.Clear();
            plan = null;
        }

        void Reaper()
        {
            GUILayout.Label("Do you work in REAPER?", RoomGUI.Big);
            GUILayout.Label("Optional. Regions in a session become sounds and music here, and go back to REAPER with one click. Skip this if you use something else.", RoomGUI.Note);
            GUILayout.Space(8);
            AudioCenterWindow.ReaperCard(ref needsUpdate);
        }

        void Try()
        {
            GUILayout.Label("Ready", RoomGUI.Big);
            if (done.Length > 0) GUILayout.Label(done, RoomGUI.Note);
            using (RoomGUI.CardScope("Hear it working", "Creates a small playable scene with footsteps, a fire, a cave, layered music and speech. Example files go in Assets/AudioCenter/Examples."))
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Make the 2D demo", GUILayout.Height(30))) Demo(false);
                    if (GUILayout.Button("Make the 3D demo", GUILayout.Height(30))) Demo(true);
                }
            using (RoomGUI.CardScope("Add sound to your scene", "No code needed. Right-click in the Hierarchy and choose Audio Center."))
            {
                GUILayout.Label("Emitter: a fire, river or machine that loops in the world.", RoomGUI.Note);
                GUILayout.Label("Zone: changes ambience, music or mix while the player is inside.", RoomGUI.Note);
                GUILayout.Label("Music: starts a track with the scene.", RoomGUI.Note);
                GUILayout.Label("For hits, pickups and doors, add a Sound Trigger to the object.", RoomGUI.Note);
            }
            using (RoomGUI.CardScope("For programmers", "One field and one call:"))
                EditorGUILayout.SelectableLabel("[SerializeField] SoundEvent jump;\njump.Play(transform.position);", EditorStyles.textArea, GUILayout.Height(40));
        }

        static void Demo(bool is3D)
        {
            if (!UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            DemoBuilder.Build(is3D);
            GUIUtility.ExitGUI();
        }
    }
}
