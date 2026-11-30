using UnityEngine;

public class SortingBin : MonoBehaviour
{
    public WasteCategory acceptsCategory;
    public ParkArea area = ParkArea.Area1;

    private void OnMouseDown()
    {
        if (SortingManager.Instance != null) SortingManager.Instance.TrySort(this);
    }
}
