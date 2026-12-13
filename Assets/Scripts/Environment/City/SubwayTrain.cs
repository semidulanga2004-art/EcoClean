using System;
using UnityEngine;

namespace EcoClean.Environment
{
    // Train that arrives at the platform with brake squeal, opens its doors, waits, closes them and leaves.
    // Positions are X values in the parent's local space (the track runs along X); the train moves toward -X.
    // All sounds belong to the underground zone.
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
        [SerializeField, Min(0f)] private float dwellSeconds = 16f;
        [SerializeField, Min(0f)] private float gapSeconds = 8f;
        [SerializeField, Min(0.1f)] private float doorSlide = 0.62f;
        [SerializeField, Min(0.1f)] private float doorSeconds = 1.4f;
        [SerializeField] private Door[] doors;

        [Header("Audio")]
        [SerializeField] private AudioSource motor;
        [SerializeField] private AudioSource rails;
        [SerializeField] private AudioSource brake;
        [SerializeField] private AudioSource doorChime;
        [SerializeField] private AudioSource announcement;

        private enum Phase { Away, Arriving, Opening, Dwelling, Closing, Leaving }

        public event Action Arriving;
        public event Action DoorsOpened;

        public Door[] Doors => doors;
        public bool DoorsAreOpen { get; private set; }

        private Phase phase = Phase.Away;
        private float timer = 3f;
        private float x;
        private float speed;
        private float door;
        private Vector3[] leftClosed;
        private Vector3[] rightClosed;
        private Vector3 local;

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

            SetX(startX);
            SetVisible(false);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            switch (phase)
            {
                case Phase.Away:
                    timer -= dt;
                    if (timer <= 0f)
                    {
                        x = startX;
                        speed = cruiseSpeed;
                        SetVisible(true);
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
                        timer = dwellSeconds;
                        phase = Phase.Dwelling;
                        DoorsOpened?.Invoke();
                    }
                    break;

                case Phase.Dwelling:
                    timer -= dt;
                    if (timer <= 0f)
                    {
                        DoorsAreOpen = false;
                        phase = Phase.Closing;
                        timer = 0f;
                        if (doorChime != null) doorChime.Play();
                    }
                    break;

                case Phase.Closing:
                    timer += dt;
                    door = 1f - Mathf.Clamp01(timer / doorSeconds);
                    if (door <= 0f) phase = Phase.Leaving;
                    break;

                case Phase.Leaving:
                    speed = Mathf.MoveTowards(speed, cruiseSpeed, 2.5f * dt);
                    x -= speed * dt;
                    if (x <= endX)
                    {
                        SetVisible(false);
                        phase = Phase.Away;
                        timer = gapSeconds;
                        speed = 0f;
                    }
                    break;
            }

            SetX(x);
            ApplyDoors();
            ApplyAudio();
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
            bool away = phase == Phase.Away;
            if (motor != null)
            {
                motor.pitch = Mathf.Lerp(0.6f, 1.5f, moving);
                motor.volume = away ? 0f : Mathf.Lerp(0.12f, 0.7f, moving) * under;
            }

            if (rails != null)
            {
                rails.pitch = Mathf.Lerp(0.5f, 1.4f, moving);
                rails.volume = away ? 0f : moving * 0.7f * under;
            }

            if (brake != null) brake.volume = 0.55f * under;
            if (doorChime != null) doorChime.volume = 0.7f * under;
            if (announcement != null) announcement.volume = 0.6f * under;
        }

        private void SetX(float value)
        {
            x = value;
            transform.localPosition = new Vector3(x, local.y, local.z);
        }

        private void SetVisible(bool visible)
        {
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true)) r.enabled = visible;
            foreach (Collider c in GetComponentsInChildren<Collider>(true)) c.enabled = visible;
        }
    }
}
