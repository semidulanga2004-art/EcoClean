using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Playable 3D island map for entering Park, Beach and recruiting cleaners.</summary>
public sealed class WorldMapController : MonoBehaviour
{
    private TMP_Text statusText;
    private TMP_Text coinsText;
    private TMP_Text parkButtonLabel;
    private Button beachButton;
    private Button cityButton;
    private Button recruitButton;
    private GameObject parkNode;
    private GameObject beachNode;
    private Material oceanMaterial;
    private Material islandMaterial;
    private Material pathMaterial;
    private Material leafMaterial;

    private void Awake()
    {
        GameRunProgress.RestorePersistentProgress();
        Canvas[] existingCanvases = FindObjectsByType<Canvas>(FindObjectsSortMode.None);
        foreach (Canvas canvas in existingCanvases) canvas.enabled = false;
        SetupCamera();
        BuildMiniatureIsland();
        BuildInterface();
        RefreshInterface();
    }

    private void SetupCamera()
    {
        Camera camera = Camera.main;
        if (camera == null)
        {
            GameObject cameraObject = new GameObject("World Map Camera", typeof(Camera), typeof(AudioListener));
            cameraObject.tag = "MainCamera";
            camera = cameraObject.GetComponent<Camera>();
            GameObject lightObject = new GameObject("World Map Sun", typeof(Light));
            Light sun = lightObject.GetComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.2f;
            lightObject.transform.rotation = Quaternion.Euler(45f, -25f, 0f);
        }
        camera.orthographic = false;
        camera.fieldOfView = 42f;
        camera.transform.position = new Vector3(0f, 17f, -27f);
        camera.transform.rotation = Quaternion.Euler(31f, 0f, 0f);
        camera.nearClipPlane = 0.1f;
        camera.farClipPlane = 150f;
    }

    private void BuildMiniatureIsland()
    {
        oceanMaterial = CreateMaterial(new Color(0.1f, 0.55f, 0.68f));
        islandMaterial = CreateMaterial(new Color(0.34f, 0.64f, 0.34f));
        pathMaterial = CreateMaterial(new Color(0.78f, 0.65f, 0.43f));
        leafMaterial = CreateMaterial(new Color(0.16f, 0.43f, 0.2f));

        MakePrimitive(PrimitiveType.Cylinder, "Miniature ocean base", new Vector3(0f, -0.7f, 2f), new Vector3(29f, 0.65f, 20f), oceanMaterial);
        MakePrimitive(PrimitiveType.Cylinder, "Eco island", new Vector3(0f, -0.2f, 2f), new Vector3(25f, 0.55f, 16f), islandMaterial);
        MakePrimitive(PrimitiveType.Cube, "Park to beach trail", new Vector3(0f, 0.15f, 2f), new Vector3(11f, 0.18f, 1.1f), pathMaterial);
        parkNode = MakePrimitive(PrimitiveType.Cylinder, "Park map marker", new Vector3(-6f, 0.55f, 2f), new Vector3(4.6f, 0.5f, 4.6f), CreateMaterial(new Color(0.3f, 0.74f, 0.39f)));
        beachNode = MakePrimitive(PrimitiveType.Cylinder, "Beach map marker", new Vector3(6f, 0.55f, 2f), new Vector3(4.6f, 0.5f, 4.6f), CreateMaterial(new Color(0.91f, 0.76f, 0.41f)));

        for (int i = 0; i < 5; i++)
        {
            float x = -9f + i * 1.35f;
            float z = 1.3f + (i % 2) * 1.1f;
            MakeTree(new Vector3(x, 0.1f, z));
        }
        MakePrimitive(PrimitiveType.Cylinder, "Miniature beach water", new Vector3(8f, 0.2f, 4f), new Vector3(5f, 0.12f, 2f), oceanMaterial);
        MakePrimitive(PrimitiveType.Cylinder, "Miniature palm", new Vector3(5f, 1.2f, 1.3f), new Vector3(0.35f, 1.5f, 0.35f), pathMaterial);
        for (int i = 0; i < 4; i++)
        {
            GameObject leaf = MakePrimitive(PrimitiveType.Sphere, "Mini palm leaf", new Vector3(5f + Mathf.Cos(i * Mathf.PI / 2f) * 1.1f, 3.25f, 1.3f + Mathf.Sin(i * Mathf.PI / 2f) * 1.1f), new Vector3(1.8f, 0.25f, 0.55f), leafMaterial);
            leaf.transform.rotation = Quaternion.Euler(0f, i * 90f, 18f);
        }
    }

