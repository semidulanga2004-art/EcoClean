using UnityEngine;
using UnityEngine.UI;
using TMPro;

// One timeline for live play and the standalone movie.
public sealed class MayorStory
{
    public const float Duration=29f;
    static readonly float[] Cuts={0,4,8.5f,12,15.5f,18.5f,24,Duration};
    static readonly string[] Lines={
        "Look at Eco Park! You brought it back to life.",
        "I'm the mayor. I'd like you to lead our city cleanup.",
        "Every day, hundreds of people walk this way.",
        "But plastic bottles are piling up by the road.",
        "And there's paper beside the pond.",
        "Take the litter to the sorting station. Match each item to its bin.",
        "Twenty-five pieces to go. Can we count on you?"
    };
    readonly Camera camera;
    readonly Vector3 origin, park;
    readonly RectTransform canvas;
    readonly TextMeshProUGUI caption;
    readonly CityLife life;
    int last=-1;

    public MayorStory(Camera cam,Vector3 gate,Vector3 plaza,CityLife city)
    {
        camera=cam;
        origin=gate;
        park=plaza;
        life=city;
        var go=new GameObject("Mayor captions",typeof(RectTransform),typeof(Canvas));
        canvas=(RectTransform)go.transform;
        canvas.SetParent(cam.transform,false);
        var ui=go.GetComponent<Canvas>();
        ui.renderMode=RenderMode.WorldSpace;
        ui.worldCamera=cam;
        ui.sortingOrder=70;
        var strip=new GameObject("Dialogue",typeof(RectTransform),typeof(Image));
        strip.transform.SetParent(canvas,false);
        strip.GetComponent<Image>().color=new Color(.014f,.09f,.105f,.92f);
        var rect=(RectTransform)strip.transform;
        rect.anchorMin=new Vector2(.055f,.084f);
        rect.anchorMax=new Vector2(.945f,.234f);
        rect.offsetMin=rect.offsetMax=Vector2.zero;
        var text=new GameObject("Mayor",typeof(RectTransform),typeof(TextMeshProUGUI));
        text.transform.SetParent(rect,false);
        caption=text.GetComponent<TextMeshProUGUI>();
        caption.font=TMP_Settings.defaultFontAsset;
        caption.alignment=TextAlignmentOptions.MidlineLeft;
        caption.fontSize=29;
        caption.enableAutoSizing=true;
        caption.fontSizeMin=15;
        caption.fontSizeMax=29;
        caption.rectTransform.anchorMin=Vector2.zero;
        caption.rectTransform.anchorMax=Vector2.one;
        caption.rectTransform.offsetMin=new Vector2(25,5);
        caption.rectTransform.offsetMax=new Vector2(-20,-5);
    }

    public void Frame(float t)
    {
        life.Animate(t,true);
        int shot=0;
        while(shot<Lines.Length-1 && t>=Cuts[shot+1]) shot++;
        float u=(t-Cuts[shot])/(Cuts[shot+1]-Cuts[shot]);
        if(shot!=last)
        {
            caption.text="<color=#93F1AC><size=72%><b>MAYOR    /    CITY CLEANUP</b></size></color>\n"+Lines[shot];
            last=shot;
        }
        switch(shot)
        {
            case 0:
                EcoCleanFlyover.Frame(camera,false,park,1+4.4f*u);
                break;
            case 1:
                Shot(new Vector3(38.35f+.6f*u,1.62f,15.1f+.83f*u),new Vector3(39,1.26f,18.8f),40);
                break;
            case 2:
                Shot(new Vector3(36+5*u,3.45f-.65f*u,27.1f),new Vector3(43+3*u,1.15f,36.5f),51);
                break;
            case 3:
                Shot(new Vector3(39.5f+1.35f*u,1.65f-.6f*u,20.9f),new Vector3(42,.57f,24),43);
                break;
            case 4:
                Shot(new Vector3(40.6f-.8f*u,1.55f,5.4f+.74f*u),new Vector3(39,.08f,8),42);
                break;
            case 5:
                Shot(new Vector3(54.5f+1.6f*u,1.56f,-8.2f+2.3f*u),new Vector3(63,.87f,-7),49);
                break;
            default:
                Shot(new Vector3(39.4f-.4f*u,1.55f,15.7f+.5f*u),new Vector3(39,1.34f,18.8f),39);
                break;
        }
        float z=Mathf.Max(.55f,camera.nearClipPlane+.1f);
        canvas.localPosition=Vector3.forward*z;
        canvas.sizeDelta=new Vector2(720*camera.aspect,720);
        canvas.localScale=Vector3.one*(2*z*Mathf.Tan(camera.fieldOfView*Mathf.Deg2Rad*.5f)/720);
        if(!Application.isPlaying) Canvas.ForceUpdateCanvases();
    }

    void Shot(Vector3 eye,Vector3 focus,float fov)
    {
        camera.fieldOfView=fov;
        camera.transform.SetPositionAndRotation(origin+eye,Quaternion.LookRotation(focus-eye));
    }

    public void Close()
    {
        if(!canvas) return;
        canvas.gameObject.SetActive(false);
        if(Application.isPlaying) Object.Destroy(canvas.gameObject);
        else Object.DestroyImmediate(canvas.gameObject);
    }
}
