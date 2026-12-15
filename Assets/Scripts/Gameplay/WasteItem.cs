using UnityEngine;

public class WasteItem : MonoBehaviour
{
    public WasteCategory category;
    public ParkArea area = ParkArea.Area1;
    [Tooltip("Beach cleanup zone, from 0 to 2. Ignored in the Park.")]
    public int beachZone;

    private void OnMouseDown()
    {
        if (SortingManager.Instance != null) SortingManager.Instance.SelectWaste(this);
    }
}
