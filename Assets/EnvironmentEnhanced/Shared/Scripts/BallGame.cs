using UnityEngine;

namespace EcoClean.Environment.Enhanced
{
    // Children kicking a ball to each other. The next child runs to where the ball will land, stops it and kicks it on.
    // Everything stays inside the circle, which is placed on open lawn.
    public sealed class BallGame : MonoBehaviour
    {
        [SerializeField] private Animator[] children;
        [SerializeField] private Transform ball;
        [SerializeField, Min(1.5f)] private float radius = 3f;
        [SerializeField, Min(0.05f)] private float ballRadius = 0.13f;
        [SerializeField, Min(0.5f)] private float runSpeed = 2.1f;
        [Tooltip("Ground speed the run clip was made for.")]
        [SerializeField, Min(0.5f)] private float runClipSpeed = 2.2f;

        private static readonly int Ready = Animator.StringToHash("Ready");
        private static readonly int Run = Animator.StringToHash("Run");
        private static readonly int Kick = Animator.StringToHash("Kick");
        private static readonly int Cheer = Animator.StringToHash("Cheer");
        private static readonly int Rate = Animator.StringToHash("Rate");
        private const float ContactTime = 0.52f; // seconds from the start of the kick clip to the touch
        private const float KickLength = 1.15f;

        private enum Phase { Settle, WindUp, Flying }

        private Vector3[] home, goal;
        private int[] state;
        private Phase phase;
        private int kicker, receiver;
        private float time, flight, arc;
        private Vector3 from, to;

        private void Start()
        {
            home = new Vector3[children.Length];
            goal = new Vector3[children.Length];
            state = new int[children.Length];
            for (int i = 0; i < children.Length; i++)
            {
                home[i] = goal[i] = children[i].transform.position;
                children[i].Play(Ready, 0, Random.value);
                state[i] = Ready;
            }
            receiver = children.Length > 1 ? 1 : 0;
            ball.position = InFrontOf(0);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            time += dt;
            switch (phase)
            {
                case Phase.Settle:
                    if (time > 0.7f && Near(kicker)) Begin(Phase.WindUp);
                    break;
                case Phase.WindUp:
                    if (time < ContactTime) break;
                    from = ball.position;
                    PickTarget();
                    Begin(Phase.Flying);
                    break;
                case Phase.Flying:
                    float t = Mathf.Clamp01(time / flight);
                    Vector3 p = Vector3.Lerp(from, to, 1f - (1f - t) * (1f - t) * 0.75f - (1f - t) * 0.25f);
                    p.y = Height(p) + ballRadius + arc * 4f * t * (1f - t);
                    Roll(p);
                    if (t < 1f) break;
                    if (Random.value < 0.18f) Play(kicker, Cheer);
                    kicker = receiver;
                    receiver = (kicker + (Random.value < 0.5f ? 1 : children.Length - 1)) % children.Length;
                    Begin(Phase.Settle);
                    break;
            }
            for (int i = 0; i < children.Length; i++) Move(i, dt);
        }

        private void Begin(Phase next)
        {
            phase = next;
            time = 0f;
            if (next == Phase.WindUp) Play(kicker, Kick);
        }

        private void PickTarget()
        {
            Vector2 stray = Random.insideUnitCircle * radius * 0.38f;
            to = home[receiver] + new Vector3(stray.x, 0f, stray.y);
            Vector3 out_ = to - transform.position;
            out_.y = 0f;
            to = transform.position + Vector3.ClampMagnitude(out_, radius - 0.35f);
            to.y = Height(to) + ballRadius;
            float distance = Vector3.Distance(from, to);
            flight = Mathf.Max(0.8f, distance / 3.6f);
            arc = Random.value < 0.4f ? Random.Range(0.5f, 0.95f) : 0.05f;
            Vector3 back = (to - from).normalized;
            goal[receiver] = to + new Vector3(back.x, 0f, back.z) * 0.36f; // stands just behind the ball
            goal[receiver].y = home[receiver].y;
        }

        private void Move(int i, float dt)
        {
            Transform child = children[i].transform;
            Vector3 step = goal[i] - child.position;
            step.y = 0f;
            bool busy = state[i] == Kick && phase != Phase.Flying || state[i] == Kick && time < KickLength - ContactTime || state[i] == Cheer && phase == Phase.Settle;
            Transform player = PlayerObstacle.Player;
            bool blocked = player != null && Close(player.position, child.position, step);
            if (!busy && !blocked && step.magnitude > 0.06f)
            {
                float speed = runSpeed * Mathf.Clamp01(step.magnitude * 2.2f + 0.25f);
                child.position += Vector3.ClampMagnitude(step, speed * dt);
                Face(child, step, 540f * dt);
                if (state[i] != Run) Play(i, Run);
                children[i].SetFloat(Rate, Mathf.Clamp(speed / runClipSpeed, 0.6f, 1.4f));
                return;
            }
            if (state[i] == Run || (!busy && state[i] != Ready)) Play(i, Ready);
            children[i].SetFloat(Rate, 1f);
            // Watch the ball; the kicker faces the child who gets it next.
            Vector3 look = (i == kicker && phase != Phase.Flying ? children[receiver].transform.position : ball.position) - child.position;
            Face(child, look, 260f * dt);
            if (i == kicker && phase == Phase.Settle) goal[i] = child.position;
        }

        private static bool Close(Vector3 player, Vector3 child, Vector3 step)
        {
            Vector3 to = player - child;
            to.y = 0f;
            return to.magnitude < 0.85f && Vector3.Dot(to, step) > 0f;
        }

        private bool Near(int i) => (goal[i] - children[i].transform.position).sqrMagnitude < 0.02f;

        private Vector3 InFrontOf(int i)
        {
            Transform child = children[i].transform;
            Vector3 p = child.position + child.forward * 0.36f;
            p.y = Height(p) + ballRadius;
            return p;
        }

        private float Height(Vector3 _) => transform.position.y;

        private void Play(int i, int next)
        {
            state[i] = next;
            children[i].CrossFadeInFixedTime(next, next == Kick ? 0.08f : 0.18f);
        }

        private void Roll(Vector3 p)
        {
            Vector3 d = p - ball.position;
            ball.position = p;
            d.y = 0f;
            if (d.sqrMagnitude > 1e-8f) ball.Rotate(Vector3.Cross(Vector3.up, d.normalized), d.magnitude / ballRadius * Mathf.Rad2Deg, Space.World);
        }

        private static void Face(Transform t, Vector3 direction, float degrees)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude > 0.01f) t.rotation = Quaternion.RotateTowards(t.rotation, Quaternion.LookRotation(direction), degrees);
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected() => Gizmos.DrawWireSphere(transform.position, radius);
#endif
    }
}
