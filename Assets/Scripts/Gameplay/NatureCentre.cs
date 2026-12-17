using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static EcoUI;
using Save = EcoProgressSave;

public sealed class NatureCentre : MonoBehaviour
{
    private PuzzleCentreController puzzles;
    private PlayerMovement player;
    private GameObject overlay, previewRoot;
    private RectTransform page;
    private Button access;
    private TMP_Text progress, hint;
    private JigsawPiece dragging;
    private int current, count;
    private bool playing, confirming;
    private ThirdPersonCameraFollow orbit;
    private readonly Vector2 board = new Vector2(-238,0);
    private readonly Texture[] landscapes = new Texture[4];
    private readonly GameObject[] cityTeam = new GameObject[3];
    private Vector3 meeting;
    private Quaternion facing;
    public bool IsOpen => overlay && overlay.activeSelf;

    public void Initialize(Canvas hud, PuzzleCentreController centre)
    {
        puzzles=centre;
        access=Action(hud.transform,"Nature Puzzles","NATURE PUZZLES",-36,122,292,72,Pine,Paper);
        var r=(RectTransform)access.transform;
        r.anchorMin=r.anchorMax=r.pivot=Vector2.right;
        var text=access.GetComponentInChildren<TMP_Text>();
        Place(text.transform,26,0,214,60);
        Style(text,21,Paper);
        var icon=Box(r,"Puzzle",-113,0,30,30,Gold,4);
        Box(icon,"Tab",0,16,13,13,Gold,7);
        Box(icon,"Tab",16,0,13,13,Gold,7);
        Box(icon,"Notch",0,-15,13,13,Pine,7);
        access.onClick.AddListener(Open);

        overlay=new GameObject("Nature Puzzle Centre",typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
        var canvas=overlay.GetComponent<Canvas>();
        canvas.renderMode=RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder=65;
        Scale(canvas);
        var shade=overlay.AddComponent<Image>();
        shade.color=new Color32(4,30,39,192);
        overlay.SetActive(false);
    }

    private IEnumerator Start()
    {
        yield return null;
        player=FindFirstObjectByType<PlayerMovement>();
        if (!player) yield break;
        if (gameObject.scene.name=="City")
        {
            meeting=player.transform.position;
            facing=Quaternion.LookRotation(Vector3.ProjectOnPlane(player.transform.forward,Vector3.up));
            SpawnCityTeam();
            yield break;
        }
        var zones=FindFirstObjectByType<BeachZoneManager>();
        if (zones && zones.GetNextZoneToRestore()==0 && !Save.NatureIntroSeen)
        {
            Lock();
            Dialogue();
        }
    }

    private void SpawnCityTeam()
    {
        if (gameObject.scene.name!="City") return;
        for (int i=0;i<3;i++)
        {
            if (!Save.HasSpecialist(i) || cityTeam[i]) continue;
            // Stagger the group on the pavement, away from the lamp and sorting bins.
            var offset=i==0 ? new Vector3(-1.95f,0,3.55f) :
                i==1 ? new Vector3(1.78f,0,3.55f) : new Vector3(-1.34f,0,.22f);
            var spot=meeting+facing*offset;
            var look=Vector3.ProjectOnPlane(player.transform.position-spot,Vector3.up);
            cityTeam[i]=NatureCollection.Data.Spawn(i,spot,look.sqrMagnitude>.01f ? Quaternion.LookRotation(look) : facing);
        }
    }

    private void Lock()
    {
        player.SetMovementLocked(true);
        orbit=FindFirstObjectByType<ThirdPersonCameraFollow>();
        if (orbit && orbit.enabled) orbit.enabled=false;
        else orbit=null;
        overlay.SetActive(true);
    }

    private void Open()
    {
        if (!player || player.MovementLocked || puzzles.IsModalOpen || Time.timeScale<=0) return;
        Lock();
        Gallery();
    }

    private void Close()
    {
        ClearPage();
        overlay.SetActive(false);
        if (orbit) orbit.enabled=true;
        player.SetMovementLocked(false);
    }

    private void ClearPage()
    {
        if (page) { page.gameObject.SetActive(false); Destroy(page.gameObject); }
        if (previewRoot) { previewRoot.SetActive(false); Destroy(previewRoot); previewRoot=null; }
        playing=confirming=false;
        dragging=null;
        count=0;
    }

    private void Page(string name,float width=1510,float height=840)
    {
        ClearPage();
        page=Box(overlay.transform,name,0,0,width,height,Paper,42);
        page.GetComponent<Image>().raycastTarget=true;
        StartCoroutine(Enter(page));
    }

    private IEnumerator Enter(RectTransform panel)
    {
        for (float t=0;t<.16f;t+=Time.unscaledDeltaTime)
        {
            if (!panel || panel!=page) yield break;
            panel.localScale=Vector3.one*Mathf.SmoothStep(.95f,1,t/.16f);
            yield return null;
        }
        if (panel) panel.localScale=Vector3.one;
    }

    private void Portrait(Transform parent,int i,float x,float y,float h)
    {
        if (!previewRoot) previewRoot=new GameObject("Roster previews");
        var host=new GameObject("Preview");
        host.transform.SetParent(previewRoot.transform);
        host.AddComponent<EcoWelcome>().Preview(parent,i,x,y,h);
    }

    private void Dialogue()
    {
        Page("Timmy introduction",1440,550);
        Box(page,"Portrait backdrop",-425,0,524,482,Mint,40);
        Portrait(page,-1,-547,18,408);
        Portrait(page,0,-302,13,366);
        Label(page,"Timmy",-547,-200,210,44,25,Pine);
        Label(page,"Helper 1",-302,-200,210,44,25,Pine);
        Label(page,"Timmy",266,178,740,70,52,Pine,true,TextAlignmentOptions.Left);
        bool second=false;
        string Speech() => second
            ? "I heard that completing nature puzzles can help me find people who can join our cleanup team. Let's solve some puzzles and build our cleanup team!"
            : "Oh no! There is so much rubbish here! There is plastic, paper and organic waste everywhere. Cleaning this entire beach alone will be difficult. I think I need some helpers!";
        var dialogue=Label(page,Speech(),266,21,740,225,32,Ink,false,TextAlignmentOptions.Left);
        Action(page,"Skip story","Skip",25,-175,203,74,Mint,Ink).onClick.AddListener(FinishIntro);
        Action(page,"Next story","Continue",461,-175,350,80,Gold,Ink).onClick.AddListener(() =>
        {
            if (second) { FinishIntro(); return; }
            second=true;
            dialogue.text=Speech();
        });
    }

    private void FinishIntro()
    {
        Save.FinishNatureIntro();
        Close();
        StartCoroutine(Highlight());
    }

    private IEnumerator Highlight()
    {
        for (float t=0;t<4;t+=Time.unscaledDeltaTime)
        {
            access.image.color=Color.Lerp(Pine,new Color32(16,172,97,255),Mathf.PingPong(t*2,1));
            yield return null;
        }
        access.image.color=Pine;
    }

    private Texture Art(int i)
    {
        if (!landscapes[i]) landscapes[i]=Resources.Load<Texture>("Nature/"+NatureCollection.Ids[i]);
        return landscapes[i];
    }

    private RawImage Picture(Transform parent,int i,float x,float y,float w)
    {
        var image=Node(parent,"Landscape",x,y,w,w/2).gameObject.AddComponent<RawImage>();
        image.texture=Art(i);
        image.raycastTarget=false;
        return image;
    }

    private void Header(string title,string subtitle)
    {
        Label(page,title,-167,342,1060,74,55,Pine,true,TextAlignmentOptions.Left);
        Label(page,subtitle,0,265,1390,65,26,Ink,false,TextAlignmentOptions.Left);
        var badge=Box(page,"RP",539,340,310,75,Dark,38);
        Label(badge,Save.RecruitmentPoints+" RP",0,0,280,68,37,Gold);
    }

    private void Gallery()
    {
        Page("Gallery");
        int done=0;
        for (int i=0;i<4;i++) if (Save.HasLandscape(i)) done++;
        Header("Nature Puzzle Centre","Solve puzzles  •  Earn Recruitment Points  •  Recruit Helpers");
        for (int i=0;i<4;i++)
        {
            int id=i;
            bool complete=Save.HasLandscape(i);
            var card=Box(page,NatureCollection.Ids[i],(i-1.5f)*350,18,333,396,Mint,26);
            Picture(card,i,0,105,315);
            Label(card,NatureCollection.Titles[i],0,-14,318,49,31,Ink);
            Label(card,complete?"Completed   •   0 RP":"32 pieces   •   +10 RP",0,-67,305,43,23,Pine);
            Action(card,"Play "+NatureCollection.Ids[i],complete?"Replay":"Start",0,-136,255,68,
                complete?Pine:Gold,complete?Paper:Ink).onClick.AddListener(()=>StartBoard(id));
        }
        Label(page,done+" / 4 landscapes complete",0,-237,850,52,28,Pine);
        var track=Box(page,"Progress",0,-276,600,13,Mint,6);
        if (done>0) Box(track,"Completed",75*done-300,0,150*done,13,Pine,6);
        Action(page,"Close nature","Return to game",-500,-332,358,78,Dark,Paper).onClick.AddListener(Close);
        Action(page,"Roster","Recruit helpers",500,-332,358,78,Gold,Ink).onClick.AddListener(Roster);
    }

    private void Roster()
    {
        Page("Cleanup team");
        Header("Your cleanup team","Recruit helpers to clean different parts of the beach while Timmy focuses on the remaining rubbish.");
        for (int i=0;i<3;i++)
        {
            int id=i, price=NatureCollection.Data.team[i].cost;
            bool hired=Save.HasSpecialist(i);
            var card=Box(page,"Helper card "+i,(i-1)*461,-12,436,490,Mint,35);
            bool locked=!hired && !Save.SpecialistAreaUnlocked(i);
            bool affordable=Save.RecruitmentPoints>=price;
            Portrait(card,i,0,locked?143:116,locked?196:244);
            if (locked)
            {
                card.GetComponentInChildren<RawImage>().color=new Color(.54f,.58f,.56f);
                Box(card,"Shade",0,0,436,490,new Color32(15,42,37,58),35);
                var badge=Box(card,"Area lock",0,18,298,48,Dark,24);
                Box(badge,"Shackle",-113,6,18,20,Gold,9);
                Box(badge,"Opening",-113,5,10,13,Dark,5);
                Box(badge,"Padlock",-113,-6,26,17,Gold,4);
                Box(badge,"Keyhole",-113,-6,5,8,Dark,2);
                Label(badge,"AREA "+(i+1)+" LOCKED",15,0,221,41,24,Paper);
            }
            Label(card,"Helper "+(i+1),0,-32,408,51,34,Ink);
            Label(card,locked?"Unlock Area "+(i+1)+" to recruit":"Area "+(i+1)+"   •   "+BeachLevelBootstrap.ZoneNames[i],0,-80,403,38,21,Pine);
            Label(card,NatureCollection.Jobs[i]+" only   •   "+price+" RP",0,-123,401,41,25,Ink);
            string state=hired?"RECRUITED":locked?"AREA LOCKED":affordable?"RECRUIT":"NOT ENOUGH RP";
            var hire=Action(card,"Hire "+(i+1),state,0,-188,345,72,Gold,Ink);
            hire.interactable=!hired && !locked && affordable;
            if (!hire.interactable) hire.image.color=hired?Paper:new Color32(178,198,187,255);
            hire.onClick.AddListener(()=>{
                if (!Save.HireSpecialist(id)) return;
                SpawnCityTeam();
                Roster();
            });
        }
        int left=0;
        for (int i=0;i<NatureCollection.Ids.Length;i++) if (!Save.HasLandscape(i)) left++;
        string help=left==0 ? "All four rewards collected. Replays give no extra RP."
            : "Earn 10 RP per new landscape. This collection has "+(left*NatureCollection.Reward)+" RP left.";
        Label(page,help,0,-289,1390,50,24,Ink,false);
        Action(page,"Back to gallery","Back to puzzles",0,-358,342,72,Pine,Paper).onClick.AddListener(Gallery);
    }

    private void StartBoard(int id)
    {
        Page("Jigsaw");
        current=id;
        playing=true;
        Label(page,NatureCollection.Titles[id],-447,344,493,74,43,Pine,true,TextAlignmentOptions.Left);
        progress=Label(page,"0 / 32 pieces",128,342,270,58,29,Pine);
        Box(page,"Frame",board.x,0,1000,512,Dark,22);
        Picture(page,id,board.x,0,976).color=new Color(.89f,.93f,.91f,.31f);
        Box(page,"Tray",506,0,444,803,Pine,32);
        hint=Label(page,"Drag each piece onto the matching spot.",board.x,-289,990,52,25,Ink);
        Action(page,"Leave puzzle","Back",-541,-359,269,70,Dark,Paper).onClick.AddListener(()=>Confirm(false));
        Action(page,"Reset puzzle","Restart",61,-359,268,70,Mint,Ink).onClick.AddListener(()=>Confirm(true));

        var random=new System.Random();
        var ids=new List<int>();
        for (int i=0;i<32;i++) ids.Add(i);
        for (int i=0;i<32;i++)
        {
            int k=random.Next(ids.Count), tile=ids[k];
            ids.RemoveAt(k);
            var piece=Node(page,"Piece "+tile,0,0,178,178).gameObject.AddComponent<JigsawPiece>();
            piece.Setup(this,Art(id),tile,new Vector2(506+(i%4-1.5f)*106, (3.5f-i/4)*98),board);
        }
    }

    internal bool BeginPiece(JigsawPiece piece)
    {
        if (!playing || dragging || confirming || piece.transform.parent!=page) return false;
        dragging=piece;
        return true;
    }

    internal void EndPiece(JigsawPiece piece,bool match)
    {
        if (!playing || dragging!=piece) return;
        dragging=null;
        hint.text=match?"Perfect fit!":"Try another spot. Look at the edges and colours.";
        hint.color=match?Pine:new Color32(161,62,24,255);
        if (!match) return;
        progress.text=(++count)+" / 32 pieces";
        if (count==32)
        {
            playing=false;
            int earned=Save.FinishLandscape(current);
            Page("Landscape complete",1120,830);
            Label(page,NatureCollection.Titles[current]+" complete!",0,336,1050,84,48,Pine);
            Picture(page,current,0,61,888);
            var prize=Box(page,"Reward",0,-227,756,79,Dark,36);
            Label(prize,(earned>0?"+"+earned+" RP":"Replay complete")+"    •    Balance: "+Save.RecruitmentPoints+" RP",
                0,0,708,70,32,Gold);
            Action(page,"Continue nature","Continue",0,-337,336,82,Gold,Ink).onClick.AddListener(Gallery);
            StartCoroutine(Celebrate(prize));
        }
    }

    private IEnumerator Celebrate(RectTransform prize)
    {
        var rays=new RectTransform[16];
        for(int i=0;i<rays.Length;i++)
            rays[i]=Box(prize,"Spark",0,0,12,23,Gold,6);
        for(float t=0;t<1.1f;t+=Time.unscaledDeltaTime)
        {
            if(!prize) yield break;
            float f=t/1.1f;
            for(int i=0;i<rays.Length;i++)
            {
                float a=i*2.4f;
                rays[i].anchoredPosition=new Vector2((i%2==0?1:-1)*(349+f*150+Mathf.Cos(a)*30),
                    (170+120*Mathf.Sin(a))*f-190*f*f);
                rays[i].localRotation=Quaternion.Euler(0,0,i*67+360*f);
                rays[i].localScale=Vector3.one*(1-f);
            }
            yield return null;
        }
        foreach(var ray in rays) if(ray) Destroy(ray.gameObject);
    }

    private void Confirm(bool restart)
    {
        if (dragging || confirming || !playing) return;
        void Proceed() { if (restart) StartBoard(current); else Gallery(); }
        if (count==0) { Proceed(); return; }
        confirming=true;
        var dim=Box(page,"Confirm",0,0,1510,840,new Color32(3,40,45,204),40);
        dim.GetComponent<Image>().raycastTarget=true;
        var box=Box(dim,"Card",0,0,795,325,Paper,35);
        Label(box,restart?"Restart this puzzle?":"Leave this puzzle?",0,84,752,69,40,Pine);
        Label(box,"Your "+count+" placed pieces will be cleared.",0,9,730,59,27,Ink,false);
        Action(box,"Keep solving","Keep solving",-172,-86,305,72,Pine,Paper).onClick.AddListener(()=>{
            confirming=false;
            Destroy(dim.gameObject);
        });
        Action(box,"Confirm change",restart?"Restart":"Leave",172,-86,305,72,Gold,Ink).onClick.AddListener(Proceed);
    }

    private void OnDestroy()
    {
        if (previewRoot) Destroy(previewRoot);
        if (IsOpen)
        {
            if (orbit) orbit.enabled=true;
            if (player) player.SetMovementLocked(false);
        }
        if (overlay) Destroy(overlay);
    }
}
