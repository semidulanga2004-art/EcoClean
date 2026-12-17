
using UnityEngine;
using UnityEngine.SceneManagement;

public class MainMenuController : MonoBehaviour
{
    public GameObject instructionsPanel;

    public string gameplaySceneName = "Introduction";

    [SerializeField] private GameObject timmy;
    [SerializeField] private RuntimeAnimatorController idle;
    private AudioSource taps;
    private AudioClip tap;

    private void Start()
    {
        if (gameObject.scene.name == "MainMenu" && instructionsPanel)
        {
            EcoScreens.Instructions(instructionsPanel);
            gameObject.AddComponent<EcoWelcome>().Build(instructionsPanel.transform, timmy, idle);
        }
        taps = gameObject.AddComponent<AudioSource>();
        tap = Resources.Load<AudioClip>("MenuTap");
        var music = gameObject.AddComponent<AudioSource>();
        music.clip = Resources.Load<AudioClip>("MenuMeadow");
        music.loop = true;
        music.volume = .35f;
        if (music.clip) music.Play();
    }

    private void PlayTap()
    {
        if (taps && tap) taps.PlayOneShot(tap, .7f);
    }

    public void ShowInstructions()
    {
        PlayTap();
        instructionsPanel.SetActive(true);
    }

    public void HideInstructions()
    {
        PlayTap();
        instructionsPanel.SetActive(false);
    }

    public void PlayGame()
    {
        PlayTap();
        GameRunProgress.Reset();
        SceneManager.LoadScene(gameplaySceneName);
    }

    public void ExitGame()
    {
        PlayTap();
        Debug.Log("Exit button clicked!");
        Application.Quit();
    }
}
