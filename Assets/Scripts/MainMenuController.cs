
using UnityEngine;
using UnityEngine.SceneManagement;

public class MainMenuController : MonoBehaviour
{
    public GameObject instructionsPanel;

    public string gameplaySceneName = "Introduction";

    public void ShowInstructions()
    {
        instructionsPanel.SetActive(true);
    }

    public void HideInstructions()
    {
        instructionsPanel.SetActive(false);
    }

    public void PlayGame()
    {
        GameRunProgress.Reset();
        SceneManager.LoadScene(gameplaySceneName);
    }

    public void ExitGame()
    {
        Debug.Log("Exit button clicked!");
        Application.Quit();
    }
}
