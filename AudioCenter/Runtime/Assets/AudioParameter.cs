using UnityEngine;

namespace AudioCenter
{
    /// <summary>A named game value that sounds and music can react to.</summary>
    [CreateAssetMenu(menuName = "Audio Center/Parameter", order = 3)]
    public sealed class AudioParameter : ScriptableObject
    {
        public float min;
        public float max = 1f;
        public float defaultValue;
        [Tooltip("Seconds to travel the whole range. Removes sudden jumps.")]
        [Min(0f)] public float smoothing = 0.1f;
        [Tooltip("Use another time when the value falls, for example fast into danger and slowly out of it.")]
        public bool separateFall;
        [Tooltip("Seconds to travel the whole range on the way down.")]
        [Min(0f)] public float fallSmoothing = 1f;

        /// <summary>The value for every sound that has no value of its own.</summary>
        public float Value
        {
            get => GameAudio.GetParameter(this);
            set => GameAudio.SetParameter(this, value);
        }

        /// <summary>One smoothing step towards the target.</summary>
        internal float Smooth(float current, float target, float dt)
        {
            float seconds = separateFall && target < current ? fallSmoothing : smoothing;
            return seconds <= 0f ? target : Mathf.MoveTowards(current, target, (max - min) / seconds * dt);
        }

        public float Normalize(float value) => Mathf.InverseLerp(min, max, value);
    }
}
