using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Normal star challenges and separately rewarded recruitment challenges.</summary>
public sealed class PuzzleCentreController : MonoBehaviour
{
    private const int BoardSize = WasteMatch3Board.Width;
    private string levelId;
    private PuzzleLevelDefinition level;
    private Canvas canvas;
    private GameObject centrePanel;
    private GameObject boardPanel;
    private GameObject resultPanel;
    private TMP_Text starsText;
    private TMP_Text challengeListText;
    private TMP_Text boardHeader;
    private TMP_Text boardStatus;
    private TMP_Text resultTitle;
    private TMP_Text resultBody;
    private Button resultRetryButton;
    private Button[,] tileButtons;
    private Image[,] tileImages;
    private readonly Dictionary<WasteTileKind, Sprite> wasteSprites = new Dictionary<WasteTileKind, Sprite>();
    private Button[] stageButtons;
    private WasteMatch3Board board;
    private PuzzleChallengeDefinition activeChallenge;
    private string workerChallengeId;
    private int selectedRow = -1;
    private int selectedColumn = -1;
    private int movesRemaining;
    private int score;
    private int objectiveProgress;
    private bool resolving;
    private bool ended;
    private PlayerMovement player;
    private NatureCentre nature;
    public bool IsModalOpen => (nature && nature.IsOpen) || (centrePanel != null && centrePanel.activeSelf) ||
        (boardPanel != null && boardPanel.activeSelf) || (resultPanel != null && resultPanel.activeSelf);

    public void Initialize(string registeredLevelId)
    {
        levelId = registeredLevelId;
        level = PuzzleChallengeCatalog.GetLevel(levelId);
        if (level == null) { Destroy(gameObject); return; }
        player = FindFirstObjectByType<PlayerMovement>();
        BuildCanvas();
        BuildCentre();
        BuildBoard();
        BuildResult();
        if (gameObject.scene.name == "Beach" || gameObject.scene.name == "City")
        {
            nature = gameObject.AddComponent<NatureCentre>();
            nature.Initialize(canvas, this);
        }
        RefreshStars();
    }

    public void OpenCentre()
    {
        if (centrePanel == null || (nature && nature.IsOpen)) return;
        centrePanel.SetActive(true);
        boardPanel.SetActive(false);
        resultPanel.SetActive(false);
        RefreshStars();
        if (challengeListText != null) challengeListText.text = BuildChallengeSummary();
        RefreshChallengeButtons();
        if (EcoProgressSave.HasHiddenWasteClue(levelId) && !EcoProgressSave.HasFoundHiddenWaste(levelId))
            challengeListText.text += "\nSEARCH AREA REVEALED: " + level.clueText;
        if (player != null) player.SetMovementLocked(true);
    }

    public void ShowWorkerUnlocked(string workerId, string workerName)
    {
        workerChallengeId = workerId;
        activeChallenge = null;
        centrePanel.SetActive(false);
        boardPanel.SetActive(false);
        resultPanel.SetActive(true);
        ended = true;
        if (player != null) player.SetMovementLocked(true);
        if (resultRetryButton != null) resultRetryButton.gameObject.SetActive(false);
        resultTitle.text = "WORKER ALREADY UNLOCKED";
        resultBody.text = workerName + " is available through the existing Eco Coin recruitment buttons.";
    }

    public void StartWorkerChallenge(string workerId, string workerName)
    {
        if (centrePanel == null || string.IsNullOrWhiteSpace(workerId)) return;
        workerChallengeId = workerId;
        activeChallenge = new PuzzleChallengeDefinition(workerId, workerName,
            new[] { WasteTileKind.PlasticBottle, WasteTileKind.PlasticBag, WasteTileKind.PlasticCup,
                WasteTileKind.PlasticWrapper, WasteTileKind.Newspaper, WasteTileKind.Cardboard,
                WasteTileKind.BananaPeel, WasteTileKind.FoodWaste },
            PuzzleObjectiveKind.ReachScore, WasteTileKind.PlasticBottle, 280, 18, 0, 0);
        centrePanel.SetActive(false);
        BeginBoard(activeChallenge, false);
    }

