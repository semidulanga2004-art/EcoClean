using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Adds puzzle access and exploration content to supported gameplay scenes at runtime.</summary>
public static class PuzzleRuntimeBootstrap
{
    private static readonly Dictionary<string, string> sceneLevels = new Dictionary<string, string>
    {
        { "Gameplay_Level1_Repaired", PuzzleChallengeCatalog.ParkLevel },
        { "Beach", PuzzleChallengeCatalog.BeachLevel },
        { "City", PuzzleChallengeCatalog.CityLevel }
    };
    private static GameObject host;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterSceneListener()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void InitializeCurrentScene()
    {
        Scene active = SceneManager.GetActiveScene();
        OnSceneLoaded(active, LoadSceneMode.Single);
    }

    /// <summary>Future levels register their scene name and catalog level ID here.</summary>
    public static void RegisterScene(string sceneName, string levelId)
    {
        if (!string.IsNullOrWhiteSpace(sceneName) && !string.IsNullOrWhiteSpace(levelId))
            sceneLevels[sceneName] = levelId;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (host != null && host.scene.handle == scene.handle) return;
        if (host != null) Object.Destroy(host);
        host = null;
        if (!sceneLevels.TryGetValue(scene.name, out string levelId) || PuzzleChallengeCatalog.GetLevel(levelId) == null)
            return;

        host = new GameObject("EcoClean Puzzle Runtime");
        PuzzleCentreController centre = host.AddComponent<PuzzleCentreController>();
        centre.Initialize(levelId);
        PuzzleLevelDefinition level = PuzzleChallengeCatalog.GetLevel(levelId);
        CreateRecruitmentStation(scene.name, level, centre);
        CreateHiddenWaste(level);
    }

    private static void CreateRecruitmentStation(string sceneName, PuzzleLevelDefinition level, PuzzleCentreController centre)
    {
        GameObject anchor = GameObject.Find(level.recruitmentAnchor);
        if (anchor == null)
        {
            Debug.LogWarning("Puzzle runtime: recruitment location anchor was not found: " + level.recruitmentAnchor);
            return;
        }

        Vector3 position = anchor.transform.position;
        if (sceneName == "Gameplay_Level1_Repaired")
            position += new Vector3(-3.6f, -2.45f, -2.3f);
        else
            position += new Vector3(2.3f, 0f, 1.8f);
        position.y = GroundHeight(position);

        GameObject marker = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        marker.name = "Designated Worker Recruitment Challenge · " + level.displayName;
        marker.transform.position = position + Vector3.up * .22f;
        marker.transform.localScale = new Vector3(1.25f, .22f, 1.25f);
        marker.GetComponent<Renderer>().material.color = new Color(.14f, .42f, .25f);
        Collider collider = marker.GetComponent<Collider>();
        if (collider != null) collider.enabled = false;

        GameObject labelObject = new GameObject("Worker Challenge Sign", typeof(TextMesh));
        labelObject.transform.SetParent(marker.transform, false);
        labelObject.transform.localPosition = new Vector3(0f, 2.6f, 0f);
        labelObject.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        TextMesh label = labelObject.GetComponent<TextMesh>();
        label.text = "HELPER\nCHALLENGE";
        label.fontSize = 48;
        label.characterSize = .09f;
        label.anchor = TextAnchor.MiddleCenter;
        label.alignment = TextAlignment.Center;
        label.color = Color.white;

        PuzzleChallengeStation station = marker.AddComponent<PuzzleChallengeStation>();
        station.Initialize(centre, level.workerId, level.workerName, label);
    }

    private static void CreateHiddenWaste(PuzzleLevelDefinition level)
    {
        if (EcoProgressSave.HasFoundHiddenWaste(level.id)) return;
        GameObject anchor = GameObject.Find(level.hiddenWasteAnchor);
        if (anchor == null)
        {
            Debug.LogWarning("Puzzle runtime: hidden-waste anchor was not found for " + level.id);
            return;
        }

        GameObject bottlePrefab = Resources.Load<GameObject>("HiddenWasteBottle");
        if (bottlePrefab == null)
        {
            Debug.LogError("Puzzle runtime: missing hidden-waste bottle resource at Resources/HiddenWasteBottle.prefab");
            return;
        }

        Vector3 position = anchor.transform.position + level.hiddenWasteOffset;
        position.y = GroundHeight(position) + .16f;
        GameObject collectible = Object.Instantiate(bottlePrefab, position, Quaternion.Euler(0f, 37f, 0f));
        collectible.name = "Hidden Waste · " + level.id;
        collectible.transform.localScale = Vector3.one * .4f;
        Renderer[] renderers = collectible.GetComponentsInChildren<Renderer>(true);
        foreach (Renderer itemRenderer in renderers) itemRenderer.enabled = false;
        foreach (Collider itemCollider in collectible.GetComponentsInChildren<Collider>(true)) itemCollider.enabled = false;

        GameObject promptObject = new GameObject("Hidden Waste Prompt", typeof(TextMesh));
        promptObject.transform.SetParent(collectible.transform, false);
        promptObject.transform.localPosition = new Vector3(0f, 2.3f, 0f);
        promptObject.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        TextMesh prompt = promptObject.GetComponent<TextMesh>();
        prompt.text = "HIDDEN RUBBISH\nMove close and press E";
        prompt.fontSize = 42;
        prompt.characterSize = .075f;
        prompt.anchor = TextAnchor.MiddleCenter;
        prompt.alignment = TextAlignment.Center;
        prompt.color = Color.white;
        Vector3 searchAreaCenter = anchor.transform.position;
        searchAreaCenter.y = GroundHeight(searchAreaCenter) + .04f;
        collectible.AddComponent<HiddenWasteCollectible>().Initialize(
            level.id, renderers, prompt, searchAreaCenter, level.searchAreaRadius);
    }

    private static float GroundHeight(Vector3 point)
    {
        foreach (Terrain terrain in Terrain.activeTerrains)
        {
            if (terrain == null || terrain.terrainData == null) continue;
            Vector3 local = terrain.transform.InverseTransformPoint(point);
            Vector3 size = terrain.terrainData.size;
            if (local.x < 0 || local.z < 0 || local.x > size.x || local.z > size.z) continue;
            return terrain.SampleHeight(point) + terrain.transform.position.y;
        }
        return Mathf.Max(0f, point.y);
    }
}
