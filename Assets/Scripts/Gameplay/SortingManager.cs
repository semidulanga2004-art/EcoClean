using System.Collections;
using System.Collections.Generic;
using EcoClean.Victory;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.Video;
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
    private int totalPenalties;
    private int totalArea1;
    private int totalArea2;
    private bool area1Complete;
    private bool area2Complete;
    private bool completionUiOpen;

    private CanvasGroup popupGroup;
    private RectTransform popupCard;
    private TMP_Text popupTitle;
    private TMP_Text popupBody;
    private TMP_Text popupButtonText;
    private Button popupButton;
    private int area1PopupPhase;

    private bool introPlaying;
    public bool ClockPaused => introPlaying || completionUiOpen || (entranceGate && entranceGate.IsAnimating);
    private AudioSource effects;
    private AudioClip pickup, drop, gain, loss;
    [SerializeField, Min(.5f)] private float interactionRange = 2.4f;
    private WasteItem[] wasteItems;
    private SortingBin[] bins;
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

    private TMP_FontAsset parkFont;

    private void StyleParkText()
    {
        parkFont = Resources.Load<TMP_FontAsset>("ParkLettering");
        foreach (var label in new[] { scoreText, progressText })
        {
            if (!label) continue;
            if (parkFont) label.font = parkFont;
            label.fontStyle = FontStyles.Normal;
            label.color = new Color32(255, 249, 221, 255);
            label.enableAutoSizing = true;
            label.fontSizeMax = label == scoreText ? 28 : 23;
            label.fontSizeMin = 14;
        }

        // The physical boards use legacy TextMesh, which needs the source font.
        var signFont = Resources.Load<Font>("LilitaOne-Regular");
        if (!signFont) return;
        foreach (var root in gameObject.scene.GetRootGameObjects())
        foreach (var sign in root.GetComponentsInChildren<TextMesh>(true))
        {
            if (!sign.TryGetComponent(out MeshRenderer signRenderer)) continue;
            string boardName = sign.name == "GateStateLabel" ? "Welcome sign board" :
                sign.name == "Garden sign lettering" ? "Garden sign plate" : null;
            var board = boardName != null ? sign.transform.parent.Find(boardName) : null;
            if (board && Camera.main) sign.gameObject.AddComponent<ParkSignFace>().Bind(board, Camera.main);
            float width = board ? board.localScale.z * .90f : signRenderer.localBounds.size.x;
            sign.font = signFont;
            sign.fontStyle = FontStyle.Normal;
            signRenderer.sharedMaterial = signFont.material;
            float newWidth = signRenderer.localBounds.size.x;
            if (width > 0 && newWidth > width) sign.characterSize *= width / newWidth;
        }
    }

    private void Start()
    {
        player = FindFirstObjectByType<PlayerMovement>();
        entranceGate = FindFirstObjectByType<Area2EntranceGate>();
        StyleParkText();
        totalArea1 = CountWaste(ParkArea.Area1);
        totalArea2 = CountWaste(ParkArea.Area2);
        UpdateScore();
        UpdateProgress();
        wasteItems = FindObjectsByType<WasteItem>(FindObjectsSortMode.None);
        bins = FindObjectsByType<SortingBin>(FindObjectsSortMode.None);
        SortingStationBoard.Install(bins, parkFont, Camera.main);
        BuildPrompt();
        effects = gameObject.AddComponent<AudioSource>();
        pickup = Resources.Load<AudioClip>("WastePickup");
        drop = Resources.Load<AudioClip>("BinDrop");
        gain = Resources.Load<AudioClip>("ScoreGain");
        loss = Resources.Load<AudioClip>("ScoreLoss");
        var birds = gameObject.AddComponent<AudioSource>();
        birds.clip = Resources.Load<AudioClip>("ParkAmbience");
        birds.volume = .38f;
        birds.loop = true;
        birds.Play();
        if (player && Camera.main && GetActiveArea() == ParkArea.Area1)
            StartCoroutine(PlayParkIntro(Camera.main));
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
        prompt = CreatePopupText(rect, "Action", Vector2.zero, Vector2.zero, 35,
            FontStyles.Bold, new Color32(255, 249, 221, 255), TextAlignmentOptions.Center);
        Stretch(prompt.rectTransform);
        prompt.margin = new Vector4(14, 4, 14, 4);
        prompt.enableAutoSizing = true;
        prompt.fontSizeMin = 18;
        prompt.fontSizeMax = 35;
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

        UpdateProgress();
        if (introPlaying || completionUiOpen || !player || Time.timeScale == 0) return;
        bool interact = Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;
        const string key = "<color=#FFD85C>[E]</color> ";
        if (!selectedWaste)
        {
            var item = Nearest(wasteItems);
            if (interact && item) SelectWaste(item);
            else if (Time.unscaledTime >= feedbackUntil)
                prompt.text = item ? key + "Pick up " + item.category : "Stand near litter and press " + key + "to pick it up";
        }
        else
        {
            var bin = Nearest(bins);
            if (interact && bin) TrySort(bin);
            else if (Time.unscaledTime >= feedbackUntil)
                prompt.text = bin ? key + "Put " + selectedWaste.category + " in " + bin.acceptsCategory + " bin"
                    : "Carrying " + selectedWaste.category + "   |   Press " + key + "at the matching bin";
        }
    }

    private void Feedback(string message)
    {
        prompt.text = message;
        feedbackUntil = Time.unscaledTime + 1.2f;
    }

    private IEnumerator PlayParkIntro(Camera cam)
    {
        var movie = gameObject.AddComponent<VideoPlayer>();
        movie.playOnAwake = false;
        movie.source = VideoSource.Url;
        movie.url = Application.streamingAssetsPath + "/EcoPark.mp4";
        movie.renderMode = VideoRenderMode.CameraNearPlane;
        movie.targetCamera = cam;
        movie.aspectRatio = VideoAspectRatio.FitInside;
        // The live birdsong continues seamlessly when the film ends or is skipped.
        movie.audioOutputMode = VideoAudioOutputMode.None;
        bool finished = false;
        movie.loopPointReached += _ => finished = true;
        movie.errorReceived += (_, message) =>
        {
            Debug.LogWarning("Park intro unavailable. " + message, this);
            finished = true;
        };
        var hud = scoreText && scoreText.canvas ? scoreText.canvas.rootCanvas : null;
        bool hudWasVisible = hud && hud.enabled;
        var follow = cam.GetComponent<ThirdPersonCameraFollow>();
        bool restoreFollow = follow && follow.enabled;
        var hintCanvas = new GameObject("Park intro", typeof(RectTransform), typeof(Canvas));
        hintCanvas.transform.SetParent(transform, false);
        hintCanvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var hint = CreatePopupText(hintCanvas.transform, "Skip", Vector2.zero,
            new Vector2(190, 40), 18, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
        hint.rectTransform.anchorMin = hint.rectTransform.anchorMax = Vector2.right;
        hint.rectTransform.anchoredPosition = new Vector2(-100, 32);
        hint.text = "[SPACE]  Skip";
        hint.outlineWidth = .22f;
        prompt.transform.parent.gameObject.SetActive(false);
        introPlaying = true;
        player.SetMovementLocked(true);
        if (restoreFollow) follow.enabled = false;
        if (hudWasVisible) hud.enabled = false;
        try
        {
            movie.Play();
            float timeout = Time.realtimeSinceStartup + 12f;
            while (!finished && Time.realtimeSinceStartup < timeout)
            {
                if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame) break;
                yield return null;
            }
        }
        finally
        {
            if (movie) { movie.Stop(); Destroy(movie); }
            if (hintCanvas) Destroy(hintCanvas);
            if (hudWasVisible && hud) hud.enabled = true;
            if (restoreFollow && follow) follow.enabled = true;
            if (player) player.SetMovementLocked(false);
            if (prompt) prompt.transform.parent.gameObject.SetActive(true);
            introPlaying = false;
        }
    }

    private IEnumerator PlaySortResult(AudioClip result)
    {
        effects.PlayOneShot(drop, .85f);
        yield return new WaitForSecondsRealtime(.15f);
        effects.PlayOneShot(result, .75f);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void SelectWaste(WasteItem waste)
    {
        if (Time.timeScale == 0 || !waste || !waste.isActiveAndEnabled || selectedWaste || introPlaying || completionUiOpen || !prompt) return;
        selectedWaste = waste;
        waste.gameObject.SetActive(false);
        if (pickup) effects.PlayOneShot(pickup, 0.8f);
        feedbackUntil = 0;
        prompt.text = "Carrying " + waste.category + "   |   Press [E] at the matching bin";
    }

    public void TrySort(SortingBin bin)
    {
        if (introPlaying || completionUiOpen) return;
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
            StartCoroutine(PlaySortResult(gain));
        }
        else
        {
            int lost = DeductPoints(5);
            selectedWaste.gameObject.SetActive(true);
            Feedback(lost > 0 ? $"<color=#FFB49C>-{lost} points</color>   Wrong bin. Waste returned."
                : "Wrong bin. Waste returned. Score stays at zero.");
            StartCoroutine(PlaySortResult(loss));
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
            VictoryResultsHandoff.Set(score, completedCount, totalCount, percentage, totalPenalties);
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

        popupTitle = CreatePopupText(card.transform, "Completion Title", new Vector2(0f, 125f), new Vector2(660f, 82f), 42f, FontStyles.Bold, new Color32(255, 216, 92, 255), TextAlignmentOptions.Center);
        popupBody = CreatePopupText(card.transform, "Completion Message", new Vector2(0f, 15f), new Vector2(630f, 190f), 26f, FontStyles.Normal, Color.white, TextAlignmentOptions.Center);

        GameObject buttonObject = new GameObject("Continue Button", typeof(RectTransform), typeof(Image), typeof(Button));
        buttonObject.transform.SetParent(card.transform, false);
        RectTransform buttonRect = buttonObject.GetComponent<RectTransform>();
        buttonRect.anchorMin = buttonRect.anchorMax = new Vector2(0.5f, 0f);
        buttonRect.pivot = new Vector2(0.5f, 0f);
        buttonRect.sizeDelta = new Vector2(270f, 68f);
        buttonRect.anchoredPosition = new Vector2(0f, 44f);
        Image buttonImage = buttonObject.GetComponent<Image>();
        buttonImage.color = new Color32(255, 210, 85, 255);
        popupButton = buttonObject.GetComponent<Button>();
        popupButton.targetGraphic = buttonImage;
        ColorBlock colors = popupButton.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1f, .95f, .8f, 1f);
        colors.pressedColor = new Color(.85f, .8f, .7f, 1f);
        popupButton.colors = colors;
        popupButton.onClick.AddListener(AdvanceArea1Popup);
        popupButtonText = CreatePopupText(buttonObject.transform, "Button Label", Vector2.zero, Vector2.zero, 23f, FontStyles.Bold, new Color(0.035f, 0.12f, 0.085f, 1f), TextAlignmentOptions.Center);
        Stretch(popupButtonText.rectTransform);
        popupButtonText.text = "CONTINUE";
    }

    private TMP_Text CreatePopupText(Transform parent, string name, Vector2 position, Vector2 size, float fontSize, FontStyles style, Color color, TextAlignmentOptions alignment)
    {
        GameObject textObject = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(parent, false);
        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        if (parkFont) text.font = parkFont;
        text.fontSize = fontSize;
        text.fontStyle = parkFont ? FontStyles.Normal : style;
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

    private int DeductPoints(int requested)
    {
        int lost = Mathf.Clamp(requested, 0, score);
        score -= lost;
        totalPenalties += lost;
        return lost;
    }

    public void ApplyTimePenalty(int points)
    {
        int lost = DeductPoints(points);
        UpdateScore();
        Feedback(lost > 0 ? $"<color=#FFB49C>Overtime! -{lost} points.</color>   Keep cleaning!"
            : "Overtime! Score stays at zero. Keep cleaning!");
    }

    private void UpdateScore()
    {
        if (scoreText != null) scoreText.text = "<size=68%><color=#BAEF78>SCORE</color></size>\n<size=140%><color=#FFD85C>" + score + "</color></size>";
    }

    private void UpdateProgress()
    {
        if (progressText == null && progressFill == null) return;
        ParkArea active = GetActiveArea();
        int cleaned = active == ParkArea.Area2 ? cleanedArea2.Count : cleanedArea1.Count;
        int total = active == ParkArea.Area2 ? totalArea2 : totalArea1;
        int percentage = total > 0 ? Mathf.RoundToInt(cleaned * 100f / total) : 0;
        if (progressText != null) progressText.text = "<color=#BAEF78>AREA " + (active == ParkArea.Area2 ? "2" : "1") + "</color> CLEANED: " + cleaned + " / " + total + " (" + percentage + "%)";
        if (progressFill != null)
        {
            progressFill.fillAmount = total > 0 ? Mathf.Clamp01((float)cleaned / total) : 0f;
            // The track uses a solid image without a sprite, so Unity ignores fillAmount.
            if (!progressFill.sprite)
            {
                progressFill.enabled = progressFill.fillAmount > 0;
                var bar = progressFill.rectTransform;
                bar.pivot = new Vector2(0,.5f);
                bar.anchoredPosition = new Vector2(2,0);
                bar.localScale = new Vector3(progressFill.fillAmount,1,1);
            }
        }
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
