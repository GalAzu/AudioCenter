using UnityEngine;

namespace SoundDesk
{
    /// <summary>Plays a music track when the scene starts. The same track carries on between scenes.</summary>
    [AddComponentMenu("SoundDesk/Music Starter")]
    public sealed class MusicStarter : MonoBehaviour
    {
        [SerializeField] MusicTrack track;
        [SerializeField, Range(0f, 1f)] float intensity;
        [SerializeField] bool stopWhenDestroyed;

        public MusicTrack Track { get => track; set => track = value; }

        void Start()
        {
            if (track == null) return;
            AudioDesk.Music.Intensity = intensity;
            track.Play();
        }

        public void StopMusic(float fadeSeconds) => AudioDesk.Music.Stop(fadeSeconds);

        void OnDestroy()
        {
            if (stopWhenDestroyed && track != null && AudioDesk.Music.Track == track) AudioDesk.Music.Stop();
        }
    }
}
