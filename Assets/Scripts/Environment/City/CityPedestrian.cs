using UnityEngine;

namespace EcoClean.Environment
{
    // Background pedestrian that waits at the kerb and uses the zebra crossing only on its walk signal.
    public sealed class CityPedestrian : MonoBehaviour
    {
        [Tooltip("Road being crossed.")]
        [SerializeField] private RoadAxis crossesRoad;
        [Tooltip("Signed position of the crossing along the road, from the junction centre.")]
        [SerializeField] private float crossingDistance = 7.2f;
        [SerializeField] private float kerbOffset = 5.5f;
        [SerializeField] private float startOffset = -5.5f;
        [SerializeField, Min(0.5f)] private float walkSpeed = 2f;
        [SerializeField, Min(0f)] private float laneSpacing = 0.7f;
        [SerializeField] private Transform leftLeg;
        [SerializeField] private Transform rightLeg;

        private TrafficSignalController signals;
        private float across;
        private float waitTimer;
        private int direction;

        private void Awake()
        {
            signals = FindFirstObjectByType<TrafficSignalController>();
            across = startOffset;
            waitTimer = Random.Range(1f, 6f);
        }

        private void Update()
        {
            if (signals == null) return;

            if (direction == 0)
            {
                waitTimer -= Time.deltaTime;
                if (waitTimer <= 0f && signals.CrossingAllowed(crossesRoad)) direction = across > 0f ? -1 : 1;
            }
            else
            {
                across += direction * walkSpeed * Time.deltaTime;
                if (Mathf.Abs(across) >= kerbOffset)
                {
                    across = Mathf.Sign(across) * kerbOffset;
                    direction = 0;
                    waitTimer = Random.Range(2f, 6f);
                }
            }

            SetPose();
        }

        private void SetPose()
        {
            Transform parent = transform.parent;
            // The two people on one crossing start at opposite kerbs; separate lanes keep them from walking through each other.
            float laneShift = startOffset > 0f ? laneSpacing : -laneSpacing;
            Vector3 local = crossesRoad == RoadAxis.X
                ? new Vector3(crossingDistance + laneShift, 0f, across)
                : new Vector3(across, 0f, crossingDistance + laneShift);
            local.y = transform.localPosition.y;
            transform.localPosition = local;

            if (direction != 0)
            {
                Vector3 look = crossesRoad == RoadAxis.X ? new Vector3(0, 0, direction) : new Vector3(direction, 0, 0);
                transform.rotation = Quaternion.LookRotation(parent != null ? parent.TransformDirection(look) : look);
                float swing = Mathf.Sin(Time.time * 8f) * 30f;
                if (leftLeg != null) leftLeg.localRotation = Quaternion.Euler(swing, 0f, 0f);
                if (rightLeg != null) rightLeg.localRotation = Quaternion.Euler(-swing, 0f, 0f);
            }
        }
    }
}
