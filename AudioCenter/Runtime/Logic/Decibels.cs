using UnityEngine;

namespace AudioCenter
{
    /// <summary>The one place where dB, linear gain, semitones and pitch are converted.</summary>
    public static class Decibels
    {
        /// <summary>At or below this level a sound is treated as silent.</summary>
        public const float Silence = -60f;

        public static float ToLinear(float db) => db <= Silence ? 0f : Mathf.Pow(10f, db / 20f);

        public static float FromLinear(float gain) =>
            gain <= 0.001f ? Silence : Mathf.Max(Silence, 20f * Mathf.Log10(gain));

        public static float SemitonesToPitch(float semitones) => Mathf.Pow(2f, semitones / 12f);
    }
}
