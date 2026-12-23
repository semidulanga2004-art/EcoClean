using UnityEngine;

namespace EcoClean.Environment.Enhanced
{
    // Somebody resting on a bench: looks around, sips coffee, chats with a neighbour. Feet are placed on the ground
    // whatever the height of the seat.
    [RequireComponent(typeof(Animator))]
    public sealed class SeatedPerson : MonoBehaviour
    {
        [Tooltip("Cup in the right hand. Empty for people without a drink.")]
        [SerializeField] private GameObject cup;
        [Tooltip("Person on the same bench to chat with.")]
        [SerializeField] private SeatedPerson neighbour;
        [Tooltip("World height of the ground under the feet.")]
        [SerializeField] private float ground;
        [SerializeField] private Vector2 pause = new Vector2(3f, 8f);

        private static readonly int SitIdle = Animator.StringToHash("SitIdle");
        private static readonly int SitCup = Animator.StringToHash("SitCup");
        private static readonly int SitSip = Animator.StringToHash("SitSip");
        private static readonly int SitTalk = Animator.StringToHash("SitTalk");

        private Animator animator;
        private float nextAct, gaze, ankle;
        private bool talking;
        private Transform look;

        public Transform Head { get; private set; }
        private int Rest => cup != null ? SitCup : SitIdle;

        private void Awake()
        {
            animator = GetComponent<Animator>();
            Head = animator.GetBoneTransform(HumanBodyBones.Head);
            Transform foot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            ankle = Vector3.Distance(foot.position, animator.GetBoneTransform(HumanBodyBones.LeftToes).position) * 0.72f;
            animator.Play(Rest, 0, Random.value);
            nextAct = Time.time + Random.Range(1f, pause.y);
        }

        private void Update()
        {
            if (Time.time < nextAct) return;
            float length;
            bool chat = neighbour != null && !neighbour.talking && Random.value < 0.55f;
            talking = chat;
            if (chat)
            {
                animator.CrossFadeInFixedTime(SitTalk, 0.35f);
                length = Random.Range(3.5f, 7f);
            }
            else if (cup != null)
            {
                animator.CrossFadeInFixedTime(SitSip, 0.25f);
                length = 3.1f;
            }
            else length = 0f;
            Invoke(nameof(Relax), length);
            nextAct = Time.time + length + Random.Range(pause.x, pause.y);
        }

        private void Relax()
        {
            talking = false;
            animator.CrossFadeInFixedTime(Rest, 0.35f);
        }

        private void OnAnimatorIK(int layer)
        {
            Plant(AvatarIKGoal.LeftFoot, HumanBodyBones.LeftFoot);
            Plant(AvatarIKGoal.RightFoot, HumanBodyBones.RightFoot);

            // Listen to a talking neighbour, or glance at the player passing by.
            Transform target = neighbour != null && neighbour.talking ? neighbour.Head : null;
            Transform player = PlayerObstacle.Player;
            if (target == null && !talking && player != null && InView(player.position, 5f)) target = player;
            if (talking && neighbour != null) target = neighbour.Head;
            if (target != null) look = target;
            gaze = Mathf.MoveTowards(gaze, target != null ? 0.7f : 0f, 1.4f * Time.deltaTime);
            if (gaze <= 0f || look == null) return;
            animator.SetLookAtWeight(gaze, 0.12f, 0.9f, 0f, 0.55f);
            animator.SetLookAtPosition(look == player ? player.position + Vector3.up * 1.3f : look.position + Vector3.up * 0.1f);
        }

        private bool InView(Vector3 point, float range)
        {
            Vector3 to = point - transform.position;
            to.y = 0f;
            return to.sqrMagnitude < range * range && Vector3.Dot(to.normalized, transform.forward) > 0.2f;
        }

        private void Plant(AvatarIKGoal goal, HumanBodyBones bone)
        {
            Vector3 foot = animator.GetBoneTransform(bone).position;
            foot.y = ground + ankle;
            animator.SetIKPositionWeight(goal, 1f);
            animator.SetIKPosition(goal, foot);
            animator.SetIKRotationWeight(goal, 0.9f);
            animator.SetIKRotation(goal, Quaternion.LookRotation(transform.forward));
        }
    }
}
