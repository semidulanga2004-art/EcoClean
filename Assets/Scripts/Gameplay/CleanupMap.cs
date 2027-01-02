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
    private SortingManager manager;
    private PlayerMovement player;
    internal static bool IsOpen { get; private set; }
    private Boat boat;
    private RectTransform hotspot, seaGuide;
    private Transform[] seaLitter;
    private TMP_Text seaLabel;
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
        seaLitter = dive.Debris;
        foreach (var item in seaLitter) ocean.Add((item,Marker(viewport,Coral,false)));
        hotspot = Box(viewport,"Sea litter concentration",0,0,100,100,new Color32(255,174,28,86),50);
        hotspot.SetSiblingIndex(1);
        seaGuide = Box(frame,"Sea litter guide",0,0,236,42,Dark,16);
        seaLabel = Label(seaGuide,"",0,0,226,38,20,Gold);
        seaGuide.gameObject.SetActive(false);
        hotspot.gameObject.SetActive(false);
        heading.SetAsLastSibling();
    }

    // Rank active dive sites by nearby debris. Break ties by sailing distance.
    private void UpdateSeaGuide(float scale, Vector2 shift)
    {
        const float radius = 52;
        int best = 0;
        float distance = float.MaxValue;
        Vector3 centre = default;
        if (boat && boat.Driving)
        {
            foreach (var site in seaLitter)
            {
                if (!site || !site.gameObject.activeInHierarchy) continue;
                int count = 0;
                foreach (var other in seaLitter)
                {
                    if (other && other.gameObject.activeInHierarchy &&
                        (Project(other.position)-Project(site.position)).sqrMagnitude <= radius*radius) count++;
                }
                float d = (Project(site.position)-Project(boat.transform.position)).magnitude;
                if (count < best || (count == best && d >= distance)) continue;
                best = count;
                distance = d;
                centre = site.position;
            }
        }
        hotspot.gameObject.SetActive(best > 0);
        seaGuide.gameObject.SetActive(best > 0);
        if (best == 0) return;
        var point = Project(centre)*scale + shift;
        hotspot.sizeDelta = Vector2.one * (2*radius*scale);
        hotspot.anchoredPosition = point;
        if (expanded)
        {
            seaGuide.anchoredPosition = new Vector2(Mathf.Clamp(point.x,-580,580),Mathf.Clamp(point.y+65,-290,290));
            seaLabel.SetText("Sea litter: {0} in 52 m",best);
        }
        else
        {
            seaGuide.anchoredPosition = new Vector2(0,123);
            var delta = centre - boat.transform.position;
            float angle = Vector3.SignedAngle(boat.transform.forward,Vector3.ProjectOnPlane(delta,Vector3.up),Vector3.up);
            string direction = distance < 8 ? "Dive" : Mathf.Abs(angle)<23 ? "Ahead" :
                Mathf.Abs(angle)>150 ? "Behind" : angle>0 ? "Right" : "Left";
            seaLabel.text = $"Sea x{best}   {direction}   {Mathf.RoundToInt(distance)} m";
        }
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
        // Underground, the local view follows the metro. The overview always shows street-level objectives.
        bool below = !expanded && metro && player.transform.position.y < -2.8f;
        mapImage.texture = below ? metro : surface;
        float scale = expanded ? fit*zoom : boat && boat.Driving ? 1.45f : 6f;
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
        int ground = remaining;
        foreach (var (target,pin) in ocean)
        {
            bool show = target && target.gameObject.activeInHierarchy;
            if (show)
            {
                bool parking = target == ocean[1].target;
                if (!parking && target != ocean[0].target) remaining++;
                pin.anchoredPosition = Project(target.position)*scale + shift;
                if (parking) pin.anchoredPosition += Vector2.up*30;
                show = viewport.rect.Contains(pin.anchoredPosition);
            }
            if (pin.gameObject.activeSelf != show) pin.gameObject.SetActive(show);
        }
        if (hotspot) UpdateSeaGuide(scale,shift);
        if (expanded && beach && seaLitter != null)
            counter.SetText("Beach on ground  {0}/{1}\nUnderwater left  {2}/{3}",ground,
                BeachLevelBootstrap.ZoneCount * BeachLevelBootstrap.WastePerZone,remaining-ground,seaLitter.Length);
        else if (expanded) counter.SetText("{0} litter locations",remaining);
    }
}
