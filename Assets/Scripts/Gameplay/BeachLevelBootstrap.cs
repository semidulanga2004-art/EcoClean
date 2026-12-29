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
    private Material bananaMaterial;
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
        bananaMaterial = MakeMaterial(new Color(0.91f, 0.69f, 0.13f));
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
        int firstLitter = spawned.Count;
        var coveredSand = GetCoveredSand();
        // Each landscape section gets a spread-out 4 x 5 trail so items remain
        // reachable and do not form one pile. Kottu Kade is anchored to the existing stall.
        Vector3[] centers = GetZoneCenters();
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
                PrimitiveType shape = variant == 6 || variant == 10 ? PrimitiveType.Cylinder :
                    variant == 2 || variant == 8 || variant == 11 ? PrimitiveType.Capsule :
                    variant == 3 || variant == 4 || variant == 7 || variant == 9 ? PrimitiveType.Cube : PrimitiveType.Sphere;
                GameObject item = GameObject.CreatePrimitive(shape);
                item.name = names[variant];
                Vector3 offset = GetWasteOffset(zone, i);
                Vector3 groundedPosition = FindClearPosition(centers[zone], offset, coveredSand);
                item.transform.position = groundedPosition;
                item.transform.localScale = GetWasteScale(variant);
                item.GetComponent<Renderer>().sharedMaterial = GetWasteMaterial(variant, category);
                item.transform.rotation = Quaternion.Euler(0f, (i * 47 + zone * 29) % 360, (i % 2 == 0) ? 8f : 0f);
                foreach (Collider itemCollider in item.GetComponentsInChildren<Collider>(true)) itemCollider.isTrigger = true;
                WasteItem waste = item.AddComponent<WasteItem>();
                waste.category = category;
                waste.area = ParkArea.Area1;
                waste.beachZone = zone;
                spawned.Add(item);
            }
        }
        // Finish the existing spacing search before changing any pivot heights.
        var vertices = new Dictionary<Mesh, Vector3[]>();
        for (int i = firstLitter; i < spawned.Count; i++)
            RestOnSand(spawned[i].GetComponent<MeshFilter>(), vertices);

        zoneManager.BuildZones();
    }

    private static void RestOnSand(MeshFilter filter, Dictionary<Mesh, Vector3[]> vertices)
    {
        Transform item = filter.transform;
        Terrain sand = TerrainAt(item.position);
        if (!sand) return;

        // A rotated box or cylinder can touch on a corner or rim. Trigger bounds
        // are for pickup, so use the actual mesh, including its scale and tilt.
        Mesh mesh = filter.sharedMesh;
        if (!vertices.TryGetValue(mesh, out var points))
        {
            points = mesh.vertices;
            vertices.Add(mesh, points);
        }

        Matrix4x4 toWorld = item.localToWorldMatrix;
        float groundOrigin = sand.transform.position.y;
        float lift = float.NegativeInfinity;
        foreach (Vector3 point in points)
        {
            Vector3 world = toWorld.MultiplyPoint3x4(point);
            lift = Mathf.Max(lift, groundOrigin + sand.SampleHeight(world) - world.y);
        }

        // Half a millimetre prevents flat paper faces flickering against the sand.
        item.position += Vector3.up * (lift + .0005f);
    }

    private static Vector3 GetWasteOffset(int zone, int index)
    {
        int row = index / 5;
        int column = index % 5;
        float x = (column - 2) * 1.8f + ((row % 2) * 0.35f);
        float z = (row - 1.5f) * 2.1f;
        // Keep the pier-side trail on the accessible shore beside the pier.
        if (zone == 1) z -= 1.4f;
        return new Vector3(x, 0f, z);
    }

    // The decorative planks extend beyond the walkable colliders, and towels
    // have no solid collider. Cache their visible footprints once at spawn.
    private static List<Rect> GetCoveredSand()
    {
        var footprints = new List<Rect>();
        // Bin visuals protrude slightly beyond their physics shapes.
        foreach (var bin in FindObjectsByType<SortingBin>(FindObjectsSortMode.None))
        {
            if (!bin.TryGetComponent<Collider>(out var shape)) continue;
            Bounds box = shape.bounds;
            box.Expand(.62f);
            footprints.Add(Rect.MinMaxRect(box.min.x, box.min.z, box.max.x, box.max.z));
        }

        foreach (var mesh in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
        {
            string label = mesh.name;
            if (!label.StartsWith("L2_Boardwalk_") && !label.StartsWith("L2_Deck_") &&
                !label.StartsWith("L2_Pier_") && !label.StartsWith("L2_Towel_")) continue;

            Bounds bounds = mesh.bounds;
            // Allow for the widest rotated litter footprint, not just its pivot.
            bounds.Expand(.52f);
            footprints.Add(Rect.MinMaxRect(bounds.min.x, bounds.min.z, bounds.max.x, bounds.max.z));
        }
        return footprints;
    }

    // Litter beneath furniture or inside a restoration station cannot be reached by E.
    private Vector3 FindClearPosition(Vector3 center, Vector3 offset, List<Rect> coveredSand)
    {
        Vector3 intended = center + offset;
        Vector3 station = center + Vector3.forward * 2f;
        for (int ring = 0; ring <= 5; ring++)
        {
            int samples = Mathf.Max(1, ring * 8);
            for (int i = 0; i < samples; i++)
            {
                Vector3 point = intended + Quaternion.Euler(0, 360f * i / samples, 0) * Vector3.forward * (.6f * ring);
                if ((point - station).sqrMagnitude < 1.1f) continue;
                if (coveredSand.Exists(rect => rect.Contains(new Vector2(point.x, point.z)))) continue;
                point.y = GetGroundHeight(point) + .035f;
                if (Physics.CheckCapsule(point + Vector3.up * .26f, point + Vector3.up * 1.2f,
                    .23f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                if (spawned.Exists(obj => (obj.transform.position - point).sqrMagnitude < .49f)) continue;
                return point;
            }
        }
        intended.y = GetGroundHeight(intended) + .035f;
        Debug.LogWarning("No clear Beach pickup position near " + intended, this);
        return intended;
    }

    private static Vector3 GetWasteScale(int variant)
    {
        Vector3[] scales =
        {
            new(.22f,.36f,.22f), new(.38f,.045f,.28f), new(.14f,.24f,.14f), new(.36f,.07f,.3f),
            new(.34f,.08f,.24f), new(.25f,.16f,.21f), new(.17f,.22f,.17f), new(.37f,.08f,.27f),
            new(.18f,.24f,.18f), new(.31f,.045f,.28f), new(.2f,.07f,.2f), new(.16f,.25f,.16f)
        };
        return scales[variant];
    }

    private Material GetWasteMaterial(int variant, WasteCategory category)
    {
        if (variant == 2 || variant == 11) return bananaMaterial;
        return category == WasteCategory.Plastic ? plasticMaterial :
            category == WasteCategory.Paper ? paperMaterial : organicMaterial;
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
        TMP_Text score = AddHudText(canvasObject.transform, "Score", new Vector2(30f, -155f), new Vector2(420f, 76f), 29f, TextAlignmentOptions.TopLeft);
        TMP_Text progress = AddHudText(canvasObject.transform, "Beach Progress", new Vector2(30f, -240f), new Vector2(700f, 64f), 22f, TextAlignmentOptions.TopLeft);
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
        Terrain terrain = TerrainAt(position);
        return terrain ? terrain.SampleHeight(position) + terrain.transform.position.y : position.y;
    }

    private static Terrain TerrainAt(Vector3 position)
    {
        foreach (Terrain terrain in Terrain.activeTerrains)
        {
            if (terrain == null || terrain.terrainData == null) continue;
            Vector3 local = terrain.transform.InverseTransformPoint(position);
            Vector3 size = terrain.terrainData.size;
            if (local.x < 0f || local.z < 0f || local.x > size.x || local.z > size.z) continue;
            return terrain;
        }
        return null;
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
        if (bananaMaterial != null) Destroy(bananaMaterial);
    }
}
