using System.Collections.Generic;
using UnityEngine;

namespace AudioCenter
{
    /// <summary>Scatters short sounds at random times and places: birds, drips, distant traffic, debris.</summary>
    [AddComponentMenu("Audio Center/Random Ambience")]
    public sealed class RandomAmbience : MonoBehaviour
    {
        const int MaxTracked = 32;

        public enum Around { Listener, ThisObject }

        [SerializeField] List<SoundEvent> sounds = new List<SoundEvent>();

        [Header("When")]
        [Tooltip("Seconds between sounds, picked between these.")]
        [SerializeField] Vector2 interval = new Vector2(2f, 8f);
        [Tooltip("How many may be heard at the same time. 0 means no limit.")]
        [SerializeField, Range(0, MaxTracked)] int maxAtOnce;
        [Tooltip("Optional. A game value that makes sounds more frequent: at its maximum the interval above is used, at its minimum nothing plays.")]
        [SerializeField] AudioParameter density;

        [Header("Where")]
        [Tooltip("Around the listener for a world that is everywhere. Around this object for one tree, cave or machine.")]
        [SerializeField] Around around = Around.Listener;
        [Tooltip("Distance from the centre, picked between these.")]
        [SerializeField] Vector2 distance = new Vector2(5f, 15f);
        [Tooltip("Height above or below the centre, picked between these.")]
        [SerializeField] Vector2 height;
        [Tooltip("For 2D games: scatter on X and Y instead of along the ground.")]
        [SerializeField] bool flatWorld;

        [Header("How")]
        [Tooltip("Extra level for each sound in dB, picked between these.")]
        [SerializeField] Vector2 volumeDb;
        [Tooltip("Extra pitch for each sound in semitones, picked between these.")]
        [SerializeField] Vector2 pitch;

        readonly SoundHandle[] playing = new SoundHandle[MaxTracked];
        float progress, wait;
        int last = -1;

        public List<SoundEvent> Sounds => sounds;

        void OnEnable()
        {
            progress = 0f;
            wait = Random.Range(interval.x, interval.y);
        }

        void OnValidate()
        {
            interval.x = Mathf.Max(0.05f, interval.x);
            interval.y = Mathf.Max(interval.x, interval.y);
            distance.x = Mathf.Max(0f, distance.x);
            distance.y = Mathf.Max(distance.x, distance.y);
            height.y = Mathf.Max(height.x, height.y);
            volumeDb.x = Mathf.Clamp(volumeDb.x, -60f, 0f);
            volumeDb.y = Mathf.Clamp(volumeDb.y, volumeDb.x, 0f);
            pitch.y = Mathf.Max(pitch.x, pitch.y);
        }

        void Update()
        {
            // Progress instead of a countdown, so a density change counts at once and not after the next sound.
            progress += Time.deltaTime * (density != null ? density.Normalize(density.Value) : 1f);
            if (progress < wait || sounds.Count == 0) return;
            progress = 0f;
            wait = Mathf.Max(0.05f, Random.Range(interval.x, interval.y));
            Spawn();
        }

        void Spawn()
        {
            var centre = around == Around.ThisObject ? transform : GameAudio.Listener;
            int slot = FreeSlot();
            if (centre == null || slot < 0) return;

            int index = Random.Range(0, sounds.Count);
            if (index == last && sounds.Count > 1) index = (index + Random.Range(1, sounds.Count)) % sounds.Count;
            last = index;
            if (sounds[index] == null) return;

            float angle = Random.value * Mathf.PI * 2f;
            // Squared, so sounds fill the area evenly instead of crowding the centre.
            float radius = Mathf.Sqrt(Mathf.Lerp(distance.x * distance.x, distance.y * distance.y, Random.value));
            float a = Mathf.Cos(angle) * radius, b = Mathf.Sin(angle) * radius, up = Random.Range(height.x, height.y);
            var options = PlayOptions.At(centre.position + (flatWorld ? new Vector3(a, b + up) : new Vector3(a, up, b)));
            options.volume = Decibels.ToLinear(Random.Range(volumeDb.x, volumeDb.y));
            options.semitones = Random.Range(pitch.x, pitch.y);
            playing[slot] = GameAudio.Play(sounds[index], options);
        }

        int FreeSlot()
        {
            int limit = maxAtOnce > 0 ? maxAtOnce : MaxTracked;
            for (int i = 0; i < limit; i++) if (!playing[i].IsPlaying) return i;
            return maxAtOnce > 0 ? -1 : 0;
        }

        void OnDrawGizmosSelected()
        {
            var centre = around == Around.ThisObject || GameAudio.Listener == null ? transform.position : GameAudio.Listener.position;
            Gizmos.color = new Color(0.43f, 0.76f, 0.82f, 0.8f);
            foreach (float radius in new[] { distance.x, distance.y })
            {
                var from = centre + new Vector3(radius, 0f);
                for (int i = 1; i <= 48; i++)
                {
                    float angle = i / 48f * Mathf.PI * 2f, a = Mathf.Cos(angle) * radius, b = Mathf.Sin(angle) * radius;
                    var to = centre + (flatWorld ? new Vector3(a, b) : new Vector3(a, 0f, b));
                    Gizmos.DrawLine(from, to);
                    from = to;
                }
            }
        }
    }
}
