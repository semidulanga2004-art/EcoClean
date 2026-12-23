using UnityEngine;

namespace EcoClean.Environment
{
    // Drives every CityVehicle along straight lanes through one signalled four-way junction at the origin.
    // Lane distance S is signed along the travel direction: the junction centre is S = 0.
    // Rules: stop at the line on red/yellow, enter the junction only when it is clear, wait for people
    // on the crossing, and never overlap the vehicle ahead. On green the whole queue pulls away together.
    public sealed class CityTraffic : MonoBehaviour
    {
        [System.Serializable]
        public struct Lane
        {
            public RoadAxis axis;
            [Tooltip("+1 travels toward +axis, -1 toward -axis.")]
            public int sign;
            [Tooltip("Sideways position of the lane centre.")]
            public float offset;
            [Tooltip("Where buses stop, as a negative S before the junction.")]
            public float busStopS;
        }

        [SerializeField] private TrafficSignalController signals;
        [SerializeField] private Lane[] lanes =
        {
            new Lane { axis = RoadAxis.X, sign = 1, offset = 2f, busStopS = -24f },
            new Lane { axis = RoadAxis.X, sign = -1, offset = -2f, busStopS = -24f },
            new Lane { axis = RoadAxis.Z, sign = 1, offset = -2f, busStopS = -24f },
            new Lane { axis = RoadAxis.Z, sign = -1, offset = 2f, busStopS = -24f },
        };

        [Header("Junction")]
        [SerializeField, Min(1f)] private float stopLine = 10.2f;
        [SerializeField, Min(1f)] private float junctionHalf = 4.8f;
        [SerializeField] private float roadY = 0.02f;

        [Header("Driving")]
        [SerializeField, Min(1f)] private float cruiseSpeed = 9f;
        [SerializeField, Min(0.5f)] private float acceleration = 3.5f;
        [SerializeField, Min(0.5f)] private float hardBraking = 9f;
        [SerializeField, Min(0.5f)] private float comfortBraking = 4f;
        [SerializeField, Min(0.2f)] private float minGap = 1.4f;
        [SerializeField, Min(0f)] private float busDwellSeconds = 5f;
        [Tooltip("Vehicles leave and re-enter inside the road tunnels at this distance from the junction.")]
        [SerializeField, Min(10f)] private float laneHalfLength = 78f;

        private CityVehicle[] vehicles;
        private CrosswalkZone[] crosswalks;

        private void Awake()
        {
            vehicles = GetComponentsInChildren<CityVehicle>(true);
            crosswalks = FindObjectsByType<CrosswalkZone>(FindObjectsSortMode.None);
            if (signals == null) signals = FindFirstObjectByType<TrafficSignalController>();
            foreach (CityVehicle v in vehicles)
            {
                v.S = v.StartS;
                v.Show(true);
                Place(v);
            }
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            foreach (CityVehicle v in vehicles) if (v.Visible) Step(v, dt);
            foreach (CityVehicle v in vehicles) if (!v.Visible) TryRespawn(v);
        }

