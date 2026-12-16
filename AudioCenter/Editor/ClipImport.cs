using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace AudioCenter.Editing
{
    /// <summary>Turns a pile of audio files into sounds and music by reading their names and lengths.</summary>
    internal static class ClipImport
    {
        const float MusicSeconds = 20f;
        static readonly Regex Number = new Regex(@"[\s_\-\.]*[\(\[]?\d+[\)\]]?$");
        static readonly Regex Bpm = new Regex(@"(\d{2,3})\s*bpm|bpm\s*_?(\d{2,3})", RegexOptions.IgnoreCase);

        internal sealed class Group
        {
            public string name;
            public List<AudioClip> clips = new List<AudioClip>();
            public bool music, include = true;
        }

        /// <summary>"step_grass_01" and "step_grass (2)" both become "step_grass".</summary>
        public static string BaseName(string name)
        {
            string cut = Number.Replace(name, "");
            return cut.Length == 0 ? name : cut;
        }

        /// <summary>The tempo written in a file name, or 0.</summary>
        public static int TempoIn(string name)
        {
            var match = Bpm.Match(name);
            if (!match.Success) return 0;
            return int.Parse(match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value);
        }

        public static List<Group> Plan(IEnumerable<AudioClip> clips)
        {
            var groups = new List<Group>();
            var all = clips.Where(c => c != null).Distinct().OrderBy(c => c.name, StringComparer.OrdinalIgnoreCase).ToList();
            // Long files of exactly equal length in one folder are the stems of one piece.
            foreach (var stems in all.Where(IsMusic).GroupBy(c => (FolderOf(c), c.samples, c.frequency)))
            {
                var list = stems.ToList();
                string shared = list.Count == 1 ? list[0].name : CommonStart(list.Select(c => c.name));
                groups.Add(new Group { name = shared.Length < 3 ? list[0].name : shared, clips = list, music = true });
            }
            foreach (var same in all.Where(c => !IsMusic(c)).GroupBy(c => BaseName(c.name), StringComparer.OrdinalIgnoreCase))
                groups.Add(new Group { name = same.Key, clips = same.ToList() });
            return groups;
        }

        static string FolderOf(AudioClip clip)
        {
            string path = AssetDatabase.GetAssetPath(clip);
            return string.IsNullOrEmpty(path) ? "" : Path.GetDirectoryName(path);
        }

        static bool IsMusic(AudioClip c) => c.length >= MusicSeconds && !Has(c.name, "amb", "loop_", "wind", "rain");

        static string CommonStart(IEnumerable<string> names)
        {
            string shared = names.First();
            foreach (string n in names)
            {
                int i = 0;
                while (i < shared.Length && i < n.Length && char.ToLowerInvariant(shared[i]) == char.ToLowerInvariant(n[i])) i++;
                shared = shared.Substring(0, i);
            }
            return shared.TrimEnd(' ', '_', '-', '.');
        }

        static bool Has(string name, params string[] words) =>
            words.Any(w => name.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0);

        static bool Starts(string name, params string[] words) =>
            words.Any(w => name.StartsWith(w, StringComparison.OrdinalIgnoreCase));

        /// <summary>The kind is read from the name when it is not given: effects, ui, voice or ambience.</summary>
        public static UnityEngine.Object Create(Group group, SpaceMode space, string kind = null)
        {
            string name = ObjectNames.NicifyVariableName(group.name).Replace('_', ' ').Replace('-', ' ').Trim();
            if (group.music)
                return RoomAssets.Create<MusicTrack>(RoomAssets.FolderFor(typeof(MusicTrack)), name, t =>
                {
                    int bpm = group.clips.Select(c => TempoIn(c.name)).FirstOrDefault(b => b > 0);
                    if (bpm > 0) t.bpm = bpm;
                    foreach (var clip in group.clips)
                        t.layers.Add(new MusicLayer { clip = clip, name = group.clips.Count == 1 ? "Main" : LayerName(clip.name, group.name) });
                });
            return RoomAssets.Create<SoundEvent>(RoomAssets.FolderFor(typeof(SoundEvent)), name, s =>
            {
                foreach (var clip in group.clips) s.clips.Add(new ClipEntry { clip = clip });
                kind ??= KindOf(group.name);
                s.space = space;
                if (kind == "ui")
                {
                    s.space = SpaceMode.Flat;
                    s.bus = RoomAssets.GuessBus("UI", "Interface");
                    s.pitch = Vector2.zero;
                }
                else if (kind == "voice")
                {
                    s.space = SpaceMode.Flat;
                    s.bus = RoomAssets.GuessBus("Dialogue", "Voice");
                    s.pitch = Vector2.zero;
                    s.volumeDb = Vector2.zero;
                    s.maxInstances = 1;
                }
                else if (kind == "ambience")
                {
                    s.bus = RoomAssets.GuessBus("Ambience", "Effects");
                    s.loop = true;
                    s.pitch = Vector2.zero;
                    s.volumeDb = Vector2.zero;
                    s.fadeIn = s.fadeOut = 0.5f;
                }
            });
        }

        // audiocenter_core.lua reads names the same way.
        static string KindOf(string n) =>
            Starts(n, "ui", "menu") || Has(n, "click", "button", "hover") ? "ui" :
            Starts(n, "vo_", "vo ", "voice", "dialog", "line") ? "voice" :
            Starts(n, "amb") || Has(n, "ambien", "loop") ? "ambience" : "effects";

        static string LayerName(string clip, string shared) =>
            ObjectNames.NicifyVariableName(clip.Length > shared.Length ? clip.Substring(shared.Length).Trim(' ', '_', '-', '.') : clip);
    }
}
