using UnityEngine;
using UnityEngine.AI;

namespace EcoClean.Environment.Enhanced
{
    // A person who walks a route: strolls, sometimes stops to look around, goes around whatever is in the way,
    // waits for the player and for a dog on the leash.
    [RequireComponent(typeof(NavMeshAgent), typeof(Animator))]
    public sealed class Stroller : MonoBehaviour
    {
        [SerializeField] private WalkRoute route;
        [SerializeField] private int startPoint;
        [Tooltip("+1 follows the route order, -1 walks the other way.")]
        [SerializeField] private int direction = 1;
        [Tooltip("Distance kept to the right of the route's centre line.")]
        [SerializeField] private float keepRight = 0.45f;
        [SerializeField, Min(0.2f)] private float speed = 0.95f;
        [SerializeField] private Vector2 pauseEvery = new Vector2(14f, 30f);
        [SerializeField] private Vector2 pauseLength = new Vector2(2f, 5f);
        [SerializeField] private Gait gait = new Gait();

        private const float Radius = 0.26f;

        private NavMeshAgent agent;
        private Animator animator;
        private LeashedDog dog;
        private int target;
        private float ownSpeed, nextPause, pauseUntil, waitedForPlayer, stuckTime, lookWeight, handWeight;
        private Vector3 stuckFrom, lookAt;

        public float Speed => agent.velocity.magnitude;
        public bool Standing => agent.isStopped;
        public Animator Body => animator;

        public void Configure(WalkRoute walkRoute, int point, int way)
        {
            route = walkRoute;
            startPoint = point;
            direction = way;
        }

        public void Hold(LeashedDog leashed) => dog = leashed;

        private void Awake()
        {
            animator = GetComponent<Animator>();
            gait.Bind(animator);
            agent = GetComponent<NavMeshAgent>();
            agent.updateRotation = false;
            agent.autoBraking = false;
            agent.acceleration = 3f;
            ownSpeed = speed * Random.Range(0.92f, 1.08f);
            agent.avoidancePriority = Random.Range(30, 60);
        }

        private void OnEnable() => PersonalSpace.Enter(agent, Radius);
        private void OnDisable() => PersonalSpace.Leave(agent);

        private void Start()
        {
            nextPause = Time.time + Random.Range(pauseEvery.x, pauseEvery.y) * Random.Range(0.4f, 1f);
            target = startPoint;
            stuckFrom = transform.position;
            if (route != null && route.Count > 2 && agent.isOnNavMesh) Head();
        }

        private void Head() => agent.SetDestination(route.Point(target, direction, keepRight));

        private void Update()
        {
            if (route == null || route.Count < 3 || !agent.isOnNavMesh) return;
            float dt = Time.deltaTime;

            bool stop = Pausing() || (dog != null && dog.WantsOwnerToWait) || PlayerInTheWay(dt);
            agent.isStopped = stop;
            // Slow down for tight turns, as people do.
            float turn = agent.hasPath ? Vector3.Angle(Flat(transform.forward), Flat(agent.steeringTarget - transform.position)) : 0f;
            agent.speed = ownSpeed * Mathf.Lerp(1f, 0.45f, Mathf.InverseLerp(35f, 110f, turn));

            if (!agent.pathPending && agent.remainingDistance < 0.9f)
            {
                target = route.Wrap(target + direction);
                Head();
            }

            Vector3 v = Flat(agent.velocity);
            if (v.magnitude > 0.15f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(v), 160f * dt);
            gait.Tick(v.magnitude);
            PersonalSpace.Keep(agent, Radius, dt);
            GiveUpWhenStuck(stop, dt);
        }

        private bool Pausing()
        {
            if (Time.time < pauseUntil) return true;
            if (Time.time < nextPause) return false;
            pauseUntil = Time.time + Random.Range(pauseLength.x, pauseLength.y);
            nextPause = pauseUntil + Random.Range(pauseEvery.x, pauseEvery.y);
            lookAt = transform.position + Quaternion.Euler(0f, Random.Range(-65f, 65f), 0f) * transform.forward * 6f + Vector3.up * Random.Range(0.8f, 2.6f);
            return true;
        }

        // Let the player pass first; after a moment walk around instead of standing there for ever.
        private bool PlayerInTheWay(float dt)
        {
            Transform player = PlayerObstacle.Player;
            if (player == null) return false;
            Vector3 to = Flat(player.position - transform.position);
            bool close = to.magnitude < 1.25f && Vector3.Dot(to.normalized, transform.forward) > 0.35f;
            waitedForPlayer = close ? waitedForPlayer + dt : 0f;
            if (close) lookAt = player.position + Vector3.up * 1.3f;
            return close && (waitedForPlayer < 2.5f || to.magnitude < 0.75f);
        }

        private void GiveUpWhenStuck(bool stopped, float dt)
        {
            if (stopped || (transform.position - stuckFrom).sqrMagnitude > 0.04f)
            {
                stuckFrom = transform.position;
                stuckTime = 0f;
                return;
            }
            stuckTime += dt;
            if (stuckTime < 2.5f) return;
            stuckTime = 0f;
            target = route.Wrap(target + direction);
            Head();
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        private void OnAnimatorIK(int layer)
        {
            float dt = Time.deltaTime;
            bool looking = agent != null && agent.isStopped;
            Vector3 gaze = dog != null && dog.WantsOwnerToWait ? dog.transform.position + Vector3.up * 0.3f : lookAt;
            lookWeight = Mathf.MoveTowards(lookWeight, looking ? 0.75f : 0f, 1.6f * dt);
            if (lookWeight > 0f)
            {
                animator.SetLookAtWeight(lookWeight, 0.15f, 0.9f, 0f, 0.6f);
                animator.SetLookAtPosition(gaze);
            }

            if (dog == null) return;
            // The leash hand stays low in front of the hip and reaches a little towards the dog.
            AvatarIKGoal goal = dog.Side > 0 ? AvatarIKGoal.RightHand : AvatarIKGoal.LeftHand;
            AvatarIKHint elbow = dog.Side > 0 ? AvatarIKHint.RightElbow : AvatarIKHint.LeftElbow;
            float size = animator.humanScale > 0f ? animator.GetBoneTransform(HumanBodyBones.Hips).position.y - transform.position.y : 0.64f;
            Vector3 rest = transform.position + transform.up * (size * 1.10f) + transform.right * (dog.Side * size * 0.42f) + transform.forward * (size * 0.36f);
            Vector3 pull = Vector3.ClampMagnitude(dog.CollarPosition - rest, size * 0.14f) * dog.Tension;
            handWeight = Mathf.MoveTowards(handWeight, 0.9f, dt);
            animator.SetIKPositionWeight(goal, handWeight);
            animator.SetIKPosition(goal, rest + pull);
            animator.SetIKHintPositionWeight(elbow, handWeight * 0.7f);
            animator.SetIKHintPosition(elbow, transform.position + transform.up * (size * 1.15f) + transform.right * (dog.Side * size * 0.62f) - transform.forward * (size * 0.35f));
        }
    }
}
