using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace EcoClean.Environment.Enhanced.EditorTools
{
    // Builds EcoParkLevel.prefab from the original Level 1 scene: both park areas are nested inside it, every visible
    // piece is replaced by its Blender model at the same place, and the park life is added.
    // Start from the untouched scene (git checkout of the .unity file); running it twice on one scene is refused.
    // Objects with colliders, scripts, sounds or names that other code looks up stay; only their old renderer is switched off.
    internal static class ParkLevelBuilder
    {
        private const string ScenePath = "Assets/Scenes/Recovery/Gameplay_Level1_Repaired.unity";
        private const string PrefabPath = "Assets/Prefabs/Environment/EcoParkLevel.prefab";
        private const string Models = "Assets/EnvironmentEnhanced/Level1_Park/Models/";
        private const string Shared = CharacterSetup.Shared;
        private const string Navigation = "Assets/EnvironmentEnhanced/Level1_Park/Navigation/";
        private const int IgnoreRaycast = 2;

        // Looked up by name in gameplay or park code, so these objects must survive even without a collider.
        private static readonly HashSet<string> Keep = new HashSet<string>
        {
            "Circular walking path", "Fountain", "Welcome sign board", "Garden sign plate", "GateBarrier", "E2_Deco_Collection shelter roof",
        };

        private static Transform root, ground, trees, plants, props, water, sky, loose, life;
        private static Transform park1, park2;
        private static readonly List<string> report = new List<string>();

        [MenuItem("Tools/EcoClean Enhanced/Build Park Level (from the original scene)")]
        internal static void Build()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath);
            GameObject[] roots = scene.GetRootGameObjects();
            park1 = roots.FirstOrDefault(g => g.name == "EcoPark")?.transform;
            park2 = roots.FirstOrDefault(g => g.name == "EcoParkArea2")?.transform;
            if (park1 == null || park2 == null) throw new System.InvalidOperationException("The scene is already built. Restore the original scene first.");
            report.Clear();

            root = new GameObject("EcoParkLevel").transform;
            park1.SetParent(root, true);
            park2.SetParent(root, true);
            Transform scenery = Group("Enhanced scenery", root);
            ground = Group("Ground and paths", scenery);
            trees = Group("Trees", scenery);
            plants = Group("Plants", scenery);
            props = Group("Furniture and structures", scenery);
            water = Group("Water", scenery);
            sky = Group("Sky and horizon", scenery);
            loose = Group("Loose grass", scenery);

            Ground();
            Area1();
            Area2();
            BlockBuiltGround();
            Repeated();
            foreach (GameObject g in blockers) Object.DestroyImmediate(g);
            RetireOldVisuals();
            WalkableGround nav1 = Navigate("L1_Area1_Ground", new Bounds(new Vector3(-1.24f, 0f, 1.46f), new Vector3(52f, 10f, 52f)));
            WalkableGround nav2 = Navigate("L1_Area2_Ground", new Bounds(new Vector3(65.8f, 0f, 0.54f), new Vector3(82f, 10f, 62f)));
            Life(nav1, nav2);
            LevelTools.Signs(root, "Level2_Beach/Models/L2_Sign_Helper", false, LevelTools.ParkHelper);
            Set(root.gameObject.AddComponent<SolidSignText>(), ("material", AssetDatabase.LoadAssetAtPath<Material>(Shared + "Materials/M_Env_SignText.mat")));

            PrefabUtility.SaveAsPrefabAssetAndConnect(root.gameObject, PrefabPath, InteractionMode.AutomatedAction);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("Park level built.\n" + string.Join("\n", report));
        }

        // ------------------------------------------------------------------ helpers

        private static Transform Group(string name, Transform parent)
        {
            Transform t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        private static GameObject Load(string path)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null) throw new System.IO.FileNotFoundException(path);
            return asset;
        }

        private static GameObject Place(string model, Transform parent, Vector3 position, float yaw = 0f, float scale = 1f, bool still = true, bool shadows = true)
        {
            var g = (GameObject)PrefabUtility.InstantiatePrefab(Load(Models + model + ".fbx"), parent);
            g.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            g.transform.localScale = Vector3.one * scale;
            foreach (Transform t in g.GetComponentsInChildren<Transform>())
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, still ? StaticEditorFlags.BatchingStatic | StaticEditorFlags.ReflectionProbeStatic : 0);
            if (!shadows) foreach (Renderer r in g.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g;
        }

        // Full model close up, then the light model, then the light model without a cast shadow, and nothing when it is
        // only a few pixels high. All limits are shares of the screen height; plain = 0 keeps the shadow to the end.
        private static void Detail(GameObject g, float near, float gone, float plain = 0f)
        {
            Renderer[] all = g.GetComponentsInChildren<Renderer>();
            Renderer[] far = all.Where(r => r.name.EndsWith("_LOD1")).ToArray();
            Renderer[] close = all.Except(far).ToArray();
            LODGroup lod = g.GetComponent<LODGroup>();
            if (lod == null) lod = g.AddComponent<LODGroup>();
            near *= CharacterSetup.DetailBias;
            gone *= CharacterSetup.DetailBias;
            plain *= CharacterSetup.DetailBias;
            var levels = new List<LOD>();
            if (far.Length == 0) levels.Add(new LOD(gone, close));
            else
            {
                levels.Add(new LOD(near, close));
                if (plain > 0f) levels.Add(new LOD(plain, far));
                levels.Add(new LOD(gone, plain > 0f ? far.Select(Shadowless).ToArray() : far));
            }
            lod.SetLODs(levels.ToArray());
            lod.RecalculateBounds();
        }

        private static Renderer Shadowless(Renderer original)
        {
            var copy = new GameObject(original.name + "_Plain", typeof(MeshFilter), typeof(MeshRenderer));
            copy.transform.SetParent(original.transform, false);
            copy.GetComponent<MeshFilter>().sharedMesh = original.GetComponent<MeshFilter>().sharedMesh;
            var renderer = copy.GetComponent<MeshRenderer>();
            renderer.sharedMaterials = original.sharedMaterials;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            GameObjectUtility.SetStaticEditorFlags(copy, GameObjectUtility.GetStaticEditorFlags(original.gameObject));
            return renderer;
        }

        private static BoxCollider Solid(GameObject g, Vector3 center, Vector3 size)
        {
            var box = g.AddComponent<BoxCollider>();
            box.center = center;
            box.size = size;
            return box;
        }

        // Stable choice per position, so rebuilding gives the same park.
        private static int Pick(Vector3 p, int count, int salt = 0)
        {
            uint h = (uint)(Mathf.RoundToInt(p.x * 10f) * 73856093 ^ Mathf.RoundToInt(p.z * 10f) * 19349663 ^ salt * 83492791);
            h ^= h >> 13; h *= 1540483477; h ^= h >> 15;
            return (int)(h % (uint)count);
        }

        private static float Unit(Vector3 p, int salt) => Pick(p, 1000, salt) / 999f;

        private static IEnumerable<MeshFilter> Old() =>
            new[] { park1, park2 }.SelectMany(p => p.GetComponentsInChildren<MeshFilter>(true)).Where(m => m.sharedMesh != null && m.GetComponentInParent<WasteItem>(true) == null);

        private static Transform Find(string name) =>
            new[] { park1, park2 }.SelectMany(p => p.GetComponentsInChildren<Transform>(true)).First(t => t.name == name);

        private static IEnumerable<Transform> FindAll(string name) =>
            new[] { park1, park2 }.SelectMany(p => p.GetComponentsInChildren<Transform>(true)).Where(t => t.name == name);

        // ------------------------------------------------------------------ scenery

        private static void Ground()
        {
            Vector3 a1 = park1.position, a2 = park2.position;
            Place("L1_Lawn_Area1", ground, a1, shadows: false);
            Place("L1_Lawn_Area2", ground, a2, shadows: false);
            Place("L1_Meadow", ground, new Vector3(32f, a1.y - 0.215f, 0f), shadows: false);
            Place("L1_Paths_Area1", ground, a1, shadows: false);
            Place("L1_Paths_Area2", ground, a2, shadows: false);
            foreach (char c in "ABCD") Detail(Place("L1_LawnDetail_1" + c, loose, a1, shadows: false), 0f, 0.42f);
            foreach (char c in "ABCDEF") Detail(Place("L1_LawnDetail_2" + c, loose, a2, shadows: false), 0f, 0.42f);
            Place("L1_Hills", sky, new Vector3(32f, a1.y - 0.2f, 0f), shadows: false);
        }

        private static void Repeated()
        {
            string[] flowers = { "Daisy", "Tulip", "Poppy", "Lavender", "Bluebell" };
            var clouds = new List<Vector3>();
            Transform turning = Group("Clouds", sky);
            turning.position = park1.position;
            turning.gameObject.AddComponent<SlowSpin>();
            var fences = Old().Where(m => m.sharedMesh.name == "Fence" && m.transform.IsChildOf(park1)).Select(m => m.transform).ToArray();

            foreach (MeshFilter m in Old().ToArray())
            {
                Transform t = m.transform;
                if (Rooms.TryGetValue(m.sharedMesh.name, out float room)) MoveOffPaths(t, room);
                Vector3 p = t.position;
                float yaw = t.eulerAngles.y, scale = t.lossyScale.x;
                GameObject g;
                switch (m.sharedMesh.name)
                {
                    case "tree oak":
                        Detail(Place("L1_Tree_Oak_" + "ABC"[Pick(p, 3)], trees, p, yaw, scale), 0.38f, 0.008f, 0.125f);
                        break;
                    case "deciduous tree":
                        Detail(Place("L1_Tree_Maple_" + "ABC"[Pick(p, 3)], trees, p, yaw, scale), 0.38f, 0.008f, 0.125f);
                        break;
                    case "spherical tree":
                        Detail(Place("L1_Tree_Linden_" + "ABABC"[Pick(p, 5)], trees, p, yaw, scale), 0.38f, 0.008f, 0.125f);
                        break;
                    case "Bush":
                        Detail(Place("L1_Bush_" + "ABBCE"[Pick(p, 5)], plants, Grounded(p), yaw, scale * 0.01f), 0.17f, 0.012f, 0.075f);
                        break;
                    case "BushLight":
                        Detail(Place("L1_Bush_" + "DDA"[Pick(p, 3)], plants, Grounded(p), yaw, scale * 0.01f), 0.17f, 0.012f, 0.075f);
                        break;
                    case "Flower":
                        // Neighbouring clumps share a kind, so beds read as planted rather than sprinkled.
                        string kind = flowers[Pick(new Vector3(Mathf.Floor(p.x / 3.2f), 0f, Mathf.Floor(p.z / 3.2f)), 5, 7)];
                        g = Place("L1_Flower_" + kind, plants, p, yaw + 360f * Unit(p, 1), scale / 120f * Mathf.Lerp(0.95f, 1.2f, Unit(p, 2)), shadows: false);
                        g.name = "Flower";
                        Detail(g, 0.075f, 0.018f);
                        break;
                    case "grass 1":
                        Detail(Place("L1_Grass_" + "ABC"[Pick(p, 3)], plants, Grounded(p), 360f * Unit(p, 3), Mathf.Lerp(1f, 1.45f, Unit(p, 4)), shadows: false), 0f, 0.014f);
                        break;
                    case "stone 1":
                        Detail(Place("L1_Rock_" + "ABCD"[Pick(p, 4)], props, Grounded(p), yaw, scale * 0.8f), 0f, 0.012f);
                        break;
                    case "Fence":
                        if (!t.IsChildOf(park1)) break;
                        // A section carries one post; the last one before a gap gets a second.
                        Vector3 open = Quaternion.Euler(0f, yaw, 0f) * Vector3.left * 2f;
                        bool last = !fences.Any(f => (f.position - (p + open)).sqrMagnitude < 0.3f);
                        Detail(Place(last ? "L1_Fence_End" : "L1_Fence_A", props, Grounded(p), yaw), 0.11f, 0.012f, 0.06f);
                        break;
                    case "bench 1":
                        Detail(Place("L1_Bench_Park_A", props, Grounded(p, t.IsChildOf(park1) ? 0f : 0.045f, true), yaw, scale), 0.16f, 0.022f);
                        break;
                    case "PicnicTable":
                        g = Place("L1_Table_Picnic_A", props, Grounded(p, 0.047f, true), yaw);
                        Detail(g, 0.18f, 0.025f);
                        if (!t.IsChildOf(park2)) break;
                        // The old collider belonged to a table lying on its side.
                        t.GetComponent<Collider>().enabled = false;
                        Solid(g, new Vector3(0f, 0.47f, 0f), new Vector3(2.36f, 0.94f, 1.98f));
                        break;
                    case "PlantingBed":
                        Detail(Place("L1_Bed_Small", props, Grounded(p, 0f, true), yaw), 0f, 0.05f);
                        break;
                    case "Sphere" when t.name.StartsWith("Distant cloud"):
                        if (clouds.Any(c => (c - p).sqrMagnitude < 220f)) break;
                        clouds.Add(p);
                        Place("L1_Cloud_" + "ABC"[clouds.Count % 3], turning, p, yaw + Mathf.Atan2(p.x, p.z) * Mathf.Rad2Deg, t.lossyScale.x * 1.75f, false, false);
                        break;
                    case "Sphere" when t.name.Contains("rock") || t.name.Contains("stone"):
                        Place("L1_Rock_" + "ABD"[Pick(p, 3)], props, new Vector3(p.x, park2.position.y - 0.02f, p.z), 360f * Unit(p, 5), t.lossyScale.x * 1.15f);
                        break;
                    case "Cylinder" when t.name.Contains("lamp post") || t.name.Contains("LampPost"):
                        Detail(Place("L1_Lamp_Park_A", props, new Vector3(p.x, park2.position.y, p.z), 22.5f), 0f, 0.035f);
                        break;
                    case "Cylinder" when t.name.Contains("lily pad"):
                        Place("L1_Lily_" + "AB"[Pick(p, 2)], water, new Vector3(Mathf.Clamp(p.x, 62.2f, 73.4f), park2.position.y + 0.212f, Mathf.Clamp(p.z, 12.4f, 15.7f)), 360f * Unit(p, 6), Mathf.Lerp(0.8f, 1.1f, Unit(p, 8)), shadows: false);
                        break;
                }
            }
        }

        // Plants and rocks that stood on a path, the bridge or a bed move to the nearest free lawn, colliders included.
        // The value is the free radius each kind needs.
        private static readonly Dictionary<string, float> Rooms = new Dictionary<string, float>
        {
            { "tree oak", 0.9f }, { "deciduous tree", 0.8f }, { "spherical tree", 0.8f }, { "Bush", 0.8f }, { "BushLight", 0.65f },
            { "stone 1", 0.5f }, { "Flower", 0.25f }, { "grass 1", 0.15f },
        };
        private const int BlockLayer = 31; // unused layer, only on temporary objects while building
        private static readonly List<GameObject> blockers = new List<GameObject>();

        // Where people stand and play (x, z), kept free of moved plants.
        private static readonly (Vector3 at, float radius)[] Reserved =
        {
            (new Vector3(-4.7f, 0f, 10.8f), 1.4f), (new Vector3(13.8f, 0f, 12.8f), 3.5f), (new Vector3(64.8f, 0f, -18.8f), 3.3f), (new Vector3(-13f, 0f, 16.2f), 2.6f),
        };

        private static void BlockBuiltGround()
        {
            blockers.Clear();
            foreach (string name in new[] { "L1_Paths_Area1", "L1_Paths_Area2", "L1_Bridge", "L1_Bed_Large", "L1_Garden_Crops", "L1_Pond" })
                foreach (MeshFilter m in root.GetComponentsInChildren<MeshFilter>().Where(m => m.name == name).ToArray())
                {
                    var g = new GameObject("Temporary blocker") { layer = BlockLayer };
                    g.transform.SetPositionAndRotation(m.transform.position, m.transform.rotation);
                    g.transform.localScale = m.transform.lossyScale;
                    g.AddComponent<MeshCollider>().sharedMesh = m.sharedMesh;
                    blockers.Add(g);
                }
            Physics.SyncTransforms();
        }

        private static bool Built(Vector3 p, float radius)
        {
            float lawn = p.x < 25f ? park1.position.y : park2.position.y;
            return Physics.CheckCapsule(new Vector3(p.x, lawn + 0.05f, p.z), new Vector3(p.x, lawn + 0.7f, p.z), radius, 1 << BlockLayer);
        }

        private static void MoveOffPaths(Transform t, float room)
        {
            Vector3 p = t.position;
            if (!Built(p, room * 0.5f)) return;
            Vector3[] others = Old().Where(m => m.transform != t && (Rooms.ContainsKey(m.sharedMesh.name) || m.sharedMesh.name == "bench 1" || m.sharedMesh.name == "PicnicTable" || m.name.Contains("amp"))).Select(m => m.transform.position)
                .Concat(Object.FindObjectsByType<WasteItem>(FindObjectsSortMode.None).Select(w => w.transform.position)).ToArray();
            for (float d = 0.3f; d < 9f; d += 0.3f)
                for (int i = 0; i < 24; i++)
                {
                    Vector3 q = p + Quaternion.Euler(0f, i * 15f, 0f) * Vector3.forward * d;
                    if ((q.x < 25f) != (p.x < 25f) || Built(q, room) || others.Any(o => Flat(o - q) < room + 0.6f)
                        || Reserved.Any(s => Flat(s.at - q) < s.radius + room)) continue;
                    t.position = q;
                    report.Add($"moved {t.name} {d:F1} m off a path to {q.x:F1}, {q.z:F1}");
                    return;
                }
            throw new System.InvalidOperationException("No free lawn near " + t.name + " at " + p);
        }

        // Several originals hover or sink a few centimetres; everything new stands on the lawn or the path.
        private static Vector3 Grounded(Vector3 p, float above = 0f, bool always = false)
        {
            float lawn = p.x < 25f ? park1.position.y : park2.position.y;
            if (always || Mathf.Abs(p.y - lawn) < 0.35f) p.y = lawn + above;
            return p;
        }

        private static void Area1()
        {
            Vector3 c = park1.position;
            Place("L1_Fountain", water, c);
            Place("L1_Fountain_Water", water, c, still: false, shadows: false);
            Find("Fountain water effects").gameObject.SetActive(false);
            Set(Find("Fountain").GetComponent<EcoClean.Environment.ParkFountain>(), ("ripples", new Object[0])); // the new water ripples by itself

            Bin("BinPaper", "L1_Bin_Paper", 180f, 0.048f);
            Bin("BinPlastic", "L1_Bin_Plastic", 180f, 0.048f);
            Bin("BinMetal", "L1_Bin_Organic", 180f, 0.048f);
            // This bin has always accepted organic waste; there is no metal category in the game.
            Label("METAL", "ORGANIC", 0.70f);
            Label("PLASTIC", "PLASTIC", 0.70f);
            Label("PAPER", "PAPER", 0.60f);

            Vector3 post = Find("Sorting shelter post").position;
            Place("L1_Shelter_Small", props, new Vector3(0.36f, c.y + 0.02f, post.z), 180f);

            // Entrance sign: its lettering floats 2 cm in front of the board.
            Transform sign = Find("Sign");
            GameObject board = Place("L1_Sign_Park", props, new Vector3(sign.position.x, c.y, -20.605f), 180f);
            Solid(board, new Vector3(0f, 1f, -0.05f), new Vector3(2.9f, 2f, 0.3f));

            GameObject map = Place("L1_Sign_Map", props, new Vector3(-4.7f, c.y, -15.9f), 172f);
            Solid(map, new Vector3(0f, 0.95f, 0f), new Vector3(1.6f, 1.9f, 0.25f));
        }

        private static void Bin(string old, string model, float yaw, float above)
        {
            Transform bin = Find(old);
            Vector3 p = bin.position;
            p.y = (p.x < 25f ? park1.position.y : park2.position.y) + above;
            Detail(Place(model, props, p, yaw), 0.14f, 0.02f);
        }

        private static void Label(string name, string text, float width)
        {
            var label = Find(name).GetComponent<TextMesh>();
            label.text = text;
            Bounds b = label.GetComponent<Renderer>().bounds;
            float now = Mathf.Max(b.size.x, b.size.z);
            if (now > width) label.characterSize *= width / now;
        }

        // The Area 2 bins carry the same name plates as the ones in Area 1.
        private static void BinLabel(string bin, string from)
        {
            Transform label = Find(from), old = label.parent.Cast<Transform>().First(t => t.name == (from == "PLASTIC" ? "BinPlastic" : from == "PAPER" ? "BinPaper" : "BinMetal"));
            Transform b = Find(bin);
            Quaternion quarter = Quaternion.Euler(0f, 90f, 0f);
            GameObject copy = Object.Instantiate(label.gameObject, props);
            copy.name = "Bin label";
            Vector3 offset = label.position - new Vector3(old.position.x, park1.position.y + 0.048f, old.position.z);
            copy.transform.SetPositionAndRotation(new Vector3(b.position.x, park2.position.y + 0.082f, b.position.z) + quarter * offset, quarter * label.rotation);
        }

        private static void Area2()
        {
            Vector3 g = park2.position;
            Place("L1_Gate_Frame", props, new Vector3(25.76f, g.y, 0.54f), 180f);
            // Leaves swing with the gate, so their models hang on the hinge objects and are not static.
            foreach (var (hinge, yaw) in new[] { ("LeftGateLeaf", 0f), ("RightGateLeaf", 180f) })
            {
                Transform t = Find(hinge);
                Place("L1_Gate_Leaf", t, t.position, yaw, 1f, false);
            }
            foreach (string wing in new[] { "Gate west fence wing", "Gate east fence wing" })
                Place("L1_Fence_End", props, Grounded(Find(wing).position, 0f, true), 90f);
            Place("L1_Bridge", props, new Vector3(19.44f, park1.position.y + 0.012f, 0.54f));

            Place("L1_Sign_Garden", props, Find("Garden sign plate").position);
            Vector3 bed = Find("Raised garden bed west").position;
            Place("L1_Bed_Large", props, new Vector3(bed.x, g.y, bed.z));
            Detail(Place("L1_Garden_Crops", plants, new Vector3(bed.x, g.y + 0.44f, bed.z), 180f), 0f, 0.2f);

            Vector3 pond = Find("Oval pond water").position;
            pond.y = g.y;
            Place("L1_Pond", water, pond);
            Place("L1_Pond_Water", water, pond, still: false, shadows: false);
            foreach (var (x, z, v) in new[] { (-6.6f, 2.3f, "A"), (6.7f, 2.4f, "B"), (-6.7f, -2.4f, "B"), (6.5f, -2.3f, "A"), (-5.6f, 2.6f, "B") })
                Detail(Place("L1_Reeds_" + v, water, pond + new Vector3(x, 0.12f, z), x * 40f, 0.85f), 0f, 0.025f);

            Bin("Area 2 Plastic bin", "L1_Bin_Plastic", 270f, 0.082f);
            Bin("Area 2 Paper bin", "L1_Bin_Paper", 270f, 0.082f);
            Bin("Area 2 Organic bin", "L1_Bin_Organic", 270f, 0.082f);
            foreach (string kind in new[] { "Plastic", "Paper", "Organic" }) BinLabel("Area 2 " + kind + " bin", kind == "Organic" ? "METAL" : kind.ToUpperInvariant());
            Vector3 station = Find("E2_Deco_Collection shelter roof").position;
            GameObject shelter = Place("L1_Shelter_Pavilion", props, new Vector3(station.x, g.y + 0.02f, station.z), 270f);
            foreach (int s in new[] { -1, 1 }) Solid(shelter, new Vector3(s * 3.65f, 1.5f, 3.75f), new Vector3(0.28f, 3f, 0.28f)); // new front posts
        }

        // Switch off or remove everything the new models replaced.
        private static void RetireOldVisuals()
        {
            int hidden = 0, removed = 0;
            foreach (MeshFilter m in Old().ToArray())
            {
                if (m == null || PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(m.gameObject).StartsWith("Assets/EnvironmentEnhanced")) continue;
                GameObject g = m.gameObject;
                bool bare = g.transform.childCount == 0 && !Keep.Contains(g.name) &&
                            g.GetComponents<Component>().All(c => c is Transform || c is MeshFilter || c is MeshRenderer);
                if (bare)
                {
                    Object.DestroyImmediate(g);
                    removed++;
                }
                else if (g.TryGetComponent(out MeshRenderer r) && r.enabled)
                {
                    r.enabled = false;
                    hidden++;
                }
            }
            report.Add($"old visuals: {removed} removed, {hidden} switched off");
        }

        // ------------------------------------------------------------------ life

        private static WalkableGround Navigate(string name, Bounds area)
        {
            NavMeshData data = WalkableGround.Build(area, loose, sky);
            data.name = name;
            string path = Navigation + name + ".asset";
            var old = AssetDatabase.LoadAssetAtPath<NavMeshData>(path);
            if (old != null) { EditorUtility.CopySerialized(data, old); data = old; }
            else AssetDatabase.CreateAsset(data, path);
            var g = new GameObject("Walkable ground " + (area.center.x < 25f ? "1" : "2")).AddComponent<WalkableGround>();
            g.transform.SetParent(root, false);
            g.Data = data;
            g.Area = area;
            return g;
        }

        private static void Set(Object target, params (string property, object value)[] values)
        {
            var so = new SerializedObject(target);
            foreach (var (property, value) in values)
            {
                SerializedProperty p = so.FindProperty(property);
                switch (value)
                {
                    case float f: p.floatValue = f; break;
                    case int i: p.intValue = i; break;
                    case Vector2 v: p.vector2Value = v; break;
                    case Object[] list:
                        p.arraySize = list.Length;
                        for (int i = 0; i < list.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = list[i];
                        break;
                    case Object o: p.objectReferenceValue = o; break;
                    case null: p.objectReferenceValue = null; break;
                }
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static GameObject Person(string name, Transform parent, Vector3 position, float yaw)
        {
            var g = (GameObject)PrefabUtility.InstantiatePrefab(Load(Shared + "Prefabs/People/" + name + ".prefab"), parent);
            g.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            return g;
        }

        private static void Life(WalkableGround nav1, WalkableGround nav2)
        {
            life = Group("Park life", root);
            // The existing park life component keeps its job of keeping the player off the fountain and benches.
            // Its own people, dogs, birds and butterflies are replaced by the ones below.
            var keeper = Group("Keep off fountain and benches", life).gameObject.AddComponent<EcoClean.Environment.ParkLife>();
            Set(keeper, ("people", new Object[0]), ("flockSize", 0), ("pigeonCount", 0), ("butterflyCount", 0));

            NavMeshDataInstance a = NavMesh.AddNavMeshData(nav1.Data), b = NavMesh.AddNavMeshData(nav2.Data);
            try
            {
                float g1 = park1.position.y, g2 = park2.position.y;
                Vector3 c = park1.position;

                WalkRoute ring = Route("Ring path", Enumerable.Range(0, 16).Select(i => c + Quaternion.Euler(0f, i * 22.5f, 0f) * Vector3.forward * 13f));
                Walk("DogWalker_Omar", ring, 9, 1);
                Walk("DogWalker_Maya", ring, 5, -1);
                Walk("DogWalker_Edwin", ring, 13, 1);
                Vector3 o = park2.position;
                WalkRoute loop = Route("Pond walk", new[] { (28.5f, 1f), (35.5f, 0f), (42.5f, 0f), (49.5f, 0f), (56.3f, 1f), (56.3f, 7f), (56.3f, 13f), (55.6f, 18.8f), (49f, 18.8f), (42f, 18.8f), (35f, 18.8f), (29f, 18.8f), (28.5f, 13f), (28.5f, 7f) }
                    .Select(p => o + new Vector3(p.Item1, 0.05f, p.Item2)));
                Walk("DogWalker_Lena", loop, 3, 1);
                Walk("Walker_Kofi", loop, 9, -1);

                // Coffee on the benches around the fountain and by the pond.
                Transform[] benches = props.Cast<Transform>().Where(t => t.name.StartsWith("L1_Bench")).ToArray();
                Transform Bench(float x, float z) => benches.OrderBy(t => (t.position - new Vector3(x, t.position.y, z)).sqrMagnitude).First();
                Transform nw = Bench(-6.68f, 6.91f), se = Bench(4.21f, -3.98f), pondside = Bench(69.76f, 5.74f);
                SeatedPerson greta = Sit("Person_Greta", nw, -0.48f, true, g1), raj = Sit("Person_Raj", nw, 0.48f, true, g1);
                Set(greta, ("neighbour", raj));
                Set(raj, ("neighbour", greta));
                Sit("Person_Priya", se, -0.25f, true, g1);
                Sit("Person_Hugo", pondside, 0.1f, true, g2);

                Talk("Friends", new Vector3(-4.7f, g1, 10.8f), 0.80f, 20f, "Person_Nina", "Person_Theo", "Person_Asha");

                Ball("Ball game", new Vector3(13.8f, g1, 12.8f), 3.1f, "Child_Leo", "Child_Ivy", "Child_Zuri");
                Ball("Ball game by the promenade", new Vector3(64.8f, g2, -18.8f), 2.9f, "Child_Mia", "Child_Ben");
                Swings(new Vector3(-13.0f, g1, 16.2f), 141f, "Child_Sam");

                string[] birds = { "Bird_Pigeon", "Bird_Sparrow", "Bird_Pigeon", "Bird_Robin", "Bird_Dove", "Bird_Blue", "Bird_Sparrow" };
                Flock("Birds of the fountain", c, birds, 13, 11f, new[]
                {
                    (new Vector3(4.6f, 0.04f, 0.2f), 0.7f), (new Vector3(-4.7f, 0.04f, -0.6f), 0.7f), (new Vector3(0.6f, 0.04f, -4.7f), 0.7f), (new Vector3(-0.4f, 0.04f, 4.8f), 0.7f),
                    (new Vector3(-13.2f, 0.04f, 3.4f), 0.9f), (new Vector3(8.8f, 0.05f, -9.4f), 0.8f), (new Vector3(-9.2f, 0.04f, 9.2f), 0.8f), (new Vector3(0.2f, 0.05f, 17.0f), 0.8f),
                });
                Flock("Birds of the pond", o + new Vector3(42f, 0f, 6f), birds.Reverse().ToArray(), 9, 13f, new[]
                {
                    (new Vector3(-9f, 0.05f, -6.2f), 1.0f), (new Vector3(2f, 0.05f, -6.4f), 1.0f), (new Vector3(9f, 0.05f, -5.4f), 1.0f), (new Vector3(-6f, 0.05f, 12.8f), 0.9f), (new Vector3(6f, 0.05f, 12.6f), 0.9f), (new Vector3(17.6f, 0.09f, -11.2f), 0.7f),
                });
                var flutter = Group("Butterflies", life).gameObject.AddComponent<Butterflies>();
                Set(flutter, ("kinds", new[] { "Orange", "Blue", "Yellow", "Pink", "White" }.Select(n => (Object)Load(Shared + "Models/Props/Butterfly_" + n + ".fbx")).ToArray()), ("count", 16), ("flowersRoot", plants));
            }
            finally
            {
                a.Remove();
                b.Remove();
            }
            foreach (Transform t in life.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
        }

        private static WalkRoute Route(string name, IEnumerable<Vector3> points)
        {
            WalkRoute route = Group(name, life).gameObject.AddComponent<WalkRoute>();
            int i = 0;
            foreach (Vector3 p in points)
            {
                if (!NavMesh.SamplePosition(p, out NavMeshHit hit, 1f, NavMesh.AllAreas)) throw new System.InvalidOperationException(name + ": no walkable ground at " + p);
                Group("Point " + i++, route.transform).position = hit.position;
            }
            // Everybody must be able to walk all the way round.
            var path = new NavMeshPath();
            for (int k = 0; k < route.Count; k++)
                if (!NavMesh.CalculatePath(route.transform.GetChild(k).position, route.transform.GetChild(route.Wrap(k + 1)).position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete)
                    throw new System.InvalidOperationException($"{name}: point {k} does not reach the next one");
            report.Add($"{name}: {route.Count} points, all connected");
            return route;
        }

        private static void Walk(string prefab, WalkRoute route, int point, int direction)
        {
            Vector3 at = route.Point(point - direction, direction, 0.45f), next = route.Point(point, direction, 0.45f);
            NavMesh.SamplePosition(at, out NavMeshHit hit, 1.5f, NavMesh.AllAreas);
            Vector3 way = next - hit.position;
            GameObject g = Person(prefab, life, hit.position, Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg);
            Set(g.GetComponentInChildren<Stroller>(), ("route", route), ("startPoint", route.Wrap(point)), ("direction", direction));
        }

        // Sits somebody on the front of the seat, where short legs can reach the ground.
        private static SeatedPerson Sit(string person, Transform bench, float side, bool coffee, float floor)
        {
            float s = bench.lossyScale.x;
            GameObject g = Person(person, life, bench.position, bench.eulerAngles.y);
            var animator = g.GetComponent<Animator>();
            if (coffee) Cup(g);
            GameObject cup = coffee ? g.GetComponentsInChildren<Transform>().First(t => t.name == "L1_Cup_Coffee").gameObject : null;
            float hips = HipHeight(person, "SitIdle"), size = animator.GetBoneTransform(HumanBodyBones.Hips).position.y - g.transform.position.y;
            Vector3 p = bench.TransformPoint(new Vector3(side / s, 0f, 0.326f - 0.085f / s));
            p.y = bench.position.y + 0.336f * s + size * 0.13f - hips;
            g.transform.position = p;
            var seated = g.AddComponent<SeatedPerson>();
            Set(seated, ("cup", cup), ("ground", floor));
            return seated;
        }

        private static float HipHeight(string person, string clip)
        {
            var g = Object.Instantiate(Load(Shared + "Prefabs/People/" + person + ".prefab"));
            var animator = g.GetComponent<Animator>();
            CharacterSetup.Pose(animator, CharacterSetup.Clip(CharacterSetup.PeopleClips, clip), 0f);
            float y = animator.GetBoneTransform(HumanBodyBones.Hips).position.y - g.transform.position.y;
            Object.DestroyImmediate(g);
            return y;
        }

        // The cup stands in the closed right hand: upright when the thumb points up.
        private static void Cup(GameObject person)
        {
            var animator = person.GetComponent<Animator>();
            Transform hand = animator.GetBoneTransform(HumanBodyBones.RightHand), finger = animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
            float size = (animator.GetBoneTransform(HumanBodyBones.Hips).position.y - person.transform.position.y) / 0.64f;
            Vector3 palm = Vector3.Lerp(hand.position, finger.position, 0.85f) + person.transform.up * -0.043f * size + person.transform.forward * 0.012f * size;
            GameObject cup = Place("L1_Cup_Coffee", hand, palm, 0f, 1f, false);
            cup.transform.rotation = Quaternion.LookRotation(-person.transform.up, person.transform.forward);
            cup.transform.localScale = Vector3.one * size / hand.lossyScale.x;
            foreach (Transform t in cup.GetComponentsInChildren<Transform>()) t.gameObject.layer = IgnoreRaycast;
        }

        private static void Talk(string name, Vector3 center, float radius, float turn, params string[] people)
        {
            Clear(name, center, radius + 0.6f);
            Transform group = Group(name, life);
            group.position = center;
            var who = new List<Object>();
            for (int i = 0; i < people.Length; i++)
            {
                float a = turn + 360f * i / people.Length;
                Vector3 p = center + Quaternion.Euler(0f, a, 0f) * Vector3.forward * radius;
                who.Add(Person(people[i], group, p, a + 180f + (i - 1) * 7f).GetComponent<Animator>());
            }
            Set(group.gameObject.AddComponent<Conversation>(), ("people", who.ToArray()));
        }

        private static void Ball(string name, Vector3 center, float radius, params string[] children)
        {
            Clear(name, center, radius + 0.4f);
            Transform group = Group(name, life);
            group.position = center;
            var who = new List<Object>();
            for (int i = 0; i < children.Length; i++)
            {
                float a = 25f + 360f * i / children.Length;
                who.Add(Person(children[i], group, center + Quaternion.Euler(0f, a, 0f) * Vector3.forward * radius * 0.62f, a + 180f).GetComponent<Animator>());
            }
            GameObject ball = Place("L1_Ball", group, center + Vector3.up * 0.13f, 0f, 1f, false);
            foreach (Transform t in ball.GetComponentsInChildren<Transform>()) t.gameObject.layer = IgnoreRaycast;
            Set(group.gameObject.AddComponent<BallGame>(), ("children", who.ToArray()), ("ball", ball.transform), ("radius", radius));
        }

        private static void Swings(Vector3 p, float yaw, string child)
        {
            Clear("Swings", p, 2.4f);
            GameObject frame = Place("L1_Swing_Frame", props, p, yaw);
            foreach (int s in new[] { -1, 1 }) Solid(frame, new Vector3(s * 1.84f, 1.15f, 0f), new Vector3(0.25f, 2.3f, 1.8f));
            for (int i = 0; i < 2; i++)
            {
                Transform pivot = Group(i == 0 ? "Swing with child" : "Empty swing", life);
                pivot.SetPositionAndRotation(frame.transform.TransformPoint(new Vector3(i == 0 ? -0.86f : 0.86f, 2.32f, 0f)), frame.transform.rotation);
                Place("L1_Swing_Seat", pivot, pivot.position, yaw, 1f, false);
                var ride = pivot.gameObject.AddComponent<SwingRide>();
                if (i == 1) { Set(ride, ("angle", 4f), ("period", 2.9f)); continue; }
                GameObject g = Person(child, pivot, pivot.position, yaw);
                var animator = g.GetComponent<Animator>();
                float size = animator.GetBoneTransform(HumanBodyBones.Hips).position.y - g.transform.position.y;
                g.transform.position = pivot.position + Vector3.up * (-1.797f + size * 0.13f - HipHeight(child, "Swing"));
                Set(ride, ("rider", animator));
            }
        }

        private static void Flock(string name, Vector3 center, string[] kinds, int count, float circle, (Vector3 at, float radius)[] spots)
        {
            Transform flock = Group(name, life);
            flock.position = center;
            var places = new List<Object>();
            foreach (var (at, radius) in spots)
            {
                Transform s = Group("Landing spot", flock);
                s.position = center + at;
                s.localScale = Vector3.one * radius;
                places.Add(s);
            }
            Set(flock.gameObject.AddComponent<BirdFlock>(), ("kinds", kinds.Select(k => (Object)Load(Shared + "Prefabs/Animals/" + k + ".prefab").GetComponent<Animator>()).ToArray()),
                ("count", count), ("landingSpots", places.ToArray()), ("circleRadius", circle));
        }

        // People and games must not stand on waste or in the scenery.
        private static void Clear(string name, Vector3 p, float radius)
        {
            float waste = Object.FindObjectsByType<WasteItem>(FindObjectsSortMode.None).Min(w => Flat(w.transform.position - p));
            Transform[] things = trees.Cast<Transform>().Concat(props.Cast<Transform>().Where(t => !t.name.Contains("Fence"))).Concat(plants.Cast<Transform>().Where(t => t.name.Contains("Bush"))).ToArray();
            Transform nearest = things.OrderBy(t => Flat(t.position - p)).First();
            report.Add($"{name}: nearest waste {waste:F1} m, nearest object {nearest.name} {Flat(nearest.position - p):F1} m, needs {radius:F1} m");
            if (waste < radius || Flat(nearest.position - p) < radius - 0.5f) throw new System.InvalidOperationException(report[report.Count - 1] + ": too close");
        }

        private static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;
    }
}
