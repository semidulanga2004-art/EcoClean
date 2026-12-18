using UnityEditor;
using UnityEditor.SceneManagement;

// Tools/EcoClean/Play From Main Menu: when ticked, the Play button starts the whole game from the first
// Build Settings scene (Main Menu) instead of the open scene. Saved per machine, so teammates opt in.
[InitializeOnLoad]
internal static class PlayFromFirstScene
{
    private const string MenuPath = "Tools/EcoClean/Play From Main Menu";
    private const string PrefKey = "EcoClean.PlayFromFirstScene";

    static PlayFromFirstScene() => EditorApplication.delayCall += Apply;

    [MenuItem(MenuPath, false, 0)]
    private static void Toggle()
    {
        EditorPrefs.SetBool(PrefKey, !EditorPrefs.GetBool(PrefKey, false));
        Apply();
    }

    [MenuItem(MenuPath, true)]
    private static bool ToggleValidate()
    {
        Menu.SetChecked(MenuPath, EditorPrefs.GetBool(PrefKey, false));
        return true;
    }

    private static void Apply()
    {
        SceneAsset first = null;
        if (EditorPrefs.GetBool(PrefKey, false))
            foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
                if (scene.enabled && (first = AssetDatabase.LoadAssetAtPath<SceneAsset>(scene.path)) != null) break;
        EditorSceneManager.playModeStartScene = first;
    }
}
