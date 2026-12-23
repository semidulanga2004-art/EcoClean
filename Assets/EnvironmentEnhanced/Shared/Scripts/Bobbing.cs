using UnityEngine;

namespace EcoClean.Environment.Enhanced
{
    // Rocks a moored boat or buoy on the water.
    public sealed class Bobbing : MonoBehaviour
    {
        [SerializeField] private float height = 0.07f;
        [SerializeField] private float tilt = 2.2f;
        [SerializeField] private float speed = 1f;

        private Vector3 rest;
        private Quaternion level;
        private float phase;

        private void Start()
        {
            rest = transform.localPosition;
            level = transform.localRotation;
            phase = transform.position.x * 0.37f + transform.position.z * 0.21f;
        }

        private void Update()
        {
            float t = Time.time * speed + phase;
            transform.localPosition = rest + Vector3.up * (Mathf.Sin(t * 1.15f) * height);
            transform.localRotation = level * Quaternion.Euler(Mathf.Sin(t * 0.9f) * tilt * 0.6f, Mathf.Sin(t * 0.23f) * tilt, Mathf.Sin(t * 1.05f + 0.6f) * tilt);
        }
    }
}