    private void BuildCanvas()
    {
        var canvasObject = new GameObject("EcoClean Puzzle Centre", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 35;
        EcoUI.Scale(canvas);
        EventSystemGuard.Ensure();

        Button access = MakeButton(canvasObject.transform, "Get Rewards Access", "GET REWARDS",
            new Vector2(-36, 32), new Vector2(292, 76), new Vector2(1, 0), 24);
        EcoDialog.Reward(access);
        canvasObject.AddComponent<TrashReveal>().Build();
        access.onClick.AddListener(OpenCentre);
    }

    private void BuildCentre()
    {
        centrePanel = MakePanel("Puzzle Centre Panel", new Vector2(1120, 820), new Color(.035f, .15f, .12f, .98f));
        MakeText(centrePanel.transform, "Puzzle Centre Header", "ECOCLEAN · " + level.displayName,
            new Vector2(0, 350), new Vector2(1000, 64), 34);
        starsText = MakeText(centrePanel.transform, "Puzzle Star Balance", "STARS: 0",
            new Vector2(0, 296), new Vector2(760, 44), 26);
        MakeText(centrePanel.transform, "Puzzle Centre Instructions",
            "Select a challenge. Each retry creates a new waste-tile board.",
            new Vector2(0, 250), new Vector2(1000, 42), 23);
        challengeListText = MakeText(centrePanel.transform, "Puzzle Challenge Summary", string.Empty,
            new Vector2(0, 185), new Vector2(1020, 82), 21);

        EcoDialog.Balance(starsText);
        stageButtons = new Button[level.challenges.Count];
        for (int i = 0; i < level.challenges.Count; i++)
        {
            int index = i;
            int column = i % 2;
            int row = i / 2;
            Button challenge = MakeButton(centrePanel.transform, "Challenge " + (i + 1),
                FormatChallengeButton(i),
                new Vector2(column == 0 ? -260 : 260, 89 - row * 97), new Vector2(498, 78),
                new Vector2(.5f, .5f), 24);
            stageButtons[i] = challenge;
            challenge.onClick.AddListener(() => StartNormalChallenge(index));
        }

        Button clue = MakeButton(centrePanel.transform, "Buy Hidden Waste Clue", "REVEAL SEARCH AREA · 1 STAR",
            new Vector2(0, -218), new Vector2(524, 72), new Vector2(.5f, .5f), 23);
        clue.onClick.AddListener(BuyClue);
        Button close = MakeButton(centrePanel.transform, "Close Puzzle Centre", "RETURN TO GAME",
            new Vector2(0, -317), new Vector2(298, 66), new Vector2(.5f, .5f), 22);
        close.onClick.AddListener(CloseAll);
        centrePanel.SetActive(false);
    }

    private void BuildBoard()
    {
        boardPanel = MakePanel("Waste Match Three Board", new Vector2(1120, 850), new Color(.035f, .15f, .12f, .99f));
        boardHeader = MakeText(boardPanel.transform, "Waste Puzzle Status", string.Empty,
            new Vector2(0, 370), new Vector2(1030, 56), 25);
        boardStatus = MakeText(boardPanel.transform, "Waste Puzzle Objective", string.Empty,
            new Vector2(0, 326), new Vector2(1020, 48), 19);
        tileButtons = new Button[BoardSize, BoardSize];
        tileImages = new Image[BoardSize, BoardSize];
        for (int row = 0; row < BoardSize; row++)
        for (int column = 0; column < BoardSize; column++)
        {
            int r = row, c = column;
            Button tile = MakeButton(boardPanel.transform, "Waste Tile", string.Empty,
                new Vector2(-270 + column * 108, 225 - row * 92), new Vector2(100, 84), new Vector2(.5f, .5f), 14);
            tileButtons[row, column] = tile;
            GameObject iconObject = new GameObject("Waste Illustration", typeof(RectTransform), typeof(Image));
            iconObject.transform.SetParent(tile.transform, false);
            RectTransform iconRect = iconObject.GetComponent<RectTransform>();
            iconRect.anchorMin = new Vector2(.04f, .04f);
            iconRect.anchorMax = new Vector2(.96f, .96f);
            iconRect.offsetMin = iconRect.offsetMax = Vector2.zero;
            Image icon = iconObject.GetComponent<Image>();
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            tileImages[row, column] = icon;
            tile.onClick.AddListener(() => TapTile(r, c));
        }
        Button quit = MakeButton(boardPanel.transform, "Exit Waste Puzzle", "EXIT CHALLENGE",
            new Vector2(0, -352), new Vector2(240, 52), new Vector2(.5f, .5f), 18);
        quit.onClick.AddListener(CloseAll);
        boardPanel.SetActive(false);
    }

    private void BuildResult()
    {
        resultPanel = MakePanel("Waste Puzzle Result", new Vector2(700, 430), new Color(.055f, .2f, .14f, .99f));
        resultTitle = MakeText(resultPanel.transform, "Waste Puzzle Result Title", string.Empty,
            new Vector2(0, 130), new Vector2(650, 70), 32);
        resultBody = MakeText(resultPanel.transform, "Waste Puzzle Result Details", string.Empty,
            new Vector2(0, 30), new Vector2(640, 110), 25);
        resultRetryButton = MakeButton(resultPanel.transform, "Waste Puzzle Retry", "FRESH RETRY",
            new Vector2(-140, -130), new Vector2(238, 66), new Vector2(.5f, .5f), 22);
        resultRetryButton.onClick.AddListener(Retry);
        Button done = MakeButton(resultPanel.transform, "Waste Puzzle Continue", "CONTINUE",
            new Vector2(140, -130), new Vector2(238, 66), new Vector2(.5f, .5f), 22);
        done.onClick.AddListener(CloseAll);
        EcoDialog.Emblem(resultPanel.transform, 211);
        resultPanel.SetActive(false);
    }

    private void StartNormalChallenge(int index)
    {
        if (!PuzzleChallengeCatalog.IsChallengeUnlocked(level, index))
        {
            challengeListText.text = "Complete the previous challenge to unlock this one.";
            return;
        }
        workerChallengeId = null;
        activeChallenge = level.challenges[index];
        centrePanel.SetActive(false);
        BeginBoard(activeChallenge, true);
    }

    private void BeginBoard(PuzzleChallengeDefinition challenge, bool normal)
    {
        if (player != null) player.SetMovementLocked(true);
        activeChallenge = challenge;
        movesRemaining = challenge.moves;
        score = objectiveProgress = 0;
        selectedRow = selectedColumn = -1;
        resolving = ended = false;
        int seed = EcoProgressSave.NextPuzzleSeed(challenge.id) ^ System.Environment.TickCount;
        board = new WasteMatch3Board(challenge.availableTiles, seed, normal ? challenge.id : null);
        boardPanel.SetActive(true);
        resultPanel.SetActive(false);
        if (resultRetryButton != null) resultRetryButton.gameObject.SetActive(true);
        RefreshBoard("Make a match of three or more waste items.");
    }

    private void TapTile(int row, int column)
    {
        if (resolving || ended || board == null) return;
        if (selectedRow < 0)
        {
            selectedRow = row;
            selectedColumn = column;
            RefreshBoard("Choose an adjacent waste tile to swap.");
            return;
        }

        if (!board.TrySwap(selectedRow, selectedColumn, row, column))
        {
            if (Mathf.Abs(selectedRow - row) + Mathf.Abs(selectedColumn - column) == 1)
            {
                selectedRow = selectedColumn = -1;
                RefreshBoard("No match · the tiles returned · no move used.");
            }
            else
            {
                selectedRow = row;
                selectedColumn = column;
                RefreshBoard("Tiles must be adjacent.");
            }
            return;
        }

        selectedRow = selectedColumn = -1;
        movesRemaining--;
        resolving = true;
        StartCoroutine(ResolveTurn());
    }

    private IEnumerator ResolveTurn()
    {
        int cascade = 0;
        while (cascade++ < 35)
        {
            List<MatchRun> matches = board.FindMatches();
            if (matches.Count == 0) break;
            HashSet<int> clear = board.BuildClearSet(matches);
            var cleared = new WasteTileKind[clear.Count];
            int scoreBefore = score;
            // Show the waste items being cleared before gravity/refill.
            foreach (int position in clear)
            {
                Button tile = tileButtons[position / BoardSize, position % BoardSize];
                tile.transform.localScale = Vector3.one * .55f;
            }
            yield return new WaitForSecondsRealtime(.12f);
            cleared = board.ClearDropAndRefill(clear);
            score += cleared.Length * 10 + (cascade > 1 ? cleared.Length * 3 : 0);
            if (activeChallenge.objective == PuzzleObjectiveKind.CollectWaste)
                foreach (WasteTileKind kind in cleared) if (kind == activeChallenge.targetWaste) objectiveProgress++;
            RefreshBoard(cascade > 1 ? "Cascade · extra cleanup points!" : "Nice match!");
            yield return StartCoroutine(AnimateGravity());
            if (cascade == 1 && matches.Count > 0)
            {
                int longest = 0;
                foreach (MatchRun match in matches) longest = Mathf.Max(longest, match.Length);
                if (longest == 4) boardStatus.text = "SPECIAL CLEAR · a full row or column was cleaned.";
                else if (longest >= 5) boardStatus.text = "POWER CLEAR · matching waste across the board was cleaned.";
            }
            yield return new WaitForSecondsRealtime(.12f);
            if (score < scoreBefore) break;
        }
        resolving = false;
        if (ObjectiveComplete()) { ShowResult(true); yield break; }
        if (movesRemaining <= 0) { ShowResult(false); yield break; }
        if (!board.HasPossibleMove())
        {
            board.Reshuffle();
            RefreshBoard("No swaps remained · the board was safely reshuffled.");
        }
        else RefreshBoard("Your move.");
    }

    private bool ObjectiveComplete() => activeChallenge.objective == PuzzleObjectiveKind.ReachScore
        ? score >= activeChallenge.targetCount
        : objectiveProgress >= activeChallenge.targetCount;

    private IEnumerator AnimateGravity()
    {
        var targets = new Vector2[BoardSize, BoardSize];
        for (int row = 0; row < BoardSize; row++)
        for (int column = 0; column < BoardSize; column++)
        {
            RectTransform rect = tileButtons[row, column].GetComponent<RectTransform>();
            targets[row, column] = rect.anchoredPosition;
            rect.anchoredPosition = targets[row, column] + Vector2.up * 38f;
            rect.localScale = Vector3.one * .88f;
        }

        float elapsed = 0f;
        while (elapsed < .12f)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / .12f);
            for (int row = 0; row < BoardSize; row++)
            for (int column = 0; column < BoardSize; column++)
            {
                RectTransform rect = tileButtons[row, column].GetComponent<RectTransform>();
                rect.anchoredPosition = Vector2.Lerp(targets[row, column] + Vector2.up * 38f, targets[row, column], t);
                rect.localScale = Vector3.Lerp(Vector3.one * .88f, Vector3.one, t);
            }
            yield return null;
        }
    }

    private void ShowResult(bool won)
    {
        ended = true;
        boardPanel.SetActive(false);
        resultPanel.SetActive(true);
        if (!won)
        {
            if (resultRetryButton != null) resultRetryButton.gameObject.SetActive(true);
            resultTitle.text = "MOVES COMPLETE";
            resultBody.text = "Objective not reached. Retry for a freshly generated board.";
            return;
        }

        if (!string.IsNullOrEmpty(workerChallengeId))
        {
            bool unlocked = EcoProgressSave.CompleteWorkerRecruitmentChallenge(workerChallengeId);
            if (resultRetryButton != null) resultRetryButton.gameObject.SetActive(!unlocked);
            resultTitle.text = unlocked ? "WORKER CHALLENGE COMPLETE" : "WORKER ALREADY UNLOCKED";
            resultBody.text = unlocked
                ? level.workerName + " is now available through the existing Eco Coin recruitment system."
                : "This recruitment challenge has already granted its worker.";
            return;
        }

        int stars = score >= activeChallenge.threeStarScore ? 3 : score >= activeChallenge.twoStarScore ? 2 : 1;
        int added = EcoProgressSave.RecordPuzzleResult(activeChallenge.id, stars);
        RefreshStars();
        resultTitle.text = "WASTE CLEARED · " + stars + " STAR" + (stars == 1 ? string.Empty : "S");
        resultBody.text = "Score " + score + " · objective complete.\nNew stars: +" + added + " · total balance: " + EcoProgressSave.PuzzleStars;
    }

    private void Retry()
    {
        if (activeChallenge == null || ended && !string.IsNullOrEmpty(workerChallengeId) && EcoProgressSave.IsWorkerChallengeUnlocked(workerChallengeId)) return;
        BeginBoard(activeChallenge, string.IsNullOrEmpty(workerChallengeId));
    }

    private void BuyClue()
    {
        if (EcoProgressSave.HasFoundHiddenWaste(levelId))
            challengeListText.text = "The hidden rubbish in this level has already been found.";
        else if (EcoProgressSave.HasHiddenWasteClue(levelId))
            challengeListText.text = "SEARCH AREA: " + level.clueText;
        else if (EcoProgressSave.TryRevealHiddenWasteClue(levelId))
        {
            RefreshStars();
            challengeListText.text = "SEARCH AREA: " + level.clueText;
        }
        else challengeListText.text = "You need one star to reveal this search area.";
    }

    private string BuildChallengeSummary()
    {
        return "Waste objectives vary by challenge. Complete each stage to unlock the next; best stars are saved.";
    }

    private string FormatChallengeButton(int index)
    {
        PuzzleChallengeDefinition challenge = level.challenges[index];
        int best = EcoProgressSave.GetPuzzleBestStars(challenge.id);
        string objective = challenge.objective == PuzzleObjectiveKind.ReachScore
            ? "score " + challenge.targetCount
            : TileLabel(challenge.targetWaste) + " ×" + challenge.targetCount;
        return (index + 1) + ". " + challenge.title + "\n<size=82%>" + objective + "   ·   " + best + "/3 STARS</size>";
    }

    private void RefreshChallengeButtons()
    {
        if (stageButtons == null) return;
        for (int i = 0; i < stageButtons.Length; i++)
        {
            stageButtons[i].interactable = PuzzleChallengeCatalog.IsChallengeUnlocked(level, i);
            TMP_Text label = stageButtons[i].GetComponentInChildren<TMP_Text>();
            if (label != null) label.text = FormatChallengeButton(i);
        }
    }

    private void RefreshStars()
    {
        if (starsText != null) starsText.text = "STAR BALANCE · " + EcoProgressSave.PuzzleStars;
    }

    private void RefreshBoard(string message)
    {
        if (board == null || tileButtons == null) return;
        int target = activeChallenge.targetCount;
        string objective = activeChallenge.objective == PuzzleObjectiveKind.ReachScore
            ? "SCORE " + score + " / " + target
            : TileName(activeChallenge.targetWaste) + " " + objectiveProgress + " / " + target + "   ·   SCORE " + score;
        boardHeader.text = activeChallenge.title + " · MOVES " + movesRemaining + " · " + objective;
        boardStatus.text = message;
        for (int row = 0; row < BoardSize; row++)
        for (int column = 0; column < BoardSize; column++)
        {
            Button button = tileButtons[row, column];
            WasteTileKind kind = board.Get(row, column);
            Image image = button.GetComponent<Image>();
            image.color = TileColor(kind);
            tileImages[row, column].sprite = GetWasteSprite(kind);
            tileImages[row, column].color = Color.white;
            button.GetComponentInChildren<TMP_Text>().text = string.Empty;
            button.transform.localScale = row == selectedRow && column == selectedColumn ? Vector3.one * 1.08f : Vector3.one;
        }
    }

    private Sprite GetWasteSprite(WasteTileKind kind)
    {
        if (!wasteSprites.TryGetValue(kind, out Sprite sprite))
        {
            sprite = Resources.Load<Sprite>("PuzzleWasteIcons/" + kind);
            if (sprite == null)
                Debug.LogError("Missing Match-3 waste illustration for " + kind + " at Resources/PuzzleWasteIcons/" + kind + ".png");
            wasteSprites[kind] = sprite;
        }
        return sprite;
    }

    private void CloseAll()
    {
        if (centrePanel != null) centrePanel.SetActive(false);
        if (boardPanel != null) boardPanel.SetActive(false);
        if (resultPanel != null) resultPanel.SetActive(false);
        resolving = false;
        if (player != null) player.SetMovementLocked(false);
    }

    private GameObject MakePanel(string name, Vector2 size, Color color)
    {
        GameObject panel = new GameObject(name, typeof(RectTransform), typeof(Image));
        panel.transform.SetParent(canvas.transform, false);
        RectTransform rect = panel.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
        rect.pivot = new Vector2(.5f, .5f);
        rect.sizeDelta = size;
        EcoDialog.Panel(panel, color);
        return panel;
    }

    private static TMP_Text MakeText(Transform parent, string name, string value, Vector2 position, Vector2 size, float font)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
        rect.pivot = new Vector2(.5f, .5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        TMP_Text text = go.GetComponent<TMP_Text>();
        if (TMP_Settings.defaultFontAsset != null) text.font = TMP_Settings.defaultFontAsset;
        text.text = value;
        text.fontSize = font;
        EcoUI.Style(text, font, EcoUI.Ink, font >= 24);
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.Normal;
        return text;
    }

    private static Button MakeButton(Transform parent, string name, string label, Vector2 position,
        Vector2 size, Vector2 anchor, float font)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = anchor;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        Image image = go.GetComponent<Image>();
        image.color = new Color(.14f, .42f, .28f, .98f);
        Button button = go.GetComponent<Button>();
        button.targetGraphic = image;
        TMP_Text text = MakeText(go.transform, "Label", label, Vector2.zero, size, font);
        RectTransform labelRect = text.rectTransform;
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = Vector2.zero;
        labelRect.offsetMax = Vector2.zero;
        text.raycastTarget = false;
        EcoDialog.Control(button, text, font);
        return button;
    }

    private static string TileName(WasteTileKind kind) => kind.ToString().Replace("Plastic", "").Replace("Paper", "").Replace("Vegetable", "Veg ");

    private static string TileLabel(WasteTileKind kind)
    {
        switch (kind)
        {
            case WasteTileKind.PlasticBottle: return "BOTTLE";
            case WasteTileKind.PlasticBag: return "BAG";
            case WasteTileKind.PlasticCup: return "CUP";
            case WasteTileKind.PlasticWrapper: return "WRAPPER";
            case WasteTileKind.PlasticContainer: return "CONTAINER";
            case WasteTileKind.PlasticStraw: return "STRAW";
            case WasteTileKind.Newspaper: return "NEWSPAPER";
            case WasteTileKind.Cardboard: return "CARDBOARD";
            case WasteTileKind.PaperSheet: return "PAPER";
            case WasteTileKind.PaperCarton: return "CARTON";
            case WasteTileKind.PaperPackaging: return "PACKAGING";
            case WasteTileKind.BananaPeel: return "BANANA PEEL";
            case WasteTileKind.AppleCore: return "APPLE CORE";
            case WasteTileKind.OrangePeel: return "ORANGE PEEL";
            case WasteTileKind.VegetableScraps: return "VEG SCRAPS";
            default: return "FOOD WASTE";
        }
    }

    private static Color TileColor(WasteTileKind kind)
    {
        int value = (int)kind;
        if (value < 6) return new Color(.12f, .42f + (value % 3) * .06f, .68f + (value % 2) * .08f);
        if (value < 11) return new Color(.76f + (value % 2) * .12f, .61f, .28f);
        return new Color(.3f, .55f + (value % 2) * .12f, .32f);
    }
}
