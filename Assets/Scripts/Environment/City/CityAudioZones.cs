using UnityEngine;

namespace EcoClean.Environment
{
    // Decides how much of the street and of the metro station the listener can hear, from the listener height.
    // On the street (y near 0) only Surface is audible; in the station (y about -6) only Underground is audible;
    // on the stairs the two blend. Dynamic sources multiply their own volume by these weights.
    public sealed class CityAudioZones : MonoBehaviour
    {
        [Tooltip("Listener height at which the street starts to fade out.")]
        [SerializeField] private float fadeStartY = -0.3f;
        [Tooltip("Listener height at which the street is silent and the station is fully audible.")]
        [SerializeField] private float fadeEndY = -5.5f;

        private AudioListener listener;

        public static float Surface { get; private set; } = 1f;
        public static float Underground { get; private set; }

        private void Update()
        {
            if (listener == null) listener = FindFirstObjectByType<AudioListener>();
            if (listener == null) return;

            float depth = Mathf.InverseLerp(fadeStartY, fadeEndY, listener.transform.position.y);
            Surface = 1f - depth;
            Underground = depth;
        }

        private void OnDisable()
        {
            Surface = 1f;
            Underground = 0f;
        }
    }
}
