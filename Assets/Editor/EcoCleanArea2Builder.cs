using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Menu-driven generator for the EcoClean Area 2 environment.
/// This code only runs when the user selects Tools/EcoClean/Build Area 2.
/// </summary>
public static class EcoCleanArea2Builder
{
    private const string MenuPath = "Tools/EcoClean/Build Area 2";
    private const string GameplayPath = "Assets/Scenes/Gameplay.unity";
    private const string OutputFolder = "Assets/Prefabs/Environment/Area2";
    private const string RootPrefabPath = OutputFolder + "/EcoParkArea2.prefab";
    private const string ModelFolder = "Assets/Models/Environment/Support/Models/";
    private const string TreeFolder = "Assets/Models/Environment/Support/ThirdParty/Palmov Island/Low Poly Environment Park/Models/Trees/";
    private const string BenchFolder = "Assets/Models/Environment/Support/ThirdParty/Palmov Island/Low Poly Environment Park/Models/Environment/";
    private const string MaterialFolder = "Assets/Models/Environment/Support/Materials/";
    private const string MarkerName = "__EcoCleanArea2GeneratedByTool";
    private const float ParkGroundWidth = 80f;
    private const float ParkGroundDepth = 60f;

    private static Material grass;
    private static Material gravel;
    private static Material timber;
    private static Material iron;
    private static Material stone;
    private static Material water;
    private static Material leaf;
    private static Material leafDark;
    private static Material white;
    private static Material blue;
    private static Material plasticBinMaterial;
    private static Material paperBinMaterial;
    private static Material organicBinMaterial;
    private static Font signFont;

