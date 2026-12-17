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
        zones = GetComponent<BeachZoneManager>();
        surfaces.AddRange(Terrain.activeTerrains);
        litter = FindObjectsByType<WasteItem>(FindObjectsSortMode.None);
        int count = Mathf.Clamp(EcoProgressSave.RecruitedWorkers, 0, 12);
        count = Mathf.Min(count, WorkerLimit);
        for (int i = 0; i < count; i++) SpawnWorker(i);
        BuildAssignmentUi();
        var chip = EcoUI.Box(assignmentRoot,"Specialist status",0,-145,476,56,EcoUI.Dark,27);
        chip.anchorMin=chip.anchorMax=new Vector2(.5f,1);
        activity=EcoUI.Label(chip,"",0,0,452,52,22,EcoUI.Paper);
        chip.gameObject.SetActive(false);
        RefreshRecruitmentUi();
    }

    private void Update()
    {
        if (!sorter || sorter.InteractionBlocked) return;
        SpecialistStep();
        for (int i = 0; i < workers.Count; i++)
        {
            Worker worker = workers[i];
            if (worker.zone != lastZone) continue;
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

    private WasteItem FindWaste(int zone, Vector3 from, HashSet<int> claimed)
    {
        WasteItem best = null;
        float distance = float.MaxValue;
        foreach (WasteItem item in litter)
        {
            if (item == null || !item.isActiveAndEnabled || item.beachZone != zone) continue;
            if (claimed.Contains(item.GetInstanceID())) continue;
            if (NatureCollection.Jobs[zone]==item.category && EcoProgressSave.HasSpecialist(zone)) continue;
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

    // The coin cleaners keep their flexible assignments. Specialists reserve through
    // the same claim set and disable WasteItem just like Timmy does while carrying.
    private sealed class Specialist
    {
        public Transform body, hand;
        public Animator animator;
        public WasteItem item;
        public SortingBin bin;
        public Vector3 origin, dropStart;
        public Quaternion rotation;
        public Collider collider;
        public bool wasEnabled;
        public float timer;
        public int claim;
        public Phase phase;
    }

    private enum Phase { Search, Approach, Lift, Carry, Deposit }
    private readonly Specialist[] team = new Specialist[3];
    private BeachZoneManager zones;
    private WasteItem[] litter;
    private TMP_Text activity;
    private float poll;
    private int lastZone=-1;

    private void SpecialistStep()
    {
        int zone=zones.GetNextZoneToRestore();
        if (zone!=lastZone)
        {
            if (lastZone>=0 && team[lastZone]!=null)
            {
                Release(team[lastZone]);
                team[lastZone].animator.SetFloat("Speed",0);
            }
            activity.transform.parent.gameObject.SetActive(false);
            lastZone=zone;
            poll=0;
        }
        if (zone<0) return;
        var w=team[zone];
        if (w==null)
        {
            if (Time.time<poll) return;
            poll=Time.time+.4f;
            if (!EcoProgressSave.HasSpecialist(zone)) return;
            var home=BeachLevelBootstrap.GetZoneCenters()[zone]+new Vector3(-1.5f,0,-1.1f);
            home.y=Ground(home);
            var actor=NatureCollection.Data.Spawn(zone,home,Quaternion.identity);
            var anim=actor.GetComponentInChildren<Animator>();
            w=team[zone]=new Specialist { body=actor.transform,animator=anim,
                hand=anim.GetBoneTransform(HumanBodyBones.RightHand),bin=FindBin(zone,NatureCollection.Jobs[zone]) };
            activity.transform.parent.gameObject.SetActive(true);
            SetJob(w,Phase.Search);
        }
        if (!w.body || !w.body.gameObject.activeInHierarchy || !w.bin) { Release(w); return; }
        if (w.phase==Phase.Search)
        {
            if (Time.time<poll) return;
            poll=Time.time+.4f;
            float best=float.MaxValue;
            foreach(var item in litter)
            {
                if (!item || !item.isActiveAndEnabled || item.beachZone!=zone ||
                    item.category!=NatureCollection.Jobs[zone] || !sorter.CanCollect(item) ||
                    claimedWasteIds.Contains(item.GetInstanceID())) continue;
                float distance=(w.body.position-item.transform.position).sqrMagnitude;
                if (distance<best) { best=distance; w.item=item; }
            }
            if (!w.item)
            {
                activity.text="Helper "+(zone+1)+"   •   "+NatureCollection.Jobs[zone]+" cleared";
                return;
            }
            w.claim=w.item.GetInstanceID();
            claimedWasteIds.Add(w.claim);
            w.origin=w.item.transform.position;
            w.rotation=w.item.transform.rotation;
            w.collider=w.item.GetComponent<Collider>();
            w.wasEnabled=w.collider && w.collider.enabled;
            w.item.enabled=false;
            SetJob(w,Phase.Approach);
        }
        if (!w.item || !w.item.gameObject.activeInHierarchy || !sorter.CanCollect(w.item))
        {
            Release(w);
            return;
        }
        w.timer+=Time.deltaTime;
        switch(w.phase)
        {
            case Phase.Approach:
                if (WalkTo(w,w.origin,.52f)) SetJob(w,Phase.Lift);
                break;
            case Phase.Lift:
                if(w.collider) w.collider.enabled=false;
                if(w.timer>=.78f) SetJob(w,Phase.Carry);
                break;
            case Phase.Carry:
                if(WalkTo(w,w.bin.transform.position,1.05f))
                {
                    w.dropStart=w.item.transform.position;
                    SetJob(w,Phase.Deposit);
                }
                break;
            case Phase.Deposit:
                if (w.timer<.65f) break;
                if (w.item.category==w.bin.acceptsCategory && w.bin.beachZone==zone)
                {
                    w.item.enabled=true;
                    sorter.SortForWorker(w.item,w.bin);
                }
                Release(w);
                break;
        }
    }

    private readonly List<Terrain> surfaces = new List<Terrain>();

    private float Ground(Vector3 spot)
    {
        foreach (var t in surfaces)
        {
            var p=spot-t.transform.position;
            if (p.x>=0 && p.z>=0 && p.x<t.terrainData.size.x && p.z<t.terrainData.size.z)
                return t.SampleHeight(spot)+t.transform.position.y;
        }
        return 0;
    }

    private bool WalkTo(Specialist w,Vector3 to,float reach)
    {
        Vector3 delta=Vector3.ProjectOnPlane(to-w.body.position,Vector3.up);
        if(delta.sqrMagnitude>.001f)
            w.body.rotation=Quaternion.RotateTowards(w.body.rotation,Quaternion.LookRotation(delta),480*Time.deltaTime);
        if(delta.magnitude<=reach) return true;
        Vector3 pos=w.body.position+delta.normalized*Mathf.Min(delta.magnitude-reach+.001f,2.1f*Time.deltaTime);
        pos.y=Ground(pos);
        w.body.position=pos;
        return false;
    }

    private void SetJob(Specialist w,Phase phase)
    {
        w.phase=phase;
        w.timer=0;
        w.animator.SetFloat("Speed",phase==Phase.Approach || phase==Phase.Carry ? 1 : 0);
        string verb=phase switch {
            Phase.Search=>"Looking for", Phase.Approach=>"Collecting", Phase.Lift=>"Picking up",
            Phase.Carry=>"Carrying", _=>"Depositing"
        };
        activity.text="Helper "+(lastZone+1)+"   •   "+verb+" "+NatureCollection.Jobs[lastZone].ToString().ToLowerInvariant();
    }

    private void LateUpdate()
    {
        if (lastZone<0) return;
        var w=team[lastZone];
        if (w==null || !w.item || !w.body || w.phase==Phase.Approach || w.phase==Phase.Search) return;
        // Layer a bending motion over the shared idle and use the animated hand socket.
        float bend=w.phase==Phase.Lift ? Mathf.Sin(Mathf.PI*w.timer/.78f) : 0;
        var spine=w.animator.GetBoneTransform(HumanBodyBones.Spine);
        if (spine) spine.Rotate(w.body.right,43*bend,Space.World);
        var arm=w.animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
        if (arm) arm.Rotate(w.body.right,-38*(1-bend),Space.World);
        Vector3 grip=w.hand ? w.hand.position : w.body.position+Vector3.up;
        if(w.phase==Phase.Deposit)
        {
            float t=Mathf.Clamp01(w.timer/.65f);
            w.item.transform.position=Vector3.Lerp(w.dropStart,w.bin.transform.position+Vector3.up*.54f,t)
                + Vector3.up*(.48f*Mathf.Sin(t*Mathf.PI));
        }
        else w.item.transform.position=Vector3.Lerp(w.origin,grip,w.phase==Phase.Lift?Mathf.SmoothStep(0,1,(w.timer-.24f)/.43f):1);
    }

    private void Release(Specialist w)
    {
        claimedWasteIds.Remove(w.claim);
        if(w.item && w.item.gameObject.activeSelf)
        {
            w.item.transform.SetPositionAndRotation(w.origin,w.rotation);
            if(w.collider) w.collider.enabled=w.wasEnabled;
            w.item.enabled=true;
        }
        w.item=null;
        w.phase=Phase.Search;
        if(w.animator) w.animator.SetFloat("Speed",0);
    }

    private void OnDisable()
    {
        foreach(var w in team) if(w!=null) Release(w);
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
