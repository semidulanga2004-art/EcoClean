using UnityEngine;

namespace EcoClean.Environment
{
    // Data and audio of one vehicle. CityTraffic drives it along its lane.
    // Models face +X, with their length along X.
    public sealed class CityVehicle : MonoBehaviour
    {
        [SerializeField, Min(0)] private int lane;
        [Tooltip("Start distance along the lane. Negative values are before the junction.")]
        [SerializeField] private float startS = -40f;
        [SerializeField, Min(1f)] private float length = 3.4f;
        [Tooltip("Buses pause at their lane's bus stop.")]
        [SerializeField] private bool isBus;
        [SerializeField] private AudioSource engine;
        [SerializeField] private Vector2 enginePitch = new Vector2(0.75f, 1.5f);

        public int Lane => lane;
        public float StartS => startS;
        public float Length => length;
        public bool IsBus => isBus;

        public float S { get; set; }
        public float Speed { get; set; }
        public float Dwell { get; set; }
        public bool Served { get; set; }
        public bool Visible { get; private set; } = true;

        public void Show(bool visible)
        {
            Visible = visible;
            gameObject.SetActive(visible);
        }

        public void UpdateEngine(float maxSpeed)
        {
            if (engine == null) return;
            float t = Mathf.Clamp01(Speed / maxSpeed);
            engine.pitch = Mathf.Lerp(enginePitch.x, enginePitch.y, t);
            engine.volume = Mathf.Lerp(0.12f, 0.35f, t);
        }
    }
}
