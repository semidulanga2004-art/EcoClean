using UnityEngine;

namespace EcoClean.Environment.Enhanced
{
    // Butterflies that flutter from flower to flower and rest on them with slowly beating wings.
    public sealed class Butterflies : MonoBehaviour
    {
        [Tooltip("Models with two children whose names end in WingL and WingR.")]
        [SerializeField] private GameObject[] kinds;
        [SerializeField, Min(0)] private int count = 8;
        [Tooltip("Everything named Flower below this object is visited.")]
        [SerializeField] private Transform flowersRoot;
        [SerializeField] private float bloomHeight = 0.42f;

        private struct Insect
        {
            public Transform Body, Left, Right;
            public Vector3 Goal;
            public float Phase, Rest, Wander;
            public int Flower;
        }

        private Insect[] insects;
        private Vector3[] flowers;

        private void Start()
        {
            var found = new System.Collections.Generic.List<Vector3>();
            foreach (Transform t in flowersRoot.GetComponentsInChildren<Transform>())
                if (t.name == "Flower") found.Add(t.position + Vector3.up * bloomHeight * t.lossyScale.y);
            flowers = found.ToArray();
            if (flowers.Length == 0) { enabled = false; return; }
            insects = new Insect[count];
            for (int i = 0; i < count; i++)
            {
                GameObject g = Instantiate(kinds[i % kinds.Length], transform);
                var n = new Insect { Body = g.transform, Phase = Random.value * 10f, Flower = Random.Range(0, flowers.Length) };
                foreach (Transform c in g.transform)
                    if (c.name.EndsWith("WingL")) n.Left = c;
                    else if (c.name.EndsWith("WingR")) n.Right = c;
                n.Body.position = n.Goal = flowers[n.Flower];
                n.Rest = Random.Range(0f, 4f);
                insects[i] = n;
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            for (int i = 0; i < insects.Length; i++)
            {
                Insect n = insects[i];
                bool resting = n.Rest > 0f;
                n.Phase += dt * (resting ? 2.6f : 26f);
                if (resting && (n.Rest -= dt) <= 0f)
                {
                    n.Flower = Nearby(n.Flower);
                    n.Goal = flowers[n.Flower];
                }
                if (!resting)
                {
                    n.Wander += dt * 2.3f;
                    Vector3 to = n.Goal - n.Body.position;
                    float far = to.magnitude;
                    // A fluttering, never quite straight path that calms down near the flower.
                    Vector3 drift = new Vector3(Mathf.Sin(n.Wander * 1.7f + i), Mathf.Sin(n.Wander * 2.9f + i * 2f) * 0.8f + 0.25f, Mathf.Cos(n.Wander * 1.3f + i)) * Mathf.Min(0.9f, far * 0.7f);
                    Vector3 step = (to.normalized * 0.9f + drift) * dt;
                    n.Body.position += step;
                    step.y = 0f;
                    if (step.sqrMagnitude > 1e-7f) n.Body.rotation = Quaternion.Slerp(n.Body.rotation, Quaternion.LookRotation(step), 5f * dt);
                    if (far < 0.06f) n.Rest = Random.Range(2f, 7f);
                }
                float open = resting ? 38f + 34f * Mathf.Sin(n.Phase) : 58f * Mathf.Sin(n.Phase);
                n.Left.localRotation = Quaternion.Euler(0f, 0f, -open);
                n.Right.localRotation = Quaternion.Euler(0f, 0f, open);
                insects[i] = n;
            }
        }

        private int Nearby(int from)
        {
            for (int k = 0; k < 12; k++)
            {
                int pick = Random.Range(0, flowers.Length);
                if (pick != from && (flowers[pick] - flowers[from]).sqrMagnitude < 49f) return pick;
            }
            return Random.Range(0, flowers.Length);
        }
    }
}
