using UnityEngine;

namespace EcoClean.Environment.Enhanced
{
    // Gives every TextMesh sign below this object lettering that is hidden behind people and trees like any other paint.
    // Runs after the game has chosen the sign font.
    [DefaultExecutionOrder(500)]
    public sealed class SolidSignText : MonoBehaviour
    {
        [SerializeField] private Material material;

        private TextMesh[] signs;
        private Material[] materials;

        // For words that the game creates while it runs.
        public static void Paint(TextMesh words, Material material) => words.gameObject.AddComponent<SolidSignText>().material = material;

        private void Start()
        {
            signs = GetComponentsInChildren<TextMesh>(true);
            materials = new Material[signs.Length];
            for (int i = 0; i < signs.Length; i++) materials[i] = new Material(material);
            Apply(null);
            Font.textureRebuilt += Apply;
        }

        private void OnDestroy()
        {
            Font.textureRebuilt -= Apply;
            if (materials != null) foreach (Material m in materials) Destroy(m);
        }

        // Dynamic fonts replace their texture when new letters appear.
        private void Apply(Font rebuilt)
        {
            for (int i = 0; i < signs.Length; i++)
            {
                if (signs[i] == null || signs[i].font == null || (rebuilt != null && signs[i].font != rebuilt)) continue;
                materials[i].mainTexture = signs[i].font.material.mainTexture;
                signs[i].GetComponent<Renderer>().sharedMaterial = materials[i];
            }
        }
    }
}
