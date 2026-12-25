using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Tracks the three Beach cleanup zones and their independent restoration puzzles.</summary>
public sealed class BeachZoneManager : MonoBehaviour
{
    private const int ZoneCount = BeachLevelBootstrap.ZoneCount;
    private readonly int[] sorted = new int[ZoneCount];
    private readonly int[] totals = new int[ZoneCount];
    private readonly GameObject[] stations = new GameObject[ZoneCount];
    private readonly Renderer[] markers = new Renderer[ZoneCount];
    private readonly TextMesh[] labels = new TextMesh[ZoneCount];
    private Vector3[] zoneCenters;
    private EcoMatch3Puzzle puzzle;
    private PlayerMovement player;
    private TMP_Text dayPhaseText;
    private int activeZone = -1;
    private readonly bool[] restored = new bool[ZoneCount];
    public bool IsReplay { get; private set; }
    public bool AllRestored => GetNextZoneToRestore() < 0;
    public int TotalWaste { get; private set; }
    public int TotalSorted { get; private set; }

    public void Initialize(bool replay)
    {
        IsReplay = replay;
        for (int i = 0; i < ZoneCount; i++)
            restored[i] = !replay && (EcoProgressSave.BeachComplete || EcoProgressSave.IsZoneRestored(i));
    }

    public bool IsRestored(int zone) => restored[zone];

    public void RegisterWaste(int zone)
    {
        if (zone < 0 || zone >= ZoneCount) return;
        totals[zone]++;
        TotalWaste++;
        if (restored[zone])
        {
            sorted[zone]++;
            TotalSorted++;
        }
    }

    public void BuildZones()
    {
        player = FindFirstObjectByType<PlayerMovement>();
        string[] names = BeachLevelBootstrap.ZoneNames;
        Vector3[] points = BeachLevelBootstrap.GetZoneCenters();
        zoneCenters = points;
        for (int i = 0; i < ZoneCount; i++)
        {
            GameObject sign = GameObject.CreatePrimitive(PrimitiveType.Cube);
            sign.name = names[i] + " ZONE SIGN";
            sign.transform.position = points[i] + new Vector3(0f, 1.8f, 4f);
            sign.transform.localScale = new Vector3(3.1f, 1.2f, 0.18f);
            sign.GetComponent<Renderer>().material.color = new Color(0.12f, 0.33f, 0.24f);
            Destroy(sign.GetComponent<Collider>());
            var label = new GameObject("Zone Label", typeof(TextMesh));
            label.transform.SetParent(sign.transform, false);
            label.transform.localPosition = new Vector3(0f, 0f, -0.56f);
            label.transform.localRotation = Quaternion.identity;
            label.transform.localScale = Vector3.one * 0.1f;
            TextMesh text = label.GetComponent<TextMesh>();
            text.text = names[i] + "  " + sorted[i] + " / " + totals[i];
            text.fontSize = 40;
            text.anchor = TextAnchor.MiddleCenter;
            text.color = Color.white;
            labels[i] = text;

            GameObject station = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            station.name = names[i] + " RESTORATION PUZZLE";
            station.transform.position = points[i] + new Vector3(0f, 0.26f, 2f);
            station.transform.localScale = new Vector3(1.4f, 0.28f, 1.4f);
            station.GetComponent<Renderer>().material.color = new Color(0.97f, 0.69f, 0.24f);
            var stationScript = station.AddComponent<BeachZoneStation>();
            stationScript.manager = this;
            stationScript.zoneIndex = i;
            stations[i] = station;
            markers[i] = station.GetComponent<Renderer>();
            station.SetActive(totals[i] > 0 && i == GetNextZoneToRestore());
        }

        CreatePuzzleUi();
    }

    public void ReportSorted(int zone)
    {
        if (zone < 0 || zone >= ZoneCount || restored[zone] || sorted[zone] >= totals[zone]) return;
        sorted[zone]++;
        TotalSorted++;
        if (labels[zone] != null) labels[zone].text = BeachLevelBootstrap.ZoneNames[zone] + "  " + sorted[zone] + " / " + totals[zone];
        if (sorted[zone] >= totals[zone] && zone == GetNextZoneToRestore())
        {
            stations[zone].SetActive(true);
            if (labels[zone] != null) labels[zone].text += " · RESTORE";
        }
    }

