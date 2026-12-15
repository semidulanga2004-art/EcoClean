using UnityEngine;

namespace EcoClean.Environment
{
    // Zebra crossing volume. Reports whether the player or a pedestrian is on the road part of it,
    // so vehicles waiting at the stop line let them finish crossing.
    [RequireComponent(typeof(BoxCollider))]
    public sealed class CrosswalkZone : MonoBehaviour
    {
        [Tooltip("Vehicles on this road cross it.")]
        [SerializeField] private RoadAxis axis;
        [Tooltip("+1 or -1: which side of the junction centre the crossing sits on.")]
        [SerializeField] private int side = 1;

        private readonly Collider[] hits = new Collider[16];
        private BoxCollider volume;

        public RoadAxis Axis => axis;
        public int Side => side;
        public bool Occupied { get; private set; }

        private void Awake()
        {
            volume = GetComponent<BoxCollider>();
            volume.isTrigger = true;
        }

        private void Update()
        {
            Bounds b = volume.bounds;
            int n = Physics.OverlapBoxNonAlloc(b.center, b.extents, hits, Quaternion.identity,
                Physics.AllLayers, QueryTriggerInteraction.Ignore);
            Occupied = false;
            for (int i = 0; i < n && !Occupied; i++)
            {
                Occupied = hits[i].GetComponentInParent<PlayerMovement>() != null ||
                           hits[i].GetComponentInParent<CityPedestrian>() != null;
            }
        }
    }
}
