using System;
using System.Collections.Generic;
using UnityEngine;

namespace SoundDesk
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
    [CreateAssetMenu(menuName = "SoundDesk/Music Track", order = 2)]
    public sealed class MusicTrack : ScriptableObject
    {
        [Min(1f)] public float bpm = 120f;
        [Min(1)] public int beatsPerBar = 4;
        [Tooltip("Optional. Plays once before the loop, with no gap.")]
        public AudioClip intro;
        public List<MusicLayer> layers = new List<MusicLayer>();
        public bool loop = true;
        [Tooltip("Plays when a track that does not loop ends.")]
        public MusicTrack next;
        public AudioBus bus;
        [Range(-40f, 0f)] public float volumeDb = -3f;

        [Tooltip("When this track takes over from another one.")]
        public MusicSync enterSync = MusicSync.NextBar;
        [Min(0f)] public float crossfade = 0.5f;
        [Tooltip("Seconds for a layer to fade fully in or out.")]
        [Min(0f)] public float layerFade = 0.8f;
        [Tooltip("Optional. Drives intensity from a game value instead of AudioDesk.Music.Intensity.")]
        public AudioParameter intensityParameter;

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

        public void Play() => AudioDesk.Music.Play(this);

        // Samples, because AudioClip.length is a float and drifts on long files.
        static double Length(AudioClip clip) => clip == null ? 0 : (double)clip.samples / clip.frequency;
    }
}
