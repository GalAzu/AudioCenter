using UnityEngine;

namespace AudioCenter
{
    public enum TriggerMoment
    {
        None, Start, Enable, Disable, Destroy,
        CollisionEnter, CollisionExit, TriggerEnter, TriggerExit,
        BecomeVisible, BecomeInvisible
    }

    /// <summary>Plays or stops a sound when something happens to this object. No code needed. Works in 2D and 3D.</summary>
    [AddComponentMenu("Audio Center/Sound Trigger")]
    public sealed class SoundTrigger : MonoBehaviour
    {
        [SerializeField] SoundEvent sound;
        [SerializeField] TriggerMoment playOn = TriggerMoment.Start;
        [SerializeField] TriggerMoment stopOn = TriggerMoment.None;
        [Tooltip("Follow this object. Turn off to stay where the sound started.")]
        [SerializeField] bool attach = true;
        [Tooltip("Only react to objects with this tag. Leave empty for any.")]
        [SerializeField] string otherTag;

        [Header("Collisions")]
        [Tooltip("Softer hits than this are ignored.")]
        [SerializeField, Min(0f)] float minSpeed = 0.5f;
        [Tooltip("Hits at this speed play at full level. 0 plays every hit at full level.")]
        [SerializeField, Min(0f)] float fullSpeed = 8f;
        [Tooltip("Optional. Receives the hit speed.")]
        [SerializeField] AudioParameter speedParameter;

        SoundHandle handle;

        public SoundEvent Sound { get => sound; set => sound = value; }
        public TriggerMoment PlayOn { get => playOn; set => playOn = value; }

        /// <summary>Can be called from a UnityEvent or an animation event.</summary>
        public void Play() => PlayAt(transform.position, 1f, 0f, attach);
        public void Stop() => handle.Stop();

        void PlayAt(Vector3 point, float volume, float speed, bool follow)
        {
            if (sound == null) return;
            var options = PlayOptions.At(point);
            if (follow) options.follow = transform;
            options.volume = volume;
            handle = GameAudio.Play(sound, options);
            if (speedParameter != null) handle.SetParameter(speedParameter, speed);
        }

        void On(TriggerMoment moment)
        {
            if (stopOn == moment) Stop();
            // An object that is going away cannot carry a sound with it.
            bool leaving = moment == TriggerMoment.Disable || moment == TriggerMoment.Destroy;
            if (playOn == moment) PlayAt(transform.position, 1f, 0f, attach && !leaving);
        }

        void Hit(TriggerMoment moment, Vector3 point, float speed)
        {
            if (stopOn == moment) Stop();
            if (playOn != moment || speed < minSpeed) return;
            PlayAt(point, fullSpeed <= 0f ? 1f : Mathf.Clamp01(speed / fullSpeed), speed, false);
        }

        bool Accepts(Component other) => string.IsNullOrEmpty(otherTag) || other.tag == otherTag;

        void Start() => On(TriggerMoment.Start);
        void OnEnable() => On(TriggerMoment.Enable);
        void OnDisable() => On(TriggerMoment.Disable);
        void OnDestroy() => On(TriggerMoment.Destroy);
        void OnBecameVisible() => On(TriggerMoment.BecomeVisible);
        void OnBecameInvisible() => On(TriggerMoment.BecomeInvisible);

        void OnCollisionEnter(Collision c)
        {
            if (Accepts(c.collider) && c.contactCount > 0)
                Hit(TriggerMoment.CollisionEnter, c.GetContact(0).point, c.relativeVelocity.magnitude);
        }
        void OnCollisionEnter2D(Collision2D c)
        {
            if (Accepts(c.collider) && c.contactCount > 0)
                Hit(TriggerMoment.CollisionEnter, c.GetContact(0).point, c.relativeVelocity.magnitude);
        }
        void OnCollisionExit(Collision c) { if (Accepts(c.collider)) On(TriggerMoment.CollisionExit); }
        void OnCollisionExit2D(Collision2D c) { if (Accepts(c.collider)) On(TriggerMoment.CollisionExit); }
        void OnTriggerEnter(Collider c) { if (Accepts(c)) On(TriggerMoment.TriggerEnter); }
        void OnTriggerEnter2D(Collider2D c) { if (Accepts(c)) On(TriggerMoment.TriggerEnter); }
        void OnTriggerExit(Collider c) { if (Accepts(c)) On(TriggerMoment.TriggerExit); }
        void OnTriggerExit2D(Collider2D c) { if (Accepts(c)) On(TriggerMoment.TriggerExit); }
    }
}
