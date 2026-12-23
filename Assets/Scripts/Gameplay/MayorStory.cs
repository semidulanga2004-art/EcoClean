using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// City-only adaptation of the mayor and spoken briefing from PR #14.
public sealed class MayorStory : MonoBehaviour
{
    readonly Dictionary<string, Material> palette = new Dictionary<string, Material>();
    readonly Dictionary<PrimitiveType, Mesh> meshes = new Dictionary<PrimitiveType, Mesh>();
    const string Ink = "202D40", Ivory = "FFF2D4", Gold = "FFBD34";
    Transform root;
    Citizen mayor;
    Camera view;
    ThirdPersonCameraFollow follow;
    PlayerMovement player;
    Vector3 position;
    Quaternion rotation;
    float fov;
    AudioSource voice;
    TextMeshProUGUI caption;
    float elapsed;
    bool running;

    public void Begin(PlayerMovement timmy, Camera camera, Vector3 station)
    {
        if (timmy.MovementLocked) { Destroy(this); return; }
        player = timmy;
        view = camera;
        position = view.transform.position;
        rotation = view.transform.rotation;
        fov = view.fieldOfView;
        follow = view.GetComponent<ThirdPersonCameraFollow>();
        if (follow && !follow.enabled) follow = null;
        running = true;
        player.SetMovementLocked(true);
        if (follow) follow.enabled = false;

        root = new GameObject("City briefing").transform;
        root.position = station + new Vector3(0, 0, -3.5f);
        foreach (var type in new[]{PrimitiveType.Cube, PrimitiveType.Sphere})
        {
            var sample = GameObject.CreatePrimitive(type);
            meshes[type] = sample.GetComponent<MeshFilter>().sharedMesh;
            sample.SetActive(false);
            Destroy(sample);
        }
        mayor = CreateMayor();
        mayor.body.localRotation = Quaternion.Euler(0, 180, 0);
        CreateCaptions();
        voice = root.gameObject.AddComponent<AudioSource>();
        voice.clip = Resources.Load<AudioClip>("MayorBriefing");
        if (voice.clip) voice.Play();
        Frame(0);
    }

    void CreateCaptions()
    {
        var panel = new GameObject("Mayor captions", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(Image), typeof(Button));
        panel.transform.SetParent(root, false);
        var canvas = panel.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 120;
        panel.GetComponent<Image>().color = Color.clear;
        panel.GetComponent<Button>().onClick.AddListener(Finish);
        var scale = panel.GetComponent<CanvasScaler>();
        scale.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scale.referenceResolution = new Vector2(1280,720);
        var strip = new GameObject("Dialogue", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        strip.transform.SetParent(panel.transform,false);
        strip.color = new Color(.014f,.09f,.105f,.94f);
        strip.rectTransform.anchorMin = new Vector2(.07f,.09f);
        strip.rectTransform.anchorMax = new Vector2(.93f,.26f);
        strip.rectTransform.offsetMin = strip.rectTransform.offsetMax = Vector2.zero;
        caption = new GameObject("Mayor", typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        caption.transform.SetParent(strip.transform,false);
        caption.alignment = TextAlignmentOptions.MidlineLeft;
        caption.enableAutoSizing = true;
        caption.fontSizeMax = 28;
        caption.fontSizeMin = 12;
        caption.rectTransform.anchorMin = Vector2.zero;
        caption.rectTransform.anchorMax = Vector2.one;
        caption.rectTransform.offsetMin = new Vector2(24,4);
        caption.rectTransform.offsetMax = new Vector2(-24,-4);
    }

    void Update()
    {
        if (!running) return;
        elapsed += Time.unscaledDeltaTime;
        if (!view || elapsed >= 16 || Keyboard.current?.escapeKey.wasPressedThisFrame == true)
            Finish();
        else Frame(elapsed);
    }

    void Frame(float t)
    {
        mayor.head.localEulerAngles = new Vector3(3*Mathf.Sin(t*3),6*Mathf.Sin(t*1.7f),0);
        mayor.mouth.localScale = new Vector3(.12f,t < 3.6f ? .024f+.055f*Mathf.Abs(Mathf.Sin(16*t)) : .019f,.03f);
        mayor.arm[0].localEulerAngles = new Vector3(t < 3.6f ? -57+18*Mathf.Sin(t*4) : 0,0,-10);
        string line;
        if (t < 4.5f)
        {
            line = "I'm the mayor. I'd like you to lead our city cleanup.";
            Shot(new Vector3(-.45f+.1f*t,1.65f,-3.7f+.16f*t), new Vector3(0,1.33f,0),40);
        }
        else if (t < 8)
        {
            line = "Every day, hundreds of people walk this way.";
            Shot(new Vector3(-10,13,-9+(t-4.5f)*2),new Vector3(-17,0,-9),58);
        }
        else
        {
            line = t < 13.3f ? "Take the litter to the sorting station. Match each item to its bin."
                : "Sort nine items across three sectors. Press E to pick up and sort.";
            Shot(new Vector3(-3+(t-8)*.6f,4.6f,-2),new Vector3(0,.4f,2.5f),54);
        }
        caption.text = "<color=#93F1AC><size=70%><b>MAYOR    /    CITY CLEANUP</b>           Tap or press Esc to skip</size></color>\n" + line;
    }

    void Shot(Vector3 offset, Vector3 target, float angle)
    {
        view.transform.SetPositionAndRotation(root.position+offset, Quaternion.LookRotation(target-offset));
        view.fieldOfView = angle;
    }

    void Finish()
    {
        if (!running) return;
        running = false;
        if (voice) voice.Stop();
        if (view)
        {
            view.transform.SetPositionAndRotation(position, rotation);
            view.fieldOfView = fov;
        }
        if (follow) follow.enabled = true;
        if (player) player.SetMovementLocked(false);
        if (root) Destroy(root.gameObject);
        foreach (var material in palette.Values) Destroy(material);
        Destroy(this);
    }

    void OnDisable() => Finish();

    static Transform Group(Transform parent,string name,float x,float y,float z)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent,false);
        t.localPosition = new Vector3(x,y,z);
        return t;
    }