        private void Step(CityVehicle v, float dt)
        {
            Lane lane = lanes[v.Lane];
            float half = v.Length * 0.5f;
            float front = v.S + half;
            CityVehicle leader = LeaderOf(v);
            float want = cruiseSpeed;
            bool hold = false;

            if (front <= -stopLine + 0.05f)
            {
                SignalState state = signals.GetState(lane.axis);
                float stopDist = -stopLine - front;
                bool go = state == SignalState.Green ||
                          (state == SignalState.Yellow && stopDist < v.Speed * v.Speed / (2f * hardBraking));
                if (go) go = JunctionClear(v, lane) && !PedestrianOnCrossing(lane) && !ExitBlocked(v, leader);
                if (!go)
                {
                    hold = true;
                    want = Mathf.Min(want, Mathf.Sqrt(2f * comfortBraking * Mathf.Max(0f, stopDist - 0.2f)));
                }
            }

            if (leader != null)
            {
                float gap = leader.S - leader.Length * 0.5f - front;
                // Keeping the leader's speed in the sum lets a whole queue pull away as one.
                want = Mathf.Min(want, Mathf.Sqrt(Mathf.Max(0f, leader.Speed * leader.Speed + 2f * comfortBraking * (gap - minGap))));
            }

            // Buses use the red phase for their stop, so on green nobody has to wait behind one.
            bool green = signals.GetState(lane.axis) == SignalState.Green;
            if (green) v.Dwell = 0f;
            if (v.IsBus && !v.Served && !green)
            {
                if (v.S < lane.busStopS)
                    want = Mathf.Min(want, Mathf.Sqrt(2f * 3f * (lane.busStopS - v.S)) + 0.25f);
                if (Mathf.Abs(v.S - lane.busStopS) < 0.9f && v.Speed < 0.6f)
                {
                    v.Dwell = busDwellSeconds;
                    v.Served = true;
                }
            }

            if (v.Dwell > 0f)
            {
                want = 0f;
                v.Dwell -= dt;
            }

            v.Speed = want > v.Speed ? Mathf.Min(want, v.Speed + acceleration * dt)
                                      : Mathf.Max(want, v.Speed - hardBraking * dt);
            if (v.Speed < 0.03f) v.Speed = 0f;

            v.S += v.Speed * dt;
            if (hold && front <= -stopLine + 0.05f && v.S + half > -stopLine)
            {
                v.S = -stopLine - half;
                v.Speed = 0f;
            }

            if (leader != null)
            {
                float limit = leader.S - leader.Length * 0.5f - half - 1f;
                if (v.S > limit)
                {
                    v.S = limit;
                    v.Speed = Mathf.Min(v.Speed, leader.Speed);
                }
            }

            if (v.S > laneHalfLength) v.Show(false);
            else Place(v);
            v.Animate(cruiseSpeed, dt);
        }

        private CityVehicle LeaderOf(CityVehicle v)
        {
            CityVehicle best = null;
            foreach (CityVehicle o in vehicles)
            {
                if (o == v || o.Lane != v.Lane || !o.Visible || o.S <= v.S) continue;
                if (best == null || o.S < best.S) best = o;
            }
            return best;
        }

        // A long bus can still be on its way over the far crossing when the walk signal comes on. People look before they step out.
        public bool Clearing(RoadAxis road)
        {
            foreach (CityVehicle v in vehicles)
                if (v.Visible && lanes[v.Lane].axis == road && v.S + v.Length * 0.5f > -stopLine + 0.1f && v.S - v.Length * 0.5f < stopLine) return true;
            return false;
        }

        // Cross traffic still inside the junction box blocks entry.
        private bool JunctionClear(CityVehicle v, Lane lane)
        {
            foreach (CityVehicle o in vehicles)
            {
                if (!o.Visible || lanes[o.Lane].axis == lane.axis) continue;
                if (Mathf.Abs(o.S) < junctionHalf + o.Length * 0.5f) return false;
            }
            return true;
        }

        // Only a stopped vehicle already past the line, close behind the junction, blocks the exit.
        // A leader still queued before the line must not hold the vehicles behind it.
        private bool ExitBlocked(CityVehicle v, CityVehicle leader)
        {
            if (leader == null) return false;
            float rear = leader.S - leader.Length * 0.5f;
            return leader.Speed < 1f && rear > -stopLine && rear < junctionHalf + v.Length + 1f;
        }

        private bool PedestrianOnCrossing(Lane lane)
        {
            foreach (CrosswalkZone z in crosswalks)
                if (z.Axis == lane.axis && z.Side == -lane.sign && z.Occupied) return true;
            return false;
        }

        private void TryRespawn(CityVehicle v)
        {
            foreach (CityVehicle o in vehicles)
                if (o != v && o.Lane == v.Lane && o.Visible && o.S < -laneHalfLength + 35f) return;
            v.S = -laneHalfLength - 3f;
            v.Speed = 0f;
            v.Served = false;
            v.Show(true);
            Place(v);
        }

        private void Place(CityVehicle v)
        {
            Lane lane = lanes[v.Lane];
            float along = lane.sign * v.S;
            Vector3 local;
            float yaw;
            if (lane.axis == RoadAxis.X)
            {
                local = new Vector3(along, roadY, lane.offset);
                yaw = lane.sign > 0 ? 0f : 180f;
            }
            else
            {
                local = new Vector3(lane.offset, roadY, along);
                yaw = lane.sign > 0 ? -90f : 90f;
            }

            v.transform.SetPositionAndRotation(transform.TransformPoint(local),
                transform.rotation * Quaternion.Euler(0f, yaw, 0f));
        }
    }
}
