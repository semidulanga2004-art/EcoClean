using System;
using System.Collections.Generic;
using UnityEngine;

namespace EcoClean.Environment
{
    // Person on the metro station that follows a list of waypoints (positions in world space).
    // One waypoint can hold the person until a condition is met (for example: doors open).
    // At the end the person either hands control back (to ride the train) or is removed at a doorway.
    public sealed class StationPassenger : MonoBehaviour
    {
        [SerializeField] private Animator animator;
        [SerializeField, Min(0.5f)] private float walkSpeed = 1.5f;
        [Tooltip("Ground speed the walk clip was made for. 0 for the older people, whose animator blends by itself.")]
        [SerializeField, Min(0f)] private float walkClipSpeed;

        private static readonly int SpeedParameter = Animator.StringToHash("Speed");

        private readonly List<Vector3> route = new List<Vector3>();
        private int holdAt = -1;
        private Func<bool> mayPass;
        private Action<StationPassenger> finished;
        private int index;
        private bool walking;
        private Enhanced.Gait gait;

        private void Awake()
        {
            if (walkClipSpeed <= 0f) return;
            gait = new Enhanced.Gait { walkSpeed = walkClipSpeed };
            gait.Bind(animator);
        }

        // Pedestrians on the street walk around people who are on their way to the train.
        private void OnEnable() => Enhanced.PersonalSpace.Enter(this, 0.26f);
        private void OnDisable() => Enhanced.PersonalSpace.Leave(this);

        public bool Walking => walking;

        public void Begin(IEnumerable<Vector3> waypoints, int holdIndex, Func<bool> holdUntil, Action<StationPassenger> onFinished)
        {
            route.Clear();
            route.AddRange(waypoints);
            holdAt = holdIndex;
            mayPass = holdUntil;
            finished = onFinished;
            index = 0;
            walking = route.Count > 0;
        }

        // Stand still facing a direction (used while riding the train).
        public void Idle(Vector3 facing)
        {
            walking = false;
            route.Clear();
            Vector3 flat = new Vector3(facing.x, 0f, facing.z);
            if (flat.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(flat);
        }

        private void Update()
        {
            bool moving = false;
            if (walking)
            {
                bool held = index == holdAt && mayPass != null && !mayPass();
                if (!held)
                {
                    Vector3 target = route[index];
                    Vector3 delta = target - transform.position;
                    Vector3 flat = new Vector3(delta.x, 0f, delta.z);
                    if (flat.sqrMagnitude > 0.0004f)
                        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(flat), 10f * Time.deltaTime);
                    transform.position = Vector3.MoveTowards(transform.position, target, walkSpeed * Time.deltaTime);
                    moving = true;
                    if ((transform.position - target).sqrMagnitude < 0.0004f && ++index >= route.Count)
                    {
                        walking = false;
                        if (finished != null) finished(this);
                        else Destroy(gameObject);
                    }
                }
            }

            if (gait != null) gait.Tick(moving ? walkSpeed : 0f);
            else if (animator != null) animator.SetFloat(SpeedParameter, moving ? 1f : 0f, 0.1f, Time.deltaTime);
        }
    }
}
