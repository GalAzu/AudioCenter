using UnityEngine;

namespace Roomtone
{
    /// <summary>Puts an ordinary AudioSource, such as a video player's, under a Roomtone bus.</summary>
    [AddComponentMenu("Roomtone/Bus Follower"), RequireComponent(typeof(AudioSource))]
    public sealed class BusFollower : MonoBehaviour
    {
        [SerializeField] AudioBus bus;
        [SerializeField, Range(0f, 1f)] float volume = 1f;

        AudioSource source;

        void Awake()
        {
            source = GetComponent<AudioSource>();
            if (bus != null) source.outputAudioMixerGroup = bus.ResolveMixerGroup();
        }

        void Update() => source.volume = volume * GameAudio.BusGain(bus);
    }
}
