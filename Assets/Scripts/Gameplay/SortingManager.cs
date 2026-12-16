using System.Collections;
using System.Collections.Generic;
using EcoClean.Victory;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Owns sorting, progress and the two-area completion flow.</summary>
public sealed class SortingManager : MonoBehaviour
{
    public static SortingManager Instance { get; private set; }

    [Header("Sorting UI")]
    public TMP_Text scoreText;
    public TMP_Text feedbackText;
    [Header("Park Cleaning Progress")]
    [SerializeField] private TMP_Text progressText;
    [SerializeField] private Image progressFill;

    private readonly HashSet<int> cleanedArea1 = new HashSet<int>();
    private readonly HashSet<int> cleanedArea2 = new HashSet<int>();
    private WasteItem selectedWaste;
    private PlayerMovement player;
    private Area2EntranceGate entranceGate;
    private int score;
    private int totalArea1;
    private int totalArea2;
    private bool area1Complete;
    private bool area2Complete;
    private bool completionUiOpen;
    private bool showingIntro, cityIntroduced;
    private CityLife cityLife;
    private Vector3 parkStart;
    private float streetTime;
    private bool briefing;

    private CanvasGroup popupGroup;
    private RectTransform popupCard;
    private TMP_Text popupTitle;
    private TMP_Text popupBody;
    private TMP_Text popupButtonText;
    private Button popupButton;
    private int area1PopupPhase;

    [SerializeField, Min(0.5f)] private float interactionRange = 2.4f;
    private WasteItem[] wasteItems;
    private SortingBin[] bins;
    [Header("Area Audio")]
    [SerializeField, Range(0f, 1f)] private float ambienceVolume = 0.38f;
    [SerializeField, Range(0f, 1f)] private float cityVolume = 0.68f;
    private AudioSource parkLoop, cityLoop;
    private float cityMix;
    private AudioSource effects;
    private AudioClip pickup, deposit, gain, loss;
    private TMP_Text prompt;
    private float feedbackUntil;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    private void Start()
    {
        player = FindFirstObjectByType<PlayerMovement>();
        entranceGate = FindFirstObjectByType<Area2EntranceGate>();
        if (player) parkStart = player.transform.position;
        if (entranceGate) cityLife = new CityLife(entranceGate.transform);
        totalArea1 = CountWaste(ParkArea.Area1);
        totalArea2 = CountWaste(ParkArea.Area2);
        UpdateScore();
        UpdateProgress();
        wasteItems = FindObjectsByType<WasteItem>(FindObjectsSortMode.None);
        bins = FindObjectsByType<SortingBin>(FindObjectsSortMode.None);
        cityMix = GetActiveArea() == ParkArea.Area2 ? 1f : 0f;
        parkLoop = StartAmbience("ParkAmbience", ambienceVolume * (1f - cityMix));
        cityLoop = StartAmbience("CityAmbience", cityVolume * cityMix);
        effects = gameObject.AddComponent<AudioSource>();
        effects.spatialBlend = 0f;
        pickup = Resources.Load<AudioClip>("WastePickup");
        deposit = Resources.Load<AudioClip>("BinDrop");
        gain = Resources.Load<AudioClip>("ScoreGain");
        loss = Resources.Load<AudioClip>("ScoreLoss");
        if (!pickup || !deposit || !gain || !loss)
            Debug.LogWarning("Missing sorting sounds in Assets/Audio/Resources.", this);
        BuildPrompt();
        if (player && GetActiveArea() == ParkArea.Area1) BeginIntro(false);
    }

    private AudioSource StartAmbience(string resource, float volume)
    {
        var clip = Resources.Load<AudioClip>(resource);
        if (!clip)
        {
            Debug.LogWarning(resource + " is missing from Assets/Audio/Resources.", this);
            return null;
        }

        var source = gameObject.AddComponent<AudioSource>();
        source.clip = clip;
        source.spatialBlend = 0f;
        source.volume = volume;
        source.loop = true;
        source.Play();
        return source;
    }

