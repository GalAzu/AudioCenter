using UnityEngine;

namespace AudioCenter
{
    /// <summary>
    /// Finds out whether a wall stands between a sound and the listener.
    /// Triggers never count. Neither does a collider that holds one of the two ends,
    /// such as the player's own body around the listener.
    /// </summary>
    internal static class Occlusion
    {
        static readonly RaycastHit[] hits = new RaycastHit[8];
        static readonly RaycastHit2D[] hits2D = new RaycastHit2D[8];

        public static bool Blocked(Vector3 sound, Vector3 ear, bool is3D, LayerMask walls)
        {
            if (!is3D) return Blocked2D(sound, ear, walls);
            var path = ear - sound;
            float length = path.magnitude;
            if (length < 0.01f) return false;
            int count = Physics.RaycastNonAlloc(sound, path / length, hits, length, walls, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (!Holds(hits[i].collider, ear) && !Holds(hits[i].collider, sound)) return true;
            return false;
        }

        static bool Blocked2D(Vector2 sound, Vector2 ear, LayerMask walls)
        {
            var filter = new ContactFilter2D { useTriggers = false };
            filter.SetLayerMask(walls);
            int count = Physics2D.Linecast(sound, ear, filter, hits2D);
            for (int i = 0; i < count; i++)
                if (!hits2D[i].collider.OverlapPoint(ear) && !hits2D[i].collider.OverlapPoint(sound)) return true;
            return false;
        }

        static bool Holds(Collider collider, Vector3 point)
        {
            if (!collider.bounds.Contains(point)) return false;
            switch (collider)
            {
                case CharacterController _: return true;
                // Unity cannot measure these, and an open shape holds nothing.
                case TerrainCollider _: return false;
                case MeshCollider mesh when !mesh.convex: return false;
                default: return (collider.ClosestPoint(point) - point).sqrMagnitude < 1e-6f;
            }
        }
    }
}
