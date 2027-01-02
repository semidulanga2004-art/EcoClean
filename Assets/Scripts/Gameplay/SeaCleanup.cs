using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static EcoUI;

// Ocean debris can be delivered in several trips, separately from the shore puzzles.
public sealed class SeaCleanup : MonoBehaviour
{
    private enum Stage { Ready, Jump, Dive, Loaded, Deliver, Done }
    private Stage stage;
    private static readonly Vector2[] Sites = {
        new(80,-110), new(120,-140), new(160,-110), new(140,-80),
        new(100,-50), new(160,-20), new(120,10), new(100,40),
        new(140,70), new(160,130), new(100,100), new(80,70)
    };
    private readonly Transform[] debris = new Transform[Sites.Length];
    internal static readonly Vector3 Berth = new(42,0,-55.8f);
    internal Transform Parking { get; private set; }
    internal bool AtBerth => boat.transform.position.z > Dock.z && Vector3.Distance(boat.transform.position,Berth) < 9;
    private Boat boat;
    private PlayerMovement player;
    private WastePickupController shore;
    private SortingBin[] bins;
    private DiveOutfit outfit;
    private RectTransform panel;
    private TMP_Text hint, status;
    private AudioSource sound;
    private AudioClip pickup, splash;
    private AudioSource surf, underwater;
    private float surfVolume, diveMix;
    private float lastSplash = -10;
    private int collected;
    private int delivered;
    private int InBag => collected - delivered;
    private float noticeUntil;
    private string notice;
    private static readonly Vector3 Dock = new(42,1.2f,-60);
    internal bool NearBoat { get; set; }
    internal bool HandlingBag => stage == Stage.Jump || stage == Stage.Dive || stage == Stage.Loaded || stage == Stage.Deliver;
    internal Transform Vessel => boat.transform;
    internal Transform[] Debris => debris;
    private bool Full => collected == debris.Length;