    private void MakeTree(Vector3 position)
    {
        MakePrimitive(PrimitiveType.Cylinder, "Park tree trunk", position + Vector3.up * 0.65f, new Vector3(0.35f, 0.85f, 0.35f), pathMaterial);
        MakePrimitive(PrimitiveType.Sphere, "Park tree crown", position + Vector3.up * 1.7f, new Vector3(1.7f, 1.5f, 1.7f), leafMaterial);
    }

    private void BuildInterface()
    {
        GameObject canvasObject = new GameObject("World Map UI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20;
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        if (EventSystem.current == null)
            new GameObject("World Map EventSystem", typeof(EventSystem), typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));

        AddText(canvasObject.transform, "World Map Title", "YOUR ECO ISLAND", new Vector2(0f, -26f), new Vector2(800f, 78f), 46f, new Vector2(0.5f, 1f), TextAlignmentOptions.Center);
        coinsText = AddText(canvasObject.transform, "Eco Coins", "ECO COINS: 0", new Vector2(-28f, -30f), new Vector2(350f, 62f), 28f, new Vector2(1f, 1f), TextAlignmentOptions.Right);
        statusText = AddText(canvasObject.transform, "Map Status", "Choose your next cleanup", new Vector2(0f, 252f), new Vector2(1000f, 86f), 22f, new Vector2(0.5f, 0f), TextAlignmentOptions.Center);

        Button parkButton = AddButton(canvasObject.transform, "Park Mission", "PARK", new Vector2(-250f, 166f), new Vector2(300f, 86f), new Vector2(0.5f, 0f));
        parkButton.onClick.AddListener(EnterPark);
        parkButtonLabel = parkButton.GetComponentInChildren<TMP_Text>();

        beachButton = AddButton(canvasObject.transform, "Beach Mission", "BEACH", new Vector2(250f, 166f), new Vector2(300f, 86f), new Vector2(0.5f, 0f));
        beachButton.onClick.AddListener(EnterBeach);

        cityButton = AddButton(canvasObject.transform, "City Mission", "CITY", new Vector2(0f, 166f), new Vector2(220f, 86f), new Vector2(0.5f, 0f));
        cityButton.onClick.AddListener(EnterCity);

        recruitButton = AddButton(canvasObject.transform, "Recruit Cleaner", "RECRUIT CLEANER · 50 COINS", new Vector2(0f, 86f), new Vector2(400f, 65f), new Vector2(0.5f, 0f));
        recruitButton.onClick.AddListener(RecruitCleaner);

        Button menuButton = AddButton(canvasObject.transform, "Main Menu", "MAIN MENU", new Vector2(0f, 22f), new Vector2(230f, 58f), new Vector2(0.5f, 0f));
        menuButton.onClick.AddListener(() => SceneManager.LoadScene("MainMenu"));
    }

    private void RefreshInterface()
    {
        bool beachUnlocked = EcoProgressSave.BeachUnlocked;
        if (parkNode != null) parkNode.GetComponent<Renderer>().material.color = EcoProgressSave.ParkComplete ? new Color(0.3f, 0.8f, 0.42f) : new Color(0.3f, 0.64f, 0.35f);
        if (beachNode != null) beachNode.GetComponent<Renderer>().material.color = beachUnlocked ? new Color(0.98f, 0.79f, 0.31f) : new Color(0.28f, 0.35f, 0.34f);
        if (parkButtonLabel != null) parkButtonLabel.text = EcoProgressSave.ParkComplete ? "REPLAY PARK" : "PARK · AREA 1 + 2";
        if (beachButton != null) beachButton.interactable = beachUnlocked;
        if (beachButton != null && beachButton.GetComponentInChildren<TMP_Text>() != null)
            beachButton.GetComponentInChildren<TMP_Text>().text = !beachUnlocked ? "BEACH · LOCKED" :
                EcoProgressSave.BeachRestored ? "REPLAY BEACH" : "BEACH · 3 ZONES";
        if (cityButton != null)
        {
            cityButton.interactable = EcoProgressSave.CityUnlocked;
            TMP_Text label = cityButton.GetComponentInChildren<TMP_Text>();
            if (label != null) label.text = !EcoProgressSave.CityUnlocked ? "CITY · LOCKED" : EcoProgressSave.CityComplete ? "REPLAY CITY" : "CITY · LEVEL 3";
        }
        if (statusText != null)
        {
            string completion = EcoProgressSave.CityComplete ? "City restored! All levels complete." : EcoProgressSave.CityUnlocked ? "Beach complete · City unlocked" :
                beachUnlocked ? "Park complete · Beach unlocked" : "Clean the Park to unlock the Beach";
            statusText.text = completion + "\nCleaners recruited: " + EcoProgressSave.RecruitedWorkers;
        }
        if (coinsText != null) coinsText.text = "ECO COINS: " + EcoProgressSave.EcoCoins;
        if (recruitButton != null) recruitButton.interactable = EcoProgressSave.EcoCoins >= 50;
    }

