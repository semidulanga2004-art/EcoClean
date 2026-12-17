using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Spawns saved cleaners and gives each one a player-selected Beach zone.</summary>
public sealed class BeachWorkerManager : MonoBehaviour
{
    private const int WorkerCost = 25;
    private const int WorkerLimit = 3;
    private sealed class Worker
    {
        public Transform body;
        public int zone;
        public WasteItem target;
        public bool goingToBin;
    }

    private readonly List<Worker> workers = new List<Worker>();
    private readonly HashSet<int> claimedWasteIds = new HashSet<int>();
    private SortingManager sorter;
    private Transform assignmentRoot;
    private Button recruitButton;
    private TMP_Text coinLabel;
    private void Start()
    {
        sorter = SortingManager.Instance;
        int count = Mathf.Clamp(EcoProgressSave.RecruitedWorkers, 0, 12);
        count = Mathf.Min(count, WorkerLimit);
        for (int i = 0; i < count; i++) SpawnWorker(i);
        BuildAssignmentUi();
        RefreshRecruitmentUi();
    }

    private void Update()
    {
        for (int i = 0; i < workers.Count; i++)
        {
            Worker worker = workers[i];
            if (worker.target != null && !worker.target.isActiveAndEnabled)
            {
                claimedWasteIds.Remove(worker.target.GetInstanceID());
                worker.target = null;
            }
            if (worker.target == null)
            {
                worker.goingToBin = false;
                worker.target = FindWaste(worker.zone, worker.body.position, claimedWasteIds);
                if (worker.target != null) claimedWasteIds.Add(worker.target.GetInstanceID());
            }
            if (worker.target == null) continue;
            Vector3 wastePosition = worker.target.transform.position;
            wastePosition.y = worker.body.position.y;
            if (!worker.goingToBin && Vector3.Distance(worker.body.position, wastePosition) > 1.15f)
            {
                worker.body.position = Vector3.MoveTowards(worker.body.position, wastePosition, 2.4f * Time.deltaTime);
                continue;
            }
            worker.goingToBin = true;
            SortingBin bin = FindBin(worker.zone, worker.target.category);
            if (bin == null) continue;
            Vector3 binPosition = bin.transform.position;
            binPosition.y = worker.body.position.y;
            if (Vector3.Distance(worker.body.position, binPosition) > 1.35f)
            {
                worker.body.position = Vector3.MoveTowards(worker.body.position, binPosition, 2.4f * Time.deltaTime);
                continue;
            }
            if (sorter == null) sorter = SortingManager.Instance;
            int collectedId = worker.target.GetInstanceID();
            if (sorter != null)
            {
                sorter.SortForWorker(worker.target, bin);
            }
            claimedWasteIds.Remove(collectedId);
            worker.target = null;
        }
    }

    private void SpawnWorker(int index)
    {
        GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        body.name = "Beach Cleaner " + (index + 1);
        body.transform.position = new Vector3(-6f + index * .8f, 1f, -27f);
        body.transform.localScale = new Vector3(.55f, .8f, .55f);
        Collider collider = body.GetComponent<Collider>();
        if (collider != null) collider.isTrigger = true;
        body.GetComponent<Renderer>().material.color = new Color(.24f,.66f,.39f);
        workers.Add(new Worker { body = body.transform, zone = 0 });
    }

    private static WasteItem FindWaste(int zone, Vector3 from, HashSet<int> claimed)
    {
        WasteItem best = null;
        float distance = float.MaxValue;
        foreach (WasteItem item in FindObjectsByType<WasteItem>(FindObjectsSortMode.None))
        {
            if (item == null || !item.isActiveAndEnabled || item.beachZone != zone) continue;
            if (claimed.Contains(item.GetInstanceID())) continue;
            float d = (item.transform.position - from).sqrMagnitude;
            if (d < distance) { best = item; distance = d; }
        }
        return best;
    }

    private static SortingBin FindBin(int zone, WasteCategory category)
    {
        foreach (SortingBin bin in FindObjectsByType<SortingBin>(FindObjectsSortMode.None))
            if (bin != null && bin.beachZone == zone && bin.acceptsCategory == category) return bin;
        return null;
    }

