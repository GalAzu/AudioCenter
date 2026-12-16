using System.Linq;
using UnityEditor;
using UnityEngine;

namespace SoundDesk.Editing
{
    internal sealed partial class SoundDeskWindow
    {
        [SerializeField] AudioBus pickedBus;
        Editor busEditor;

        void Mixer()
        {
            var settings = DeskAssets.Settings;
            if (settings == null)
            {
                GUILayout.Space(12);
                DeskGUI.Message("Run setup to create the buses.", MessageType.Info, "Open setup", SetupWizard.Open);
                return;
            }
            var desk = AudioDesk.RunnerOrNull;
            using var scroll = new EditorGUILayout.ScrollViewScope(pageScroll);
            pageScroll = scroll.scrollPosition;
            GUILayout.Space(6);
            GUILayout.Label(desk == null ? "Faders are the level you ship. Press Play to see meters and use mute and solo."
                : "Fader moves are kept when you leave Play mode. Mute and solo are not.", DeskGUI.Note);
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(6);
                foreach (var bus in settings.buses) if (bus != null) Strip(bus, desk);
                if (GUILayout.Button("+\nBus", GUILayout.Width(44), GUILayout.Height(260)))
                {
                    var bus = DeskAssets.Create<AudioBus>(DeskAssets.FolderFor(typeof(AudioBus)), "New Bus", b =>
                        b.parent = settings.buses.FirstOrDefault(x => x != null && x.parent == null));
                    Undo.RecordObject(settings, "Add bus");
                    settings.buses.Add(bus);
                    EditorUtility.SetDirty(settings);
                    pickedBus = bus;
                }
                GUILayout.FlexibleSpace();
            }
            BusDetail();
            MixStates(desk);
        }

        void Strip(AudioBus bus, DeskRunner desk)
        {
            BusState state = null;
            if (desk != null) state = desk.GetBus(bus);
            var r = GUILayoutUtility.GetRect(92, 260, GUILayout.Width(92));
            EditorGUI.DrawRect(r, bus == pickedBus ? DeskGUI.Selected : DeskGUI.CardColor);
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
            DeskGUI.Meter(new Rect(r.x + 54, r.y + 48, 12, 136), state?.peak ?? 0f);
            if (state != null && state.duckDb + state.stateDb < -0.1f)
            {
                // How far ducking and mix states push this bus down right now.
                float depth = Mathf.Clamp01((state.duckDb + state.stateDb) / -24f);
                EditorGUI.DrawRect(new Rect(r.x + 70, r.y + 48, 5, 136 * depth), DeskGUI.Warn);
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
                if (muted != state.muted) AudioDesk.SetBusMuted(bus, muted);
                if (solo != state.solo) desk.SetSolo(bus, solo);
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
            if (pickedBus == null) { GUILayout.Label("Click a strip to edit its ducking, colour and limits.", DeskGUI.Note); return; }
            using (DeskGUI.CardScope(pickedBus.name))
            {
                Editor.CreateCachedEditor(pickedBus, null, ref busEditor);
                busEditor.OnInspectorGUI();
                if (GUILayout.Button("Show in Project", GUILayout.Width(130))) EditorGUIUtility.PingObject(pickedBus);
            }
        }

        static void MixStates(DeskRunner desk)
        {
            using (DeskGUI.CardScope("Mix states", "Temporary mixes such as Underwater or Low Health. Hear them here in Play mode."))
            {
                var states = DeskAssets.All<MixState>();
                foreach (var state in states)
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        GUI.enabled = desk != null;
                        bool on = desk != null && desk.IsStateActive(state);
                        bool want = GUILayout.Toggle(on, on ? "On" : "Off", "Button", GUILayout.Width(44));
                        if (want != on) { if (want) desk.PushState(state); else desk.PopState(state); }
                        GUI.enabled = true;
                        GUILayout.Label(state.name, GUILayout.Width(150));
                        GUILayout.Label(string.Join("   ", state.changes.Where(c => c.bus != null).Select(c => $"{c.bus.name} {c.changeDb:0} dB")), DeskGUI.Note);
                        if (GUILayout.Button("Edit", GUILayout.Width(50))) Selection.activeObject = state;
                    }
                if (GUILayout.Button("New mix state", GUILayout.Width(130)))
                    Selection.activeObject = DeskAssets.Create<MixState>(DeskAssets.FolderFor(typeof(MixState)), "New Mix State");
            }
        }
    }
}
