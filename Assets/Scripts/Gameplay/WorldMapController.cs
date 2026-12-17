using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static EcoUI;

public sealed class WorldMapController : MonoBehaviour
{
    private TMP_Text statusText, coinsText, crew;
    private Button recruitButton;
    private Material islandShade;
    [SerializeField] private GameObject timmy;
    [SerializeField] private RuntimeAnimatorController idle;

    private void Awake()
    {
        GameRunProgress.RestorePersistentProgress();
        foreach (Canvas old in FindObjectsByType<Canvas>(FindObjectsSortMode.None)) old.enabled = false;
        if (!FindFirstObjectByType<EventSystem>())
            new GameObject("World Map EventSystem", typeof(EventSystem), typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));

        var root = new GameObject("World Map UI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20;
        Scale(canvas);
        Transform map = canvas.transform;
        var island = Background(map,"Island");
        islandShade = new Material(Resources.Load<Shader>("EcoArt/IslandShade"));
        island.material = islandShade;
        bool beach = EcoProgressSave.BeachUnlocked;
        bool city = EcoProgressSave.CityUnlocked;
        islandShade.SetFloat("_BeachLocked",beach ? 0 : 1);
        islandShade.SetFloat("_CityLocked",city ? 0 : 1);

        gameObject.AddComponent<EcoWelcome>().BuildIslandGuide(map, timmy, idle);
        var menu = Action(map,"Main Menu","Main Menu",124,-66,196,68,Dark,Color.white);
        Pin(menu.transform,0,1);
        menu.onClick.AddListener(() => SceneManager.LoadScene("MainMenu"));
        var title = Box(map,"Island banner",0,-65,412,85,Dark,38);
        Pin(title,.5f,1);
        Label(title,"ECO ISLAND",0,0,370,64,43,Paper).characterSpacing = 6;
        var purse = Box(map,"Eco Coins",-156,-66,264,68,Dark,34);
        Pin(purse,1,1);
        Box(purse,"Coin",-96,0,44,44,Gold);
        Label(purse,"E",-96,0,40,40,27,Ink);
        coinsText = Label(purse,"",22,0,190,52,25,Paper);

        Mission(map,1,"Park",.221f,.68f,true,EcoProgressSave.ParkComplete,"",new Color32(11,127,78,255))
            .onClick.AddListener(EnterPark);
        Mission(map,2,"Beach",.49f,.277f,beach,EcoProgressSave.BeachRestored,"Complete Park to unlock",new Color32(0,115,153,255))
            .onClick.AddListener(EnterBeach);
        Mission(map,3,"City",.789f,.535f,city,EcoProgressSave.CityComplete,"Complete Beach to unlock",new Color32(66,75,166,255))
            .onClick.AddListener(EnterCity);

        var dock = Box(map,"Crew dock",0,71,1160,100,Dark,38);
        Pin(dock,.5f,0);
        statusText = Label(dock,"",-295,0,512,76,26,Paper,true,TextAlignmentOptions.Left);
        crew = Label(dock,"",103,0,246,68,24,Mint);
        recruitButton = Action(dock,"Recruit Cleaner","Recruit  ·  50 coins",392,1,340,68,Gold,Ink);
        recruitButton.onClick.AddListener(RecruitCleaner);
        RefreshInterface();
    }

    private static void Pin(Transform t,float x,float y)
    {
        var r = (RectTransform)t;
        r.anchorMin = r.anchorMax = new Vector2(x,y);
    }

    private static Button Mission(Transform map,int level,string place,float x,float y,bool open,bool cleared,
        string requirement,Color accent)
    {
        var r = Node(map,place+" Mission",0,0,332,112);
        Pin(r,x,y);
        var button = r.gameObject.AddComponent<Button>();
        Color face = open ? Paper : new Color32(29,55,72,250);
        Pressable(button,face,35);
        button.interactable = open;
        var tip = Box(r,"Pin",0,-53,32,32,face,5);
        tip.localRotation = Quaternion.Euler(0,0,45);
        var badge = Box(r,"Level",-112,0,78,78,open ? accent : new Color32(65,89,103,255),39);
        Label(badge,"LEVEL",0,17,68,23,15,Color.white).characterSpacing = 3;
        Label(badge,level.ToString(),0,-10,68,48,40,Color.white);
        Label(r,place,42,17,196,50,40,open ? Ink : Paper,true,TextAlignmentOptions.Left);
        Label(r,open ? (cleared ? "Play again" : "Start cleanup") : requirement,45,-22,204,38,
            open ? 23 : 17, open ? accent : Mint,true,TextAlignmentOptions.Left);
        if (open)
        {
            for (int i = -1; i <= 1; i+=2)
                Box(r,"Play chevron",123,17+i*6,21,7,accent,3).localRotation = Quaternion.Euler(0,0,-i*43);
        }
        else
        {
            Box(r,"Shackle",121,25,22,24,Gold,11);
            Box(r,"Inset",121,24,12,16,face,6);
            Box(r,"Lock",121,11,30,23,Gold,5);
            Box(r,"Keyhole",121,11,6,10,Ink,3);
        }
        return button;
    }

    private void RefreshInterface()
    {
        statusText.text = EcoProgressSave.CityComplete ? "All three destinations restored!" :
            EcoProgressSave.CityUnlocked ? "Beach restored! Explore the City." :
            EcoProgressSave.BeachUnlocked ? "Park restored! Head to the Beach." : "Start your cleanup in the Park.";
        coinsText.text = EcoProgressSave.EcoCoins + " Eco Coins";
        crew.text = "Cleaners: " + EcoProgressSave.RecruitedWorkers;
        recruitButton.interactable = EcoProgressSave.EcoCoins >= 50;
        recruitButton.image.color = recruitButton.interactable ? Gold : new Color32(186,202,198,255);
    }

    private void OnDestroy()
    {
        if (islandShade) Destroy(islandShade);
    }

    private void EnterPark()
    {
        GameRunProgress.RestorePersistentProgress();
        SceneManager.LoadScene("Gameplay_Level1_Repaired");
    }

    private void EnterBeach()
    {
        if (!EcoProgressSave.BeachUnlocked)
        {
            if (statusText != null) statusText.text = "Clean both Park areas to unlock the Beach.";
            return;
        }
        GameRunProgress.RestorePersistentProgress();
        BeachLevelBootstrap.LoadFromMap();
    }

    private void EnterCity()
    {
        if (!EcoProgressSave.CityUnlocked)
        {
            if (statusText != null) statusText.text = "Complete the Beach to unlock City.";
            return;
        }
        GameRunProgress.RestorePersistentProgress();
        SceneManager.LoadScene("City");
    }

    private void RecruitCleaner()
    {
        if (!EcoProgressSave.TryRecruitWorker(50)) return;
        RefreshInterface();
        if (statusText != null) statusText.text = "A new cleaner is ready to help on the Beach.";
    }

}
