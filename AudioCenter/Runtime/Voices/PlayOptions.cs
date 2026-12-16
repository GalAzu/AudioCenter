using UnityEngine;

namespace AudioCenter
{
    /// <summary>Per-play settings. Start from Default, At or On, then change what you need.</summary>
    public struct PlayOptions
    {
        public Vector3 position;
        public bool hasPosition;
        public Transform follow;
        /// <summary>Extra gain from 0 to 1, for example impact strength.</summary>
        public float volume;
        /// <summary>Added to the pitch chosen by the sound event.</summary>
        public float semitones;
        /// <summary>Exact start on the AudioSettings.dspTime clock. 0 starts now.</summary>
        public double startDspTime;

        public static PlayOptions Default => new PlayOptions { volume = 1f };
        public static PlayOptions At(Vector3 position) =>
            new PlayOptions { volume = 1f, position = position, hasPosition = true };
        public static PlayOptions On(Transform target) => new PlayOptions
        {
            volume = 1f, follow = target, hasPosition = target != null,
            position = target != null ? target.position : default
        };
    }
}
