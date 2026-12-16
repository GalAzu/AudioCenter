using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace AudioCenter
{
    /// <summary>One thing that can be heard. Designers tune it here; code only calls Play.</summary>
    [CreateAssetMenu(menuName = "Audio Center/Sound Event", order = 0)]
    public sealed class SoundEvent : ScriptableObject
    {
        // Clips
        public List<ClipEntry> clips = new List<ClipEntry>();
        public PlayOrder order = PlayOrder.RandomNoRepeat;
        [Tooltip("Optional. Plays a Unity Audio Random Container instead of the clips above.")]
        public AudioResource container;

        // Sound
        public AudioBus bus;
        [Tooltip("Each play picks a level between these, in dB.")]
        public Vector2 volumeDb = new Vector2(-3f, 0f);
        [Tooltip("Each play picks a pitch between these, in semitones.")]
        public Vector2 pitch = new Vector2(-1f, 1f);
        public bool loop;
        [Min(0f)] public float fadeIn;
        [Min(0f)] public float fadeOut = 0.05f;
        [Tooltip("Seconds to wait before the sound starts, picked between these.")]
        public Vector2 delay;
        [Range(0f, 1f)] public float probability = 1f;
        [Tooltip("Slow motion lowers the pitch.")]
        public bool followTimeScale;

        // Limits
        public SoundPriority priority = SoundPriority.Normal;
        [Tooltip("How many copies may play at once. 0 means no limit.")]
        [Min(0)] public int maxInstances = 8;
        public LimitAction whenFull = LimitAction.StealOldest;
        [Tooltip("Shortest time between two plays, in seconds. Stops many identical hits in one frame.")]
        [Min(0f)] public float cooldown = 0.03f;

        // Space
        public SpaceMode space = SpaceMode.Flat;
        public Falloff falloff = Falloff.Natural;
        [Min(0.01f)] public float minDistance = 2f;
        [Min(0.02f)] public float maxDistance = 30f;
        [Tooltip("0 is a point. 180 surrounds the listener. 3D only.")]
        [Range(0f, 360f)] public float spread;
        [Range(0f, 5f)] public float doppler;
        [Range(0f, 1.1f)] public float reverbZoneMix = 1f;
        [Tooltip("One-shots too far away to hear do not use a voice.")]
        public bool skipOutOfRange = true;
        [Tooltip("Walls between the sound and the listener muffle it.")]
        public bool occlusion;

        // Parameters and captions
        public List<ParameterBinding> parameters = new List<ParameterBinding>();
        [Tooltip("Shown to players who use captions. Leave empty for none.")]
        public string caption;

        [System.NonSerialized] AnimationCurve rolloff;
        [System.NonSerialized] Vector3 rolloffKey;

        public bool HasSound
        {
            get
            {
                if (container != null) return true;
                for (int i = 0; i < clips.Count; i++)
                    if (clips[i] != null && clips[i].clip != null) return true;
                return false;
            }
        }

        public SoundHandle Play() => GameAudio.Play(this, PlayOptions.Default);

        public SoundHandle Play(Vector3 position) => GameAudio.Play(this, PlayOptions.At(position));

        /// <summary>Plays and follows the target. A loop stops by itself when the target is destroyed.</summary>
        public SoundHandle PlayAttached(Transform target) => GameAudio.Play(this, PlayOptions.On(target));

        /// <summary>Stops every copy that is playing.</summary>
        public void StopAll(float fadeSeconds = -1f) => GameAudio.StopAll(this, fadeSeconds);

        internal AnimationCurve Rolloff
        {
            get
            {
                var key = new Vector3(minDistance, maxDistance, (float)falloff);
                if (rolloff == null || rolloffKey != key)
                {
                    rolloff = Attenuation.BuildCurve(falloff, minDistance, maxDistance);
                    rolloffKey = key;
                }
                return rolloff;
            }
        }

        void OnValidate()
        {
            maxDistance = Mathf.Max(maxDistance, minDistance + 0.01f);
            volumeDb = Ordered(volumeDb, Decibels.Silence, 0f);
            pitch = Ordered(pitch, -24f, 24f);
            delay = Ordered(delay, 0f, 60f);
        }

        static Vector2 Ordered(Vector2 v, float low, float high)
        {
            v.x = Mathf.Clamp(v.x, low, high);
            v.y = Mathf.Clamp(v.y, v.x, high);
            return v;
        }
    }
}
