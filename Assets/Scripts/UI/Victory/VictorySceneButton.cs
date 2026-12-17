using UnityEngine;
using UnityEngine.SceneManagement;

namespace EcoClean.Victory
{
    /// <summary>
    /// Put on any button. Set "Scene Name" in the Inspector (e.g. Gameplay or MainMenu),
    /// then hook Load() to the Button's OnClick event.
    /// The scene must be in the Build Profile scene list (project lead's step).
    /// </summary>
    public class VictorySceneButton : MonoBehaviour
    {
        [SerializeField] private string sceneName = "Gameplay";

        [SerializeField] private AudioSource buttonSound;

        private void Navigate()
        {
            if (sceneName == "Gameplay" || sceneName == "Gameplay_Level1_Repaired") GameRunProgress.Reset();
            SceneManager.LoadScene(sceneName);
        }

        public void Load()
        {
            if (string.IsNullOrEmpty(sceneName))
            {
                Debug.LogWarning("VictorySceneButton: Scene Name is empty.", this);
                return;
            }
            if (buttonSound && buttonSound.clip)
            {
                if (buttonSound.isPlaying) return;
                buttonSound.Play();
                StartCoroutine(LoadAfterTap());
            }
            else Navigate();
        }

        private System.Collections.IEnumerator LoadAfterTap()
        {
            yield return new WaitForSecondsRealtime(Mathf.Min(.16f, buttonSound.clip.length));
            Navigate();
        }
    }
}
