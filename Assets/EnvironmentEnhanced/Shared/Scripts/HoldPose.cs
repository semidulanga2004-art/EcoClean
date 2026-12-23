using UnityEngine;

namespace EcoClean.Environment.Enhanced
{
    // Somebody who stays in one looping activity, such as sunbathing or watching the sea.
    // With several activities they change from one to the next after a while.
    [RequireComponent(typeof(Animator))]
    public sealed class HoldPose : MonoBehaviour
    {
        [SerializeField] private string[] activities = { "Idle" };
        [SerializeField] private Vector2 length = new Vector2(6f, 14f);

        private Animator animator;
        private int current;
        private float change;

        private void Start()
        {
            animator = GetComponent<Animator>();
            current = Random.Range(0, activities.Length);
            animator.Play(activities[current], 0, Random.value);
            change = Time.time + Random.Range(length.x, length.y);
        }

        private void Update()
        {
            if (activities.Length < 2 || Time.time < change) return;
            current = (current + Random.Range(1, activities.Length)) % activities.Length;
            animator.CrossFadeInFixedTime(activities[current], 0.45f);
            change = Time.time + Random.Range(length.x, length.y);
        }
    }
}
