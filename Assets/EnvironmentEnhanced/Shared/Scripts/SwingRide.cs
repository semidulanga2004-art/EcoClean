using UnityEngine;

namespace EcoClean.Environment.Enhanced
{
    // A swing that swings. The rider's pumping legs follow the phase of the swing.
    public sealed class SwingRide : MonoBehaviour
    {
        [SerializeField] private Animator rider;
        [SerializeField, Range(0f, 50f)] private float angle = 30f;
        [SerializeField, Min(0.5f)] private float period = 2.7f;
        [SerializeField] private float start;

        private static readonly int Phase = Animator.StringToHash("Phase");
        private Quaternion rest;

        private void Awake()
        {
            rest = transform.localRotation;
            if (rider != null) rider.Play("Swing");
        }

        private void Update()
        {
            float phase = Mathf.Repeat(Time.time / period + start, 1f);
            // Local X is the hanging axis; phase 0 is furthest back, a half furthest forward.
            float now = angle * (0.88f + 0.12f * Mathf.Sin(Time.time * 0.21f)) * Mathf.Cos(phase * Mathf.PI * 2f);
            transform.localRotation = rest * Quaternion.Euler(now, 0f, 0f);
            if (rider != null) rider.SetFloat(Phase, phase);
        }
    }
}
