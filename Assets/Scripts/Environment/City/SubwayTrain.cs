using System;
using UnityEngine;

namespace EcoClean.Environment
{
    // One metro train running a loop: it arrives at the platform, opens its doors, waits, closes them and
    // leaves into the tunnel; out of sight it wraps round to the far tunnel and arrives again. The same
    // train always returns, with whoever is on board, so the player can ride it and get off back here.
    // Positions are X values in the parent's local space (the track runs along X); the train moves toward -X.
    public sealed class SubwayTrain : MonoBehaviour
    {
        [Serializable]
        public struct Door
        {
            public Transform leftLeaf;
            public Transform rightLeaf;
            [Tooltip("Empty marking the doorway on the platform side.")]
            public Transform bay;
        }

        [SerializeField] private float startX = 75f;
        [SerializeField] private float stopX = 14.3f;
        [SerializeField] private float endX = -45f;
        [SerializeField, Min(1f)] private float cruiseSpeed = 14f;
        [SerializeField, Min(1f)] private float brakeDistance = 34f;
        [SerializeField, Min(0f)] private float dwellSeconds = 18f;
        [SerializeField, Min(0f)] private float tunnelSeconds = 8f;
        [SerializeField, Min(0.1f)] private float doorSlide = 0.62f;
        [SerializeField, Min(0.1f)] private float doorSeconds = 1.4f;
        [SerializeField] private Door[] doors;
        [Tooltip("Interior box (train local space) that carries the player along with the train.")]
        [SerializeField] private Bounds cabin = new Bounds(new Vector3(1f, 1.6f, 0f), new Vector3(24f, 2.6f, 2.7f));
        [Tooltip("Collider along the platform edge, closed whenever the doors are not open.")]
        [SerializeField] private Collider platformBarrier;
        [Tooltip("Standing places inside the carriages for passengers who ride the train.")]
        [SerializeField] private Transform[] riderSpots;

        [Header("Audio")]
        [SerializeField] private AudioSource motor;
        [SerializeField] private AudioSource rails;
        [SerializeField] private AudioSource brake;
        [SerializeField] private AudioSource doorChime;
        [SerializeField] private AudioSource announcement;

        private enum Phase { Tunnel, Arriving, Opening, Dwelling, Closing, Leaving }

        public event Action Arriving;
        public event Action DoorsOpened;
        public event Action DoorsClosing;
        public event Action Departed;

        public Door[] Doors => doors;
        public Transform[] RiderSpots => riderSpots;
        public bool DoorsAreOpen { get; private set; }
        public float DoorsOpenSeconds { get; private set; }
        public string PhaseName => phase.ToString();
        public bool CarriesPlayer(Vector3 position) => cabin.Contains(transform.InverseTransformPoint(position));
        public bool AtPlatform => phase == Phase.Opening || phase == Phase.Dwelling || phase == Phase.Closing;

        private Phase phase = Phase.Tunnel;
        private float timer = 2f;
        private float x;
        private float speed;
        private float door;
        private Vector3[] leftClosed;
        private Vector3[] rightClosed;
        private Vector3 local;
        private CharacterController rider;

        private void Awake()
        {
            local = transform.localPosition;
            leftClosed = new Vector3[doors.Length];
            rightClosed = new Vector3[doors.Length];
            for (int i = 0; i < doors.Length; i++)
            {
                leftClosed[i] = doors[i].leftLeaf.localPosition;
                rightClosed[i] = doors[i].rightLeaf.localPosition;
            }

            x = startX;
            transform.localPosition = new Vector3(x, local.y, local.z);
        }

        // Where a door bay will be once the train has stopped at the platform.
        public Vector3 BayAtStop(int index)
        {
            Transform parent = transform.parent;
            Vector3 shift = new Vector3(stopX - x, 0f, 0f);
            return doors[index].bay.position + (parent != null ? parent.TransformVector(shift) : shift);
        }

