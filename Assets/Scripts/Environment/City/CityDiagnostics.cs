using System.Collections.Generic;
using UnityEngine;

namespace EcoClean.Environment
{
    // Play-mode self test for the City scene (added from Tools/EcoClean/City/Run self-test).
    // Logs lines prefixed with [CityTest]: vehicle overlaps and visible spawns, people standing inside
    // walls, the train cycle, and a ride test that puts the player on the train and checks they come back.
    public sealed class CityDiagnostics : MonoBehaviour
    {
        private readonly Collider[] hits = new Collider[16];
        private readonly HashSet<string> reported = new HashSet<string>();
        private SubwayTrain train;
        private PlayerMovement player;
        private string lastPhase;
        private float nextReport;
        private int rideStage;
        private int doorOpenings;
        private int overlapCount, wallCount;

        private void Start()
        {
            train = FindFirstObjectByType<SubwayTrain>();
            player = FindFirstObjectByType<PlayerMovement>();
            Debug.Log("[CityTest] started");
            CheckSortingProps();
        }

        // The sorting level's bins and waste must stand in the open, not inside walls, rails, trees or the road.
        private void CheckSortingProps()
        {
            Physics.SyncTransforms();
            var props = new List<Component>();
            props.AddRange(FindObjectsByType<SortingBin>(FindObjectsSortMode.None));
            props.AddRange(FindObjectsByType<WasteItem>(FindObjectsSortMode.None));
            int blocked = 0;
            foreach (Component c in props)
            {
                Bounds b = c.GetComponent<Collider>().bounds;
                Vector3 p = c.transform.position;
                if (Mathf.Abs(p.x) < 4.6f || Mathf.Abs(p.z) < 4.6f) Report("road " + c.name, $"{c.name} is on the road at {p}");
                // Skip the bottom 15 cm so the ground it rests on doesn't count.
                Vector3 min = b.min + Vector3.up * .15f, size = b.max - min;
                int n = Physics.OverlapBoxNonAlloc(min + size / 2f, size / 2f, hits, Quaternion.identity, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                {
                    if (hits[i].GetComponentInParent<SortingBin>() || hits[i].GetComponentInParent<WasteItem>() || hits[i].GetComponentInParent<PlayerMovement>()) continue;
                    blocked++;
                    Report("prop " + c.name + hits[i].name, $"{c.name} overlaps {hits[i].name} ({hits[i].transform.parent?.name}) at {p}");
                }
            }
            Debug.Log($"[CityTest] sorting props checked={props.Count} blocked={blocked}");
        }

        private void Update()
        {
            CheckVehicles();
            CheckPeople();
            CheckTrain();
            if (Time.time >= nextReport)
            {
                nextReport = Time.time + 10f;
                int riders = 0, walkers = 0;
                foreach (StationPassenger p in FindObjectsByType<StationPassenger>(FindObjectsSortMode.None))
                    if (p.Walking) walkers++; else riders++;
                Debug.Log($"[CityTest] t={Time.time:F0}s train={train?.PhaseName} doorsOpened={doorOpenings} riders={riders} walking={walkers} overlaps={overlapCount} inWalls={wallCount}");
            }
        }

        private void CheckVehicles()
        {
            CityVehicle[] vs = FindObjectsByType<CityVehicle>(FindObjectsSortMode.None);
            foreach (CityVehicle v in vs)
            {
                if (!v.Visible) continue;
                Vector3 p = v.transform.position;
                // Vehicles must only appear or vanish inside the road tunnels (beyond 60 m).
                if (Mathf.Abs(v.S) > 77f && Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z)) < 60f)
                    Report("spawn-visible " + v.name, $"vehicle {v.name} at the lane end but outside a tunnel at {p}");
                foreach (CityVehicle o in vs)
                {
                    if (o == v || !o.Visible) continue;
                    bool overlap;
                    if (o.Lane == v.Lane)
                        overlap = o.S > v.S && o.S - o.Length / 2f < v.S + v.Length / 2f - 0.1f;
                    else
                        overlap = Vector3.Distance(o.transform.position, p) < 1.8f;
                    if (overlap)
                    {
                        overlapCount++;
                        Report("overlap " + v.name + o.name, $"vehicles overlap: {v.name} (S={v.S:F1}) and {o.name} (S={o.S:F1}) at {p}");
                    }
                }
            }
        }

        private void CheckPeople()
        {
            Physics.SyncTransforms();
            foreach (Component c in Walkers())
            {
                Vector3 p = c.transform.position;
                int n = Physics.OverlapCapsuleNonAlloc(p + Vector3.up * 0.5f, p + Vector3.up * 1.3f, 0.18f, hits,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                {
                    Collider h = hits[i];
                    if (h.attachedRigidbody != null || h.transform.IsChildOf(c.transform)) continue;
                    if (h.name == "Body" && NearShopDoor(p)) continue; // stepping into a shop doorway

                    wallCount++;
                    Report("wall " + c.name + h.name, $"{c.name} inside {h.name} ({h.transform.parent?.name}) at {p}");
                }
            }
        }

        private static bool NearShopDoor(Vector3 p)
        {
            foreach (Transform t in FindObjectsByType<Transform>(FindObjectsSortMode.None))
                if (t.name == "Shop door" && (t.position - p).sqrMagnitude < 0.36f) return true;
            return false;
        }

        private IEnumerable<Component> Walkers()
        {
            foreach (StationPassenger p in FindObjectsByType<StationPassenger>(FindObjectsSortMode.None)) yield return p;
            foreach (CityPedestrian p in FindObjectsByType<CityPedestrian>(FindObjectsSortMode.None)) yield return p;
        }

        private void CheckTrain()
        {
            if (train == null || player == null) return;
            string phase = train.PhaseName;
            if (phase == lastPhase) return;
            Debug.Log($"[CityTest] train {lastPhase} -> {phase} playerOnBoard={train.CarriesPlayer(player.transform.position)}");
            lastPhase = phase;

            if (phase == "Dwelling")
            {
                doorOpenings++;
                if (rideStage == 0 && doorOpenings == 1)
                {
                    // Ride test: step the player aboard into the vestibule beside the first door,
                    // out of the way of passengers getting off.
                    Vector3 bay = train.Doors[0].bay.position;
                    Move(new Vector3(bay.x - 1.0f, bay.y + 0.05f, train.transform.position.z));
                    rideStage = 1;
                    Debug.Log("[CityTest] ride test: player placed in the train");
                }
                else if (rideStage == 2)
                {
                    bool aboard = train.CarriesPlayer(player.transform.position);
                    Debug.Log(aboard ? "[CityTest] RIDE OK: player came back to the station on the same train"
                                     : "[CityTest] RIDE FAILED: player is not in the train at the station");
                    rideStage = 3;
                }
            }
            else if (phase == "Tunnel" && rideStage == 1)
            {
                rideStage = 2;
                Debug.Log($"[CityTest] in tunnel, playerOnBoard={train.CarriesPlayer(player.transform.position)} y={player.transform.position.y:F2}");
            }
        }

        private void Move(Vector3 position)
        {
            CharacterController cc = player.GetComponent<CharacterController>();
            cc.enabled = false;
            player.transform.position = position;
            cc.enabled = true;
        }

        private void Report(string key, string message)
        {
            if (reported.Add(key)) Debug.LogWarning("[CityTest] " + message);
        }
    }
}
