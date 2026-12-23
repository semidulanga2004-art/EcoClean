using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using static EcoClean.Environment.Enhanced.EditorTools.LevelTools;

namespace EcoClean.Environment.Enhanced.EditorTools
{
    // Rebuilds EcoBeachLevel.prefab from its original version: every visible piece is replaced by its Blender model at the
    // same place, and beach life is added. The Beach scene file itself is not changed, it only shows the prefab.
    // Start from the untouched prefab (restore it from git); running it twice on one prefab is refused.
    internal static class BeachLevelBuilder
    {
        private const string PrefabPath = "Assets/Prefabs/Environment/Beach/EcoBeachLevel.prefab";
        private const string BoatPath = "Assets/Prefabs/Environment/Beach/Boat.prefab";
        private const string ScenePath = "Assets/Scenes/Beach.unity";
        private const string L2 = "Assets/EnvironmentEnhanced/Level2_Beach/Models/L2_";
        private const string L1 = "Assets/EnvironmentEnhanced/Level1_Park/Models/L1_";
        private const string Ground = "Assets/EnvironmentEnhanced/Level2_Beach/Navigation/L2_Beach_Ground.asset";
        private static readonly Bounds Walkable = new Bounds(new Vector3(-11f, 1f, 0f), new Vector3(40.6f, 8f, 312f)); // dunes to the wet sand

        // Sorting areas of the game (BeachLevelBootstrap): centre and half size of the ground its waste can lie on.
        private static readonly (float x, float z, float hx, float hz)[] WasteAreas = { (-12f, -19f, 4.6f, 4.2f), (3f, -33.4f, 4.6f, 4.2f), (-21f, -3f, 4.6f, 4.2f) };

        private static Transform root, trees, plants, props, structures, water, seabed, sky, life;
        private static Terrain terrain;

        [MenuItem("Tools/EcoClean Enhanced/Build Beach Level (from the original prefab)")]
        internal static void Build()
        {
            Report.Clear();
            GameObject contents = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                root = contents.transform;
                if (root.Find("Enhanced scenery") != null) throw new System.InvalidOperationException("The Beach is already built. Restore the original prefab first.");
                terrain = root.GetComponentInChildren<Terrain>();
                Scenery();
                PrefabUtility.SaveAsPrefabAsset(contents, PrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(contents); }

            // The survey of the walkable ground needs a real scene.
            EditorSceneManager.OpenScene(ScenePath);
            Transform placed = GameObject.Find("EcoBeachLevel").transform;
            NavMeshData data = SaveGround(WalkableGround.Build(Walkable, 0.12f, placed.Find("Enhanced scenery/Loose plants"), placed.Find("Enhanced scenery/Sky"), placed.Find("Enhanced scenery/Sea bed")), Ground);
            AssetDatabase.SaveAssets();

            contents = PrefabUtility.LoadPrefabContents(PrefabPath);
            NavMeshDataInstance walk = NavMesh.AddNavMeshData(data);
            try
            {
                root = contents.transform;
                terrain = root.GetComponentInChildren<Terrain>();
                var ground = Group("Walkable ground", root).gameObject.AddComponent<WalkableGround>();
                ground.Data = data;
                ground.Area = Walkable;
                Life();
                PrefabUtility.SaveAsPrefabAsset(contents, PrefabPath);
            }
            finally
            {
                walk.Remove();
                PrefabUtility.UnloadPrefabContents(contents);
            }
            EditorSceneManager.OpenScene(ScenePath);
            Debug.Log("Beach level built.\n" + string.Join("\n", Report));
        }

        // ------------------------------------------------------------------ scenery

        private static float Height(float x, float z)
        {
            Vector3 p = new Vector3(x, 0f, z) - terrain.transform.position, size = terrain.terrainData.size;
            return terrain.terrainData.GetInterpolatedHeight(p.x / size.x, p.z / size.z) + terrain.transform.position.y;
        }

        private static Vector3 At(float x, float z, float above = 0f) => new Vector3(x, Height(x, z) + above, z);
        private static IEnumerable<Transform> All(string name) => root.GetComponentsInChildren<Transform>(true).Where(t => t != null && (t.name == name || t.name == name + "(Clone)")).ToArray();
        private static bool NearWaste(Vector3 p, float extra) => WasteAreas.Any(a => Mathf.Abs(p.x - a.x) < a.hx + extra && Mathf.Abs(p.z - a.z) < a.hz + extra);

        private static void Scenery()
        {
            Transform scenery = Group("Enhanced scenery", root);
            trees = Group("Palms", scenery);
            plants = Group("Plants", scenery);
            props = Group("Beach things", scenery);
            structures = Group("Shops, pier and boardwalk", scenery);
            water = Group("Sea and boats", scenery);
            seabed = Group("Sea bed", scenery);
            sky = Group("Sky", scenery);
            Transform loose = Group("Loose plants", scenery);

            terrain.materialTemplate = AssetDatabase.LoadAssetAtPath<Material>(Shared + "Materials/M_Env_Sand.mat");
            Boardwalks();
            Palms();
            Rocks();
            Plants(loose);
            Things();
            Shops();
            Sea();
            SeaBed();
            Gulls();
            Clouds();
            RetireOldVisuals(root, t => t.name == "BeachKiosk" || t.GetComponentInParent<WasteItem>(true) != null || t.GetComponentInParent<FishSchool>(true) != null || t.IsChildOf(scenery)
                || t.name.Contains("placement") || t.name == "PlayerSpawn" || t.name == "Boundaries");
        }

        private static readonly List<Bounds> decks = new List<Bounds>();

