using System;
using UnityEngine;

namespace AudioCenter
{
    public enum DriftShape
    {
        /// <summary>Moves without a pattern, like wind.</summary>
        Wander,
        /// <summary>Moves up and down evenly, like a siren or a slow pulse.</summary>
        Wave
    }

    /// <summary>Slow movement while a sound plays, so a loop never sounds frozen.</summary>
    [Serializable]
    public sealed class SoundDrift
    {
        public DriftShape shape = DriftShape.Wander;
        [Tooltip("Seconds for one movement. Short values give tremolo and vibrato.")]
        [Min(0.02f)] public float seconds = 4f;
        [Tooltip("The level dips by up to this many dB.")]
        [Range(0f, 24f)] public float volumeDb;
        [Tooltip("The pitch moves up and down by this many semitones.")]
        [Range(0f, 12f)] public float semitones;
        [Tooltip("At the darkest point, sound above this frequency is cut. 22000 means no change.")]
        [Range(100f, 22000f)] public float lowPassHz = 22000f;

        public bool IsOn => volumeDb > 0f || semitones > 0f || lowPassHz < 21999f;

        /// <returns>From 0 to 1.</returns>
        public float Evaluate(float time, float offset)
        {
            float t = time / Mathf.Max(0.02f, seconds);
            if (shape == DriftShape.Wave) return 0.5f + 0.5f * Mathf.Sin((t + offset) * Mathf.PI * 2f);
            // Crosses the noise at an angle: along a whole number it can stand still for seconds.
            float noise = Mathf.PerlinNoise(t * 2f, offset * 100f + t * 0.73f);
            // Noise stays near the middle, so stretch it to use the whole range, with soft ends.
            return Mathf.SmoothStep(0f, 1f, (noise - 0.5f) * 1.4f + 0.5f);
        }
    }
}
