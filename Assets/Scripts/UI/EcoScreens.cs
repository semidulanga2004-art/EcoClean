using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static EcoUI;

// Lay out the existing scene controls without recreating their serialized listeners.
internal static class EcoScreens
{
    private static TMP_Text Text(Transform p, string path, float x,float y,float w,float h,float size,Color ink,
        bool bold = true, TextAlignmentOptions align = TextAlignmentOptions.Center)
    {
        var t = p.Find(path);
        Place(t,x,y,w,h);
        return Style(t.GetComponent<TMP_Text>(),size,ink,bold,align);
    }

    private static void Steps(Transform card, float y)
    {
        string[] titles = { "Pick up", "Carry", "Sort" };
        string[] hints = { "E near waste", "Walk to a bin", "E at the bin" };
        for (int i=0;i<3;i++)
        {
            var tile = Box(card,titles[i],(i-1)*212,y,198,160,Mint,22);
            if (i == 2)
            {
                Box(tile,"Bin",0,27,53,50,Pine,9);
                Box(tile,"Lid",0,55,66,10,Ink,4);
                Box(tile,"Handle",0,63,26,6,Ink,3);
                for (int j=-1;j<=1;j++) Box(tile,"Rib",j*12,27,4,30,Mint,2);
            }
            else
            {
                var bottle = Node(tile,"Bottle",i==1 ? 12 : 0,35,74,74).gameObject.AddComponent<Image>();
                bottle.sprite = Resources.Load<Sprite>("PuzzleWasteIcons/PlasticBottle");
                bottle.preserveAspect = true;
                bottle.raycastTarget = false;
                if (i==1)
                    for(int j=0;j<3;j++) Box(tile,"Motion",-31,24+j*10,j==1 ? 31:20,4,Pine,2);
            }
            Label(tile,titles[i],0,-14,186,38,28,Ink);
            Label(tile,hints[i],0,-49,185,32,21,Pine);
        }
    }

    public static void Introduction(Canvas canvas)
    {
        Scale(canvas);
        Background(canvas.transform,"Park");
        var panel = canvas.transform.Find("BriefingPanel");
        Place(panel,-345,0,754,754);
        Surface(panel,Paper,42);
        var title = Text(panel,"TitleText",0,277,648,94,75,Pine);
        title.text = "Eco Clean";
        var body = Text(title.transform,"BriefingText",0,-144,628,170,29,Ink,false);
        // The typewriter reads the same serialized message at startup.
        body.lineSpacing = 4;
        Steps(panel,-57);
        var start = panel.Find("StartButton").GetComponent<Button>();
        Place(start.transform,0,-224,495,88);
        Pressable(start,Gold,38);
        foreach(var label in start.GetComponentsInChildren<TMP_Text>(true))
        {
            bool shortcut = label.text.Contains("Space");
            Place(label.transform,0,shortcut ? -89 : 0,580,shortcut ? 40 : 70);
            Style(label,shortcut ? 22 : 34,shortcut ? Pine : Ink);
        }
        canvas.transform.Find("FadePanel").SetAsLastSibling();
    }

    public static void Instructions(GameObject panel)
    {
        var page = (RectTransform)panel.transform;
        Fill(page);
        page.SetAsLastSibling();
        var backdrop = Background(page,"Park");
        backdrop.raycastTarget = true;
        var card = Box(page,"Field guide",0,0,790,780,Paper,44);
        foreach (string child in new[]{"InstructionTitle","InstructionsText","BackButton"})
            page.Find(child).SetParent(card,false);
        Text(card,"InstructionTitle",0,308,690,84,58,Pine);
        var copy = Text(card,"InstructionsText",0,125,666,262,29,Ink,false,TextAlignmentOptions.Left);
        copy.text = copy.text.Replace("\n\n","\n");
        copy.lineSpacing = 14;
        Steps(card,-124);
        var back = card.Find("BackButton").GetComponent<Button>();
        Place(back.transform,0,-292,358,82);
        Pressable(back,Gold);
        var caption = back.GetComponentInChildren<TMP_Text>(true);
        Place(caption.transform,0,0,320,64);
        Style(caption,28,Ink);
    }

    public static TMP_Text Victory(Canvas canvas)
    {
        Scale(canvas);
        Background(canvas.transform,"Celebration");
        var card = canvas.transform.Find("MainPanel");
        Place(card,0,0,820,796);
        Surface(card,Paper,45);
        Text(card,"HeadingText",0,318,756,96,66,Pine);
        Text(card,"MessageText",0,251,743,48,25,Ink,false);

        var results = card.Find("ResultsGroup");
        results.GetComponent<VerticalLayoutGroup>().enabled = false;
        Place(results,0,0,820,796);
        var summary = Box(results,"Combined results",0,155,716,114,Dark,26);
        summary.SetAsFirstSibling();
        Text(results,"ScoreText",-169,155,353,74,31,Gold);
        Text(results,"CleanedText",179,178,319,45,25,Paper);
        Text(results,"TotalText",179,134,319,45,23,Mint);
        Box(summary,"Divider",14,0,2,68,Mint,1);
        Row(card,51,"Park",EcoProgressSave.ParkScore,EcoProgressSave.ParkCleaned,EcoProgressSave.ParkTotal,Mint);
        Row(card,-15,"Beach",EcoProgressSave.BeachScore,EcoProgressSave.BeachCleaned,EcoProgressSave.BeachTotal,
            new Color32(210,239,252,255));
        Row(card,-81,"City",EcoProgressSave.CityScore,EcoProgressSave.CityCleaned,EcoProgressSave.CityTotal,
            new Color32(255,235,184,255));
        Text(results,"PercentageText",0,-150,705,48,26,Pine);
        var track = card.Find("ProgressBarBack");
        Place(track,0,-189,700,20);
        Surface(track,new Color32(184,218,203,255),10);
        var fill = track.Find("ProgressBarFill").GetComponent<Image>();
        Fill(fill.rectTransform);
        fill.sprite = null;
        fill.color = Pine;
        Text(card,"RatingText",-156,-235,396,56,26,Ink);
        Restyle(card.Find("MainMenuButton").GetComponent<Button>(),-181,-319,330,82,Dark,Paper);
        Restyle(card.Find("ReplayButton").GetComponent<Button>(),181,-319,330,82,Gold,Ink);
        return Label(card,"Overtime",208,-235,300,52,23,Pine);
    }

    private static void Row(Transform card,float y,string name,int score,int cleaned,int total,Color tint)
    {
        var row = Box(card,name+" results",0,y,716,57,tint,19);
        Label(row,name,-236,0,182,46,26,Ink,true,TextAlignmentOptions.Left);
        if(total > 0)
        {
            Label(row,score+" pts",0,0,214,46,25,Ink);
            Label(row,cleaned+" / "+total+" items",218,0,210,46,23,Ink,false,TextAlignmentOptions.Right);
        }
        else Label(row,"Not completed",202,0,245,46,23,Ink,false,TextAlignmentOptions.Right);
    }
}
