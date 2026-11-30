using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Adds scene-only Area 2 park details to the repaired Level 1 scene.
/// Existing Area 2 prefab contents and gameplay objects are not rewritten.
/// </summary>
public static class EcoCleanArea2EnvironmentEnhancer
{
    private const string ScenePath = "Assets/Scenes/Recovery/Gameplay_Level1_Repaired.unity";
    private const string EcoParkPrefabPath = "Assets/Prefabs/Environment/EcoPark.prefab";
    private const string Area2PrefabPath = "Assets/Prefabs/Environment/Area2/EcoParkArea2.prefab";
    private const string FinalRootName = "Area2EnvironmentEnhancements";
    private const string StagingRootName = "E2__EnvironmentEnhancements_Staging";
    private const string MarkerName = "__EcoCleanArea2EnvironmentEnhancement_v1";
    private const string ModelFolder = "Assets/Models/Environment/Support/";
    private const string TreeFolder = ModelFolder + "ThirdParty/Palmov Island/Low Poly Environment Park/Models/Trees/";
    private const string BenchFolder = ModelFolder + "ThirdParty/Palmov Island/Low Poly Environment Park/Models/Environment/";
    private const string MaterialFolder = ModelFolder + "Materials/";
    private const string DecorationPrefix = "E2_Deco_";
    private const long EntranceBoundaryColliderFileId = 7067841052120302014L;

    private static Material wood;
    private static Material iron;
    private static Material stone;
    private static Material leaf;
    private static Material blue;
    private static Material yellow;
    private static Material green;
    private static Font signFont;

