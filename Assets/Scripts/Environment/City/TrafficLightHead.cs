using UnityEngine;

namespace EcoClean.Environment
{
    // Lamp references of one traffic light pole. The TrafficSignalController finds these automatically.
    public sealed class TrafficLightHead : MonoBehaviour
    {
        [Tooltip("Road whose vehicles look at this light.")]
        [SerializeField] private RoadAxis axis;
        [Tooltip("Road a pedestrian crosses when using this pole's walk signal.")]
        [SerializeField] private RoadAxis crossesRoad;
        [SerializeField] private Renderer red;
        [SerializeField] private Renderer yellow;
        [SerializeField] private Renderer green;
        [SerializeField] private Renderer pedStop;
        [SerializeField] private Renderer pedWalk;

        public RoadAxis Axis => axis;
        public RoadAxis CrossesRoad => crossesRoad;
        public Renderer Red => red;
        public Renderer Yellow => yellow;
        public Renderer Green => green;
        public Renderer PedStop => pedStop;
        public Renderer PedWalk => pedWalk;
    }
}
