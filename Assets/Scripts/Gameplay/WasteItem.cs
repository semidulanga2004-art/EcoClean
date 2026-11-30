using UnityEngine;

public class WasteItem : MonoBehaviour
{
    public WasteCategory category;
    public ParkArea area = ParkArea.Area1;

    private void OnMouseDown()
    {
        if (SortingManager.Instance != null) SortingManager.Instance.SelectWaste(this);
    }
}
