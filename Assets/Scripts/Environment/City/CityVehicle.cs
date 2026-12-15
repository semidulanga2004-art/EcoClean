using UnityEngine;

namespace EcoClean.Environment
{
    // Data, wheels and audio of one vehicle. CityTraffic drives it along its lane.
    // Models face +X, with their length along X and the kerb side on +Z.
    public sealed class CityVehicle : MonoBehaviour
    {
        [SerializeField, Min(0)] private int lane;
        [Tooltip("Start distance along the lane. Negative values are before the junction.")]
        [SerializeField] private float startS = -40f;
        [SerializeField, Min(1f)] private float length = 4.4f;
        [Tooltip("Buses pause at their lane's bus stop.")]
        [SerializeField] private bool isBus;
        [SerializeField] private AudioSource engine;
        [SerializeField] private AudioSource tyres;
        [SerializeField] private Vector2 enginePitch = new Vector2(0.7f, 1.6f);
        [Tooltip("Wheel pivots; each rotates about its local Z axis (the axle).")]
        [SerializeField] private Transform[] wheels;
        [SerializeField, Min(0.1f)] private float wheelRadius = 0.38f;

        public int Lane => lane;
        public float StartS => startS;
        public float Length => length;
        public bool IsBus => isBus;

        public float S { get; set; }
        public float Speed { get; set; }
        public float Dwell { get; set; }
        public bool Served { get; set; }
        public bool Visible { get; private set; } = true;

        private float pitchJitter = 1f;

        private void Awake()
        {
            // Desynchronise the shared engine loops so a street full of cars does not drone in unison.
            pitchJitter = Random.Range(0.9f, 1.1f);
            foreach (AudioSource a in new[] { engine, tyres })
                if (a != null && a.clip != null) a.time = Random.Range(0f, a.clip.length);
        }

        public void Show(bool visible)
        {
            Visible = visible;
            gameObject.SetActive(visible);
        }

        public void Animate(float maxSpeed, float dt)
        {
            float degrees = -Speed * dt / wheelRadius * Mathf.Rad2Deg;
            foreach (Transform w in wheels) w.Rotate(0f, 0f, degrees, Space.Self);

            float t = Mathf.Clamp01(Speed / maxSpeed);
            float surface = CityAudioZones.Surface;
            if (engine != null)
            {
                engine.pitch = Mathf.Lerp(enginePitch.x, enginePitch.y, t) * pitchJitter;
                engine.volume = Mathf.Lerp(0.06f, 0.22f, t) * surface;
            }

            if (tyres != null)
            {
                tyres.pitch = Mathf.Lerp(0.8f, 1.3f, t);
                tyres.volume = t * t * 0.35f * surface;
            }
        }
    }
}
