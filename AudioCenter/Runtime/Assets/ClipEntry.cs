using System;
using UnityEngine;

namespace AudioCenter
{
    [Serializable]
    public sealed class ClipEntry
    {
        public AudioClip clip;
        [Tooltip("Chance compared with the other clips. 2 plays twice as often as 1.")]
        [Min(0f)] public float weight = 1f;
        [Tooltip("Evens out clips that were exported at different levels.")]
        [Range(-24f, 0f)] public float volumeDb;
    }

    /// <summary>Lets a game value, such as speed or health, change a sound while it plays.</summary>
    [Serializable]
    public sealed class ParameterBinding
    {
        public AudioParameter parameter;
        public ParameterTarget target = ParameterTarget.VolumeDb;
        [Tooltip("Left to right is the parameter from its minimum to its maximum. Height is the result.")]
        public AnimationCurve curve = AnimationCurve.Linear(0f, -24f, 1f, 0f);
    }
}
