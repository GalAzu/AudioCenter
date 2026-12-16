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
        static readonly Dictionary<SoundEvent, SoundRoller> Rollers = new Dictionary<SoundEvent, SoundRoller>();
        static readonly List<Part> Parts = new List<Part>();
        static readonly PartPlan[] Plan = new PartPlan[SoundRoller.MaxParts];
        static readonly Dictionary<AudioParameter, float> Values = new Dictionary<AudioParameter, float>();
        const int MaxSources = 48;
        static GameObject host;

        /// <summary>A sound event clip that is being heard, so movement and game values can be previewed too.</summary>
        sealed class Part
        {
            public AudioSource source;
            public AudioLowPassFilter filter;
            public SoundEvent sound;
            public PartPlan plan;
            public double start;
            public float offset;
        }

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
                // One object each, because a filter works on everything next to it.
                var s = EditorUtility.CreateGameObjectWithHideFlags("Preview voice", HideFlags.HideAndDontSave).AddComponent<AudioSource>();
                s.transform.SetParent(host.transform, false);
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
            StopSounds();
            Track = null;
            if (host != null) UnityEngine.Object.DestroyImmediate(host);
            host = null;
            Sources.Clear();
        }

        public static void Stop()
        {
            EditorApplication.update -= TickMusic;
            StopSounds();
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
            if (clip != null) Reset(Source(0), clip, Decibels.ToLinear(volumeDb), false).Play();
            LastNote = "";
        }

        /// <summary>Plays one variation, rolled by the same code as in the game.</summary>
        public static void Play(SoundEvent sound)
        {
            left = 0;
            PlayOne(sound);
        }

        /// <summary>Plays several in a row. The quickest way to hear whether the randomness is too much or too little.</summary>
        public static void PlayMany(SoundEvent sound, int count)
        {
            Stop();
            many = sound;
            total = left = count;
            nextAt = 0;
            EditorApplication.update -= TickSounds;
            EditorApplication.update += TickSounds;
        }

        /// <summary>The game value that previews use.</summary>
        public static float Value(AudioParameter p) => Values.TryGetValue(p, out float v) ? Mathf.Clamp(v, p.min, p.max) : p.defaultValue;
        public static void SetValue(AudioParameter p, float value) => Values[p] = value;

        static SoundEvent many;
        static int left, total;
        static double nextAt;

        static void PlayOne(SoundEvent sound)
        {
            // Fast clicks overlap as they do in the game. Loops replace each other.
            if (Track != null || sound.loop) Stop();
            if (!Rollers.TryGetValue(sound, out var roller)) Rollers.Add(sound, roller = new SoundRoller());
            int count = roller.Roll(sound, Plan, () => UnityEngine.Random.value * 0.99999f);
            if (count == 0) { LastNote = "Nothing this time: every chance said no."; return; }

            double now = AudioSettings.dspTime;
            for (int i = 0; i < count; i++)
            {
                var part = new Part { source = FreeSource(), sound = sound, plan = Plan[i], offset = UnityEngine.Random.value };
                part.start = now + part.plan.delay;
                var clip = part.plan.entry?.clip;
                var s = Reset(part.source, clip, 1f, sound.loop && clip != null && (part.plan.layer == null || part.plan.layer.loop));
                if (clip == null) s.resource = sound.container;
                else if (part.plan.start > 0f) s.timeSamples = Mathf.Min((int)(part.plan.start * clip.samples), clip.samples - 1);
                s.panStereo = sound.space == SpaceMode.World3D ? 0f : part.plan.pan;
                if (!s.TryGetComponent(out part.filter)) part.filter = s.gameObject.AddComponent<AudioLowPassFilter>();
                Parts.Add(part);
                Shape(part);
                if (part.plan.delay > 0f) s.PlayScheduled(part.start); else s.Play();
            }
            var first = Plan[0];
            LastClip = first.entry?.clip;
            LastNote = LastClip == null ? "" : $"{LastClip.name}   {first.db + BusDb(sound.bus):0.0} dB   {first.semitones:+0.0;-0.0;0} st" +
                                              (count > 1 ? $"   + {count - 1} more" : "");
            EditorApplication.update -= TickSounds;
            EditorApplication.update += TickSounds;
        }

        static AudioSource FreeSource()
        {
            int index = 0;
            while (index < MaxSources - 1 && index < Sources.Count && InUse(Sources[index])) index++;
            return Source(index);
        }

        static bool InUse(AudioSource s)
        {
            if (s == null) return false;
            foreach (var p in Parts) if (p.source == s) return true;
            return s.isPlaying;
        }

        static AudioSource Reset(AudioSource s, AudioClip clip, float volume, bool loop)
        {
            for (int i = Parts.Count - 1; i >= 0; i--) if (Parts[i].source == s) Parts.RemoveAt(i);
            if (s.TryGetComponent(out AudioLowPassFilter filter)) filter.cutoffFrequency = 22000f;
            s.Stop();
            s.clip = clip;
            s.volume = volume;
            s.pitch = 1f;
            s.panStereo = 0f;
            s.loop = loop;
            return s;
        }

        static void StopSounds()
        {
            EditorApplication.update -= TickSounds;
            Parts.Clear();
            many = null;
            left = 0;
        }

        static void TickSounds()
        {
            double now = AudioSettings.dspTime;
            if (left > 0 && many != null && EditorApplication.timeSinceStartup >= nextAt)
            {
                PlayOne(many);
                left--;
                LastNote = $"{total - left} of {total}   {LastNote}";
                float length = LastClip != null ? LastClip.length : 0.5f;
                nextAt = EditorApplication.timeSinceStartup + Mathf.Clamp(length * 0.8f, 0.18f, 0.7f);
                if (many != null && many.loop) left = 0;
            }
            for (int i = Parts.Count - 1; i >= 0; i--)
            {
                var part = Parts[i];
                if (part.source == null || part.sound == null || now > part.start + 0.1 && !part.source.isPlaying) Parts.RemoveAt(i);
                else Shape(part);
            }
            if (Parts.Count == 0 && left == 0) EditorApplication.update -= TickSounds;
        }

        /// <summary>Everything that can change while a sound plays, except its place in the world.</summary>
        static void Shape(Part part)
        {
            var sound = part.sound;
            float db = part.plan.db + BusDb(sound.bus), semitones = part.plan.semitones, hz = part.plan.lowPassHz;
            float gain = 1f;
            var layer = part.plan.layer;
            if (layer != null && layer.parameter != null)
                gain = Mathf.Clamp01(layer.blend.Evaluate(layer.parameter.Normalize(Value(layer.parameter))));
            if (sound.drift.IsOn)
            {
                float x = sound.drift.Evaluate((float)(AudioSettings.dspTime - part.start), part.offset);
                db -= sound.drift.volumeDb * x;
                semitones += sound.drift.semitones * (x * 2f - 1f);
                hz = Mathf.Min(hz, Dice.BlendHz(22000f, sound.drift.lowPassHz, x));
            }
            foreach (var binding in sound.parameters)
            {
                if (binding.parameter == null) continue;
                float y = binding.curve.Evaluate(binding.parameter.Normalize(Value(binding.parameter)));
                if (binding.target == ParameterTarget.VolumeDb) db += Mathf.Min(0f, y);
                else if (binding.target == ParameterTarget.PitchSemitones) semitones += y;
                else hz = Mathf.Min(hz, Mathf.Clamp(y, 10f, 22000f));
            }
            part.source.volume = gain * Decibels.ToLinear(db);
            part.source.pitch = Decibels.SemitonesToPitch(semitones);
            part.filter.enabled = hz < 21999f;
            part.filter.cutoffFrequency = hz;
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

        static AudioSource Prepare(AudioSource s, AudioClip clip, bool loop) => Reset(s, clip, 0f, loop);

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
