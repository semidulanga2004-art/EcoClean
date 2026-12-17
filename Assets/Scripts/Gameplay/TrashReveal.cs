using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static EcoUI;

// Lives on the level's existing puzzle canvas, below all modal panels.
public sealed class TrashReveal : MonoBehaviour
{
    private const float Duration = 35f;
    private WasteItem target;
    private Collider shape;
    private TMP_Text balance, notice;
    private Button reveal;
    private int lastBalance = -1;
    private float remaining, noticeTime, nextClick;
    private Sprite star, haze;
    private RectTransform glow, pointer;
    private readonly RectTransform[] motes = new RectTransform[24];
    private Camera view;

    internal void Build()
    {
        star = MakeSprite(true);
        haze = MakeSprite(false);
        var dock = Node(transform,"Star finder",193,70,320,76);
        dock.anchorMin = dock.anchorMax = Vector2.zero;
        reveal = Action(dock,"Reveal Hidden Trash","REVEAL HIDDEN TRASH",0,0,320,76,Pine,Paper);
        Style(reveal.GetComponentInChildren<TMP_Text>(),20,Paper);
        reveal.onClick.AddListener(Reveal);
        var wallet = Box(dock,"Star balance",-48,76,224,60,Dark,26);
        Picture(wallet,star,43,Gold).anchoredPosition = new Vector2(-79,0);
        balance = Label(wallet,"",-26,0,68,48,29,Paper);
        Label(wallet,"1 per use",55,0,94,44,18,Gold);
        var chip = Box(dock,"Reveal notice",4,159,328,86,Dark,22);
        notice = Label(chip,"",0,0,305,78,21,Paper);
        chip.gameObject.SetActive(false);
        SyncBalance();
        pointer = Box(transform,"Star locator",0,0,50,50,Dark,25);
        Picture(pointer,star,39,Gold);
        pointer.gameObject.SetActive(false);
    }

    private void SyncBalance()
    {
        int current = EcoProgressSave.PuzzleStars;
        if (lastBalance == current) return;
        balance.text = current.ToString();
        lastBalance = current;
    }

    private void Tell(string message)
    {
        notice.text = message;
        notice.transform.parent.gameObject.SetActive(true);
        noticeTime = 4;
    }

    private bool Eligible(WasteItem item)
    {
        return item && item.isActiveAndEnabled && item.gameObject.scene == gameObject.scene &&
               SortingManager.Instance && SortingManager.Instance.CanCollect(item);
    }

    private void Reveal()
    {
        var manager = SortingManager.Instance;
        if (remaining > 0 || Time.unscaledTime < nextClick || !manager || manager.InteractionBlocked) return;
        if (EcoProgressSave.PuzzleStars < 1)
        {
            Tell("Earn a star in Get Rewards to reveal trash.");
            return;
        }

        view = Camera.main;
        if (!view) { Tell("No view available. Try again shortly."); return; }
        WasteItem choice = null;
        float best = float.PositiveInfinity;
        foreach (var item in FindObjectsByType<WasteItem>(FindObjectsSortMode.None))
        {
            // Clue collectibles have their own E interaction and are never for sale here.
            if (!Eligible(item) || item.GetComponentInParent<HiddenWasteCollectible>()) continue;
            var collider = item.GetComponent<Collider>();
            Vector3 center = collider && collider.enabled ? collider.bounds.center : item.transform.position;
            Vector3 point = view.WorldToViewportPoint(center);
            bool inFrame = point.z > 0 && point.x > .1f && point.x < .9f && point.y > .18f && point.y < .76f;
            bool blocked = Physics.Linecast(view.transform.position,center,out var hit,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) && !hit.transform.IsChildOf(item.transform);
            float rank = Vector3.Distance(view.transform.position,center) +
                (inFrame ? 0 : 1000) + (blocked ? 500 : 0) + (point.x < .27f && point.y < .4f ? 200 : 0);
            if (rank >= best) continue;
            best = rank;
            choice = item;
        }
        if (!choice) { Tell("No trash available to reveal in this area."); return; }
        if (!glow) BuildGlow();
        if (!Eligible(choice) || !EcoProgressSave.TrySpendRevealStar()) return;
        target = choice;
        shape = target.GetComponent<Collider>();
        remaining = Duration;
        nextClick = Time.unscaledTime + .75f;
        reveal.interactable = false;
        SyncBalance();
        Tell("Follow the gold sparkles. Press E near the item.");
        glow.gameObject.SetActive(true);
        AnimateGlow();
    }

