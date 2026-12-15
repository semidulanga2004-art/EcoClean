using UnityEngine;

namespace EcoClean.Environment
{
    // Keeps a fixed-volume AudioSource audible only in its own zone (street or underground station).
    [RequireComponent(typeof(AudioSource))]
    public sealed class ZonedAudio : MonoBehaviour
    {
        public enum Zone { Surface, Underground }

        [SerializeField] private Zone zone;
        [SerializeField, Range(0f, 1f)] private float volume = 0.5f;

        private AudioSource source;

        private void Awake()
        {
            source = GetComponent<AudioSource>();
        }

        private void Update()
        {
            float weight = zone == Zone.Surface ? CityAudioZones.Surface : CityAudioZones.Underground;
            source.volume = volume * weight;
        }
    }
}
