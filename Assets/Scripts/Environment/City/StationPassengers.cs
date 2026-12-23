using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace EcoClean.Environment
{
    // The station crowd. Passengers ride inside the train (visible through its windows); when the doors open
    // some step out through the doorways, walk up the stairs and go into a shop. Others come out of the
    // shops, wait beside the doors on the platform and get on once the riders are off. Nobody pops into
    // view: people only appear or disappear inside shop doorways.
    public sealed class StationPassengers : MonoBehaviour
    {
        [SerializeField] private SubwayTrain train;
        [SerializeField] private StationPassenger[] passengerPrefabs;
        [Tooltip("Shop doorways where people enter and leave the street.")]
        [SerializeField] private Transform[] shopDoors;
        [Tooltip("Open plaza point between the shops and the stairs.")]
        [SerializeField] private Transform plazaPoint;
        [Tooltip("Street point just in front of the stairs.")]
        [SerializeField] private Transform stairsExit;
        [SerializeField] private Transform stairsTop;
        [SerializeField] private Transform stairsBottom;
        [Tooltip("Platform point at the foot of the stairs.")]
        [SerializeField] private Transform platformPoint;
        [SerializeField, Min(0)] private int initialRiders = 6;
        [SerializeField, Min(0)] private int boardersPerTrain = 4;
        [SerializeField, Range(0f, 1f)] private float alightShare = 0.6f;
        [SerializeField, Min(0f)] private float boardAfterSeconds = 3f;
        [Tooltip("Walkable platform length (world X) between the hall walls.")]
        [SerializeField] private float platformMinX = 8.6f;
        [SerializeField] private float platformMaxX = 25.4f;

        private readonly List<StationPassenger> riders = new List<StationPassenger>();
        private readonly HashSet<int> takenSpots = new HashSet<int>();
        private readonly Dictionary<StationPassenger, int> spotOf = new Dictionary<StationPassenger, int>();
        private readonly Dictionary<StationPassenger, int> boarding = new Dictionary<StationPassenger, int>();

        private void Start()
        {
            for (int i = 0; i < initialRiders; i++)
            {
                int spot = FreeSpot();
                if (spot < 0) break;
                StationPassenger p = Spawn(train.RiderSpots[spot].position);
                Seat(p, spot);
            }
        }

        private void OnEnable()
        {
            train.DoorsOpened += Alight;
            train.DoorsClosing += FinishBoarding;
            train.Departed += SendBoarders;
        }

        private void OnDisable()
        {
            train.DoorsOpened -= Alight;
            train.DoorsClosing -= FinishBoarding;
            train.Departed -= SendBoarders;
        }

        private StationPassenger Spawn(Vector3 position)
        {
            StationPassenger prefab = passengerPrefabs[Random.Range(0, passengerPrefabs.Length)];
            return Instantiate(prefab, position, Quaternion.identity, transform);
        }

        private int FreeSpot()
        {
            List<int> free = new List<int>();
            for (int i = 0; i < train.RiderSpots.Length; i++) if (!takenSpots.Contains(i)) free.Add(i);
            return free.Count == 0 ? -1 : free[Random.Range(0, free.Count)];
        }

        private void Seat(StationPassenger p, int spot)
        {
            takenSpots.Add(spot);
            spotOf[p] = spot;
            riders.Add(p);
            Transform s = train.RiderSpots[spot];
            p.transform.SetParent(s, true);
            p.transform.position = s.position;
            p.Idle(s.forward);
        }

        private int NearestDoor(Vector3 position)
        {
            int best = 0;
            for (int d = 1; d < train.Doors.Length; d++)
                if (Mathf.Abs(train.Doors[d].bay.position.x - position.x) < Mathf.Abs(train.Doors[best].bay.position.x - position.x)) best = d;
            return best;
        }

        private Vector3 RandomShopDoor() => shopDoors[Random.Range(0, shopDoors.Length)].position;

        // People going down keep to one side of the handrail, people coming up to the other, so they never meet head-on.
        private const float Side = 1f, IntoDoor = 0.6f;
        private const int Down = -1, Up = 1;

        private static Vector3 Beside(Transform point, int way) => point.position + Vector3.right * (way * Side);

        // From inside the shop doorway out to the plaza, keeping clear of the shop fronts.
        private List<Vector3> DoorToStairs(Vector3 door, int way)
        {
            float lane = door.z - 0.45f - (way == Up ? 0.45f : 0f);
            Vector3 aside = Vector3.forward * (way * -0.33f - 0.13f); // between the posts of the metro sign and the kerb
            Vector3 plaza = plazaPoint.position + aside, exit = Beside(stairsExit, way) + aside;
            return new List<Vector3>
            {
                door + Vector3.forward * IntoDoor, door, new Vector3(door.x, door.y, lane), new Vector3(plazaPoint.position.x + 1.2f, door.y, lane),
                plaza, exit, Beside(stairsTop, way)
            };
        }

        // Route from the platform up to the street and into a shop.
        private List<Vector3> ToShop(Vector3 from, float laneX)
        {
            List<Vector3> route = new List<Vector3>
            {
                from, new Vector3(laneX + Side, platformPoint.position.y, platformPoint.position.z), Beside(stairsBottom, Up)
            };
            List<Vector3> street = DoorToStairs(RandomShopDoor(), Up);
            street.Reverse();
            route.AddRange(street);
            return route;
        }

        private void Alight()
        {
            StartCoroutine(AlightRoutine());
        }

        private IEnumerator AlightRoutine()
        {
            List<StationPassenger> leaving = new List<StationPassenger>();
            foreach (StationPassenger p in riders) if (Random.value < alightShare) leaving.Add(p);
            foreach (StationPassenger p in leaving)
            {
                riders.Remove(p);
                takenSpots.Remove(spotOf[p]);
                spotOf.Remove(p);
                p.transform.SetParent(transform, true);
                Vector3 bay = train.Doors[NearestDoor(p.transform.position)].bay.position;
                Vector3 inside = new Vector3(bay.x, bay.y, p.transform.position.z);
                Vector3 outside = bay + Vector3.back * 0.9f;
                List<Vector3> route = new List<Vector3> { p.transform.position, inside, bay, outside };
                route.AddRange(ToShop(new Vector3(bay.x, platformPoint.position.y, outside.z - 1.1f), platformPoint.position.x + Random.Range(-.4f, .4f)));
                p.Begin(route, -1, null, null);
                yield return new WaitForSeconds(0.6f);
            }
        }

        // After a train leaves, a few people head down from the shops to wait for the next one.
        private void SendBoarders()
        {
            StartCoroutine(BoardRoutine());
        }

        private IEnumerator BoardRoutine()
        {
            for (int n = 0; n < boardersPerTrain; n++)
            {
                yield return new WaitForSeconds(Random.Range(1f, 3f));
                int d = Random.Range(0, train.Doors.Length);
                Vector3 bay = train.BayAtStop(d);
                float side = n % 2 == 0 ? -1f : 1f;
                // Wait beside the doorway, on whichever side still lies on the platform.
                float wx = bay.x + side * 1.1f;
                if (wx < platformMinX || wx > platformMaxX) wx = bay.x - side * 1.1f;
                Vector3 waitSpot = new Vector3(Mathf.Clamp(wx, platformMinX, platformMaxX), platformPoint.position.y, bay.z - 0.9f);
                Vector3 door = RandomShopDoor();
                StationPassenger p = Spawn(door + Vector3.forward * IntoDoor);
                List<Vector3> route = DoorToStairs(door, Down);
                route.AddRange(new[]
                {
                    Beside(stairsBottom, Down), Beside(platformPoint, Down), waitSpot,
                    new Vector3(bay.x, platformPoint.position.y, bay.z - 0.5f)
                });
                int holdIndex = route.Count - 1;
                p.Begin(route, holdIndex, () => train.DoorsAreOpen && train.DoorsOpenSeconds > boardAfterSeconds, Board);
            }
        }

        // Free standing place in the same carriage as the doorway, so nobody walks through an end wall.
        private int FreeSpotNear(Vector3 bay)
        {
            int best = -1;
            for (int i = 0; i < train.RiderSpots.Length; i++)
            {
                if (takenSpots.Contains(i)) continue;
                float d = Mathf.Abs(train.RiderSpots[i].position.x - bay.x);
                if (d < 2.4f && (best < 0 || d < Mathf.Abs(train.RiderSpots[best].position.x - bay.x))) best = i;
            }
            return best;
        }

        private void Board(StationPassenger p)
        {
            int spot = FreeSpotNear(train.Doors[NearestDoor(p.transform.position)].bay.position);
            if (!train.DoorsAreOpen || spot < 0)
            {
                // Missed the train or it is full: go back up and into a shop.
                p.Begin(ToShop(p.transform.position, platformPoint.position.x), -1, null, null);
                return;
            }

            Vector3 bay = train.Doors[NearestDoor(p.transform.position)].bay.position;
            Transform s = train.RiderSpots[spot];
            takenSpots.Add(spot);
            boarding[p] = spot;
            p.Begin(new List<Vector3> { p.transform.position, bay, new Vector3(bay.x, s.position.y, s.position.z), s.position }, -1, null,
                q =>
                {
                    boarding.Remove(q);
                    takenSpots.Remove(spot);
                    Seat(q, spot);
                });
        }

        // Anyone still stepping aboard when the doors close is already inside: put them on their spot
        // so the departing carriage never moves through them.
        private void FinishBoarding()
        {
            foreach (KeyValuePair<StationPassenger, int> b in new List<KeyValuePair<StationPassenger, int>>(boarding))
            {
                if (b.Key == null) continue;
                takenSpots.Remove(b.Value);
                Seat(b.Key, b.Value);
            }
            boarding.Clear();
        }
    }
}
