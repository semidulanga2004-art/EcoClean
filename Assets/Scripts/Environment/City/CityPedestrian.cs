using System.Collections.Generic;
using EcoClean.Environment.Enhanced;
using UnityEngine;
using UnityEngine.AI;

namespace EcoClean.Environment
{
    // Somebody walking through the city: comes out of one shop, follows the pavement, waits for the walk signal, crosses
    // and goes on to a shop in another block. Journeys always lead forward, so nobody crosses a road only to come back.
    // People appear and disappear inside shop doorways. Vehicles see them through CrosswalkZone, which looks for this component.
    public sealed class CityPedestrian : MonoBehaviour
    {
        [SerializeField] private CityWalks walks;
        [SerializeField, Min(0.3f)] private float speed = 1.05f;
        [Tooltip("How much faster than their normal walk people cross a road.")]
        [SerializeField, Min(1f)] private float crossingHurry = 1.4f;
        [SerializeField] private Gait gait = new Gait();
        [Tooltip("What this person likes to do while waiting at the kerb.")]
        [SerializeField] private string waiting = "Idle";
        [Tooltip("Chance to stop at a shop window on the way.")]
        [SerializeField, Range(0f, 1f)] private float windowShopping = 0.45f;
        [SerializeField] private Vector2 timeInShop = new Vector2(3f, 14f);

        private enum Kind { Walk, Wait, Cross, Window, Enter }

        private struct Step
        {
            public Kind Kind;
            public Vector3 Point, Look;
            public RoadAxis Road;
        }

        private static readonly int Browse = Animator.StringToHash("Browse"), Idle = Animator.StringToHash("Idle"), Walk = Animator.StringToHash("Walk"), Rate = Animator.StringToHash("Rate");
        private const float Doorstep = 1.0f;  // seconds to step through a doorway

        private readonly List<Step> route = new List<Step>();
        private NavMeshAgent agent;
        private Animator animator;
        private TrafficSignalController signals;
        private CityTraffic traffic;
        private Footwork feet;
        private int step, door = -1, waitState;
        private float until;
        private bool indoors, standing;
        private Vector3 from;

        // For tests: what this person is doing right now.
        public string Doing => indoors ? "Indoors" : step < route.Count ? route[step].Kind.ToString() : "Done";
        public bool OnRoad => !indoors && step < route.Count && route[step].Kind == Kind.Cross;

        private void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            animator = GetComponent<Animator>();
            signals = FindFirstObjectByType<TrafficSignalController>();
            traffic = FindFirstObjectByType<CityTraffic>();
            waitState = Animator.StringToHash(waiting);
            feet = new Footwork(agent, animator, gait, speed);
        }

        private void OnEnable() => PersonalSpace.Enter(agent, Footwork.Radius);
        private void OnDisable() => PersonalSpace.Leave(agent);

        private void Start()
        {
            // The level opens with people spread over their routes instead of all leaving a shop at once.
            int from = door = walks.RandomDoor(-1);
            Plan(walks.RandomDoor(door));
            agent.Warp(OnTheWay(walks.Outside(from), route[0].Point, Random.Range(0.1f, 0.8f)));
            Begin();
        }

        // A point part of the way along the walkable path. The straight line can lead through a building.
        private static Vector3 OnTheWay(Vector3 a, Vector3 b, float share)
        {
            var path = new NavMeshPath();
            if (!NavMesh.CalculatePath(a, b, NavMesh.AllAreas, path) || path.corners.Length < 2) return a;
            Vector3[] c = path.corners;
            float left = 0f;
            for (int i = 1; i < c.Length; i++) left += Vector3.Distance(c[i - 1], c[i]);
            left *= share;
            for (int i = 1; i < c.Length; i++)
            {
                float part = Vector3.Distance(c[i - 1], c[i]);
                if (left <= part) return Vector3.MoveTowards(c[i - 1], c[i], left);
                left -= part;
            }
            return b;
        }

        // Corner by corner: along the pavement of the own block to the crossing, over it, and again until the block is right.
        private void Plan(int target)
        {
            route.Clear();
            step = 0;
            Vector2Int here = CityWalks.Block(walks.Outside(door)), there = CityWalks.Block(walks.Outside(target));
            bool acrossFirst = Random.value < 0.5f;
            if (Random.value < windowShopping) AddWindow(here, door, target);
            for (int turn = 0; turn < 2; turn++)
            {
                bool changeX = (turn == 0) == acrossFirst;
                if (changeX && here.x != there.x) { AddCrossing(RoadAxis.Z, here); here.x = there.x; }
                else if (!changeX && here.y != there.y) { AddCrossing(RoadAxis.X, here); here.y = there.y; }
            }
            if (Random.value < windowShopping) AddWindow(there, target, door);
            route.Add(new Step { Kind = Kind.Walk, Point = walks.Outside(target) });
            route.Add(new Step { Kind = Kind.Enter, Point = walks.Inside(target) });
            door = target;
        }

