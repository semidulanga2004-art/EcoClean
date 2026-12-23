using UnityEngine;

namespace EcoClean.Environment.Enhanced
{
    // Two against two on the sand. Every touch is planned ahead: the ball's path decides where and when somebody must
    // hit it, and that player runs there and starts the matching movement so the hands meet the ball.
    // Teams stand on both sides of the net, which runs along this object's X axis.
    public sealed class VolleyballGame : MonoBehaviour
    {
        // Where the ball is touched, measured from the player's feet while posing each clip (see BeachLevelBuilder).
        [System.Serializable]
        public struct Reach
        {
            public Vector3 serve, bump, set, spike;
        }

        [Tooltip("0 and 1 play on the +Z side, 2 and 3 on the -Z side.")]
        [SerializeField] private Animator[] players;
        [SerializeField] private Reach[] reach;
        [SerializeField] private Transform ball;
        [SerializeField] private float ballRadius = 0.13f;
        [SerializeField] private Vector2 court = new Vector2(4f, 3.8f); // half width, half length
        [SerializeField] private float runSpeed = 2.6f, runClipSpeed = 2.2f;
        [SerializeField] private float gravity = 7f;
        [SerializeField] private float netTop = 1.8f;

        private enum Touch { Serve, Bump, Set, Spike }

        private static readonly int[] Clip = { Animator.StringToHash("Serve"), Animator.StringToHash("Bump"), Animator.StringToHash("SetBall"), Animator.StringToHash("Spike") };
        private static readonly float[] Contact = { 0.52f * 40f / 30f, 0.42f * 33f / 30f, 0.42f * 33f / 30f, 0.50f * 42f / 30f };
        private static readonly float[] Length = { 40f / 30f, 33f / 30f, 33f / 30f, 42f / 30f };
        private static readonly int Ready = Animator.StringToHash("Ready"), Run = Animator.StringToHash("Run"), Cheer = Animator.StringToHash("Cheer"), Rate = Animator.StringToHash("Rate");

        private Vector3[] home, goal, face;
        private int[] state;
        private float[] busyUntil;

        private Touch touch;            // the touch being prepared
        private int who;                // its player
        private float touchAt, leftAt;  // time of that touch, and of the one before
        private Vector3 from, hit;      // ball path between the two
        private bool started, falling;
        private int rally, longest;

        private void Start()
        {
            int n = players.Length;
            home = new Vector3[n];
            goal = new Vector3[n];
            face = new Vector3[n];
            state = new int[n];
            busyUntil = new float[n];
            for (int i = 0; i < n; i++)
            {
                home[i] = goal[i] = players[i].transform.position;
                face[i] = -Side(i) * transform.forward;
                players[i].Play(Ready, 0, Random.value);
                state[i] = Ready;
            }
            NewRally(Random.Range(0, n), 1.5f);
        }

        private float Side(int player) => player < 2 ? 1f : -1f;
        private static int Mate(int player) => player ^ 1;

        private void NewRally(int server, float delay)
        {
            rally = 0;
            longest = Random.Range(4, 13);
            falling = false;
            Vector3 spot = transform.position + transform.right * Random.Range(-1.5f, 1.5f) + transform.forward * Side(server) * court.y;
            Plan(Touch.Serve, server, spot, Time.time + delay + 1.6f, -Side(server) * transform.forward);
            from = hit;
            leftAt = Time.time;
        }

        // Work out where the player has to stand so the ball meets the hands.
        private void Plan(Touch next, int player, Vector3 around, float at, Vector3 towards)
        {
            touch = next;
            who = player;
            touchAt = at;
            started = false;
            towards.y = 0f;
            Quaternion turn = Quaternion.LookRotation(towards);
            goal[player] = new Vector3(around.x, home[player].y, around.z);
            face[player] = towards;
            Vector3 hand = next == Touch.Serve ? reach[player].serve : next == Touch.Bump ? reach[player].bump : next == Touch.Set ? reach[player].set : reach[player].spike;
            hit = goal[player] + turn * hand;
        }