        private static void Boardwalks()
        {
            decks.Clear();
            Collider[] sections = All("Boardwalk").Select(t => t.Find("Deck").GetComponent<Collider>()).OrderBy(c => c.bounds.center.z).ToArray();
            for (int i = 0; i < sections.Length; i += 4)
            {
                Bounds a = Box(sections[i]), b = Box(sections[Mathf.Min(i + 3, sections.Length - 1)]);
                // One new piece covers four old sections and follows their slope.
                Vector3 p = new Vector3(a.center.x, (a.max.y + b.max.y) / 2f, (a.center.z + b.center.z) / 2f);
                float slope = Mathf.Atan2(b.max.y - a.max.y, b.center.z - a.center.z) * Mathf.Rad2Deg;
                Detail(Place(L2 + "Boardwalk_" + "ABC"[(i / 4) % 3], structures, p, Quaternion.Euler(-slope, 0f, 0f), Vector3.one), 0.42f, 0.02f, 0.2f);
                foreach (Collider c in sections.Skip(i).Take(4)) decks.Add(Box(c));
            }
            Bounds lookout = Box(root.Find("Beach Art/Boardwalk entrance/Deck collision").GetComponent<Collider>());
            decks.Add(lookout);
            Place(L2 + "Deck_Entrance", structures, new Vector3(lookout.center.x, lookout.max.y, lookout.center.z));

            Transform pier = root.Find("Pier");
            Bounds planks = Box(pier.GetComponent<BoxCollider>());
            decks.Add(planks);
            const int Sections = 6;
            float length = planks.size.x / Sections;
            for (int i = 0; i < Sections; i++)
                Detail(Place(L2 + "Pier_" + "AB"[i % 2], structures, new Vector3(planks.min.x + length * (i + 0.5f), planks.max.y, planks.center.z), Quaternion.identity, new Vector3(length / 8.4f, 1f, 1f)), 0.4f, 0.02f, 0.18f);
            Place(L2 + "Pier_End", structures, new Vector3(planks.max.x - 0.12f, planks.max.y, planks.center.z));
            foreach (Transform t in All("VolleyballNet")) decks.Add(new Bounds(t.position, new Vector3(11f, 3f, 9f))); // courts stay free as well
            Bounds ramp = Box(pier.Find("Ramp").GetComponent<Collider>());
            decks.Add(ramp);
            Place(L2 + "Pier_Ramp", structures, new Vector3(planks.min.x - 2.46f, planks.max.y, planks.center.z));
        }

        // Collider bounds without the physics scene, which prefab contents do not have.
        private static Bounds Box(Collider c)
        {
            var box = (BoxCollider)c;
            var b = new Bounds(c.transform.TransformPoint(box.center), Vector3.zero);
            for (int i = 0; i < 8; i++)
                b.Encapsulate(c.transform.TransformPoint(box.center + Vector3.Scale(box.size, new Vector3((i & 1) - 0.5f, ((i >> 1) & 1) - 0.5f, ((i >> 2) & 1) - 0.5f))));
            return b;
        }

        private static readonly (string v, float height, float lean)[] PalmKinds = { ("A", 6.6f, 0.85f), ("B", 5.2f, 1.35f), ("C", 7.4f, 0.45f), ("D", 4.2f, 0.35f) };

        private static void Palms()
        {
            foreach (Transform t in All("Palm"))
            {
                Transform crown = t.Find("Palm crown"), foot = t.Cast<Transform>().Where(c => c.name == "Trunk segment").OrderBy(c => c.position.y).First();
                Vector3 top = crown.GetComponent<Renderer>().bounds.center, from = foot.position;
                from.y = Height(from.x, from.z);
                float height = top.y - from.y;
                Vector3 lean = top - from;
                lean.y = 0f;
                int pick = Pick(from, 5);
                var kind = height < 4.6f ? PalmKinds[3] : lean.magnitude > 1.05f ? PalmKinds[1] : height > 6.3f && pick < 3 ? PalmKinds[2] : pick == 4 ? PalmKinds[1] : PalmKinds[0];
                float scale = Mathf.Clamp(height / kind.height, 0.78f, 1.25f);
                // The model leans towards -X.
                float yaw = lean.magnitude > 0.1f ? Mathf.Atan2(lean.x, lean.z) * Mathf.Rad2Deg + 90f : 360f * Unit(from, 1);
                GameObject palm = Place(L2 + "Palm_" + kind.v, trees, from, yaw, scale);
                Detail(palm, 0.36f, 0.010f, 0.12f);
                var trunk = palm.AddComponent<CapsuleCollider>(); // instead of eight boxes
                trunk.radius = 0.27f;
                trunk.height = 3.6f;
                trunk.center = new Vector3(-kind.lean * 0.12f, 1.75f, 0f);
                foreach (Transform c in t.Cast<Transform>().ToArray()) Object.DestroyImmediate(c.gameObject);
            }
        }

        private static readonly Dictionary<string, string> RockKinds = new Dictionary<string, string> { { "Sandstone", "AEC" }, { "Weathered stone", "BA" }, { "Coastal stone", "BD" }, { "Basalt", "DF" } };

        private static void Rocks()
        {
            int moved = 0;
            foreach (string name in new[] { "Rock or shrub", "Stone", "Outcrop rock", "Sea rock" })
                foreach (Transform t in All(name))
                {
                    if (!t.TryGetComponent(out MeshRenderer r) || r.sharedMaterial.name.StartsWith("Shrub")) continue;
                    Bounds b = r.bounds;
                    bool big = Mathf.Max(b.size.x, b.size.z) > 2.3f;
                    string set = RockKinds[r.sharedMaterial.name];
                    string model = big ? "Boulder_" + (set[0] == 'D' ? "B" : set[0] == 'B' ? "C" : "A") : "Rock_" + set[Pick(b.center, set.Length)];
                    Vector3 p = new Vector3(b.center.x, b.min.y, b.center.z);
                    // Stones that lay on a deck go to the nearest open sand.
                    Bounds on = decks.FirstOrDefault(d => d.size != Vector3.zero && b.max.x > d.min.x && b.min.x < d.max.x && b.max.z > d.min.z && b.min.z < d.max.z && b.max.y > d.min.y && p.y > -0.5f);
                    if (on.size.z == 9f)
                    {
                        float edge = p.z < on.center.z ? on.min.z - b.extents.z - 0.4f : on.max.z + b.extents.z + 0.4f;
                        p = new Vector3(p.x, p.y + Height(p.x, edge) - Height(p.x, p.z), edge);
                        moved++;
                        Report.Add($"moved {t.name} from a court to {p.x:F1}, {p.z:F1}");
                    }
                    else if (on.size != Vector3.zero)
                    {
                        float side = p.x < on.center.x ? on.min.x - b.extents.x - 0.35f : on.max.x + b.extents.x + 0.35f;
                        float down = Height(side, p.z) - Height(p.x, p.z);
                        p = new Vector3(side, p.y + down, p.z);
                        moved++;
                        Report.Add($"moved {t.name} from a deck to {p.x:F1}, {p.z:F1}");
                    }
                    var asset = Load(L2 + model + ".fbx");
                    Bounds m = asset.GetComponentInChildren<MeshFilter>().sharedMesh.bounds;
                    float yaw = 90f * Pick(b.center, 4, 3);
                    bool turned = Mathf.RoundToInt(yaw / 90f) % 2 == 1;
                    Vector3 size = turned ? new Vector3(b.size.z, b.size.y, b.size.x) : b.size;
                    var scale = new Vector3(size.x / m.size.x, size.y / (m.max.y * 1.02f), size.z / m.size.z);
                    GameObject g = Place(L2 + model, name == "Sea rock" ? seabed : props, p, Quaternion.Euler(0f, yaw, 0f), scale, true, p.y > -1f);
                    if (p.y > -1f) Detail(g, 0f, 0.008f, 0.03f);
                    else Detail(g, 0f, 0.02f);
                    g.AddComponent<MeshCollider>().sharedMesh = g.GetComponentInChildren<MeshFilter>().sharedMesh;
                    g.AddComponent<Climbable>();
                    Object.DestroyImmediate(t.gameObject);
                }
            Report.Add(moved + " stones moved off the decks");
        }

