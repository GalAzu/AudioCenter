using UnityEditor;
using UnityEngine;

namespace AudioCenter.Editing
{
    /// <summary>Adds Listen and New buttons to every sound and music field, on any component in the project.</summary>
    [CustomPropertyDrawer(typeof(SoundEvent)), CustomPropertyDrawer(typeof(MusicTrack))]
    internal sealed class AssetFieldDrawer : PropertyDrawer
    {
        public override void OnGUI(Rect rect, SerializedProperty property, GUIContent label)
        {
            var asset = property.objectReferenceValue;
            const float w = 38f;
            EditorGUI.PropertyField(new Rect(rect.x, rect.y, rect.width - w - 3, rect.height), property, label);
            var button = new Rect(rect.xMax - w, rect.y, w, rect.height);
            if (asset == null)
            {
                if (!property.hasMultipleDifferentValues && GUI.Button(button, new GUIContent("New", "Create one and use it here"), EditorStyles.miniButton))
                {
                    var type = fieldInfo.FieldType.IsGenericType ? fieldInfo.FieldType.GetGenericArguments()[0]
                        : fieldInfo.FieldType.IsArray ? fieldInfo.FieldType.GetElementType() : fieldInfo.FieldType;
                    string name = property.serializedObject.targetObject.name + " " + property.displayName;
                    property.objectReferenceValue = RoomAssets.Create(type, RoomAssets.FolderFor(type), name);
                    EditorGUIUtility.PingObject(property.objectReferenceValue);
                }
                return;
            }
            if (!GUI.Button(button, RoomGUI.PlayIcon, EditorStyles.miniButton)) return;
            if (asset is SoundEvent sound) Audition.Play(sound);
            else if (asset is MusicTrack track) { if (Audition.Track == track) Audition.Stop(); else Audition.Play(track); }
        }
    }
}