        private void Update()
        {
            float now = Time.time, dt = Time.deltaTime;
            if (!falling && !started && now >= touchAt - Contact[(int)touch])
            {
                started = true;
                Play(who, Clip[(int)touch], 0.12f);
                busyUntil[who] = now + Length[(int)touch] * 0.92f;
            }
            if (!falling && now >= touchAt) Touched();
            MoveBall(now);
            if (falling && now > touchAt + 1.7f)
            {
                int server = Random.Range(0, players.Length);
                for (int i = 0; i < players.Length; i++) goal[i] = home[i];
                NewRally(server, 0.6f);
            }
            for (int i = 0; i < players.Length; i++) Move(i, now, dt);
        }

        private void Touched()
        {
            from = hit;
            leftAt = touchAt;
            int hitter = who, team = who / 2;
            Vector3 net = transform.position, across = transform.forward, along = transform.right;
            Vector3 X(float x, float z) => net + along * x + across * z;
            if (touch != Touch.Serve) goal[hitter] = touch == Touch.Spike ? Vector3.Lerp(home[hitter], goal[hitter], 0.4f) : goal[hitter];
            else goal[hitter] = home[hitter];

            switch (touch)
            {
                case Touch.Serve:
                case Touch.Spike:
                    rally++;
                    int other = team == 0 ? 2 : 0;
                    float x = Random.Range(-0.62f, 0.62f) * court.x, z = -Side(hitter) * Random.Range(0.45f, 0.72f) * court.y;
                    if (touch == Touch.Spike && rally >= longest)
                    {
                        // Point: nobody reaches this one.
                        falling = true;
                        hit = X(x * 1.2f, z) + Vector3.up * ballRadius;
                        touchAt = leftAt + 0.75f;
                        for (int i = team * 2; i < team * 2 + 2; i++) { Play(i, Cheer, 0.3f); busyUntil[i] = Time.time + 1.9f; }
                        return;
                    }
                    Vector3 spot = X(x, z);
                    int receiver = (home[other] - spot).sqrMagnitude < (home[other + 1] - spot).sqrMagnitude ? other : other + 1;
                    Vector3 mate = X(Local(home[Mate(receiver)]).x * 0.6f, Side(receiver) * 1.1f);
                    Plan(Touch.Bump, receiver, spot, leftAt + (touch == Touch.Serve ? 1.55f : 0.95f), mate - spot);
                    goal[Mate(receiver)] = mate; // the partner already runs in for the pass
                    break;
                case Touch.Bump:
                    int setter = Mate(hitter);
                    Vector3 at = X(Mathf.Clamp(Local(goal[setter]).x, -2.4f, 2.4f), Side(setter) * 1.05f);
                    Vector3 attack = X(Mathf.Clamp(Local(goal[hitter]).x * 0.8f, -2.8f, 2.8f), Side(hitter) * 1.0f);
                    if (Mathf.Abs(Local(attack).x - Local(at).x) < 1.2f) attack = X(Local(at).x + (Local(attack).x > Local(at).x ? 1.35f : -1.35f), Side(hitter) * 1.0f);
                    Plan(Touch.Set, setter, at, leftAt + 1.35f, attack - at);
                    goal[hitter] = Vector3.Lerp(goal[hitter], attack, 0.65f);
                    break;
                case Touch.Set:
                    int spiker = Mate(hitter);
                    Vector3 jump = X(Mathf.Clamp(Local(goal[spiker]).x, -3f, 3f), Side(spiker) * 1.0f);
                    if (Mathf.Abs(Local(jump).x - Local(goal[hitter]).x) < 1.1f) jump = X(Local(goal[hitter]).x + (Local(jump).x > Local(goal[hitter]).x ? 1.25f : -1.25f), Side(spiker) * 1.0f);
                    Plan(Touch.Spike, spiker, jump, leftAt + 1.35f, -Side(spiker) * across);
                    break;
            }
        }

        private Vector3 Local(Vector3 world) => transform.InverseTransformPoint(world);