    private void UpdateAmbience(ParkArea area)
    {
        // Reverse smoothly if the player turns around mid-crossing.
        float target = area == ParkArea.Area2 ? 1f : 0f;
        // Start with the passing car and horn on each full entry.
        if (cityLoop && target > 0f && cityMix == 0f && Time.deltaTime > 0f)
            cityLoop.timeSamples = 0;
        cityMix = Mathf.MoveTowards(cityMix, target, Time.deltaTime / 1.5f);
        if (parkLoop) parkLoop.volume = ambienceVolume * (1f - cityMix);
        if (cityLoop) cityLoop.volume = cityVolume * cityMix;
    }

    private void BuildPrompt()
    {
        // Replace the narrow label over the player with a screen-space prompt.
        if (feedbackText) feedbackText.enabled = false;
        var hud = new GameObject("Sorting HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        hud.transform.SetParent(transform, false);
        var canvas = hud.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 5;
        var scaler = hud.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600, 900);
        scaler.matchWidthOrHeight = 0.5f;

        var panel = new GameObject("Interaction", typeof(RectTransform), typeof(Image));
        panel.transform.SetParent(hud.transform, false);
        var rect = panel.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.18f, 0);
        rect.anchorMax = new Vector2(0.82f, 0);
        rect.pivot = new Vector2(0.5f, 0);
        rect.sizeDelta = new Vector2(0, 84);
        rect.anchoredPosition = new Vector2(0, 42);
        var background = panel.GetComponent<Image>();
        background.color = new Color(0.01f, 0.16f, 0.10f, 0.93f);
        background.raycastTarget = false;
        prompt = CreatePopupText(rect, "Action", Vector2.zero, Vector2.zero, 32,
            FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
        Stretch(prompt.rectTransform);
        prompt.margin = new Vector4(14, 4, 14, 4);
        prompt.enableAutoSizing = true;
        prompt.fontSizeMin = 18;
        prompt.fontSizeMax = 32;
        prompt.raycastTarget = false;
    }

    private T Nearest<T>(T[] targets) where T : MonoBehaviour
    {
        T nearest = null;
        float best = interactionRange * interactionRange;
        Vector3 origin = player.transform.position;
        foreach (T target in targets)
        {
            if (!target || !target.isActiveAndEnabled) continue;
            // Mesh pivots can be offset from the visible item.
            Vector3 point = target.TryGetComponent(out Collider shape) && shape.enabled
                ? shape.bounds.ClosestPoint(origin) : target.transform.position;
            float distance = (point - origin).sqrMagnitude;
            if (distance >= best) continue;
            best = distance;
            nearest = target;
        }
        return nearest;
    }

    private void Update()
    {
        if (!briefing)
        {
            UpdateAmbience(GetActiveArea());
            if (cityLife != null)
                cityLife.Animate(streetTime += Time.deltaTime);
        }
        UpdateProgress();
        if (completionUiOpen || showingIntro || !player || Time.timeScale == 0) return;
        if (!cityIntroduced && entranceGate && GetActiveArea() == ParkArea.Area2)
        {
            cityIntroduced = true;
            BeginIntro(true);
            return;
        }
        bool interact = Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;
        const string key = "<color=#99FF87>[E]</color> ";
        if (!selectedWaste)
        {
            var item = Nearest(wasteItems);
            if (interact && item) SelectWaste(item);
            else if (Time.unscaledTime >= feedbackUntil)
                prompt.text = item ? key + "Pick up " + item.category : "Walk near waste and press " + key + "to pick it up";
        }
        else
        {
            var bin = Nearest(bins);
            if (interact && bin) TrySort(bin);
            else if (Time.unscaledTime >= feedbackUntil)
                prompt.text = bin ? key + "Put " + selectedWaste.category + " in " + bin.acceptsCategory + " bin"
                    : "Carrying " + selectedWaste.category + "   |   Press " + key + "at a bin";
        }
    }

    private void BeginIntro(bool city)
    {
        var cam = Camera.main;
        if (!cam || !cam.TryGetComponent(out ThirdPersonCameraFollow follow) || !follow.enabled) return;
        Vector3 origin = city ? entranceGate.transform.position : player.transform.position;
        StartCoroutine(Flyover(cam, follow, origin, city));
    }

