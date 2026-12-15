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
    private Vector3 forward;
    private Vector3 right;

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
        forward = Vector3.ProjectOnPlane(player.forward, Vector3.up).normalized;
        if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
        right = Vector3.Cross(Vector3.up, forward).normalized;

        Material plastic = MakeMaterial(new Color(0.12f, 0.58f, 0.84f));
        Material paper = MakeMaterial(new Color(0.94f, 0.75f, 0.25f));
        Material organic = MakeMaterial(new Color(0.34f, 0.69f, 0.35f));
        Material[] materials = { plastic, paper, organic };
        WasteCategory[] categories = { WasteCategory.Plastic, WasteCategory.Paper, WasteCategory.Organic };
        string[] names = { "City Plastic Waste", "City Paper Waste", "City Organic Waste" };

        for (int zone = 0; zone < 3; zone++)
        {
            Vector3 center = player.position + forward * (5f + zone * 15f);
            for (int category = 0; category < categories.Length; category++)
            {
                Vector3 binPosition = center + right * ((category - 1) * 2.5f);
                CreateBin(category, zone, binPosition, materials[category]);

                Vector3 wastePosition = center - forward * 2.7f + right * ((category - 1) * 1.1f);
                CreateWaste(zone, category, wastePosition, names[category], materials[category], categories[category]);
            }
        }
        CreateHud();
    }

    public static int GetZoneAtPosition(Vector3 position)
    {
        PlayerMovement controller = FindFirstObjectByType<PlayerMovement>();
        if (controller == null) return 0;
        Vector3 direction = Vector3.ProjectOnPlane(controller.transform.forward, Vector3.up).normalized;
        float progress = Vector3.Dot(position - controller.transform.position, direction);
        return Mathf.Clamp(Mathf.FloorToInt((progress + 5f) / 15f), 0, 2);
    }

    private void CreateBin(int category, int zone, Vector3 position, Material material)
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
        AddWorldLabel(bin.transform, ((WasteCategory)category).ToString().ToUpper());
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
        TMP_Text score = AddText(canvasObject.transform, "City Score", new Vector2(30f, -30f), new Vector2(360f, 62f), 28f);
        TMP_Text progress = AddText(canvasObject.transform, "City Progress", new Vector2(30f, -92f), new Vector2(780f, 48f), 22f);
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

    private static void AddWorldLabel(Transform parent, string value)
    {
        GameObject child = new GameObject("Bin Label", typeof(TextMesh));
        child.transform.SetParent(parent, false);
        child.transform.localPosition = Vector3.up * 1.35f;
        child.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        child.transform.localScale = Vector3.one * .22f;
        TextMesh label = child.GetComponent<TextMesh>();
        label.text = value;
        label.fontSize = 40;
        label.anchor = TextAnchor.MiddleCenter;
        label.alignment = TextAlignment.Center;
        label.color = Color.white;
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
