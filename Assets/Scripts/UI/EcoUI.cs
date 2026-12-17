using TMPro;
using UnityEngine;
using UnityEngine.UI;

internal static class EcoUI
{
    public static readonly Color Ink = new Color32(11, 55, 64, 255);
    public static readonly Color Pine = new Color32(6, 103, 82, 255);
    public static readonly Color Mint = new Color32(214, 244, 222, 255);
    public static readonly Color Paper = new Color32(255, 253, 236, 250);
    public static readonly Color Gold = new Color32(255, 202, 63, 255);
    public static readonly Color Dark = new Color32(5, 47, 59, 245);
    public static readonly Color Shadow = new Color32(5, 39, 49, 115);

    // A single sliced mask keeps the corners round even on long, narrow controls.
    private static Sprite round;
    private static Sprite Round
    {
        get
        {
            if (round) return round;
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[4096];
            for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                float coverage = Mathf.Clamp01(32 - new Vector2(x-31.5f,y-31.5f).magnitude);
                pixels[y * 64 + x] = new Color(1,1,1,coverage);
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            round = Sprite.Create(tex, new Rect(0,0,64,64), Vector2.one * .5f, 100, 0,
                SpriteMeshType.FullRect, new Vector4(31,31,31,31));
            return round;
        }
    }

    public static void Scale(Canvas canvas)
    {
        var scaler = canvas.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600,900);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
    }

    public static RectTransform Place(Transform item, float x, float y, float width, float height)
    {
        var r = (RectTransform)item;
        r.localScale = Vector3.one;
        r.localRotation = Quaternion.identity;
        r.anchorMin = r.anchorMax = r.pivot = Vector2.one * .5f;
        r.sizeDelta = new Vector2(width,height);
        r.anchoredPosition3D = new Vector3(x,y,0);
        return r;
    }

    public static void Fill(RectTransform r)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.pivot = Vector2.one * .5f;
        r.sizeDelta = Vector2.zero;
        r.anchoredPosition3D = Vector3.zero;
        r.localScale = Vector3.one;
    }

    public static RectTransform Node(Transform parent, string name, float x, float y, float w, float h)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return Place(rect,x,y,w,h);
    }

    public static RawImage Background(Transform parent, string resource)
    {
        var r = Node(parent,resource,0,0,0,0);
        Fill(r);
        r.SetAsFirstSibling();
        var image = r.gameObject.AddComponent<RawImage>();
        image.texture = Resources.Load<Texture2D>("EcoArt/" + resource);
        image.raycastTarget = false;
        if (resource != "Island")
        {
            var fitter = r.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = (float)image.texture.width / image.texture.height;
        }
        return image;
    }

    public static Image Surface(Transform t, Color color, float radius = 24)
    {
        var image = t.GetComponent<Image>() ?? t.gameObject.AddComponent<Image>();
        image.sprite = Round;
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = 31 / radius;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    public static RectTransform Box(Transform p, string name, float x, float y, float w, float h, Color color, float radius = 24)
    {
        var r = Node(p,name,x,y,w,h);
        Surface(r,color,radius);
        return r;
    }

    public static TMP_Text Style(TMP_Text text, float size, Color color, bool bold = true,
        TextAlignmentOptions align = TextAlignmentOptions.Center)
    {
        text.color = color;
        text.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
        text.enableAutoSizing = true;
        text.fontSize = text.fontSizeMax = size;
        text.fontSizeMin = size * .75f;
        text.alignment = align;
        text.margin = Vector4.zero;
        text.raycastTarget = false;
        text.characterSpacing = 0;
        text.lineSpacing = 0;
        text.textWrappingMode = TextWrappingModes.Normal;
        return text;
    }

    public static TMP_Text Label(Transform p, string value, float x, float y, float w, float h, float size,
        Color color, bool bold = true, TextAlignmentOptions align = TextAlignmentOptions.Center)
    {
        var label = Node(p,"Label",x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();
        label.text = value;
        return Style(label,size,color,bold,align);
    }

    public static void Pressable(Button b, Color color, float radius = 28)
    {
        var image = Surface(b.transform,color,radius);
        image.raycastTarget = true;
        b.targetGraphic = image;
        b.transition = Selectable.Transition.ColorTint;
        var colors = ColorBlock.defaultColorBlock;
        colors.pressedColor = new Color(.82f,.89f,.87f);
        colors.disabledColor = Color.white;
        b.colors = colors;
        b.gameObject.AddComponent<EcoButtonMotion>();
        var shadow = b.GetComponent<UnityEngine.UI.Shadow>() ?? b.gameObject.AddComponent<UnityEngine.UI.Shadow>();
        shadow.effectDistance = new Vector2(0,-5);
        shadow.effectColor = Shadow;
    }

    public static Button Action(Transform p, string name, string caption, float x,float y,float w,float h, Color bg, Color ink)
    {
        var r = Node(p,name,x,y,w,h);
        var button = r.gameObject.AddComponent<Button>();
        Pressable(button,bg);
        Label(r,caption,0,0,w-28,h-10,26,ink);
        return button;
    }

    public static void Restyle(Button b, float x,float y,float w,float h, Color bg, Color ink)
    {
        Place(b.transform,x,y,w,h);
        Pressable(b,bg);
        var label = b.GetComponentInChildren<TMP_Text>();
        Place(label.transform,0,0,w-32,h-8);
        Style(label,30,ink);
    }
}
