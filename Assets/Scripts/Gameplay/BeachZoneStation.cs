using UnityEngine;

/// <summary>Clickable match-three restoration station for one Beach zone.</summary>
public sealed class BeachZoneStation : MonoBehaviour
{
    public BeachZoneManager manager;
    public int zoneIndex;

    private void OnMouseDown()
    {
        if (SortingManager.Instance && SortingManager.Instance.InteractionBlocked) return;
        if (UnityEngine.EventSystems.EventSystem.current &&
            UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject()) return;
        if (manager != null) manager.OpenPuzzle(zoneIndex);
    }
}
