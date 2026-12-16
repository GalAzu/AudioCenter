using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace AudioCenter.Editing
{
    internal sealed class Issue
    {
        public MessageType level;
        public string title, detail, fixLabel;
        public UnityEngine.Object target;
        public Action fix;
    }

    /// <summary>Looks for the usual audio mistakes and offers a fix for each one that has a safe fix.</summary>
    internal static class ProjectChecker
    {
        const long LargeBytes = 2 * 1024 * 1024;

        public static List<Issue> Run()
        {
            var issues = new List<Issue>();
            void Add(MessageType level, UnityEngine.Object target, string title, string detail, string fixLabel = null, Action fix = null) =>
                issues.Add(new Issue { level = level, target = target, title = title, detail = detail, fixLabel = fixLabel, fix = fix });

            var settings = RoomAssets.Settings;
            var buses = RoomAssets.All<AudioBus>();
            var sounds = RoomAssets.All<SoundEvent>();
            var tracks = RoomAssets.All<MusicTrack>();

            Project(settings, buses, Add);
            foreach (var sound in sounds) Sound(sound, settings, Add);
            foreach (var track in tracks) Track(track, settings, Add);
            Clips(sounds, tracks, Add);
            Scene(Add);
            return issues.OrderByDescending(i => (int)i.level).ToList();
        }

        delegate void Report(MessageType level, UnityEngine.Object target, string title, string detail, string fixLabel = null, Action fix = null);

        static void Project(AudioCenterSettings settings, List<AudioBus> buses, Report add)
        {
            if (settings == null)
            {
                add(MessageType.Error, null, "Audio Center is not set up", "Sounds still play, but there are no buses to mix them with.",
                    "Open setup", SetupWizard.Open);
                return;
            }
            var audio = AudioManagerAsset();
            if (audio.FindProperty("m_DisableAudio")?.boolValue == true)
                add(MessageType.Error, null, "Unity audio is turned off", "Project Settings > Audio > Disable Unity Audio is on.",
                    "Turn on", () => SetAudioManager("m_DisableAudio", p => p.boolValue = false));
            int real = audio.FindProperty("m_RealVoiceCount")?.intValue ?? 32;
            // Music layers use voices too.
            int wanted = settings.maxVoices + 8;
            if (real < wanted)
                add(MessageType.Warning, null, "Unity allows too few voices",
                    $"Unity plays {real} at once. Audio Center may use {settings.maxVoices}, and music needs a few more. Unity would silence some.",
                    $"Set to {wanted}", () => SetAudioManager("m_RealVoiceCount", p => p.intValue = wanted));
            if (settings.defaultBus == null)
                add(MessageType.Warning, settings, "No default bus", "Sounds with no bus cannot be mixed.",
                    buses.Count > 0 ? "Use first bus" : null, () => Change(settings, () => settings.defaultBus = buses[0]));

            var missing = buses.Where(b => !settings.buses.Contains(b)).ToList();
            if (missing.Count > 0)
                add(MessageType.Info, settings, "Some buses are not in the mixer", string.Join(", ", missing.Select(b => b.name)),
                    "Add them", () => Change(settings, () => settings.buses.AddRange(missing)));
            foreach (var same in buses.GroupBy(b => b.SaveKey).Where(g => g.Count() > 1))
            {
                var copies = same.Skip(1).ToList();
                add(MessageType.Error, copies[0], "Two buses share a saved volume",
                    string.Join(" and ", same.Select(b => b.name)) + " would overwrite each other's player volume.", "Separate them", () =>
                    { foreach (var b in copies) Change(b, () => b.saveKey = b.name + " " + Guid.NewGuid().ToString("N").Substring(0, 6)); });
            }
            foreach (var bus in buses)
            {
                var up = bus.parent;
                for (int i = 0; up != null && up != bus && i < 16; i++) up = up.parent;
                if (up == bus)
                    add(MessageType.Error, bus, $"{bus.name} feeds into itself", "Follow Parent upwards: it comes back to the same bus.",
                        "Clear parent", () => Change(bus, () => bus.parent = null));
            }
        }

        static void Sound(SoundEvent s, AudioCenterSettings settings, Report add)
        {
            if (!s.HasSound)
                add(MessageType.Error, s, $"{s.name} has no clips", "It will be silent in the game.");
            else if (s.container == null && s.clips.Any(c => c == null || c.clip == null))
                add(MessageType.Warning, s, $"{s.name} has an empty clip slot", "A clip may have been deleted.", "Remove empty slots",
                    () => Change(s, () => s.clips.RemoveAll(c => c == null || c.clip == null)));
            if (s.container == null && s.clips.Count > 0 && s.clips.All(c => c.weight <= 0f) && s.order != PlayOrder.Sequence)
                add(MessageType.Warning, s, $"{s.name}: every weight is 0", "Give at least one clip a weight above 0.", "Set to 1",
                    () => Change(s, () => s.clips.ForEach(c => c.weight = 1f)));
            foreach (var layer in s.layers)
                if (!layer.muted && !layer.clips.Any(c => c != null && c.clip != null))
                    add(MessageType.Warning, s, $"{s.name}: layer '{layer.name}' has no clips", "It adds nothing to the sound.", "Remove empty layers",
                        () => Change(s, () => s.layers.RemoveAll(l => !l.clips.Any(c => c != null && c.clip != null))));
            int most = s.loop ? s.layers.Count + 1 : s.repeats.y * (s.layers.Count(l => l.timing == LayerTiming.EveryRepeat) + 1) +
                                                     s.layers.Count(l => l.timing != LayerTiming.EveryRepeat);
            if (most > SoundRoller.MaxParts)
                add(MessageType.Warning, s, $"{s.name} asks for {most} clips at once", $"One play can use {SoundRoller.MaxParts}. The last repeats or layers are left out.");
            if (s.bus == null && settings != null && settings.defaultBus == null)
                add(MessageType.Warning, s, $"{s.name} has no bus", "Choose one, so players can control its volume.");
            if (s.parameters.Any(p => p.parameter == null))
                add(MessageType.Warning, s, $"{s.name} reacts to nothing", "A reaction has no parameter.", "Remove it",
                    () => Change(s, () => s.parameters.RemoveAll(p => p.parameter == null)));
            if (s.loop && s.space != SpaceMode.Flat && s.maxInstances == 0)
                add(MessageType.Info, s, $"{s.name} is a loop with no copy limit", "Many of these in one place can use up every voice.", "Limit to 4",
                    () => Change(s, () => s.maxInstances = 4));
        }

        static void Track(MusicTrack t, AudioCenterSettings settings, Report add)
        {
            if (t.BodySeconds <= 0)
            {
                add(MessageType.Error, t, $"{t.name} has no music", "Add at least one layer with a clip.");
                return;
            }
            var clips = t.layers.Where(l => l.clip != null).Select(l => l.clip).ToList();
            if (clips.Any(c => c.frequency != clips[0].frequency))
                add(MessageType.Warning, t, $"{t.name}: layers have different sample rates", "Export every layer at the same rate, or they may drift apart.");
            else if (t.loop && clips.Any(c => c.samples != clips[0].samples))
                add(MessageType.Error, t, $"{t.name}: layers have different lengths",
                    "They will slip out of time when the loop comes round. Export every layer at the same length.");
            double beats = t.BodySeconds / t.SecondsPerBeat;
            if (t.loop && Math.Abs(beats - Math.Round(beats)) > 0.05)
                add(MessageType.Warning, t, $"{t.name}: the tempo does not fit the loop",
                    $"The loop is {beats:0.00} beats long. Open the track to correct the BPM.");
            if (t.bus == null && (settings == null || settings.musicBus == null))
                add(MessageType.Warning, t, $"{t.name} has no bus", "Choose one, so players can control the music volume.");
        }

        // ---------- Files ----------

        /// <summary>An estimate of the memory a clip takes while loaded.</summary>
        public static long Memory(AudioClip clip)
        {
            if (clip.loadType == AudioClipLoadType.Streaming) return 200 * 1024;
            if (clip.loadType == AudioClipLoadType.DecompressOnLoad) return (long)clip.samples * clip.channels * 2;
            return CompressedBytes(clip);
        }

        static long CompressedBytes(AudioClip clip)
        {
            var importer = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(clip)) as AudioImporter;
            if (importer == null) return (long)clip.samples * clip.channels * 2;
            var settings = importer.defaultSampleSettings;
            long pcm = (long)clip.samples * clip.channels * 2;
            return settings.compressionFormat switch
            {
                AudioCompressionFormat.PCM => pcm,
                AudioCompressionFormat.ADPCM => pcm * 10 / 35,
                _ => (long)(pcm * Mathf.Lerp(0.04f, 0.3f, settings.quality))
            };
        }

        public static HashSet<AudioClip> ClipsInUse(List<SoundEvent> sounds, List<MusicTrack> tracks)
        {
            var used = new HashSet<AudioClip>(sounds.SelectMany(s => s.AllClips).Where(c => c.clip != null).Select(c => c.clip));
            foreach (var t in tracks)
            {
                if (t.intro != null) used.Add(t.intro);
                foreach (var l in t.layers) if (l.clip != null) used.Add(l.clip);
            }
            return used;
        }

        static void Clips(List<SoundEvent> sounds, List<MusicTrack> tracks, Report add)
        {
            var placed = new HashSet<AudioClip>(sounds.Where(s => s.space != SpaceMode.Flat).SelectMany(s => s.AllClips)
                .Where(c => c.clip != null).Select(c => c.clip));
            foreach (var clip in ClipsInUse(sounds, tracks).OrderBy(c => c.name))
            {
                var importer = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(clip)) as AudioImporter;
                if (importer == null) continue;
                string mb = $"{Memory(clip) / 1048576f:0.0} MB";
                if (clip.loadType == AudioClipLoadType.DecompressOnLoad && Memory(clip) > LargeBytes)
                    add(MessageType.Warning, clip, $"{clip.name} uses about {mb} of memory", "Long clips should stay compressed in memory.",
                        "Compress", () => Import(importer, i => Sample(i, AudioClipLoadType.CompressedInMemory, AudioCompressionFormat.Vorbis)));
                else if (clip.loadType != AudioClipLoadType.Streaming && Memory(clip) > LargeBytes &&
                         importer.defaultSampleSettings.compressionFormat == AudioCompressionFormat.PCM)
                    add(MessageType.Warning, clip, $"{clip.name} is stored uncompressed", $"It takes about {mb} in memory and in the build.",
                        "Compress", () => Import(importer, i => Sample(i, AudioClipLoadType.CompressedInMemory, AudioCompressionFormat.Vorbis)));
                if (clip.loadType == AudioClipLoadType.Streaming && clip.length < 3f)
                    add(MessageType.Warning, clip, $"{clip.name} is short but streams from disk", "It can start late. Load it into memory instead.",
                        "Load it", () => Import(importer, i => Sample(i, AudioClipLoadType.DecompressOnLoad, i.defaultSampleSettings.compressionFormat)));
                if (clip.channels > 1 && placed.Contains(clip) && !importer.forceToMono)
                    add(MessageType.Info, clip, $"{clip.name} is stereo but placed in the world", "Mono uses half the memory and places better.",
                        "Make mono", () => Import(importer, Mono));
                if (clip.frequency > 48000)
                    add(MessageType.Info, clip, $"{clip.name} is {clip.frequency / 1000f:0.#} kHz", "Nobody will hear more than 48 kHz.",
                        "Use 48 kHz", () => Import(importer, i =>
                        {
                            var s = i.defaultSampleSettings;
                            s.sampleRateSetting = AudioSampleRateSetting.OverrideSampleRate;
                            s.sampleRateOverride = 48000;
                            i.defaultSampleSettings = s;
                        }));
            }
        }

        static void Import(AudioImporter importer, Action<AudioImporter> change)
        {
            change(importer);
            importer.SaveAndReimport();
        }

        static void Sample(AudioImporter importer, AudioClipLoadType load, AudioCompressionFormat format)
        {
            var s = importer.defaultSampleSettings;
            s.loadType = load;
            s.compressionFormat = format;
            importer.defaultSampleSettings = s;
        }

        static void Mono(AudioImporter importer)
        {
            importer.forceToMono = true;
            // Unity would also raise the level, which would undo the mix.
            var so = new SerializedObject(importer);
            var normalize = so.FindProperty("m_Normalize");
            if (normalize == null) return;
            normalize.boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---------- Scene ----------

        static void Scene(Report add)
        {
            var listeners = InScene<AudioListener>();
            if (listeners.Count == 0)
                add(MessageType.Warning, null, "The open scene has no Audio Listener", "Nothing can be heard without one. It usually sits on the camera.",
                    Camera.main != null ? "Add to camera" : null, () => Undo.AddComponent<AudioListener>(Camera.main.gameObject));
            else if (listeners.Count > 1)
                add(MessageType.Error, listeners[1], "The open scene has more than one Audio Listener", "Keep only the one on the main camera or player.");
            foreach (var zone in InScene<AudioZone>())
            {
                bool trigger = zone.GetComponents<Collider>().Any(c => c.isTrigger) || zone.GetComponents<Collider2D>().Any(c => c.isTrigger);
                if (!trigger) add(MessageType.Error, zone, $"Zone \"{zone.name}\" cannot notice anyone", "It needs a collider with Is Trigger on.");
            }
            foreach (var emitter in InScene<SoundEmitter>())
                if (emitter.Sound == null) add(MessageType.Warning, emitter, $"Emitter \"{emitter.name}\" has no sound", "Choose a sound event.");
            foreach (var trigger in InScene<SoundTrigger>())
                if (trigger.Sound == null) add(MessageType.Warning, trigger, $"Trigger \"{trigger.name}\" has no sound", "Choose a sound event.");
        }

        // Walks the open scenes itself, because the search call changed between Unity 6 releases.
        static List<T> InScene<T>() where T : Component
        {
            var found = new List<T>();
            for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
            {
                var scene = UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);
                if (!scene.isLoaded) continue;
                foreach (var root in scene.GetRootGameObjects()) found.AddRange(root.GetComponentsInChildren<T>());
            }
            return found;
        }

        // ---------- Changes ----------

        static void Change(UnityEngine.Object target, Action change)
        {
            Undo.RecordObject(target, "Audio Center fix");
            change();
            EditorUtility.SetDirty(target);
        }

        static SerializedObject AudioManagerAsset() =>
            new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/AudioManager.asset")[0]);

        public static int RealVoices => AudioManagerAsset().FindProperty("m_RealVoiceCount")?.intValue ?? 32;

        public static void SetRealVoices(int count) => SetAudioManager("m_RealVoiceCount", p => p.intValue = count);

        static void SetAudioManager(string name, Action<SerializedProperty> change)
        {
            var so = AudioManagerAsset();
            var property = so.FindProperty(name);
            if (property == null) return;
            change(property);
            so.ApplyModifiedProperties();
        }
    }
}
