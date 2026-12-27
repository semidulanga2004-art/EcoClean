using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Runtime sorting setup for the existing City environment.</summary>
public sealed class CityLevelBootstrap : MonoBehaviour
{
    private static GameObject host;
    private readonly System.Collections.Generic.List<GameObject> runtimeObjects = new System.Collections.Generic.List<GameObject>();
    private readonly System.Collections.Generic.List<Material> runtimeMaterials = new System.Collections.Generic.List<Material>();
    private Transform player;

    // Open spots in the City layout (junction at the origin): the plaza near spawn, then the park's north and east paths.
    // Each sector lines its bins up along `along`; waste lies on the `approach` side, where the label faces.
    private static readonly Vector3[] SectorCenters = { new Vector3(17.5f, 0.12f, 12.5f), new Vector3(-26f, 0.12f, -14f), new Vector3(-14f, 0.12f, -26f) };
    private static readonly Vector3[] SectorAlong = { Vector3.right, Vector3.right, Vector3.forward };
    private static readonly Vector3[] SectorApproach = { Vector3.back, Vector3.forward, Vector3.right };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != "City") return;
        if (host != null) Destroy(host);
        host = new GameObject("City Sorting Runtime");
        host.AddComponent<CityLevelBootstrap>();
    }

    private void Awake()
    {
        PlayerMovement controller = FindFirstObjectByType<PlayerMovement>();
        if (controller == null)
        {
            Debug.LogError("City sorting setup could not find the existing PlayerMovement.");
            return;
        }
        player = controller.transform;

        Material plastic = MakeMaterial(new Color(0.12f, 0.58f, 0.84f));
        Material paper = MakeMaterial(new Color(0.94f, 0.75f, 0.25f));
        Material organic = MakeMaterial(new Color(0.34f, 0.69f, 0.35f));
        Material[] materials = { plastic, paper, organic };
        WasteCategory[] categories = { WasteCategory.Plastic, WasteCategory.Paper, WasteCategory.Organic };
        string[] names = { "City Plastic Waste", "City Paper Waste", "City Organic Waste" };

        for (int zone = 0; zone < 3; zone++)
        {
            Vector3 center = SectorCenters[zone], along = SectorAlong[zone], approach = SectorApproach[zone];
            for (int category = 0; category < categories.Length; category++)
            {
                Vector3 binPosition = center + along * ((category - 1) * 2.2f);
                CreateBin(category, zone, binPosition, materials[category], approach);

                Vector3 wastePosition = center + approach * 1.7f + along * ((category - 1) * 1.1f);
                CreateWaste(zone, category, wastePosition, names[category], materials[category], categories[category]);
            }
        }
        CreateHud();
        if (!EcoProgressSave.CityComplete && Camera.main)
            gameObject.AddComponent<MayorStory>().Begin(controller, Camera.main, SectorCenters[0]);
    }

    public static int GetZoneAtPosition(Vector3 position)
    {
        int nearest = 0;
        for (int i = 1; i < SectorCenters.Length; i++)
            if ((position - SectorCenters[i]).sqrMagnitude < (position - SectorCenters[nearest]).sqrMagnitude) nearest = i;
        return nearest;
    }

    private void CreateBin(int category, int zone, Vector3 position, Material material, Vector3 approach)
    {
        GameObject bin = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        bin.name = "City " + ((WasteCategory)category).ToString().ToUpper() + " Sorting Bin · Sector " + (zone + 1);
        bin.transform.position = position + Vector3.up * 0.65f;
        bin.transform.localScale = new Vector3(1.05f, 0.65f, 1.05f);
        bin.GetComponent<Renderer>().sharedMaterial = material;
        SortingBin sorting = bin.AddComponent<SortingBin>();
        sorting.acceptsCategory = (WasteCategory)category;
        sorting.area = ParkArea.Area1;
        sorting.cityZone = zone;
        // A label on each side, since a TextMesh reads mirrored from behind.
        AddWorldLabel(bin.transform, ((WasteCategory)category).ToString().ToUpper(), approach);
        AddWorldLabel(bin.transform, ((WasteCategory)category).ToString().ToUpper(), -approach);
        runtimeObjects.Add(bin);
    }

    private void CreateWaste(int zone, int category, Vector3 position, string label, Material material, WasteCategory type)
    {
        PrimitiveType shape = category == 0 ? PrimitiveType.Capsule : category == 1 ? PrimitiveType.Cube : PrimitiveType.Sphere;
        GameObject waste = GameObject.CreatePrimitive(shape);
        waste.name = label + " · Sector " + (zone + 1);
        waste.transform.position = position + Vector3.up * 0.3f;
        waste.transform.localScale = category == 0 ? new Vector3(.3f, .42f, .3f) : new Vector3(.42f, .12f, .32f);
        waste.GetComponent<Renderer>().sharedMaterial = material;
        WasteItem item = waste.AddComponent<WasteItem>();
        item.category = type;
        item.area = ParkArea.Area1;
        item.cityZone = zone;
        runtimeObjects.Add(waste);
    }

    private void CreateHud()
    {
        GameObject canvasObject = new GameObject("City Sorting HUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 12;
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        TMP_Text score = AddText(canvasObject.transform, "City Score", new Vector2(30f, -215f), new Vector2(360f, 62f), 28f);
        TMP_Text progress = AddText(canvasObject.transform, "City Progress", new Vector2(30f, -155f), new Vector2(780f, 48f), 22f);
        TMP_Text feedback = AddText(canvasObject.transform, "City Sorting Feedback", Vector2.zero, new Vector2(800f, 60f), 24f);
        RectTransform feedbackRect = feedback.rectTransform;
        feedbackRect.anchorMin = feedbackRect.anchorMax = new Vector2(.5f, 0f);
        feedbackRect.pivot = new Vector2(.5f, 0f);
        feedbackRect.anchoredPosition = new Vector2(0f, 30f);
        SortingManager manager = gameObject.AddComponent<SortingManager>();
        manager.ConfigureCity(score, feedback, progress);
        runtimeObjects.Add(canvasObject);
    }

    private static TMP_Text AddText(Transform parent, string name, Vector2 position, Vector2 size, float fontSize)
    {
        GameObject child = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        child.transform.SetParent(parent, false);
        RectTransform rect = child.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        TMP_Text text = child.GetComponent<TMP_Text>();
        text.font = TMP_Settings.defaultFontAsset;
        text.fontSize = fontSize;
        text.color = Color.white;
        text.outlineWidth = .18f;
        text.outlineColor = Color.black;
        return text;
    }

    private static void AddWorldLabel(Transform parent, string value, Vector3 facing)
    {
        GameObject child = new GameObject("Bin Label", typeof(TextMeshPro));
        child.transform.SetParent(parent, false);
        // Upright on the bin's `facing` side; the bin hides the far-side label. Undo the bin's squashed scale.
        child.transform.position = parent.position + Vector3.up * .25f + facing * .55f;
        child.transform.rotation = Quaternion.LookRotation(-facing);
        Vector3 s = parent.localScale;
        child.transform.localScale = new Vector3(1f / s.x, 1f / s.y, 1f / s.z);
        TextMeshPro label = child.GetComponent<TextMeshPro>();
        label.rectTransform.sizeDelta = new Vector2(2f, .5f);
        label.text = value;
        label.fontSize = 2.2f;
        label.fontStyle = FontStyles.Bold;
        label.alignment = TextAlignmentOptions.Center;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.color = Color.white;
        label.outlineWidth = .2f;
        label.outlineColor = Color.black;
    }

    private Material MakeMaterial(Color color)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        Material material = new Material(shader) { color = color };
        runtimeMaterials.Add(material);
        return material;
    }

    private void OnDestroy()
    {
        foreach (GameObject item in runtimeObjects) if (item != null) Destroy(item);
        foreach (Material material in runtimeMaterials) if (material != null) Destroy(material);
        if (host == gameObject) host = null;
    }
}
