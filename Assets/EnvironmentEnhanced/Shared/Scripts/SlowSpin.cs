using UnityEngine;

namespace EcoClean.Environment.Enhanced
{
    // Turns the ring of clouds around the park very slowly, so the sky is never frozen.
    public sealed class SlowSpin : MonoBehaviour
    {
        [SerializeField] private float degreesPerMinute = 5f;

        private void Update() => transform.Rotate(0f, degreesPerMinute / 60f * Time.deltaTime, 0f, Space.World);
    }
}
