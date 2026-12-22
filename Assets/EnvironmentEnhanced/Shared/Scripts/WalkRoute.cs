using UnityEngine;

namespace EcoClean.Environment.Enhanced
{
    // A closed walking route. Its child objects, in order, are the corner points.
    public sealed class WalkRoute : MonoBehaviour
    {
        public int Count => transform.childCount;

        public int Wrap(int index) => (index % Count + Count) % Count;

        // Point of the route, moved sideways so people going opposite ways keep to their own side.
        public Vector3 Point(int index, int direction, float sideways)
        {
            Vector3 here = transform.GetChild(Wrap(index)).position;
            Vector3 along = transform.GetChild(Wrap(index + direction)).position - transform.GetChild(Wrap(index - direction)).position;
            along.y = 0f;
            return here + Vector3.Cross(Vector3.up, along.normalized) * sideways;
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            for (int i = 0; i < Count; i++)
                Gizmos.DrawLine(transform.GetChild(i).position, transform.GetChild(Wrap(i + 1)).position);
        }
#endif
    }
}
