using UnityEngine;

namespace EcoClean.Environment
{
    // Train that arrives at the platform, waits with an announcement chime, then leaves through the tunnel.
    // Positions are X values in the parent's local space (the track runs along X).
    public sealed class SubwayTrain : MonoBehaviour
    {
        [SerializeField] private float startX = 70f;
        [SerializeField] private float stopX = 17f;
        [SerializeField] private float endX = -40f;
        [SerializeField, Min(1f)] private float cruiseSpeed = 14f;
        [SerializeField, Min(1f)] private float brakeDistance = 30f;
        [SerializeField, Min(0f)] private float dwellSeconds = 9f;
        [SerializeField, Min(0f)] private float gapSeconds = 8f;
        [SerializeField] private AudioSource rumble;
        [SerializeField] private AudioSource chime;

        private enum Phase { Arriving, Dwelling, Leaving, Away }

        private Phase phase = Phase.Away;
        private float timer = 2f;
        private float x;
        private float speed;
        private Vector3 local;

        private void Awake()
        {
            local = transform.localPosition;
            SetX(startX);
            gameObject.SetActive(true);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            switch (phase)
            {
                case Phase.Away:
                    timer -= dt;
                    SetVisible(false);
                    if (timer <= 0f)
                    {
                        x = startX;
                        speed = cruiseSpeed;
                        SetVisible(true);
                        phase = Phase.Arriving;
                    }
                    break;

                case Phase.Arriving:
                    float remaining = x - stopX;
                    float target = Mathf.Lerp(0.8f, cruiseSpeed, Mathf.Clamp01(remaining / brakeDistance));
                    speed = Mathf.MoveTowards(speed, target, 12f * dt);
                    x -= speed * dt;
                    if (x <= stopX + 0.05f)
                    {
                        x = stopX;
                        speed = 0f;
                        timer = dwellSeconds;
                        phase = Phase.Dwelling;
                        if (chime != null) chime.Play();
                    }
                    break;

                case Phase.Dwelling:
                    timer -= dt;
                    if (timer <= 0f) phase = Phase.Leaving;
                    break;

                case Phase.Leaving:
                    speed = Mathf.MoveTowards(speed, cruiseSpeed, 3f * dt);
                    x -= speed * dt;
                    if (x <= endX)
                    {
                        phase = Phase.Away;
                        timer = gapSeconds;
                    }
                    break;
            }

            SetX(x);
            if (rumble != null)
            {
                float moving = Mathf.Clamp01(speed / cruiseSpeed);
                rumble.volume = Mathf.Lerp(0.15f, 0.8f, moving) * (phase == Phase.Away ? 0f : 1f);
                rumble.pitch = Mathf.Lerp(0.8f, 1.2f, moving);
            }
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
