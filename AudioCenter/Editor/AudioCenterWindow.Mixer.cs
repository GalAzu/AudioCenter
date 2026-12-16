using System.Linq;
using UnityEditor;
using UnityEngine;

namespace AudioCenter.Editing
{
    internal sealed partial class AudioCenterWindow
    {
        [SerializeField] AudioBus pickedBus;
        Editor busEditor;

        void Mixer()
        {
            var settings = RoomAssets.Settings;
            if (settings == null)
            {
                GUILayout.Space(12);
                RoomGUI.Message("Run setup to create the buses.", MessageType.Info, "Open setup", SetupWizard.Open);
                return;
            }
            var runner = GameAudio.RunnerOrNull;
            using var scroll = new EditorGUILayout.ScrollViewScope(pageScroll);
            pageScroll = scroll.scrollPosition;
            GUILayout.Space(6);
            GUILayout.Label(runner == null ? "Faders are the level you ship. Press Play to see meters and use mute and solo."
                : "Fader moves are kept when you leave Play mode. Mute and solo are not.", RoomGUI.Note);
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(6);
                foreach (var bus in settings.buses) if (bus != null) Strip(bus, runner);
                if (GUILayout.Button("+\nBus", GUILayout.Width(44), GUILayout.Height(260)))
                {
                    var bus = RoomAssets.Create<AudioBus>(RoomAssets.FolderFor(typeof(AudioBus)), "New Bus", b =>
                        b.parent = settings.buses.FirstOrDefault(x => x != null && x.parent == null));
                    Undo.RecordObject(settings, "Add bus");
                    settings.buses.Add(bus);
                    EditorUtility.SetDirty(settings);
                    pickedBus = bus;
                }
                GUILayout.FlexibleSpace();
            }
            BusDetail();
            MixStates(runner);
        }

        void Strip(AudioBus bus, AudioRunner runner)
        {
            BusState state = null;
            if (runner != null) state = runner.GetBus(bus);
            var r = GUILayoutUtility.GetRect(92, 260, GUILayout.Width(92));
            EditorGUI.DrawRect(r, bus == pickedBus ? RoomGUI.Selected : RoomGUI.CardColor);
            EditorGUI.DrawRect(new Rect(r.x, r.y, r.width, 5), bus.color);
            GUI.Label(new Rect(r.x + 2, r.y + 8, r.width - 4, 18), bus.name, new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleCenter });
            GUI.Label(new Rect(r.x, r.y + 24, r.width, 14), bus.parent != null ? "to " + bus.parent.name : "output", EditorStyles.centeredGreyMiniLabel);

            var track = new Rect(r.x + 26, r.y + 46, 20, 140);
            EditorGUI.BeginChangeCheck();
            // A gentle curve gives the top of the fader, where mixing happens, more travel.
            float position = Mathf.Pow(Mathf.InverseLerp(-60f, 0f, bus.levelDb), 2f);
            position = GUI.VerticalSlider(track, position, 1f, 0f);
            if (EditorGUI.EndChangeCheck()) SetLevel(bus, Mathf.Lerp(-60f, 0f, Mathf.Sqrt(position)));
            foreach (int db in new[] { 0, -6, -12, -24, -48 })
                GUI.Label(new Rect(r.x + 1, r.y + 46 + 5 + (1f - Mathf.Pow(Mathf.InverseLerp(-60f, 0f, db), 2f)) * 130 - 7, 26, 14), db.ToString(), EditorStyles.miniLabel);
            RoomGUI.Meter(new Rect(r.x + 54, r.y + 48, 12, 136), state?.peak ?? 0f);
            if (state != null && state.duckDb + state.stateDb < -0.1f)
            {
                // How far ducking and mix states push this bus down right now.
                float depth = Mathf.Clamp01((state.duckDb + state.stateDb) / -24f);
                EditorGUI.DrawRect(new Rect(r.x + 70, r.y + 48, 5, 136 * depth), RoomGUI.Warn);
            }

            EditorGUI.BeginChangeCheck();
            float level = EditorGUI.DelayedFloatField(new Rect(r.x + 14, r.y + 192, 46, 18), Mathf.Round(bus.levelDb * 10f) / 10f);
            if (EditorGUI.EndChangeCheck()) SetLevel(bus, Mathf.Clamp(level, -60f, 0f));
            GUI.Label(new Rect(r.x + 62, r.y + 192, 24, 18), "dB", EditorStyles.miniLabel);

            GUI.enabled = state != null;
            bool muted = GUI.Toggle(new Rect(r.x + 14, r.y + 214, 30, 18), state?.muted ?? false, new GUIContent("M", "Mute"), EditorStyles.miniButtonLeft);
            bool solo = GUI.Toggle(new Rect(r.x + 44, r.y + 214, 30, 18), state?.solo ?? false, new GUIContent("S", "Solo"), EditorStyles.miniButtonRight);
            GUI.enabled = true;
            if (state != null)
            {
                if (muted != state.muted) GameAudio.SetBusMuted(bus, muted);
                if (solo != state.solo) runner.SetSolo(bus, solo);
                GUI.Label(new Rect(r.x, r.y + 236, r.width, 16), $"{state.voices} on, player {state.volume * 100f:0}%", EditorStyles.centeredGreyMiniLabel);
            }
            var e = Event.current;
            if (e.type == EventType.MouseDown && r.Contains(e.mousePosition)) { pickedBus = bus; GUIUtility.keyboardControl = 0; e.Use(); }
        }

        static void SetLevel(AudioBus bus, float db)
        {
            Undo.RecordObject(bus, "Bus level");
            bus.levelDb = Mathf.Round(db * 10f) / 10f;
            EditorUtility.SetDirty(bus);
        }

        void BusDetail()
        {
            if (pickedBus == null) { GUILayout.Label("Click a strip to edit its ducking, colour and limits.", RoomGUI.Note); return; }
            using (RoomGUI.CardScope(pickedBus.name))
            {
                Editor.CreateCachedEditor(pickedBus, null, ref busEditor);
                busEditor.OnInspectorGUI();
                if (GUILayout.Button("Show in Project", GUILayout.Width(130))) EditorGUIUtility.PingObject(pickedBus);
            }
        }

        static void MixStates(AudioRunner runner)
        {
            using (RoomGUI.CardScope("Mix states", "Temporary mixes such as Underwater or Low Health. Hear them here in Play mode."))
            {
                var states = RoomAssets.All<MixState>();
                foreach (var state in states)
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        GUI.enabled = runner != null;
                        bool on = runner != null && runner.IsStateActive(state);
                        bool want = GUILayout.Toggle(on, on ? "On" : "Off", "Button", GUILayout.Width(44));
                        if (want != on) { if (want) runner.PushState(state); else runner.PopState(state); }
                        GUI.enabled = true;
                        GUILayout.Label(state.name, GUILayout.Width(150));
                        GUILayout.Label(string.Join("   ", state.changes.Where(c => c.bus != null).Select(c => $"{c.bus.name} {c.changeDb:0} dB")), RoomGUI.Note);
                        if (GUILayout.Button("Edit", GUILayout.Width(50))) Selection.activeObject = state;
                    }
                if (GUILayout.Button("New mix state", GUILayout.Width(130)))
                    Selection.activeObject = RoomAssets.Create<MixState>(RoomAssets.FolderFor(typeof(MixState)), "New Mix State");
            }
        }
    }
}