    [MenuItem(MenuPath, priority = 200)]
    public static void BuildArea2()
    {
        try
        {
            Scene gameplay = SceneManager.GetActiveScene();
            if (!gameplay.IsValid() || gameplay.path != GameplayPath)
            {
                EditorUtility.DisplayDialog(
                    "Area 2 needs Gameplay open",
                    "Open Assets/Scenes/Gameplay.unity and make it the active scene, then run Tools/EcoClean/Build Area 2 again. No assets or scenes were changed.",
                    "OK");
                return;
            }

            GameObject park = FindArea1Root(gameplay);
            if (park == null)
            {
                EditorUtility.DisplayDialog(
                    "EcoPark was not found",
                    "The active Gameplay scene needs its existing EcoPark prefab instance. No assets or scenes were changed.",
                    "OK");
                return;
            }

            List<string> missing = GetMissingAssets();
            if (missing.Count > 0)
            {
                Debug.LogError("Area 2 was not built. Missing required assets:\n - " + string.Join("\n - ", missing));
                EditorUtility.DisplayDialog("Area 2 assets are missing", "No assets or scenes were changed. See the Console for missing paths.", "OK");
                return;
            }

            EnsureOutputFolder();
            LoadAssets();
            if (signFont == null)
            {
                EditorUtility.DisplayDialog("Area 2 font is unavailable", "Unity's built-in LegacyRuntime.ttf font could not be loaded. No assets or scenes were changed.", "OK");
                return;
            }

            GameObject existingInstance;
            if (!CanUpdateGeneratedPrefabs(out string ownershipError) || !FindArea2Instance(gameplay, out existingInstance, out ownershipError))
            {
                Debug.LogError("Area 2 generation stopped safely: " + ownershipError);
                EditorUtility.DisplayDialog("Area 2 was not changed", ownershipError, "OK");
                return;
            }

            float area1EastEdge = GetEastEdge(park);
            float crossingEnd = GetEastCrossingEnd(park);
            float area2WestEdge = area1EastEdge + 2f;
            if (crossingEnd >= area2WestEdge)
            {
                EditorUtility.DisplayDialog("Area 2 placement is invalid", "The existing east crossing does not leave room for a connecting path. No assets or scenes were changed.", "OK");
                return;
            }

            string entrance = CreateEntrancePrefab();
            string paths = CreatePathNetworkPrefab();
            string garden = CreateGardenPrefab();
            string picnic = CreatePicnicAreaPrefab();
            string pond = CreatePondPrefab();
            string lamps = CreateLampPairPrefab();
            string connector = CreateConnectorPrefab(area2WestEdge, crossingEnd);
            CreateArea2RootPrefab(entrance, paths, garden, picnic, pond, lamps, connector);

            GameObject rootAsset = AssetDatabase.LoadAssetAtPath<GameObject>(RootPrefabPath);
            if (rootAsset == null) throw new IOException("Area 2 root prefab was not created at " + RootPrefabPath);

            GameObject instance = existingInstance;
            if (instance == null)
            {
                instance = (GameObject)PrefabUtility.InstantiatePrefab(rootAsset, gameplay);
                if (instance == null) throw new IOException("Unity could not create the Area 2 scene instance.");
                Undo.RegisterCreatedObjectUndo(instance, "Add EcoClean Area 2");
            }

            instance.name = "EcoParkArea2";
            instance.transform.SetPositionAndRotation(new Vector3(area2WestEdge, park.transform.position.y, park.transform.position.z), Quaternion.identity);
            instance.transform.localScale = Vector3.one;
            int entranceBushesRemoved = RemoveEntranceBushes(park);
            EditorSceneManager.MarkSceneDirty(gameplay);
            if (!EditorSceneManager.SaveScene(gameplay)) throw new IOException("Unity could not save Gameplay.unity.");

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"Area 2 generation complete: updated {RootPrefabPath}; removed obsolete Area 2 facilities from the generated hierarchy; refreshed 25 Area 2 WasteItems and 3 SortingBins; preserved all Area 1 waste; removed {entranceBushesRemoved} entrance bushes; built the hinged gate and bridge; saved {GameplayPath}.");
            EditorUtility.DisplayDialog("Area 2 is ready", "Updated the generated Area 2 prefab and Gameplay instance. Removed the obsolete facility modules, refreshed 25 scoped waste items and 3 functional sorting bins, preserved all Area 1 waste, cleared " + entranceBushesRemoved + " entrance bushes, and saved Gameplay.unity.", "OK");
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            EditorUtility.DisplayDialog("Area 2 build failed", exception.Message + "\n\nSee the Console for details.", "OK");
        }
    }

    [MenuItem(MenuPath, true)]
    private static bool ValidateBuildMenu()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }

    private static List<string> GetMissingAssets()
    {
        string[] paths =
        {
            ModelFolder + "Fence.fbx", ModelFolder + "PlantingBed.fbx", ModelFolder + "PicnicTable.fbx",
            ModelFolder + "Fountain.fbx", ModelFolder + "Bush.fbx", ModelFolder + "BushLight.fbx", ModelFolder + "Flower.fbx",
            TreeFolder + "tree oak.fbx", TreeFolder + "spherical tree.fbx", TreeFolder + "deciduous tree.fbx",
            BenchFolder + "bench 1.fbx",
            MaterialFolder + "Grass.mat", MaterialFolder + "Fine gravel path.mat", MaterialFolder + "wood.mat",
            MaterialFolder + "iron.mat", MaterialFolder + "stone.mat", MaterialFolder + "water.mat",
            MaterialFolder + "leaf.mat", MaterialFolder + "leaflight.mat", MaterialFolder + "leafdark.mat",
            MaterialFolder + "white.mat", MaterialFolder + "blue.mat",
            "Assets/Prefabs/Environment/EcoPark.prefab"
        };

        Array.Resize(ref paths, paths.Length + 3);
        paths[paths.Length - 3] = "Assets/Prefabs/Waste/PlasticBottle.prefab";
        paths[paths.Length - 2] = "Assets/Prefabs/Waste/Newspaper.prefab";
        paths[paths.Length - 1] = "Assets/Prefabs/Waste/BananaPeel.prefab";

        List<string> missing = new List<string>();
        foreach (string path in paths)
            if (AssetDatabase.LoadMainAssetAtPath(path) == null) missing.Add(path);
        return missing;
    }

    private static void LoadAssets()
    {
        grass = Load<Material>(MaterialFolder + "Grass.mat");
        gravel = Load<Material>(MaterialFolder + "Fine gravel path.mat");
        timber = Load<Material>(MaterialFolder + "wood.mat");
        iron = Load<Material>(MaterialFolder + "iron.mat");
        stone = Load<Material>(MaterialFolder + "stone.mat");
        water = Load<Material>(MaterialFolder + "water.mat");
        leaf = Load<Material>(MaterialFolder + "leaf.mat");
        leafDark = Load<Material>(MaterialFolder + "leafdark.mat");
        white = Load<Material>(MaterialFolder + "white.mat");
        blue = Load<Material>(MaterialFolder + "blue.mat");
        signFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        plasticBinMaterial = LoadOrCreateBinMaterial("PlasticBinBlue", new Color(0.06f, 0.38f, 0.78f, 1f));
        paperBinMaterial = LoadOrCreateBinMaterial("PaperBinYellow", new Color(0.88f, 0.62f, 0.08f, 1f));
        organicBinMaterial = LoadOrCreateBinMaterial("OrganicBinGreen", new Color(0.12f, 0.48f, 0.22f, 1f));
    }

    private static Material LoadOrCreateBinMaterial(string materialName, Color color)
    {
        string path = OutputFolder + "/" + materialName + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader == null) throw new IOException("No compatible shader was found to create the Area 2 bin materials.");
            material = new Material(shader) { name = materialName, color = color };
            AssetDatabase.CreateAsset(material, path);
        }
        else if (material.name == materialName)
        {
            material.color = color;
            EditorUtility.SetDirty(material);
        }
        return material;
    }

    private static GameObject FindArea1Root(Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name != "EcoPark") continue;
            UnityEngine.Object source = PrefabUtility.GetCorrespondingObjectFromSource(root);
            if (source == null || AssetDatabase.GetAssetPath(source) == "Assets/Prefabs/Environment/EcoPark.prefab") return root;
        }
        return null;
    }

    private static float GetEastEdge(GameObject park)
    {
        Transform ground = FindChild(park.transform, "Ground");
        Renderer renderer = ground != null ? ground.GetComponent<Renderer>() : null;
        if (renderer != null) return renderer.bounds.max.x;
        return park.transform.position.x + 25f * Mathf.Abs(park.transform.lossyScale.x);
    }

    private static float GetEastCrossingEnd(GameObject park)
    {
        Transform crossing = FindChild(park.transform, "East crossing");
        if (crossing != null)
        {
            Renderer renderer = crossing.GetComponent<Renderer>();
            if (renderer != null) return renderer.bounds.max.x;
            Collider collider = crossing.GetComponent<Collider>();
            if (collider != null) return collider.bounds.max.x;
        }
        return park.transform.position.x + 14.35f * Mathf.Abs(park.transform.lossyScale.x);
    }

    private static Transform FindChild(Transform parent, string childName)
    {
        if (parent.name == childName) return parent;
        for (int i = 0; i < parent.childCount; i++)
        {
            Transform found = FindChild(parent.GetChild(i), childName);
            if (found != null) return found;
        }
        return null;
    }

    private static bool FindArea2Instance(Scene scene, out GameObject instance, out string error)
    {
        instance = null;
        error = null;
        List<GameObject> candidates = new List<GameObject>();
        foreach (GameObject root in scene.GetRootGameObjects()) CollectArea2Candidates(root.transform, candidates);
        foreach (GameObject candidate in candidates)
        {
            UnityEngine.Object source = PrefabUtility.GetCorrespondingObjectFromSource(candidate);
            bool isOurPrefab = source != null && AssetDatabase.GetAssetPath(source) == RootPrefabPath;
            if (!isOurPrefab && candidate.name != "EcoParkArea2") continue;
            if (!isOurPrefab)
            {
                error = "A scene object named EcoParkArea2 already exists but is not linked to this tool's prefab. Rename or inspect it manually before running the generator.";
                return false;
            }
            if (candidate.transform.parent != null)
            {
                Undo.RecordObject(candidate.transform, "Move generated Area 2 to scene root");
                candidate.transform.SetParent(null, true);
                EditorSceneManager.MarkSceneDirty(scene);
                Debug.LogWarning("EcoClean Area 2 builder found its owned root prefab nested in Gameplay and safely moved it back to the scene root before updating it.", candidate);
            }
            if (instance != null)
            {
                error = "More than one Area 2 prefab instance is already in Gameplay. Remove the duplicate manually, then run the tool again.";
                return false;
            }
            instance = candidate;
        }
        return true;
    }

    private static int RemoveEntranceBushes(GameObject park)
    {
        List<GameObject> obstructing = new List<GameObject>();
        foreach (Transform node in park.GetComponentsInChildren<Transform>(true))
        {
            if (node == park.transform || (node.name != "Bush" && node.name != "BushLight")) continue;
            Vector3 local = park.transform.InverseTransformPoint(node.position);
            if (local.x >= 18f && local.x <= 24f && Mathf.Abs(local.z) <= 3.2f)
                obstructing.Add(node.gameObject);
        }

        foreach (GameObject bush in obstructing)
            Undo.DestroyObjectImmediate(bush);
        return obstructing.Count;
    }

    private static void CollectArea2Candidates(Transform node, List<GameObject> candidates)
    {
        // The generated root contains many nested prefab roots (Entrance Gate, Garden, etc.).
        // Their corresponding source can resolve through the enclosing Area 2 prefab, so
        // IsAnyPrefabInstanceRoot here falsely reports those modules as duplicate park roots.
        if (node.name == "EcoParkArea2")
            candidates.Add(node.gameObject);
        for (int i = 0; i < node.childCount; i++) CollectArea2Candidates(node.GetChild(i), candidates);
    }

    private static bool CanUpdateGeneratedPrefabs(out string error)
    {
        error = null;
        string[] names =
        {
            "EntranceGate", "ConnectedPathNetwork", "GardenCluster", "PicnicArea", "PondFeature",
            "RecyclingStation", "WasteCollectionCorner", "ParkLampPair", "Area2ConnectionPath", "EcoParkArea2"
        };
        foreach (string name in names)
        {
            string path = OutputFolder + "/" + name + ".prefab";
            string absolutePath = Path.Combine(Directory.GetParent(Application.dataPath).FullName, path);
            if (!File.Exists(absolutePath)) continue;
            GameObject contents = null;
            try
            {
                contents = PrefabUtility.LoadPrefabContents(path);
                if (contents == null || FindChild(contents.transform, MarkerName) == null)
                {
                    error = "The output path already contains a prefab not marked as Area 2 tool output: " + path;
                    return false;
                }
            }
            catch (Exception exception)
            {
                error = "Could not safely inspect existing prefab " + path + ": " + exception.Message;
                return false;
            }
            finally
            {
                if (contents != null) PrefabUtility.UnloadPrefabContents(contents);
            }
        }
        return true;
    }

    private static void EnsureOutputFolder()
    {
        if (!AssetDatabase.IsValidFolder(OutputFolder))
        {
            if (!AssetDatabase.IsValidFolder("Assets/Prefabs/Environment"))
                throw new DirectoryNotFoundException("Assets/Prefabs/Environment does not exist.");
            AssetDatabase.CreateFolder("Assets/Prefabs/Environment", "Area2");
        }
    }

    private static string CreateEntrancePrefab()
    {
        return CreateModule("EntranceGate", root =>
        {
            AddBox(root, "North gate pillar", new Vector3(0, 2.15f, -5.2f), new Vector3(0.8f, 4.3f, 0.8f), stone, true);
            AddBox(root, "South gate pillar", new Vector3(0, 2.15f, 5.2f), new Vector3(0.8f, 4.3f, 0.8f), stone, true);
            AddBox(root, "Open gate lintel", new Vector3(0, 4.45f, 0), new Vector3(0.58f, 0.42f, 10.7f), timber, true);
            AddBox(root, "Welcome sign board", new Vector3(-0.06f, 3.74f, 0), new Vector3(0.18f, 1.0f, 6.6f), timber, true);
            AddText(root, "GateStateLabel", "AREA 2 LOCKED", new Vector3(-0.17f, 3.72f, 0), new Vector3(0, -90, 0), 0.16f, new Color(1f, 0.78f, 0.28f, 1f));

            GameObject barrier = AddBox(root, "GateBarrier", new Vector3(0f, 1.2f, 0f), new Vector3(0.35f, 2.4f, 4.9f), iron, true);
            Renderer barrierRenderer = barrier.GetComponent<Renderer>();
            if (barrierRenderer != null) barrierRenderer.enabled = false;

            AddGateLeaf(root, "LeftGateLeaf", 2.45f, -1.2f);
            AddGateLeaf(root, "RightGateLeaf", -2.45f, 1.2f);
            AddModel(root, ModelFolder + "Fence.fbx", "Gate west fence wing", new Vector3(1.1f, 0.02f, -7.6f), Quaternion.Euler(0, 90, 0), Vector3.one * 100f, false);
            AddModel(root, ModelFolder + "Fence.fbx", "Gate east fence wing", new Vector3(1.1f, 0.02f, 7.6f), Quaternion.Euler(0, 90, 0), Vector3.one * 100f, false);
            root.gameObject.AddComponent<Area2EntranceGate>();
        });
    }

    private static void AddGateLeaf(Transform parent, string name, float hingeZ, float panelOffsetZ)
    {
        GameObject pivot = new GameObject(name);
        pivot.transform.SetParent(parent, false);
        pivot.transform.localPosition = new Vector3(0f, 0f, hingeZ);
        pivot.transform.localRotation = Quaternion.identity;
        AddBox(pivot.transform, name + " timber panel", new Vector3(0f, 1.18f, panelOffsetZ), new Vector3(0.24f, 2.36f, 2.4f), timber, true);
        AddBox(pivot.transform, name + " upper rail", new Vector3(-0.14f, 2.12f, panelOffsetZ), new Vector3(0.11f, 0.13f, 2.38f), iron, false);
        AddBox(pivot.transform, name + " lower rail", new Vector3(-0.14f, 0.28f, panelOffsetZ), new Vector3(0.11f, 0.13f, 2.38f), iron, false);
    }

    private static string CreatePathNetworkPrefab()
    {
        return CreateModule("ConnectedPathNetwork", root =>
        {
            AddBox(root, "Main park promenade", new Vector3(28.75f, 0.025f, 0), new Vector3(57.5f, 0.05f, 6.2f), gravel, true);
            AddBox(root, "Garden loop branch", new Vector3(28.5f, 0.025f, 9.4f), new Vector3(4.2f, 0.05f, 18.8f), gravel, true);
            AddBox(root, "Garden loop upper path", new Vector3(42.4f, 0.025f, 18.8f), new Vector3(31.8f, 0.05f, 4.2f), gravel, true);
            AddBox(root, "Garden loop return", new Vector3(56.3f, 0.025f, 9.4f), new Vector3(4.2f, 0.05f, 18.8f), gravel, true);
            AddBox(root, "Picnic path branch", new Vector3(17.3f, 0.025f, -8.8f), new Vector3(4.2f, 0.05f, 17.6f), gravel, true);
            AddBox(root, "Picnic path spur", new Vector3(23.7f, 0.025f, -17.6f), new Vector3(16.8f, 0.05f, 4.2f), gravel, true);
            AddBox(root, "Service path branch", new Vector3(48.4f, 0.025f, -7.0f), new Vector3(4.2f, 0.05f, 14.0f), gravel, true);
            AddBox(root, "Service path spur", new Vector3(53.0f, 0.025f, -14.0f), new Vector3(13.4f, 0.05f, 4.2f), gravel, true);
            AddBox(root, "Recycling approach branch", new Vector3(57.5f, 0.025f, -3.5f), new Vector3(4.2f, 0.05f, 7.0f), gravel, true);
            AddBox(root, "Recycling approach spur", new Vector3(59.75f, 0.025f, -7.0f), new Vector3(4.5f, 0.05f, 4.2f), gravel, true);
        });
    }

    private static string CreateGardenPrefab()
    {
        return CreateModule("GardenCluster", root =>
        {
            AddBox(root, "Raised garden bed west", new Vector3(22, 0.3f, 12.5f), new Vector3(9.5f, 0.6f, 6.8f), timber, true);
            AddBox(root, "Garden soil", new Vector3(22, 0.62f, 12.5f), new Vector3(8.9f, 0.08f, 6.2f), leafDark, false);
            AddModel(root, ModelFolder + "PlantingBed.fbx", "Existing planting bed asset", new Vector3(17.6f, 0.02f, 20.5f), Quaternion.identity, Vector3.one * 100f, false);
            AddTree(root, TreeFolder + "tree oak.fbx", "Garden oak", new Vector3(17.5f, 0.02f, 11.0f), Quaternion.Euler(0, 28, 0), 1.75f);
            AddTree(root, TreeFolder + "spherical tree.fbx", "Garden spherical tree", new Vector3(26.5f, 0.02f, 13.5f), Quaternion.identity, 1.9f);
            AddTree(root, TreeFolder + "deciduous tree.fbx", "Garden deciduous tree", new Vector3(23.8f, 0.02f, 21.7f), Quaternion.Euler(0, -35, 0), 1.65f);
            AddTree(root, TreeFolder + "tree oak.fbx", "North grove oak", new Vector3(8.5f, 0.02f, 20.5f), Quaternion.Euler(0, 58, 0), 1.45f);
            AddTree(root, TreeFolder + "deciduous tree.fbx", "West grove deciduous", new Vector3(7.3f, 0.02f, 12.3f), Quaternion.Euler(0, 14, 0), 1.85f);
            AddTree(root, TreeFolder + "spherical tree.fbx", "Garden edge spherical tree", new Vector3(31.5f, 0.02f, 24.3f), Quaternion.Euler(0, 145, 0), 1.5f);
            AddModel(root, ModelFolder + "Bush.fbx", "Garden shrub west", new Vector3(15.4f, 0.02f, 15.6f), Quaternion.identity, Vector3.one * 92f, false);
            AddModel(root, ModelFolder + "BushLight.fbx", "Garden shrub east", new Vector3(28.2f, 0.02f, 19.0f), Quaternion.identity, Vector3.one * 90f, false);
            AddModel(root, ModelFolder + "Flower.fbx", "Garden flower bed", new Vector3(22.0f, 0.05f, 12.5f), Quaternion.identity, Vector3.one * 86f, false);
            AddModel(root, ModelFolder + "Flower.fbx", "Pathside flower patch", new Vector3(31.8f, 0.05f, 7.5f), Quaternion.Euler(0, 18, 0), Vector3.one * 74f, false);
            AddBox(root, "Garden signpost", new Vector3(13.2f, 0.82f, 10.0f), new Vector3(0.18f, 1.64f, 0.18f), iron, true);
            AddBox(root, "Garden sign plate", new Vector3(13.2f, 1.6f, 10.0f), new Vector3(0.24f, 0.55f, 1.25f), timber, true);
            AddText(root, "Garden sign lettering", "COMMUNITY GARDEN", new Vector3(13.04f, 1.5f, 10.0f), new Vector3(0, -90, 0), 0.09f, Color.white);
        });
    }

    private static string CreatePicnicAreaPrefab()
    {
        return CreateModule("PicnicArea", root =>
        {
            AddBox(root, "Picnic lawn pad", new Vector3(23, 0.015f, -18.3f), new Vector3(15, 0.03f, 9.2f), grass, false);
            AddModel(root, ModelFolder + "PicnicTable.fbx", "Picnic table one", new Vector3(22, 0.03f, -17.8f), Quaternion.identity, Vector3.one * 100f, true);
            AddModel(root, ModelFolder + "PicnicTable.fbx", "Picnic table two", new Vector3(29, 0.03f, -17.8f), Quaternion.Euler(0, 180, 0), Vector3.one * 100f, true);
            AddModel(root, BenchFolder + "bench 1.fbx", "Garden bench", new Vector3(17, 0.03f, -20.4f), Quaternion.Euler(0, 90, 0), Vector3.one, true);
            AddModel(root, BenchFolder + "bench 1.fbx", "Picnic bench", new Vector3(31, 0.03f, -14.8f), Quaternion.Euler(0, -90, 0), Vector3.one, true);
            AddModel(root, ModelFolder + "BushLight.fbx", "Picnic shrub border", new Vector3(14.2f, 0.02f, -18.6f), Quaternion.identity, Vector3.one * 88f, false);
            AddModel(root, ModelFolder + "Flower.fbx", "Picnic flowers", new Vector3(33.8f, 0.05f, -20.4f), Quaternion.identity, Vector3.one * 72f, false);
        });
    }

    private static string CreatePondPrefab()
    {
        return CreateModule("PondFeature", root =>
        {
            GameObject basin = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            basin.name = "Oval pond water";
            basin.transform.SetParent(root, false);
            basin.transform.localPosition = new Vector3(42, -0.06f, 13.5f);
            basin.transform.localScale = new Vector3(8.2f, 0.075f, 6.2f);
            SetMaterial(basin, water);
            RemoveCollider(basin);
            AddBox(root, "Pond north coping", new Vector3(42, 0.18f, 16.7f), new Vector3(15.2f, 0.36f, 0.48f), stone, true);
            AddBox(root, "Pond south coping", new Vector3(42, 0.18f, 10.3f), new Vector3(15.2f, 0.36f, 0.48f), stone, true);
            AddBox(root, "Pond west coping", new Vector3(34.5f, 0.18f, 13.5f), new Vector3(0.48f, 0.36f, 6.0f), stone, true);
            AddBox(root, "Pond east coping", new Vector3(49.5f, 0.18f, 13.5f), new Vector3(0.48f, 0.36f, 6.0f), stone, true);
            AddModel(root, ModelFolder + "Fountain.fbx", "Existing central fountain", new Vector3(42, 0.03f, 13.5f), Quaternion.identity, Vector3.one * 64f, false);
            AddModel(root, ModelFolder + "Bush.fbx", "Pondside shrubs west", new Vector3(33, 0.02f, 19.4f), Quaternion.identity, Vector3.one * 78f, false);
            AddModel(root, ModelFolder + "BushLight.fbx", "Pondside shrubs east", new Vector3(50.5f, 0.02f, 19.1f), Quaternion.identity, Vector3.one * 78f, false);
            AddModel(root, ModelFolder + "Flower.fbx", "Pond flowers", new Vector3(36.1f, 0.04f, 20.6f), Quaternion.identity, Vector3.one * 82f, false);
            AddTree(root, TreeFolder + "spherical tree.fbx", "Pond shade tree", new Vector3(53.5f, 0.02f, 23.3f), Quaternion.identity, 1.65f);
            AddTree(root, TreeFolder + "tree oak.fbx", "Pond east oak", new Vector3(56.2f, 0.02f, 9.4f), Quaternion.Euler(0, -28, 0), 1.4f);
            AddTree(root, TreeFolder + "deciduous tree.fbx", "South lawn deciduous", new Vector3(38.2f, 0.02f, -25.5f), Quaternion.Euler(0, 70, 0), 1.55f);
            AddLilyPad(root, "Pond lily pad west", new Vector3(37.8f, 0.035f, 14.2f), 0.9f);
            AddLilyPad(root, "Pond lily pad east", new Vector3(46.1f, 0.035f, 12.2f), 0.72f);
            AddLilyPad(root, "Pond lily pad north", new Vector3(43.8f, 0.035f, 15.0f), 0.62f);
            AddShoreRock(root, "Pond shore rock west", new Vector3(33.7f, 0.28f, 14.3f), new Vector3(0.8f, 0.55f, 1.1f));
            AddShoreRock(root, "Pond shore rock east", new Vector3(50.2f, 0.24f, 14.7f), new Vector3(0.7f, 0.48f, 0.85f));
            AddShoreRock(root, "Pond shore rock south", new Vector3(44.7f, 0.2f, 9.8f), new Vector3(0.95f, 0.4f, 0.65f));
        });
    }

    private static void AddLilyPad(Transform parent, string name, Vector3 position, float scale)
    {
        GameObject pad = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        pad.name = name;
        pad.transform.SetParent(parent, false);
        pad.transform.localPosition = position;
        pad.transform.localScale = new Vector3(scale, 0.025f, scale * 0.72f);
        SetMaterial(pad, leaf);
        RemoveCollider(pad);
    }

    private static void AddShoreRock(Transform parent, string name, Vector3 position, Vector3 scale)
    {
        GameObject rock = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        rock.name = name;
        rock.transform.SetParent(parent, false);
        rock.transform.localPosition = position;
        rock.transform.localScale = scale;
        SetMaterial(rock, stone);
        RemoveCollider(rock);
    }

    private static string CreateRecyclingStationPrefab()
    {
        return CreateModule("RecyclingStation", root =>
        {
            AddBox(root, "Station shelter roof", new Vector3(64, 3, -7), new Vector3(14.4f, 0.42f, 7), timber, true);
            AddBox(root, "Station back panel", new Vector3(71, 1.42f, -7), new Vector3(0.28f, 2.84f, 7), iron, true);
            AddBox(root, "Station north support", new Vector3(57, 1.5f, -10.2f), new Vector3(0.34f, 3, 0.34f), timber, true);
            AddBox(root, "Station south support", new Vector3(57, 1.5f, -3.8f), new Vector3(0.34f, 3, 0.34f), timber, true);
            AddText(root, "Station header lettering", "RECYCLING STATION", new Vector3(56.82f, 2.56f, -7), new Vector3(0, -90, 0), 0.13f, Color.white);
            // Decorative station bins intentionally have no SortingBin or WasteItem components.
            AddLabeledBin(root, "BinPlastic.fbx", "Plastic recycling bin", "PLASTIC", new Vector3(60.6f, 0.02f, -9.2f), new Color(0.2f, 0.65f, 0.95f));
            AddLabeledBin(root, "BinPaper.fbx", "Paper recycling bin", "PAPER", new Vector3(64.3f, 0.02f, -7), new Color(0.95f, 0.78f, 0.25f));
            AddLabeledBin(root, "BinMetal.fbx", "Organic recycling bin", "ORGANIC", new Vector3(68, 0.02f, -4.8f), new Color(0.35f, 0.72f, 0.4f));
            AddModel(root, ModelFolder + "BushLight.fbx", "Station shrubs", new Vector3(56, 0.02f, -1.1f), Quaternion.identity, Vector3.one * 77f, false);
        });
    }

    private static string CreateCollectionCornerPrefab()
    {
        return CreateModule("WasteCollectionCorner", root =>
        {
            AddBox(root, "Collection corner pad", new Vector3(52.8f, 0.025f, -17.2f), new Vector3(15.5f, 0.05f, 11.5f), gravel, false);
            AddText(root, "Collection depot sign lettering", "PARK COLLECTION DEPOT", new Vector3(45.2f, 2.8f, -17.2f), new Vector3(0, -90, 0), 0.12f, Color.white);
            AddBox(root, "Collection depot signpost", new Vector3(45.35f, 1.8f, -17.2f), new Vector3(0.24f, 3.6f, 0.24f), iron, true);
            AddBox(root, "Collection container one", new Vector3(51.6f, 0.95f, -17.8f), new Vector3(3, 1.9f, 3.2f), blue, true);
            AddBox(root, "Collection container one lid", new Vector3(51.6f, 1.95f, -17.8f), new Vector3(3.15f, 0.18f, 3.35f), iron, true);
            AddBox(root, "Collection container two", new Vector3(56.4f, 0.95f, -17.8f), new Vector3(3, 1.9f, 3.2f), leaf, true);
            AddBox(root, "Collection container two lid", new Vector3(56.4f, 1.95f, -17.8f), new Vector3(3.15f, 0.18f, 3.35f), iron, true);
            AddBox(root, "Open space for future litter placement", new Vector3(53.7f, 0.04f, -23.1f), new Vector3(11, 0.08f, 4.2f), grass, false);
            AddTree(root, TreeFolder + "deciduous tree.fbx", "Depot shade tree", new Vector3(58.8f, 0.02f, -23.4f), Quaternion.identity, 1.5f);
        });
    }

    private static string CreateLampPairPrefab()
    {
        return CreateModule("ParkLampPair", root =>
        {
            AddLamp(root, "West promenade lamp", new Vector3(7.5f, 0, 5));
            AddLamp(root, "East promenade lamp", new Vector3(35, 0, 5));
        });
    }

    private static string CreateConnectorPrefab(float area2WestEdge, float crossingEnd)
    {
        return CreateModule("Area2ConnectionPath", root =>
        {
            float length = area2WestEdge - crossingEnd;
            float center = -length * 0.5f;
            AddBox(root, "Bridge continuous support deck", new Vector3(center, -0.035f, 0), new Vector3(length, 0.12f, 3.8f), timber, true);
            int plankCount = Mathf.Max(4, Mathf.CeilToInt(length / 0.72f));
            float plankLength = length / plankCount;
            for (int i = 0; i < plankCount; i++)
            {
                float x = -length + plankLength * (i + 0.5f);
                AddBox(root, "Wood bridge deck plank " + (i + 1).ToString("00"), new Vector3(x, 0.028f, 0), new Vector3(Mathf.Max(0.12f, plankLength - 0.035f), 0.026f, 3.72f), timber, false);
            }

            AddBox(root, "Bridge north rail lower", new Vector3(center, 0.53f, 1.83f), new Vector3(length, 0.12f, 0.12f), timber, true);
            AddBox(root, "Bridge north rail upper", new Vector3(center, 1.02f, 1.83f), new Vector3(length, 0.14f, 0.16f), timber, true);
            AddBox(root, "Bridge south rail lower", new Vector3(center, 0.53f, -1.83f), new Vector3(length, 0.12f, 0.12f), timber, true);
            AddBox(root, "Bridge south rail upper", new Vector3(center, 1.02f, -1.83f), new Vector3(length, 0.14f, 0.16f), timber, true);
            int postCount = Mathf.Max(2, Mathf.CeilToInt(length / 2f));
            for (int i = 0; i <= postCount; i++)
            {
                float x = -length + length * i / postCount;
                AddBox(root, "Bridge north railing post " + i.ToString("00"), new Vector3(x, 0.52f, 1.83f), new Vector3(0.16f, 1.04f, 0.16f), timber, true);
                AddBox(root, "Bridge south railing post " + i.ToString("00"), new Vector3(x, 0.52f, -1.83f), new Vector3(0.16f, 1.04f, 0.16f), timber, true);
            }
        });
    }

    private static void CreateArea2RootPrefab(string entrance, string paths, string garden, string picnic, string pond, string lamps, string connector)
    {
        GameObject root = new GameObject("EcoParkArea2");
        try
        {
            CreateOwnershipMarker(root.transform);
            GameObject lawn = GameObject.CreatePrimitive(PrimitiveType.Plane);
            lawn.name = "Area 2 landscaped grass 80 x 60";
            lawn.transform.SetParent(root.transform, false);
            lawn.transform.localPosition = new Vector3(ParkGroundWidth * 0.5f, 0, 0);
            lawn.transform.localScale = new Vector3(ParkGroundWidth / 10f, 1, ParkGroundDepth / 10f);
            SetMaterial(lawn, grass);

            AddPrefab(root.transform, entrance, "Entrance Gate", Vector3.zero);
            AddPrefab(root.transform, paths, "Connected Paths", Vector3.zero);
            AddPrefab(root.transform, garden, "Garden", Vector3.zero);
            AddPrefab(root.transform, picnic, "Picnic Area", Vector3.zero);
            AddPrefab(root.transform, pond, "Pond", Vector3.zero);
            AddPrefab(root.transform, lamps, "Park Lamps", Vector3.zero);
            AddPrefab(root.transform, connector, "Area 1 Connection", Vector3.zero);
            AddSortingStation(root.transform);
            AddWasteItems(root.transform);
            AddPerimeter(root.transform);
            root.AddComponent<Area2FallRecovery>();

            SavePrefab(root, RootPrefabPath);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    private static void AddSortingStation(Transform parent)
    {
        AddBox(parent, "Area 2 sorting station pad", new Vector3(63, 0.04f, -7), new Vector3(12, 0.08f, 8), gravel, true);
        AddText(parent, "Area 2 sorting station sign", "AREA 2 SORTING", new Vector3(62.8f, 2.3f, -3.2f), new Vector3(0, -90, 0), 0.14f, Color.white);
        AddFunctionalBin(parent, "Plastic", WasteCategory.Plastic, new Vector3(63f, 0f, -9.15f), plasticBinMaterial, new Color(0.45f, 0.82f, 1f));
        AddFunctionalBin(parent, "Paper", WasteCategory.Paper, new Vector3(63f, 0f, -7f), paperBinMaterial, new Color(1f, 0.88f, 0.45f));
        AddFunctionalBin(parent, "Organic", WasteCategory.Organic, new Vector3(63f, 0f, -4.85f), organicBinMaterial, new Color(0.58f, 0.94f, 0.62f));
    }

    private static void AddFunctionalBin(Transform parent, string label, WasteCategory category, Vector3 position, Material bodyMaterial, Color labelColor)
    {
        GameObject bin = new GameObject("Area 2 " + label + " bin");
        bin.transform.SetParent(parent, false);
        bin.transform.localPosition = position;
        bin.transform.localRotation = Quaternion.identity;
        bin.transform.localScale = Vector3.one;
        BoxCollider collider = bin.AddComponent<BoxCollider>();
        collider.center = new Vector3(0f, 0.72f, 0f);
        collider.size = new Vector3(1.05f, 1.44f, 1.05f);

        AddBox(bin.transform, label + " upright molded bin body", new Vector3(0f, 0.72f, 0f), new Vector3(1.0f, 1.36f, 1.0f), bodyMaterial, false);
        AddBox(bin.transform, label + " reinforced top rim", new Vector3(0f, 1.43f, 0f), new Vector3(1.12f, 0.12f, 1.12f), iron, false);
        AddBox(bin.transform, label + " visible lid opening", new Vector3(0f, 1.501f, 0f), new Vector3(0.54f, 0.025f, 0.62f), stone, false);
        AddBox(bin.transform, label + " front category badge", new Vector3(-0.508f, 1.12f, 0f), new Vector3(0.025f, 0.44f, 0.74f), iron, false);
        AddBox(bin.transform, label + " left grip", new Vector3(0.39f, 1.42f, -0.3f), new Vector3(0.2f, 0.08f, 0.16f), iron, false);
        AddBox(bin.transform, label + " right grip", new Vector3(0.39f, 1.42f, 0.3f), new Vector3(0.2f, 0.08f, 0.16f), iron, false);

        SortingBin sortingBin = bin.AddComponent<SortingBin>();
        sortingBin.acceptsCategory = category;
        sortingBin.area = ParkArea.Area2;
        AddText(parent, "Area 2 " + label + " label", label.ToUpperInvariant(), position + new Vector3(-0.56f, 1.14f, 0), new Vector3(0, -90, 0), 0.11f, labelColor);
    }

    private static void AddWasteItems(Transform parent)
    {
        Vector3[] positions = {
            new Vector3(15,0.05f,-17), new Vector3(20,0.05f,-14), new Vector3(26,0.05f,-21), new Vector3(35,0.05f,-17),
            new Vector3(37,0.05f,-8), new Vector3(46,0.05f,-4), new Vector3(54,0.05f,-10), new Vector3(69,0.05f,-12),
            new Vector3(11,0.05f,-3), new Vector3(30,0.05f,5), new Vector3(39,0.05f,8), new Vector3(57,0.05f,8),
            new Vector3(13,0.05f,8), new Vector3(18,0.05f,16), new Vector3(26,0.05f,25.5f), new Vector3(42,0.05f,24),
            new Vector3(48,0.05f,22), new Vector3(60,0.05f,18), new Vector3(72,0.05f,15), new Vector3(73,0.05f,-23),
            new Vector3(42,0.05f,-23), new Vector3(12,0.05f,26), new Vector3(25,0.05f,-25), new Vector3(50,0.05f,2), new Vector3(68,0.05f,24)
        };
        string[] assets = { "PlasticBottle", "Newspaper", "BananaPeel" };
        for (int i = 0; i < positions.Length; i++)
        {
            string path = "Assets/Prefabs/Waste/" + assets[i % 3] + ".prefab";
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) throw new FileNotFoundException("Waste prefab missing: " + path);
            GameObject item = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            item.name = "Area 2 Waste " + (i + 1).ToString("00") + " - " + assets[i % 3];
            item.transform.SetParent(parent, false);
            item.transform.localPosition = positions[i];
            WasteItem waste = item.GetComponent<WasteItem>();
            if (waste == null) waste = item.AddComponent<WasteItem>();
            waste.category = i % 3 == 0 ? WasteCategory.Plastic : i % 3 == 1 ? WasteCategory.Paper : WasteCategory.Organic;
            waste.area = ParkArea.Area2;
            if (item.GetComponentInChildren<Collider>() == null) AddBoundsCollider(item);
        }
    }

    private static void AddPerimeter(Transform parent)
    {
        // Raised hedge/fence-like barrier colliders leave a 10-unit opening at the west entrance.
        AddBox(parent, "North perimeter hedge barrier", new Vector3(40, 0.9f, 29.2f), new Vector3(80, 1.8f, 1.1f), leafDark, true);
        AddBox(parent, "South perimeter hedge barrier", new Vector3(40, 0.9f, -29.2f), new Vector3(80, 1.8f, 1.1f), leafDark, true);
        AddBox(parent, "East perimeter hedge barrier", new Vector3(79.2f, 0.9f, 0), new Vector3(1.1f, 1.8f, 60), leafDark, true);
        AddBox(parent, "West perimeter north hedge", new Vector3(0.8f, 0.9f, 18.5f), new Vector3(1.1f, 1.8f, 23), leafDark, true);
        AddBox(parent, "West perimeter south hedge", new Vector3(0.8f, 0.9f, -18.5f), new Vector3(1.1f, 1.8f, 23), leafDark, true);
    }

    private static string CreateModule(string name, Action<Transform> populate)
    {
        string path = OutputFolder + "/" + name + ".prefab";
        GameObject root = new GameObject(name);
        try
        {
            CreateOwnershipMarker(root.transform);
            populate(root.transform);
            SavePrefab(root, path);
            return path;
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    private static void SavePrefab(GameObject root, string path)
    {
        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, path);
        if (saved == null) throw new IOException("Unity failed to save prefab " + path);
    }

    private static void CreateOwnershipMarker(Transform parent)
    {
        GameObject marker = new GameObject(MarkerName);
        marker.transform.SetParent(parent, false);
    }

    private static GameObject AddPrefab(Transform parent, string path, string name, Vector3 position)
    {
        GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (asset == null) throw new IOException("Generated module prefab could not be loaded: " + path);
        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(asset);
        if (instance == null) throw new IOException("Unity could not instantiate module prefab: " + path);
        instance.name = name;
        instance.transform.SetParent(parent, false);
        instance.transform.localPosition = position;
        instance.transform.localRotation = Quaternion.identity;
        instance.transform.localScale = Vector3.one;
        return instance;
    }

    private static GameObject AddModel(Transform parent, string path, string name, Vector3 position, Quaternion rotation, Vector3 scale, bool addBoundsCollider)
    {
        GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (asset == null) throw new FileNotFoundException("Existing model asset could not be loaded: " + path);
        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(asset);
        if (instance == null) throw new IOException("Unity could not instantiate model: " + path);
        instance.name = name;
        instance.transform.SetParent(parent, false);
        instance.transform.localPosition = position;
        instance.transform.localRotation = rotation;
        instance.transform.localScale = scale;
        if (addBoundsCollider) AddBoundsCollider(instance);
        return instance;
    }

    private static void AddTree(Transform parent, string path, string name, Vector3 position, Quaternion rotation, float uniformScale)
    {
        GameObject tree = AddModel(parent, path, name, position, rotation, Vector3.one * uniformScale, false);
        CapsuleCollider trunk = tree.AddComponent<CapsuleCollider>();
        trunk.center = new Vector3(0, 1.1f, 0);
        trunk.radius = 0.24f;
        trunk.height = 2.2f;
        trunk.direction = 1;
        PrefabUtility.RecordPrefabInstancePropertyModifications(trunk);
    }

    private static void AddBoundsCollider(GameObject instance)
    {
        Renderer[] renderers = instance.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return;
        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
        Vector3 scale = instance.transform.lossyScale;
        Vector3 inverseScale = new Vector3(
            1f / Mathf.Max(0.0001f, Mathf.Abs(scale.x)),
            1f / Mathf.Max(0.0001f, Mathf.Abs(scale.y)),
            1f / Mathf.Max(0.0001f, Mathf.Abs(scale.z)));
        BoxCollider collider = instance.AddComponent<BoxCollider>();
        collider.center = instance.transform.InverseTransformPoint(bounds.center);
        collider.size = Vector3.Scale(bounds.size, inverseScale);
        PrefabUtility.RecordPrefabInstancePropertyModifications(collider);
    }

    private static void AddLabeledBin(Transform parent, string assetName, string displayName, string category, Vector3 position, Color labelColor)
    {
        AddModel(parent, ModelFolder + assetName, displayName, position, Quaternion.identity, Vector3.one * 100f, true);
        AddBox(parent, displayName + " category plate", position + new Vector3(-0.85f, 1.95f, 0), new Vector3(0.16f, 0.38f, 1.6f), timber, true);
        AddText(parent, displayName + " category label", category, position + new Vector3(-0.96f, 1.9f, 0), new Vector3(0, -90, 0), 0.12f, labelColor);
    }

    private static void AddLamp(Transform parent, string name, Vector3 position)
    {
        GameObject pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        pole.name = name + " post";
        pole.transform.SetParent(parent, false);
        pole.transform.localPosition = position + Vector3.up * 1.8f;
        pole.transform.localScale = new Vector3(0.16f, 1.8f, 0.16f);
        SetMaterial(pole, iron);
        AddBox(parent, name + " housing", position + Vector3.up * 3.55f, new Vector3(0.75f, 0.32f, 0.75f), white, false);
        GameObject globe = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        globe.name = name + " globe";
        globe.transform.SetParent(parent, false);
        globe.transform.localPosition = position + Vector3.up * 3.34f;
        globe.transform.localScale = Vector3.one * 0.4f;
        SetMaterial(globe, white);
        RemoveCollider(globe);
    }

    private static GameObject AddBox(Transform parent, string name, Vector3 position, Vector3 size, Material material, bool keepCollider)
    {
        GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = name;
        box.transform.SetParent(parent, false);
        box.transform.localPosition = position;
        box.transform.localScale = size;
        SetMaterial(box, material);
        if (!keepCollider) RemoveCollider(box);
        return box;
    }

    private static void AddText(Transform parent, string name, string text, Vector3 position, Vector3 rotation, float characterSize, Color color)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = position;
        obj.transform.localEulerAngles = rotation;
        TextMesh textMesh = obj.AddComponent<TextMesh>();
        textMesh.text = text;
        textMesh.font = signFont;
        textMesh.fontSize = 72;
        textMesh.characterSize = characterSize;
        textMesh.anchor = TextAnchor.MiddleCenter;
        textMesh.alignment = TextAlignment.Center;
        textMesh.color = color;
        MeshRenderer renderer = obj.GetComponent<MeshRenderer>();
        if (renderer != null && signFont != null) renderer.sharedMaterial = signFont.material;
    }

    private static void SetMaterial(GameObject obj, Material material)
    {
        Renderer renderer = obj.GetComponent<Renderer>();
        if (renderer != null && material != null) renderer.sharedMaterial = material;
    }

    private static void RemoveCollider(GameObject obj)
    {
        Collider collider = obj.GetComponent<Collider>();
        if (collider != null) UnityEngine.Object.DestroyImmediate(collider);
    }

    private static T Load<T>(string path) where T : UnityEngine.Object
    {
        T asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset == null) throw new FileNotFoundException("Required asset could not be loaded: " + path);
        return asset;
    }
}