        // Road Z is crossed in x direction beside the junction, road X in z direction.
        private void AddCrossing(RoadAxis road, Vector2Int block)
        {
            float beside = 7.2f + Random.Range(-1.25f, 1.25f);
            Vector3 a = road == RoadAxis.Z ? new Vector3(block.x * walks.Kerb, 0f, block.y * beside) : new Vector3(block.x * beside, 0f, block.y * walks.Kerb);
            Vector3 b = road == RoadAxis.Z ? new Vector3(-a.x, 0f, a.z) : new Vector3(a.x, 0f, -a.z);
            a.y = b.y = walks.Height;
            route.Add(new Step { Kind = Kind.Walk, Point = a });
            route.Add(new Step { Kind = Kind.Wait, Point = a, Look = b - a, Road = road });
            route.Add(new Step { Kind = Kind.Cross, Point = b, Road = road });
        }

        private void AddWindow(Vector2Int block, int not, int nor)
        {
            if (!walks.Window(block, not, nor, out Vector3 at, out Vector3 look)) return;
            route.Add(new Step { Kind = Kind.Walk, Point = at });
            route.Add(new Step { Kind = Kind.Window, Point = at, Look = look });
        }

        private void Update()
        {
            float dt = Time.deltaTime, now = Time.time;
            if (indoors)
            {
                if (now < until) return;
                LeaveShop();
                return;
            }
            if (!agent.enabled) { ThroughDoor(now); return; }

            Step s = route[step];
            switch (s.Kind)
            {
                case Kind.Walk:
                case Kind.Cross:
                    feet.GoTo(s.Point);
                    feet.Tick(dt, false);
                    if (s.Kind == Kind.Cross) agent.speed *= crossingHurry;
                    if (feet.Arrived(s.Kind == Kind.Cross ? 0.5f : 0.4f)) Next();
                    break;

                case Kind.Wait:
                    Stand(s.Look, dt, waitState);
                    if (now > until && (signals == null || signals.CrossingAllowed(s.Road)) && (traffic == null || !traffic.Clearing(s.Road))) Next();
                    break;

                case Kind.Window:
                    Stand(s.Look, dt, Browse);
                    if (now > until) Next();
                    break;

                case Kind.Enter:
                    from = transform.position;
                    agent.enabled = false;
                    until = now + Doorstep;
                    animator.CrossFadeInFixedTime(Walk, 0.15f);
                    animator.SetFloat(Rate, 1f);
                    break;
            }
        }

        private void Next()
        {
            step++;
            Begin();
        }

        private void Begin()
        {
            Step s = route[step];
            if (standing && s.Kind != Kind.Wait && s.Kind != Kind.Window)
            {
                standing = false;
                gait.Bind(animator, false);
                animator.CrossFadeInFixedTime(Idle, 0.2f);
            }
            if (s.Kind == Kind.Window) until = Time.time + Random.Range(5f, 10f);
            else if (s.Kind == Kind.Wait) until = Time.time + Random.Range(0.3f, 1.2f); // people do not start as one
        }

        private void Stand(Vector3 look, float dt, int pose)
        {
            agent.isStopped = true;
            Footwork.Face(transform, look, 200f * dt);
            PersonalSpace.Keep(agent, Footwork.Radius, dt);
            if (standing) return;
            standing = true;
            animator.SetFloat(Rate, 1f);
            animator.CrossFadeInFixedTime(pose, 0.35f);
        }

        // Going in: straight through the doorway, then out of sight.
        private void ThroughDoor(float now)
        {
            bool goingIn = step < route.Count && route[step].Kind == Kind.Enter;
            float t = Mathf.Clamp01(1f - (until - now) / Doorstep);
            Vector3 a = goingIn ? from : walks.Inside(door), b = goingIn ? walks.Inside(door) : walks.Outside(door);
            transform.position = Vector3.Lerp(a, b, t);
            Footwork.Face(transform, b - a, 420f * Time.deltaTime);
            if (t < 1f) return;
            if (goingIn)
            {
                indoors = true;
                OutOfSight.Show(gameObject, false);
                until = now + Random.Range(timeInShop.x, timeInShop.y);
                return;
            }
            agent.enabled = true;
            agent.Warp(transform.position);
            gait.Bind(animator, false);
            Plan(walks.RandomDoor(door));
            Begin();
        }

        private void LeaveShop()
        {
            int next = walks.RandomDoor(door);       // the back rooms of the shops are all one place
            if (!PersonalSpace.Free(walks.Outside(next), 1.5f)) { until = Time.time + 1f; return; } // look before stepping out
            indoors = false;
            door = next;
            route.Clear();
            step = 0;
            transform.position = walks.Inside(door);
            transform.rotation = Quaternion.LookRotation(walks.Outside(door) - walks.Inside(door));
            OutOfSight.Show(gameObject, true);
            animator.Play(Walk, 0, Random.value);
            animator.SetFloat(Rate, 1f);
            until = Time.time + Doorstep;
        }
    }
}
