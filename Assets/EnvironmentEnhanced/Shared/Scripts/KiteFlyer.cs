using UnityEngine;

namespace EcoClean.Environment.Enhanced
{
    // Flies a kite: it drifts and dives slowly in the wind, always looks down its string, and the string runs from the
    // flyer's hand. The flyer turns to follow it.
    [RequireComponent(typeof(Animator))]
    public sealed class KiteFlyer : MonoBehaviour
    {
        [SerializeField] private Transform kite;
        [SerializeField] private LineRenderer line;
        [Tooltip("Direction the wind blows to, on the ground.")]
        [SerializeField] private float windYaw = 60f;
        [SerializeField, Min(3f)] private float stringLength = 14f;
        [SerializeField, Range(20f, 80f)] private float climb = 48f;
        [SerializeField] private float speed = 1f;

        private const int Points = 12;
        private static readonly int Fly = Animator.StringToHash("KiteFly");
        private Transform hand;
        private Animator animator;
        private float phase;
        private Vector3 last;

        private void Start()
        {
            animator = GetComponent<Animator>();
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            animator.Play(Fly, 0, Random.value);
            phase = Random.value * 20f;
            line.positionCount = Points;
            line.useWorldSpace = true;
            kite.position = last = Aloft(Time.time * speed + phase);
        }

        private void LateUpdate()
        {
            float t = Time.time * speed + phase;
            Vector3 p = Aloft(t);
            Vector3 drift = (p - last) / Mathf.Max(Time.deltaTime, 0.001f);
            last = p;
            Vector3 toHand = (hand.position - p).normalized;
            // Lean into the turn: the nose points where the kite is going, but mostly up.
            Vector3 up = Vector3.up + Vector3.ProjectOnPlane(drift, toHand) * 0.35f;
            kite.SetPositionAndRotation(p, Quaternion.LookRotation(toHand, up) * Quaternion.Euler(Mathf.Sin(t * 5.1f) * 3f, 0f, 0f));

            Vector3 from = hand.position;
            for (int i = 0; i < Points; i++)
            {
                float u = i / (Points - 1f);
                line.SetPosition(i, Vector3.Lerp(from, p, u) + Vector3.down * (stringLength * 0.045f * 4f * u * (1f - u)));
            }
            Vector3 look = p - transform.position;
            Footwork.Face(transform, look, 40f * Time.deltaTime);
        }

        private Vector3 Aloft(float t)
        {
            float yaw = windYaw + 17f * Mathf.Sin(t * 0.43f) + 6f * Mathf.Sin(t * 1.13f);
            float pitch = climb + 8f * Mathf.Sin(t * 0.61f + 1f) + 3f * Mathf.Sin(t * 1.7f);
            Vector3 away = Quaternion.Euler(-pitch, yaw, 0f) * Vector3.forward;
            return transform.position + Vector3.up * 1.1f + away * stringLength;
        }
    }
}
