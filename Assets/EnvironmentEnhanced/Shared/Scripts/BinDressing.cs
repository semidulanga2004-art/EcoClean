using TMPro;
using UnityEngine;
using UnityEngine.AI;

namespace EcoClean.Environment.Enhanced
{
    // Gives the sorting bins their designed look. The game creates the bins when the level starts, as plain cylinders;
    // this waits for them, hides the plain shape and its loose lettering, and hangs the model on the same object.
    // Position, size, collider, category and sorting stay the game's.
    public sealed class BinDressing : MonoBehaviour
    {
        [Tooltip("Models in the order plastic, paper, organic. Origin in the middle of the old cylinder, name on the front (+Z) and back.")]
        [SerializeField] private GameObject plastic, paper, organic;
        [Tooltip("Side the front looks to, as a compass angle. The back carries the same name.")]
        [SerializeField] private float facing = 180f;
        [Tooltip("Optional: one angle for each sector of the City, in order.")]
        [SerializeField] private float[] facingBySector;
        [SerializeField, Min(1f)] private float giveUpAfter = 20f;

        private void Update()
        {
            SortingBin[] bins = FindObjectsByType<SortingBin>(FindObjectsSortMode.None);
            if (bins.Length == 0 && Time.timeSinceLevelLoad < giveUpAfter) return;
            foreach (SortingBin bin in bins) Dress(bin);
            enabled = false;
        }

        private void Dress(SortingBin bin)
        {
            if (!bin.TryGetComponent(out MeshRenderer plain)) return;
            plain.enabled = false;
            foreach (TMP_Text label in bin.GetComponentsInChildren<TMP_Text>()) label.enabled = false;
            GameObject model = bin.acceptsCategory == WasteCategory.Plastic ? plastic : bin.acceptsCategory == WasteCategory.Paper ? paper : organic;
            GameObject look = Instantiate(model, bin.transform);
            // The cylinder is stretched unevenly; undo that for the model.
            Vector3 s = bin.transform.lossyScale;
            look.transform.localScale = new Vector3(1f / s.x, 1f / s.y, 1f / s.z);
            look.transform.position = bin.transform.position;
            float yaw = facingBySector != null && bin.cityZone >= 0 && bin.cityZone < facingBySector.Length ? facingBySector[bin.cityZone] : facing;
            look.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            // People walk around it.
            var block = new GameObject("Bin on the walkable ground").AddComponent<NavMeshObstacle>();
            block.transform.SetParent(transform, false);
            block.transform.position = bin.transform.position;
            block.shape = NavMeshObstacleShape.Capsule;
            block.radius = 0.55f;
            block.height = 1.4f;
            block.carving = true;
        }
    }
}
