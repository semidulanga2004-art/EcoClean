using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace EcoClean.Environment.Enhanced
{
    // Ground that people and dogs may walk on, stored as baked navigation data inside the environment prefab.
    // It has its own agent size: the project default allows a 0.75 m step, which would let walkers climb over benches.
    [DefaultExecutionOrder(-102)]
    public sealed class WalkableGround : MonoBehaviour
    {
        [SerializeField] private NavMeshData data;
        [Tooltip("Baked area, relative to this object.")]
        [SerializeField] private Bounds area = new Bounds(Vector3.zero, new Vector3(50f, 10f, 50f));

        private const int IgnoreRaycast = 2, UI = 5, NotWalkable = 1;
        private NavMeshDataInstance instance;

        public NavMeshData Data { get => data; set => data = value; }
        public Bounds Area { get => area; set => area = value; }

        private void OnEnable()
        {
            if (data != null) instance = NavMesh.AddNavMeshData(data, transform.position, transform.rotation);
        }

        private void OnDisable() => instance.Remove();

        // Everything that is drawn counts as an obstacle, with or without a collider. Walkers themselves do not.
        // ignore: decoration that people simply step over, such as loose grass.
        public static NavMeshData Build(Bounds area, params Transform[] ignore) => Build(area, 0.09f, ignore);

        // voxel: cell size of the survey. Larger is faster for wide levels; keep it under the 0.18 m step.
        public static NavMeshData Build(Bounds area, float voxel, params Transform[] ignore) => Build(area, voxel, 0.42f, null, ignore);

        // radius: room kept to walls. closed: boxes where nobody may walk, such as a road beside its crossings.
        public static NavMeshData Build(Bounds area, float voxel, float radius, Bounds[] closed, params Transform[] ignore)
        {
            NavMeshBuildSettings settings = NavMesh.GetSettingsByIndex(0);
            settings.agentRadius = radius; // the default leaves room for a dog's nose as well
            settings.agentHeight = 1.75f;
            settings.agentClimb = 0.18f;
            settings.agentSlope = 30f;
            settings.minRegionArea = 4f;
            settings.overrideVoxelSize = true;
            settings.voxelSize = voxel;
            var sources = new List<NavMeshBuildSource>();
            var markups = new List<NavMeshBuildMarkup>();
            foreach (Transform t in ignore) markups.Add(new NavMeshBuildMarkup { root = t, ignoreFromBuild = true });
            NavMeshBuilder.CollectSources(area, ~((1 << IgnoreRaycast) | (1 << UI)), NavMeshCollectGeometry.RenderMeshes, 0,
                markups, sources);
            if (closed != null)
                foreach (Bounds b in closed)
                    sources.Add(new NavMeshBuildSource { shape = NavMeshBuildSourceShape.ModifierBox, transform = Matrix4x4.Translate(b.center), size = b.size, area = NotWalkable });
            return NavMeshBuilder.BuildNavMeshData(settings, sources, area, Vector3.zero, Quaternion.identity);
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.6f);
            Gizmos.DrawWireCube(transform.position + area.center, area.size);
        }
#endif
    }
}