    private IEnumerator Flyover(Camera cam, ThirdPersonCameraFollow follow, Vector3 origin, bool city)
    {
        showingIntro = true;
        player.SetMovementLocked(true);
        Vector3 position = cam.transform.position;
        Quaternion rotation = cam.transform.rotation;
        float fov = cam.fieldOfView;
        follow.enabled = false;
        var hud = scoreText ? scoreText.canvas.rootCanvas : null;
        bool restoreHud = hud && hud.enabled;
        if (hud) hud.enabled = false;
        var panel = prompt.transform.parent.gameObject;
        panel.SetActive(false);
        var overlay = new GameObject("Area introduction", typeof(RectTransform), typeof(Image));
        overlay.transform.SetParent(panel.transform.parent, false);
        Stretch((RectTransform)overlay.transform);
        var shade = overlay.GetComponent<Image>();
        var title = CreatePopupText(overlay.transform, "Location", Vector2.zero, Vector2.zero,
            62, FontStyles.Bold, Color.white, TextAlignmentOptions.BottomLeft);
        Stretch(title.rectTransform);
        title.margin = new Vector4(78, 0, 60, 102);
        title.text = city ? "<size=45%><color=#AEFFAF>AREA  02</color></size>\nCity Promenade"
                          : "<size=45%><color=#AEFFAF>AREA  01</color></size>\nEco Park";
        var skip = CreatePopupText(overlay.transform, "Skip", Vector2.zero, Vector2.zero,
            25, FontStyles.Bold, Color.white, TextAlignmentOptions.BottomRight);
        Stretch(skip.rectTransform);
        skip.margin = new Vector4(0, 0, 60, 40);
        skip.text = "[SPACE]  Skip";
        float duration = city ? MayorStory.Duration : EcoCleanFlyover.Duration;
        MayorStory story = null;
        AudioSource voice = null;
        var hidden = EcoCleanFlyover.HideForeground(gameObject.scene, player);
        try
        {
            if (city)
            {
                if (cityLife == null) cityLife = new CityLife(entranceGate.transform);
                story = new MayorStory(cam, origin, parkStart, cityLife);
                title.gameObject.SetActive(false);
                var track = Resources.Load<AudioClip>("MayorBriefing");
                if (track)
                {
                    briefing = true;
                    if (parkLoop) parkLoop.volume = 0;
                    if (cityLoop) cityLoop.volume = 0;
                    voice = gameObject.AddComponent<AudioSource>();
                    voice.clip = track;
                    voice.Play();
                }
            }
            for (float t = 0; t < duration; t += Time.unscaledDeltaTime)
            {
                if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame) break;
                if (story != null) story.Frame(streetTime = t);
                else EcoCleanFlyover.Frame(cam, false, origin, t);
                float fade = Mathf.Clamp01(Mathf.Min(t / .55f, (duration-t)/.45f));
                shade.color = new Color(.01f,.05f,.035f,1f-.86f*fade);
                title.alpha = Mathf.Clamp01(Mathf.Min((t-.35f)*2, 4.6f-t));
                skip.alpha = fade;
                yield return null;
            }
        }
        finally
        {
            story?.Close();
            if (voice)
            {
                voice.Stop();
                Destroy(voice);
            }
            briefing = false;
            if (city)
            {
                cityMix = 1f;
                UpdateAmbience(GetActiveArea());
            }
            if (cam)
            {
                cam.transform.SetPositionAndRotation(position, rotation);
                cam.fieldOfView = fov;
            }
            foreach (var item in hidden) if (item) item.forceRenderingOff = false;
            if (follow) follow.enabled = true;
            if (restoreHud && hud) hud.enabled = true;
            if (panel) panel.SetActive(true);
            if (overlay) Destroy(overlay);
            if (player) player.SetMovementLocked(false);
            showingIntro = false;
        }
    }

    private void Feedback(string message)
    {
        prompt.text = message;
        feedbackUntil = Time.unscaledTime + 1.2f;
    }

    private IEnumerator PlayResult(AudioClip result)
    {
        if (deposit) effects.PlayOneShot(deposit, 0.85f);
        yield return new WaitForSecondsRealtime(0.15f);
        if (result) effects.PlayOneShot(result, 0.75f);
    }

    private void OnDestroy()
    {
        cityLife?.Dispose();
        if (Instance == this) Instance = null;
    }

    public void SelectWaste(WasteItem waste)
    {
        if (!waste || !waste.isActiveAndEnabled || selectedWaste || completionUiOpen || showingIntro || !prompt) return;
        selectedWaste = waste;
        waste.gameObject.SetActive(false);
        if (pickup) effects.PlayOneShot(pickup, 0.8f);
        feedbackUntil = 0;
        prompt.text = "Carrying " + waste.category + "   |   Press [E] at a bin";
    }

    public void TrySort(SortingBin bin)
    {
        if (completionUiOpen || showingIntro) return;
        if (bin == null || selectedWaste == null)
        {
            Feedback("Pick up waste first with [E]");
            return;
        }

        if (bin.area != selectedWaste.area)
        {
            Feedback("Use the sorting station in the original area");
            return;
        }

        if (bin.acceptsCategory == selectedWaste.category)
        {
            WasteItem sortedWaste = selectedWaste;
            score += 10;
            HashSet<int> cleaned = sortedWaste.area == ParkArea.Area2 ? cleanedArea2 : cleanedArea1;
            cleaned.Add(sortedWaste.GetInstanceID());
            Destroy(sortedWaste.gameObject);
            Feedback("<color=#99FF87>+10 points</color>   Correct bin!");
            StartCoroutine(PlayResult(gain));
        }
        else
        {
            score -= 5;
            selectedWaste.gameObject.SetActive(true);
            Feedback("<color=#FFB49C>-5 points</color>   Wrong bin. Waste returned.");
            StartCoroutine(PlayResult(loss));
        }

        selectedWaste = null;
        UpdateScore();
        UpdateProgress();
        CheckCompletion();
    }

    private void CheckCompletion()
    {
        if (!area1Complete && totalArea1 > 0 && cleanedArea1.Count >= totalArea1)
        {
            area1Complete = true;
            area1PopupPhase = 0;
            prompt.transform.parent.gameObject.SetActive(false);
            ShowArea1Completion();
        }

        if (!area2Complete && totalArea2 > 0 && cleanedArea2.Count >= totalArea2)
        {
            area2Complete = true;
            int completedCount = cleanedArea1.Count + cleanedArea2.Count;
            int totalCount = totalArea1 + totalArea2;
            float percentage = completedCount * 100f / Mathf.Max(1, totalCount);
            VictoryResultsHandoff.Set(score, completedCount, totalCount, percentage);
            prompt.transform.parent.gameObject.SetActive(false);
            ShowArea2Completion();
        }
    }

    private void ShowArea1Completion()
    {
        BuildCompletionUiIfNeeded();
        completionUiOpen = true;
        area1PopupPhase = 1;
        popupTitle.text = "CONGRATULATIONS!";
        popupBody.text = "You've successfully cleaned Area 1!\n\nYour hard work has made this park beautiful again.";
        popupButtonText.text = "CONTINUE";
        ShowPopup();
        if (player != null) player.SetMovementLocked(true);
    }

    private void AdvanceArea1Popup()
    {
        if (area1PopupPhase == 1)
        {
            area1PopupPhase = 2;
            popupTitle.text = "AREA 2 IS READY!";
            popupBody.text = "Continue your environmental adventure through the gate.";
            popupButtonText.text = "OPEN THE GATE";
            StartCoroutine(AnimatePopupIn());
            return;
        }

        popupButton.interactable = false;
        StartCoroutine(ClosePopupAndOpenGate());
    }

    private IEnumerator ClosePopupAndOpenGate()
    {
        yield return AnimatePopupOut();
        completionUiOpen = false;
        prompt.transform.parent.gameObject.SetActive(true);
        if (entranceGate == null) entranceGate = FindFirstObjectByType<Area2EntranceGate>();
        if (entranceGate != null)
        {
            entranceGate.Unlock();
            while (entranceGate.IsAnimating) yield return null;
        }
        if (player != null) player.SetMovementLocked(false);
        popupButton.interactable = true;
    }

    private void ShowArea2Completion()
    {
        BuildCompletionUiIfNeeded();
        completionUiOpen = true;
        if (player != null) player.SetMovementLocked(true);
        popupButton.gameObject.SetActive(false);
        popupTitle.text = "AREA 2 COMPLETE!";
        popupBody.text = "Amazing work! You've cleaned the whole park.\n\nYour results are ready.";
        ShowPopup();
        popupButton.gameObject.SetActive(false);
        StartCoroutine(LoadVictoryAfterCelebration());
    }

    private IEnumerator LoadVictoryAfterCelebration()
    {
        yield return new WaitForSecondsRealtime(2.6f);
        yield return AnimatePopupOut();
        SceneManager.LoadScene("Victory");
    }

    private void BuildCompletionUiIfNeeded()
    {
        if (popupGroup != null) return;

        GameObject canvasObject = new GameObject("Area Completion Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        if (EventSystem.current == null)
        {
            GameObject eventSystem = new GameObject("Area Completion EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            eventSystem.transform.SetParent(transform, false);
        }

        GameObject overlay = new GameObject("Completion Overlay", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
        overlay.transform.SetParent(canvasObject.transform, false);
        RectTransform overlayRect = overlay.GetComponent<RectTransform>();
        Stretch(overlayRect);
        overlay.GetComponent<Image>().color = new Color(0.018f, 0.055f, 0.045f, 0.78f);
        popupGroup = overlay.GetComponent<CanvasGroup>();
        popupGroup.alpha = 0f;
        popupGroup.interactable = false;
        popupGroup.blocksRaycasts = false;

        GameObject card = new GameObject("Completion Card", typeof(RectTransform), typeof(Image));
        card.transform.SetParent(overlay.transform, false);
        popupCard = card.GetComponent<RectTransform>();
        popupCard.anchorMin = popupCard.anchorMax = new Vector2(0.5f, 0.5f);
        popupCard.pivot = new Vector2(0.5f, 0.5f);
        popupCard.sizeDelta = new Vector2(760f, 480f);
        popupCard.anchoredPosition = Vector2.zero;
        card.GetComponent<Image>().color = new Color(0.055f, 0.19f, 0.145f, 1f);

        GameObject accent = new GameObject("Card Accent", typeof(RectTransform), typeof(Image));
        accent.transform.SetParent(card.transform, false);
        RectTransform accentRect = accent.GetComponent<RectTransform>();
        accentRect.anchorMin = new Vector2(0f, 1f);
        accentRect.anchorMax = new Vector2(1f, 1f);
        accentRect.pivot = new Vector2(0.5f, 1f);
        accentRect.sizeDelta = new Vector2(0f, 10f);
        accentRect.anchoredPosition = Vector2.zero;
        accent.GetComponent<Image>().color = new Color(0.52f, 0.82f, 0.43f, 1f);

        popupTitle = CreatePopupText(card.transform, "Completion Title", new Vector2(0f, 125f), new Vector2(660f, 82f), 42f, FontStyles.Bold, new Color(0.93f, 0.98f, 0.83f, 1f), TextAlignmentOptions.Center);
        popupBody = CreatePopupText(card.transform, "Completion Message", new Vector2(0f, 15f), new Vector2(630f, 190f), 26f, FontStyles.Normal, Color.white, TextAlignmentOptions.Center);

        GameObject buttonObject = new GameObject("Continue Button", typeof(RectTransform), typeof(Image), typeof(Button));
        buttonObject.transform.SetParent(card.transform, false);
        RectTransform buttonRect = buttonObject.GetComponent<RectTransform>();
        buttonRect.anchorMin = buttonRect.anchorMax = new Vector2(0.5f, 0f);
        buttonRect.pivot = new Vector2(0.5f, 0f);
        buttonRect.sizeDelta = new Vector2(270f, 68f);
        buttonRect.anchoredPosition = new Vector2(0f, 44f);
        Image buttonImage = buttonObject.GetComponent<Image>();
        buttonImage.color = new Color(0.47f, 0.74f, 0.36f, 1f);
        popupButton = buttonObject.GetComponent<Button>();
        popupButton.targetGraphic = buttonImage;
        ColorBlock colors = popupButton.colors;
        colors.normalColor = new Color(0.47f, 0.74f, 0.36f, 1f);
        colors.highlightedColor = new Color(0.59f, 0.84f, 0.45f, 1f);
        colors.pressedColor = new Color(0.32f, 0.61f, 0.27f, 1f);
        popupButton.colors = colors;
        popupButton.onClick.AddListener(AdvanceArea1Popup);
        popupButtonText = CreatePopupText(buttonObject.transform, "Button Label", Vector2.zero, Vector2.zero, 23f, FontStyles.Bold, new Color(0.035f, 0.12f, 0.085f, 1f), TextAlignmentOptions.Center);
        Stretch(popupButtonText.rectTransform);
        popupButtonText.text = "CONTINUE";
    }

    private static TMP_Text CreatePopupText(Transform parent, string name, Vector2 position, Vector2 size, float fontSize, FontStyles style, Color color, TextAlignmentOptions alignment)
    {
        GameObject textObject = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(parent, false);
        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        if (TMP_Settings.defaultFontAsset != null) text.font = TMP_Settings.defaultFontAsset;
        text.fontSize = fontSize;
        text.fontStyle = style;
        text.color = color;
        text.alignment = alignment;
        text.textWrappingMode = TextWrappingModes.Normal;
        return text;
    }

    private void ShowPopup()
    {
        popupGroup.gameObject.SetActive(true);
        popupButton.gameObject.SetActive(true);
        popupGroup.alpha = 0f;
        popupGroup.interactable = true;
        popupGroup.blocksRaycasts = true;
        popupCard.localScale = Vector3.one * 0.84f;
        StartCoroutine(AnimatePopupIn());
    }

    private IEnumerator AnimatePopupIn()
    {
        if (popupGroup == null) yield break;
        popupGroup.gameObject.SetActive(true);
        popupGroup.interactable = false;
        popupGroup.blocksRaycasts = true;
        float elapsed = 0f;
        while (elapsed < 0.38f)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / 0.38f);
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            popupGroup.alpha = t;
            popupCard.localScale = Vector3.one * Mathf.Lerp(0.84f, 1f, eased);
            yield return null;
        }
        popupGroup.alpha = 1f;
        popupCard.localScale = Vector3.one;
        popupGroup.interactable = true;
    }

    private IEnumerator AnimatePopupOut()
    {
        if (popupGroup == null) yield break;
        popupGroup.interactable = false;
        popupGroup.blocksRaycasts = false;
        float startingAlpha = popupGroup.alpha;
        float elapsed = 0f;
        while (elapsed < 0.22f)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / 0.22f);
            popupGroup.alpha = Mathf.Lerp(startingAlpha, 0f, t);
            popupCard.localScale = Vector3.Lerp(Vector3.one, Vector3.one * 0.94f, t);
            yield return null;
        }
        popupGroup.alpha = 0f;
        popupGroup.gameObject.SetActive(false);
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static int CountWaste(ParkArea area)
    {
        int count = 0;
        foreach (WasteItem item in FindObjectsByType<WasteItem>(FindObjectsSortMode.None))
        {
            if (item != null && item.isActiveAndEnabled && item.gameObject.activeInHierarchy && item.area == area) count++;
        }
        return count;
    }

    private void UpdateScore()
    {
        if (scoreText != null) scoreText.text = "<size=68%><color=#A9CDB7><b>SCORE</b></color></size>\n<size=140%><color=#EAF8EE><b>" + score + "</b></color></size>";
    }

    private void UpdateProgress()
    {
        if (progressText == null && progressFill == null) return;
        ParkArea active = GetActiveArea();
        int cleaned = active == ParkArea.Area2 ? cleanedArea2.Count : cleanedArea1.Count;
        int total = active == ParkArea.Area2 ? totalArea2 : totalArea1;
        int percentage = total > 0 ? Mathf.RoundToInt(cleaned * 100f / total) : 0;
        if (progressText != null) progressText.text = "AREA " + (active == ParkArea.Area2 ? "2" : "1") + " CLEANED: " + cleaned + " / " + total + " (" + percentage + "%)";
        if (progressFill != null) progressFill.fillAmount = total > 0 ? Mathf.Clamp01((float)cleaned / total) : 0f;
    }

    private ParkArea GetActiveArea()
    {
        if (player == null) player = FindFirstObjectByType<PlayerMovement>();
        if (player == null) return ParkArea.Area1;
        if (entranceGate == null) entranceGate = FindFirstObjectByType<Area2EntranceGate>();
        float entryX = entranceGate != null ? entranceGate.transform.position.x : 25f;
        return player.transform.position.x >= entryX + 0.55f ? ParkArea.Area2 : ParkArea.Area1;
    }
}
