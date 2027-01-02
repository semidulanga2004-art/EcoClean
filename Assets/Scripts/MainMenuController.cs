
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class MainMenuController : MonoBehaviour
{
    public GameObject instructionsPanel;
    [SerializeField] private GameObject[] menuItems = new GameObject[0];

    public string gameplaySceneName = "Introduction";

    [SerializeField] private AudioClip menuMusic;
    [SerializeField] private AudioClip buttonSound;
    private AudioSource taps;
    [SerializeField] private GameObject timmy;
    [SerializeField] private RuntimeAnimatorController idle;
    private void Start()
    {
        if (gameObject.scene.name == "MainMenu" && instructionsPanel)
        {
            EcoScreens.Instructions(instructionsPanel);
            gameObject.AddComponent<EcoWelcome>().Build(instructionsPanel.transform, timmy, idle);
        }
    }

    private bool leaving;

    private void OnEnable()
    {
        if (taps) return;
#if UNITY_EDITOR
        // An already-open scene can retain empty fields after a script reload.
        if (!menuMusic)
            menuMusic = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/MenuMeadow.wav");
        if (!buttonSound)
            buttonSound = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Resources/MenuTap.wav");
#endif
        if (!menuMusic || !buttonSound)
            Debug.LogWarning("Main menu music or button sound is missing.", this);
#if UNITY_EDITOR
        if (UnityEditor.EditorUtility.audioMasterMute)
            Debug.LogWarning("Unity Game view audio is muted. Turn off Mute Audio in the Game view toolbar.", this);
#endif
        taps = gameObject.AddComponent<AudioSource>();
        if (!menuMusic) return;

        var music = gameObject.AddComponent<AudioSource>();
        music.clip = menuMusic;
        music.volume = 0.5f;
        music.loop = true;
        music.Play();
    }

    private void PlayTap()
    {
        if (taps && buttonSound) taps.PlayOneShot(buttonSound, 0.7f);
    }

    public void ShowInstructions()
    {
        PlayTap();
        SetInstructionsVisible(true);
    }

    public void HideInstructions()
    {
        PlayTap();
        SetInstructionsVisible(false);
    }

    private void SetInstructionsVisible(bool visible)
    {
        instructionsPanel.SetActive(visible);
        foreach (var item in menuItems)
            if (item) item.SetActive(!visible);
    }

    public void PlayGame()
    {
        if (!leaving) StartCoroutine(LeaveMenu(false));
    }

    public void ExitGame()
    {
        if (!leaving) StartCoroutine(LeaveMenu(true));
    }

    private IEnumerator LeaveMenu(bool quit)
    {
        leaving = true;
        PlayTap();
        if (buttonSound) yield return new WaitForSecondsRealtime(buttonSound.length);
        leaving = false;
        if (!quit)
        {
            if (EcoProgressSave.ParkComplete)
            {
                SceneManager.LoadScene("WorldMap");
                yield break;
            }

            GameRunProgress.Reset();
            SceneManager.LoadScene(gameplaySceneName);
            yield break;
        }

        Debug.Log("Exit button clicked!");
        Application.Quit();
    }
}
