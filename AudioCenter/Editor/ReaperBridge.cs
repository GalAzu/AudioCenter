using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace AudioCenter.Editing
{
    /// <summary>Takes in what REAPER sends and puts it into sounds and music.</summary>
    [InitializeOnLoad]
    internal static class ReaperBridge
    {
        const string Incoming = "Library/AudioCenter/Incoming", Failed = "Library/AudioCenter/Failed";
        const string LogKey = "AudioCenter.Deliveries", PlayKey = "AudioCenter.PlayArrivals";
        const int KeepDeliveries = 60;

        [Serializable]
        sealed class Note { public int version; public string rpp; public Item[] items; }

        [Serializable]
        sealed class Item
        {
            public string region, asset, name, kind, file, layer;
            public float length, bpm, loopAt = -1f, position;
            public int beats;
            public float[] exits;
        }

        [Serializable]
        internal sealed class Delivery
        {
            public string time, what, clip, asset, rename;
            public bool isNew;
        }

        [Serializable]
        sealed class Log { public List<Delivery> list = new List<Delivery>(); }

        static Log log;
        static double nextLook;
        static Dictionary<string, string> places; // region|part to asset path

        /// <summary>Newest first. Forgotten when Unity closes.</summary>
        public static List<Delivery> Deliveries
        {
            get
            {
                log ??= JsonUtility.FromJson<Log>(SessionState.GetString(LogKey, "{}")) ?? new Log();
                return log.list;
            }
        }

        public static bool PlayArrivals
        {
            get => EditorPrefs.GetBool(PlayKey, true);
            set => EditorPrefs.SetBool(PlayKey, value);
        }

        public static event Action Changed;

        static ReaperBridge()
        {
            if (Application.isBatchMode) return;
            EditorApplication.update += Look;
            EditorApplication.projectChanged += () => places = null;
            EditorApplication.delayCall += () =>
            {
                try
                {
                    ReaperLevels.Current.Export();
                    if (ReaperLink.Installed) ReaperLink.Register();
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Debug.LogWarning("Audio Center: " + e.Message); }
            };
        }

        public static void SaveLog()
        {
            SessionState.SetString(LogKey, JsonUtility.ToJson(log));
            Changed?.Invoke();
        }

        static void Look()
        {
            if (EditorApplication.timeSinceStartup < nextLook) return;
            nextLook = EditorApplication.timeSinceStartup + 1;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || !Directory.Exists(Incoming)) return;
            foreach (string folder in Directory.GetDirectories(Incoming).OrderBy(Directory.GetCreationTimeUtc))
            {
                // The note is written last, so a folder without one is still being filled.
                if (!File.Exists(folder + "/note.json")) continue;
                try
                {
                    Take(folder);
                    Directory.Delete(folder, true);
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    SetAside(folder);
                }
            }
        }

        static void SetAside(string folder)
        {
            try
            {
                Directory.CreateDirectory(Failed);
                string to = $"{Failed}/{Path.GetFileName(folder)}";
                if (Directory.Exists(to)) Directory.Delete(to, true);
                Directory.Move(folder, to);
                Debug.LogError($"Audio Center: a delivery from REAPER could not be brought in. Its files are kept in {to}.");
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                EditorApplication.update -= Look;
                Debug.LogError($"Audio Center: {folder} cannot be read or moved, so deliveries from REAPER are paused until scripts reload. {e.Message}");
            }
        }

        static void Take(string folder)
        {
            var note = JsonUtility.FromJson<Note>(File.ReadAllText(folder + "/note.json"));
            if (note?.items == null || note.version != 1)
                throw new InvalidDataException("This delivery was made by another version of the Audio Center scripts. Update them from the Reaper tab.");
            string rpp = note.rpp;
            if (Path.GetPathRoot(rpp) == Path.GetPathRoot(ReaperLink.ProjectRoot)) rpp = Path.GetRelativePath(ReaperLink.ProjectRoot, rpp);
            rpp = rpp.Replace('\\', '/');

            AudioClip first = null;
            foreach (var group in note.items.GroupBy(i => i.region))
            {
                var items = group.ToList();
                foreach (var i in items)
                {
                    // Only files inside the delivery, whatever the note says.
                    i.file = folder + "/" + Path.GetFileName(i.file);
                    if (!File.Exists(i.file)) throw new FileNotFoundException("A file is missing from the delivery.", i.file);
                }
                if (items[0].kind == "music")
                {
                    var clip = Music(items, rpp, folder);
                    first = first != null ? first : clip;
                }
                else foreach (var i in items)
                {
                    var clip = Sound(i, rpp);
                    first = first != null ? first : clip;
                }
            }
            AssetDatabase.SaveAssets();
            RoomGUI.ForgetWaveforms();
            if (Deliveries.Count > KeepDeliveries) Deliveries.RemoveRange(KeepDeliveries, Deliveries.Count - KeepDeliveries);
            SaveLog();
            if (PlayArrivals && first != null && !EditorApplication.isPlaying) Audition.Play(first);
        }

        // ---------- Files ----------

        struct Placed { public AudioClip clip; public bool isNew; public ReaperOrigin before; }

        static Dictionary<string, string> Places()
        {
            if (places != null) return places;
            places = new Dictionary<string, string>();
            foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var origin = ReaperOrigin.At(path);
                if (origin != null) places[origin.region + "|" + origin.part] = path;
            }
            return places;
        }

        /// <summary>Replaces the clip this region made before, or adds a new one. Every reference to it stays.</summary>
        static Placed Place(string file, Item item, string rpp, string part)
        {
            string key = item.region + "|" + part;
            var origin = new ReaperOrigin { rpp = rpp, region = item.region, part = part, name = item.name, timing = Timing(item) };
            ReaperOrigin before = null;
            if (Places().TryGetValue(key, out string path))
            {
                before = ReaperOrigin.At(path);
                // A copied session keeps its region ids. Another session and another name is another sound.
                if (before != null && before.rpp != rpp && before.name != item.name) { before = null; path = null; }
            }
            string name = FileName(part.Length == 0 ? item.name : item.name + "_" + part);
            if (before != null)
            {
                File.Copy(file, path, true);
                if (before.name != item.name && string.IsNullOrEmpty(AssetDatabase.RenameAsset(path, name)))
                    path = Path.GetDirectoryName(path).Replace('\\', '/') + "/" + name + ".wav";
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }
            else
            {
                string folder = "Assets/AudioCenter/Reaper/" + Folder(item.kind);
                RoomAssets.EnsureFolder(folder);
                path = AssetDatabase.GenerateUniqueAssetPath($"{folder}/{name}.wav");
                File.Copy(file, path, false);
                AssetDatabase.ImportAsset(path);
            }
            if (AssetImporter.GetAtPath(path) is not AudioImporter importer) throw new InvalidDataException($"Unity could not import {path}.");
            string data = origin.Write();
            if (importer.userData != data)
            {
                importer.userData = data;
                if (before == null) FirstSettings(importer, item.kind);
                importer.SaveAndReimport();
            }
            Places()[key] = path;
            return new Placed { clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path), isNew = before == null, before = before };
        }

        // Only for new clips. Later changes made in Unity are kept.
        static void FirstSettings(AudioImporter importer, string kind)
        {
            if (kind == "effects" || kind == "ui") return;
            var s = importer.defaultSampleSettings;
            s.loadType = AudioClipLoadType.CompressedInMemory;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = 0.7f;
            importer.defaultSampleSettings = s;
        }

        static string Folder(string kind) => kind switch
        { "ui" => "UI", "voice" => "Voice", "ambience" => "Ambience", "music" => "Music", _ => "Effects" };

        static string FileName(string name)
        {
            foreach (char c in "/\\:*?\"<>|") name = name.Replace(c, '_');
            name = new string(name.Where(c => !char.IsControl(c)).ToArray()).Trim(' ', '.');
            return name.Length == 0 ? "Untitled" : name;
        }

        static string Nice(string name) => ObjectNames.NicifyVariableName(name).Replace('_', ' ').Replace('-', ' ').Trim();

        static T ByGuid<T>(string guid) where T : UnityEngine.Object =>
            string.IsNullOrEmpty(guid) ? null : AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid));

        static string GuidOf(UnityEngine.Object o) => o == null ? "" : AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(o));

        static void Report(AudioClip clip, UnityEngine.Object asset, bool isNew, string what, string oldName, string newName)
        {
            string rename = "";
            if (asset != null && !string.IsNullOrEmpty(oldName) && Nice(oldName) != Nice(newName) &&
                string.Equals(asset.name, Nice(oldName), StringComparison.OrdinalIgnoreCase)) rename = Nice(newName);
            Deliveries.Insert(0, new Delivery
            {
                time = DateTime.Now.ToString("HH:mm", CultureInfo.InvariantCulture), what = what, isNew = isNew,
                clip = GuidOf(clip), asset = GuidOf(asset), rename = rename
            });
        }

        // ---------- Sounds ----------

        static AudioClip Sound(Item item, string rpp)
        {
            string layer = item.layer ?? "";
            var placed = Place(item.file, item, rpp, layer);
            var sounds = RoomAssets.All<SoundEvent>();
            string family = ClipImport.BaseName(item.name);
            var users = sounds.Where(s => s.AllClips.Any(c => c.clip == placed.clip)).ToList();
            var sound = users.FirstOrDefault();
            string what = "Updated";
            // A clip that was taken out of its sound on purpose stays out.
            if (placed.isNew && sound == null)
            {
                sound = ByGuid<SoundEvent>(item.asset)
                    ?? sounds.FirstOrDefault(s => s.AllClips.Any(c => Same(ReaperOrigin.Of(c.clip), rpp, family)))
                    ?? sounds.FirstOrDefault(s => string.Equals(s.name, Nice(family), StringComparison.OrdinalIgnoreCase));
                if (sound == null)
                {
                    var group = new ClipImport.Group { name = family, clips = { placed.clip } };
                    sound = (SoundEvent)ClipImport.Create(group, SetupWizard.DefaultSpace, item.kind);
                    what = "New sound";
                }
                else
                {
                    Undo.RecordObject(sound, "Add clip from REAPER");
                    var home = Home(sound, layer, c => Same(ReaperOrigin.Of(c), rpp, family) && (ReaperOrigin.Of(c).part ?? "") == layer, out bool newLayer);
                    string fileName = FileName(layer.Length == 0 ? item.name : item.name + "_" + layer);
                    // A hand-made export with the same name is the same variation.
                    var old = home.FirstOrDefault(c => c != null && (c.clip == null ||
                        ReaperOrigin.Of(c.clip) == null && string.Equals(c.clip.name, fileName, StringComparison.OrdinalIgnoreCase)));
                    what = newLayer ? "New layer" : home.Count == 0 ? "Filled in" : old == null ? "New variation" : old.clip == null ? "Filled in" : "Replaced the old file";
                    if (old != null) old.clip = placed.clip; else home.Add(new ClipEntry { clip = placed.clip });
                    EditorUtility.SetDirty(sound);
                }
            }
            Report(placed.clip, sound, placed.isNew, what, placed.before == null ? null : ClipImport.BaseName(placed.before.name), family);
            return placed.clip;
        }

        /// <summary>
        /// The list a new clip joins: where the other variations of this part are, else the layer with this name.
        /// The first layer to arrive in an empty sound becomes its main clips.
        /// </summary>
        internal static List<ClipEntry> Home(SoundEvent sound, string layer, Func<AudioClip, bool> sibling, out bool isNew)
        {
            isNew = false;
            var layers = sound.layers.Where(l => l != null).ToList();
            var home = layers.Select(l => l.clips).Prepend(sound.clips).FirstOrDefault(list => list.Any(c => c != null && c.clip != null && sibling(c.clip)));
            if (home != null || layer.Length == 0) return home ?? sound.clips;
            var named = layers.FirstOrDefault(l => string.Equals(l.name, Nice(layer), StringComparison.OrdinalIgnoreCase));
            if (named != null) return named.clips;
            if (!sound.clips.Any(c => c != null && c.clip != null)) return sound.clips;
            isNew = true;
            var added = new SoundLayer { name = Nice(layer) };
            sound.layers.Add(added);
            return added.clips;
        }

        static bool Same(ReaperOrigin origin, string rpp, string family) =>
            origin != null && origin.rpp == rpp && string.Equals(ClipImport.BaseName(origin.name), family, StringComparison.OrdinalIgnoreCase);

        // ---------- Music ----------

        static string Timing(Item i) => string.Format(CultureInfo.InvariantCulture, "{0:0.####}|{1}|{2}", i.bpm, i.beats,
            string.Join(",", (i.exits ?? Array.Empty<float>()).Select(e => e.ToString("0.###", CultureInfo.InvariantCulture))));

        static AudioClip Music(List<Item> items, string rpp, string folder)
        {
            var main = items[0];
            var bodies = new List<(Item item, Placed placed)>();
            AudioClip intro = null;
            var wavs = items.Select(i => main.loopAt > 0.01f && main.loopAt < main.length ? WavFile.Read(i.file) : null).ToArray();
            if (wavs.All(w => w != null && w.rate == wavs[0].rate))
            {
                int cut = (int)Math.Round((double)main.loopAt * wavs[0].rate);
                string file = folder + "/intro.wav";
                if (wavs.Length == 1) wavs[0].SavePart(file, 0, Math.Min(cut, wavs[0].Frames)); else WavFile.SaveSum(file, wavs, cut);
                for (int i = 0; i < items.Count; i++)
                {
                    string body = $"{folder}/body{i}.wav";
                    wavs[i].SavePart(body, Math.Min(cut, wavs[i].Frames), Math.Max(0, wavs[i].Frames - cut));
                    items[i].file = body;
                }
                // "intro" could also be the name of a layer.
                intro = Place(file, main, rpp, "(intro)").clip;
            }
            foreach (var i in items) bodies.Add((i, Place(i.file, i, rpp, i.layer ?? "")));

            var tracks = RoomAssets.All<MusicTrack>();
            var clips = new HashSet<AudioClip>(bodies.Select(b => b.placed.clip));
            var track = tracks.FirstOrDefault(t => t.layers.Any(l => l != null && clips.Contains(l.clip)))
                ?? ByGuid<MusicTrack>(main.asset)
                ?? tracks.FirstOrDefault(t => t.layers.Any(l => l != null && ReaperOrigin.Of(l.clip)?.region == main.region))
                ?? tracks.FirstOrDefault(t => string.Equals(t.name, Nice(main.name), StringComparison.OrdinalIgnoreCase));
            bool isNew = track == null;
            if (isNew) track = RoomAssets.Create<MusicTrack>(RoomAssets.FolderFor(typeof(MusicTrack)), FileName(Nice(main.name)));
            Undo.RecordObject(track, "Update music from REAPER");

            int added = 0;
            foreach (var (item, placed) in bodies)
            {
                if (track.layers.Any(l => l != null && l.clip == placed.clip)) continue;
                if (!isNew && !placed.isNew) continue; // Taken out on purpose.
                string name = string.IsNullOrEmpty(item.layer) ? "Main" : Nice(item.layer);
                var same = track.layers.FirstOrDefault(l => l != null && string.Equals(l.name, name, StringComparison.OrdinalIgnoreCase));
                if (same != null) same.clip = placed.clip; else track.layers.Add(new MusicLayer { name = name, clip = placed.clip });
                added++;
            }
            if (intro != null) track.intro = intro;
            else if (ReaperOrigin.Of(track.intro)?.region == main.region) track.intro = null;

            // Tempo and cues follow REAPER only when they changed there.
            string last = bodies.Select(b => b.placed.before?.timing).FirstOrDefault(t => t != null);
            if (last != Timing(main))
            {
                int written = ClipImport.TempoIn(main.name);
                track.bpm = written > 0 ? written : Mathf.Max(1f, main.bpm);
                track.beatsPerBar = Mathf.Max(1, main.beats);
                track.exits = (main.exits ?? Array.Empty<float>()).Select(e => Mathf.Round(e * track.bpm / 60f * 1000f) / 1000f).ToList();
            }
            EditorUtility.SetDirty(track);
            string what = isNew ? $"New music, {(bodies.Count == 1 ? "1 layer" : bodies.Count + " layers")}" : added > 0 ? "New layer" : "Updated";
            Report(bodies[0].placed.clip, track, isNew, what, bodies[0].placed.before?.name, main.name);
            return bodies[0].placed.clip;
        }
    }
}