        private static void Plants(Transform loose)
        {
            foreach (Transform t in All("Rock or shrub"))
            {
                if (t == null || !t.TryGetComponent(out MeshRenderer r) || !r.sharedMaterial.name.StartsWith("Shrub")) continue;
                Bounds b = r.bounds;
                string v = r.sharedMaterial.name == "Shrub dark" ? "AB"[Pick(b.center, 2)].ToString() : r.sharedMaterial.name == "Shrub green" ? "DB"[Pick(b.center, 2)].ToString() : "CD"[Pick(b.center, 2)].ToString();
                Bounds court = decks.FirstOrDefault(d => d.size.z == 9f && b.max.x > d.min.x && b.min.x < d.max.x && b.max.z > d.min.z && b.min.z < d.max.z);
                if (court.size.z == 9f)
                {
                    float edge = b.center.z < court.center.z ? court.min.z - b.extents.z - 0.4f : court.max.z + b.extents.z + 0.4f;
                    t.position += new Vector3(0f, Height(b.center.x, edge) - Height(b.center.x, b.center.z), edge - b.center.z); // the collider moves along
                    b = r.bounds;
                    Report.Add($"moved a shrub from a court to {b.center.x:F1}, {b.center.z:F1}");
                }
                float s = Mathf.Max(b.size.x, b.size.z) / 1.38f;
                Detail(Place(L2 + "Shrub_" + v, plants, new Vector3(b.center.x, b.min.y, b.center.z), Quaternion.Euler(0f, 360f * Unit(b.center, 2), 0f), new Vector3(s, Mathf.Max(b.size.y / 0.56f, s * 0.8f), s)), 0.13f, 0.010f, 0.05f);
            }
            foreach (string path in System.IO.Directory.GetFiles("Assets/EnvironmentEnhanced/Level2_Beach/Models/Fields", "L2_DuneGrass_*.fbx"))
                Detail(Place(path.Replace('\\', '/').Replace(".fbx", ""), loose, Vector3.zero, shadows: false), 0f, 0.22f);
            // Creeping vines along the foot of the dunes.
            for (int i = 0; i < 22; i++)
            {
                var p = new Vector3(-25.5f - 5f * Mathf.Abs(Mathf.Sin(i * 2.3f)), 0f, -148f + i * 14f + 4f * Mathf.Sin(i * 1.7f));
                if (NearWaste(p, 2f)) continue;
                p.y = Height(p.x, p.z);
                Detail(Place(L2 + "Vine_" + "AB"[i % 2], loose, p, i * 67f, 0.85f + 0.3f * Unit(p, 4), shadows: false), 0f, 0.03f);
            }
        }

