using UnityEngine;

namespace AudioCenter
{
    /// <summary>Steps that match the ground. Steps by distance walked, or call Step from an animation event.</summary>
    [AddComponentMenu("Audio Center/Footsteps")]
    public sealed class Footsteps : MonoBehaviour
    {
        [SerializeField] SurfaceSet surfaces;
        [Tooltip("Distance between steps. 0 turns this off, for animation events.")]
        [SerializeField, Min(0f)] float stride = 1.6f;
        [Tooltip("Use 2D physics. Turn off Ray Down as well for top-down games.")]
        [SerializeField] bool use2D;
        [Tooltip("Look for ground below. Off checks the ground at this exact point, for top-down 2D.")]
        [SerializeField] bool rayDown = true;
        [SerializeField, Min(0.01f)] float rayLength = 1.5f;
        [SerializeField] LayerMask ground = ~0;

        static readonly RaycastHit[] Hits = new RaycastHit[8];
        static readonly RaycastHit2D[] Hits2D = new RaycastHit2D[8];
        static readonly Collider2D[] Overlaps = new Collider2D[8];

        Vector3 last;
        float walked;
        ContactFilter2D filter;

        public void Configure(SurfaceSet surfaces, float stride, bool use2D, bool rayDown, float rayLength)
        {
            this.surfaces = surfaces;
            this.stride = stride;
            this.use2D = use2D;
            this.rayDown = rayDown;
            this.rayLength = rayLength;
        }

        void OnEnable()
        {
            last = transform.position;
            filter = new ContactFilter2D { useTriggers = false };
            filter.SetLayerMask(ground);
        }

        void Update()
        {
            if (stride <= 0f) return;
            var moved = transform.position - last;
            last = transform.position;
            if (!use2D) moved.y = 0f;
            else if (rayDown) moved.y = 0f;
            float step = moved.magnitude;
            if (step > stride * 2f) return; // Teleported.
            walked += step;
            if (walked < stride) return;
            walked %= stride;
            Step();
        }

        /// <summary>Plays one step for the ground underneath. Does nothing in the air.</summary>
        public void Step()
        {
            if (surfaces == null) return;
            var sound = use2D ? Find2D() : Find3D();
            if (sound != null) sound.Play(transform.position);
        }

        SoundEvent Find3D()
        {
            int count = Physics.RaycastNonAlloc(transform.position, Vector3.down, Hits, rayLength, ground,
                QueryTriggerInteraction.Ignore);
            int best = -1;
            for (int i = 0; i < count; i++)
                if (!Hits[i].collider.transform.IsChildOf(transform) && (best < 0 || Hits[i].distance < Hits[best].distance))
                    best = i;
            return best < 0 ? null : surfaces.Find(Hits[best].collider, Hits[best].point);
        }

        SoundEvent Find2D()
        {
            if (rayDown)
            {
                int hits = Physics2D.Raycast(transform.position, Vector2.down, filter, Hits2D, rayLength);
                for (int i = 0; i < hits; i++) // Already sorted by distance.
                    if (!Hits2D[i].collider.transform.IsChildOf(transform))
                        return surfaces.Find(Hits2D[i].collider, Hits2D[i].point);
                return null;
            }
            // Top-down floors are usually triggers, because solid ones would block the player.
            var floors = filter;
            floors.useTriggers = true;
            int count = Physics2D.OverlapPoint(transform.position, floors, Overlaps);
            for (int i = 0; i < count; i++)
            {
                if (Overlaps[i].transform.IsChildOf(transform)) continue;
                var sound = surfaces.Match(Overlaps[i], transform.position);
                if (sound != null) return sound;
            }
            return surfaces.fallback;
        }
    }
}
