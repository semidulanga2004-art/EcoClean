using TMPro;
using UnityEngine;

// One world-space sign, shared by the original park and the repaired park scene.
public sealed class SortingStationBoard : MonoBehaviour
{
    private readonly RectTransform[] plaques = new RectTransform[3];
    private readonly float[] offsets = new float[3];
    private Camera viewer;
    private bool reverse;

    public static void Install(SortingBin[] bins, TMP_FontAsset font, Camera camera)
    {
        if (!font || !camera) return;
        var station = System.Array.FindAll(bins, bin => bin.area == ParkArea.Area2);
        if (station.Length != 3) return;
        var parent = station[0].transform.parent;
        if (!parent) return;

        // Both the base prefab and the enhanced scene supplied their own labels.
        foreach (Transform child in parent.GetComponentsInChildren<Transform>(true))
        {
            string n = child.name;
            if (n == "Area 2 sorting station sign" || n.StartsWith("E2_Deco_Main collection sign"))
                child.gameObject.SetActive(false);
            foreach (var bin in station)
            {
                string category = bin.acceptsCategory.ToString();
                string prefix = "E2_Deco_" + category;
                if (n == "Area 2 " + category + " label" || n == prefix + " physical category board"
                    || n == prefix + " sign icon" || n == prefix + " sign lettering")
                    child.gameObject.SetActive(false);
            }
        }

        var go = new GameObject("Sorting station board", typeof(RectTransform), typeof(Canvas));
        go.transform.SetParent(parent,false);
        var board = go.AddComponent<SortingStationBoard>();
        board.viewer = camera;
        var rect = (RectTransform)go.transform;
        Vector3 center = Vector3.zero;
        foreach (var bin in station) center += bin.transform.localPosition / station.Length;
        rect.localPosition = center + new Vector3(.64f,2.29f,0);
        rect.localScale = Vector3.one * .01f;
        rect.sizeDelta = new Vector2(648,134);
        rect.localRotation = Quaternion.Euler(0,90,0);
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = camera;
        board.Plate("Sorting station", "SORTING STATION", font, 0, 31, ParkMenuGraphic.Design.Station);
        for (int i=0; i<station.Length; i++)
        {
            var type = station[i].acceptsCategory;
            var style = type == WasteCategory.Plastic ? ParkMenuGraphic.Design.Plastic :
                type == WasteCategory.Paper ? ParkMenuGraphic.Design.Paper : ParkMenuGraphic.Design.Organic;
            board.offsets[i] = (center.z-station[i].transform.localPosition.z)*100;
            board.plaques[i] = board.Plate(type.ToString(), type.ToString().ToUpperInvariant(),
                font, board.offsets[i], -34, style);
        }
    }

    private RectTransform Plate(string label, string caption, TMP_FontAsset font, float x, float y,
        ParkMenuGraphic.Design style)
    {
        bool header = style == ParkMenuGraphic.Design.Station;
        var plate = new GameObject(label, typeof(RectTransform), typeof(CanvasRenderer), typeof(ParkMenuGraphic));
        var rect = (RectTransform)plate.transform;
        rect.SetParent(transform,false);
        rect.anchoredPosition = new Vector2(x,y);
        rect.sizeDelta = header ? new Vector2(644,69) : new Vector2(201,54);
        var art = plate.GetComponent<ParkMenuGraphic>();
        art.SetDesign(style);
        art.raycastTarget = false;
        art.SetAllDirty();
        var text = new GameObject("Lettering", typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        text.transform.SetParent(rect,false);
        text.rectTransform.sizeDelta = rect.sizeDelta - new Vector2(header ? 148 : 18, 4);
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
        text.font = font;
        text.fontSize = header ? 49 : 36;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.color = style == ParkMenuGraphic.Design.Paper ? new Color32(64,42,10,255) : Color.white;
        text.text = caption;
        return rect;
    }

    private void LateUpdate()
    {
        if (!viewer) return;
        bool behind = Vector3.Dot(viewer.transform.position-transform.position,transform.parent.right)>0;
        if (reverse == behind) return;
        reverse = behind;
        transform.localRotation = Quaternion.Euler(0,reverse ? -90 : 90,0);
        for(int i=0;i<plaques.Length;i++)
            plaques[i].anchoredPosition = new Vector2(reverse ? -offsets[i] : offsets[i], -34);
    }
}
