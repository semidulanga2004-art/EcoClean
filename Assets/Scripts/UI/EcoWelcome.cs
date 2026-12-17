using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static EcoUI;

// Presentation only. MainMenuController retains the serialized actions and audio.
public sealed class EcoWelcome : MonoBehaviour
{
    private RenderTexture portrait;
    private Camera portraitCamera;

    public void Build(Transform guide, GameObject model, RuntimeAnimatorController idle)
    {
        var canvas = guide.GetComponentInParent<Canvas>(true);
        Scale(canvas);
        var root = canvas.transform;
        root.Find("Background").gameObject.SetActive(false);
        Background(root, "Meadow");

        const float left = -340;
        var title = root.Find("GameTitle");
        Place(title, left, 207, 700, 180);
        var badge = Box(root,"Wordmark",left,207,676,184,Paper,82);
        badge.SetSiblingIndex(title.GetSiblingIndex());
        var logo = Style(title.GetComponent<TMP_Text>(), 125, Ink);
        logo.text = "<color=#078458>Eco</color>Clean";
        logo.characterSpacing = -3;
        var sprout = Node(title, "Sprout", -99, 52, 0, 0);
        Box(sprout,"Leaf",14,13,50,24,Pine,12).localRotation = Quaternion.Euler(0,0,32);
        Box(sprout,"Leaf",-18,9,36,20,Pine,10).localRotation = Quaternion.Euler(0,0,-36);

        var play = root.Find("PlayButton").GetComponent<Button>();
        Restyle(play, left, 11, 520, 122, Gold, Ink);
        Style(play.GetComponentInChildren<TMP_Text>(), 59, Ink);
        Restyle(root.Find("InstructionsButton").GetComponent<Button>(),left,-133,452,93,Pine,Paper);
        Restyle(root.Find("ExitButton").GetComponent<Button>(),left,-255,232,75,Paper,Ink);

        Place(guide.Find("Field guide"),left,0,790,780);
        var tip = Box(guide,"Timmy's tip",380,321,476,110,Paper,38);
        var tail = Box(tip,"Tail",-48,-51,28,28,Paper,4);
        tail.localRotation = Quaternion.Euler(0,0,45);
        var icon = Node(tip,"Bottle",-179,0,87,87).gameObject.AddComponent<Image>();
        icon.sprite = Resources.Load<Sprite>("PuzzleWasteIcons/PlasticBottle");
        icon.preserveAspect = true;
        icon.raycastTarget = false;
        Label(tip,"This bottle goes in\nthe plastic bin!",39,0,345,91,30,Pine);
        CreatePortrait(model, idle);
        ShowTimmy(root, 327, 0, 710);
        ShowTimmy(guide, 365, -84, 586);
        guide.SetAsLastSibling();
    }

    public void BuildIslandGuide(Transform map, GameObject model, RuntimeAnimatorController idle)
    {
        CreatePortrait(model, idle);
        var spot = Node(map,"Park guide",0,0,0,0);
        spot.anchorMin = spot.anchorMax = new Vector2(.302f,.487f);
        ShowTimmy(spot,0,0,185);
    }

    // A gallery portrait is owned by its page and isolated from playable actors.
    public void Preview(Transform card, int index, float x, float y, float height)
    {
        var actor = NatureCollection.Data.Spawn(index,new Vector3(index*12,1000,-180),Quaternion.Euler(0,195,0));
        actor.transform.SetParent(transform,true);
        FrameActor(actor);
        ShowTimmy(card,x,y,height);
    }

    private void ShowTimmy(Transform parent, float x, float y, float height)
    {
        var shadow = Box(parent,"Foot shadow",x,y-height*.44f,height*.42f,height*.075f,
            new Color32(60,43,18,85),32);
        shadow.GetComponent<Image>().type = Image.Type.Simple;
        var view = Node(parent,"Timmy",x,y,height*.75f,height).gameObject.AddComponent<RawImage>();
        view.texture = portrait;
        view.raycastTarget = false;
    }

    private void CreatePortrait(GameObject model, RuntimeAnimatorController idle)
    {
        // Render the original animated model once for both pages, without a second listener.
        var actor = Instantiate(model, new Vector3(0,0,-100), Quaternion.Euler(0,202,0), transform);
        actor.GetComponent<Animator>().runtimeAnimatorController = idle;
        FrameActor(actor);
    }

    // Introduction already owns an animated scene instance. Composite it over the park.
    public void BuildBriefing(Transform canvas, GameObject actor)
    {
        actor.transform.SetPositionAndRotation(new Vector3(0,0,-100), Quaternion.Euler(0,202,0));
        FrameActor(actor);
        ShowTimmy(canvas,305,-29,672);
    }

    private void FrameActor(GameObject actor)
    {
        var animator = actor.GetComponentInChildren<Animator>();
        animator.applyRootMotion = false;
        animator.updateMode = AnimatorUpdateMode.UnscaledTime;
        animator.Update(0);
        var bounds = new Bounds();
        bool first = true;
        var pose = new Mesh();
        foreach (var skin in actor.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            skin.BakeMesh(pose);
            foreach (var vertex in pose.vertices)
            {
                var point = skin.transform.TransformPoint(vertex);
                if (first) bounds.center = point;
                first = false;
                bounds.Encapsulate(point);
            }
        }
        Destroy(pose);
        portrait = new RenderTexture(480,640,24,RenderTextureFormat.ARGB32);
        portraitCamera = new GameObject("Timmy portrait").AddComponent<Camera>();
        portraitCamera.transform.SetParent(transform,false);
        portraitCamera.transform.position = bounds.center - Vector3.forward * 4;
        portraitCamera.orthographic = true;
        portraitCamera.orthographicSize = bounds.size.y * .56f;
        portraitCamera.farClipPlane = 8;
        portraitCamera.clearFlags = CameraClearFlags.SolidColor;
        portraitCamera.backgroundColor = Color.clear;
        portraitCamera.depth = Camera.main.depth - 1;
        portraitCamera.targetTexture = portrait;
    }

    private void OnDestroy()
    {
        if (portraitCamera) portraitCamera.targetTexture = null;
        if (portrait) Destroy(portrait);
    }
}
