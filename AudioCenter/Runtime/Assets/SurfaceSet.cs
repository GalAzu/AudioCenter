using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace AudioCenter
{
    /// <summary>Chooses a sound from what was touched: physics material, terrain layer, tile or tag.</summary>
    [CreateAssetMenu(menuName = "Audio Center/Surface Set", order = 5)]
    public sealed class SurfaceSet : ScriptableObject
    {
        [Serializable]
        public sealed class Surface
        {
            public string name = "Surface";
            public SoundEvent sound;
            public List<PhysicsMaterial> materials = new List<PhysicsMaterial>();
            public List<PhysicsMaterial2D> materials2D = new List<PhysicsMaterial2D>();
            public List<TerrainLayer> terrainLayers = new List<TerrainLayer>();
            public List<TileBase> tiles = new List<TileBase>();
            public string tag;
        }

        public SoundEvent fallback;
        public List<Surface> surfaces = new List<Surface>();

        public SoundEvent Find(Collider collider, Vector3 point)
        {
            if (collider == null) return fallback;
            if (collider is TerrainCollider && collider.TryGetComponent(out Terrain terrain))
            {
                var layer = DominantLayer(terrain, point);
                if (layer != null)
                    foreach (var s in surfaces) if (s.terrainLayers.Contains(layer)) return s.sound;
            }
            var material = collider.sharedMaterial;
            if (material != null)
                foreach (var s in surfaces) if (s.materials.Contains(material)) return s.sound;
            return ByTag(collider);
        }

        public SoundEvent Find(Collider2D collider, Vector3 point)
        {
            var sound = collider == null ? null : Match(collider, point);
            return sound != null ? sound : fallback;
        }

        /// <summary>Like Find, but null when nothing in the list matches.</summary>
        internal SoundEvent Match(Collider2D collider, Vector3 point)
        {
            if (collider.TryGetComponent(out Tilemap map))
            {
                var tile = map.GetTile(map.WorldToCell(point));
                if (tile != null)
                    foreach (var s in surfaces) if (s.tiles.Contains(tile)) return s.sound;
            }
            var material = collider.sharedMaterial;
            if (material != null)
                foreach (var s in surfaces) if (s.materials2D.Contains(material)) return s.sound;
            return TagMatch(collider);
        }

        SoundEvent ByTag(Component target)
        {
            var sound = TagMatch(target);
            return sound != null ? sound : fallback;
        }

        SoundEvent TagMatch(Component target)
        {
            // Compared as text, because CompareTag logs an error for a tag the project does not define.
            foreach (var s in surfaces)
                if (!string.IsNullOrEmpty(s.tag) && target.tag == s.tag) return s.sound;
            return null;
        }

        static TerrainLayer DominantLayer(Terrain terrain, Vector3 point)
        {
            var data = terrain.terrainData;
            var layers = data.terrainLayers;
            if (layers.Length == 0) return null;
            var local = point - terrain.transform.position;
            int x = Mathf.Clamp((int)(local.x / data.size.x * data.alphamapWidth), 0, data.alphamapWidth - 1);
            int z = Mathf.Clamp((int)(local.z / data.size.z * data.alphamapHeight), 0, data.alphamapHeight - 1);
            var weights = data.GetAlphamaps(x, z, 1, 1);
            int best = 0;
            for (int i = 1; i < layers.Length; i++)
                if (weights[0, 0, i] > weights[0, 0, best]) best = i;
            return layers[best];
        }
    }
}
