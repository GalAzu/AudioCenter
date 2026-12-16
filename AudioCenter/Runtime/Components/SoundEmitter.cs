using UnityEngine;

namespace AudioCenter
{
    /// <summary>A looping sound in the world, such as a fire or a river. Uses a voice only while it can be heard.</summary>
    [AddComponentMenu("Audio Center/Sound Emitter")]
    public sealed class SoundEmitter : MonoBehaviour
    {
        const float CheckInterval = 0.2f;
        const float LeaveMargin = 1.1f; // Leaving takes a little more distance, so the edge does not flicker.

        [SerializeField] SoundEvent sound;

        SoundHandle handle;
        float nextCheck;

        public SoundEvent Sound { get => sound; set { handle.Stop(); sound = value; } }
        public SoundHandle Handle => handle;

        void OnEnable() => nextCheck = 0f;
        void OnDisable() => handle.Stop();

        void Update()
        {
            if (sound == null || Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + CheckInterval;
            bool playing = handle.IsPlaying;
            bool near = InRange(playing ? LeaveMargin : 1f);
            if (near && !playing) handle = sound.PlayAttached(transform);
            else if (!near && playing) handle.Stop();
        }

        bool InRange(float margin)
        {
            if (sound.space == SpaceMode.Flat) return true;
            var listener = GameAudio.Listener;
            if (listener == null) return true;
            var offset = transform.position - listener.position;
            if (sound.space == SpaceMode.World2D) offset.z = 0f;
            return offset.magnitude < sound.maxDistance * margin;
        }

        void OnDrawGizmosSelected()
        {
            if (sound == null || sound.space == SpaceMode.Flat) return;
            Gizmos.color = new Color(0.95f, 0.42f, 0.3f);
            Gizmos.DrawWireSphere(transform.position, sound.minDistance);
            Gizmos.color = new Color(0.4f, 0.7f, 0.78f);
            Gizmos.DrawWireSphere(transform.position, sound.maxDistance);
        }
    }
}