    private void EnterPark()
    {
        GameRunProgress.RestorePersistentProgress();
        SceneManager.LoadScene("Gameplay_Level1_Repaired");
    }

    private void EnterBeach()
    {
        if (!EcoProgressSave.BeachUnlocked)
        {
            if (statusText != null) statusText.text = "Clean both Park areas to unlock the Beach.";
            return;
        }
        GameRunProgress.RestorePersistentProgress();
        BeachLevelBootstrap.LoadFromMap();
    }

    private void EnterCity()
    {
        if (!EcoProgressSave.CityUnlocked)
        {
            if (statusText != null) statusText.text = "Complete the Beach to unlock City.";
            return;
        }
        GameRunProgress.RestorePersistentProgress();
        SceneManager.LoadScene("City");
    }

    private void RecruitCleaner()
    {
        if (!EcoProgressSave.TryRecruitWorker(50)) return;
        RefreshInterface();
        if (statusText != null) statusText.text = "A new cleaner is ready to help on the Beach.";
    }

    private static TMP_Text AddText(Transform parent, string name, string content, Vector2 position, Vector2 size, float fontSize, Vector2 anchor, TextAlignmentOptions alignment)
    {
        GameObject textObject = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(parent, false);
        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = anchor;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        TMP_Text text = textObject.GetComponent<TMP_Text>();
        if (TMP_Settings.defaultFontAsset != null) text.font = TMP_Settings.defaultFontAsset;
        text.text = content;
        text.fontSize = fontSize;
        text.color = Color.white;
        text.alignment = alignment;
        text.outlineWidth = 0.16f;
        text.outlineColor = Color.black;
        return text;
    }

    private static Button AddButton(Transform parent, string name, string label, Vector2 position, Vector2 size, Vector2 anchor)
    {
        GameObject buttonObject = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        buttonObject.transform.SetParent(parent, false);
        RectTransform rect = buttonObject.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = anchor;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        Image image = buttonObject.GetComponent<Image>();
        image.color = new Color(0.16f, 0.38f, 0.27f, 0.96f);
        Button button = buttonObject.GetComponent<Button>();
        button.targetGraphic = image;
        GameObject labelObject = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        labelObject.transform.SetParent(buttonObject.transform, false);
        RectTransform labelRect = labelObject.GetComponent<RectTransform>();
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = Vector2.zero;
        labelRect.offsetMax = Vector2.zero;
        TMP_Text text = labelObject.GetComponent<TMP_Text>();
        if (TMP_Settings.defaultFontAsset != null) text.font = TMP_Settings.defaultFontAsset;
        text.text = label;
        text.fontSize = 24f;
        text.fontStyle = FontStyles.Bold;
        text.color = Color.white;
        text.alignment = TextAlignmentOptions.Center;
        return button;
    }

    private static GameObject MakePrimitive(PrimitiveType type, string name, Vector3 position, Vector3 scale, Material material)
    {
        GameObject result = GameObject.CreatePrimitive(type);
        result.name = name;
        result.transform.position = position;
        result.transform.localScale = scale;
        result.GetComponent<Renderer>().sharedMaterial = material;
        Collider collider = result.GetComponent<Collider>();
        if (collider != null) collider.enabled = false;
        return result;
    }

    private static Material CreateMaterial(Color color)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        return new Material(shader) { color = color };
    }
}
