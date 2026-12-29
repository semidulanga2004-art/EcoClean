using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static EcoUI;

// The map uses the same world X/Z coordinates as the orthographic level captures.
public sealed class CleanupMap : MonoBehaviour
{
    private readonly List<(Behaviour source, RectTransform pin)> pins = new();
    private readonly List<(Transform target, RectTransform pin)> ocean = new();
    internal static bool IsOpen { get; private set; }
    private SortingManager manager;
    private WastePickupController carry;
    private TMP_Text mode, diveStatus;
    private SeaCleanup sea;
    private PlayerMovement player;
    private Boat boat;
    // Boarding disables walking, but the driver still needs navigation.
    private bool MapBlocked => boat && boat.Driving
        ? Time.timeScale <= 0 || player.MovementLocked
        : manager.ClockPaused;
    private Canvas canvas;
    private RectTransform frame, viewport, photo, heading, overview, small;
    private TMP_Text counter;
    private Texture2D surface, metro;
    private RawImage mapImage;
    private Vector2 worldSize, origin, pan;
    private bool beach, expanded;
    private float zoom = 1, previousSpeed;
    private static readonly Color Coral = new Color32(255, 100, 64, 255);
    private static readonly Color Blue = new Color32(28, 102, 238, 255);
    private static readonly Vector2 Mini = new(226, 180);
    private static readonly Vector2 Large = new(1416, 646);