    private void LateUpdate()
    {
        SyncBalance();
        if (noticeTime > 0 && (noticeTime -= Time.unscaledDeltaTime) <= 0)
            notice.transform.parent.gameObject.SetActive(false);
        if (remaining <= 0) return;
        if (Eligible(target) && view)
        {
            if (!SortingManager.Instance.InteractionBlocked) remaining -= Time.deltaTime;
            if (remaining > 0) { AnimateGlow(); return; }
        }
        target = null;
        shape = null;
        remaining = 0;
        glow.gameObject.SetActive(false);
        pointer.gameObject.SetActive(false);
        reveal.interactable = true;
        notice.transform.parent.gameObject.SetActive(false);
    }

    private void BuildGlow()
    {
        var obj = new GameObject("Golden mist",typeof(RectTransform),typeof(Canvas),typeof(CanvasGroup));
        obj.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        obj.GetComponent<CanvasGroup>().blocksRaycasts = false;
        glow = (RectTransform)obj.transform;
        glow.sizeDelta = new Vector2(180,180);
        for (int i=0;i<motes.Length;i++)
            motes[i] = Picture(glow,i<6 ? haze : star,i<6 ? 86 : 10,
                i<6 ? new Color(1,.67f,.04f,.48f) : i%2==0 ? Gold : new Color(1,.97f,.65f));
        obj.SetActive(false);
    }

    private void AnimateGlow()
    {
        Vector3 point = shape && shape.enabled ? shape.bounds.center : target.transform.position;
        float t = Duration - remaining;
        glow.SetPositionAndRotation(point,view.transform.rotation);
        float size = Mathf.Clamp(Vector3.Distance(view.transform.position,point)*.075f,1,2.5f);
        glow.localScale = Vector3.one * (.01f * size * Mathf.SmoothStep(.3f,1,t*3));
        for (int i=0;i<motes.Length;i++)
        {
            float phase = i*1.41f + t*.7f;
            float rise = Mathf.Repeat(i*.618f + t*(.42f+i*.006f),1);
            bool mist = i<6;
            motes[i].anchoredPosition = new Vector2(Mathf.Cos(phase)*(mist?33:46),
                mist ? 15+19*Mathf.Sin(phase) : rise*112-9);
            motes[i].localScale = Vector3.one * (mist ? 1+.2f*Mathf.Sin(phase*2) : 1.45f*Mathf.Sin(rise*Mathf.PI));
        }

        // Keep a bearing on distant or obscured items without intercepting clicks.
        var v = view.WorldToViewportPoint(point);
        var area = ((RectTransform)transform).rect;
        Vector2 offset = Vector2.Scale(new Vector2(v.x-.5f,v.y-.5f),area.size);
        if (v.z < 0) offset = -offset;
        offset.y += 113;
        if (offset.x < area.xMin+390 && offset.y < area.yMin+315)
            offset.y = area.yMin+315;
        pointer.anchoredPosition = new Vector2(Mathf.Clamp(offset.x,area.xMin+42,area.xMax-42),
            Mathf.Clamp(offset.y,area.yMin+206,area.yMax-150));
        if (!pointer.gameObject.activeSelf) pointer.gameObject.SetActive(true);
    }

    private static RectTransform Picture(Transform parent, Sprite sprite, float size, Color tint)
    {
        var rect = Node(parent,"Glint",0,0,size,size);
        var image = rect.gameObject.AddComponent<Image>();
        image.raycastTarget = false;
        image.sprite = sprite;
        image.color = tint;
        return rect;
    }

    // Two small alpha masks shared by the HUD and all the world-space billboards.
    private static Sprite MakeSprite(bool pointed)
    {
        const int n = 96;
        var tex = new Texture2D(n,n,TextureFormat.RGBA32,false) { wrapMode = TextureWrapMode.Clamp };
        for (int y=0;y<n;y++)
        for (int x=0;x<n;x++)
        {
            Vector2 p = new Vector2(x-47.5f,y-47.5f)/48f;
            float alpha = Mathf.Pow(Mathf.Max(0,1-p.magnitude),2);
            if (pointed)
            {
                float a = Mathf.Abs(Mathf.Repeat(Mathf.Atan2(p.x,p.y)+Mathf.PI/5,2*Mathf.PI/5)-Mathf.PI/5);
                alpha = Mathf.Clamp01((.97f-p.magnitude*(Mathf.Cos(a)+2.2f*Mathf.Sin(a)))*40);
            }
            tex.SetPixel(x,y,new Color(1,1,1,alpha));
        }
        tex.Apply(false,true);
        return Sprite.Create(tex,new Rect(0,0,n,n),Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
    }

    private void OnDestroy()
    {
        if (glow) Destroy(glow.gameObject);
        if (star) { Destroy(star.texture); Destroy(star); }
        if (haze) { Destroy(haze.texture); Destroy(haze); }
    }
}