    internal void Initialize(Boat vessel)
    {
        boat = vessel;
        gameObject.AddComponent<BeachSoundscape>();
        player = GetComponent<PlayerMovement>();
        bins = FindObjectsByType<SortingBin>(FindObjectsSortMode.None);
        outfit = gameObject.AddComponent<DiveOutfit>();
        outfit.Build(vessel.transform, player);
        sound = gameObject.AddComponent<AudioSource>();
        splash = Resources.Load<AudioClip>("DiveSplash");
        underwater = gameObject.AddComponent<AudioSource>();
        underwater.playOnAwake = false;
        underwater.loop = true;
        underwater.volume = 0;
        underwater.clip = Resources.Load<AudioClip>("Underwater");
        foreach (var source in FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
        {
            if (source.gameObject.scene != gameObject.scene || !source.loop ||
                !source.clip || source.clip.name != "Beach surf") continue;
            surf = source;
            surfVolume = source.volume;
            break;
        }
        pickup = Resources.Load<AudioClip>("WastePickup");
        var models = FindFirstObjectByType<BeachModels>();
        Parking = models.gameObject.AddComponent<BeachLife>().Build(models,vessel);
        for (int i=0; i<Sites.Length; i++)
        {
            var site = new Vector3(Sites[i].x,0,Sites[i].y);
            if (Physics.Raycast(site,Vector3.down,out var hit,38,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                site.y = hit.point.y + .075f;
            else site.y = -2.5f;
            debris[i] = outfit.Debris(models,site,i);
        }

        var hud = new GameObject("Dive mission",typeof(Canvas),typeof(CanvasScaler));
        hud.transform.SetParent(transform,false);
        var canvas = hud.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 13;
        Scale(canvas);
        panel = Box(hud.transform,"Dive log",0,121,792,106,Dark,26);
        panel.anchorMin = panel.anchorMax = new Vector2(.5f,0);
        status = Label(panel,"",0,23,756,44,26,Gold);
        hint = Label(panel,"",0,-21,762,42,23,Paper);
        panel.gameObject.SetActive(false);
    }

    private void Tell(string message)
    {
        notice = message;
        noticeUntil = Time.time + 2f;
    }

    internal bool CanBoardOrLeave()
    {
        if (stage == Stage.Jump) return false;
        if (shore && shore.HasItem) { Tell("Empty your collection bin before boarding"); return false; }
        if (stage == Stage.Deliver) { Tell("Deliver the bag to a blue bin first"); return false; }
        if (boat.Driving)
        {
            if (!AtBerth) { Tell("Return to the P marker to disembark"); return false; }
            boat.Park();
        }
        return true;
    }

    internal void Boarded()
    {
        player.LeaveSea();
        player.ScubaEquipped = false;
        if (stage == Stage.Dive) stage = Full ? Stage.Loaded : Stage.Ready;
        outfit.SetGear(false);
        outfit.StowBag(boat.transform, InBag > 0);
        noticeUntil = 0;
    }

    internal Vector3 Disembark()
    {
        if (InBag > 0)
        {
            stage = Stage.Deliver;
            outfit.CarryBag();
        }
        return Dock;
    }

    private void LateUpdate()
    {
        if (!player || !underwater || !underwater.clip || Time.timeScale <= 0f) return;
        float target = player.IsDiving ? 1f : 0f;
        if (target == diveMix) return;

        // Keep the surf running silently so it resumes naturally on surfacing.
        if (diveMix == 0f) underwater.Play();
        diveMix = Mathf.MoveTowards(diveMix, target, Time.deltaTime / .65f);
        float mix = Mathf.SmoothStep(0f, 1f, diveMix);
        underwater.volume = .55f * mix;
        if (surf) surf.volume = surfVolume * (1f - mix);
        if (diveMix == 0f) underwater.Stop();
    }

    private void OnDisable()
    {
        if (surf) surf.volume = surfVolume;
        if (underwater)
        {
            underwater.Stop();
            underwater.volume = 0f;
        }
        diveMix = 0f;
    }

    private void Update()
    {
        if (!boat || !panel) return;
        if (!shore) shore = FindFirstObjectByType<WastePickupController>();
        if (Time.timeScale <= 0 || player.MovementLocked)
        {
            panel.gameObject.SetActive(false);
            return;
        }
        var kb = Keyboard.current;
        bool use = kb != null && kb.eKey.wasPressedThisFrame;
        // Boarding is unavailable with shore cargo. Leave E free for pier bins.
        if (HandlingBag || (NearBoat && (!shore || !shore.HasItem))) WastePickupController.ReserveInteraction();
        if (boat.Driving)
        {
            if (stage == Stage.Ready && kb != null && kb.gKey.wasPressedThisFrame)
            {
                if (TryLanding(out var landing)) { StartCoroutine(Jump(landing)); return; }
                Tell("Move into open water before jumping");
            }
            string nav = AtBerth ? "P   Park and unload" : "P   Pier   " + Guide(Berth);
            string action = stage == Stage.Ready ? (InBag > 0 ? $"Bag {InBag} • G Dive" : "G   Dive") : stage == Stage.Loaded ? "Bag aboard" : "Sea cleared";
            Show("WASD   Steer     /     Space   Brake     /     "+boat.SpeedKmh+" km/h",action+"      |      "+nav);
            return;
        }
        if (stage == Stage.Jump) return;
        if (stage == Stage.Deliver)
        {
            SortingBin bin = null;
            float best = float.MaxValue;
            foreach (var candidate in bins)
            {
                if (!candidate || candidate.acceptsCategory != WasteCategory.Plastic) continue;
                float distance = Vector3.Distance(transform.position,candidate.transform.position);
                if (distance < best) { best = distance; bin = candidate; }
            }
            if (!bin) return;
            Show($"DIVE BAG    /    {InBag} PLASTIC",best <= 2.6f ? "E   Empty the bag into the blue bin" : "Blue sorting bin   /   " + Guide(bin.transform.position));
            if (use && best <= 2.6f && SortingManager.Instance && !SortingManager.Instance.InteractionBlocked)
            {
                stage = Full ? Stage.Done : Stage.Ready;
                outfit.StowBag(boat.transform,false);
                int points = InBag * SortingManager.PointsPerItem;
                delivered = collected;
                SortingManager.Instance.RewardDive(delivered);
                Tell((Full ? "Sea cleared!" : $"{debris.Length-collected} left at sea") + $"    +{points} points");
            }
            return;
        }
        if (stage == Stage.Dive)
        {
            string title = $"BAG {InBag}    /    SEA {collected} of {debris.Length}    /    {Mathf.Max(0,-transform.position.y-1f):0.0} m deep";
            if (Full)
            {
                Show(title,NearBoat ? "Hold E to load the bag onto the boat" :
                    (player.IsDiving ? "C   Surface   /   " : "")+"Boat   /   "+Guide(boat.transform.position));
                return;
            }
            if (!player.IsDiving)
            {
                Show(title,NearBoat ? (InBag > 0 ? "Hold E to load bag and board" : "Hold E to board   /   C to dive") : InBag > 0 ?
                    "C   Dive   /   Return to boat   " + Guide(boat.transform.position) : "C   Dive to the seabed");
                return;
            }
            Transform target = null;
            float closest = float.MaxValue;
            foreach (var piece in debris)
            {
                if (!piece || !piece.gameObject.activeSelf) continue;
                float d = Vector3.Distance(transform.position + Vector3.up*.7f,piece.position);
                if (d < closest) { closest = d; target = piece; }
            }
            if (!target) return;
            bool reachable = closest <= 2.45f && transform.position.y < -1.8f;
            Show(title,(reachable ? "E   Collect "+target.name : target.name+"   /   "+Guide(target.position))+"    |    C   Surface");
            if (reachable && use)
            {
                target.gameObject.SetActive(false);
                collected++;
                outfit.FillBag(InBag/(float)debris.Length);
                if (pickup) sound.PlayOneShot(pickup);
            }
            return;
        }
        if (NearBoat && (!shore || !shore.HasItem)) Show("DIVE BOAT","Hold E to board");
        else if (stage == Stage.Ready && !player.IsSwimming && Vector3.Distance(transform.position,Dock)<16)
            Show("DIVE BOAT","Walk to the end of the pier    /    "+Guide(boat.transform.position));
        else if (player.IsSwimming) Show(player.IsDiving ? "UNDERWATER" : "SWIMMING",
            player.IsDiving ? "C   Surface" : player.CanStandUp ? "Space   Walk onto shore" : "C   Dive    /    Gear on boat   "+Guide(boat.transform.position));
        else if (Time.time < noticeUntil) Show("OCEAN CLEANUP",notice);
        else panel.gameObject.SetActive(false);
    }

    private void Show(string title,string message)
    {
        panel.gameObject.SetActive(true);
        status.text = title;
        hint.text = Time.time < noticeUntil ? notice : message;
    }

    private string Guide(Vector3 destination)
    {
        Vector3 to = Vector3.ProjectOnPlane(destination-transform.position,Vector3.up);
        Vector3 forward = Vector3.ProjectOnPlane(boat.Driving ? boat.transform.forward : Camera.main.transform.forward,Vector3.up);
        float angle = Vector3.SignedAngle(forward,to,Vector3.up);
        string dir = Mathf.Abs(angle)<20 ? "ahead" : Mathf.Abs(angle)>150 ? "behind" : angle<0 ? "left" : "right";
        return Mathf.CeilToInt(to.magnitude)+" m "+dir;
    }

    private bool TryLanding(out Vector3 point)
    {
        foreach (var side in new[]{-boat.transform.right,boat.transform.right,boat.transform.forward})
        {
            point = boat.transform.position + side * 4.2f;
            if (!WaterZone.TryGetSurface(point,out float surface)) continue;
            point.y = surface;
            if (Physics.CheckCapsule(point+Vector3.up,point-Vector3.up*1.5f,.31f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) continue;
            return true;
        }
        point = default;
        return false;
    }

    private void Splash()
    {
        if (!splash || Time.time - lastSplash <= 1f) return;
        sound.PlayOneShot(splash);
        lastSplash = Time.time;
    }

    private IEnumerator Jump(Vector3 water)
    {
        stage = Stage.Jump;
        boat.LaunchDiver();
        player.ScubaEquipped = true;
        outfit.SetGear(true);
        outfit.FillBag(InBag/(float)debris.Length);
        Show("GEAR ON","Mask, fins and collection bag ready");
        Vector3 start = transform.position;
        transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(water-start,Vector3.up));
        yield return new WaitForSeconds(.55f);
        Vector3 end = water - Vector3.up*.95f;
        for (float t=0;t<1;t+=Time.deltaTime/.96f)
        {
            transform.position = Vector3.Lerp(start,end,t)+Vector3.up*(5f*t*(1-t));
            if (t > .5f && transform.position.y <= water.y) Splash();
            outfit.JumpPhase = t;
            yield return null;
        }
        transform.position = end;
        outfit.JumpPhase = 0;
        Splash();
        player.EnterSea();
        player.GetComponent<CharacterController>().enabled = true;
        player.enabled = true;
        stage = Stage.Dive;
    }
}
