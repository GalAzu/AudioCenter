using System;
using System.Collections.Generic;
using UnityEngine;

namespace AudioCenter
{
    [Serializable]
    public sealed class MusicLayer
    {
        public string name = "Layer";
        public AudioClip clip;
        [Range(-40f, 0f)] public float volumeDb;
        [Tooltip("Left to right is intensity from 0 to 1. Height is how loud the layer is.")]
        public AnimationCurve intensity = AnimationCurve.Constant(0f, 1f, 1f);
    }

    /// <summary>A piece of music made of one or more layers that always stay in time.</summary>
    [CreateAssetMenu(menuName = "Audio Center/Music Track", order = 2)]
    public sealed class MusicTrack : ScriptableObject
    {
        [Min(1f)] public float bpm = 120f;
        [Min(1)] public int beatsPerBar = 4;
        [Tooltip("Optional. Plays once before the loop, with no gap.")]
        public AudioClip intro;
        public List<MusicLayer> layers = new List<MusicLayer>();
        public bool loop = true;
        [Tooltip("Good moments to leave this track, in beats from its start. Used when another track enters on Next Cue.")]
        public List<float> exits = new List<float>();
        [Tooltip("Plays when a track that does not loop ends.")]
        public MusicTrack next;
        [Tooltip("More tracks that may follow. One is picked at random each time, so long sessions do not repeat in a fixed order.")]
        public List<MusicTrack> orNext = new List<MusicTrack>();
        public AudioBus bus;
        [Range(-40f, 0f)] public float volumeDb = -3f;

        [Tooltip("When this track takes over from another one.")]
        public MusicSync enterSync = MusicSync.NextBar;
        [Min(0f)] public float crossfade = 0.5f;
        [Tooltip("Seconds for a layer to fade fully in or out.")]
        [Min(0f)] public float layerFade = 0.8f;
        [Tooltip("Optional. Drives intensity from a game value instead of GameAudio.Music.Intensity.")]
        public AudioParameter intensityParameter;

        /// <summary>One of the tracks that may follow, or null.</summary>
        internal MusicTrack PickNext()
        {
            int count = next != null ? 1 : 0;
            foreach (var t in orNext) if (t != null) count++;
            if (count == 0) return null;
            int pick = UnityEngine.Random.Range(0, count);
            if (next != null && pick-- == 0) return next;
            foreach (var t in orNext) if (t != null && pick-- == 0) return t;
            return null;
        }

        public double SecondsPerBeat => 60.0 / Mathf.Max(1f, bpm);

        public double IntroSeconds => Length(intro);

        /// <summary>The longest layer.</summary>
        public double BodySeconds
        {
            get
            {
                double longest = 0;
                for (int i = 0; i < layers.Count; i++) longest = Math.Max(longest, Length(layers[i].clip));
                return longest;
            }
        }

        public void Play() => GameAudio.Music.Play(this);

        // Samples, because AudioClip.length is a float and drifts on long files.
        static double Length(AudioClip clip) => clip == null ? 0 : (double)clip.samples / clip.frequency;
    }
}
