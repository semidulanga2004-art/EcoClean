using UnityEngine;

public class SortingBin : MonoBehaviour
{
    public WasteCategory acceptsCategory;
    public ParkArea area = ParkArea.Area1;
    [Tooltip("Beach cleanup zone, from 0 to 2. Ignored in the Park.")]
    public int beachZone;
    [Tooltip("City cleanup sector, from 0 to 2. Ignored outside City.")]
    public int cityZone;

    private void OnMouseDown()
    {
        if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "City") return;
        if (SortingManager.Instance != null) SortingManager.Instance.TrySort(this);
    }
}
