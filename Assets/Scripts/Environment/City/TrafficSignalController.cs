using UnityEngine;

namespace EcoClean.Environment
{
    public enum RoadAxis { X, Z }
    public enum SignalState { Red, Yellow, Green }

    // Four-way junction timing: X green, X yellow, all red, Z green, Z yellow, all red.
    // Signal heads register themselves (TrafficLightHead), so lights can be added or moved without touching this component.
    public sealed class TrafficSignalController : MonoBehaviour
    {
        [SerializeField, Min(1f)] private float greenSeconds = 7f;
        [SerializeField, Min(0.5f)] private float yellowSeconds = 2f;
        [SerializeField, Min(0.5f)] private float allRedSeconds = 3f;
        [Tooltip("A pedestrian may only start crossing when at least this many seconds of red remain.")]
        [SerializeField, Min(1f)] private float crossingSeconds = 6f;
        [SerializeField] private AudioSource walkBeep;
        [SerializeField, Range(0f, 1f)] private float beepVolume = 0.35f;

        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly Color Dim = new Color(0.1f, 0.1f, 0.1f, 1f);
        private static readonly Color RedOn = new Color(1f, 0.15f, 0.12f, 1f);
        private static readonly Color YellowOn = new Color(1f, 0.78f, 0.1f, 1f);
        private static readonly Color GreenOn = new Color(0.2f, 0.9f, 0.3f, 1f);

        private TrafficLightHead[] heads;
        private MaterialPropertyBlock block;
        private int phase;
        private float timer;
        private int appliedPhase = -1;

        private void Awake()
        {
            block = new MaterialPropertyBlock();
            heads = FindObjectsByType<TrafficLightHead>(FindObjectsSortMode.None);
        }

        private void Update()
        {
            timer += Time.deltaTime;
            while (timer >= Duration(phase))
            {
                timer -= Duration(phase);
                phase = (phase + 1) % 6;
            }

            if (walkBeep != null) walkBeep.volume = beepVolume * CityAudioZones.Surface;

            if (phase != appliedPhase)
            {
                appliedPhase = phase;
                Apply();
            }
        }

        public SignalState GetState(RoadAxis axis)
        {
            int green = axis == RoadAxis.X ? 0 : 3;
            if (phase == green) return SignalState.Green;
            if (phase == green + 1) return SignalState.Yellow;
            return SignalState.Red;
        }

        public float SecondsUntilGreen(RoadAxis axis)
        {
            if (GetState(axis) == SignalState.Green) return 0f;
            int target = axis == RoadAxis.X ? 0 : 3;
            float t = Duration(phase) - timer;
            for (int i = (phase + 1) % 6; i != target; i = (i + 1) % 6) t += Duration(i);
            return t;
        }

        // Pedestrians cross the road whose vehicle traffic is stopped, with enough red left to finish.
        public bool CrossingAllowed(RoadAxis axis)
        {
            return GetState(axis) == SignalState.Red && SecondsUntilGreen(axis) > crossingSeconds;
        }

        private float Duration(int p)
        {
            return p % 3 == 0 ? greenSeconds : p % 3 == 1 ? yellowSeconds : allRedSeconds;
        }

        private void Apply()
        {
            bool anyWalk = false;
            foreach (TrafficLightHead head in heads)
            {
                SignalState state = GetState(head.Axis);
                Paint(head.Red, state == SignalState.Red ? RedOn : Dim);
                Paint(head.Yellow, state == SignalState.Yellow ? YellowOn : Dim);
                Paint(head.Green, state == SignalState.Green ? GreenOn : Dim);

                bool walk = CrossingAllowed(head.CrossesRoad);
                anyWalk |= walk;
                Paint(head.PedStop, walk ? Dim : RedOn);
                Paint(head.PedWalk, walk ? GreenOn : Dim);
            }

            if (walkBeep == null) return;
            if (anyWalk && !walkBeep.isPlaying) walkBeep.Play();
            else if (!anyWalk && walkBeep.isPlaying) walkBeep.Stop();
        }

        private void Paint(Renderer lamp, Color color)
        {
            if (lamp == null) return;
            lamp.GetPropertyBlock(block);
            block.SetColor(BaseColor, color);
            lamp.SetPropertyBlock(block);
        }
    }
}