    Transform Part(Transform parent,string hex,float x,float y,float z,float w,float h,float d,
        PrimitiveType shape=PrimitiveType.Cube)
    {
        if (!palette.TryGetValue(hex,out var mat))
        {
            ColorUtility.TryParseHtmlString("#"+hex,out var color);
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color=color, enableInstancing=true };
            mat.SetFloat("_Smoothness",.15f);
            palette.Add(hex,mat);
        }
        var t = Group(parent,shape.ToString(),x,y,z);
        t.localScale = new Vector3(w,h,d);
        t.gameObject.AddComponent<MeshFilter>().sharedMesh = meshes[shape];
        t.gameObject.AddComponent<MeshRenderer>().sharedMaterial = mat;
        return t;
    }

    sealed class Citizen
    {
        public Transform body, head, mouth;
        public readonly Transform[] arm=new Transform[2], leg=new Transform[2], knee=new Transform[2];
    }


    Citizen CreateMayor()
    {
        const string skin = "CC8658", coat = "193862", hair = "C4C5BE";
        var p = new Citizen { body = Group(root, "Mayor", 0, 0, 0) };
        var b=p.body;
        Part(b,coat,0,1.05f,0,.53f,.64f,.34f);
        Part(b,skin,0,1.4f,0,.2f,.21f,.21f);
        var head=p.head=Group(b,"Head",0,1.65f,0);
        Part(head,skin,0,0,0,.62f,.67f,.58f,PrimitiveType.Sphere);
        Part(head,hair,0,.17f,-.055f,.66f,.41f,.62f,PrimitiveType.Sphere);
        Part(head,skin,0,-.053f,.28f,.081f,.088f,.07f,PrimitiveType.Sphere);
        p.mouth=Part(head,"823F37",0,-.141f,.263f,.12f,.023f,.024f,PrimitiveType.Sphere);
        for(int j=0;j<2;j++)
        {
            int side=j*2-1;
            Part(head,skin,.302f*side,-.035f,0,.097f,.16f,.1f,PrimitiveType.Sphere);
            Part(head,Ink,.117f*side,.01f,.27f,.048f,.078f,.03f,PrimitiveType.Sphere);
            Part(head,hair,.12f*side,.077f,.257f,.094f,.022f,.027f);
            Part(head,hair,.254f*side,.086f,-.058f,.132f,.28f,.32f,PrimitiveType.Sphere);
            var arm=p.arm[j]=Group(b,"Shoulder",.33f*side,1.29f,0);
            Part(arm,coat,0,-.22f,0,.16f,.53f,.2f);
            Part(arm,skin,0,-.55f,0,.16f,.2f,.18f,PrimitiveType.Sphere);
            var leg=p.leg[j]=Group(b,"Hip",side*.14f,.78f,0);
            Part(leg,Ink,0,-.17f,0,.21f,.36f,.24f);
            var knee=p.knee[j]=Group(leg,"Knee",0,-.34f,0);
            Part(knee,Ink,0,-.16f,0,.18f,.34f,.21f);
            Part(knee,Ink,0,-.36f,.055f,.21f,.14f,.34f);
        }
        Part(b,Ivory,0,1.29f,.176f,.17f,.16f,.02f);
        Part(b,"A63242",0,1.21f,.199f,.069f,.29f,.032f);
        Part(b,Gold,0,1.045f,.224f,.115f,.77f,.03f).localEulerAngles=Vector3.forward*34;
        Part(b,Gold,.14f,1.24f,.26f,.155f,.155f,.04f,PrimitiveType.Sphere);
        Part(b,"157764",.14f,1.24f,.28f,.09f,.09f,.04f,PrimitiveType.Sphere);
        return p;
    }
}
