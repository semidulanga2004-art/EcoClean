using System.Collections.Generic;
using UnityEngine;

namespace EcoClean.Environment
{
    // Person on the metro station that follows a list of waypoints (positions in world space).
    // A waypoint can hold the person until the train doors are open; the person is removed at the last one.
    public sealed class StationPassenger : MonoBehaviour
    {
        [SerializeField] private Animator animator;
        [SerializeField, Min(0.5f)] private float walkSpeed = 1.5f;

        private static readonly int SpeedParameter = Animator.StringToHash("Speed");

        private readonly List<Vector3> route = new List<Vector3>();
        private int holdAt = -1;
        private SubwayTrain train;
        private int index;

        public void Begin(IEnumerable<Vector3> waypoints, SubwayTrain doorsSource, int holdForDoorsAtIndex)
        {
            route.AddRange(waypoints);
            train = doorsSource;
            holdAt = holdForDoorsAtIndex;
            if (route.Count > 0) transform.position = route[0];
            index = 1;
        }

        private void Update()
        {
            bool moving = false;
            if (index < route.Count)
            {
                bool held = index == holdAt && (train == null || !train.DoorsAreOpen);
                if (!held)
                {
                    Vector3 target = route[index];
                    Vector3 delta = target - transform.position;
                    Vector3 flat = new Vector3(delta.x, 0f, delta.z);
                    if (flat.sqrMagnitude > 0.0004f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(flat), 8f * Time.deltaTime);
                    transform.position = Vector3.MoveTowards(transform.position, target, walkSpeed * Time.deltaTime);
                    moving = true;
                    if ((transform.position - target).sqrMagnitude < 0.0004f) index++;
                }
            }
            else
            {
                Destroy(gameObject);
                return;
            }

            if (animator != null) animator.SetFloat(SpeedParameter, moving ? 1f : 0f, 0.1f, Time.deltaTime);
        }
    }
}