        private void Update()
        {
            // Capped so a frame hitch never makes the train jump through people or the player.
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            float before = x;
            switch (phase)
            {
                case Phase.Tunnel:
                    timer -= dt;
                    if (timer <= 0f)
                    {
                        // Out of sight in the far tunnel: wrap round to the arrival side (riders come along below).
                        x = startX;
                        speed = cruiseSpeed;
                        phase = Phase.Arriving;
                        if (announcement != null) announcement.Play();
                        Arriving?.Invoke();
                    }
                    break;

                case Phase.Arriving:
                    float remaining = x - stopX;
                    float target = Mathf.Lerp(0.6f, cruiseSpeed, Mathf.Clamp01(remaining / brakeDistance));
                    if (remaining < brakeDistance && brake != null && !brake.isPlaying && speed > 2f) brake.Play();
                    speed = Mathf.MoveTowards(speed, target, 6f * dt);
                    x -= speed * dt;
                    if (x <= stopX + 0.03f)
                    {
                        x = stopX;
                        speed = 0f;
                        phase = Phase.Opening;
                        timer = 0f;
                        if (doorChime != null) doorChime.Play();
                    }
                    break;

                case Phase.Opening:
                    timer += dt;
                    door = Mathf.Clamp01(timer / doorSeconds);
                    if (door >= 1f)
                    {
                        DoorsAreOpen = true;
                        DoorsOpenSeconds = 0f;
                        timer = dwellSeconds;
                        phase = Phase.Dwelling;
                        DoorsOpened?.Invoke();
                    }
                    break;

                case Phase.Dwelling:
                    timer -= dt;
                    DoorsOpenSeconds += dt;
                    if (timer <= 0f)
                    {
                        DoorsAreOpen = false;
                        phase = Phase.Closing;
                        timer = 0f;
                        DoorsClosing?.Invoke();
                        if (doorChime != null) doorChime.Play();
                    }
                    break;

                case Phase.Closing:
                    timer += dt;
                    door = 1f - Mathf.Clamp01(timer / doorSeconds);
                    if (door <= 0f)
                    {
                        phase = Phase.Leaving;
                        Departed?.Invoke();
                    }
                    break;

                case Phase.Leaving:
                    speed = Mathf.MoveTowards(speed, cruiseSpeed, 2.5f * dt);
                    x -= speed * dt;
                    if (x <= endX)
                    {
                        x = endX;
                        phase = Phase.Tunnel;
                        timer = tunnelSeconds;
                        speed = 0f;
                    }
                    break;
            }

            transform.localPosition = new Vector3(x, local.y, local.z);
            if (!Mathf.Approximately(before, x)) CarryRider(x - before);
            if (platformBarrier != null) platformBarrier.enabled = !AtPlatform;
            ApplyDoors();
            ApplyAudio();
        }

        // Moves the player with the train while they stand inside it.
        private void CarryRider(float deltaX)
        {
            if (rider == null)
            {
                PlayerMovement pm = FindFirstObjectByType<PlayerMovement>();
                if (pm != null) rider = pm.GetComponent<CharacterController>();
                if (rider == null) return;
            }

            Transform parent = transform.parent;
            Vector3 worldDelta = parent != null ? parent.TransformVector(new Vector3(deltaX, 0f, 0f)) : new Vector3(deltaX, 0f, 0f);
            // Test against where the player stood relative to the train before this move.
            Vector3 trainLocal = transform.InverseTransformPoint(rider.transform.position + worldDelta);
            if (!cabin.Contains(trainLocal)) return;

            bool wasEnabled = rider.enabled;
            rider.enabled = false;
            rider.transform.position += worldDelta;
            rider.enabled = wasEnabled;
        }

        private void ApplyDoors()
        {
            float open = Mathf.SmoothStep(0f, 1f, door) * doorSlide;
            for (int i = 0; i < doors.Length; i++)
            {
                doors[i].leftLeaf.localPosition = leftClosed[i] + new Vector3(-open, 0f, 0f);
                doors[i].rightLeaf.localPosition = rightClosed[i] + new Vector3(open, 0f, 0f);
            }
        }

        private void ApplyAudio()
        {
            float under = CityAudioZones.Underground;
            float moving = Mathf.Clamp01(speed / cruiseSpeed);
            bool away = phase == Phase.Tunnel;
            if (motor != null)
            {
                motor.pitch = Mathf.Lerp(0.6f, 1.5f, moving);
                motor.volume = away ? 0f : Mathf.Lerp(0.08f, 0.5f, moving) * under;
            }

            if (rails != null)
            {
                rails.pitch = Mathf.Lerp(0.5f, 1.4f, moving);
                rails.volume = away ? 0f : moving * 0.6f * under;
            }

            if (brake != null) brake.volume = 0.35f * under;
            if (doorChime != null) doorChime.volume = 0.6f * under;
            if (announcement != null) announcement.volume = 0.6f * under;
        }
    }
}
