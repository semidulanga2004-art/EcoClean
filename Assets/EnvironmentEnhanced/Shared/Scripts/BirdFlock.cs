using UnityEngine;

namespace EcoClean.Environment.Enhanced
{
    // Birds that peck and hop on the ground, take off together when somebody comes close, circle above the trees and
    // land again somewhere quiet. All birds are created once and reused.
    public sealed class BirdFlock : MonoBehaviour
    {
        [SerializeField] private Animator[] kinds;
        [SerializeField, Min(1)] private int count = 8;
        [Tooltip("Open spots on the ground. The scale of each one is its radius.")]
        [SerializeField] private Transform[] landingSpots;
        [SerializeField] private float circleRadius = 11f;
        [SerializeField] private Vector2 circleHeight = new Vector2(7f, 10f);
        [SerializeField, Min(1f)] private float fleeDistance = 3.2f;

        private static readonly int Idle = Animator.StringToHash("Idle");
        private static readonly int Peck = Animator.StringToHash("Peck");
        private static readonly int Hop = Animator.StringToHash("Hop");
        private static readonly int Fly = Animator.StringToHash("Fly");
        private static readonly int Glide = Animator.StringToHash("Glide");
        private static readonly int Land = Animator.StringToHash("Land");
        private const float HopTime = 0.33f;

        private enum Mood { Ground, Alarmed, Climbing, Circling, Approach, Landing }

        private sealed class Bird
        {
            public Transform Body;
            public Animator Animator;
            public AudioSource Voice;
            public Mood Mood;
            public int State, Spot;
            public float Timer, Angle, Radius, Height, Turn, Chirp, Hopping;
            public Vector3 Velocity, From, To, Touchdown;
        }

        private Bird[] birds;
        private AudioClip flap;

