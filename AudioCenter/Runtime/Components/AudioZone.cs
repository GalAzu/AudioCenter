using UnityEngine;

namespace AudioCenter
{
    /// <summary>
    /// An area that changes the audio while the player is inside: ambience, music, intensity or mix.
    /// Needs a 2D or 3D collider set to Is Trigger.
    /// </summary>
    [AddComponentMenu("Audio Center/Audio Zone")]
    public sealed class AudioZone : MonoBehaviour
    {
        [Tooltip("Only objects with this tag count. Leave empty for any.")]
        [SerializeField] string playerTag = "Player";
        [Tooltip("Loops while inside.")]
        [SerializeField] SoundEvent ambience;
        [Tooltip("Takes over when entering.")]
        [SerializeField] MusicTrack music;
        [Tooltip("Optional. Returns when leaving.")]
        [SerializeField] MusicTrack musicAfter;
        [SerializeField] bool setIntensity;
        [SerializeField, Range(0f, 1f)] float intensityInside = 1f;
        [SerializeField, Range(0f, 1f)] float intensityOutside;
        [Tooltip("Active while inside, such as Underwater or Cave.")]
        [SerializeField] MixState mixState;

        int inside;
        SoundHandle handle;

        public void Configure(string tag, SoundEvent ambience, MixState state, bool setIntensity, float insideValue, float outsideValue)
        {
            playerTag = tag;
            this.ambience = ambience;
            mixState = state;
            this.setIntensity = setIntensity;
            intensityInside = insideValue;
            intensityOutside = outsideValue;
        }

        bool Accepts(Component other) => string.IsNullOrEmpty(playerTag) || other.tag == playerTag;

        void Enter(Component other)
        {
            // A player built from several colliders must only count once.
            if (!Accepts(other) || ++inside > 1) return;
            if (ambience != null) handle = ambience.PlayAttached(transform);
            if (music != null) music.Play();
            if (setIntensity) GameAudio.Music.Intensity = intensityInside;
            if (mixState != null) mixState.Push();
        }

        void Exit(Component other)
        {
            if (!Accepts(other) || inside == 0 || --inside > 0) return;
            Leave();
        }

        void Leave()
        {
            handle.Stop();
            if (musicAfter != null) musicAfter.Play();
            if (setIntensity) GameAudio.Music.Intensity = intensityOutside;
            if (mixState != null) mixState.Pop();
        }

        void OnDisable()
        {
            if (inside == 0) return;
            inside = 0;
            Leave();
        }

        void OnTriggerEnter(Collider c) => Enter(c);
        void OnTriggerExit(Collider c) => Exit(c);
        void OnTriggerEnter2D(Collider2D c) => Enter(c);
        void OnTriggerExit2D(Collider2D c) => Exit(c);
    }
}
