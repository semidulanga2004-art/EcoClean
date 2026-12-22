using UnityEngine;
using UnityEngine.AI;

namespace EcoClean.Environment.Enhanced
{
    // A dog on a leash. Trots beside its owner, now and then stops to sniff the edge of the path while the owner
    // waits, sits when the owner stands still for a while, and never leaves the walkable ground.
    [RequireComponent(typeof(NavMeshAgent), typeof(Animator))]
    public sealed class LeashedDog : MonoBehaviour
    {
        [SerializeField] private Stroller owner;
        [Tooltip("+1 walks on the owner's right, -1 on the left.")]
        [SerializeField] private int side = 1;
        [SerializeField, Min(0.5f)] private float leashLength = 1.5f;
        [SerializeField] private Vector2 sniffEvery = new Vector2(9f, 22f);
        [SerializeField] private Vector2 sniffLength = new Vector2(2.5f, 4.5f);
        [SerializeField] private Transform collar;
        [SerializeField] private LineRenderer leash;
        [SerializeField] private Gait gait = new Gait();

        private static readonly int Idle = Animator.StringToHash("Idle");
        private static readonly int Sniff = Animator.StringToHash("Sniff");
        private static readonly int Sit = Animator.StringToHash("Sit");
        private const int LeashPoints = 12;
        private const float Radius = 0.21f;

        private enum Mood { Heel, GoingToSniff, Sniffing }

        private readonly Vector3[] line = new Vector3[LeashPoints];
        private NavMeshAgent agent;
        private Transform hand;
        private Mood mood;
        private float nextSniff, moodUntil, standingFor, replan;
        private bool pulling; // the leash is tight, the owner has to wait

        public int Side => side;
        public bool WantsOwnerToWait => mood != Mood.Heel || pulling;
        public Vector3 CollarPosition => collar.position;
        // 0 with a slack leash, 1 when it is stretched.
        public float Tension => hand == null ? 0f : Mathf.InverseLerp(leashLength * 0.55f, leashLength, Vector3.Distance(hand.position, collar.position));

        public void Configure(Stroller person, int walkSide)
        {
            owner = person;
            side = walkSide;
        }

        private void Awake()
        {
            Animator animator = GetComponent<Animator>();
            gait.Bind(animator);
            agent = GetComponent<NavMeshAgent>();
            agent.updateRotation = false;
            agent.acceleration = 7f;
            agent.stoppingDistance = 0.05f;
            agent.avoidancePriority = 65; // makes room for people
        }

        private void OnEnable() => PersonalSpace.Enter(agent, Radius);
        private void OnDisable() => PersonalSpace.Leave(agent);

        private void Start()
        {
            if (owner == null) { enabled = false; return; }
            owner.Hold(this);
            hand = owner.Body.GetBoneTransform(side > 0 ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
            nextSniff = Time.time + Random.Range(sniffEvery.x, sniffEvery.y);
            leash.positionCount = LeashPoints;
        }

        private void Update()
        {
            if (!agent.isOnNavMesh) return;
            float dt = Time.deltaTime;
            float toOwner = Vector3.Distance(transform.position, owner.transform.position);
            int resting = Idle;
            pulling = toOwner > leashLength * (pulling ? 0.6f : 0.85f);

            switch (mood)
            {
                case Mood.Heel:
                    Heel(dt);
                    standingFor = owner.Standing && agent.velocity.sqrMagnitude < 0.01f ? standingFor + dt : 0f;
                    if (standingFor > 1.4f) resting = Sit;
                    if (Time.time > nextSniff && !owner.Standing) LookForSmell();
                    break;
                case Mood.GoingToSniff:
                    if (toOwner > leashLength || Time.time > moodUntil) Finish();
                    else if (!agent.pathPending && agent.remainingDistance < 0.12f)
                    {
                        mood = Mood.Sniffing;
                        moodUntil = Time.time + Random.Range(sniffLength.x, sniffLength.y);
                    }
                    break;
                case Mood.Sniffing:
                    resting = Sniff;
                    if (Time.time > moodUntil) Finish();
                    break;
            }

            Vector3 v = agent.velocity;
            v.y = 0f;
            float speed = v.magnitude;
            // Turn like a dog: quickly while moving, slowly on the spot to line up with the owner.
            Quaternion facing = speed > 0.12f ? Quaternion.LookRotation(v) : mood == Mood.Heel ? owner.transform.rotation : transform.rotation;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, facing, (speed > 0.12f ? 260f : 70f) * dt);
            gait.Tick(speed, resting);
            PersonalSpace.Keep(agent, Radius, dt);
            // The leash does not stretch: whatever carried the dog off, it is drawn back.
            Vector3 back = owner.transform.position - transform.position;
            back.y = 0f;
            float excess = back.magnitude - leashLength * 0.9f;
            if (excess > 0f) agent.Move(back.normalized * Mathf.Min(excess, 4f * dt));
        }