        private void Start()
        {
            AudioClip chirp = ParkLife.MakeChirp();
            flap = ParkLife.MakeFlap();
            birds = new Bird[count];
            for (int i = 0; i < count; i++)
            {
                Animator body = Instantiate(kinds[i % kinds.Length], transform);
                body.transform.localScale *= Random.Range(0.93f, 1.08f);
                var b = new Bird
                {
                    Body = body.transform, Animator = body, Voice = Voice(body.gameObject, chirp), Spot = i % landingSpots.Length,
                    Angle = Random.value * Mathf.PI * 2f, Radius = circleRadius * Random.Range(0.7f, 1.15f), Turn = Random.value < 0.3f ? -1f : 1f,
                    Height = Random.Range(circleHeight.x, circleHeight.y), Chirp = Time.time + Random.Range(1f, 12f), Timer = Random.Range(0.5f, 3f),
                };
                birds[i] = b;
                if (i % 3 == 2) // some start in the air
                {
                    b.Mood = Mood.Circling;
                    b.Body.position = Orbit(b);
                    b.Timer = Random.Range(6f, 20f);
                    Play(b, Fly);
                }
                else
                {
                    Vector3 p = Place(b.Spot);
                    for (int k = 0; k < 20 && Taken(b, p); k++) p = Place(b.Spot);
                    b.Body.SetPositionAndRotation(p, Quaternion.Euler(0f, Random.value * 360f, 0f));
                    b.Animator.Play(Idle, 0, Random.value);
                }
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            Transform player = PlayerObstacle.Player;
            Vector3 danger = player != null ? player.position : new Vector3(0f, -999f, 0f);
            foreach (Bird b in birds) Tick(b, danger, dt);
        }

        private void Tick(Bird b, Vector3 danger, float dt)
        {
            b.Timer -= dt;
            switch (b.Mood)
            {
                case Mood.Ground:
                    if ((danger - b.Body.position).sqrMagnitude < fleeDistance * fleeDistance) Alarm(b);
                    else OnGround(b, dt);
                    break;
                case Mood.Alarmed:
                    if (b.Timer <= 0f) TakeOff(b, danger);
                    break;
                case Mood.Climbing:
                    Steer(b, b.To, 6.5f, 5f, dt);
                    if ((b.Body.position - b.To).sqrMagnitude < 4f || b.Timer <= 0f) { b.Mood = Mood.Circling; b.Timer = Random.Range(9f, 22f); }
                    break;
                case Mood.Circling:
                    b.Angle += b.Turn * 5.5f / b.Radius * dt;
                    Steer(b, Orbit(b), 6.2f, 3.5f, dt);
                    Play(b, Mathf.Repeat(Time.time * 0.4f + b.Angle, 3f) < 1.1f ? Glide : Fly);
                    if (b.Timer <= 0f && FindQuietSpot(b, danger)) { b.Mood = Mood.Approach; b.Timer = 9f; }
                    break;
                case Mood.Approach:
                    Vector3 above = b.Touchdown + Vector3.up * 2.6f;
                    Steer(b, above, 5f, 4f, dt);
                    Play(b, b.Body.position.y - above.y > 1.5f ? Glide : Fly);
                    if ((danger - b.Touchdown).sqrMagnitude < 36f || b.Timer <= 0f) { b.Mood = Mood.Circling; b.Timer = Random.Range(3f, 8f); }
                    else if ((b.Body.position - above).sqrMagnitude < 0.5f) { b.Mood = Mood.Landing; b.From = b.Body.position; b.Timer = 1.15f; Play(b, Land); }
                    break;
                case Mood.Landing:
                    float t = 1f - Mathf.Clamp01(b.Timer / 1.15f);
                    b.Body.position = Vector3.Lerp(b.From, b.Touchdown, 1f - (1f - t) * (1f - t));
                    b.Body.rotation = Quaternion.Slerp(b.Body.rotation, Quaternion.Euler(0f, b.Body.eulerAngles.y, 0f), 6f * dt);
                    if (t >= 1f) { b.Mood = Mood.Ground; b.Timer = Random.Range(0.4f, 1.5f); Play(b, Idle); }
                    break;
            }
            if (Time.time > b.Chirp)
            {
                b.Chirp = Time.time + Random.Range(6f, 18f);
                b.Voice.pitch = Random.Range(0.85f, 1.25f);
                b.Voice.Play();
            }
        }

        private void OnGround(Bird b, float dt)
        {
            if (b.Hopping > 0f)
            {
                b.Hopping -= dt;
                float t = 1f - Mathf.Clamp01(b.Hopping / HopTime);
                b.Body.position = Vector3.Lerp(b.From, b.To, t);
                if (b.Hopping <= 0f) { Play(b, Idle); b.Timer = Random.Range(0.15f, 0.8f); }
                return;
            }
            if (b.Timer > 0f) return;
            if (Random.value < 0.5f)
            {
                Play(b, Peck);
                b.Timer = Random.Range(1f, 2.6f);
                return;
            }
            Transform spot = landingSpots[b.Spot];
            Vector3 home = spot.position - b.Body.position;
            home.y = 0f;
            float r = spot.localScale.x;
            Vector3 way = Quaternion.Euler(0f, Random.Range(-70f, 70f), 0f) * (home.magnitude > r * 0.75f ? home.normalized : b.Body.forward);
            b.From = b.Body.position;
            b.To = b.From + way * Random.Range(0.12f, 0.26f);
            b.To.y = spot.position.y;
            if (Taken(b, b.To)) { b.Timer = Random.Range(0.2f, 0.6f); return; }
            b.Body.rotation = Quaternion.LookRotation(way);
            b.Hopping = HopTime;
            Play(b, Hop);
        }

        // One bird's alarm startles the others around it.
        private void Alarm(Bird first)
        {
            foreach (Bird b in birds)
                if (b.Mood == Mood.Ground && (b == first || (b.Body.position - first.Body.position).sqrMagnitude < 9f))
                {
                    b.Mood = Mood.Alarmed;
                    b.Timer = b == first ? 0f : Random.Range(0.05f, 0.35f);
                }
        }

        private void TakeOff(Bird b, Vector3 danger)
        {
            Vector3 away = b.Body.position - danger;
            away.y = 0f;
            away = Quaternion.Euler(0f, Random.Range(-30f, 30f), 0f) * away.normalized;
            b.Velocity = away * 2f + Vector3.up * 3f;
            b.Angle = Mathf.Atan2(b.Body.position.z + away.z * 4f - transform.position.z, b.Body.position.x + away.x * 4f - transform.position.x);
            b.To = Orbit(b);
            b.Mood = Mood.Climbing;
            b.Timer = 6f;
            b.Hopping = 0f;
            Play(b, Fly);
            b.Voice.PlayOneShot(flap, 0.8f);
        }

        private bool FindQuietSpot(Bird b, Vector3 danger)
        {
            int pick = Random.Range(0, landingSpots.Length);
            Vector3 p = Place(pick);
            if ((p - danger).sqrMagnitude < 64f || Taken(b, p)) { b.Timer = 2f; return false; }
            b.Spot = pick;
            b.Touchdown = p;
            return true;
        }

        // Another bird stands there or is about to land there.
        private bool Taken(Bird me, Vector3 p)
        {
            foreach (Bird b in birds)
            {
                if (b == null || b == me) continue;
                Vector3 there = b.Mood == Mood.Approach || b.Mood == Mood.Landing ? b.Touchdown : b.Hopping > 0f ? b.To : b.Body.position;
                if ((there - p).sqrMagnitude < 0.16f) return true;
            }
            return false;
        }

        private Vector3 Place(int spot)
        {
            Transform s = landingSpots[spot];
            Vector2 r = Random.insideUnitCircle * s.localScale.x * 0.9f;
            return s.position + new Vector3(r.x, 0f, r.y);
        }

        private Vector3 Orbit(Bird b) => transform.position + new Vector3(Mathf.Cos(b.Angle) * b.Radius,
            b.Height + Mathf.Sin(b.Angle * 2.3f + b.Radius) * 0.8f, Mathf.Sin(b.Angle) * b.Radius);

        private static void Steer(Bird b, Vector3 goal, float speed, float agility, float dt)
        {
            Vector3 wish = goal - b.Body.position;
            wish = wish.magnitude > 0.01f ? wish.normalized * Mathf.Min(speed, 1f + wish.magnitude * 2f) : Vector3.zero;
            Vector3 before = b.Velocity;
            b.Velocity = Vector3.Lerp(b.Velocity, wish, 1f - Mathf.Exp(-agility * 0.5f * dt));
            b.Body.position += b.Velocity * dt;
            Vector3 flat = new Vector3(b.Velocity.x, b.Velocity.y * 0.55f, b.Velocity.z);
            if (flat.sqrMagnitude < 0.04f) return;
            float bank = Mathf.Clamp(Vector3.SignedAngle(before, b.Velocity, Vector3.up) / Mathf.Max(dt, 0.001f) * -0.28f, -42f, 42f); // lean into the turn
            b.Body.rotation = Quaternion.Slerp(b.Body.rotation, Quaternion.LookRotation(flat) * Quaternion.Euler(0f, 0f, bank), 1f - Mathf.Exp(-8f * dt));
        }

        private static void Play(Bird b, int state)
        {
            if (b.State == state && state != Hop) return;
            b.State = state;
            b.Animator.CrossFadeInFixedTime(state, state == Hop ? 0.03f : 0.12f, 0, 0f);
        }

        private static AudioSource Voice(GameObject host, AudioClip chirp)
        {
            AudioSource a = host.AddComponent<AudioSource>();
            a.clip = chirp;
            a.playOnAwake = false;
            a.spatialBlend = 1f;
            a.rolloffMode = AudioRolloffMode.Linear;
            a.minDistance = 1.5f;
            a.maxDistance = 22f;
            a.volume = 0.3f;
            return a;
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            if (landingSpots != null) foreach (Transform s in landingSpots) if (s != null) Gizmos.DrawWireSphere(s.position, s.localScale.x);
            Gizmos.DrawWireSphere(transform.position + Vector3.up * circleHeight.x, circleRadius);
        }
#endif
    }
}
