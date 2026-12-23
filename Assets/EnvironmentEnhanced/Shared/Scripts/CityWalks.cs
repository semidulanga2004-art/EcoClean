using UnityEngine;

namespace EcoClean.Environment.Enhanced
{
    // Places people walk between in the city: shop doorways and shop windows. Shared by all pedestrians.
    // The junction of the two roads is at the origin; a block is one quarter around it.
    public sealed class CityWalks : MonoBehaviour
    {
        [Tooltip("Points in the doorways at the shop front, looking out to the street.")]
        [SerializeField] private Transform[] doors;
        [Tooltip("Points in front of shop windows, looking at the window.")]
        [SerializeField] private Transform[] windows;
        [SerializeField] private float kerb = 4.95f;
        [SerializeField] private float height = 0.13f;

        private float[] doorFree, windowFree;

        public float Kerb => kerb;
        public float Height => height;

        private void Awake()
        {
            doorFree = new float[doors.Length];
            windowFree = new float[windows.Length];
        }

        public static Vector2Int Block(Vector3 p) => new Vector2Int(p.x > 0f ? 1 : -1, p.z > 0f ? 1 : -1);
        public Vector3 Outside(int door) => doors[door].position + doors[door].forward * 0.75f;
        public Vector3 Inside(int door) => doors[door].position - doors[door].forward * 0.55f;

        // A door in another block, and not one that somebody has just been sent to.
        public int RandomDoor(int from)
        {
            int best = 0;
            float score = float.MinValue;
            for (int i = 0; i < 8; i++)
            {
                int d = Random.Range(0, doors.Length);
                float s = Random.value * 4f + Mathf.Min(0f, Time.time - doorFree[d]);
                if (from >= 0 && (d == from || Block(doors[d].position) == Block(doors[from].position))) s -= 100f;
                if (s <= score) continue;
                score = s;
                best = d;
            }
            doorFree[best] = Time.time + 6f;
            return best;
        }

        // A free shop window in this block.
        public bool Window(Vector2Int block, int not, int nor, out Vector3 at, out Vector3 look)
        {
            for (int i = 0; i < 8; i++)
            {
                int w = Random.Range(0, windows.Length);
                if (Block(windows[w].position) != block || Time.time < windowFree[w]) continue;
                windowFree[w] = Time.time + 45f;
                at = windows[w].position;
                look = windows[w].forward;
                return true;
            }
            at = look = default;
            return false;
        }
    }
}
