using UnityEngine;

/// <summary>Clickable match-three restoration station for one Beach zone.</summary>
public sealed class BeachZoneStation : MonoBehaviour
{
    public BeachZoneManager manager;
    public int zoneIndex;

    private void OnMouseDown()
    {
        if (manager != null) manager.OpenPuzzle(zoneIndex);
    }
}