        private static void Things()
        {
            string Colour(Transform t, string fallback)
            {
                string m = string.Join(" ", t.GetComponentsInChildren<Renderer>().SelectMany(r => r.sharedMaterials).Where(x => x != null).Select(x => x.name));
                return m.Contains("blue") ? "A" : m.Contains("red") ? "B" : m.Contains("teal") ? "C" : m.Contains("yellow") || m.Contains("orange") ? "D" : fallback;
            }
            foreach (Transform t in All("BeachUmbrella"))
            {
                string m = string.Join(" ", t.GetComponentsInChildren<Renderer>().SelectMany(r => r.sharedMaterials).Select(x => x.name));
                string v = m.Contains("blue") ? "A" : m.Contains("red") ? "B" : m.Contains("yellow") || m.Contains("orange") ? "C" : m.Contains("teal") ? "D" : "E";
                Detail(Place(L2 + "Umbrella_" + v, props, t.position, t.rotation, Vector3.one), 0.16f, 0.012f, 0.06f);
            }
            foreach (Transform t in All("SunLounger")) Detail(Place(L2 + "Lounger_" + Colour(t, "C"), props, t.position, t.eulerAngles.y + 180f), 0.10f, 0.012f, 0.05f);
            // The old deck chairs looked at the dunes; these look at the sea.
            foreach (Transform t in All("DeckChair")) Detail(Place(L2 + "DeckChair_" + Colour(t, "B"), props, t.position, t.eulerAngles.y), 0.10f, 0.012f, 0.05f);
            foreach (Transform t in All("BeachTowel")) Detail(Place(L2 + "Towel_" + (Colour(t, "C") is var c && c == "A" ? "C" : c == "D" ? "A" : c == "B" ? (Pick(t.position, 2) == 0 ? "B" : "D") : c), props, t.position, t.eulerAngles.y, shadows: false), 0f, 0.012f);
            foreach (Transform t in All("CoolerBox")) Detail(Place(L2 + "Cooler_" + Colour(t, "C"), props, t.position, t.eulerAngles.y + 90f), 0f, 0.012f, 0.03f);
            foreach (Transform t in All("BeachBag")) Detail(Place(L2 + "Bag_" + Colour(t, "D"), props, t.position, t.eulerAngles.y), 0f, 0.012f, 0.03f);
            foreach (Transform t in All("BeachBall")) Detail(Place(L2 + "Ball_Beach", props, t.position, 360f * Unit(t.position, 1)), 0f, 0.010f, 0.03f);
            foreach (Transform t in All("Sandcastle")) Detail(Place(L2 + "Sandcastle_" + "AB"[Pick(t.position, 2)], props, t.position, t.eulerAngles.y), 0f, 0.014f, 0.04f);
            foreach (Transform t in All("Surfboard"))
            {
                GameObject board = Detail(Place(L2 + "Surfboard_" + "ABCD"[Pick(t.position, 4)], props, t.position, t.rotation, Vector3.one), 0f, 0.012f, 0.05f);
                Solid(board, new Vector3(0f, 1.05f, 0f), new Vector3(0.56f, 2.1f, 0.14f)); // the old one was an invisible ball 2.2 m wide
                foreach (Collider c in t.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            }
            foreach (Transform t in All("Dune bench"))
            {
                Bounds b = Around(t);
                Vector3 look = t.rotation * Vector3.right;
                Detail(Place(L2 + "Bench", props, At(b.center.x, b.center.z), Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg), 0.12f, 0.014f, 0.05f);
            }
            foreach (Transform t in root.GetComponentsInChildren<Transform>().Where(t => t.name.StartsWith("Palmov bench")).ToArray())
                Detail(Place(L2 + "Bench", props, At(t.position.x, t.position.z), t.eulerAngles.y), 0.12f, 0.014f, 0.05f);
            foreach (Transform t in All("PicnicTable")) Detail(Place(L1 + "Table_Picnic_A", props, At(t.position.x, t.position.z)), 0.18f, 0.025f);
            foreach (Transform t in All("LifeguardTower")) Detail(Place(L2 + "Lifeguard_Tower", structures, t.position, t.eulerAngles.y + 180f), 0.3f, 0.02f, 0.14f);
            foreach (Transform t in All("VolleyballNet"))
            {
                GameObject net = Detail(Place(L2 + "Net_Volleyball", structures, t.position, t.eulerAngles.y), 0f, 0.02f, 0.08f);
                Object.DestroyImmediate(t.Find("Net").gameObject); // it hung above the players' heads
                Solid(net, new Vector3(0f, 1.41f, 0f), new Vector3(9f, 0.8f, 0.1f));
                Place(L2 + "Court_Lines", props, t.position + Vector3.up * 0.01f, t.eulerAngles.y, shadows: false);
            }
            foreach (var (model, x, z, yaw) in new[] { ("Sign_Safety", -14.4f, -42f, 270f), ("Sign_Clean", -14.4f, 8.5f, 270f), ("Sign_Safety", -14.4f, 58f, 270f), ("Sign_Clean", -14.4f, -104f, 270f) })
                Solid(Detail(Place(L2 + model, props, At(x, z), yaw), 0f, 0.02f, 0.06f), new Vector3(0f, 0.85f, 0f), new Vector3(1.6f, 1.7f, 0.16f));
        }

        private static Transform[] Kiosks() => All("BeachKiosk").OrderBy(t => Mathf.Abs(t.position.z + 10f)).ToArray(); // the one the game knows first

        private static void Shops()
        {
            string[] looks = { "Shop_Kottu", "Shop_Coconut", "Shop_Ice" }, stools = { "Stool_B", "Stool_A", "Stool_B" };
            int i = 0;
            foreach (Transform k in Kiosks())
            {
                Vector3 p = k.position;
                p.y = Height(p.x, p.z) - 0.02f;
                // Its front used to look at the dunes. The counter now faces the boardwalk; the object itself stays.
                Place(L2 + looks[i], structures, p, k.eulerAngles.y);
                foreach (Transform old in k.Cast<Transform>().ToArray())
                    if (old.GetComponentInChildren<TMPro.TMP_Text>(true) != null) old.gameObject.SetActive(false);
                    else Object.DestroyImmediate(old.gameObject);
                for (int table = 0; table < 2; table++)
                {
                    Vector3 c = TablePlace(k, table);
                    Place(L2 + "Cafe_Table", props, c, table * 40f);
                    foreach (int s in new[] { -1, 1 }) Place(L2 + stools[i], props, At(c.x + s * 0.66f, c.z), 0f);
                }
                Place(L2 + "Sign_Open", props, At(p.x + 1.5f, p.z - 4.4f), 75f);
                i++;
            }
        }

        private static Vector3 TablePlace(Transform kiosk, int table) => At(kiosk.position.x + (table == 0 ? -0.2f : -3.1f), kiosk.position.z - (table == 0 ? 4.7f : 3.6f));

        private static void Sea()
        {
            Place(L2 + "Sea", water, Vector3.zero, still: false, shadows: false);
            var boats = new[]
            {
                ("Boat_Fishing_A", 26f, -78f, 205f), ("Boat_Fishing_B", 29f, 17f, 160f), ("Boat_Fishing_A", 31f, 96f, 190f), ("Boat_Oruwa", 24f, -24f, 128f), ("Boat_Oruwa", 27f, 62f, 40f),
                ("Boat_Sail_A", 74f, -22f, 20f), ("Boat_Sail_B", 88f, 38f, 335f), ("Boat_Sail_A", 98f, -96f, 60f), ("Boat_Fishing_B", 30f, -124f, 150f),
                ("Buoy_A", 58f, -34f, 0f), ("Buoy_B", 58f, -4f, 0f), ("Buoy_A", 58f, 26f, 0f), ("Buoy_B", 58f, -88f, 0f), ("Buoy_A", 58f, 76f, 0f),
            };
            foreach (var (model, x, z, yaw) in boats)
            {
                GameObject b = Place(L2 + model, water, new Vector3(x, 0f, z), yaw, 1f, false);
                Detail(b, 0.14f, 0.006f, 0.05f);
                Set(b.AddComponent<Bobbing>(), ("tilt", model.StartsWith("Buoy") ? 6f : 2.2f));
                if (model.StartsWith("Buoy")) Solid(b, new Vector3(0f, 0.2f, 0f), new Vector3(0.8f, 1.2f, 0.8f));
                else Solid(b, new Vector3(0f, 0.2f, 0f), model.Contains("Oruwa") ? new Vector3(0.8f, 1.1f, 6.2f) : model.Contains("Sail") ? new Vector3(1.7f, 1f, 4.8f) : new Vector3(2.2f, 1.5f, 6.8f));
            }
            foreach (var (x, z, yaw) in new[] { (4.6f, -71f, 118f), (5.2f, 46f, 70f) })
            {
                Vector3 p = At(x, z, 0.16f);
                Solid(Detail(Place(L2 + "Boat_Row", props, p, Quaternion.Euler(0f, yaw, 7f), Vector3.one), 0.12f, 0.012f, 0.05f), new Vector3(0f, 0.2f, 0f), new Vector3(1.35f, 0.7f, 3.5f));
            }
            Object.DestroyImmediate(root.Find("Sea Surface").gameObject);
            // The three foam strips are part of the sea and sand materials now.
            Set(root.GetComponentInChildren<EcoClean.Environment.BeachMotion>(), ("foam", new Object[0]));
        }

        private static void SeaBed()
        {
            foreach (string path in System.IO.Directory.GetFiles("Assets/EnvironmentEnhanced/Level2_Beach/Models/Fields", "L2_*.fbx").Where(p => !p.Contains("DuneGrass")))
                Detail(Place(path.Replace('\\', '/').Replace(".fbx", ""), seabed, Vector3.zero, shadows: false), 0f, 0.35f); // about 50 m, further than a diver can see

            // Plants sway in the shader now, and a coral group needs one collider instead of six.
            foreach (KelpSway k in root.GetComponentsInChildren<KelpSway>(true)) Object.DestroyImmediate(k);
            foreach (Transform cluster in All("Coral cluster"))
            {
                Bounds b = Around(cluster);
                foreach (Transform c in cluster.Cast<Transform>().ToArray()) Object.DestroyImmediate(c.gameObject);
                var solid = cluster.gameObject.AddComponent<CapsuleCollider>();
                solid.center = cluster.InverseTransformPoint(new Vector3(b.center.x, b.min.y + 0.55f, b.center.z));
                solid.radius = Mathf.Min(0.8f, Mathf.Max(b.extents.x, b.extents.z) * 0.6f);
                solid.height = 1.6f;
            }

            var material = AssetDatabase.LoadAssetAtPath<Material>(Shared + "Materials/M_Env_Palette.mat");
            foreach (FishSchool school in root.GetComponentsInChildren<FishSchool>())
            {
                foreach (Transform f in school.transform)
                {
                    var r = f.GetComponent<MeshRenderer>();
                    string kind = school.name == "Big fish" ? "Whale" : r.sharedMaterial.name.Replace("Fish ", "");
                    Mesh mesh = Load(L2 + "Fish_" + char.ToUpper(kind[0]) + kind.Substring(1) + ".fbx").GetComponentInChildren<MeshFilter>().sharedMesh;
                    float s = f.lossyScale.x * f.GetComponent<MeshFilter>().sharedMesh.bounds.size.z / mesh.bounds.size.z;
                    f.localScale = Vector3.one * s;
                    f.GetComponent<MeshFilter>().sharedMesh = mesh;
                    r.sharedMaterial = material;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                NearOnly(school);
            }

            Transform wreck = root.Find("Underwater Life/Sunken Wreck");
            Place(L2 + "Wreck", seabed, wreck.TransformPoint(new Vector3(0f, 1.15f, 0f)), wreck.rotation, Vector3.one, true, false);
        }

        // A school swims in a circle of about 24 m. From further than 60 m, and from the shore, nobody can see it.
        internal static void NearOnly(FishSchool school)
        {
            var limit = school.gameObject.AddComponent<LODGroup>();
            limit.SetLODs(new[] { new LOD(24f * CharacterSetup.DetailBias / (2f * 60f * Mathf.Tan(30f * Mathf.Deg2Rad)), school.GetComponentsInChildren<Renderer>()) });
            limit.localReferencePoint = Vector3.zero;
            limit.size = 24f;
        }

        private static void Gulls()
        {
            foreach (Transform gull in root.Find("Beach Art/Coastal ambience").Cast<Transform>().Where(t => t.name.StartsWith("Gull")).ToArray())
            {
                Place(L2 + "Gull_Body", gull, gull.position, 0f, 1f, false, false);
                Place(L2 + "Gull_Left", gull.Find("leftWing"), gull.position, 0f, 1f, false, false);
                Place(L2 + "Gull_Right", gull.Find("rightWing"), gull.position, 0f, 1f, false, false);
            }
        }

        private static void Clouds()
        {
            Place(L2 + "Hinterland", sky, Vector3.zero, shadows: false);
            Transform turning = Group("Clouds", sky);
            turning.position = new Vector3(20f, 0f, 0f);
            turning.gameObject.AddComponent<SlowSpin>();
            for (int i = 0; i < 16; i++)
            {
                float a = i * 22.5f + 9f * Mathf.Sin(i * 3.1f), r = 170f + 60f * Mathf.Abs(Mathf.Sin(i * 1.9f));
                Vector3 p = turning.position + Quaternion.Euler(0f, a, 0f) * Vector3.forward * r + Vector3.up * (44f + 26f * Mathf.Abs(Mathf.Sin(i * 2.7f)));
                Place(L1 + "Cloud_" + "ABC"[i % 3], turning, p, a, 34f + 20f * Unit(p, 2), false, false);
            }
        }

        // ------------------------------------------------------------------ life

        private static readonly List<(Vector3 at, float radius)> used = new List<(Vector3, float)>();

        // The nearest open sand to a wish: no thing, plant, trunk, deck, waste or other group within the radius.
        private static Vector3 Open(float x, float z, float radius)
        {
            var things = new List<Bounds>();
            foreach (string group in new[] { "Palms", "Plants", "Beach things", "Shops, pier and boardwalk" })
                foreach (Transform t in root.Find("Enhanced scenery/" + group))
                {
                    if (t.name.StartsWith("L2_Court")) { things.Add(new Bounds(t.position, new Vector3(10f, 1f, 9f))); continue; }
                    bool thin = t.name.StartsWith("L2_Palm") || t.name.StartsWith("L2_Umbrella");
                    things.Add(thin ? new Bounds(t.position, Vector3.one * 0.8f) : Around(t));
                }
            for (float d = 0f; d < 12f; d += 0.5f)
                for (int i = 0; i < (d == 0f ? 1 : 16); i++)
                {
                    Vector3 p = new Vector3(x, 0f, z) + Quaternion.Euler(0f, i * 22.5f, 0f) * Vector3.forward * d;
                    if (p.x > 8.2f - radius || NearWaste(p, radius) || used.Any(u => Flat(u.at - p) < u.radius + radius)) continue;
                    if (things.Any(b => { float dx = Mathf.Max(b.min.x - p.x, 0f, p.x - b.max.x), dz = Mathf.Max(b.min.z - p.z, 0f, p.z - b.max.z); return dx * dx + dz * dz < radius * radius; })) continue;
                    used.Add((p, radius));
                    return OnGround(At(p.x, p.z), 1f);
                }
            throw new System.InvalidOperationException($"No open sand near {x}, {z}");
        }

        private static void Life()
        {
            life = Group("Beach life", root);
            used.Clear();
            Bins();
            int i = 0;
            foreach (Transform k in Kiosks()) Shop(k, i++);

            Walk("DogWalker_Omar", life, Loop("Walk by the sorting areas", -52f, 13f), 2, 1, false);
            WalkRoute near = life.Find("Walk by the sorting areas").GetComponent<WalkRoute>();
            Walk("Person_Marco", life, near, 9, 1, false);
            Walk("DogWalker_Maya", life, near, 6, -1, false);
            Walk("Walker_Kofi", life, near, 14, -1, false);
            WalkRoute south = Loop("Southern walk", -146f, -68f), north = Loop("Northern walk", 20f, 104f);
            Walk("DogWalker_Edwin", life, south, 4, 1, false);
            Walk("Person_Amir", life, south, 12, -1, false);
            Walk("DogWalker_Lena", life, north, 5, 1, false);
            Walk("Person_Asha", life, north, 14, -1, false);

            Volleyball("Volleyball", new Vector3(-6f, 0f, 30f), "Person_Lina", "Person_Jay", "Person_Mei", "Person_Sol");
            Volleyball("Volleyball in the south", new Vector3(-6f, 0f, -128f), "Person_Jay", "Person_Zara", "Person_Sol", "Person_Theo");

            Kite("Person_Zara", "Kite_Bird", -1.2f, -44.5f, 52f, 15f);
            Kite("Child_Nilu", "Kite_Diamond", -6.2f, 8.6f, 74f, 11f);
            Kite("Person_Bruno", "Kite_Star", -3.5f, 58f, 48f, 16f);
            Kite("Child_Finn", "Kite_Diamond", -4f, -100.5f, 60f, 12f);

            // Resting on loungers and towels.
            Lie("Person_Olga", "SunLounger", new Vector3(4.94f, 0f, -35.77f));
            Lie("Person_Bruno", "SunLounger", new Vector3(-8.19f, 0f, -16.57f));
            Lie("Person_Priya", "SunLounger", new Vector3(-7.72f, 0f, 17.58f));
            Lie("Person_Raj", "SunLounger", new Vector3(4.4f, 0f, 34.1f));
            Lie("Person_Nina", "BeachTowel", new Vector3(-8.58f, 0f, -8.6f));
            Lie("Person_Marco", "BeachTowel", new Vector3(5.15f, 0f, 67f));
            Lie("Person_Iris", "SunLounger", new Vector3(0.4f, 0f, -96.7f));

            Talk("Friends", life, Open(-13.2f, 2.6f, 1.4f), 0.8f, 35f, false, "Person_Elena", "Person_Theo", "Person_Iris");
            Talk("Friends by the pier", life, Open(-12f, -66f, 1.4f), 0.8f, 10f, true, "Person_Hugo", "Person_Rosa", "Person_Ken");
            Bench("Person_Greta", -19.33f, -34f, -0.42f, true);
            Bench("Person_Edwin", -19.33f, -34f, 0.42f, false);
            Bench("Person_Bea", -10.34f, 21f, 0.1f, true);
            Bench("Person_Hugo", -19.33f, 78f, 0f, true);

            foreach (Transform t in All("LifeguardTower"))
            {
                Transform deck = t.Find("Platform");
                GameObject guard = Person("Person_Tara", life, new Vector3(t.position.x + 0.72f, deck.position.y + deck.lossyScale.y / 2f, t.position.z - 0.15f), 90f, false);
                Doing(guard, "Idle", "Listen", "Idle", "Wave");
            }
            GameObject sam = Person("Person_Sam", life, Open(6.6f, -13f, 0.5f), 90f, false);
            Doing(sam, "Idle", "Phone", "Browse");
            GameObject victor = Person("Person_Victor", life, Open(6.6f, 0.5f, 0.5f), 75f, false);
            Doing(victor, "Listen", "Idle", "Phone");

            Ball("Children with a ball", Open(-10.5f, 10.5f, 2.7f), 2.4f, "Child_Leo", "Child_Ivy", "Child_Ben");
            Ball("Children by the southern towers", Open(-3f, -116f, 2.7f), 2.4f, "Child_Mia", "Child_Sam", "Child_Zuri");

            string[] gulls = { "Bird_Gull" };
            Flock("Gulls on the beach", life, At(4f, -14f), gulls, 9, 15f, (At(6.6f, -20f), 1.1f), (At(5f, -9.5f), 1f), (At(7f, 8f), 1.2f), (At(-1f, -11f), 1f), (At(6.8f, -46f), 1.1f), (At(-27f, -12f), 1f));
            Flock("Gulls on the pier", life, new Vector3(26f, 1.1f, -60f), gulls, 7, 13f, (new Vector3(20f, 1.12f, -60f), 0.9f), (new Vector3(33f, 1.12f, -60f), 0.9f), (new Vector3(43f, 1.12f, -60f), 0.9f), (At(6.6f, -78f), 1.1f), (At(5.5f, -88f), 1f));
            Flock("Gulls in the north", life, At(4f, 80f), gulls, 6, 15f, (At(6.4f, 76f), 1.1f), (At(6.8f, 90f), 1.1f), (At(0f, 84f), 1f), (At(6.6f, 52f), 1f));

            KeepClear(life);
            foreach (Transform t in life.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
        }

        private static void Bins()
        {
            Signs(root, "Level2_Beach/Models/L2_Sign_Helper", false, BeachHelper);
            var dressing = Group("Look of the sorting bins", root).gameObject.AddComponent<BinDressing>();
            // The player comes from the south in every sorting area.
            Set(dressing, ("plastic", Load(L2 + "Bin_Plastic.fbx")), ("paper", Load(L2 + "Bin_Paper.fbx")), ("organic", Load(L2 + "Bin_Organic.fbx")), ("facing", 180f));
        }

        private static WalkRoute Loop(string name, float from, float to)
        {
            // Along the boardwalk, across the sand, back along the water, across again.
            var points = new List<Vector3>();
            int n = Mathf.RoundToInt((to - from) / 8f);
            for (int i = 0; i <= n; i++) points.Add(At(-17f, Mathf.Lerp(from, to, i / (float)n), 0.2f));
            points.Add(At(-9f, to + 1.5f));
            points.Add(At(0f, to + 1.5f));
            for (int i = n; i >= 0; i--) points.Add(At(7.55f, Mathf.Lerp(from, to, i / (float)n)));
            points.Add(At(0f, from - 1.5f));
            points.Add(At(-9f, from - 1.5f));
            return Route(name, life, points, 2.5f);
        }

        private static void Shop(Transform kiosk, int index)
        {
            string[] names = { "Kottu Kade", "Thambili Hut", "Cool Scoops" }, keepers = { "Person_Nimal", "Person_Kumari", "Person_Dan" }, dishes = { "Food_Kottu", "Food_Coconut", "Food_Icecream" }, work = { "Chop", "Prepare", "Prepare" };
            string[][] guests = { new[] { "Person_Asha", "Person_Raj", "Person_Rosa", "Person_Ken" }, new[] { "Person_Lina", "Person_Nina", "Person_Mei", "Child_Ivy" }, new[] { "Child_Leo", "Person_Priya", "Person_Sam", "Child_Zuri" } };
            Transform shop = Group(names[index] + " guests", life);
            shop.position = kiosk.position;
            Quaternion front = Quaternion.Euler(0f, kiosk.eulerAngles.y, 0f);
            Vector3 Spot(float side, float ahead) => kiosk.position + front * new Vector3(side, 0f, ahead);
            float floor = Height(kiosk.position.x, kiosk.position.z) - 0.02f;

            Vector3 behind = Spot(0.1f, 0.74f);
            GameObject keeper = Person(keepers[index], shop, new Vector3(behind.x, floor + 0.125f, behind.z), front.eulerAngles.y, false);

            var line = new List<Object>();
            foreach (var (side, ahead) in new[] { (0.1f, 1.98f), (-0.55f, 2.80f), (-1.35f, 3.35f), (-2.25f, 3.6f) })
            {
                Transform q = Group("Queue " + line.Count, shop);
                q.position = OnGround(Spot(side, ahead) + Vector3.up * 0.1f, 0.8f);
                Vector3 to = line.Count == 0 ? -(front * Vector3.forward) : ((Transform)line[line.Count - 1]).position - q.position;
                to.y = 0f;
                q.rotation = Quaternion.LookRotation(to);
                line.Add(q);
            }
            var seats = new List<Object>();
            for (int table = 0; table < 2; table++)
                foreach (int s in new[] { -1, 1 })
                {
                    Vector3 c = TablePlace(kiosk, table), stool = At(c.x + s * 0.66f, c.z);
                    Transform seat = Group("Seat " + seats.Count, shop);
                    // Height that puts an average person's hips on the stool.
                    seat.SetPositionAndRotation(new Vector3(stool.x + s * 0.03f, stool.y + 0.033f, stool.z), Quaternion.Euler(0f, -s * 90f, 0f));
                    Transform stand = Group("Stand up here", seat);
                    stand.position = OnGround(At(stool.x + s * 0.2f, stool.z + (table == 0 ? 0.75f : -0.75f)), 1.3f);
                    seats.Add(seat);
                }
            var gates = new List<Object>();
            foreach (var (x, z) in new[] { (-17f, 46f), (-17f, -46f) })
            {
                Transform gate = Group("Gate " + gates.Count, shop);
                float far = Mathf.Clamp(kiosk.position.z + z, -150f, 150f);
                gate.position = OnGround(At(x, far, 0.2f), 2.5f);
                gates.Add(gate);
            }
            Connected(names[index], line.Concat(seats.Select(s => (Object)((Transform)s).GetChild(0))).Concat(gates).Select(o => ((Transform)o).position).ToArray(), true);

            var agents = new List<Object>();
            for (int g = 0; g < guests[index].Length; g++)
            {
                GameObject guest = Person(guests[index][g], shop, ((Transform)gates[g % gates.Count]).position, 0f, false);
                CharacterSetup.Agent(guest, 0.3f, guest.GetComponent<CapsuleCollider>().height);
                agents.Add(guest.GetComponent<NavMeshAgent>());
            }
            float natural = CharacterSetup.NaturalSpeed(keeper.GetComponent<Animator>(), CharacterSetup.Clip(CharacterSetup.PlayerClips + "Walking.fbx"));
            Set(shop.gameObject.AddComponent<ShopCrowd>(), ("keeper", keeper.GetComponent<Animator>()), ("cooking", work[index]), ("queue", line.ToArray()), ("food", Load(L2 + dishes[index] + ".fbx")), ("drink", index == 1),
                ("customers", agents.ToArray()), ("seats", seats.ToArray()), ("gates", gates.ToArray()), ("walkClipSpeed", natural));
        }

        private static void Volleyball(string name, Vector3 at, params string[] players)
        {
            Transform net = root.Find("Beach Props").Cast<Transform>().Where(t => t.name == "VolleyballNet").OrderBy(t => (t.position - at).sqrMagnitude).First();
            Transform court = Group(name, life);
            court.SetPositionAndRotation(net.position, net.rotation);
            var who = new List<Object>();
            var game = court.gameObject.AddComponent<VolleyballGame>();
            var so = new SerializedObject(game);
            SerializedProperty reach = so.FindProperty("reach");
            reach.arraySize = players.Length;
            for (int i = 0; i < players.Length; i++)
            {
                float z = i < 2 ? 1f : -1f, x = i % 2 == 0 ? -1.7f : 1.7f;
                GameObject g = Person(players[i], court, court.position + court.rotation * new Vector3(x, 0f, z * 2.4f), i < 2 ? 180f : 0f, false);
                who.Add(g.GetComponent<Animator>());
                SerializedProperty r = reach.GetArrayElementAtIndex(i);
                r.FindPropertyRelative("serve").vector3Value = Hands(players[i], "Serve", 0.52f, 0f, 1f, new Vector3(0f, 0.06f, 0.14f));
                r.FindPropertyRelative("bump").vector3Value = Hands(players[i], "Bump", 0.42f, 0.5f, 0.5f, new Vector3(0f, 0.16f, 0f));
                r.FindPropertyRelative("set").vector3Value = Hands(players[i], "SetBall", 0.42f, 0.5f, 0.5f, new Vector3(0f, 0.17f, 0.05f));
                r.FindPropertyRelative("spike").vector3Value = Hands(players[i], "Spike", 0.50f, 0f, 1f, new Vector3(0f, 0.07f, 0.17f));
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            GameObject ball = Place(L2 + "Ball_Volley", court, court.position + Vector3.up, 0f, 1f, false);
            OnIgnoreLayer(ball);
            Set(game, ("players", who.ToArray()), ("ball", ball.transform));
            Report.Add(name + ": " + string.Join(" ", Enumerable.Range(0, 1).Select(i => "serve " + reach.GetArrayElementAtIndex(i).FindPropertyRelative("serve").vector3Value + " bump " + reach.GetArrayElementAtIndex(i).FindPropertyRelative("bump").vector3Value
                + " set " + reach.GetArrayElementAtIndex(i).FindPropertyRelative("set").vector3Value + " spike " + reach.GetArrayElementAtIndex(i).FindPropertyRelative("spike").vector3Value)));
        }

        // Where the hands are at one moment of a clip, seen from the person's feet.
        private static Vector3 Hands(string person, string clip, float moment, float left, float right, Vector3 ball)
        {
            var g = Object.Instantiate(Load(Shared + "Prefabs/People/" + person + ".prefab"));
            g.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var animator = g.GetComponent<Animator>();
            AnimationClip c = CharacterSetup.Clip(CharacterSetup.PeopleClips, clip);
            CharacterSetup.Pose(animator, c, c.length * moment);
            Vector3 p = animator.GetBoneTransform(HumanBodyBones.LeftMiddleProximal).position * left + animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal).position * right;
            Object.DestroyImmediate(g);
            return p + ball;
        }

        private static void Kite(string person, string kite, float x, float z, float wind, float length)
        {
            GameObject g = Person(person, life, Open(x, z, 0.8f), wind, false);
            GameObject k = Place(L2 + kite, life, g.transform.position + Vector3.up * 8f, 0f, 1.25f, false, true);
            OnIgnoreLayer(k);
            var line = new GameObject("Kite string") { layer = IgnoreRaycast }.AddComponent<LineRenderer>();
            line.transform.SetParent(life, false);
            line.widthMultiplier = 0.012f;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.sharedMaterial = StringMaterial();
            Set(g.AddComponent<KiteFlyer>(), ("kite", k.transform), ("line", line), ("windYaw", wind), ("stringLength", length));
        }

        private static Material StringMaterial()
        {
            const string path = Shared + "Materials/M_Env_String.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            m.SetColor("_BaseColor", new Color(0.95f, 0.94f, 0.88f));
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        private static void Lie(string person, string on, Vector3 near)
        {
            Transform bed = All(on).OrderBy(t => Flat(t.position - near)).First();
            bool lounger = on == "SunLounger";
            float yaw = bed.eulerAngles.y + (lounger ? 180f : 0f); // feet to the front of the model
            string clip = lounger ? "LieBack" : "LieFlat";
            GameObject g = Person(person, life, bed.position, yaw, false);
            float size = Size(g) / 0.64f, top = lounger ? 0.47f : 0.03f;
            // Hips rest where the back of the lounger begins.
            g.transform.position = bed.position + g.transform.forward * (lounger ? -0.24f : 0.05f) + Vector3.up * (top + 0.10f * size - HipHeight(person, clip));
            Doing(g, clip);
        }

        private static void Bench(string person, float x, float z, float side, bool coffee)
        {
            Transform bench = root.Find("Enhanced scenery/Beach things").Cast<Transform>().Where(t => t.name.StartsWith("L2_Bench")).OrderBy(t => Flat(t.position - new Vector3(x, 0f, z))).First();
            Sit(person, life, bench.TransformPoint(new Vector3(side, 0.478f, 0.272f)), bench.eulerAngles.y, coffee, bench.position.y);
        }

        private static void Ball(string name, Vector3 center, float radius, params string[] children)
        {
            Transform group = Group(name, life);
            group.position = center;
            var who = new List<Object>();
            for (int i = 0; i < children.Length; i++)
            {
                float a = 25f + 360f * i / children.Length;
                who.Add(Person(children[i], group, center + Quaternion.Euler(0f, a, 0f) * Vector3.forward * radius * 0.62f, a + 180f, false).GetComponent<Animator>());
            }
            GameObject ball = Place(L2 + "Ball_Beach", group, center, 0f, 1f, false);
            OnIgnoreLayer(ball);
            Transform pivot = Group("Ball", group);
            pivot.position = center + Vector3.up * 0.2f;
            ball.transform.SetParent(pivot, true); // the model stands on its lowest point, the game turns it around its middle
            Set(group.gameObject.AddComponent<BallGame>(), ("children", who.ToArray()), ("ball", pivot), ("radius", radius), ("ballRadius", 0.2f));
        }

        // ------------------------------------------------------------------ the player's boat

        [MenuItem("Tools/EcoClean Enhanced/Give The Boat Its New Look")]
        internal static void BoatLook()
        {
            GameObject boat = PrefabUtility.LoadPrefabContents(BoatPath);
            try
            {
                Transform hull = boat.transform.Find("Hull");
                if (hull.Find("L2_Boat_Player") != null) throw new System.InvalidOperationException("The boat already has its new look.");
                foreach (Transform c in hull.Cast<Transform>().ToArray()) Object.DestroyImmediate(c.gameObject); // plain boxes without colliders or scripts
                GameObject look = Place(L2 + "Boat_Player", hull, hull.position, hull.eulerAngles.y, 1f, false);
                look.transform.localPosition = new Vector3(0f, 0f, 0.05f);
                PrefabUtility.SaveAsPrefabAsset(boat, BoatPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(boat); }
        }
    }
}
