using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace EcoClean.Environment.Enhanced
{
    // Life at a shop counter. Customers walk in from far away, queue, order, wait while the shopkeeper prepares the food,
    // take it, carry it to a seat, eat, and walk away again; then somebody else turns up.
    // Nobody appears or disappears in view of the player.
    public sealed class ShopCrowd : MonoBehaviour
    {
        [Header("Shop")]
        [SerializeField] private Animator keeper;
        [Tooltip("What the keeper does while preparing an order.")]
        [SerializeField] private string cooking = "Prepare";
        [Tooltip("First point is at the counter, facing it; the others are the queue behind it.")]
        [SerializeField] private Transform[] queue;
        [SerializeField] private GameObject food;
        [Tooltip("The food is a drink: sip it instead of eating.")]
        [SerializeField] private bool drink;

        [Header("Guests")]
        [SerializeField] private NavMeshAgent[] customers;
        [Tooltip("Where a guest's body goes when seated. The child object is where they stand before sitting down.")]
        [SerializeField] private Transform[] seats;
        [Tooltip("Places far from the shop where guests come from and go to.")]
        [SerializeField] private Transform[] gates;
        [SerializeField] private float walkClipSpeed = 0.85f;
        [SerializeField] private float speed = 1f;
        [SerializeField] private Vector2 mealLength = new Vector2(16f, 30f);
        [SerializeField] private Vector2 absence = new Vector2(4f, 18f);
        [SerializeField] private float farEnough = 42f;

        private enum Step { Away, Queue, Order, Wait, Take, ToSeat, SitDown, Eat, StandUp, Leave }

        private static readonly int Idle = Animator.StringToHash("Idle"), TalkA = Animator.StringToHash("TalkA"), TalkB = Animator.StringToHash("TalkB"), Listen = Animator.StringToHash("Listen"),
            Give = Animator.StringToHash("Give"), Wave = Animator.StringToHash("Wave"), SitIdle = Animator.StringToHash("SitIdle"), SitEat = Animator.StringToHash("SitEat"), SitCup = Animator.StringToHash("SitCup"), SitSip = Animator.StringToHash("SitSip"), Prepare = Animator.StringToHash("Prepare");

        private sealed class Guest
        {
            public Transform Body;
            public Animator Animator;
            public NavMeshAgent Agent;
            public Footwork Feet;
            public Step Step;
            public float Until, Arms, NextBite;
            public int Seat = -1, Gate;
            public Transform Food;
            public Vector3 FromPosition;
            public Quaternion FromRotation;
        }

        private readonly List<Guest> guests = new List<Guest>();
        private readonly List<Guest> line = new List<Guest>();
        private bool[] taken;
        private int cook, keeperState;
        private float keeperUntil;
        private Transform tray; // food on its way over the counter

        private void Start()
        {
            cook = Animator.StringToHash(cooking);
            taken = new bool[seats.Length];
            foreach (NavMeshAgent agent in customers)
            {
                var animator = agent.GetComponent<Animator>();
                var g = new Guest { Body = agent.transform, Animator = animator, Agent = agent, Feet = new Footwork(agent, animator, new Gait { walkSpeed = walkClipSpeed * agent.height / 1.62f }, speed) };
                g.Food = Instantiate(food, animator.GetBoneTransform(HumanBodyBones.RightHand)).transform;
                Hold(g.Food, animator);
                g.Food.gameObject.SetActive(false);
                guests.Add(g);
            }
            // The level opens with the shop already busy: one guest at the counter, one eating, the others on their way.
            for (int i = 0; i < guests.Count; i++)
            {
                Guest g = guests[i];
                if (i == 0) { g.Agent.Warp(queue[0].position); g.Body.rotation = queue[0].rotation; Join(g); }
                else if (i == 1 && seats.Length > 0) { g.Seat = 0; taken[0] = true; g.Food.gameObject.SetActive(true); Seated(g); }
                else Disappear(g, Random.Range(0, gates.Length), Random.Range(1f, 6f) + i * 6f);
            }
            KeeperPlay(Prepare);
        }

        private void OnEnable() { foreach (NavMeshAgent a in customers) PersonalSpace.Enter(a, Footwork.Radius); }
        private void OnDisable() { foreach (NavMeshAgent a in customers) PersonalSpace.Leave(a); }

        // Upright in the closed right hand, whatever the size of the person.
        private static void Hold(Transform item, Animator person)
        {
            Transform hand = person.GetBoneTransform(HumanBodyBones.RightHand), finger = person.GetBoneTransform(HumanBodyBones.RightMiddleProximal), thumb = person.GetBoneTransform(HumanBodyBones.RightThumbProximal);
            Vector3 along = (finger.position - hand.position).normalized, up = Vector3.ProjectOnPlane(thumb.position - hand.position, along).normalized;
            Vector3 palm = Vector3.Cross(up, along);
            item.position = Vector3.Lerp(hand.position, finger.position, 0.9f) + palm * 0.045f;
            item.rotation = Quaternion.LookRotation(along, up);
            Vector3 s = hand.lossyScale;
            item.localScale = new Vector3(1f / s.x, 1f / s.y, 1f / s.z);
        }

        private void Update()
        {
            float dt = Time.deltaTime, now = Time.time;
            foreach (Guest g in guests) Tick(g, now, dt);
            if (keeperUntil > 0f && now > keeperUntil) { keeperUntil = 0f; KeeperPlay(Prepare); }
        }

        private void Tick(Guest g, float now, float dt)
        {
            int place = line.IndexOf(g);
            switch (g.Step)
            {
                case Step.Away:
                    if (now < g.Until || line.Count >= queue.Length || !OutOfSight.At(gates[g.Gate].position, farEnough)) return;
                    g.Agent.enabled = true;
                    g.Agent.Warp(gates[g.Gate].position + Random.insideUnitSphere * 0.4f);
                    OutOfSight.Show(g.Body.gameObject, true);
                    Join(g);
                    break;

                case Step.Queue:
                    g.Feet.GoTo(queue[place].position);
                    g.Feet.Tick(dt, false);
                    if (!g.Feet.Arrived(place == 0 ? 0.35f : 0.5f)) break;
                    Footwork.Face(g.Body, queue[place].forward, 200f * dt);
                    if (place != 0 || g.Feet.Speed > 0.25f || Vector3.Angle(g.Body.forward, queue[0].forward) > 25f) break;
                    Next(g, Step.Order, 3.4f);
                    g.Animator.CrossFadeInFixedTime(Random.value < 0.5f ? TalkA : TalkB, 0.3f);
                    KeeperPlay(Random.value < 0.4f ? Wave : Listen);
                    keeperUntil = 0f;
                    break;

                case Step.Order:
                    Stand(g, queue[0], dt);
                    if (now < g.Until) break;
                    Next(g, Step.Wait, Random.Range(6f, 10f));
                    g.Animator.CrossFadeInFixedTime(Listen, 0.4f);
                    KeeperPlay(cook);
                    break;

                case Step.Wait:
                    Stand(g, queue[0], dt);
                    if (now < g.Until || (g.Seat < 0 && !FindSeat(g))) break;
                    Next(g, Step.Take, 1.8f);
                    KeeperPlay(Give);
                    g.Animator.CrossFadeInFixedTime(Give, 0.25f, 0, 0f);
                    tray = Instantiate(food, keeper.GetBoneTransform(HumanBodyBones.RightHand)).transform;
                    Hold(tray, keeper);
                    break;

                case Step.Take:
                    Stand(g, queue[0], dt);
                    if (tray != null)
                    {
                        // Handed over the counter: from one hand into the other.
                        float over = Mathf.Clamp01((now - (g.Until - 1.0f)) / 0.35f);
                        if (over > 0f && tray.parent != null) { tray.SetParent(null, true); g.FromPosition = tray.position; }
                        if (over > 0f) tray.position = Vector3.Lerp(g.FromPosition, g.Food.position, over) + Vector3.up * (0.05f * Mathf.Sin(over * Mathf.PI));
                        if (over >= 1f)
                        {
                            Destroy(tray.gameObject);
                            tray = null;
                            g.Food.gameObject.SetActive(true);
                        }
                    }
                    if (now < g.Until) break;
                    line.Remove(g);
                    keeperUntil = now + 0.6f;
                    Next(g, Step.ToSeat, now + 60f);
                    g.Animator.CrossFadeInFixedTime(Idle, 0.25f);
                    break;

                case Step.ToSeat:
                    Transform seat = seats[g.Seat];
                    g.Feet.GoTo(seat.GetChild(0).position);
                    g.Feet.Tick(dt, false);
                    if (!g.Feet.Arrived(0.3f)) break;
                    g.Agent.enabled = false;
                    g.FromPosition = g.Body.position;
                    g.FromRotation = g.Body.rotation;
                    Next(g, Step.SitDown, 0.9f);
                    g.Animator.CrossFadeInFixedTime(drink ? SitCup : SitIdle, 0.8f);
                    break;

                case Step.SitDown:
                    Glide(g, 1f - (g.Until - now) / 0.9f, seats[g.Seat].position, seats[g.Seat].rotation);
                    if (now >= g.Until) Seated(g);
                    break;

                case Step.Eat:
                    if (drink && now > g.NextBite)
                    {
                        g.Animator.CrossFadeInFixedTime(SitSip, 0.25f, 0, 0f);
                        g.NextBite = now + Random.Range(6f, 10f);
                        g.FromPosition.x = now + 3.1f; // time to lower the drink again
                    }
                    else if (drink && g.FromPosition.x > 0f && now > g.FromPosition.x) { g.FromPosition.x = 0f; g.Animator.CrossFadeInFixedTime(SitCup, 0.3f); }
                    if (now < g.Until) break;
                    g.Food.gameObject.SetActive(false);
                    g.FromPosition = g.Body.position;
                    g.FromRotation = g.Body.rotation;
                    Next(g, Step.StandUp, 0.9f);
                    g.Animator.CrossFadeInFixedTime(Idle, 0.8f);
                    break;

                case Step.StandUp:
                    Transform up = seats[g.Seat].GetChild(0);
                    Glide(g, 1f - (g.Until - now) / 0.9f, up.position, g.FromRotation);
                    if (now < g.Until) break;
                    taken[g.Seat] = false;
                    g.Seat = -1;
                    g.Agent.enabled = true;
                    g.Agent.Warp(g.Body.position);
                    g.Gate = Random.Range(0, gates.Length);
                    Next(g, Step.Leave, 0f);
                    break;

                case Step.Leave:
                    g.Feet.GoTo(gates[g.Gate].position);
                    g.Feet.Tick(dt, false);
                    if (!g.Feet.Arrived(1f)) break;
                    // Still in view: stroll on to the next gate instead of vanishing.
                    if (OutOfSight.At(g.Body.position, farEnough)) Disappear(g, Random.Range(0, gates.Length), Random.Range(absence.x, absence.y));
                    else g.Gate = (g.Gate + 1) % gates.Length;
                    break;
            }
            // The food stays level in front of the chest while walking.
            bool carrying = g.Step == Step.ToSeat;
            g.Arms = Mathf.MoveTowards(g.Arms, carrying ? 1f : 0f, dt * 4f);
            g.Animator.SetLayerWeight(1, g.Arms);
        }

        private static void Next(Guest g, Step step, float seconds)
        {
            g.Step = step;
            g.Until = Time.time + seconds;
        }

        private void Join(Guest g)
        {
            line.Add(g);
            Next(g, Step.Queue, 0f);
        }

        private void Disappear(Guest g, int gate, float seconds)
        {
            OutOfSight.Show(g.Body.gameObject, false);
            g.Agent.enabled = false;
            g.Body.position = gates[gate].position;
            g.Gate = gate;
            Next(g, Step.Away, seconds);
        }

        private void Seated(Guest g)
        {
            g.Agent.enabled = false;
            g.Body.SetPositionAndRotation(seats[g.Seat].position, seats[g.Seat].rotation);
            Next(g, Step.Eat, Random.Range(mealLength.x, mealLength.y));
            g.NextBite = Time.time + Random.Range(2f, 4f);
            g.FromPosition.x = 0f;
            g.Animator.CrossFadeInFixedTime(drink ? SitCup : SitEat, 0.4f);
        }

        private bool FindSeat(Guest g)
        {
            int start = Random.Range(0, seats.Length);
            for (int i = 0; i < seats.Length; i++)
            {
                int s = (start + i) % seats.Length;
                if (taken[s]) continue;
                taken[s] = true;
                g.Seat = s;
                return true;
            }
            return false;
        }

        private static void Stand(Guest g, Transform at, float dt)
        {
            g.Agent.isStopped = true;
            Footwork.Face(g.Body, at.forward, 160f * dt);
            PersonalSpace.Keep(g.Agent, Footwork.Radius, dt);
        }

        private static void Glide(Guest g, float t, Vector3 to, Quaternion turn)
        {
            t = Mathf.SmoothStep(0f, 1f, t);
            g.Body.SetPositionAndRotation(Vector3.Lerp(g.FromPosition, to, t), Quaternion.Slerp(g.FromRotation, turn, Mathf.Clamp01(t * 1.6f)));
        }

        private void KeeperPlay(int state)
        {
            if (state == keeperState && state != Give) return;
            keeperState = state;
            keeper.CrossFadeInFixedTime(state, 0.3f, 0, 0f);
        }
    }
}
