using UnityEditor;
using UnityEngine;

namespace AudioCenter.Editing
{
    [CustomEditor(typeof(AudioBus)), CanEditMultipleObjects]
    internal sealed class AudioBusEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            SerializedProperty P(string name) => serializedObject.FindProperty(name);
            EditorGUILayout.PropertyField(P("parent"), new GUIContent("Feeds into", "The bus above this one. Its volume also applies here."));
            EditorGUILayout.PropertyField(P("color"), new GUIContent("Colour"));
            EditorGUILayout.Slider(P("levelDb"), -60f, 0f, new GUIContent("Level (dB)"));
            EditorGUILayout.PropertyField(P("maxVoices"), new GUIContent("Most sounds at once", "0 means no limit besides the project's."));
            EditorGUILayout.PropertyField(P("pausesWithGame"), new GUIContent("Pauses with the game", "Turn off for menus."));
            EditorGUILayout.PropertyField(P("mixerGroup"), new GUIContent("Unity mixer group", "Optional. For effects such as reverb or a limiter."));

            GUILayout.Space(8);
            GUILayout.Label("Make room for other sounds", RoomGUI.Heading);
            GUILayout.Label("Lowers this bus while another one is playing. Also called ducking.", RoomGUI.Note);
            if (serializedObject.isEditingMultipleObjects) GUILayout.Label("Select one bus to edit this.", RoomGUI.Note);
            else Ducking(P("ducking"));
            serializedObject.ApplyModifiedProperties();
        }

        static void Ducking(SerializedProperty rules)
        {
            float labels = EditorGUIUtility.labelWidth;
            for (int i = 0; i < rules.arraySize; i++)
            {
                var rule = rules.GetArrayElementAtIndex(i);
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label("When", GUILayout.Width(38));
                    EditorGUILayout.PropertyField(rule.FindPropertyRelative("whenPlaying"), GUIContent.none, GUILayout.MinWidth(90));
                    Number(rule, "amountDb", "change by", "dB", 62);
                    Number(rule, "attack", "down in", "s", 50);
                    Number(rule, "release", "back in", "s", 48);
                    if (GUILayout.Button("×", GUILayout.Width(22))) { rules.DeleteArrayElementAtIndex(i); break; }
                }
            }
            EditorGUIUtility.labelWidth = labels;
            if (!GUILayout.Button("Add rule", GUILayout.Width(90))) return;
            rules.arraySize++;
            var added = rules.GetArrayElementAtIndex(rules.arraySize - 1);
            var usual = new DuckRule();
            added.FindPropertyRelative("whenPlaying").objectReferenceValue = null;
            added.FindPropertyRelative("amountDb").floatValue = usual.amountDb;
            added.FindPropertyRelative("attack").floatValue = usual.attack;
            added.FindPropertyRelative("release").floatValue = usual.release;
        }

        static void Number(SerializedProperty rule, string field, string label, string unit, float width)
        {
            EditorGUIUtility.labelWidth = width;
            EditorGUILayout.PropertyField(rule.FindPropertyRelative(field), new GUIContent(label), GUILayout.Width(width + 44));
            GUILayout.Label(unit, GUILayout.Width(20));
        }
    }
}
