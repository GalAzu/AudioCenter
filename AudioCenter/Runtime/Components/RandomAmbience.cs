using System.Collections.Generic;
using UnityEngine;

namespace AudioCenter
{
    /// <summary>Scatters short sounds around the listener at random times: birds, drips, distant traffic.</summary>
    [AddComponentMenu("Audio Center/Random Ambience")]
    public sealed class RandomAmbience : MonoBehaviour
    {
        [SerializeField] List<SoundEvent> sounds = new List<SoundEvent>();
        [Tooltip("Seconds between sounds, picked between these.")]
        [SerializeField] Vector2 interval = new Vector2(2f, 8f);
        [Tooltip("Distance from the listener, picked between these.")]
        [SerializeField] Vector2 distance = new Vector2(5f, 15f);
        [Tooltip("For 2D games: scatter on X and Y instead of along the ground.")]
        [SerializeField] bool flatWorld;

        float timer;

        public List<SoundEvent> Sounds => sounds;

        void OnEnable() => timer = Random.Range(interval.x, interval.y);

        void Update()
        {
            timer -= Time.deltaTime;
            if (timer > 0f || sounds.Count == 0) return;
            timer = Mathf.Max(0.05f, Random.Range(interval.x, interval.y));
            var listener = GameAudio.Listener;
            var sound = sounds[Random.Range(0, sounds.Count)];
            if (listener == null || sound == null) return;
            float angle = Random.value * Mathf.PI * 2f, radius = Random.Range(distance.x, distance.y);
            float a = Mathf.Cos(angle) * radius, b = Mathf.Sin(angle) * radius;
            sound.Play(listener.position + (flatWorld ? new Vector3(a, b) : new Vector3(a, 0f, b)));
        }
    }
}
