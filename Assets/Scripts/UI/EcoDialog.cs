using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static EcoUI;

// A sibling shade can fade after the owner closes without keeping any controls active.
internal sealed class EcoDialog : MonoBehaviour
{
    private Image shade;
    private float elapsed;

    public static void Panel(GameObject panel, Color trim)
    {
        var card = (RectTransform)panel.transform;
        var shade = Node(card.parent,"Dialog shade",0,0,0,0).gameObject.AddComponent<Image>();
        Fill(shade.rectTransform);
        if (card.parent.GetComponent<EcoDialog>())
        {
            // Match the rounded restoration board behind its nested result.
            Surface(shade.transform,Color.white,40);
            shade.raycastTarget = true;
        }
        shade.transform.SetSiblingIndex(card.GetSiblingIndex());
        shade.color = new Color32(4,32,40,172);
        Surface(card,Paper,40).raycastTarget = true;
        Box(card,"Trim",0,card.sizeDelta.y/2-14,118,8,trim,4);
        var animation = panel.AddComponent<EcoDialog>();
        animation.shade = shade;
    }

    private void OnEnable()
    {
        if (!shade) return;
        shade.raycastTarget = true;
        shade.canvasRenderer.SetAlpha(0);
        shade.CrossFadeAlpha(1,.14f,true);
        elapsed = 0;
        transform.localScale = Vector3.one * .94f;
    }

    private void Update()
    {
        if (elapsed >= .15f) return;
        elapsed += Time.unscaledDeltaTime;
        transform.localScale = Vector3.one * Mathf.SmoothStep(.94f,1,elapsed/.15f);
    }

    private void OnDisable()
    {
        if (!shade) return;
        shade.raycastTarget = false;
        shade.CrossFadeAlpha(0,.12f,true);
    }

    public static void Control(Button button, TMP_Text label, float font)
    {
        // Tile transforms, tint and selection animations belong to the puzzle.
        if (button.name == "Waste Tile")
        {
            Surface(button.transform,button.image.color,15).raycastTarget = true;
            return;
        }
        bool gold = button.name == "Buy Hidden Waste Clue" || button.name == "Result Action" ||
                    button.name == "Waste Puzzle Continue" || button.name == "Continue Button";
        bool stage = button.name.StartsWith("Challenge ");
        Pressable(button,gold ? Gold : stage ? Mint : Pine,20);
        Style(label,font,gold || stage ? Ink : Paper);
        var colors = button.colors;
        colors.disabledColor = new Color(.75f,.78f,.81f,.79f);
        colors.highlightedColor = new Color(.88f,1,.86f);
        button.colors = colors;
        if (stage)
        {
            label.rectTransform.offsetMin = new Vector2(14,4);
            label.rectTransform.offsetMax = new Vector2(-14,-4);
        }
    }

    private static void Gift(Transform parent, float x)
    {
        var icon = Box(parent,"Gift",x,-4,36,28,Gold,5);
        Box(icon,"Lid",0,13,42,8,Gold,3);
        Box(icon,"Ribbon",0,1,6,31,Pine,2);
        for (int side=-1;side<=1;side+=2)
            Box(icon,"Bow",side*7,22,15,7,Gold,3).localRotation = Quaternion.Euler(0,0,side*34);
    }

    public static void Reward(Button button)
    {
        var label = button.GetComponentInChildren<TMP_Text>();
        label.rectTransform.offsetMin = new Vector2(58,0);
        label.rectTransform.offsetMax = new Vector2(-8,0);
        Gift(button.transform,-102);
    }

    public static void Balance(TMP_Text text)
    {
        var r = text.rectTransform;
        var badge = Box(r.parent,"Star wallet",0,r.anchoredPosition.y,362,49,Gold,24);
        badge.SetSiblingIndex(r.GetSiblingIndex());
    }

    public static void Emblem(Transform card,float y)
    {
        Gift(Box(card,"Rewards",0,y,78,78,Pine,39),0);
    }

    public static void Completion(RectTransform card,TMP_Text title,TMP_Text body,Button action,TMP_Text label)
    {
        Surface(card,Paper,42);
        card.Find("Card Accent").gameObject.SetActive(false);
        Emblem(card,233);
        Style(title,41,Pine);
        Style(body,28,Ink,false);
        Control(action,label,24);
    }
}
