using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class EnvironmentTimer : MonoBehaviour
{
    [SerializeField, Min(1)] private int minutes = 10;
    [SerializeField, Min(1)] private int penalty = 5;

    private SortingManager park;
    private double remaining;
    private SortingManager sorting;
    private int chargedMinutes;
    private bool overtime;
    private AudioSource warning;
    private int lastSecond = -1;
    private TMP_Text label;
    private Image fill;
    private RectTransform panel, canvasRect;
    private float lastWidth;

    private void Start()
    {
        park = GetComponent<SortingManager>();
        remaining = minutes * 60d;
        var hud = new GameObject("Environment clock", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        hud.transform.SetParent(transform, false);
        canvasRect = (RectTransform)hud.transform;
        var canvas = hud.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 6;
        var scaler = hud.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600,900);
        scaler.matchWidthOrHeight = .5f;
        // Match the Beach heading and worker status canvas. Its centre chip
        // ends 173 units below the top, leaving a clear row for the clock.
        if (gameObject.scene.name == "Beach")
        {
            scaler.referenceResolution = new Vector2(1920,1080);
            scaler.matchWidthOrHeight = 0;
        }

        panel = Bar(canvasRect,"Time remaining",new Color32(5,55,46,245)).rectTransform;
        panel.sizeDelta = new Vector2(park ? 352 : 412,82);
        panel.pivot = new Vector2(.5f,1);
        var track = Bar(panel,"Track",new Color32(57,103,86,255)).rectTransform;
        track.sizeDelta = new Vector2(panel.sizeDelta.x-36,9);
        track.anchoredPosition = new Vector2(0,-23);
        fill = Bar(track,"Time left",new Color32(255,212,86,255));
        fill.rectTransform.anchorMin = Vector2.zero;
        fill.rectTransform.anchorMax = Vector2.one;
        fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;

        label = new GameObject("Clock label",typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        label.rectTransform.SetParent(panel,false);
        label.rectTransform.sizeDelta = new Vector2(panel.sizeDelta.x-24,46);
        label.rectTransform.anchoredPosition = new Vector2(0,8);
        label.font = Resources.Load<TMP_FontAsset>("ParkLettering");
        label.alignment = TextAlignmentOptions.Center;
        label.color = new Color32(255,249,221,255);
        label.enableAutoSizing = true;
        label.fontSizeMin = 16;
        label.fontSizeMax = 29;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.raycastTarget = false;
        Refresh();
    }

    private static Image Bar(Transform parent,string name,Color32 color)
    {
        var image = new GameObject(name,typeof(RectTransform),typeof(Image)).GetComponent<Image>();
        image.rectTransform.SetParent(parent,false);
        image.raycastTarget = false;
        image.color = color;
        return image;
    }

    private void LateUpdate()
    {
        if (!sorting) sorting = SortingManager.Instance;
        bool paused = !sorting || sorting.ClockPaused;
        if (panel.gameObject.activeSelf == paused) panel.gameObject.SetActive(!paused);
        if (paused) return;
        float width = canvasRect.rect.width;
        if (width != lastWidth)
        {
            lastWidth = width;
            // Keep the Park layout unchanged.
            panel.anchorMin = panel.anchorMax = new Vector2(park || gameObject.scene.name == "Beach" ? .5f : 1,1);
            panel.anchoredPosition = park ? new Vector2(0,width < 1290 ? -139 : -22)
                : gameObject.scene.name == "Beach" ? new Vector2(0,-189) : new Vector2(-230,width < 1280 ? -130 : -22);
        }
        if (Time.deltaTime > 0) Advance(Time.deltaTime);
    }

    private void Advance(double elapsed)
    {
        remaining -= elapsed;
        if (remaining <= 0)
        {
            if (!overtime)
            {
                overtime = true;
                panel.GetComponent<Image>().color = new Color32(137, 22, 38, 252);
                fill.color = new Color32(255, 99, 86, 255);
                warning = gameObject.AddComponent<AudioSource>();
                warning.clip = Resources.Load<AudioClip>("ScoreLoss");
                warning.Play();
            }

            // Use full elapsed minutes so pauses and slow frames cannot double-charge.
            int completed = (int)(-remaining / 60d);
            if (completed > chargedMinutes)
            {
                int cost = (completed - chargedMinutes) * penalty;
                chargedMinutes = completed;
                sorting.ApplyTimePenalty(cost);
                warning.Play();
            }
        }
        Refresh();
    }

    private void Refresh()
    {
        int seconds = (int)System.Math.Ceiling(remaining);
        if (seconds == lastSecond) return;
        lastSecond = seconds;
        if (overtime)
        {
            int extra = -seconds;
            fill.rectTransform.anchorMax = new Vector2(1f - extra % 60 / 60f, 1);
            string status = extra < 3 ? "TIME'S UP" : $"OT +{extra/60:00}:{extra%60:00}";
            label.text = $"{status}   -{penalty} / MIN";
            return;
        }
        fill.rectTransform.anchorMax = new Vector2(seconds/(60f*minutes),1);
        if (seconds <= 60) fill.color = new Color32(255,130,93,255);
        string area = park ? "PARK" : "BEACH";
        string clock = string.Format("{0:00}:{1:00}",seconds/60,seconds%60);
        string tint = seconds <= 60 ? "#FF9678" : "#FFD456";
        label.text = $"{area}   <color={tint}>{clock}</color>";
    }
}