    [MenuItem("Tools/EcoClean/Enhance Repaired Area 2 Park", priority = 230)]
    public static void EnhanceRepairedArea2()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Area 2 enhancement stopped", "Stop Play Mode before enhancing Area 2. No scene was changed.", "OK");
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || scene.path != ScenePath)
        {
            EditorUtility.DisplayDialog("Wrong scene", "Make Gameplay_Level1_Repaired.unity the active scene. No scene was changed.", "OK");
            return;
        }
        if (scene.isDirty)
        {
            EditorUtility.DisplayDialog("Scene has unsaved changes", "Save or preserve the current scene changes before running this tool. No scene was changed.", "OK");
            return;
        }

        GameObject area2 = FindRoot(scene, "EcoParkArea2");
        if (area2 == null || AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(area2)) != Area2PrefabPath)
        {
            EditorUtility.DisplayDialog("Area 2 root is missing", "The repaired scene must contain the EcoParkArea2 prefab instance. No scene was changed.", "OK");
            return;
        }

        GameObject ecoPark = FindRoot(scene, "EcoPark");
        BoxCollider boundary = FindEntranceBoundary(ecoPark);
        if (boundary == null || boundary.enabled)
        {
            EditorUtility.DisplayDialog("Entrance fix check failed", "The repaired scene no longer has the disabled EcoPark Invisible boundary BoxCollider override. No scene was changed.", "OK");
            return;
        }

        string baseline = ValidateGameplay(scene);
        if (baseline == null)
        {
            EditorUtility.DisplayDialog("Gameplay validation failed", "The repaired scene does not match its approved counts or core references. No scene was changed. See the Console for details.", "OK");
            return;
        }

        Transform existing = area2.transform.Find(FinalRootName);
        if (existing != null && FindDirectChild(existing, MarkerName) == null)
        {
            EditorUtility.DisplayDialog("Existing content needs review", "An object named " + FinalRootName + " exists without this tool's marker. It was left untouched.", "OK");
            return;
        }
        if (area2.transform.Find(StagingRootName) != null)
        {
            EditorUtility.DisplayDialog("Staging object found", "A previous staging object exists under Area 2. It was left untouched for inspection.", "OK");
            return;
        }

        try
        {
            LoadAssets();
            GameObject staging = new GameObject(StagingRootName);
            staging.transform.SetParent(area2.transform, false);
            bool sceneSaved = false;
            try
            {
                AddMarker(staging.transform);
                BuildDecorations(staging.transform);
                ValidateDecorationPack(staging);

                string stagedValidation = ValidateGameplay(scene);
                if (stagedValidation == null || baseline != stagedValidation)
                    throw new InvalidOperationException("Gameplay inventory changed while staging decorations. The scene was not saved.");

                if (existing != null) Undo.DestroyObjectImmediate(existing.gameObject);
                staging.name = FinalRootName;
                EditorSceneManager.MarkSceneDirty(scene);

                string after = ValidateGameplay(scene);
                if (after == null || baseline != after)
                    throw new InvalidOperationException("Gameplay inventory changed while adding decorations. The scene was not saved.");

                if (!EditorSceneManager.SaveScene(scene))
                    throw new InvalidOperationException("Unity could not save the repaired scene.");
                sceneSaved = true;

                string savedValidation = ValidateGameplay(scene);
                if (savedValidation == null || baseline != savedValidation || scene.isDirty)
                    throw new InvalidOperationException("The saved scene failed its post-save gameplay inventory check.");

                Debug.Log("Area 2 environment enhancement saved to " + ScenePath + ". Added: 7 varied trees; 14 shrubs; 6 flower clusters; 5 grass clumps; 4 small shoreline/garden rocks; 3 benches; 3 lamp posts; 1 open-sided collection shelter; 1 main collection sign; 3 category signboards; 2 subtle smell particle effects. Existing waste, bins, gate, bridge, progress systems and the disabled entrance boundary were verified unchanged. " + savedValidation, area2);
                EditorUtility.DisplayDialog("Area 2 park enhanced", "Added the park landscaping, seating, lamps, shelter, physical collection signs and subtle smell effects. Existing gameplay counts and the entrance collider fix passed validation. The repaired scene was saved.", "OK");
            }
            catch
            {
                if (!sceneSaved && staging != null) Undo.DestroyObjectImmediate(staging);
                throw;
            }
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            EditorUtility.DisplayDialog("Area 2 enhancement failed", exception.Message + "\n\nSee the Console for details. The pre-enhancement scene backup remains available in recovery-backups.", "OK");
        }
    }

    [MenuItem("Tools/EcoClean/Enhance Repaired Area 2 Park", true)]
    private static bool ValidateMenu()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }

    private static void LoadAssets()
    {
        wood = Load<Material>(MaterialFolder + "wood.mat");
        iron = Load<Material>(MaterialFolder + "iron.mat");
        stone = Load<Material>(MaterialFolder + "stone.mat");
        leaf = Load<Material>(MaterialFolder + "leaf.mat");
        blue = Load<Material>("Assets/Prefabs/Environment/Area2/PlasticBinBlue.mat");
        yellow = Load<Material>("Assets/Prefabs/Environment/Area2/PaperBinYellow.mat");
        green = Load<Material>("Assets/Prefabs/Environment/Area2/OrganicBinGreen.mat");
        signFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (signFont == null) throw new InvalidOperationException("Unity's built-in LegacyRuntime.ttf font is unavailable.");
    }

    private static void BuildDecorations(Transform parent)
    {
        AddTree(parent, TreeFolder + "tree oak.fbx", "Northwest Oak", new Vector3(5f, 0.02f, 22f), 1.55f, 27f);
        AddTree(parent, TreeFolder + "deciduous tree.fbx", "North Meadow Deciduous", new Vector3(31f, 0.02f, 27f), 1.45f, -18f);
        AddTree(parent, TreeFolder + "spherical tree.fbx", "Northeast Spherical", new Vector3(59f, 0.02f, 28f), 1.35f, 42f);
        AddTree(parent, TreeFolder + "tree oak.fbx", "East Meadow Oak", new Vector3(75f, 0.02f, 26f), 1.55f, -34f);
        AddTree(parent, TreeFolder + "deciduous tree.fbx", "Southwest Deciduous", new Vector3(4f, 0.02f, -24f), 1.4f, 16f);
        AddTree(parent, TreeFolder + "spherical tree.fbx", "South Promenade Spherical", new Vector3(32f, 0.02f, -27f), 1.35f, 80f);
        AddTree(parent, TreeFolder + "tree oak.fbx", "Southeast Oak", new Vector3(63f, 0.02f, -26f), 1.5f, 130f);

        AddShrub(parent, "Northwest edge cluster 1", new Vector3(4f, 0.02f, 14f), 76f, false);
        AddShrub(parent, "Northwest edge cluster 2", new Vector3(4.5f, 0.02f, 18f), 58f, true);
        AddShrub(parent, "North grove understory", new Vector3(9f, 0.02f, 22f), 62f, false);
        AddShrub(parent, "North garden edge 1", new Vector3(33f, 0.02f, 27.7f), 60f, true);
        AddShrub(parent, "North garden edge 2", new Vector3(37f, 0.02f, 27.8f), 66f, false);
        AddShrub(parent, "North east grove", new Vector3(56f, 0.02f, 27.5f), 60f, true);
        AddShrub(parent, "East garden edge", new Vector3(73.5f, 0.02f, 20f), 64f, false);
        AddShrub(parent, "Southwest edge cluster 1", new Vector3(4f, 0.02f, -14f), 70f, true);
        AddShrub(parent, "Southwest edge cluster 2", new Vector3(8f, 0.02f, -23f), 58f, false);
        AddShrub(parent, "South grove understory", new Vector3(19f, 0.02f, -27f), 62f, true);
        AddShrub(parent, "South lawn edge 1", new Vector3(52f, 0.02f, -27f), 68f, false);
        AddShrub(parent, "South lawn edge 2", new Vector3(64f, 0.02f, -27f), 60f, true);
        AddShrub(parent, "East service border", new Vector3(75f, 0.02f, -18f), 66f, false);
        AddShrub(parent, "East promenade border", new Vector3(75f, 0.02f, 5f), 60f, true);
        AddShrub(parent, "Pond west border", new Vector3(32.3f, 0.02f, 13f), 56f, false);

        AddFlower(parent, "West garden flower island", new Vector3(8f, 0.05f, 9f), 74f, 10f);
        AddFlower(parent, "Promenade flower island", new Vector3(22f, 0.05f, 8.4f), 70f, -18f);
        AddFlower(parent, "Picnic edge flowers", new Vector3(32f, 0.05f, -12f), 68f, 25f);
        AddFlower(parent, "South meadow flowers", new Vector3(49f, 0.05f, -26f), 70f, 55f);
        AddFlower(parent, "Pond east flower patch", new Vector3(52f, 0.05f, 20f), 72f, -25f);
        AddFlower(parent, "North meadow flower patch", new Vector3(41f, 0.05f, 27f), 64f, 12f);

        AddGrass(parent, "Northwest grass", new Vector3(2.6f, 0.02f, 5.5f), 0.72f, 12f);
        AddGrass(parent, "West picnic grass", new Vector3(3.2f, 0.02f, -9f), 0.82f, 80f);
        AddGrass(parent, "North meadow grass", new Vector3(28f, 0.02f, 27.8f), 0.72f, -35f);
        AddGrass(parent, "East meadow grass", new Vector3(57f, 0.02f, 28f), 0.78f, 36f);
        AddGrass(parent, "Southeast grass", new Vector3(70f, 0.02f, -27f), 0.82f, 5f);

        AddRock(parent, "Pond west shoreline rock", new Vector3(32.1f, 0.18f, 13.2f), new Vector3(0.72f, 0.42f, 0.78f));
        AddRock(parent, "Pond east shoreline rock", new Vector3(51.3f, 0.16f, 14.1f), new Vector3(0.68f, 0.38f, 0.72f));
        AddRock(parent, "South garden stone", new Vector3(35f, 0.14f, -22f), new Vector3(0.62f, 0.32f, 0.54f));
        AddRock(parent, "West garden stone", new Vector3(8f, 0.15f, -21f), new Vector3(0.56f, 0.34f, 0.62f));
        AddLilyPad(parent, "Pond lily pad south west", new Vector3(40.2f, 0.035f, 11.3f), 0.58f);
        AddLilyPad(parent, "Pond lily pad east north", new Vector3(48f, 0.035f, 15.2f), 0.5f);

        AddBench(parent, "West promenade bench", new Vector3(8f, 0.03f, 5.2f), 90f);
        AddBench(parent, "Central promenade bench", new Vector3(44f, 0.03f, 5.2f), 90f);
        AddBench(parent, "East promenade bench", new Vector3(72f, 0.03f, 5.2f), 90f);
        AddLamp(parent, "Northwest promenade lamp", new Vector3(17f, 0f, 5.1f));
        AddLamp(parent, "Pond approach lamp", new Vector3(53f, 0f, 5.1f));
        AddLamp(parent, "East promenade lamp", new Vector3(67f, 0f, 5.1f));

        AddCollectionShelter(parent);
        AddSmellEffect(parent, "Picnic waste smell", new Vector3(31f, 0.55f, -11.5f), new Color(0.42f, 0.78f, 0.28f, 0.42f));
        AddSmellEffect(parent, "East meadow waste smell", new Vector3(67f, 0.55f, 13f), new Color(0.36f, 0.68f, 0.26f, 0.38f));
    }

    private static void AddCollectionShelter(Transform parent)
    {
        AddBox(parent, "Collection shelter roof", new Vector3(63f, 3.12f, -7f), new Vector3(9.5f, 0.24f, 8.25f), wood, true);
        AddBox(parent, "Collection shelter rear north post", new Vector3(67f, 1.52f, -10.65f), new Vector3(0.24f, 3.05f, 0.24f), wood, true);
        AddBox(parent, "Collection shelter rear south post", new Vector3(67f, 1.52f, -3.35f), new Vector3(0.24f, 3.05f, 0.24f), wood, true);
        AddBox(parent, "Collection shelter back rail", new Vector3(67f, 2.45f, -7f), new Vector3(0.16f, 0.18f, 7.0f), iron, true);

        AddBox(parent, "Main collection signboard", new Vector3(68.15f, 2.18f, -7f), new Vector3(0.18f, 1.16f, 7.2f), wood, true);
        AddBox(parent, "Main collection sign upper trim", new Vector3(68.15f, 2.81f, -7f), new Vector3(0.24f, 0.12f, 7.45f), iron, true);
        AddText(parent, "Main collection sign text", "WASTE COLLECTION POINT", new Vector3(68.04f, 2.17f, -7f), new Vector3(0f, -90f, 0f), 0.18f, Color.white);

        AddCategoryBoard(parent, "Plastic", "PLASTIC", new Vector3(62.27f, 1.92f, -9.15f), blue);
        AddCategoryBoard(parent, "Paper", "PAPER", new Vector3(62.27f, 1.92f, -7f), yellow);
        AddCategoryBoard(parent, "Organic", "ORGANIC", new Vector3(62.27f, 1.92f, -4.85f), green);
    }

    private static void AddCategoryBoard(Transform parent, string name, string label, Vector3 position, Material iconMaterial)
    {
        AddBox(parent, name + " physical category board", position, new Vector3(0.14f, 0.48f, 1.72f), wood, true);
        AddBox(parent, name + " sign icon", position + new Vector3(-0.085f, 0f, 0.64f), new Vector3(0.035f, 0.22f, 0.22f), iconMaterial, false);
        AddText(parent, name + " sign lettering", label, position + new Vector3(-0.09f, 0f, -0.18f), new Vector3(0f, -90f, 0f), 0.14f, Color.white);
    }

    private static void AddTree(Transform parent, string path, string label, Vector3 position, float scale, float yaw)
    {
        GameObject tree = AddModel(parent, path, label, position, Quaternion.Euler(0f, yaw, 0f), Vector3.one * scale);
        tree.name = DecorationPrefix + "Tree_" + label;
        CapsuleCollider trunk = tree.AddComponent<CapsuleCollider>();
        trunk.center = new Vector3(0f, 1.1f, 0f);
        trunk.radius = 0.23f;
        trunk.height = 2.15f;
        trunk.direction = 1;
    }

    private static void AddShrub(Transform parent, string label, Vector3 position, float scale, bool light)
    {
        string path = ModelFolder + "Models/" + (light ? "BushLight.fbx" : "Bush.fbx");
        GameObject shrub = AddModel(parent, path, label, position, Quaternion.Euler(0f, (scale * 7f) % 360f, 0f), Vector3.one * scale);
        shrub.name = DecorationPrefix + "Shrub_" + label;
    }

    private static void AddFlower(Transform parent, string label, Vector3 position, float scale, float yaw)
    {
        GameObject flower = AddModel(parent, ModelFolder + "Models/Flower.fbx", label, position, Quaternion.Euler(0f, yaw, 0f), Vector3.one * scale);
        flower.name = DecorationPrefix + "Flowers_" + label;
    }

    private static void AddGrass(Transform parent, string label, Vector3 position, float scale, float yaw)
    {
        string path = ModelFolder + "ThirdParty/Palmov Island/Low Poly Environment Park/Models/Grass/grass 1.fbx";
        GameObject grass = AddModel(parent, path, label, position, Quaternion.Euler(0f, yaw, 0f), Vector3.one * scale);
        grass.name = DecorationPrefix + "Grass_" + label;
    }

    private static void AddRock(Transform parent, string label, Vector3 position, Vector3 size)
    {
        GameObject rock = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        rock.name = DecorationPrefix + label;
        rock.transform.SetParent(parent, false);
        rock.transform.localPosition = position;
        rock.transform.localScale = size;
        rock.GetComponent<Renderer>().sharedMaterial = stone;
        SphereCollider collider = rock.GetComponent<SphereCollider>();
        collider.center = new Vector3(0f, 0.18f, 0f);
        collider.radius = 0.42f;
    }

    private static void AddLilyPad(Transform parent, string label, Vector3 position, float scale)
    {
        GameObject pad = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        pad.name = DecorationPrefix + label;
        pad.transform.SetParent(parent, false);
        pad.transform.localPosition = position;
        pad.transform.localScale = new Vector3(scale, 0.025f, scale * 0.72f);
        pad.GetComponent<Renderer>().sharedMaterial = leaf;
        Collider collider = pad.GetComponent<Collider>();
        if (collider != null) UnityEngine.Object.DestroyImmediate(collider);
    }

    private static void AddBench(Transform parent, string label, Vector3 position, float yaw)
    {
        GameObject bench = AddModel(parent, BenchFolder + "bench 1.fbx", label, position, Quaternion.Euler(0f, yaw, 0f), Vector3.one);
        bench.name = DecorationPrefix + "Bench_" + label;
        AddBoundsCollider(bench);
    }

    private static void AddLamp(Transform parent, string label, Vector3 position)
    {
        GameObject pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        pole.name = DecorationPrefix + "LampPost_" + label;
        pole.transform.SetParent(parent, false);
        pole.transform.localPosition = position + Vector3.up * 1.8f;
        pole.transform.localScale = new Vector3(0.14f, 1.8f, 0.14f);
        pole.GetComponent<Renderer>().sharedMaterial = iron;

        GameObject housing = AddBox(parent, "Lamp housing " + label, position + Vector3.up * 3.52f, new Vector3(0.72f, 0.28f, 0.72f), wood, false);
        GameObject globe = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        globe.name = DecorationPrefix + "LampGlobe_" + label;
        globe.transform.SetParent(parent, false);
        globe.transform.localPosition = position + Vector3.up * 3.32f;
        globe.transform.localScale = Vector3.one * 0.38f;
        globe.GetComponent<Renderer>().sharedMaterial = Load<Material>(MaterialFolder + "white.mat");
        UnityEngine.Object.DestroyImmediate(globe.GetComponent<Collider>());

        GameObject glow = new GameObject(DecorationPrefix + "LampLight_" + label);
        glow.transform.SetParent(parent, false);
        glow.transform.localPosition = position + Vector3.up * 3.3f;
        Light light = glow.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(1f, 0.78f, 0.48f, 1f);
        light.intensity = 0.48f;
        light.range = 8f;
        light.shadows = LightShadows.None;
    }

    private static void AddSmellEffect(Transform parent, string label, Vector3 position, Color color)
    {
        GameObject effect = new GameObject(DecorationPrefix + "SmellParticles_" + label);
        effect.transform.SetParent(parent, false);
        effect.transform.localPosition = position;
        ParticleSystem particles = effect.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = particles.main;
        main.loop = true;
        main.playOnAwake = true;
        main.duration = 4f;
        main.maxParticles = 18;
        main.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 3.2f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.16f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.12f);
        main.startColor = color;
        main.gravityModifier = 0f;

        ParticleSystem.EmissionModule emission = particles.emission;
        emission.rateOverTime = 2.2f;
        ParticleSystem.ShapeModule shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.22f;
        ParticleSystem.VelocityOverLifetimeModule velocity = particles.velocityOverLifetime;
        velocity.enabled = true;
        velocity.y = new ParticleSystem.MinMaxCurve(0.12f, 0.22f);
        ParticleSystem.NoiseModule noise = particles.noise;
        noise.enabled = true;
        noise.strength = 0.08f;
        noise.frequency = 0.35f;
        ParticleSystemRenderer renderer = effect.GetComponent<ParticleSystemRenderer>();
        if (renderer != null) renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    private static GameObject AddBox(Transform parent, string label, Vector3 position, Vector3 size, Material material, bool collider)
    {
        GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = DecorationPrefix + label;
        box.transform.SetParent(parent, false);
        box.transform.localPosition = position;
        box.transform.localScale = size;
        Renderer renderer = box.GetComponent<Renderer>();
        if (renderer != null) renderer.sharedMaterial = material;
        if (!collider)
        {
            Collider existing = box.GetComponent<Collider>();
            if (existing != null) UnityEngine.Object.DestroyImmediate(existing);
        }
        return box;
    }

    private static void AddText(Transform parent, string label, string value, Vector3 position, Vector3 rotation, float characterSize, Color color)
    {
        GameObject textObject = new GameObject(DecorationPrefix + label);
        textObject.transform.SetParent(parent, false);
        textObject.transform.localPosition = position;
        textObject.transform.localEulerAngles = rotation;
        TextMesh text = textObject.AddComponent<TextMesh>();
        text.text = value;
        text.font = signFont;
        text.fontSize = 72;
        text.characterSize = characterSize;
        text.anchor = TextAnchor.MiddleCenter;
        text.alignment = TextAlignment.Center;
        text.color = color;
        MeshRenderer renderer = textObject.GetComponent<MeshRenderer>();
        if (renderer != null) renderer.sharedMaterial = signFont.material;
    }

    private static GameObject AddModel(Transform parent, string path, string label, Vector3 position, Quaternion rotation, Vector3 scale)
    {
        GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (modelAsset == null) throw new InvalidOperationException("Required Area 2 decoration asset is missing: " + path);
        GameObject instance = PrefabUtility.InstantiatePrefab(modelAsset) as GameObject;
        if (instance == null) throw new InvalidOperationException("Unity could not instantiate decoration asset: " + path);
        instance.name = DecorationPrefix + label;
        instance.transform.SetParent(parent, false);
        instance.transform.localPosition = position;
        instance.transform.localRotation = rotation;
        instance.transform.localScale = scale;
        return instance;
    }

    private static void AddBoundsCollider(GameObject instance)
    {
        Renderer[] renderers = instance.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) return;
        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
        Vector3 scale = instance.transform.lossyScale;
        Vector3 inverseScale = new Vector3(1f / Mathf.Max(0.0001f, Mathf.Abs(scale.x)), 1f / Mathf.Max(0.0001f, Mathf.Abs(scale.y)), 1f / Mathf.Max(0.0001f, Mathf.Abs(scale.z)));
        BoxCollider collider = instance.AddComponent<BoxCollider>();
        collider.center = instance.transform.InverseTransformPoint(bounds.center);
        collider.size = Vector3.Scale(bounds.size, inverseScale);
    }

    private static void AddMarker(Transform parent)
    {
        GameObject marker = new GameObject(MarkerName);
        marker.transform.SetParent(parent, false);
    }

    private static void ValidateDecorationPack(GameObject root)
    {
        if (FindDirectChild(root.transform, MarkerName) == null)
            throw new InvalidOperationException("Area 2 decoration marker was not created.");
        if (root.GetComponentsInChildren<WasteItem>(true).Length != 0 || root.GetComponentsInChildren<SortingBin>(true).Length != 0)
            throw new InvalidOperationException("Decorative objects must not add WasteItem or SortingBin components.");

        HashSet<string> labels = new HashSet<string>(root.GetComponentsInChildren<TextMesh>(true).Select(text => text.text));
        if (!labels.Contains("WASTE COLLECTION POINT") || !labels.Contains("PLASTIC") || !labels.Contains("PAPER") || !labels.Contains("ORGANIC"))
            throw new InvalidOperationException("The physical collection signs are missing one or more required labels.");

        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
        {
            if (child == root.transform || child.name == MarkerName || !child.name.StartsWith(DecorationPrefix, StringComparison.Ordinal)) continue;
            Component[] components = child.GetComponents<Component>();
            if (components.Any(component => component == null))
                throw new InvalidOperationException("A generated decoration has a missing component: " + child.name);
        }
    }

    private static string ValidateGameplay(Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Component component in root.GetComponentsInChildren<Component>(true))
            {
                if (component == null)
                {
                    Debug.LogError("Area 2 enhancement refused: the repaired scene already contains a missing script component under " + root.name + ".");
                    return null;
                }
            }
        }

        List<WasteItem> items = GetComponents<WasteItem>(scene).Where(IsActive).ToList();
        int a1P = items.Count(item => item.area == ParkArea.Area1 && item.category == WasteCategory.Plastic);
        int a1R = items.Count(item => item.area == ParkArea.Area1 && item.category == WasteCategory.Paper);
        int a1O = items.Count(item => item.area == ParkArea.Area1 && item.category == WasteCategory.Organic);
        int a2P = items.Count(item => item.area == ParkArea.Area2 && item.category == WasteCategory.Plastic);
        int a2R = items.Count(item => item.area == ParkArea.Area2 && item.category == WasteCategory.Paper);
        int a2O = items.Count(item => item.area == ParkArea.Area2 && item.category == WasteCategory.Organic);
        if (a1P != 8 || a1R != 13 || a1O != 2 || a2P != 9 || a2R != 8 || a2O != 8)
        {
            Debug.LogError("Area 2 enhancement refused. Expected Area 1=23 (8 plastic,13 paper,2 organic) and Area 2=25 (9 plastic,8 paper,8 organic); found Area 1=" + a1P + "/" + a1R + "/" + a1O + " and Area 2=" + a2P + "/" + a2R + "/" + a2O + ".");
            return null;
        }

        List<SortingManager> managers = GetComponents<SortingManager>(scene).Where(IsActive).ToList();
        List<PlayerMovement> players = GetComponents<PlayerMovement>(scene).Where(IsActive).ToList();
        List<Camera> cameras = GetComponents<Camera>(scene).Where(camera => IsActive(camera) && camera.CompareTag("MainCamera")).ToList();
        List<Area2EntranceGate> gates = GetComponents<Area2EntranceGate>(scene).Where(IsActive).ToList();
        List<Area2FallRecovery> recoveries = GetComponents<Area2FallRecovery>(scene).Where(IsActive).ToList();
        List<SortingBin> area2Bins = GetComponents<SortingBin>(scene).Where(bin => IsActive(bin) && bin.area == ParkArea.Area2).ToList();
        if (managers.Count != 1 || players.Count != 1 || cameras.Count != 1 || gates.Count != 1 || recoveries.Count != 1 || area2Bins.Count != 3 || area2Bins.Select(bin => bin.acceptsCategory).Distinct().Count() != 3)
        {
            Debug.LogError("Area 2 enhancement refused. Core references are not unique: managers=" + managers.Count + ", players=" + players.Count + ", main cameras=" + cameras.Count + ", gates=" + gates.Count + ", fall recoveries=" + recoveries.Count + ", Area 2 bins=" + area2Bins.Count + ".");
            return null;
        }

        GameObject park = FindRoot(scene, "EcoPark");
        BoxCollider boundary = FindEntranceBoundary(park);
        if (boundary == null || boundary.enabled)
        {
            Debug.LogError("Area 2 enhancement refused: repaired scene's Invisible boundary collider is missing or enabled.");
            return null;
        }

        return "WasteItems Area 1=23 (Plastic 8, Paper 13, Organic 2), Area 2=25 (Plastic 9, Paper 8, Organic 8); Area 2 SortingBins=3; SortingManager=1; PlayerMovement=1; Main Camera=1; Area2EntranceGate=1; Area2FallRecovery=1; Invisible boundary BoxCollider=disabled.";
    }

    private static bool IsActive(Component component)
    {
        if (component == null || !component.gameObject.activeInHierarchy) return false;
        Behaviour behaviour = component as Behaviour;
        return behaviour == null || behaviour.isActiveAndEnabled;
    }

    private static List<T> GetComponents<T>(Scene scene) where T : Component
    {
        List<T> found = new List<T>();
        if (!scene.IsValid() || !scene.isLoaded) return found;
        foreach (GameObject root in scene.GetRootGameObjects()) found.AddRange(root.GetComponentsInChildren<T>(true));
        return found;
    }

    private static GameObject FindRoot(Scene scene, string name)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            if (root.name == name) return root;
        return null;
    }

    private static Transform FindDescendant(Transform root, string name)
    {
        if (root == null) return null;
        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            if (child != root && child.name == name) return child;
        return null;
    }

    private static BoxCollider FindEntranceBoundary(GameObject ecoPark)
    {
        if (ecoPark == null) return null;
        string parkGuid = AssetDatabase.AssetPathToGUID(EcoParkPrefabPath);
        foreach (BoxCollider collider in ecoPark.GetComponentsInChildren<BoxCollider>(true))
        {
            UnityEngine.Object source = PrefabUtility.GetCorrespondingObjectFromSource(collider);
            string sourceGuid;
            long sourceFileId;
            if (source != null && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(source, out sourceGuid, out sourceFileId) &&
                sourceGuid == parkGuid && sourceFileId == EntranceBoundaryColliderFileId)
                return collider;
        }
        return null;
    }

    private static Transform FindDirectChild(Transform root, string name)
    {
        for (int i = 0; i < root.childCount; i++)
            if (root.GetChild(i).name == name) return root.GetChild(i);
        return null;
    }

    private static Material Load<T>(string path) where T : UnityEngine.Object
    {
        T asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset == null) throw new InvalidOperationException("Required Area 2 enhancement asset is missing: " + path);
        return asset as Material;
    }
}