        private void MoveBall(float now)
        {
            Vector3 p;
            if (touch == Touch.Serve && !falling)
            {
                // Held in the left hand until the serve.
                Transform hand = players[who].GetBoneTransform(HumanBodyBones.LeftHand);
                Vector3 held = hand.position + Vector3.up * (ballRadius + 0.03f) + players[who].transform.forward * 0.05f;
                float take = Mathf.Clamp01((now - leftAt) / 0.7f), let = started ? Mathf.SmoothStep(0f, 1f, 1f - (touchAt - now) / 0.25f) : 0f;
                p = Vector3.Lerp(Vector3.Lerp(ball.position, held, take), hit, let);
            }
            else
            {
                float flight = touchAt - leftAt, t = now - leftAt;
                if (t <= flight || !falling)
                {
                    float u = Mathf.Clamp01(t / flight), g = Mathf.Max(flight < 1f ? gravity * 0.35f : gravity, OverNet(flight));
                    p = Vector3.Lerp(from, hit, u);
                    p.y += 0.5f * g * flight * flight * u * (1f - u);
                }
                else
                {
                    // Bounces once or twice in the sand and rolls out.
                    float r = t - flight;
                    Vector3 way = (hit - from).normalized;
                    way.y = 0f;
                    p = hit + way * (0.9f * (1f - Mathf.Exp(-2.4f * r)));
                    p.y = hit.y + Mathf.Abs(Mathf.Sin(r * 6f)) * 0.32f * Mathf.Exp(-3f * r);
                }
            }
            Vector3 step = p - ball.position;
            ball.position = p;
            if (step.sqrMagnitude > 1e-7f) ball.Rotate(Vector3.Cross(Vector3.up, step.normalized), Mathf.Min(step.magnitude / ballRadius * 30f, 25f), Space.World);
        }

        // Pull that bends the path just enough to pass above the net.
        private float OverNet(float flight)
        {
            float a = Local(from).z, b = Local(hit).z;
            if (a * b >= 0f) return 0f;
            float u = a / (a - b), straight = Mathf.Lerp(from.y, hit.y, u);
            return Mathf.Max(0f, transform.position.y + netTop + ballRadius + 0.12f - straight) / (0.5f * flight * flight * u * (1f - u));
        }

        private void Move(int i, float now, float dt)
        {
            Transform t = players[i].transform;
            Vector3 step = goal[i] - t.position;
            step.y = 0f;
            bool busy = now < busyUntil[i];
            bool mine = !falling && i == who;
            Transform human = PlayerObstacle.Player;
            bool blocked = human != null && (human.position - t.position).sqrMagnitude < 0.6f && Vector3.Dot(human.position - t.position, step) > 0f;
            if (step.magnitude > 0.05f && !blocked && (!busy || mine))
            {
                // Fast enough to be there in time, never faster than a sprint.
                float left = Mathf.Max(0.12f, touchAt - Contact[(int)touch] * 0.6f - now);
                float speed = mine ? Mathf.Clamp(step.magnitude / left, 0.9f, 4.4f) : Mathf.Min(runSpeed, 0.6f + step.magnitude * 2f);
                t.position += Vector3.ClampMagnitude(step, speed * dt);
                if (!busy)
                {
                    if (step.magnitude > 0.25f)
                    {
                        Footwork.Face(t, step, 620f * dt);
                        if (state[i] != Run) Play(i, Run, 0.12f);
                        players[i].SetFloat(Rate, Mathf.Clamp(speed / runClipSpeed, 0.55f, 1.6f));
                        return;
                    }
                }
            }
            if (!busy && state[i] != Ready) Play(i, Ready, 0.18f);
            players[i].SetFloat(Rate, 1f);
            Footwork.Face(t, mine ? face[i] : ball.position - t.position, (mine ? 720f : 300f) * dt);
        }

        private void Play(int i, int next, float blend)
        {
            state[i] = next;
            players[i].CrossFadeInFixedTime(next, blend, 0, 0f);
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(Vector3.zero, new Vector3(court.x * 2f, 0.1f, court.y * 2f));
        }
#endif
    }
}