        private void Heel(float dt)
        {
            Transform o = owner.transform;
            Vector3 heel = o.position + o.right * (side * 0.54f) + o.forward * 0.30f;
            // No room beside the owner, or left behind: tuck in at the back until there is space again.
            bool squeezed = pulling || NavMesh.Raycast(o.position, heel, out _, NavMesh.AllAreas);
            if (squeezed) heel = o.position - o.forward * 0.62f + o.right * (side * 0.12f);
            Vector3 gap = heel - transform.position;
            gap.y = 0f;
            float ahead = Vector3.Dot(gap, o.forward);
            // Match the owner's pace, catch up when behind, ease off when in front.
            agent.speed = pulling ? gait.trotSpeed * 1.4f : Mathf.Clamp(owner.Speed + ahead * 1.6f + (gap.magnitude > 0.5f ? 0.35f : 0f), 0f, gait.trotSpeed * 1.5f);
            agent.isStopped = gap.magnitude < (owner.Speed > 0.1f ? 0.04f : 0.22f);
            if ((replan -= dt) > 0f) return;
            replan = 0.12f;
            Vector3 goal = heel + o.forward * (owner.Speed * 0.45f);
            if (NavMesh.SamplePosition(goal, out NavMeshHit hit, 0.6f, NavMesh.AllAreas)) agent.SetDestination(hit.position);
        }

        private void LookForSmell()
        {
            nextSniff = Time.time + 3f; // when no good spot is near, try again a little later
            Transform o = owner.transform;
            Vector3 spot = o.position + o.forward * Random.Range(0.7f, 1.1f) + o.right * (side * Random.Range(0.7f, 1.1f));
            if (!NavMesh.SamplePosition(spot, out NavMeshHit hit, 0.4f, NavMesh.AllAreas) || NavMesh.Raycast(transform.position, hit.position, out _, NavMesh.AllAreas)) return;
            if (Vector3.Distance(hit.position, o.position) > leashLength * 0.8f) return;
            Vector3 nose = hit.position + (hit.position - transform.position).normalized * 0.35f; // head room to put the nose down
            if (NavMesh.Raycast(hit.position, nose, out _, NavMesh.AllAreas)) return;
            mood = Mood.GoingToSniff;
            moodUntil = Time.time + 4f;
            agent.isStopped = false;
            agent.speed = gait.trotSpeed * 0.8f;
            agent.SetDestination(hit.position);
        }

        private void Finish()
        {
            mood = Mood.Heel;
            agent.isStopped = false;
            nextSniff = Time.time + Random.Range(sniffEvery.x, sniffEvery.y);
        }

        // After animation, so both ends follow the real hand and collar.
        private void LateUpdate()
        {
            if (hand == null) return;
            Vector3 a = hand.position, b = collar.position;
            float span = Vector3.Distance(a, b);
            float sag = Mathf.Lerp(0.15f, 0.02f, Tension) * Mathf.Clamp01(span * 1.6f); // the owner takes up most of the slack
            float floor = transform.position.y + 0.03f;
            for (int i = 0; i < LeashPoints; i++)
            {
                float t = i / (LeashPoints - 1f);
                Vector3 p = Vector3.Lerp(a, b, t);
                p.y = Mathf.Max(floor, p.y - 4f * sag * t * (1f - t));
                line[i] = p;
            }
            leash.SetPositions(line);
        }
    }
}