    internal void Initialize(SortingManager owner, PlayerMovement actor)
    {
        manager = owner;
        carry = owner.GetComponent<WastePickupController>();
        player = actor;
        string scene = gameObject.scene.name;
        beach = scene == "Beach";
        string level = beach ? "Beach" : scene == "City" ? "City" : "Park";
        origin = beach ? new Vector2(76,0) : level == "City" ? Vector2.zero : new Vector2(40,0);
        worldSize = beach ? new Vector2(260,404) : level == "City" ? new Vector2(128,128) : new Vector2(144,78);
        surface = Resources.Load<Texture2D>("EcoArt/Map" + level);
        if (!surface) { enabled = false; return; }

        if (level == "City") metro = Resources.Load<Texture2D>("EcoArt/MapMetro");
        var hud = new GameObject("Cleanup map",typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
        hud.transform.SetParent(transform,false);
        canvas = hud.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 12;
        Scale(canvas);
        overview = Node(hud.transform,"Map overlay",0,0,0,0);
        Fill(overview);
        var shade = overview.gameObject.AddComponent<Image>();
        shade.color = new Color32(3,25,33,192);
        var card = Box(overview,"Atlas",0,0,1456,830,Dark,32);
        Label(card,level.ToUpperInvariant()+"  /  CLEANUP MAP",-465,371,480,58,34,Paper,true,TextAlignmentOptions.Left);
        counter = Label(card,"",-25,371,320,54,beach ? 21 : 27,Gold);
        Label(card,"Scroll to zoom    /    Drag to pan",355,371,360,48,21,Mint);
        Action(card,"Close map","Close",630,371,152,54,Gold,Ink).onClick.AddListener(Toggle);
        Key(card,-622,"You",Blue);
        Key(card,beach?-430:-365,"Litter",Coral);
        Key(card,beach?-238:-85,"Sorting bin",Gold,true);
        Label(card,"North " + (beach ? "right" : "up") + "     /     Esc to return",460,-374,470,45,23,Mint,true,TextAlignmentOptions.Right);
        small = Node(hud.transform,"Local map",0,0,0,0);
        small.anchorMin = small.anchorMax = Vector2.zero;
        var open = Action(small,"Open map","M    Map",152,314,240,48,Dark,Paper);
        open.onClick.AddListener(Toggle);
        if (beach)
        {
            var button = Action(small,"Basket mode","B    Basket",152,372,240,48,Dark,Paper);
            button.onClick.AddListener(carry.ToggleBasket);
            mode = button.GetComponentInChildren<TMP_Text>();
            sea = actor.GetComponent<SeaCleanup>();
            if (sea)
            {
                var trip = Action(small,"Dive trip","G    Sea cleanup",152,430,240,48,Dark,Paper);
                trip.onClick.AddListener(sea.Toggle);
                diveStatus = trip.GetComponentInChildren<TMP_Text>();
            }
        }
        frame = Box(hud.transform,"Map border",0,0,0,0,Ink,10);
        viewport = Node(frame,"Map view",0,0,0,0);
        viewport.gameObject.AddComponent<RectMask2D>();
        photo = Node(viewport,level+" aerial",0,0,0,0);
        mapImage = photo.gameObject.AddComponent<RawImage>();
        mapImage.texture = surface;
        mapImage.raycastTarget = false;
        foreach (var bin in FindObjectsByType<SortingBin>(FindObjectsSortMode.None))
            pins.Add((bin, Marker(viewport,Gold,true)));
        foreach (var item in FindObjectsByType<WasteItem>(FindObjectsInactive.Include,FindObjectsSortMode.None))
            pins.Add((item, Marker(viewport,Coral,false)));
        if (beach)
        {
            Key(card,-14,"Boat",Mint,true);
            Key(card,145,"P  Pier",Paper,true);
            StartCoroutine(AddOceanPins());
        }
        heading = Node(viewport,"Player heading",0,0,0,0);
        Box(heading,"Pointer",0,12,16,16,Paper,2).localRotation = Quaternion.Euler(0,0,45);
        Box(heading,"Ring",0,0,27,27,Paper,14);
        Box(heading,"You",0,0,20,20,Blue,10);
        Box(heading,"Centre",0,0,7,7,Color.white,4);
        Layout();
    }

    private System.Collections.IEnumerator AddOceanPins()
    {
        yield return null;
        var dive = player.GetComponent<SeaCleanup>();
        if (!dive) yield break;
        boat = dive.Vessel.GetComponent<Boat>();
        ocean.Add((dive.Vessel, Marker(viewport,Mint,true)));
        var parking = Box(viewport,"Pier parking",0,0,34,34,Paper,8);
        Label(parking,"P",0,0,32,32,26,Ink);
        ocean.Add((dive.Parking,parking));
        foreach (var item in dive.Debris) ocean.Add((item,Marker(viewport,Coral,false)));
        heading.SetAsLastSibling();
    }

    private static RectTransform Marker(Transform parent,Color color,bool bin)
    {
        float size = bin ? 17 : 14;
        var dot = Box(parent,bin ? "Bin" : "Litter",0,0,size,size,Ink,bin ? 2 : 7);
        Box(dot,"Pin",0,0,size-4,size-4,color,bin ? 1 : 5);
        return dot;
    }

    private static void Key(Transform parent,float x,string title,Color color,bool bin=false)
    {
        Box(parent,title+" key",x-55,-374,22,22,color,bin ? 3 : 11);
        Label(parent,title,x+48,-374,170,45,25,Paper,true,TextAlignmentOptions.Left);
    }

    private void Layout()
    {
        canvas.sortingOrder = expanded ? 300 : 12;
        overview.gameObject.SetActive(expanded);
        small.gameObject.SetActive(!expanded);
        frame.gameObject.SetActive(expanded);
        frame.anchorMin = frame.anchorMax = expanded ? Vector2.one*.5f : Vector2.zero;
        frame.anchoredPosition = expanded ? Vector2.zero : new Vector2(152,434);
        viewport.sizeDelta = expanded ? Large : Mini;
        frame.sizeDelta = viewport.sizeDelta + Vector2.one*12;
        photo.localRotation = Quaternion.Euler(0,0,beach && expanded ? -90 : 0);
        foreach (var (_,pin) in pins) pin.localScale = Vector3.one * (expanded ? 1f : .84f);
        zoom = 1;
        pan = Vector2.zero;
    }

    private void Toggle()
    {
        if (!expanded && MapBlocked) return;
        expanded = !expanded;
        IsOpen = expanded;
        if (expanded)
        {
            previousSpeed = Time.timeScale;
            Time.timeScale = 0;
        }
        else Time.timeScale = previousSpeed;
        Layout();
    }

    private void OnDisable()
    {
        if (expanded) Toggle();
        if (canvas) canvas.enabled = false;
    }

    private Vector2 Project(Vector3 p)
    {
        var v = new Vector2(p.x,p.z)-origin;
        return beach && expanded ? new Vector2(v.y,-v.x) : v;
    }

    private void LateUpdate()
    {
        if (!expanded && MapBlocked) { canvas.enabled = false; return; }
        canvas.enabled = true;
        var kb = Keyboard.current;
        if (kb != null && (kb.mKey.wasPressedThisFrame || (expanded && kb.escapeKey.wasPressedThisFrame))) Toggle();
        if (!expanded)
        {
            if (diveStatus) diveStatus.text = sea.Active ? $"G    Sea {sea.Collected}/{sea.Debris.Length}" : "G    Sea cleanup";
            if (mode) mode.text = carry.BasketMode ? "B    Basket on" : "B    Use basket";
            return;
        }
        Vector2 extent = beach && expanded ? new Vector2(worldSize.y,worldSize.x) : worldSize;
        float fit = Mathf.Min(Large.x/extent.x,Large.y/extent.y);
        if (expanded && Mouse.current is Mouse mouse)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport,mouse.position.ReadValue(),null,out var cursor);
            if (viewport.rect.Contains(cursor))
            {
                float scroll = mouse.scroll.y.ReadValue();
                if (scroll != 0)
                {
                    float old = zoom;
                    zoom = Mathf.Clamp(zoom * (scroll > 0 ? 1.3f : 1/1.3f),1,12);
                    pan = cursor + (pan-cursor)*(zoom/old);
                }
                if (mouse.leftButton.isPressed) pan += mouse.delta.ReadValue()/canvas.scaleFactor;
            }
            Vector2 limit = Vector2.Max(Vector2.zero,(extent*fit*zoom-Large)*.5f);
            pan = Vector2.Min(limit,Vector2.Max(-limit,pan));
        }
        // Switch to the metro floor when underground.
        bool below = metro && player.transform.position.y < -2.8f;
        mapImage.texture = below ? metro : surface;
        float scale = expanded ? fit*zoom : 6f;
        var here = Project(player.transform.position)*scale;
        var shift = expanded ? pan : -here;
        photo.sizeDelta = worldSize*scale;
        photo.anchoredPosition = shift;
        heading.anchoredPosition = here+shift;
        heading.localRotation = Quaternion.Euler(0,0,-player.transform.eulerAngles.y-(beach && expanded ? 90 : 0));
        int remaining = 0;
        foreach (var (source,pin) in pins)
        {
            bool show = !below && source && source.isActiveAndEnabled;
            if (show)
            {
                if (source is WasteItem) remaining++;
                var point = Project(source.transform.position)*scale+shift;
                show = viewport.rect.Contains(point);
                if (show)
                {
                    pin.anchoredPosition = point;
                    if (expanded) pin.localScale = Vector3.one * Mathf.Clamp(scale / 9f, .54f, 1.2f);
                }
            }
            if (pin.gameObject.activeSelf != show) pin.gameObject.SetActive(show);
        }
        foreach (var (target,pin) in ocean)
        {
            bool show = target && target.gameObject.activeInHierarchy;
            if (show)
            {
                bool parking = target == ocean[1].target;

                pin.anchoredPosition = Project(target.position)*scale + shift;
                if (parking) pin.anchoredPosition += Vector2.up*30;
                show = viewport.rect.Contains(pin.anchoredPosition);
            }
            if (pin.gameObject.activeSelf != show) pin.gameObject.SetActive(show);
        }
        if (!beach || !sea)
        {
            counter.SetText("{0} litter locations",remaining);
            return;
        }

        // Count loose waste before viewport clipping. Carried items have no ground pin.
        const int total = BeachLevelBootstrap.ZoneCount * BeachLevelBootstrap.WastePerZone;
        // Turning off sea cleanup hides debris without collecting it.
        int underwater = 0;
        foreach (var debris in sea.Debris)
            if (debris) underwater++;
        counter.SetText("Beach on ground  {0}/{1}\nUnderwater left  {2}/{3}",
            remaining, total, underwater, sea.Debris.Length);
    }
}
