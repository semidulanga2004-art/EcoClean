using System.Collections;
using System.Collections.Generic;
using UnityEngine.Video;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.InputSystem;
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
    private readonly HashSet<int>[] cleanedCityZones = { new HashSet<int>(), new HashSet<int>(), new HashSet<int>() };
    private readonly int[] cityZoneTotals = new int[3];
    private WasteItem clickSelection;
    private WastePickupController pickup;
    private BeachZoneManager beachZones;
    private AudioSource effects;
    private AudioClip gain, loss, drop;
    internal bool CarryEnabled => pickup != null && pickup.isActiveAndEnabled;
    internal bool HasSortingTarget => CarryEnabled && pickup.HasSortingTarget();
    internal bool InteractionBlocked => completionUiOpen || Time.timeScale <= 0f || !player || !player.isActiveAndEnabled || player.MovementLocked;

    internal const int PointsPerItem = 10;

    internal bool CanCollect(WasteItem item)
    {
        if (cityLevel) return item.cityZone == GetActiveCityZone();
        if (!beachLevel) return item.area == GetActiveArea() &&
            (item.area != ParkArea.Area2 || !entranceGate || entranceGate.IsUnlocked);
        return !beachZones || !beachZones.IsRestored(item.beachZone);
    }
    private PlayerMovement player;
    private Area2EntranceGate entranceGate;
    private int score;
    internal int CurrentScore => score;
    internal int DiveBonus { get; private set; }
    internal void RewardDive(int totalDelivered)
    {
        int total = totalDelivered * PointsPerItem;
        if (!beachLevel || total <= DiveBonus) return;
        score += total - DiveBonus;
        DiveBonus = total;
        if (effects && drop) effects.PlayOneShot(drop);
        if (effects && gain) effects.PlayOneShot(gain);
        UpdateScore();
    }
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
    private bool beachLevel;
    private bool cityLevel;

    public void ConfigureBeach(TMP_Text score, TMP_Text feedback, TMP_Text progress)
    {
        beachLevel = true;
        scoreText = score;
        feedbackText = feedback;
        progressText = progress;
    }

    public void ConfigureCity(TMP_Text score, TMP_Text feedback, TMP_Text progress)
    {
        cityLevel = true;
        scoreText = score;
        feedbackText = feedback;
        progressText = progress;
    }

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

    private IEnumerator PlayParkIntro(Camera cam)
    {
        var movie = gameObject.AddComponent<VideoPlayer>();
        movie.playOnAwake = false;
        movie.source = VideoSource.Url;
        movie.url = Application.streamingAssetsPath + "/EcoPark.mp4";
        // Shown full screen on a black overlay, so nothing of the scene shows around or before the film.
        movie.renderMode = VideoRenderMode.RenderTexture;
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
        var introCanvas = hintCanvas.GetComponent<Canvas>();
        introCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        introCanvas.sortingOrder = 100;
        var black = new GameObject("Black", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        black.transform.SetParent(hintCanvas.transform, false);
        black.color = Color.black;
        black.rectTransform.anchorMin = Vector2.zero; black.rectTransform.anchorMax = Vector2.one;
        black.rectTransform.offsetMin = black.rectTransform.offsetMax = Vector2.zero;
        var screen = new GameObject("Film", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
        screen.transform.SetParent(black.transform, false);
        var film = screen.GetComponent<RawImage>();
        film.enabled = false;
        var fitter = screen.GetComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        RenderTexture filmTexture = null;
        var hint = CreatePopupText(hintCanvas.transform, "Skip", Vector2.zero,
            new Vector2(190, 40), 18, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
        hint.rectTransform.anchorMin = hint.rectTransform.anchorMax = Vector2.right;
        hint.rectTransform.anchoredPosition = new Vector2(-100, 32);
        hint.text = "[SPACE]  Skip";
        hint.outlineWidth = .22f;
        introPlaying = true;
        player.SetMovementLocked(true);
        if (restoreFollow) follow.enabled = false;
        if (hudWasVisible) hud.enabled = false;
        try
        {
            movie.Prepare();
            float prepareTimeout = Time.realtimeSinceStartup + 5f;
            while (!movie.isPrepared && !finished && Time.realtimeSinceStartup < prepareTimeout) yield return null;
            if (movie.isPrepared)
            {
                filmTexture = new RenderTexture((int)movie.width, (int)movie.height, 0);
                movie.targetTexture = filmTexture;
                film.texture = filmTexture;
                film.enabled = true;
                fitter.aspectRatio = movie.height > 0 ? (float)movie.width / movie.height : 16f / 9f;
            }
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
            if (filmTexture) { filmTexture.Release(); Destroy(filmTexture); }
            if (hudWasVisible && hud) hud.enabled = true;
            if (restoreFollow && follow) follow.enabled = true;
            if (player) player.SetMovementLocked(false);
            introPlaying = false;
        }
    }

    private bool introPlaying;
    internal bool ClockPaused => introPlaying || InteractionBlocked || (entranceGate && entranceGate.IsAnimating);
    internal int OvertimeLost { get; private set; }

    private int DeductPoints(int requested)
    {
        int lost = Mathf.Clamp(requested, 0, score);
        score -= lost;
        return lost;
    }

    internal void ApplyTimePenalty(int points)
    {
        int lost = DeductPoints(points);
        OvertimeLost += lost;
        UpdateScore();
        if (feedbackText) feedbackText.text = $"Overtime: -{lost} points. Keep cleaning!";
    }

    private void Start()
    {
        beachLevel = beachLevel || SceneManager.GetActiveScene().name == "Beach";
        cityLevel = cityLevel || SceneManager.GetActiveScene().name == "City";
        player = FindFirstObjectByType<PlayerMovement>();
        entranceGate = FindFirstObjectByType<Area2EntranceGate>();
        if (!beachLevel && !cityLevel)
        {
            StyleParkText();
            SortingStationBoard.Install(FindObjectsByType<SortingBin>(FindObjectsSortMode.None), parkFont, Camera.main);
            if (player && Camera.main && GetActiveArea() == ParkArea.Area1)
                StartCoroutine(PlayParkIntro(Camera.main));
        }
        if (beachLevel) beachZones = FindFirstObjectByType<BeachZoneManager>();
        totalArea1 = beachZones ? beachZones.TotalWaste : CountWaste(ParkArea.Area1);
        if (beachZones && !beachZones.IsReplay)
        {
            score = EcoProgressSave.BeachComplete ? EcoProgressSave.BeachScore : EcoProgressSave.BeachCheckpointScore;
            OvertimeLost = EcoProgressSave.BeachComplete ? EcoProgressSave.BeachOvertime : EcoProgressSave.CheckpointOvertime;
        }
        totalArea2 = beachLevel || cityLevel ? 0 : CountWaste(ParkArea.Area2);
        if (cityLevel)
            foreach (WasteItem item in FindObjectsByType<WasteItem>(FindObjectsSortMode.None))
                if (item != null && item.cityZone >= 0 && item.cityZone < cityZoneTotals.Length) cityZoneTotals[item.cityZone]++;
        UpdateScore();
        UpdateProgress();
        string scene = SceneManager.GetActiveScene().name;
        if (player && (cityLevel || beachLevel || scene == "Gameplay_Level1_Repaired" || scene == "Gameplay"))
        {
            effects = gameObject.AddComponent<AudioSource>();
            gain = Resources.Load<AudioClip>("ScoreGain");
            loss = Resources.Load<AudioClip>("ScoreLoss");
            drop = Resources.Load<AudioClip>("BinDrop");
            // The City has its own zoned ambience (street above, station below), so no flat loop there.
            if (!beachLevel && !cityLevel)
            {
                var loop = gameObject.AddComponent<AudioSource>();
                loop.clip = Resources.Load<AudioClip>(cityLevel ? "CityAmbience" : "ParkAmbience");
                loop.loop = true;
                loop.volume = cityLevel ? .15f : .32f;
                if (loop.clip) loop.Play();
            }
            pickup = gameObject.AddComponent<WastePickupController>();
            pickup.Initialize(this, player, effects);
            gameObject.AddComponent<CleanupMap>().Initialize(this, player);
        }
        if (feedbackText) feedbackText.text = CarryEnabled ? "" : "Select waste, then select a bin.";
    }

    private void Update()
    {
        if (!CarryEnabled && cityLevel && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame &&
            (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject()))
        {
            Camera camera = Camera.main;
            if (camera != null)
            {
                Ray ray = camera.ScreenPointToRay(Mouse.current.position.ReadValue());
                RaycastHit[] hits = Physics.RaycastAll(ray, 250f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
                System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
                foreach (RaycastHit hit in hits)
                {
                    WasteItem waste = hit.collider.GetComponentInParent<WasteItem>();
                    SortingBin bin = hit.collider.GetComponentInParent<SortingBin>();
                    if (waste != null) { SelectWaste(waste); break; }
                    if (bin != null) { TrySort(bin); break; }
                }
            }
        }
        UpdateProgress();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void SelectWaste(WasteItem waste)
    {
        if (CarryEnabled || waste == null || completionUiOpen) return;
        clickSelection = waste;
        if (feedbackText != null) feedbackText.text = "Selected: " + waste.category;
    }

    public void TrySort(SortingBin bin)
    {
        if (CarryEnabled) return;
        Sort(clickSelection, bin);
        clickSelection = null;
    }

    internal void SortForWorker(WasteItem item, SortingBin bin)
    {
        if (item && item.isActiveAndEnabled && CanCollect(item)) Sort(item, bin);
    }

    internal bool Sort(WasteItem selectedWaste, SortingBin bin)
    {
        if (introPlaying || completionUiOpen || (selectedWaste && !selectedWaste.gameObject.activeInHierarchy)) return false;
        if (bin == null || selectedWaste == null)
        {
            if (feedbackText != null) feedbackText.text = "Select a waste item first!";
            return false;
        }

        if (beachLevel && beachZones && beachZones.IsRestored(selectedWaste.beachZone)) return false;

        if (cityLevel)
        {
            int activeZone = GetActiveCityZone();
            if (activeZone < 0 || selectedWaste.cityZone != activeZone || bin.cityZone != activeZone)
            {
                if (feedbackText != null) feedbackText.text = "Finish the current City sector before cleaning the next one.";
                return false;
            }
        }

        if (bin.area != selectedWaste.area)
        {
            if (feedbackText != null) feedbackText.text = "Use the sorting station in this area.";
            return false;
        }

        if (beachLevel && bin.beachZone != selectedWaste.beachZone)
        {
            if (feedbackText != null) feedbackText.text = "Use a sorting station in this zone.";
            return false;
        }

        if (cityLevel && bin.cityZone != selectedWaste.cityZone)
        {
            if (feedbackText != null) feedbackText.text = "Use a sorting station in this City sector.";
            return false;
        }

        bool correct = bin.acceptsCategory == selectedWaste.category;
        if (correct)
        {
            WasteItem sortedWaste = selectedWaste;
            score += PointsPerItem;
            if (beachZones) beachZones.ReportSorted(sortedWaste.beachZone);
            else
            {
                HashSet<int> cleaned = sortedWaste.area == ParkArea.Area2 ? cleanedArea2 : cleanedArea1;
                cleaned.Add(sortedWaste.GetInstanceID());
            }
            if (cityLevel && sortedWaste.cityZone >= 0 && sortedWaste.cityZone < cleanedCityZones.Length)
                cleanedCityZones[sortedWaste.cityZone].Add(sortedWaste.GetInstanceID());
            sortedWaste.gameObject.SetActive(false);
            Destroy(sortedWaste.gameObject);
            if (effects && drop) effects.PlayOneShot(drop);
            if (effects && gain) effects.PlayOneShot(gain);
            if (feedbackText != null) feedbackText.text = "Correct! +10 points";
        }
        else
        {
            int lost = DeductPoints(5);
            if (effects && loss) effects.PlayOneShot(loss);
            if (feedbackText != null) feedbackText.text = $"Wrong bin! -{lost} points";
        }

        UpdateScore();
        UpdateProgress();
        CheckCompletion();
        return correct;
    }

    private void CheckCompletion()
    {
        if (cityLevel && !area1Complete && totalArea1 > 0 && cleanedArea1.Count >= totalArea1)
        {
            area1Complete = true;
            GameRunProgress.CompleteCity(score, cleanedArea1.Count, totalArea1);
            if (feedbackText != null) feedbackText.text = "City cleaned! Final results are ready.";
            ShowFinalCompletion("CITY CLEANED!", "Great work! The City is clean.", "Victory");
            return;
        }
        if (beachLevel && !area2Complete && totalArea1 > 0 && beachZones != null && beachZones.TotalSorted >= totalArea1 && beachZones.AllRestored)
        {
            area2Complete = true;
            GameRunProgress.CompleteBeach(score, beachZones.TotalSorted, totalArea1, OvertimeLost);
            if (feedbackText != null) feedbackText.text = "Beach cleaned! Final results are ready.";
            ShowFinalCompletion("BEACH CLEANED!", "Wonderful work! The whole coastline is clean.", "WorldMap");
            return;
        }
        if (beachLevel || cityLevel) return;
        if (!area1Complete && totalArea1 > 0 && cleanedArea1.Count >= totalArea1)
        {
            area1Complete = true;
            area1PopupPhase = 0;
            if (feedbackText != null) feedbackText.text = "Area 1 is clean!";
            ShowArea1Completion();
        }

        if (!area2Complete && totalArea2 > 0 && cleanedArea2.Count >= totalArea2)
        {
            area2Complete = true;
            int coinsEarned = GameRunProgress.CompletePark(score, cleanedArea1.Count + cleanedArea2.Count, totalArea1 + totalArea2, OvertimeLost);
            if (feedbackText != null) feedbackText.text = "AREA 2 COMPLETE! " + cleanedArea2.Count + " / " + totalArea2;
            ShowArea2Completion(coinsEarned);
        }
    }

    public void CheckBeachCompletionAfterRestoration()
    {
        if (beachLevel) CheckCompletion();
    }

    private int GetActiveCityZone()
    {
        for (int zone = 0; zone < cityZoneTotals.Length; zone++)
            if (cityZoneTotals[zone] > 0 && cleanedCityZones[zone].Count < cityZoneTotals[zone]) return zone;
        return -1;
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
        if (entranceGate == null) entranceGate = FindFirstObjectByType<Area2EntranceGate>();
        if (entranceGate != null)
        {
            entranceGate.Unlock();
            while (entranceGate.IsAnimating) yield return null;
        }
        if (player != null) player.SetMovementLocked(false);
        popupButton.interactable = true;
    }

    private void ShowArea2Completion(int coinsEarned)
    {
        BuildCompletionUiIfNeeded();
        completionUiOpen = true;
        if (player != null) player.SetMovementLocked(true);
        popupButton.gameObject.SetActive(false);
        popupTitle.text = "PARK COMPLETE!";
        popupBody.text = "Park results: " + score + " points and " + (cleanedArea1.Count + cleanedArea2.Count) + " / " + (totalArea1 + totalArea2) + " items sorted.\n\nEco Coins: +" + coinsEarned + "\nNext stop: your island map.";
        ShowPopup();
        popupButton.gameObject.SetActive(false);
        StartCoroutine(CelebrateParkAndReturnToMap());
    }

    private IEnumerator CelebrateParkAndReturnToMap()
    {
        if (player != null)
        {
            Transform timmy = player.transform;
            Vector3 start = timmy.position;
            for (int hop = 0; hop < 2; hop++)
            {
                float elapsed = 0f;
                while (elapsed < 0.72f)
                {
                    elapsed += Time.unscaledDeltaTime;
                    float phase = Mathf.Clamp01(elapsed / 0.72f);
                    timmy.position = start + Vector3.up * (1.15f * Mathf.Sin(phase * Mathf.PI));
                    yield return null;
                }
                timmy.position = start;
            }
            CreateCelebrationBurst(start + Vector3.up * 1.1f);
        }

        yield return new WaitForSecondsRealtime(1.3f);
        yield return AnimatePopupOut();
        SceneManager.LoadScene("WorldMap");
    }

    private static void CreateCelebrationBurst(Vector3 position)
    {
        GameObject effectObject = new GameObject("Park Completion Confetti");
        effectObject.transform.position = position;
        ParticleSystem effect = effectObject.AddComponent<ParticleSystem>();
        var main = effect.main;
        main.duration = 1.7f;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.4f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 3.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.4f, 0.9f, 0.48f), new Color(1f, 0.84f, 0.27f));
        main.gravityModifier = 0.45f;
        var emission = effect.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 45) });
        var shape = effect.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 32f;
        shape.radius = 0.25f;
        effect.Play();
        Destroy(effectObject, 3f);
    }

    private void ShowFinalCompletion(string title, string body, string scene)
    {
        BuildCompletionUiIfNeeded();
        completionUiOpen = true;
        if (player != null) player.SetMovementLocked(true);
        popupTitle.text = title;
        popupBody.text = body;
        popupButton.gameObject.SetActive(false);
        ShowPopup();
        popupButton.gameObject.SetActive(false);
        StartCoroutine(LoadNextSceneAfterCelebration(scene));
    }

    private IEnumerator LoadNextSceneAfterCelebration(string scene)
    {
        yield return new WaitForSecondsRealtime(2.6f);
        yield return AnimatePopupOut();
        SceneManager.LoadScene(scene);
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
        EcoDialog.Completion(popupCard, popupTitle, popupBody, popupButton, popupButtonText);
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
        ParkArea active = beachLevel || cityLevel ? ParkArea.Area1 : GetActiveArea();
        int cleaned = beachZones ? beachZones.TotalSorted : active == ParkArea.Area2 ? cleanedArea2.Count : cleanedArea1.Count;
        int total = beachLevel ? totalArea1 : active == ParkArea.Area2 ? totalArea2 : totalArea1;
        int percentage = total > 0 ? Mathf.RoundToInt(cleaned * 100f / total) : 0;
        if (progressText != null)
        {
            if (beachLevel)
            {
                BeachZoneManager zones = beachZones;
                int zone = zones != null && player != null ? zones.GetZoneAtPosition(player.transform.position) : 0;
                string zoneName = BeachLevelBootstrap.ZoneNames[Mathf.Clamp(zone, 0, BeachLevelBootstrap.ZoneCount - 1)];
                int zoneCleaned = zones != null ? zones.GetSorted(zone) : 0;
                int zoneTotal = zones != null ? zones.GetTotal(zone) : 0;
                string zoneStatus = "ZONE " + (zone + 1) + "/3 · " + zoneName + " " + zoneCleaned + "/" + zoneTotal;
                progressText.text = zones && zones.IsReplay
                    ? "BEACH RESTORED " + total + "/" + total + "\nREPLAY · " + zoneStatus + "   |   " + cleaned + " of " + total + " (" + percentage + "%)"
                    : zoneStatus + "   |   BEACH CLEANED " + cleaned + "/" + total + " (" + percentage + "%)";
            }
            else if (cityLevel)
            {
                int sector = player != null ? CityLevelBootstrap.GetZoneAtPosition(player.transform.position) : 0;
                progressText.text = "CITY SECTOR " + (sector + 1) + "/3 · CITY CLEANED " + cleaned + "/" + total + " (" + percentage + "%)";
            }
            else
            {
                progressText.text = "AREA " + (active == ParkArea.Area2 ? "2" : "1") + " CLEANED: " + cleaned + " / " + total + " (" + percentage + "%)";
            }
        }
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
