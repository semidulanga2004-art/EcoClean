using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace EcoClean.Environment
{
    // Spawns the station crowd: people who get off the train when its doors open and walk up the stairs,
    // and people who come down the stairs and board before the doors close.
    public sealed class StationPassengers : MonoBehaviour
    {
        [SerializeField] private SubwayTrain train;
        [SerializeField] private StationPassenger[] passengerPrefabs;
        [Tooltip("Where people appear and disappear on the street side of the stairs.")]
        [SerializeField] private Transform streetPoint;
        [SerializeField] private Transform stairsTop;
        [SerializeField] private Transform stairsBottom;
        [Tooltip("Platform point at the foot of the stairs.")]
        [SerializeField] private Transform platformPoint;
        [SerializeField, Min(0)] private int alightingPerDoor = 2;
        [SerializeField, Min(0)] private int boardingTotal = 4;
        [SerializeField, Min(0.1f)] private float spacing = 0.9f;
        [SerializeField, Min(0f)] private float platformLine = 2.0f;

        private void OnEnable()
        {
            train.Arriving += SpawnBoarders;
            train.DoorsOpened += SpawnAlighters;
        }

        private void OnDisable()
        {
            train.Arriving -= SpawnBoarders;
            train.DoorsOpened -= SpawnAlighters;
        }

        private StationPassenger Spawn(Vector3 position)
        {
            StationPassenger prefab = passengerPrefabs[Random.Range(0, passengerPrefabs.Length)];
            return Instantiate(prefab, position, Quaternion.identity, transform);
        }

        private void SpawnAlighters()
        {
            StartCoroutine(AlightRoutine());
        }

        private IEnumerator AlightRoutine()
        {
            SubwayTrain.Door[] doors = train.Doors;
            for (int n = 0; n < alightingPerDoor; n++)
            {
                for (int d = 0; d < doors.Length; d++)
                {
                    Vector3 bay = doors[d].bay.position;
                    // Doors face the platform along -Z of the station; step out toward the stairs.
                    Vector3 inside = bay + Vector3.forward * 1.4f;
                    Vector3 stepOut = bay + Vector3.back * 0.6f;
                    Vector3 onPlatform = new Vector3(bay.x + (n % 2 == 0 ? 0.35f : -0.35f), platformPoint.position.y, platformPoint.position.z + platformLine);
                    StationPassenger p = Spawn(inside);
                    p.Begin(new[]
                    {
                        inside, stepOut, onPlatform, platformPoint.position, stairsBottom.position,
                        stairsTop.position, streetPoint.position
                    }, null, -1);
                    yield return new WaitForSeconds(0.35f);
                }

                yield return new WaitForSeconds(0.7f);
            }
        }

        private void SpawnBoarders()
        {
            StartCoroutine(BoardRoutine());
        }

        private IEnumerator BoardRoutine()
        {
            SubwayTrain.Door[] doors = train.Doors;
            for (int n = 0; n < boardingTotal; n++)
            {
                Vector3 bay = doors[n % doors.Length].bay.position;
                Vector3 waitSpot = new Vector3(bay.x + (n % 3 - 1) * spacing * 0.5f, platformPoint.position.y, bay.z + Vector3.back.z * (1.6f + platformLine * 0.1f));
                StationPassenger p = Spawn(streetPoint.position);
                p.Begin(new[]
                {
                    streetPoint.position, stairsTop.position, stairsBottom.position, platformPoint.position,
                    waitSpot,
                    new Vector3(bay.x, bay.y, bay.z),
                    bay + Vector3.forward * 1.5f
                }, train, 5);
                yield return new WaitForSeconds(1.8f);
            }
        }
    }
}
