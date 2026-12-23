using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using static EcoClean.Environment.Enhanced.EditorTools.LevelTools;

namespace EcoClean.Environment.Enhanced.EditorTools
{
    // Rebuilds EcoCityLevel.prefab from its original version: buildings, streets, vehicles, park, metro station and train get
    // their Blender models at the same places, and the people their new lives. The City scene file itself is not changed.
    // Start from the untouched prefab (restore it from git); running it twice on one prefab is refused.
    // Traffic, signals, train, crossings and their colliders stay; only what is drawn is exchanged.
    internal static class CityLevelBuilder
    {
        private const string PrefabPath = "Assets/Prefabs/Environment/City/EcoCityLevel.prefab";
        private const string ScenePath = "Assets/Scenes/City.unity";
        private const string L3 = "Assets/EnvironmentEnhanced/Level3_City/Models/L3_";
        private const string Buildings = "Assets/EnvironmentEnhanced/Level3_City/Models/Buildings/L3_";
        private const string Vehicles = "Assets/EnvironmentEnhanced/Level3_City/Models/Vehicles/L3_";
        private const string L1 = "Assets/EnvironmentEnhanced/Level1_Park/Models/L1_";
        private const string Ground = "Assets/EnvironmentEnhanced/Level3_City/Navigation/L3_City_Ground.asset";
        private const string Riders = "Assets/EnvironmentEnhanced/Level3_City/Models/Riders/";
        private const float Pavement = 0.12f, ShopDepth = 12f;
        private static readonly Vector3 Fountain = new Vector3(-26f, Pavement, -26f), Pond = new Vector3(-38.6f, Pavement, -36.6f);
        private static readonly Bounds Walkable = new Bounds(new Vector3(0f, 1.2f, 0f), new Vector3(119f, 4.6f, 119f));

        // Where the game puts its sorting bins and waste (CityLevelBootstrap).
        private static readonly Bounds[] SortingAreas =
        {
            new Bounds(new Vector3(17.5f, 0f, 11.6f), new Vector3(6.4f, 9f, 4.4f)), new Bounds(new Vector3(-26f, 0f, -13.1f), new Vector3(6.4f, 9f, 4.4f)), new Bounds(new Vector3(-13.1f, 0f, -26f), new Vector3(4.4f, 9f, 6.4f)),
        };

        private static Transform root, city, streets, buildings, trees, props, park, metro, life;

