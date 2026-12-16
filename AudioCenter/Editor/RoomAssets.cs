using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace AudioCenter.Editing
{
    /// <summary>Finds and creates Audio Center assets.</summary>
    internal static class RoomAssets
    {
        public const string Root = "Assets/AudioCenter";

        public static List<T> All<T>() where T : UnityEngine.Object => AssetDatabase.FindAssets("t:" + typeof(T).Name)
            .Select(g => AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(a => a != null).OrderBy(a => a.name, StringComparer.OrdinalIgnoreCase).ToList();

        public static AudioCenterSettings Settings => Resources.Load<AudioCenterSettings>(AudioCenterSettings.ResourceName);

        public static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }

        /// <summary>Creates an asset with a free name. Never replaces a file.</summary>
        public static T Create<T>(string folder, string name, Action<T> setup = null) where T : ScriptableObject =>
            (T)Create(typeof(T), folder, name, a => setup?.Invoke((T)a));

        public static ScriptableObject Create(Type type, string folder, string name, Action<ScriptableObject> setup = null)
        {
            EnsureFolder(folder);
            foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
            var asset = ScriptableObject.CreateInstance(type);
            asset.name = name;
            if (asset is AudioBus bus) bus.saveKey = name;
            if (asset is SoundEvent sound) sound.bus = GuessBus("Effects", "SFX", "Sound");
            if (asset is MusicTrack track && Settings != null) track.bus = Settings.musicBus;
            setup?.Invoke(asset);
            AssetDatabase.CreateAsset(asset, AssetDatabase.GenerateUniqueAssetPath($"{folder}/{name}.asset"));
            return asset;
        }

        public static AudioBus GuessBus(params string[] names)
        {
            var settings = Settings;
            if (settings == null) return null;
            foreach (string n in names)
                foreach (var b in settings.buses)
                    if (b != null && b.name.IndexOf(n, StringComparison.OrdinalIgnoreCase) >= 0) return b;
            return settings.defaultBus;
        }

        public static string FolderFor(Type type) => Root + "/" + (
            type == typeof(SoundEvent) ? "Sounds" : type == typeof(MusicTrack) ? "Music" :
            type == typeof(AudioBus) ? "Buses" : type == typeof(MixState) ? "Mix States" :
            type == typeof(AudioParameter) ? "Parameters" : type == typeof(SurfaceSet) ? "Surfaces" : "Banks");
    }
}
