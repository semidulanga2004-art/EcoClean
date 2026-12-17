using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Waste-themed match-three restoration puzzle with valid swaps, cascades and free retries.</summary>
public sealed class EcoMatch3Puzzle : MonoBehaviour
{
    private const int Size = 6;
    private const int TileTypeCount = 6;
    private const int TargetScore = 300;
    private const int MoveLimit = 20;
    private readonly int[,] board = new int[Size, Size];
    private readonly Button[,] buttons = new Button[Size, Size];
    private readonly Color[] colors =
    {
        new(.12f, .58f, .84f), new(.95f, .72f, .2f), new(.38f, .68f, .34f),
        new(.82f, .38f, .31f), new(.56f, .42f, .75f), new(.25f, .68f, .59f)
    };
    private readonly string[] symbols = { "BOT", "PAP", "PEEL", "BAG", "CUP", "BOX" };
    private Transform panel;
    private TMP_Text header;
    private TMP_Text feedback;
    private Transform resultOverlay;
    private TMP_Text resultTitle;
    private TMP_Text resultBody;
    private Button resultAction;
    private TMP_Text resultActionLabel;
    private BeachZoneManager manager;
    private int selectedRow = -1;
    private int selectedCol = -1;
    private int moves;
    private int score;
    private bool ended;
    private bool resolving;
    private int activeZone;

    public void Initialize(BeachZoneManager owner, Transform root)
    {
        manager = owner;
        GameObject overlay = new GameObject("Puzzle Panel", typeof(RectTransform), typeof(Image));
        overlay.transform.SetParent(root, false);
        panel = overlay.transform;
        EcoUI.Scale(root.GetComponent<Canvas>());
        RectTransform rect = overlay.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
        rect.pivot = new Vector2(.5f, .5f);
        rect.sizeDelta = new Vector2(660, 770);
        EcoDialog.Panel(overlay, EcoUI.Pine);
        header = AddText(panel, "Puzzle Status", new Vector2(0, 330), new Vector2(620, 70), 25);
        feedback = AddText(panel, "Puzzle Feedback", new Vector2(0, 270), new Vector2(600, 40), 22);
        for (int r = 0; r < Size; r++)
        for (int c = 0; c < Size; c++)
        {
            int rr = r, cc = c;
            Button button = AddButton(panel, "Waste Tile", new Vector2(-205 + c * 82, 175 - r * 82), new Vector2(74, 74), "");
            button.onClick.AddListener(() => Tap(rr, cc));
            buttons[r, c] = button;
        }
        AddText(panel, "Puzzle Help", new Vector2(0, -292), new Vector2(600, 54), 17).text =
            "Swap adjacent waste tiles · Match 3+ · Reach the target before moves run out";
        Button close = AddButton(panel, "Close Puzzle", new Vector2(0, -345), new Vector2(180, 48), "CLOSE");
        close.onClick.AddListener(() => { panel.gameObject.SetActive(false); manager.ClosePuzzle(); });
        BuildResultOverlay();
        panel.gameObject.SetActive(false);
    }

    public void Show(int zone)
    {
        activeZone = zone;
        moves = score = 0;
        ended = resolving = false;
        selectedRow = selectedCol = -1;
        panel.gameObject.SetActive(true);
        resultOverlay.gameObject.SetActive(false);
        CreatePlayableBoard();
        feedback.text = "Clear waste tiles to restore this zone.";
        Refresh();
    }

    private void CreatePlayableBoard()
    {
        int attempts = 0;
        do
        {
            for (int r = 0; r < Size; r++)
            for (int c = 0; c < Size; c++)
            {
                int tile;
                do { tile = Random.Range(0, TileTypeCount); }
                while ((c >= 2 && board[r, c - 1] == tile && board[r, c - 2] == tile) ||
                       (r >= 2 && board[r - 1, c] == tile && board[r - 2, c] == tile));
                board[r, c] = tile;
            }
        } while (!HasPossibleMove() && ++attempts < 30);
    }

