using UnityEngine;

namespace SoundDesk
{
    /// <summary>A named game value that sounds and music can react to.</summary>
    [CreateAssetMenu(menuName = "SoundDesk/Parameter", order = 3)]
    public sealed class AudioParameter : ScriptableObject
    {
        public float min;
        public float max = 1f;
        public float defaultValue;
        [Tooltip("Seconds to travel the whole range. Removes sudden jumps.")]
        [Min(0f)] public float smoothing = 0.1f;

        /// <summary>The value for every sound that has no value of its own.</summary>
        public float Value
        {
            get => AudioDesk.GetParameter(this);
            set => AudioDesk.SetParameter(this, value);
        }

        public float Normalize(float value) => Mathf.InverseLerp(min, max, value);
    }
}