    public int GetZoneAtPosition(Vector3 position)
    {
        Vector3[] centers = zoneCenters ?? BeachLevelBootstrap.GetZoneCenters();
        int nearest = 0;
        float distance = float.MaxValue;
        for (int i = 0; i < centers.Length; i++)
        {
            float candidate = (new Vector2(position.x, position.z) - new Vector2(centers[i].x, centers[i].z)).sqrMagnitude;
            if (candidate < distance) { distance = candidate; nearest = i; }
        }
        return nearest;
    }

    public int GetSorted(int zone) => zone >= 0 && zone < ZoneCount ? sorted[zone] : 0;
    public int GetTotal(int zone) => zone >= 0 && zone < ZoneCount ? totals[zone] : 0;

    public int GetNextZoneToRestore()
    {
        for (int zone = 0; zone < ZoneCount; zone++)
            if (!restored[zone]) return zone;
        return -1;
    }

    public void OpenPuzzle(int zone)
    {
        if (zone < 0 || zone >= ZoneCount || sorted[zone] < totals[zone] || zone != GetNextZoneToRestore()) return;
        activeZone = zone;
        if (player != null) player.SetMovementLocked(true);
        puzzle.Show(zone);
    }

    private void CreatePuzzleUi()
    {
        GameObject canvasObject = new GameObject("Beach Restoration Puzzle UI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 40;
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        EventSystemGuard.Ensure();
        puzzle = canvasObject.AddComponent<EcoMatch3Puzzle>();
        puzzle.Initialize(this, canvasObject.transform);
        dayPhaseText = CreateDayLabel(canvasObject.transform);
        RefreshDayPhase();
    }

    public void FinishPuzzle(bool won)
    {
        if (!won || activeZone < 0) return;
        int completed = activeZone;
        restored[completed] = true;
        if (!IsReplay)
        {
            // Unrestored zones respawn on reload. Do not bank those pickups twice.
            int pending = 0;
            for (int i = 0; i < ZoneCount; i++)
                if (!restored[i]) pending += sorted[i];
            int checkpoint = Mathf.Max(0, SortingManager.Instance.CurrentScore - SortingManager.Instance.DiveBonus - pending * SortingManager.PointsPerItem);
            EcoProgressSave.CompleteZone(completed, checkpoint, SortingManager.Instance.OvertimeLost);
        }
        if (markers[completed] != null) markers[completed].material.color = new Color(0.28f, 0.8f, 0.38f);
        labels[completed].text = BeachLevelBootstrap.ZoneNames[completed] + "  " + sorted[completed] + " / " + totals[completed];
        activeZone = -1;
        RefreshDayPhase();
        int next = GetNextZoneToRestore();
        if (next >= 0 && stations[next] != null && totals[next] > 0)
        {
            stations[next].SetActive(true);
            if (sorted[next] == totals[next]) labels[next].text = BeachLevelBootstrap.ZoneNames[next] + "  RESTORE";
        }
        if (player != null) player.SetMovementLocked(false);
        if (SortingManager.Instance != null) SortingManager.Instance.CheckBeachCompletionAfterRestoration();
    }

    public void ClosePuzzle()
    {
        if (player != null) player.SetMovementLocked(false);
    }

    private void RefreshDayPhase()
    {
        if (dayPhaseText == null) return;
        int day = 1;
        for (int i = 0; i < ZoneCount; i++) if (restored[i]) day++;
        day = Mathf.Min(day, 4);
        string[] phases = { "SHORELINE RESTORATION", "PICNIC COVE RESTORATION", "FISHING PIER RESTORATION", "FINAL BEACH SWEEP" };
        dayPhaseText.text = "DAY " + day + " / 4  ·  " + phases[day - 1];
    }

    private static TMP_Text CreateDayLabel(Transform parent)
    {
        GameObject go = new GameObject("Beach Day Phase", typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(1f, 1f);
        rect.anchoredPosition = new Vector2(-28f, -26f);
        rect.sizeDelta = new Vector2(700f, 58f);
        TMP_Text text = go.GetComponent<TMP_Text>();
        if (TMP_Settings.defaultFontAsset != null) text.font = TMP_Settings.defaultFontAsset;
        text.fontSize = 25f;
        text.color = Color.white;
        text.alignment = TextAlignmentOptions.Right;
        text.outlineWidth = .16f;
        text.outlineColor = Color.black;
        return text;
    }
}

internal static class EventSystemGuard
{
    public static void Ensure()
    {
        if (UnityEngine.EventSystems.EventSystem.current == null)
            new GameObject("Gameplay EventSystem", typeof(UnityEngine.EventSystems.EventSystem), typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
    }
}
