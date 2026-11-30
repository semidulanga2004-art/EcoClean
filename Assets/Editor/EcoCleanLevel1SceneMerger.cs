using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Creates a new Level 1 scene from the current main Gameplay scene and adds the recovered Area 2 prefab.
/// The source Gameplay and recovery scenes are never saved or overwritten.
/// </summary>
public static class EcoCleanLevel1SceneMerger
{
    private const string MainScenePath = "Assets/Scenes/Gameplay.unity";
    private const string RecoveryScenePath = "Assets/Scenes/Recovery/Gameplay_OpenScene_Recovery.unity";
    private const string MergedScenePath = "Assets/Scenes/Recovery/Gameplay_Level1_Merged.unity";
    private const string Area1PrefabPath = "Assets/Prefabs/Environment/EcoPark.prefab";
    private const string Area2PrefabPath = "Assets/Prefabs/Environment/Area2/EcoParkArea2.prefab";
    private static readonly HashSet<long> RecoveryBushFileIds = new HashSet<long>
    {
        4309940318495976560L,
        2723564918549049798L,
        1026441895003133929L,
        1721136305454600226L
    };

    [MenuItem("Tools/EcoClean/Merge Recovered Level 1 Scene", priority = 220)]
    private static void MergeRecoveredLevel1Scene()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Merge stopped", "Stop Play Mode before creating the merged scene. No scene was changed.", "OK");
            return;
        }

        Scene recovery = SceneManager.GetActiveScene();
        if (!recovery.IsValid() || recovery.path != RecoveryScenePath)
        {
            EditorUtility.DisplayDialog("Merge stopped", "Make Gameplay_OpenScene_Recovery.unity the active scene first. No scene was changed.", "OK");
            return;
        }
        if (recovery.isDirty)
        {
            EditorUtility.DisplayDialog("Merge stopped", "The recovery scene has unsaved changes. Save another recovery copy before merging. No scene was changed.", "OK");
            return;
        }
        if (File.Exists(MergedScenePath))
        {
            EditorUtility.DisplayDialog("Merge stopped", MergedScenePath + " already exists. It was not overwritten.", "OK");
            return;
        }
        if (!File.Exists(MainScenePath) || !File.Exists(RecoveryScenePath))
        {
            EditorUtility.DisplayDialog("Merge stopped", "One of the source scenes is missing. No scene was changed.", "OK");
            return;
        }

        Scene existingMain = SceneManager.GetSceneByPath(MainScenePath);
        if (existingMain.IsValid() && existingMain.isLoaded)
        {
            EditorUtility.DisplayDialog("Merge stopped", "Gameplay.unity is already loaded in this Editor. Close or preserve it explicitly before merging. No scene was changed.", "OK");
            return;
        }

        LogWasteSummary("Saved recovery scene", recovery);
        string originalGameplayHash = HashFile(MainScenePath);
        string recoveryHash = HashFile(RecoveryScenePath);
        Scene main = default;
        bool mainOpened = false;
        bool saved = false;
        int removedBushes = 0;
        string validationSummary = null;

        try
        {
            main = EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Additive);
            mainOpened = main.IsValid() && main.isLoaded;
            if (!mainOpened) throw new IOException("Unity could not open Gameplay.unity additively.");
            EditorSceneManager.SetActiveScene(recovery);

            GameObject park = FindRoot(main, "EcoPark");
            if (park == null) throw new InvalidOperationException("The current main Gameplay scene has no EcoPark root.");
            List<SortingManager> managersBefore = GetComponents<SortingManager>(main);
            if (managersBefore.Count != 1 || !managersBefore[0].isActiveAndEnabled)
                throw new InvalidOperationException("Gameplay.unity must contain exactly one active SortingManager before merging.");
            if (FindArea2Root(main) != null)
                throw new InvalidOperationException("Gameplay.unity already contains an Area 2 root; refusing to create a duplicate.");

            GameObject recoveryArea2 = FindRoot(recovery, "EcoParkArea2");
            GameObject area2Asset = AssetDatabase.LoadAssetAtPath<GameObject>(Area2PrefabPath);
            if (recoveryArea2 == null || area2Asset == null)
                throw new InvalidOperationException("The recovery scene or recovered Area 2 root prefab is missing.");
            UnityEngine.Object recoverySource = PrefabUtility.GetCorrespondingObjectFromSource(recoveryArea2);
            if (recoverySource == null || AssetDatabase.GetAssetPath(recoverySource) != Area2PrefabPath)
                throw new InvalidOperationException("The recovery scene's Area 2 root is not linked to the recovered root prefab.");

            removedBushes = RemoveRecoveryBushOverrides(park);
            if (removedBushes != RecoveryBushFileIds.Count)
                throw new InvalidOperationException("Expected to match the four bush removals in the recovery scene, but matched " + removedBushes + ". The merge was not saved.");

            GameObject area2 = PrefabUtility.InstantiatePrefab(area2Asset, main) as GameObject;
            if (area2 == null) throw new IOException("Unity could not instantiate the recovered Area 2 prefab.");
            area2.name = "EcoParkArea2";
            area2.transform.SetPositionAndRotation(recoveryArea2.transform.position, recoveryArea2.transform.rotation);
            area2.transform.localScale = recoveryArea2.transform.localScale;
            EditorSceneManager.MarkSceneDirty(main);

            validationSummary = ValidateMergedScene(main);
            if (!EditorSceneManager.SaveScene(main, MergedScenePath, true))
                throw new IOException("Unity could not save the merged copy.");
            saved = true;
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            EditorUtility.DisplayDialog("Merge stopped", exception.Message + (saved ? " The new merged copy was saved for inspection; both source scenes remain untouched." : " No merged scene was saved; both source scenes remain untouched."), "OK");
        }
        finally
        {
            if (mainOpened && main.IsValid() && main.isLoaded)
            {
                EditorSceneManager.SetActiveScene(recovery);
                EditorSceneManager.CloseScene(main, true);
            }
        }

        if (!saved) return;
        if (HashFile(MainScenePath) != originalGameplayHash || HashFile(RecoveryScenePath) != recoveryHash)
        {
            Debug.LogError("Level 1 merge warning: a source scene file hash changed during the operation. Inspect source scene diffs before proceeding.");
            EditorUtility.DisplayDialog("Merge needs review", "The merged scene was written, but a source scene hash changed unexpectedly. Inspect Gameplay.unity and the recovery copy before using the result.", "OK");
            return;
        }

        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        Scene merged = default;
        try
        {
            merged = EditorSceneManager.OpenScene(MergedScenePath, OpenSceneMode.Additive);
            string savedValidation = ValidateMergedScene(merged);
            Debug.Log("Level 1 merged scene saved and reloaded for validation: " + MergedScenePath + ". " + savedValidation);
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            EditorUtility.DisplayDialog("Merged scene needs review", "The separate merged file was saved, but Unity could not validate it after reloading. The two source scenes remain untouched. See the Console for details.", "OK");
        }
        finally
        {
            if (merged.IsValid() && merged.isLoaded)
            {
                EditorSceneManager.SetActiveScene(recovery);
                EditorSceneManager.CloseScene(merged, true);
            }
        }

        if (File.Exists(MergedScenePath))
        {
            EditorUtility.DisplayDialog("Level 1 scene merged", "Created " + MergedScenePath + ". The current main park, Area 1 sorting, player, camera, HUD and Global Volume were retained; the Area 2 prefab was added once; " + removedBushes + " recovery-scene entrance bushes were removed in the merged copy. See the Console for per-area counts and validation.", "OK");
        }
    }

    private static string ValidateMergedScene(Scene scene)
    {
        List<SortingManager> managers = GetComponents<SortingManager>(scene);
        if (managers.Count != 1 || !managers[0].isActiveAndEnabled)
            throw new InvalidOperationException("Merged scene must contain exactly one active SortingManager.");

        List<WasteItem> items = GetComponents<WasteItem>(scene);
        int activeArea1 = items.Count(item => item != null && item.isActiveAndEnabled && item.gameObject.activeInHierarchy && item.area == ParkArea.Area1);
        int activeArea2 = items.Count(item => item != null && item.isActiveAndEnabled && item.gameObject.activeInHierarchy && item.area == ParkArea.Area2);
        int activeOther = items.Count(item => item != null && item.isActiveAndEnabled && item.gameObject.activeInHierarchy && item.area != ParkArea.Area1 && item.area != ParkArea.Area2);
        if (activeArea2 != 25 || activeOther != 0)
            throw new InvalidOperationException("Merged scene Area 2 validation failed: active Area 2 WasteItems=" + activeArea2 + ", other-area items=" + activeOther + ".");

        int plastic = items.Count(item => item != null && item.isActiveAndEnabled && item.gameObject.activeInHierarchy && item.area == ParkArea.Area2 && item.category == WasteCategory.Plastic);
        int paper = items.Count(item => item != null && item.isActiveAndEnabled && item.gameObject.activeInHierarchy && item.area == ParkArea.Area2 && item.category == WasteCategory.Paper);
        int organic = items.Count(item => item != null && item.isActiveAndEnabled && item.gameObject.activeInHierarchy && item.area == ParkArea.Area2 && item.category == WasteCategory.Organic);
        if (plastic != 9 || paper != 8 || organic != 8)
            throw new InvalidOperationException("Merged scene Area 2 categories are not 9 Plastic, 8 Paper and 8 Organic.");
        foreach (WasteItem item in items.Where(item => item != null && item.area == ParkArea.Area2))
            if (item.GetComponentInChildren<Collider>(true) == null)
                throw new InvalidOperationException("Area 2 waste item has no collider: " + item.name);

        List<SortingBin> bins = GetComponents<SortingBin>(scene).Where(bin => bin != null && bin.isActiveAndEnabled && bin.gameObject.activeInHierarchy && bin.area == ParkArea.Area2).ToList();
        if (bins.Count != 3 || bins.Select(bin => bin.acceptsCategory).Distinct().Count() != 3)
            throw new InvalidOperationException("Merged scene must contain one active Area 2 bin for each sorting category.");
        foreach (SortingBin bin in bins)
            if (bin.GetComponentInChildren<Collider>(true) == null)
                throw new InvalidOperationException("Area 2 sorting bin has no collider: " + bin.name);

        List<Area2EntranceGate> gates = GetComponents<Area2EntranceGate>(scene).Where(gate => gate != null && gate.isActiveAndEnabled && gate.gameObject.activeInHierarchy).ToList();
        List<Area2FallRecovery> recoveries = GetComponents<Area2FallRecovery>(scene).Where(recovery => recovery != null && recovery.isActiveAndEnabled && recovery.gameObject.activeInHierarchy).ToList();
        if (gates.Count != 1 || recoveries.Count != 1)
            throw new InvalidOperationException("Merged scene must contain one Area2EntranceGate and one Area2FallRecovery.");
        if (FindDescendant(gates[0].transform, "GateBarrier")?.GetComponent<BoxCollider>() == null ||
            FindDescendant(gates[0].transform, "LeftGateLeaf") == null ||
            FindDescendant(gates[0].transform, "RightGateLeaf") == null ||
            FindDescendant(gates[0].transform, "GateStateLabel")?.GetComponent<TextMesh>() == null)
            throw new InvalidOperationException("Area 2 gate is missing a required barrier, leaf or state label reference target.");

        List<PlayerMovement> players = GetComponents<PlayerMovement>(scene).Where(player => player != null && player.isActiveAndEnabled && player.gameObject.activeInHierarchy).ToList();
        List<Camera> cameras = GetComponents<Camera>(scene).Where(camera => camera != null && camera.isActiveAndEnabled && camera.gameObject.activeInHierarchy && camera.CompareTag("MainCamera")).ToList();
        if (players.Count != 1 || cameras.Count == 0 || typeof(PlayerMovement).GetMethod("SetMovementLocked") == null)
            throw new InvalidOperationException("Merged scene player movement lock or Main Camera validation failed.");

        GameObject volume = FindRoot(scene, "Global Volume");
        GameObject directionalLight = FindRoot(scene, "Directional Light");
        if (volume == null || directionalLight == null)
            throw new InvalidOperationException("Merged scene did not retain main's Global Volume and Directional Light.");

        int area1Plastic = items.Count(item => item != null && item.isActiveAndEnabled && item.gameObject.activeInHierarchy && item.area == ParkArea.Area1 && item.category == WasteCategory.Plastic);
        int area1Paper = items.Count(item => item != null && item.isActiveAndEnabled && item.gameObject.activeInHierarchy && item.area == ParkArea.Area1 && item.category == WasteCategory.Paper);
        int area1Organic = items.Count(item => item != null && item.isActiveAndEnabled && item.gameObject.activeInHierarchy && item.area == ParkArea.Area1 && item.category == WasteCategory.Organic);
        int area1Bins = GetComponents<SortingBin>(scene).Count(bin => bin != null && bin.isActiveAndEnabled && bin.gameObject.activeInHierarchy && bin.area == ParkArea.Area1);
        string summary = "Active WasteItems: Area 1=" + activeArea1 + " (Plastic " + area1Plastic + ", Paper " + area1Paper + ", Organic " + area1Organic + "), Area 2=25 (Plastic 9, Paper 8, Organic 8); active SortingBins: Area 1=" + area1Bins + ", Area 2=3; SortingManagers=1; Area2EntranceGates=1; Area2FallRecoveries=1; PlayerMovement=1; MainCameras=" + cameras.Count + ".";
        Debug.Log(summary);
        return summary;
    }

    private static void LogWasteSummary(string label, Scene scene)
    {
        List<WasteItem> items = GetComponents<WasteItem>(scene);
        int activeArea1 = items.Count(item => item != null && item.isActiveAndEnabled && item.gameObject.activeInHierarchy && item.area == ParkArea.Area1);
        int activeArea2 = items.Count(item => item != null && item.isActiveAndEnabled && item.gameObject.activeInHierarchy && item.area == ParkArea.Area2);
        int inactive = items.Count(item => item != null && (!item.isActiveAndEnabled || !item.gameObject.activeInHierarchy));
        Debug.Log(label + " inventory: active Area 1 WasteItems=" + activeArea1 + ", active Area 2 WasteItems=" + activeArea2 + ", inactive WasteItems=" + inactive + ", total serialized scene components=" + items.Count + ".");
    }

    private static int RemoveRecoveryBushOverrides(GameObject park)
    {
        string parkGuid;
        long parkLocalId;
        if (!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(AssetDatabase.LoadAssetAtPath<GameObject>(Area1PrefabPath), out parkGuid, out parkLocalId))
            throw new InvalidOperationException("Could not resolve the EcoPark prefab GUID.");

        List<GameObject> toRemove = new List<GameObject>();
        foreach (Transform child in park.GetComponentsInChildren<Transform>(true))
        {
            if (child == park.transform) continue;
            UnityEngine.Object source = PrefabUtility.GetCorrespondingObjectFromSource(child.gameObject);
            string sourceGuid;
            long sourceLocalId;
            if (source != null && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(source, out sourceGuid, out sourceLocalId) &&
                sourceGuid == parkGuid && RecoveryBushFileIds.Contains(sourceLocalId))
                toRemove.Add(child.gameObject);
        }

        foreach (GameObject bush in toRemove) Undo.DestroyObjectImmediate(bush);
        return toRemove.Count;
    }

    private static List<T> GetComponents<T>(Scene scene) where T : Component
    {
        List<T> components = new List<T>();
        if (!scene.IsValid() || !scene.isLoaded) return components;
        foreach (GameObject root in scene.GetRootGameObjects()) components.AddRange(root.GetComponentsInChildren<T>(true));
        return components;
    }

    private static GameObject FindRoot(Scene scene, string objectName)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            if (root.name == objectName) return root;
        return null;
    }

    private static GameObject FindArea2Root(Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                UnityEngine.Object source = PrefabUtility.GetCorrespondingObjectFromSource(child.gameObject);
                if (child.name == "EcoParkArea2" || (source != null && AssetDatabase.GetAssetPath(source) == Area2PrefabPath))
                    return child.gameObject;
            }
        }
        return null;
    }

    private static Transform FindDescendant(Transform parent, string objectName)
    {
        foreach (Transform child in parent.GetComponentsInChildren<Transform>(true))
            if (child != parent && child.name == objectName) return child;
        return null;
    }

    private static string HashFile(string path)
    {
        using (SHA256 sha = SHA256.Create())
        using (FileStream stream = File.OpenRead(path))
            return BitConverter.ToString(sha.ComputeHash(stream));
    }
}
