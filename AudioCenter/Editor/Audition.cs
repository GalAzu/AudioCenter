using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace AudioCenter.Editing
{
    /// <summary>Plays sounds and layered music inside the Editor, without entering Play mode.</summary>
    internal static class Audition
    {
        static readonly List<AudioSource> Sources = new List<AudioSource>();
        static readonly Dictionary<SoundEvent, ClipPicker> Pickers = new Dictionary<SoundEvent, ClipPicker>();
        static GameObject host;

        public static AudioClip LastClip { get; private set; }
        public static string LastNote { get; private set; } = "";
        public static MusicTrack Track { get; private set; }
        public static float Intensity = 0.5f;
        public static readonly HashSet<MusicLayer> Muted = new HashSet<MusicLayer>();
        static double trackStart;

        static AudioSource Source(int index)
        {
            if (host == null)
            {
                Sources.Clear();
                host = EditorUtility.CreateGameObjectWithHideFlags("Audio Center Preview", HideFlags.HideAndDontSave);
                // A scene without a listener would be silent.
                if (UnityEngine.Object.FindAnyObjectByType<AudioListener>() == null) host.AddComponent<AudioListener>();
                AssemblyReloadEvents.beforeAssemblyReload += Dispose;
                EditorApplication.playModeStateChanged += _ => Dispose();
                EditorApplication.quitting += Dispose;
            }
            while (Sources.Count <= index)
            {
                var s = host.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = 0f;
                s.ignoreListenerPause = true;
                Sources.Add(s);
            }
            return Sources[index];
        }

        static void Dispose()
        {
            EditorApplication.update -= TickMusic;
            Track = null;
            if (host != null) UnityEngine.Object.DestroyImmediate(host);
            host = null;
            Sources.Clear();
        }

        public static void Stop()
        {
            EditorApplication.update -= TickMusic;
            Track = null;
            foreach (var s in Sources) if (s != null) { s.Stop(); s.clip = null; }
        }

        public static bool IsPlaying
        {
            get { foreach (var s in Sources) if (s != null && s.isPlaying) return true; return false; }
        }

        /// <summary>From 0 to 1 while this clip is heard, otherwise -1.</summary>
        public static float Playhead(AudioClip clip)
        {
            foreach (var s in Sources)
                if (s != null && s.isPlaying && s.clip == clip && clip != null) return (float)s.timeSamples / clip.samples;
            return -1f;
        }

        public static void Play(AudioClip clip, float volumeDb = 0f)
        {
            Stop();
            Start(clip, Decibels.ToLinear(volumeDb), 1f, false);
            LastNote = "";
        }

        /// <summary>Plays one variation, chosen the way the game would choose it.</summary>
        public static void Play(SoundEvent sound)
        {
            if (Track != null) Stop();
            if (sound.container != null)
            {
                var c = Source(0);
                c.resource = sound.container;
                c.volume = c.pitch = 1f;
                c.Play();
                return;
            }
            if (!Pickers.TryGetValue(sound, out var picker)) Pickers.Add(sound, picker = new ClipPicker());
            int index = picker.Next(sound.clips, sound.order, () => UnityEngine.Random.value * 0.99999f);
            if (index < 0) return;
            var entry = sound.clips[index];
            float db = UnityEngine.Random.Range(sound.volumeDb.x, sound.volumeDb.y) + entry.volumeDb + BusDb(sound.bus);
            float semitones = UnityEngine.Random.Range(sound.pitch.x, sound.pitch.y);
            Start(entry.clip, Decibels.ToLinear(db), Decibels.SemitonesToPitch(semitones), sound.loop);
            LastClip = entry.clip;
            LastNote = $"{entry.clip.name}   {db:0.0} dB   {semitones:+0.0;-0.0;0} st";
        }

        static void Start(AudioClip clip, float volume, float pitch, bool loop)
        {
            if (clip == null) return;
            // Use a free source, so fast clicks overlap as they do in the game. Loops replace each other.
            int index = 0;
            if (loop) Stop();
            else while (index < 7 && index < Sources.Count && Sources[index] != null && Sources[index].isPlaying) index++;
            var s = Source(index);
            s.clip = clip;
            s.volume = volume;
            s.pitch = pitch;
            s.loop = loop;
            s.Play();
        }

        static float BusDb(AudioBus bus)
        {
            float db = 0f;
            for (int depth = 0; bus != null && depth < 16; depth++, bus = bus.parent) db += bus.levelDb;
            return db;
        }

        // ---------- Music ----------

        public static void Play(MusicTrack track)
        {
            Stop();
            if (track.BodySeconds <= 0) return;
            Track = track;
            trackStart = AudioSettings.dspTime + 0.15;
            double body = trackStart;
            int next = 0;
            if (track.intro != null)
            {
                Prepare(Source(next++), track.intro, false).PlayScheduled(trackStart);
                body += track.IntroSeconds;
            }
            foreach (var layer in track.layers)
            {
                var s = Prepare(Source(next++), layer.clip, track.loop);
                if (layer.clip != null) s.PlayScheduled(body);
            }
            TickMusic();
            EditorApplication.update += TickMusic;
        }

        static AudioSource Prepare(AudioSource s, AudioClip clip, bool loop)
        {
            s.clip = clip;
            s.loop = loop;
            s.pitch = 1f;
            s.volume = 0f;
            return s;
        }

        static void TickMusic()
        {
            if (Track == null || host == null) { EditorApplication.update -= TickMusic; return; }
            float gain = Decibels.ToLinear(Track.volumeDb + BusDb(Track.bus));
            int next = 0;
            if (Track.intro != null && Sources.Count > 0) Sources[next++].volume = gain;
            foreach (var layer in Track.layers)
            {
                if (next >= Sources.Count) break;
                float open = Muted.Contains(layer) ? 0f : Mathf.Clamp01(layer.intensity.Evaluate(Intensity));
                var s = Sources[next++];
                // Moved gently, so dragging the slider sounds the way it will in the game.
                s.volume = Mathf.MoveTowards(s.volume, gain * open * Decibels.ToLinear(layer.volumeDb), 0.03f);
            }
        }

        /// <summary>Seconds since the preview started, with the loop folded back. -1 when this track is not playing.</summary>
        public static double MusicPosition(MusicTrack track)
        {
            if (Track != track || track == null) return -1;
            double t = Math.Max(0, AudioSettings.dspTime - trackStart), intro = track.IntroSeconds, body = track.BodySeconds;
            if (t < intro || body <= 0) return t;
            return track.loop ? intro + (t - intro) % body : Math.Min(t, intro + body);
        }
    }
}