    private void Tap(int row, int col)
    {
        if (ended || resolving) return;
        if (selectedRow < 0)
        {
            selectedRow = row;
            selectedCol = col;
            feedback.text = "Choose an adjacent tile to swap.";
            Refresh();
            return;
        }
        if (Mathf.Abs(selectedRow - row) + Mathf.Abs(selectedCol - col) != 1)
        {
            selectedRow = row;
            selectedCol = col;
            feedback.text = "Tiles must be next to each other.";
            Refresh();
            return;
        }

        int oldRow = selectedRow, oldCol = selectedCol;
        Swap(row, col, oldRow, oldCol);
        selectedRow = selectedCol = -1;
        HashSet<int> matches = FindMatches();
        if (matches.Count == 0)
        {
            Swap(row, col, oldRow, oldCol);
            feedback.text = "No match · swap returned · no move used.";
            Refresh();
            StartCoroutine(FlashInvalid(row, col, oldRow, oldCol));
            return;
        }

        moves++;
        resolving = true;
        StartCoroutine(ResolveTurn(matches));
    }

    private IEnumerator ResolveTurn(HashSet<int> matches)
    {
        feedback.text = "Nice match!";
        int cascade = 0;
        while (matches.Count > 0 && cascade++ < 40)
        {
            foreach (int position in matches)
            {
                RectTransform tile = buttons[position / Size, position % Size].GetComponent<RectTransform>();
                tile.localScale = Vector3.one * .22f;
            }
            yield return new WaitForSecondsRealtime(.12f);

            bool[,] cleared = new bool[Size, Size];
            foreach (int position in matches)
            {
                cleared[position / Size, position % Size] = true;
                score += 10;
            }
            for (int c = 0; c < Size; c++)
            {
                int write = Size - 1;
                for (int r = Size - 1; r >= 0; r--)
                {
                    if (cleared[r, c]) continue;
                    board[write--, c] = board[r, c];
                }
                while (write >= 0) board[write--, c] = Random.Range(0, TileTypeCount);
            }
            for (int r = 0; r < Size; r++)
            for (int c = 0; c < Size; c++) buttons[r, c].GetComponent<RectTransform>().localScale = Vector3.one;
            Refresh();
            yield return new WaitForSecondsRealtime(.08f);
            matches = FindMatches();
            if (matches.Count > 0) feedback.text = "Cascade! Keep clearing waste.";
        }

        resolving = false;
        if (score >= TargetScore) ShowResult(true);
        else if (moves >= MoveLimit) ShowResult(false);
        else if (!HasPossibleMove())
        {
            CreatePlayableBoard();
            feedback.text = "Board refreshed · no moves were available.";
            Refresh();
        }
        Refresh();
    }

    private IEnumerator FlashInvalid(int rowA, int colA, int rowB, int colB)
    {
        buttons[rowA, colA].transform.localScale = Vector3.one * 1.08f;
        buttons[rowB, colB].transform.localScale = Vector3.one * 1.08f;
        yield return new WaitForSecondsRealtime(.09f);
        buttons[rowA, colA].transform.localScale = Vector3.one;
        buttons[rowB, colB].transform.localScale = Vector3.one;
    }

    private void ShowResult(bool won)
    {
        ended = true;
        resultOverlay.gameObject.SetActive(true);
        resultTitle.text = won ? "ZONE RESTORED!" : "OUT OF MOVES";
        resultBody.text = won
            ? "Target reached: " + score + " points.\n" +
              (manager.IsReplay ? "Replay complete. Zone reward already collected." : "You earned 25 Eco Coins.")
            : "Target: " + TargetScore + " points\nYour score: " + score + "\nRetry is free.";
        resultActionLabel.text = won ? "CONTINUE" : "FREE RETRY";
        resultAction.onClick.RemoveAllListeners();
        resultAction.onClick.AddListener(won ? ContinueAfterWin : Restart);
    }

    private void ContinueAfterWin()
    {
        resultOverlay.gameObject.SetActive(false);
        manager.FinishPuzzle(true);
        feedback.text = manager.IsReplay ? "Zone replay complete." : "Zone restored · 25 Eco Coins earned.";
        panel.gameObject.SetActive(false);
    }

    private void Restart()
    {
        moves = score = 0;
        ended = resolving = false;
        selectedRow = selectedCol = -1;
        resultOverlay.gameObject.SetActive(false);
        CreatePlayableBoard();
        feedback.text = "Fresh board · free retry.";
        Refresh();
    }

    private bool HasPossibleMove()
    {
        for (int r = 0; r < Size; r++)
        for (int c = 0; c < Size; c++)
        {
            if (c + 1 < Size)
            {
                Swap(r, c, r, c + 1);
                bool valid = FindMatches().Count > 0;
                Swap(r, c, r, c + 1);
                if (valid) return true;
            }
            if (r + 1 < Size)
            {
                Swap(r, c, r + 1, c);
                bool valid = FindMatches().Count > 0;
                Swap(r, c, r + 1, c);
                if (valid) return true;
            }
        }
        return false;
    }