        [MenuItem("Tools/EcoClean Enhanced/Build City Level (from the original prefab)")]
        internal static void Build()
        {
            Report.Clear();
            GameObject contents = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                root = contents.transform;
                if (root.Find("Enhanced scenery") != null) throw new System.InvalidOperationException("The City is already built. Restore the original prefab first.");
                city = root.Find("EcoCity");
                // The level becomes one self-contained prefab; the block and prop prefabs it was made of stay as they are.
                foreach (Transform t in root.Cast<Transform>().ToArray())
                    if (PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)) PrefabUtility.UnpackPrefabInstance(t.gameObject, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                Scenery();
                PrefabUtility.SaveAsPrefabAsset(contents, PrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(contents); }

            EditorSceneManager.OpenScene(ScenePath);
            Transform placed = GameObject.Find("EcoCityLevel").transform;
            NavMeshData data = SaveGround(WalkableGround.Build(Walkable, 0.08f, 0.20f, Closed(), placed.Find("EcoCity/CityTraffic"), placed.Find("Enhanced scenery/Sky")), Ground);
            AssetDatabase.SaveAssets();

            contents = PrefabUtility.LoadPrefabContents(PrefabPath);
            NavMeshDataInstance walk = NavMesh.AddNavMeshData(data);
            try
            {
                root = contents.transform;
                city = root.Find("EcoCity");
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
            Debug.Log("City level built.\n" + string.Join("\n", Report));
        }

        // Nobody walks on the roads except over the four crossings (5.3 to 9.1 m from the junction), nor through pond and stairs.
        private static Bounds[] Closed()
        {
            var closed = new List<Bounds> { new Bounds(Vector3.zero, new Vector3(9.4f, 2f, 9.4f)), new Bounds(Pond, new Vector3(12.6f, 2f, 15f)), new Bounds(new Vector3(11f, -1f, 14.2f), new Vector3(4.6f, 5f, 10.6f)) };
            foreach (int s in new[] { -1, 1 })
            {
                closed.Add(new Bounds(new Vector3(s * 34.6f, 0f, 0f), new Vector3(50.6f, 2f, 8.2f)));
                closed.Add(new Bounds(new Vector3(0f, 0f, s * 34.6f), new Vector3(8.2f, 2f, 50.6f)));
            }
            // People walk around the bins and the waste in front of them, which appears while the game runs.
            foreach (Bounds b in SortingAreas) closed.Add(new Bounds(new Vector3(b.center.x, 0f, b.center.z), new Vector3(b.size.x - 1f, 2f, b.size.z - 1f)));
            return closed.ToArray();
        }

        // ------------------------------------------------------------------ scenery

        private static IEnumerable<Transform> All(string name) => city.GetComponentsInChildren<Transform>(true).Where(t => t != null && t.name == name).ToArray();

        private static void Scenery()
        {
            Transform scenery = Group("Enhanced scenery", root);
            streets = Group("Streets", scenery);
            buildings = Group("Buildings", scenery);
            trees = Group("Trees and flowers", scenery);
            props = Group("Street furniture", scenery);
            park = Group("City park", scenery);
            metro = Group("Metro station", scenery);
            Transform sky = Group("Sky", scenery);

            Streets();
            Houses();
            Furniture();
            CityPark();
            Trees();
            Metro();
            Train();
            Traffic();
            Place(L3 + "Surroundings", sky, Vector3.zero, shadows: false);
            Clouds(sky);

            foreach (Transform t in All("Pedestrians")) Object.DestroyImmediate(t.gameObject); // replaced by the new pedestrians
            RetireOldVisuals(city, t => t.name == "Shop door" && t.parent.name != "CitySubway" && KeepName(t) || t.name == "Underground sun blocker" || t.name == "Rider" || t.name.StartsWith("CityBlock") || t.name.StartsWith("City")
                || t.IsChildOf(scenery) || Referenced(t) || t.GetComponentInParent<CityVehicle>(true) != null && t.GetComponent<Renderer>() == null);
            Report.Add("vehicles: " + city.GetComponentsInChildren<CityVehicle>(true).Length + ", people doors kept: " + All("Shop door").Count());
        }

        // The self test looks for shop doors by name, so the objects stay without their old look.
        private static bool KeepName(Transform t)
        {
            foreach (Component c in t.GetComponents<Component>()) if (c is MeshRenderer) Object.DestroyImmediate(c);
            foreach (Component c in t.GetComponents<Component>()) if (c is MeshFilter) Object.DestroyImmediate(c);
            return true;
        }

        private static readonly HashSet<string> Markers = new HashSet<string> { "Door bay", "Rider spot", "Plaza point", "Stairs exit", "Stairs top", "Stairs bottom", "Platform point", "Shop door", "Wheel" };
        private static bool Referenced(Transform t) => Markers.Contains(t.name) && t.GetComponent<Renderer>() == null;

        private static void Streets()
        {
            Place(L3 + "Roads", streets, Vector3.zero, shadows: false);
            foreach (string b in new[] { "Plaza", "NW", "SE" }) Place(L3 + "Pavement_" + b, streets, Vector3.zero, shadows: false);
            // The last shops stand beyond the old pavement; it now runs on to the tunnels, with solid ground under it.
            GameObject ends = Place(L3 + "Pavement_Ends", streets, Vector3.zero, shadows: false);
            foreach (int x in new[] { -1, 1 })
                foreach (int z in new[] { -1, 1 })
                {
                    Solid(ends, new Vector3(x * 53f, Pavement - 0.25f, z * 6.18f), new Vector3(14f, 0.5f, 4.36f));
                    Solid(ends, new Vector3(x * 6.18f, Pavement - 0.25f, z * 53f), new Vector3(4.36f, 0.5f, 14f));
                }
            for (int i = 0; i < 4; i++) Place(L3 + "Road_Tunnel", streets, Vector3.zero, i * 90f);
            foreach (Transform t in All("Railing"))
            {
                bool alongZ = t.localScale.z > t.localScale.x;
                float length = Mathf.Max(t.localScale.x, t.localScale.z);
                float yaw = alongZ ? 90f : 0f;
                Vector3 p = new Vector3(t.position.x, Pavement, t.position.z), way = alongZ ? Vector3.forward : Vector3.right;
                if (length < 12f) Detail(Place(L3 + "Railing_10", streets, p, yaw), 0.16f, 0.014f, 0.07f);
                else foreach (int s in new[] { -1, 1 }) Detail(Place(L3 + "Railing_11", streets, p + way * (s * 5.5f), yaw), 0.16f, 0.014f, 0.07f);
            }
            foreach (Transform t in All("StreetLamp"))
            {
                Vector3 p = t.position, road = Mathf.Abs(p.x) < 6f ? new Vector3(-p.x, 0f, 0f) : new Vector3(0f, 0f, -p.z);
                Detail(Place(L3 + "Lamp_Street", streets, p, Mathf.Atan2(road.x, road.z) * Mathf.Rad2Deg), 0f, 0.02f, 0.10f);
            }
            var lamp = AssetDatabase.LoadAssetAtPath<Material>(Shared + "Materials/M_Env_Lamp.mat");
            foreach (TrafficLightHead head in city.GetComponentsInChildren<TrafficLightHead>())
            {
                Transform t = head.transform;
                Place(L3 + "Signal_Pole", t, t.position, t.rotation, Vector3.one);
                Renderer Lens(string model, Vector3 at, Quaternion turn, float scale)
                {
                    GameObject g = Place(L3 + model, t, t.TransformPoint(at), turn, Vector3.one * scale, false, false);
                    Renderer r = g.GetComponentInChildren<Renderer>();
                    r.sharedMaterial = lamp;
                    return r;
                }
                Quaternion front = t.rotation, side = t.rotation * Quaternion.Euler(0f, 90f, 0f);
                Renderer red = Lens("Signal_Lens", new Vector3(0f, 4.25f, 0.315f), front, 1f), yellow = Lens("Signal_Lens", new Vector3(0f, 3.68f, 0.315f), front, 1f), green = Lens("Signal_Lens", new Vector3(0f, 3.11f, 0.315f), front, 1f);
                Place(L3 + "Signal_Walk", t, t.TransformPoint(new Vector3(0f, 2.62f, 0f)), side, Vector3.one);
                Renderer stop = Lens("Signal_Stop", new Vector3(0.545f, 2.80f, 0f), side, 1f), go = Lens("Signal_Go", new Vector3(0.545f, 2.42f, 0f), side, 1f);
                Set(head, ("red", red), ("yellow", yellow), ("green", green), ("pedStop", stop), ("pedWalk", go));
            }
        }

        private static void Houses()
        {
            foreach (Transform b in city.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Building ")).ToArray())
            {
                bool shop = b.Find("Shop door") != null;
                string name = (shop ? "Shop_" : "Block_") + Mathf.RoundToInt(b.position.x) + "_" + Mathf.RoundToInt(b.position.z);
                GameObject g = Place(Buildings + name, buildings, b.position, b.eulerAngles.y);
                Detail(g, 0.42f, 0.01f);
                if (!shop) continue;
                // Shops of the side streets had width and depth swapped: they overlapped their neighbours and hid the doors.
                bool sideStreet = Mathf.RoundToInt(b.eulerAngles.y) % 180 != 0;
                var body = b.Find("Body").GetComponent<BoxCollider>();
                if (sideStreet) body.size = new Vector3(body.size.z, body.size.y, body.size.x);
                Transform door = b.Find("Shop door");
                door.position = b.TransformPoint(new Vector3(Mathf.Min(b.InverseTransformPoint(door.position).x, Width(b) / 2f - 0.9f), 1.2f, ShopDepth / 2f + 0.1f));
            }
            foreach (string path in System.IO.Directory.GetFiles("Assets/EnvironmentEnhanced/Level3_City/Models/Buildings", "L3_Skyline_*.fbx"))
                Place(path.Replace('\\', '/').Replace(".fbx", ""), buildings, Vector3.zero, shadows: false);
        }

        private static void Furniture()
        {
            foreach (Transform t in All("BusShelter"))
            {
                Detail(Place(L3 + "Bus_Shelter", props, t.position, t.eulerAngles.y), 0f, 0.02f, 0.10f);
                // The back wall stands 10 cm nearer to the road, so people can pass between shelter and shops.
                foreach (Transform c in t)
                {
                    Vector3 at = t.InverseTransformPoint(c.position);
                    if ((c.name == "Post" && at.z < 0f) || c.name == "Back glass") c.position = t.TransformPoint(new Vector3(at.x, at.y, c.name == "Post" ? -0.70f : -0.68f));
                }
            }
            foreach (var (old, model) in new[] { ("RecyclingBinBlue", "Recycle_Plastic"), ("RecyclingBinYellow", "Recycle_Paper"), ("RecyclingBinGreen", "Recycle_Organic") })
                foreach (Transform t in All(old))
                {
                    // Beside the shops the old ones stood half inside the wall.
                    if (Mathf.Abs(t.position.x) < 12f && !(t.position.x < 0f && t.position.z < 0f)) t.position += new Vector3(0f, 0f, -Mathf.Sign(t.position.z) * 0.32f);
                    Detail(Place(L3 + model, props, t.position, t.position.z > 0f ? 180f : 0f), 0.13f, 0.014f, 0.05f);
                }
            foreach (Transform t in All("Bench").Where(t => t.parent.name.StartsWith("CityBlock")))
            {
                if (Flat(t.position - Fountain) < 6f)
                {
                    // Four benches stood inside the old basin. They now ring it, between the paths.
                    Vector3 out_ = t.position - Fountain;
                    float a = Mathf.Atan2(out_.x, out_.z) * Mathf.Rad2Deg + 45f;
                    t.SetPositionAndRotation(Fountain + Quaternion.Euler(0f, a, 0f) * Vector3.forward * 8.1f, Quaternion.Euler(0f, a + 180f, 0f));
                    Report.Add($"moved a bench out of the fountain to {t.position.x:F1}, {t.position.z:F1}");
                }
                Detail(Place(L3 + "Bench", props, t.position, t.eulerAngles.y), 0.13f, 0.014f, 0.05f);
            }
            // New small things, clear of the ways to the station, the sorting areas and the shop doors.
            void Solidly(string model, float x, float z, float yaw, Vector3 size, float near = 0.12f) => Solid(Detail(Place(L3 + model, props, new Vector3(x, Pavement, z), yaw), near, 0.012f, 0.05f), new Vector3(0f, size.y / 2f, 0f), size);
            foreach (var (x, z, v) in new[] { (15.0f, 20.6f, "A"), (24.6f, 15.8f, "B"), (15.0f, 24.6f, "B"), (24.6f, 18.4f, "A"), (-5.2f, 9.8f, "A"), (5.2f, -9.9f, "B"), (-17.6f, 5.1f, "B"), (13.6f, -5.1f, "A") }) 
            {
                GameObject planter = Detail(Place(L3 + "Planter_" + v, props, new Vector3(x, Pavement, z), 0f), 0.12f, 0.012f, 0.05f);
                var round = planter.AddComponent<CapsuleCollider>();
                round.radius = 0.6f;
                round.height = 1.8f;
                round.center = Vector3.up * 0.4f;
            }
            Solidly("Newsstand", 17.6f, 18.6f, 180f, new Vector3(2.5f, 2.5f, 1.3f), 0.2f);
            foreach (var (x, z) in new[] { (28.5f, 4.95f), (-4.95f, 28.0f), (4.95f, -29f), (-29.5f, -4.95f) }) Solidly("Hydrant", x, z, x * z > 0 ? 0f : 90f, new Vector3(0.35f, 0.7f, 0.35f), 0f);
            foreach (var (x, z, yaw) in new[] { (-28.6f, 5.0f, 180f), (16.6f, -5.0f, 0f) }) Solidly("Post_Box", x, z, yaw, new Vector3(0.5f, 1.45f, 0.5f), 0f);
        }

        private static void CityPark()
        {
            Place(L3 + "Park_Ground", park, Vector3.zero, shadows: false);
            Place(L3 + "Pond", park, Vector3.zero);
            Place(L3 + "Pond_Water", park, Vector3.zero, still: false, shadows: false);
            foreach (var (x, z, v) in new[] { (-41.6f, -33.4f, "A"), (-36.4f, -39.8f, "B"), (-41.0f, -40.6f, "A") }) Place(L1 + "Lily_" + v, park, new Vector3(x, Pavement + 0.08f, z), x * 30f, 1.1f, shadows: false);
            foreach (var (x, z, v) in new[] { (-44.4f, -38.6f, "A"), (-43.4f, -42.0f, "B"), (-34.0f, -42.0f, "A"), (-43.6f, -31.0f, "B") }) Detail(Place(L1 + "Reeds_" + v, park, new Vector3(x, Pavement, z), x * 40f, 0.95f), 0f, 0.025f);

            GameObject fountain = Place(L1 + "Fountain", park, Fountain, 0f, 1f);
            Bounds b = Around(fountain.transform);
            float fit = 4.9f / Mathf.Max(b.extents.x, b.extents.z);
            fountain.transform.localScale = Vector3.one * fit;
            Place(L1 + "Fountain_Water", park, Fountain, Quaternion.identity, Vector3.one * fit, false, false);
            Report.Add($"fountain scaled by {fit:F2}");
            // The colliders of the old, wider basin and of the old pond rim go; an octagon of two boxes fits the new basin.
            foreach (string old in new[] { "Fountain basin", "Fountain stem", "Pond rim" }) foreach (Transform t in All(old)) Object.DestroyImmediate(t.GetComponent<Collider>());
            Transform rim = Group("Fountain collision", park);
            rim.position = Fountain;
            Solid(rim.gameObject, new Vector3(0f, 0.45f, 0f), new Vector3(8.8f, 0.9f, 4.4f));
            foreach (float a in new[] { 45f, 90f, 135f })
            {
                Transform side = Group("Side", rim);
                side.localRotation = Quaternion.Euler(0f, a, 0f);
                Solid(side.gameObject, new Vector3(0f, 0.45f, 0f), new Vector3(8.8f, 0.9f, 4.4f));
            }
            foreach (Transform t in All("Fence N").Concat(All("Fence W")))
                for (int i = 0; i < 7; i++)
                {
                    float along = -43f + 6f * i;
                    Detail(Place(L3 + "Park_Fence", park, t.name == "Fence N" ? new Vector3(along, Pavement, -46.2f) : new Vector3(-46.2f, Pavement, along), t.name == "Fence N" ? 0f : 90f), 0.12f, 0.014f, 0.06f);
                }
        }

        private static bool OnPath(Vector3 p, float room) => Mathf.Abs(p.x - Fountain.x) < 1.25f + room || Mathf.Abs(p.z - Fountain.z) < 1.25f + room || Flat(p - Fountain) < 9.2f + room
            || Mathf.Pow((p.x - Pond.x) / (7f + room), 2f) + Mathf.Pow((p.z - Pond.z) / (8.2f + room), 2f) < 1f || SortingAreas.Any(a => Mathf.Abs(p.x - a.center.x) < a.extents.x + room && Mathf.Abs(p.z - a.center.z) < a.extents.z + room);

        private static void Trees()
        {
            var leaves = AssetDatabase.LoadAssetAtPath<Material>(Shared + "Materials/M_Env_Leaves.mat");
            Transform[] all = city.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Tree_") || t.name == "Bush").ToArray();
            int moved = 0;
            foreach (Transform t in all)
            {
                bool inPark = t.position.x < -7f && t.position.z < -7f;
                if (inPark && OnPath(t.position, 0.7f)) { Move(t, all, 0.7f); moved++; }
                Bounds b = Around(t);
                Vector3 p = t.position;
                string model;
                float height;
                if (t.name == "Bush") { model = L1 + "Bush_" + "AE"[Pick(p, 2)]; height = 1.25f; }
                else if (t.name == "Tree_Pine") { model = L3 + "Tree_Pine_" + "AB"[Pick(p, 2)]; height = 6.4f; }
                else if (t.name == "Tree_Birch") { model = L3 + "Tree_Birch_" + "AB"[Pick(p, 2)]; height = 8.2f; }
                else if (b.size.y < 4f) { model = L3 + "Tree_Street_" + "ABC"[Pick(p, 3)]; height = 3.6f; }
                else { model = L3 + "Tree_" + new[] { "Oak_A", "Oak_B", "Oak_C", "Maple_A", "Maple_B" }[Pick(p, 5)]; height = Pick(p, 5) < 3 ? 5.3f : 4.6f; }
                float scale = Mathf.Clamp(b.size.y / height, 0.75f, 1.45f);
                GameObject g = Detail(Place(model, trees, p, model.Contains("Street") ? 90f * Pick(p, 4) : 360f * Unit(p, 1), scale), 0.38f, 0.010f, 0.125f);
                // The fader looks for this list of leaves; every detail level belongs to it.
                var fade = t.GetComponent<FoliageFadeGroup>();
                if (t.name == "Bush") foreach (Renderer r in g.GetComponentsInChildren<Renderer>()) r.sharedMaterial = leaves;
                if (fade != null) Set(fade, ("leaves", g.GetComponentsInChildren<Renderer>().Cast<Object>().ToArray()));
            }
            Report.Add(moved + " park trees moved off paths, pond or sorting areas");

            string[] kinds = { "Daisy", "Tulip", "Poppy", "Lavender", "Bluebell" };
            foreach (Transform t in All("Flower"))
            {
                Vector3 p = t.position;
                foreach (Transform c in t.Cast<Transform>().ToArray()) Object.DestroyImmediate(c.gameObject);
                Object.DestroyImmediate(t.gameObject);
                if (OnPath(p, 0.3f)) continue;
                // A small bed of one kind instead of a single ball on a stick.
                for (int i = 0; i < 4; i++)
                {
                    Vector3 q = p + Quaternion.Euler(0f, i * 90f + 360f * Unit(p, 9), 0f) * Vector3.forward * (0.28f + 0.2f * Unit(p, i));
                    GameObject f = Place(L1 + "Flower_" + kinds[Pick(p, 5)], trees, q, 360f * Unit(q, 1), 0.95f + 0.3f * Unit(q, 2), shadows: false);
                    f.name = "Flower";
                    Detail(f, 0.075f, 0.018f);
                }
            }
        }

        private static void Move(Transform t, Transform[] others, float room)
        {
            Vector3 p = t.position;
            for (float d = 0.5f; d < 16f; d += 0.5f)
                for (int i = 0; i < 24; i++)
                {
                    Vector3 q = p + Quaternion.Euler(0f, i * 15f, 0f) * Vector3.forward * d;
                    if (q.x < -45f || q.x > -7.4f || q.z < -45f || q.z > -7.4f || OnPath(q, room) || others.Any(o => o != null && o != t && Flat(o.position - q) < 2.6f)) continue;
                    t.position = q;
                    return;
                }
            throw new System.InvalidOperationException("No free lawn near " + t.name + " at " + p);
        }

        private static void Metro()
        {
            Place(L3 + "Metro_Entrance", metro, Vector3.zero);
            Place(L3 + "Station", metro, Vector3.zero, shadows: false);
            Place(L3 + "Station_Lights", metro, Vector3.zero, shadows: false);
            Place(L3 + "Rail_Tunnel", metro, Vector3.zero, shadows: false);
            Transform subway = city.Find("CitySubway");
            foreach (var (x, z) in new[] { (15.2f, 19.6f), (20.0f, 19.6f), (24.6f, 19.6f) })
            {
                Transform c = Group("Column collision", metro);
                c.position = new Vector3(x, -3.2f, z);
                var solid = c.gameObject.AddComponent<CapsuleCollider>();
                solid.radius = 0.3f;
                solid.height = 5.6f;
            }
            foreach (var (x, z, sx, sz) in new[] { (17.6f, 8.75f, 2.2f, 0.6f), (20.4f, 8.75f, 2.2f, 0.6f), (25.35f, 13.2f, 0.6f, 2.2f), (8.55f, 21.0f, 0.9f, 1.0f), (8.55f, 19.9f, 0.9f, 1.0f) })
            {
                Transform c = Group("Station furniture collision", metro);
                c.position = new Vector3(x, -5.5f, z);
                Solid(c.gameObject, Vector3.zero, new Vector3(sx, x < 9f ? 3f : 1f, sz));
            }
            foreach (Transform t in subway) if (t.name.StartsWith("Label")) t.gameObject.SetActive(false);
        }

        private static void Train()
        {
            Transform train = city.GetComponentInChildren<SubwayTrain>().transform;
            foreach (Transform t in train.Cast<Transform>().Where(t => t.name == "Carriage").ToArray())
            {
                Place(L3 + "Train_Carriage", t, t.position, 0f, 1f, false);
                foreach (Transform leaf in t.Cast<Transform>().Where(c => c.name == "Door leaf").ToArray())
                {
                    foreach (Transform c in leaf.Cast<Transform>().ToArray()) Object.DestroyImmediate(c.gameObject);
                    // The leaf object is a stretched cube that carries collider and movement; undo the stretch for the model.
                    GameObject g = Place(L3 + "Train_Door", leaf, leaf.position, 0f, 1f, false);
                    Vector3 s = leaf.lossyScale;
                    g.transform.localScale = new Vector3(1f / s.x, 1f / s.y, 1f / s.z);
                }
            }
            Transform engine = train.Find("Engine");
            Place(L3 + "Train_Engine", engine, engine.position, 0f, 1f, false);
        }

        private static readonly string[] CarModels = { "Car_Hatch_A", "Car_Sedan_A", "Car_Taxi_A", "Car_SUV_A", "Car_Hatch_B", "Car_Sedan_C", "Tuk_A", "Car_SUV_B", "Car_Sedan_B", "Car_Hatch_C", "Tuk_B", "Car_Taxi_A", "Car_Hatch_A", "Car_SUV_A" };
        private static readonly string[] VanModels = { "Van_Box_A", "Van_People_A", "Van_Box_B", "Van_People_B", "Van_Box_A", "Van_People_A" };

        private static void Traffic()
        {
            Mesh[] drivers = new[] { "Person_Victor", "Person_Rosa", "Person_Ken", "Person_Amir" }.Select(p => CharacterSetup.Frozen(p, "Drive", 0.4f, Riders + p + "_Drive.asset")).ToArray();
            Mesh[] riders = new[] { "Person_Elena", "Person_Sam", "Person_Bea", "Person_Iris" }.Select(p => CharacterSetup.Frozen(p, "SitIdle", 0.4f, Riders + p + "_Sit.asset")).ToArray();
            string[] driverNames = { "Person_Victor", "Person_Rosa", "Person_Ken", "Person_Amir" }, riderNames = { "Person_Elena", "Person_Sam", "Person_Bea", "Person_Iris" };
            int cars = 0, vans = 0, buses = 0, seats = 0;
            foreach (CityVehicle v in city.GetComponentsInChildren<CityVehicle>(true).OrderBy(v => v.name))
            {
                bool van = v.name.StartsWith("Van");
                string model = v.IsBus ? (buses++ % 2 == 0 ? "Bus_A" : "Bus_B") : van ? VanModels[vans++ % 6] : CarModels[cars++ % 14];
                bool tuk = model.StartsWith("Tuk");
                Transform t = v.transform;
                var so = new SerializedObject(v);
                Transform[] wheels = Enumerable.Range(0, so.FindProperty("wheels").arraySize).Select(i => (Transform)so.FindProperty("wheels").GetArrayElementAtIndex(i).objectReferenceValue).ToArray();
                foreach (Transform c in t.Cast<Transform>().ToArray()) if (!wheels.Contains(c) && c.GetComponent<AudioSource>() == null) Object.DestroyImmediate(c.gameObject);

                GameObject body = Place(Vehicles + model, t, t.position, t.rotation, Vector3.one, false);
                float radius = v.IsBus ? 0.48f : van ? 0.38f : tuk ? 0.26f : 0.34f, side = v.IsBus ? 1.06f : van ? 0.80f : tuk ? 0.54f : 0.76f, front = v.IsBus ? 2.95f : van ? 1.55f : tuk ? 0.98f : 1.28f, back = v.IsBus ? -2.75f : van ? -1.45f : tuk ? -0.84f : -1.28f;
                Vector3[] places = tuk ? new[] { new Vector3(front, radius, 0f), new Vector3(back, radius, -side), new Vector3(back, radius, side) }
                    : new[] { new Vector3(front, radius, -side), new Vector3(front, radius, side), new Vector3(back, radius, -side), new Vector3(back, radius, side) };
                for (int i = 0; i < wheels.Length; i++)
                {
                    if (i >= places.Length) { Object.DestroyImmediate(wheels[i].gameObject); continue; }
                    foreach (Transform c in wheels[i].Cast<Transform>().ToArray()) Object.DestroyImmediate(c.gameObject);
                    wheels[i].localPosition = places[i];
                    wheels[i].localRotation = Quaternion.identity;
                    wheels[i].localScale = Vector3.one;
                    Place(Vehicles + "Wheel_" + (v.IsBus ? "Bus" : van ? "Van" : tuk ? "Tuk" : "Car"), wheels[i], wheels[i].position, wheels[i].rotation, Vector3.one, false);
                }
                Set(v, ("wheels", wheels.Take(places.Length).Cast<Object>().ToArray()), ("wheelRadius", radius));
                if (tuk)
                {
                    Set(v, ("length", 2.9f));
                    var box = t.GetComponent<BoxCollider>();
                    box.size = new Vector3(2.8f, 1.7f, 1.4f);
                    box.center = new Vector3(0f, 0.85f, 0f);
                }

                // People inside: everyone sits low enough to fit under the roof.
                void Rider(Mesh mesh, string skin, Vector3 hips, float scale)
                {
                    var g = new GameObject("Rider", typeof(MeshFilter), typeof(MeshRenderer));
                    g.transform.SetParent(body.transform, false);
                    g.transform.localPosition = hips;
                    g.transform.localRotation = Quaternion.Euler(0f, 90f, 0f); // vehicles look along +X
                    g.transform.localScale = Vector3.one * scale;
                    g.GetComponent<MeshFilter>().sharedMesh = mesh;
                    var r = g.GetComponent<MeshRenderer>();
                    r.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(Shared + "Materials/Characters/M_" + skin + ".mat");
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                int d = (cars + vans * 2 + buses * 3) % 4;
                bool suv = model.Contains("SUV");
                if (v.IsBus)
                {
                    Rider(drivers[d], driverNames[d], new Vector3(3.36f, 1.22f, -0.62f), 0.80f);
                    foreach (var (x, z) in new[] { (1.72f, 0.72f), (0.62f, -0.72f), (-1.58f, -0.72f), (-2.68f, 0.72f), (-3.68f, -0.72f) }) { int r = seats++ % 4; Rider(riders[r], riderNames[r], new Vector3(x, 1.20f, z), 0.80f); }
                }
                else if (van)
                {
                    Rider(drivers[d], driverNames[d], new Vector3(0.72f, 0.92f, -0.42f), 0.74f);
                    if (model.Contains("People")) foreach (var (x, z) in new[] { (-0.26f, 0.40f), (-1.04f, -0.42f), (-1.82f, 0.35f) }) { int r = seats++ % 4; Rider(riders[r], riderNames[r], new Vector3(x, 0.88f, z), 0.72f); }
                }
                else if (tuk)
                {
                    Rider(drivers[d], driverNames[d], new Vector3(0.14f, 0.68f, 0f), 0.70f);
                    int r = seats++ % 4;
                    Rider(riders[r], riderNames[r], new Vector3(-0.80f, 0.74f, 0.26f), 0.68f);
                }
                else
                {
                    Rider(drivers[d], driverNames[d], new Vector3(-0.20f, suv ? 0.74f : 0.62f, -0.38f), suv ? 0.72f : 0.62f);
                    if (cars % 3 == 0) { int r = seats++ % 4; Rider(riders[r], riderNames[r], new Vector3(-0.20f, suv ? 0.74f : 0.62f, 0.38f), suv ? 0.72f : 0.62f); }
                }
                Detail(body, 0.16f, 0.012f, 0.05f);
                foreach (Transform w in wheels.Take(places.Length)) Detail(w.GetChild(0).gameObject, 0f, 0.012f);
            }
        }

        private static void Clouds(Transform sky)
        {
            Transform turning = Group("Clouds", sky);
            turning.gameObject.AddComponent<SlowSpin>();
            for (int i = 0; i < 14; i++)
            {
                float a = i * 25.7f + 9f * Mathf.Sin(i * 3.1f), r = 110f + 70f * Mathf.Abs(Mathf.Sin(i * 1.9f));
                Vector3 p = Quaternion.Euler(0f, a, 0f) * Vector3.forward * r + Vector3.up * (70f + 24f * Mathf.Abs(Mathf.Sin(i * 2.7f)));
                Place(L1 + "Cloud_" + "ABC"[i % 3], turning, p, a, 34f + 18f * Unit(p, 2), false, false);
            }
        }

        // ------------------------------------------------------------------ life

        private static void Life()
        {
            life = Group("City life", root);
            Signs(root, "Level3_City/Models/L3_Mark_Helper", true, CityHelper);
            var dressing = Group("Look of the sorting bins", root).gameObject.AddComponent<BinDressing>();
            Set(dressing, ("plastic", Load(L3 + "Bin_Plastic.fbx")), ("paper", Load(L3 + "Bin_Paper.fbx")), ("organic", Load(L3 + "Bin_Organic.fbx")), ("facing", 180f), ("facingBySector", new[] { 180f, 0f, 90f }));

            Pedestrians();
            Station();
            AtTheBusStops();

            Talk("Friends on the plaza", life, OnGround(new Vector3(21.6f, Pavement, 17.0f)), 0.8f, 20f, true, "Person_Nina", "Person_Hugo", "Person_Zara");
            Talk("Neighbours", life, OnGround(new Vector3(-17.2f, Pavement, -17.4f)), 0.75f, 80f, true, "Person_Greta", "Person_Edwin");
            GameObject seller = Person("Person_Bruno", life, new Vector3(17.6f, Pavement + 0.01f, 18.55f), 180f, false);
            Doing(seller, "Prepare", "Listen", "Idle", "Prepare");
            foreach (var (person, x, z, yaw, doing) in new[] { ("Person_Lena", 27.3f, 20.4f, 200f, "Phone"), ("Person_Theo", -8.4f, -16.2f, 240f, "Phone") })
            {
                GameObject g = Person(person, life, OnGround(new Vector3(x, Pavement, z)), yaw);
                Hand(g, "Phone");
                Doing(g, doing);
            }

            // Benches around the fountain and on the plaza.
            foreach (var (person, x, z, side, coffee) in new[] { ("Person_Priya", -20.3f, -20.3f, -0.4f, true), ("Person_Raj", -20.3f, -20.3f, 0.42f, false), ("Person_Bea", -31.7f, -31.7f, 0f, false), ("Person_Asha", 21f, 22.5f, 0.2f, true), ("Person_Kofi", -31.7f, -20.3f, -0.2f, true) })
            {
                Transform bench = root.Find("Enhanced scenery/Street furniture").Cast<Transform>().Where(t => t.name.StartsWith("L3_Bench")).OrderBy(t => Flat(t.position - new Vector3(x, 0f, z))).First();
                Sit(person, life, bench.TransformPoint(new Vector3(side, 0.476f, 0.25f)), bench.eulerAngles.y, coffee, bench.position.y);
            }

            // Dogs and strollers in the park, children with a ball on the lawn, birds.
            WalkRoute ring = Route("Around the fountain", life, Enumerable.Range(0, 14).Select(i => Fountain + Quaternion.Euler(0f, i * 360f / 14f, 0f) * Vector3.forward * 6.3f), 1.5f);
            Walk("DogWalker_Maya", life, ring, 3, 1, true);
            Walk("Person_Olga", life, ring, 10, -1, true);
            Ball("Children on the lawn", OnGround(new Vector3(-13.6f, Pavement, -39.4f)), 2.3f, "Child_Leo", "Child_Ivy", "Child_Finn");
            string[] birds = { "Bird_Pigeon", "Bird_Sparrow", "Bird_Pigeon", "Bird_Dove", "Bird_Pigeon", "Bird_Blue" };
            Vector3 P(float x, float z) => new Vector3(x, Pavement + 0.01f, z);
            Flock("Pigeons on the plaza", life, P(20f, 26f), birds, 10, 12f, (P(20.2f, 25.6f), 0.9f), (P(16.6f, 27.5f), 0.9f), (P(26.6f, 19.4f), 0.8f), (P(22.6f, 11.2f), 0.7f), (P(16.2f, 22.4f), 0.8f));
            Flock("Birds of the city park", life, Fountain, birds.Reverse().ToArray(), 10, 12f, (P(-26f, -33.4f), 0.8f), (P(-18.6f, -26f), 0.7f), (P(-33.4f, -26f), 0.8f), (P(-30.6f, -10.4f), 0.9f), (P(-10.4f, -30.6f), 0.9f));
            var flutter = Group("Butterflies", life).gameObject.AddComponent<Butterflies>();
            Set(flutter, ("kinds", new[] { "Orange", "Blue", "Yellow" }.Select(n => (Object)Load(Shared + "Models/Props/Butterfly_" + n + ".fbx")).ToArray()), ("count", 8), ("flowersRoot", root.Find("Enhanced scenery/Trees and flowers")));

            KeepClear(life);
            foreach (Transform t in life.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
        }

        private static void Pedestrians()
        {
            Transform group = Group("Pedestrians", life);
            var walks = Group("Doors and windows", life).gameObject.AddComponent<CityWalks>();
            var doors = new List<Object>();
            var windows = new List<Object>();
            foreach (Transform b in city.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Building ")))
            {
                Transform old = b.Find("Shop door");
                if (old == null) continue;
                Vector3 front = b.forward, local = b.InverseTransformPoint(old.position);
                if (All("BusShelter").Any(t => (t.position - old.position).magnitude < 4f)) continue; // too tight behind a bus shelter for people to go in and out
                float x = local.x, depth = ShopDepth / 2f;
                Transform door = Group("Door " + doors.Count, walks.transform);
                door.SetPositionAndRotation(b.TransformPoint(new Vector3(x, 0.01f, depth)), b.rotation);
                Transform window = Group("Window " + windows.Count, walks.transform);
                window.SetPositionAndRotation(OnGround(b.TransformPoint(new Vector3(x - 2.6f, 0.01f, depth + 0.55f)), 1.2f), Quaternion.LookRotation(-front));
                // Every door must be reachable from the pavement in front of it.
                OnGround(door.position + door.forward * 0.75f, 0.6f);
                doors.Add(door);
                windows.Add(window);
            }
            Set(walks, ("doors", doors.ToArray()), ("windows", windows.ToArray()));
            Connected("Shop doors", doors.Select(d => OnGround(((Transform)d).position + ((Transform)d).forward * 0.75f, 0.6f)).ToArray(), true);

            var people = new (string person, float speed, string waiting, string carries)[]
            {
                ("Person_Victor", 1.18f, "Idle", "Briefcase"), ("Person_Elena", 1.12f, "Phone", "Phone"), ("Person_Rosa", 1.02f, "Idle", "Bag_Red"), ("Person_Ken", 1.15f, "Idle", null), ("Person_Iris", 1.05f, "Phone", "Phone"), ("Person_Sam", 1.1f, "Idle", null), ("Person_Amir", 1.0f, "Browse", null),
                ("Person_Marco", 0.98f, "Idle", "Bag_Paper"), ("Person_Mei", 1.08f, "Idle", "Bag_Green"), ("Person_Jay", 1.14f, "Idle", null), ("Person_Lina", 1.06f, "Phone", "Phone"), ("Person_Omar", 1.04f, "Idle", "Bag_Paper"), ("Person_Kumari", 0.98f, "Browse", null), ("Person_Dan", 1.1f, "Idle", null), ("Person_Sol", 1.12f, "Idle", null), ("Person_Nimal", 0.95f, "Idle", "Bag_Green"),
            };
            foreach (var (person, speed, waiting, carries) in people)
            {
                GameObject g = Person(person, group, ((Transform)doors[0]).position, 0f);
                CharacterSetup.Agent(g, 0.24f, g.GetComponent<CapsuleCollider>().height);
                if (carries != null) Hand(g, carries);
                float natural = CharacterSetup.NaturalSpeed(g.GetComponent<Animator>(), CharacterSetup.Clip(CharacterSetup.PlayerClips + "Walking.fbx"));
                Set(g.AddComponent<CityPedestrian>(), ("walks", walks), ("speed", Mathf.Min(speed, natural * 1.3f)), ("gait.walkSpeed", natural), ("waiting", waiting));
            }
        }

        private static float Width(Transform building)
        {
            Transform model = root.Find("Enhanced scenery/Buildings").Cast<Transform>().OrderBy(t => (t.position - building.position).sqrMagnitude).First();
            Bounds b = model.GetComponentsInChildren<MeshFilter>().First(m => m.name.EndsWith("_LOD0")).sharedMesh.bounds;
            return b.size.x - 0.2f; // the cornice sticks out by 10 cm on both sides
        }

        // Something held in the hand while walking or standing.
        private static void Hand(GameObject person, string item)
        {
            var animator = person.GetComponent<Animator>();
            bool phone = item == "Phone";
            Transform hand = animator.GetBoneTransform(phone ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand), finger = animator.GetBoneTransform(phone ? HumanBodyBones.RightMiddleProximal : HumanBodyBones.LeftMiddleProximal);
            // The model rests in a T-pose: fingers point sideways, palms down.
            GameObject g = Place(L3 + item, hand, Vector3.Lerp(hand.position, finger.position, 0.95f) + Vector3.down * (phone ? 0.035f : 0.03f), 0f, 1f, false);
            Vector3 along = (finger.position - hand.position).normalized;
            g.transform.rotation = phone ? Quaternion.LookRotation(Vector3.down, along) : Quaternion.LookRotation(Vector3.Cross(along, Vector3.up), -along);
            g.transform.localScale = Vector3.one * (Size(person) / 0.64f) / hand.lossyScale.x;
            OnIgnoreLayer(g);
        }

        private static void Station()
        {
            // The crowd of the metro uses the new people as well.
            string folder = "Assets/EnvironmentEnhanced/Level3_City/Prefabs/";
            System.IO.Directory.CreateDirectory(folder);
            var prefabs = new List<Object>();
            foreach (string person in new[] { "Person_Hugo", "Person_Maya", "Person_Theo", "Person_Asha", "Person_Raj", "Person_Tara", "Person_Priya", "Person_Omar" })
            {
                GameObject g = Person(person, null, Vector3.zero, 0f);
                g.name = "Passenger_" + person.Substring(7);
                float natural = CharacterSetup.NaturalSpeed(g.GetComponent<Animator>(), CharacterSetup.Clip(CharacterSetup.PlayerClips + "Walking.fbx"));
                Set(g.AddComponent<StationPassenger>(), ("animator", g.GetComponent<Animator>()), ("walkSpeed", Mathf.Min(1.25f, natural * 1.35f)), ("walkClipSpeed", natural));
                prefabs.Add(PrefabUtility.SaveAsPrefabAsset(g, folder + g.name + ".prefab").GetComponent<StationPassenger>());
                Object.DestroyImmediate(g);
            }
            Set(city.GetComponentInChildren<StationPassengers>(), ("passengerPrefabs", prefabs.ToArray()));
            GameObject waiting = Person("Person_Kumari", life, new Vector3(21.8f, -6f, 20.4f), 10f);
            Doing(waiting, "Idle", "Listen", "Browse");
        }

        private static void AtTheBusStops()
        {
            var cast = new[] { ("Person_Ken", "Idle"), ("Person_Rosa", "Phone"), ("Person_Hugo", "Listen"), ("Person_Maya", "Idle"), ("Person_Theo", "Phone"), ("Person_Nina", "Idle") };
            int i = 0;
            foreach (Transform stop in All("BusShelter"))
            {
                // One sits on the bench, one stands at the front looking down the road.
                Vector3 seat = stop.TransformPoint(new Vector3(-0.7f, 0.505f, -0.22f));
                Sit(cast[i % 6].Item1, life, seat, stop.eulerAngles.y, false, stop.position.y);
                i++;
                GameObject g = Person(cast[i % 6].Item1, life, stop.TransformPoint(new Vector3(1.1f, 0f, 0.25f)), stop.eulerAngles.y + 28f);
                if (cast[i % 6].Item2 == "Phone") Hand(g, "Phone");
                if (cast[i % 6].Item2 == "Phone") Doing(g, "Phone"); else Doing(g, "Idle", "Listen");
                i++;
            }
        }

        private static void Ball(string name, Vector3 center, float radius, params string[] children)
        {
            Transform group = Group(name, life);
            group.position = center;
            var who = new List<Object>();
            for (int i = 0; i < children.Length; i++)
            {
                float a = 25f + 360f * i / children.Length;
                who.Add(Person(children[i], group, center + Quaternion.Euler(0f, a, 0f) * Vector3.forward * radius * 0.62f, a + 180f).GetComponent<Animator>());
            }
            GameObject ball = Place(L1 + "Ball", group, center + Vector3.up * 0.13f, 0f, 1f, false);
            OnIgnoreLayer(ball);
            Set(group.gameObject.AddComponent<BallGame>(), ("children", who.ToArray()), ("ball", ball.transform), ("radius", radius));
        }
    }
}
