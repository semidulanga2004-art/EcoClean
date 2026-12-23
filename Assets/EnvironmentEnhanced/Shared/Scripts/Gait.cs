using System;
using UnityEngine;

namespace EcoClean.Environment.Enhanced
{
    // Picks the animation for a walking speed and plays it at exactly the rate that keeps the feet from sliding.
    // Animator states share one float parameter, "Rate", as their speed multiplier.
    [Serializable]
    public sealed class Gait
    {
        [Tooltip("Ground speed the walk clip was made for, in metres per second.")]
        public float walkSpeed = 1f;
        [Tooltip("Ground speed of the trot clip. 0 when there is no trot.")]
        public float trotSpeed;

        private static readonly int Rate = Animator.StringToHash("Rate");
        private static readonly int Idle = Animator.StringToHash("Idle");
        private static readonly int Walk = Animator.StringToHash("Walk");
        private static readonly int Trot = Animator.StringToHash("Trot");

        private Animator animator;
        private int current;

        // fresh = false: only take over from another activity, without cutting to the idle pose.
        public void Bind(Animator target, bool fresh = true)
        {
            animator = target;
            animator.applyRootMotion = false;
            current = Idle;
            if (fresh) animator.Play(Idle, 0, UnityEngine.Random.value); // nobody moves in step
        }

        // resting: the state to use while standing still.
        public void Tick(float speed, int resting)
        {
            int next;
            if (speed < (IsResting ? 0.12f : 0.05f)) next = resting;
            else if (trotSpeed > 0f)
            {
                // Two thresholds, so the dog does not flicker between walking and trotting.
                float change = Mathf.Lerp(walkSpeed, trotSpeed, current == Trot ? 0.25f : 0.45f);
                next = speed > change ? Trot : Walk;
            }
            else next = Walk;

            if (next != current)
            {
                bool gaitChange = !IsResting && next != resting;
                current = next;
                animator.CrossFadeInFixedTime(next, gaitChange ? 0.12f : 0.25f, 0);
            }
            animator.SetFloat(Rate, IsResting ? 1f : Mathf.Clamp(speed / (current == Trot ? trotSpeed : walkSpeed), 0.35f, 1.6f));
        }

        public void Tick(float speed) => Tick(speed, Idle);

        private bool IsResting => current != Walk && current != Trot;
    }
}
