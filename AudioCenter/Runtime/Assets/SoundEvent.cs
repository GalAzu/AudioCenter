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
        [Tooltip("For Random No Repeat: how many of the latest clips may not come up again.")]
        [Range(1, 16)] public int avoidLast = 1;
        [Tooltip("More clips that play together with the main ones.")]
        public List<SoundLayer> layers = new List<SoundLayer>();

        // Sound
        public AudioBus bus;
        [Tooltip("Each play picks a level between these, in dB.")]
        public Vector2 volumeDb = new Vector2(-3f, 0f);
        [Tooltip("Each play picks a pitch between these, in semitones.")]
        public Vector2 pitch = new Vector2(-1f, 1f);
        [Tooltip("Even: any value in a range. Mostly Middle: extremes are rare, which sounds more human.")]
        public RandomShape randomShape = RandomShape.Even;
        [Tooltip("Left (-1) to right (1), picked between these. For flat and 2D sounds.")]
        public Vector2 pan;
        [Tooltip("Cuts everything above a frequency picked between these. 22000 means no cut.")]
        public Vector2 lowPassHz = new Vector2(22000f, 22000f);
        [Tooltip("Starts at a random place in the clip. 1 is anywhere, 0.2 is somewhere in the first fifth. " +
                 "Best for loops, so two copies never line up.")]
        [Range(0f, 1f)] public float randomStart;
        [Tooltip("Slow movement while the sound plays.")]
        public SoundDrift drift = new SoundDrift();

        // Burst
        [Tooltip("How many times one play repeats, picked between these.")]
        public Vector2Int repeats = new Vector2Int(1, 1);
        [Tooltip("Seconds between repeats, picked between these.")]
        public Vector2 repeatGap = new Vector2(0.08f, 0.12f);
        [Tooltip("Each gap is multiplied by this. Below 1 speeds up like a bouncing ball, above 1 slows down.")]
        [Range(0.5f, 1.5f)] public float repeatSpeedUp = 1f;
        [Tooltip("Added to the level on every repeat, in dB.")]
        [Range(-12f, 0f)] public float repeatVolumeDb;
        [Tooltip("Added to the pitch on every repeat, in semitones.")]
        [Range(-4f, 4f)] public float repeatPitch;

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
        [Tooltip("Air takes the highs away over distance. This is what is left at the maximum distance. 22000 means no change.")]
        [Range(200f, 22000f)] public float farLowPassHz = 22000f;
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
                if (HasClip(clips)) return true;
                for (int i = 0; i < layers.Count; i++)
                    if (layers[i] != null && HasClip(layers[i].clips)) return true;
                return false;
            }
        }

        static bool HasClip(List<ClipEntry> entries)
        {
            for (int i = 0; i < entries.Count; i++)
                if (entries[i] != null && entries[i].clip != null) return true;
            return false;
        }

        /// <summary>The main clips and the clips of every layer.</summary>
        public IEnumerable<ClipEntry> AllClips
        {
            get
            {
                foreach (var entry in clips) if (entry != null) yield return entry;
                foreach (var layer in layers)
                    if (layer != null)
                        foreach (var entry in layer.clips) if (entry != null) yield return entry;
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
            pan = Ordered(pan, -1f, 1f);
            lowPassHz = Ordered(lowPassHz, 100f, 22000f);
            repeatGap = Ordered(repeatGap, 0.005f, 10f);
            repeats.x = Mathf.Clamp(repeats.x, 1, SoundRoller.MaxParts);
            repeats.y = Mathf.Clamp(repeats.y, repeats.x, SoundRoller.MaxParts);
            foreach (var layer in layers)
            {
                if (layer == null) continue;
                layer.volumeDb = Ordered(layer.volumeDb, -40f, 0f);
                layer.pitch = Ordered(layer.pitch, -24f, 24f);
                layer.delay = Ordered(layer.delay, 0f, 10f);
            }
        }

        static Vector2 Ordered(Vector2 v, float low, float high)
        {
            v.x = Mathf.Clamp(v.x, low, high);
            v.y = Mathf.Clamp(v.y, v.x, high);
            return v;
        }
    }
}
