using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static EcoUI;

[DefaultExecutionOrder(-100)]
public sealed class GameplayPause : MonoBehaviour
{
    private SortingManager manager;
    private PlayerMovement player;
    private Boat boat;
    private GameObject pauseButton, overlay, menu, controls;
    private AudioSource tap;
    private bool paused, leaving, previousAudioPause, previousCursor;
    private CursorLockMode previousLock;
    private float previousSpeed;

    private bool Available => player && !player.MovementLocked && Time.timeScale > 0 &&
        (!manager.ClockPaused || (boat && boat.Driving));

    internal void Initialize(SortingManager owner, PlayerMovement actor)
    {
        manager = owner;
        player = actor;
        boat = FindFirstObjectByType<Boat>();
        tap = gameObject.AddComponent<AudioSource>();
        tap.ignoreListenerPause = true;
        tap.clip = Resources.Load<AudioClip>("MenuTap");
        tap.volume = .7f;

        EventSystemGuard.Ensure();
        var root = new GameObject("Pause HUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        root.transform.SetParent(transform, false);
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 90;
        Scale(canvas);
        var button = Action(root.transform,"Pause","Pause",104,-185,156,54,Dark,Paper);
        var rect = (RectTransform)button.transform;
        rect.anchorMin = rect.anchorMax = Vector2.up;
        rect.anchoredPosition = new Vector2(104,-185);
        button.onClick.AddListener(Pause);
        pauseButton = button.gameObject;
        pauseButton.SetActive(Available);

        var shade = Node(root.transform,"Paused",0,0,0,0);
        Fill(shade);
        shade.gameObject.AddComponent<Image>().color = new Color32(3,25,33,194);
        overlay = shade.gameObject;
        var card = Box(shade,"Menu",0,0,540,484,Dark,32);
        menu = card.gameObject;
        Label(card,"Game paused",0,156,460,72,50,Paper);
        Action(card,"Continue","Continue",0,50,372,68,Gold,Ink).onClick.AddListener(Resume);
        Action(card,"Instructions","Instructions",0,-40,372,68,Pine,Paper).onClick.AddListener(() => ShowControls(true));
        Action(card,"Exit","Exit to main menu",0,-130,372,68,Mint,Ink).onClick.AddListener(Exit);

        bool beach = gameObject.scene.name == "Beach";
        string level = beach ? "Beach" : gameObject.scene.name == "City" ? "City" : "Park";
        var sheet = Box(shade,"Instructions",0,0,790,beach ? 830 : 530,Dark,32);
        controls = sheet.gameObject;
        float y = sheet.sizeDelta.y / 2 - 62;
        Label(sheet,level + " controls",0,y,700,64,42,Paper);
        y -= 76;
        void Row(string key, string action)
        {
            Label(sheet,key,-221,y,260,40,24,Gold);
            Label(sheet,action,132,y,430,40,23,Paper,false,TMPro.TextAlignmentOptions.Left);
            y -= 43;
        }
        Row("W A S D / Arrows","Move");
        Row("Shift","Sprint");
        Row("Mouse","Look around");
        Row("Hold Alt","Use the cursor");
        Row("E","Pick up or sort at a matching bin");
        Row("M","Open or close the map");
        Row("Esc","Pause, go back or continue");
        if (beach)
        {
            Row("B","Switch basket mode when empty");
            Row("C","Dive or surface");
            Row("Space","Leave shallow water or brake boat");
            Row("Hold E","Board or leave the boat");
            Row("W A S D","Steer the boat");
            Row("G","Put on dive gear and jump");
            Row("P","Park and take your bag ashore");
        }
        Action(sheet,"Back","Back",0,y-26,270,58,Gold,Ink).onClick.AddListener(() => ShowControls(false));
        controls.SetActive(false);
        overlay.SetActive(false);
    }

    private void Update()
    {
        if (leaving || !pauseButton) return;
        pauseButton.SetActive(!paused && Available);
        if (Keyboard.current?.escapeKey.wasPressedThisFrame != true) return;
        if (!paused) Pause();
        else if (controls.activeSelf) ShowControls(false);
        else Resume();
    }

    private void Pause()
    {
        if (paused || !Available) return;
        previousSpeed = Time.timeScale;
        previousAudioPause = AudioListener.pause;
        previousLock = Cursor.lockState;
        previousCursor = Cursor.visible;
        paused = true;
        Time.timeScale = 0;
        AudioListener.pause = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        pauseButton.SetActive(false);
        overlay.SetActive(true);
        ShowControls(false);
    }

    private void ShowControls(bool show)
    {
        if (leaving) return;
        tap.Play();
        controls.SetActive(show);
        menu.SetActive(!show);
    }

    private void Resume()
    {
        if (leaving || !paused) return;
        tap.Play();
        overlay.SetActive(false);
        Restore();
    }

    private void Restore()
    {
        if (!paused) return;
        paused = false;
        Time.timeScale = previousSpeed;
        AudioListener.pause = previousAudioPause;
        Cursor.lockState = previousLock;
        Cursor.visible = previousCursor;
    }

    private void Exit()
    {
        if (leaving) return;
        leaving = true;
        StartCoroutine(ReturnToMenu());
    }

    private IEnumerator ReturnToMenu()
    {
        tap.Play();
        yield return new WaitForSecondsRealtime(tap.clip ? tap.clip.length : .1f);
        Restore();
        SceneManager.LoadScene("MainMenu");
    }

    private void OnDisable() => Restore();
}