    private void Swap(int rowA, int colA, int rowB, int colB)
    {
        int temp = board[rowA, colA];
        board[rowA, colA] = board[rowB, colB];
        board[rowB, colB] = temp;
    }

    private HashSet<int> FindMatches()
    {
        HashSet<int> found = new HashSet<int>();
        for (int r = 0; r < Size; r++)
        for (int c = 0; c < Size; c++)
        {
            int length = 1;
            while (c + length < Size && board[r, c + length] == board[r, c]) length++;
            if (length >= 3) for (int i = 0; i < length; i++) found.Add(r * Size + c + i);
            length = 1;
            while (r + length < Size && board[r + length, c] == board[r, c]) length++;
            if (length >= 3) for (int i = 0; i < length; i++) found.Add((r + i) * Size + c);
        }
        return found;
    }

    private void Refresh()
    {
        header.text = BeachLevelBootstrap.ZoneNames[Mathf.Clamp(activeZone, 0, BeachLevelBootstrap.ZoneCount - 1)] +
            " · SCORE " + score + " / " + TargetScore + " · MOVES " + (MoveLimit - moves);
        for (int r = 0; r < Size; r++)
        for (int c = 0; c < Size; c++)
        {
            Image image = buttons[r, c].GetComponent<Image>();
            image.color = colors[board[r, c]];
            TMP_Text label = buttons[r, c].GetComponentInChildren<TMP_Text>();
            label.text = symbols[board[r, c]];
            label.color = Color.white;
            buttons[r, c].transform.localScale = (r == selectedRow && c == selectedCol) ? Vector3.one * 1.08f : Vector3.one;
        }
    }

    private void BuildResultOverlay()
    {
        GameObject shade = new GameObject("Puzzle Result", typeof(RectTransform), typeof(Image));
        shade.transform.SetParent(panel, false);
        resultOverlay = shade.transform;
        RectTransform rect = shade.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
        rect.pivot = new Vector2(.5f, .5f);
        rect.anchoredPosition = new Vector2(0, -10);
        rect.sizeDelta = new Vector2(560, 310);
        EcoDialog.Panel(shade, EcoUI.Pine);
        EcoDialog.Emblem(resultOverlay, 155);
        resultTitle = AddText(resultOverlay, "Result Title", new Vector2(0, 85), new Vector2(460, 60), 30);
        resultBody = AddText(resultOverlay, "Result Details", new Vector2(0, 5), new Vector2(470, 90), 24);
        Button action = AddButton(resultOverlay, "Result Action", new Vector2(0, -90), new Vector2(250, 56), "CONTINUE");
        resultAction = action;
        resultActionLabel = action.GetComponentInChildren<TMP_Text>();
        resultOverlay.gameObject.SetActive(false);
    }

    private static TMP_Text AddText(Transform parent, string name, Vector2 pos, Vector2 size, float font)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
        rect.pivot = new Vector2(.5f, .5f);
        rect.anchoredPosition = pos;
        rect.sizeDelta = size;
        TMP_Text text = go.GetComponent<TMP_Text>();
        if (TMP_Settings.defaultFontAsset != null) text.font = TMP_Settings.defaultFontAsset;
        text.fontSize = font;
        EcoUI.Style(text,font,EcoUI.Ink,font >= 25);
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.Normal;
        return text;
    }

    private static Button AddButton(Transform parent, string name, Vector2 pos, Vector2 size, string label)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
        rect.pivot = new Vector2(.5f, .5f);
        rect.anchoredPosition = pos;
        rect.sizeDelta = size;
        Image image = go.GetComponent<Image>();
        image.color = new Color(.2f, .47f, .3f);
        Button button = go.GetComponent<Button>();
        button.targetGraphic = image;
        TMP_Text text = AddText(go.transform, "Label", Vector2.zero, Vector2.zero, 20);
        text.text = label;
        text.raycastTarget = false;
        text.rectTransform.anchorMin = Vector2.zero;
        text.rectTransform.anchorMax = Vector2.one;
        text.rectTransform.offsetMin = Vector2.zero;
        text.rectTransform.offsetMax = Vector2.zero;
        EcoDialog.Control(button, text, 20);
        return button;
    }
}
