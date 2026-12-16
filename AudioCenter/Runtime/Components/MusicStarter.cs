using UnityEngine;

namespace AudioCenter
{
    /// <summary>Plays a music track when the scene starts. The same track carries on between scenes.</summary>
    [AddComponentMenu("Audio Center/Music Starter")]
    public sealed class MusicStarter : MonoBehaviour
    {
        [SerializeField] MusicTrack track;
        [SerializeField, Range(0f, 1f)] float intensity;
        [SerializeField] bool stopWhenDestroyed;

        public MusicTrack Track { get => track; set => track = value; }

        void Start()
        {
            if (track == null) return;
            GameAudio.Music.Intensity = intensity;
            track.Play();
        }

        public void StopMusic(float fadeSeconds) => GameAudio.Music.Stop(fadeSeconds);

        void OnDestroy()
        {
            if (stopWhenDestroyed && track != null && GameAudio.Music.Track == track) GameAudio.Music.Stop();
        }
    }
}
