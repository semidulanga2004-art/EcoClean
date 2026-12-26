using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Creates the Beach sorting station, litter trail and HUD in the Beach scene.</summary>
public sealed class BeachLevelBootstrap : MonoBehaviour
{
    public const int WastePerZone = 20;
    public const int ZoneCount = 3;
    private readonly List<GameObject> spawned = new List<GameObject>();
    private Material plasticMaterial;
    private Material paperMaterial;
    private Material organicMaterial;
    private BeachZoneManager zoneManager;

    public static readonly string[] ZoneNames = { "SHORELINE", "PIER & WATER EDGE", "KOTTU KADE" };

    // Only an explicit map replay starts a fresh challenge over a completed save.
    private static bool replayRequested;

    public static void LoadFromMap()
    {
        replayRequested = EcoProgressSave.BeachRestored;
        UnityEngine.SceneManagement.SceneManager.LoadScene("Beach");
    }

    private void Awake()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        plasticMaterial = MakeMaterial(new Color(0.12f, 0.58f, 0.84f));
        paperMaterial = MakeMaterial(new Color(0.95f, 0.79f, 0.31f));
        organicMaterial = MakeMaterial(new Color(0.35f, 0.68f, 0.34f));
        zoneManager = gameObject.AddComponent<BeachZoneManager>();
        zoneManager.Initialize(replayRequested);
        replayRequested = false;
        CreateBins();
        Physics.SyncTransforms();
        CreateLitter();
        CreateHud();
        gameObject.AddComponent<BeachWorkerManager>();
        PlacePlayerAtBeachStart();
    }

    private void CreateBins()
    {
        Vector3[] centers = GetZoneCenters();
        for (int zone = 0; zone < centers.Length; zone++)
        {
            CreateBin("PLASTIC", WasteCategory.Plastic, centers[zone] + new Vector3(-3f, 0f, 0f), plasticMaterial, zone);
            CreateBin("PAPER", WasteCategory.Paper, centers[zone], paperMaterial, zone);
            CreateBin("ORGANIC", WasteCategory.Organic, centers[zone] + new Vector3(3f, 0f, 0f), organicMaterial, zone);
        }
    }

    public static Vector3[] GetZoneCenters()
    {
        GameObject stall = GameObject.Find("BeachKiosk");
        Vector3 foodCenter = stall != null
            ? stall.transform.position + new Vector3(0f, 0f, 7f)
            : new Vector3(17f, 0f, -43f);
        return new[]
        {
            new Vector3(-12f, 0f, -19f),
            new Vector3(3f, 0f, -32f),
            new Vector3(foodCenter.x, 0f, foodCenter.z)
        };
    }

    private void CreateBin(string label, WasteCategory category, Vector3 position, Material material, int zone)
    {
        var bin = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        bin.name = label + " RECYCLING BIN";
        position.y = GetGroundHeight(position) + 0.65f;
        bin.transform.position = position;
        bin.transform.localScale = new Vector3(1.1f, 0.65f, 1.1f);
        bin.GetComponent<Renderer>().sharedMaterial = material;
        var sorter = bin.AddComponent<SortingBin>();
        sorter.acceptsCategory = category;
        sorter.area = ParkArea.Area1;
        sorter.beachZone = zone;
        var binLabel = new GameObject("Bin Category Label", typeof(TextMeshPro));
        binLabel.transform.SetParent(bin.transform, false);
        binLabel.transform.localPosition = new Vector3(0f, 1.35f, 0f);
        binLabel.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        binLabel.transform.localScale = Vector3.one * 0.24f;
        TextMeshPro binText = binLabel.GetComponent<TextMeshPro>();
        binText.text = label;
        binText.fontSize = 3.8f;
        binText.alignment = TextAlignmentOptions.Center;
        binText.color = Color.white;
        spawned.Add(bin);
    }

    private void CreateLitter()
    {
        Vector3[] centers = GetZoneCenters();
        var models = gameObject.AddComponent<BeachModels>();
        string[] names = { "Plastic bottle", "Newspaper", "Banana peel", "Plastic bag", "Food wrapper", "Food leftovers", "Plastic cup", "Cardboard", "Fruit scraps", "Paper plate", "Takeaway lid", "Orange peel" };
        WasteCategory[] categories =
        {
            WasteCategory.Plastic, WasteCategory.Paper, WasteCategory.Organic, WasteCategory.Plastic,
            WasteCategory.Plastic, WasteCategory.Organic, WasteCategory.Plastic, WasteCategory.Paper,
            WasteCategory.Organic, WasteCategory.Paper, WasteCategory.Plastic, WasteCategory.Organic
        };
        for (int zone = 0; zone < ZoneCount; zone++)
        {
            for (int i = 0; i < WastePerZone; i++)
            {
                zoneManager.RegisterWaste(zone);
                if (zoneManager.IsRestored(zone)) continue;
                int variant = (i + zone * 5) % names.Length;
                WasteCategory category = categories[variant];
                var site = FindClearPosition(centers[zone], GetWasteSite(zone, i));
                var item = models.Litter(variant,site).gameObject;
                item.name = names[variant];
                item.transform.rotation = Quaternion.Euler(0f, (i * 47 + zone * 29) % 360,0);
                var trigger = item.AddComponent<BoxCollider>();
                trigger.isTrigger = true;
                WasteItem waste = item.AddComponent<WasteItem>();
                waste.category = category;
                waste.area = ParkArea.Area1;
                waste.beachZone = zone;
                spawned.Add(item);
            }
        }
        zoneManager.BuildZones();
    }

    private static Vector3 GetWasteSite(int zone, int index)
    {
        // Five stretches per zone, four lanes straddling the wooden walkway.
        // A local seed keeps placements stable when a completed zone is skipped.
        var random = new System.Random(731 + zone * WastePerZone + index);
        var (south, north) = zone switch
        {
            1 => (-152f, -39f), // Pier
            2 => (10f, 152f),   // Kottu Kade
            _ => (-39f, 10f)    // Shoreline and spawn
        };
        float lane = (index % 4) switch { 0 => -26f, 1 => -20f, 2 => -9f, _ => 2f };
        float x = lane + ((float)random.NextDouble() - .5f) * (lane < -17 ? 3f : 7f);
        float z = Mathf.Lerp(south, north, (index / 4 + .15f + .7f * (float)random.NextDouble()) / 5f);
        return new Vector3(x, 0f, z);
    }

    // Litter beneath furniture or inside a restoration station cannot be reached by E.
    private Vector3 FindClearPosition(Vector3 center, Vector3 intended)
    {
        Vector3 station = center + Vector3.forward * 2f;
        for (int ring = 0; ring <= 5; ring++)
        {
            int samples = Mathf.Max(1, ring * 8);
            for (int i = 0; i < samples; i++)
            {
                Vector3 point = intended + Quaternion.Euler(0, 360f * i / samples, 0) * Vector3.forward * (.6f * ring);
                if ((point - station).sqrMagnitude < 1.1f) continue;
                point.y = GetGroundHeight(point) + .035f;
                if (Physics.CheckCapsule(point + Vector3.up * .26f, point + Vector3.up * 1.2f,
                    .23f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                if (spawned.Exists(obj => (obj.transform.position - point).sqrMagnitude < 9f)) continue;
                return point;
            }
        }
        intended.y = GetGroundHeight(intended) + .035f;
        Debug.LogWarning("No clear Beach pickup position near " + intended, this);
        return intended;
    }

    private void CreateHud()
    {
        GameObject canvasObject = new GameObject("Beach Gameplay HUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        // The Beach scene already has movement instructions in the upper-left.
        // Keep the live score and cleanup progress below them so the two HUDs
        // remain readable together at the reference resolution.
        TMP_Text score = AddHudText(canvasObject.transform, "Score", new Vector2(30f, -310f), new Vector2(420f, 58f), 29f, TextAlignmentOptions.TopLeft);
        TMP_Text progress = AddHudText(canvasObject.transform, "Beach Progress", new Vector2(30f, -365f), new Vector2(760f, 54f), 22f, TextAlignmentOptions.TopLeft);
        TMP_Text feedback = AddHudText(canvasObject.transform, "Sorting Feedback", new Vector2(0f, 40f), new Vector2(780f, 70f), 24f, TextAlignmentOptions.Center);
        feedback.rectTransform.anchorMin = feedback.rectTransform.anchorMax = new Vector2(0.5f, 0f);
        feedback.rectTransform.pivot = new Vector2(0.5f, 0f);
        SortingManager manager = gameObject.AddComponent<SortingManager>();
        manager.ConfigureBeach(score, feedback, progress);
        var eventSystem = FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>();
        if (eventSystem == null)
        {
            var es = new GameObject("Gameplay EventSystem", typeof(UnityEngine.EventSystems.EventSystem), typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
            spawned.Add(es);
        }
    }

    private static TMP_Text AddHudText(Transform parent, string name, Vector2 anchoredPosition, Vector2 size, float fontSize, TextAlignmentOptions alignment)
    {
        GameObject textObject = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(parent, false);
        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = size;
        TMP_Text text = textObject.GetComponent<TMP_Text>();
        text.font = TMP_Settings.defaultFontAsset;
        text.fontSize = fontSize;
        text.color = Color.white;
        text.alignment = alignment;
        text.outlineWidth = 0.18f;
        text.outlineColor = new Color(0f, 0f, 0f, 0.85f);
        return text;
    }

    private void PlacePlayerAtBeachStart()
    {
        PlayerMovement player = FindFirstObjectByType<PlayerMovement>();
        if (player != null)
        {
            int zone = Mathf.Max(0, zoneManager.GetNextZoneToRestore());
            Vector3 spawn = GetZoneCenters()[zone] + new Vector3(0f, 0f, -5f);
            spawn.y = GetGroundHeight(spawn) + 0.04f;
            player.transform.position = spawn;
        }
    }

    private static float GetGroundHeight(Vector3 position)
    {
        foreach (Terrain terrain in Terrain.activeTerrains)
        {
            if (terrain == null || terrain.terrainData == null) continue;
            Vector3 local = terrain.transform.InverseTransformPoint(position);
            Vector3 size = terrain.terrainData.size;
            if (local.x < 0f || local.z < 0f || local.x > size.x || local.z > size.z) continue;
            return terrain.SampleHeight(position) + terrain.transform.position.y;
        }
        return position.y;
    }

    private static Material MakeMaterial(Color color)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        return new Material(shader) { color = color };
    }

    private void OnDestroy()
    {
        foreach (GameObject item in spawned) if (item != null) Destroy(item);
        if (plasticMaterial != null) Destroy(plasticMaterial);
        if (paperMaterial != null) Destroy(paperMaterial);
        if (organicMaterial != null) Destroy(organicMaterial);
    }
}
