using System.Linq;
using UnityEditor;
using UnityEngine;

namespace SoundDesk.Editing
{
    internal static class SceneMenu
    {
        static GameObject Make(string name, MenuCommand command)
        {
            var go = new GameObject(name);
            GameObjectUtility.SetParentAndAlign(go, command.context as GameObject);
            if (command.context == null && SceneView.lastActiveSceneView != null) go.transform.position = SceneView.lastActiveSceneView.pivot;
            Undo.RegisterCreatedObjectUndo(go, "Create " + name);
            Selection.activeObject = go;
            return go;
        }

        [MenuItem("GameObject/SoundDesk/Emitter", false, 10)]
        static void Emitter(MenuCommand c) => Make("Sound Emitter", c).AddComponent<SoundEmitter>();

        [MenuItem("GameObject/SoundDesk/Music", false, 11)]
        static void Music(MenuCommand c) => Make("Music", c).AddComponent<MusicStarter>();

        [MenuItem("GameObject/SoundDesk/Random Ambience", false, 12)]
        static void Ambience(MenuCommand c) => Make("Random Ambience", c).AddComponent<RandomAmbience>();

        [MenuItem("GameObject/SoundDesk/Zone (3D)", false, 13)]
        static void Zone3D(MenuCommand c)
        {
            var go = Make("Audio Zone", c);
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = Vector3.one * 5f;
            go.AddComponent<AudioZone>();
        }

        [MenuItem("GameObject/SoundDesk/Zone (2D)", false, 14)]
        static void Zone2D(MenuCommand c)
        {
            var go = Make("Audio Zone", c);
            var box = go.AddComponent<BoxCollider2D>();
            box.isTrigger = true;
            box.size = Vector2.one * 5f;
            go.AddComponent<AudioZone>();
        }

        [MenuItem("Assets/Create/SoundDesk/Sounds From Selected Clips", false, -10)]
        static void FromClips()
        {
            var made = ClipImport.Plan(Selection.GetFiltered<AudioClip>(SelectionMode.DeepAssets))
                .Select(g => ClipImport.Create(g, SetupWizard.DefaultSpace)).ToArray();
            AssetDatabase.SaveAssets();
            Selection.objects = made;
        }

        [MenuItem("Assets/Create/SoundDesk/Sounds From Selected Clips", true)]
        static bool CanFromClips() => Selection.GetFiltered<AudioClip>(SelectionMode.DeepAssets).Length > 0;

        [MenuItem("Tools/SoundDesk/Check Project", priority = 2)]
        static void Check() => SoundDeskWindow.Open(3);
    }
}
