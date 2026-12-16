using System.Collections.Generic;
using UnityEngine;

namespace EcoClean.Environment
{
    // Fades tree leaves that sit between the camera and the player (or around the camera),
    // so the player stays visible when walking under or behind trees.
    public sealed class FoliageFader : MonoBehaviour
    {
        [SerializeField, Range(0f, 1f)] private float fadedAlpha = 0.22f;
        [SerializeField, Min(0f)] private float viewPadding = 0.35f;
        [SerializeField, Min(0f)] private float targetHeight = 1.2f;

        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        private sealed class Group
        {
            public Renderer[] Leaves;
            public Material[] Opaque;
            public Material[] Faded;
            public Bounds Bounds;
            public bool IsFaded;
        }

        private readonly List<Group> groups = new List<Group>();
        private readonly Dictionary<Material, Material> fadedCache = new Dictionary<Material, Material>();
        private Transform player;
        private Camera view;

        private void Start()
        {
            foreach (FoliageFadeGroup g in FindObjectsByType<FoliageFadeGroup>(FindObjectsSortMode.None))
            {
                Renderer[] leaves = g.Leaves;
                if (leaves == null || leaves.Length == 0) continue;
                Group group = new Group { Leaves = leaves, Opaque = new Material[leaves.Length], Faded = new Material[leaves.Length] };
                group.Bounds = leaves[0].bounds;
                for (int i = 0; i < leaves.Length; i++)
                {
                    group.Opaque[i] = leaves[i].sharedMaterial;
                    group.Faded[i] = FadedVersion(leaves[i].sharedMaterial);
                    group.Bounds.Encapsulate(leaves[i].bounds);
                }
                group.Bounds.Expand(viewPadding * 2f);
                groups.Add(group);
            }
        }

        private void LateUpdate()
        {
            if (player == null)
            {
                PlayerMovement pm = FindFirstObjectByType<PlayerMovement>();
                if (pm == null) return;
                player = pm.transform;
            }

            if (view == null) view = Camera.main;
            if (view == null) return;

            Vector3 eye = view.transform.position;
            Vector3 focus = player.position + Vector3.up * targetHeight;
            Vector3 toFocus = focus - eye;
            float length = toFocus.magnitude;
            Ray ray = new Ray(eye, length > 0.001f ? toFocus / length : view.transform.forward);

            foreach (Group g in groups)
            {
                bool block = g.Bounds.Contains(eye) ||
                             (g.Bounds.IntersectRay(ray, out float hit) && hit < length);
                if (block == g.IsFaded) continue;
                g.IsFaded = block;
                for (int i = 0; i < g.Leaves.Length; i++)
                    g.Leaves[i].sharedMaterial = block ? g.Faded[i] : g.Opaque[i];
            }
        }

        private Material FadedVersion(Material opaque)
        {
            if (fadedCache.TryGetValue(opaque, out Material faded)) return faded;
            faded = new Material(opaque) { name = opaque.name + " (faded)" };
            faded.SetFloat("_Surface", 1f);
            faded.SetFloat("_Blend", 0f);
            faded.SetOverrideTag("RenderType", "Transparent");
            faded.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            faded.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            faded.SetInt("_ZWrite", 0);
            faded.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            faded.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            Color c = faded.GetColor(BaseColor);
            c.a = fadedAlpha;
            faded.SetColor(BaseColor, c);
            fadedCache[opaque] = faded;
            return faded;
        }

        private void OnDestroy()
        {
            foreach (Material m in fadedCache.Values) Destroy(m);
        }
    }
}