    private void BuildAssignmentUi()
    {
        GameObject canvasObject = new GameObject("Cleaner Assignment UI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = canvasObject.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 15;
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920,1080);
        assignmentRoot = canvasObject.transform;
        coinLabel = CreateLabel(assignmentRoot, "Eco Coins: " + EcoProgressSave.EcoCoins, new Vector2(-28f, -104f), new Vector2(260f, 38f));
        recruitButton = CreateButton(assignmentRoot, "Hire Cleaner · 25 Coins", new Vector2(-28f, -148f), new Vector2(260f, 46f));
        recruitButton.onClick.AddListener(RecruitWorker);
        for (int i=0;i<workers.Count;i++)
            AddAssignmentButtons(i);
    }

    private void AddAssignmentButtons(int workerIndex)
    {
        for (int zone = 0; zone < 3; zone++)
        {
            int zoneIndex = zone;
            Button button = CreateButton(assignmentRoot, "W" + (workerIndex + 1) + " → Z" + (zone + 1),
                new Vector2(-28f - zone * 132f, -202f - workerIndex * 52f), new Vector2(124f, 40f));
            button.onClick.AddListener(() =>
            {
                if (workers[workerIndex].target != null) claimedWasteIds.Remove(workers[workerIndex].target.GetInstanceID());
                workers[workerIndex].zone = zoneIndex;
                workers[workerIndex].target = null;
            });
        }
    }

    private void RecruitWorker()
    {
        if (workers.Count >= WorkerLimit || !EcoProgressSave.TryRecruitWorker(WorkerCost)) return;
        int index = workers.Count;
        SpawnWorker(index);
        AddAssignmentButtons(index);
        RefreshRecruitmentUi();
    }

    private void RefreshRecruitmentUi()
    {
        if (recruitButton != null) recruitButton.interactable = workers.Count < WorkerLimit && EcoProgressSave.EcoCoins >= WorkerCost;
        if (coinLabel != null) coinLabel.text = "ECO COINS: " + EcoProgressSave.EcoCoins;
        if (workers.Count >= WorkerLimit && recruitButton != null) recruitButton.GetComponentInChildren<TMP_Text>().text = "WORKER LIMIT REACHED";
    }

    private static TMP_Text CreateLabel(Transform parent, string label, Vector2 position, Vector2 size)
    {
        GameObject go = new GameObject("Worker Panel Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>(); rect.anchorMin = rect.anchorMax = new Vector2(1, 1); rect.pivot = new Vector2(1, 1); rect.anchoredPosition = position; rect.sizeDelta = size;
        TMP_Text text = go.GetComponent<TMP_Text>(); if (TMP_Settings.defaultFontAsset != null) text.font = TMP_Settings.defaultFontAsset;
        text.text = label; text.fontSize = 19; text.color = Color.white; text.alignment = TextAlignmentOptions.Right; text.raycastTarget = false;
        return text;
    }

    private static Button CreateButton(Transform parent,string label,Vector2 position,Vector2 size)
    {
        GameObject go=new GameObject(label,typeof(RectTransform),typeof(Image),typeof(Button));go.transform.SetParent(parent,false);
        RectTransform rt=go.GetComponent<RectTransform>();rt.anchorMin=rt.anchorMax=new Vector2(1,1);rt.pivot=new Vector2(1,1);rt.anchoredPosition=position;rt.sizeDelta=size;
        Image image=go.GetComponent<Image>();image.color=new Color(.1f,.32f,.22f,.94f);Button b=go.GetComponent<Button>();b.targetGraphic=image;
        GameObject textObj=new GameObject("Label",typeof(RectTransform),typeof(TextMeshProUGUI));textObj.transform.SetParent(go.transform,false);RectTransform tr=textObj.GetComponent<RectTransform>();tr.anchorMin=Vector2.zero;tr.anchorMax=Vector2.one;tr.offsetMin=Vector2.zero;tr.offsetMax=Vector2.zero;
        TMP_Text text=textObj.GetComponent<TMP_Text>();if(TMP_Settings.defaultFontAsset!=null)text.font=TMP_Settings.defaultFontAsset;text.text=label;text.fontSize=17;text.color=Color.white;text.alignment=TextAlignmentOptions.Center;text.raycastTarget=false;
        EcoDialog.Control(b, text, 17);
        return b;
    }
}
