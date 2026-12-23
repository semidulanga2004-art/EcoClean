using UnityEngine;

namespace EcoClean.Environment.Enhanced
{
    // Tells whether somebody may appear or disappear at a place without the player noticing.
    public static class OutOfSight
    {
        public static bool At(Vector3 place, float farEnough)
        {
            Camera camera = Camera.main;
            if (camera == null) return true;
            Vector3 to = place + Vector3.up - camera.transform.position;
            if (to.magnitude > farEnough) return true;
            if (to.magnitude < 6f) return false;
            Vector3 v = camera.WorldToViewportPoint(place + Vector3.up);
            return v.z < 0f || v.x < -0.1f || v.x > 1.1f;
        }

        public static void Show(GameObject person, bool visible)
        {
            foreach (Renderer r in person.GetComponentsInChildren<Renderer>(true)) r.enabled = visible;
        }
    }
}
