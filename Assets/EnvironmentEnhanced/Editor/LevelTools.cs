using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace EcoClean.Environment.Enhanced.EditorTools
{
    // Building blocks shared by the Beach and City builders: placing models, detail levels, people and routes.
    internal static class LevelTools
    {
        internal const int IgnoreRaycast = 2;
        internal const string Shared = CharacterSetup.Shared, Enhanced = "Assets/EnvironmentEnhanced/";
        internal static readonly List<string> Report = new List<string>();

        internal static Transform Group(string name, Transform parent)
        {
            Transform t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        // Signs for the words that the game writes into the world. Also adds them to the finished level prefabs.
        internal static void Signs(Transform root, string helper, bool flat, float facing)
        {
            if (root.GetComponentInChildren<SignDressing>(true) != null) return;
            Set(Group("Signs for the words of the game", root).gameObject.AddComponent<SignDressing>(), ("lettering", AssetDatabase.LoadAssetAtPath<Material>(Shared + "Materials/M_Env_SignText.mat")),
                ("zoneSign", Load(Enhanced + "Level2_Beach/Models/L2_Sign_Zone.fbx")), ("helperSign", Load(Enhanced + helper + ".fbx")), ("helperLiesFlat", flat), ("helperFacing", facing));
        }

        [MenuItem("Tools/EcoClean Enhanced/Add Signs To The Finished Levels")]
        private static void AddSigns()
        {
            foreach (var (path, helper, flat, facing) in new[] { ("EcoParkLevel", "Level2_Beach/Models/L2_Sign_Helper", false, ParkHelper), ("Beach/EcoBeachLevel", "Level2_Beach/Models/L2_Sign_Helper", false, BeachHelper), ("City/EcoCityLevel", "Level3_City/Models/L3_Mark_Helper", true, CityHelper) })
            {
                string prefab = "Assets/Prefabs/Environment/" + path + ".prefab";
                GameObject root = PrefabUtility.LoadPrefabContents(prefab);
                Signs(root.transform, helper, flat, facing);
                PrefabUtility.SaveAsPrefabAsset(root, prefab);
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // Turned towards the side people come from.
        internal const float ParkHelper = 180f, BeachHelper = 90f, CityHelper = 225f;

        internal static GameObject Load(string path)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null) throw new System.IO.FileNotFoundException(path);
            return asset;
        }

        internal static GameObject Place(string modelPath, Transform parent, Vector3 position, Quaternion rotation, Vector3 scale, bool still = true, bool shadows = true)
        {
            var g = (GameObject)PrefabUtility.InstantiatePrefab(Load(modelPath + ".fbx"), parent);
            g.transform.SetPositionAndRotation(position, rotation);
            g.transform.localScale = scale;
            foreach (Transform t in g.GetComponentsInChildren<Transform>())
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, still ? StaticEditorFlags.BatchingStatic | StaticEditorFlags.ReflectionProbeStatic : 0);
            if (!shadows) foreach (Renderer r in g.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g;
        }

        internal static GameObject Place(string modelPath, Transform parent, Vector3 position, float yaw = 0f, float scale = 1f, bool still = true, bool shadows = true) =>
            Place(modelPath, parent, position, Quaternion.Euler(0f, yaw, 0f), Vector3.one * scale, still, shadows);

        // Full model close up, then the light model, then the light model without a cast shadow, and nothing when it is
        // only a few pixels high. All limits are shares of the screen height; plain = 0 keeps the shadow to the end.
        internal static GameObject Detail(GameObject g, float near, float gone, float plain = 0f)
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
            if (far.Length == 0)
            {
                if (plain > 0f) levels.Add(new LOD(plain, close));
                levels.Add(new LOD(gone, plain > 0f ? close.Select(Shadowless).ToArray() : close));
            }
            else
            {
                levels.Add(new LOD(near, close));
                if (plain > 0f) levels.Add(new LOD(plain, far));
                levels.Add(new LOD(gone, plain > 0f ? far.Select(Shadowless).ToArray() : far));
            }
            lod.SetLODs(levels.ToArray());
            lod.RecalculateBounds();
            return g;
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

        internal static BoxCollider Solid(GameObject g, Vector3 center, Vector3 size)
        {
            var box = g.AddComponent<BoxCollider>();
            box.center = center;
            box.size = size;
            return box;
        }

        // Stable choice per position, so rebuilding gives the same level.
        internal static int Pick(Vector3 p, int count, int salt = 0)
        {
            uint h = (uint)(Mathf.RoundToInt(p.x * 10f) * 73856093 ^ Mathf.RoundToInt(p.z * 10f) * 19349663 ^ salt * 83492791);
            h ^= h >> 13; h *= 1540483477; h ^= h >> 15;
            return (int)(h % (uint)count);
        }

        internal static float Unit(Vector3 p, int salt) => Pick(p, 1000, salt) / 999f;
        internal static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;

        internal static Bounds Around(Transform t)
        {
            Renderer[] r = t.GetComponentsInChildren<Renderer>();
            Bounds b = r[0].bounds;
            foreach (Renderer x in r) b.Encapsulate(x.bounds);
            return b;
        }

        // Switch off or remove everything the new models replaced. Objects with colliders, scripts, sounds or kept names stay.
        internal static void RetireOldVisuals(Transform root, System.Func<Transform, bool> keep)
        {
            int hidden = 0, removed = 0, emptied = 0;
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(r.gameObject).StartsWith("Assets/EnvironmentEnhanced") || r is LineRenderer) continue;
                if (r.name.EndsWith("_Plain") || keep(r.transform)) continue;
                bool bare = r.transform.childCount == 0 && r.GetComponents<Component>().All(c => c is Transform || c is MeshFilter || c is MeshRenderer || c is TMPro.TMP_Text);
                if (bare) { Object.DestroyImmediate(r.gameObject); removed++; }
                else if (r.enabled) { r.enabled = false; hidden++; }
            }
            // Holders that have nothing left in them.
            for (bool again = true; again;)
            {
                again = false;
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (t == null || t == root || t.childCount > 0 || t.GetComponents<Component>().Length > 1 || keep(t)) continue;
                    if (PrefabUtility.IsPartOfPrefabInstance(t)) continue;
                    Object.DestroyImmediate(t.gameObject);
                    emptied++;
                    again = true;
                }
            }
            Report.Add($"old visuals: {removed} removed, {hidden} switched off, {emptied} empty holders removed");
        }

        // ------------------------------------------------------------------ life

        internal static void Set(Object target, params (string property, object value)[] values)
        {
            var so = new SerializedObject(target);
            foreach (var (property, value) in values)
            {
                SerializedProperty p = so.FindProperty(property);
                if (p == null) throw new System.ArgumentException(target.GetType().Name + " has no field " + property);
                switch (value)
                {
                    case float f: p.floatValue = f; break;
                    case int i when p.propertyType == SerializedPropertyType.Enum: p.enumValueIndex = i; break;
                    case int i: p.intValue = i; break;
                    case bool b: p.boolValue = b; break;
                    case string s: p.stringValue = s; break;
                    case Vector2 v: p.vector2Value = v; break;
                    case Vector3 v: p.vector3Value = v; break;
                    case string[] words:
                        p.arraySize = words.Length;
                        for (int i = 0; i < words.Length; i++) p.GetArrayElementAtIndex(i).stringValue = words[i];
                        break;
                    case float[] numbers:
                        p.arraySize = numbers.Length;
                        for (int i = 0; i < numbers.Length; i++) p.GetArrayElementAtIndex(i).floatValue = numbers[i];
                        break;
                    case Object[] list:
                        p.arraySize = list.Length;
                        for (int i = 0; i < list.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = list[i];
                        break;
                    case Object o: p.objectReferenceValue = o; break;
                    case null: p.objectReferenceValue = null; break;
                    default: throw new System.ArgumentException("Cannot store " + value.GetType().Name + " in " + property);
                }
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // solid = false: a decoration that must not push the player or count as an obstacle for the game's waste.
        internal static GameObject Person(string name, Transform parent, Vector3 position, float yaw, bool solid = true)
        {
            var g = (GameObject)PrefabUtility.InstantiatePrefab(Load(Shared + "Prefabs/People/" + name + ".prefab"), parent);
            g.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            if (!solid) Ghost(g);
            return g;
        }

        internal static void Ghost(GameObject g)
        {
            foreach (Collider c in g.GetComponentsInChildren<Collider>()) c.isTrigger = true;
        }

        internal static NavMeshData SaveGround(NavMeshData data, string path)
        {
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            data.name = System.IO.Path.GetFileNameWithoutExtension(path);
            var old = AssetDatabase.LoadAssetAtPath<NavMeshData>(path);
            if (old == null) { AssetDatabase.CreateAsset(data, path); return data; }
            EditorUtility.CopySerialized(data, old);
            return old;
        }

        internal static Vector3 OnGround(Vector3 p, float within = 1.2f)
        {
            if (!NavMesh.SamplePosition(p, out NavMeshHit hit, within, NavMesh.AllAreas)) throw new System.InvalidOperationException("No walkable ground at " + p);
            return hit.position;
        }

        internal static void Connected(string name, IList<Vector3> points, bool closed)
        {
            var path = new NavMeshPath();
            for (int k = 0; k < points.Count - (closed ? 0 : 1); k++)
                if (!NavMesh.CalculatePath(points[k], points[(k + 1) % points.Count], NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete)
                    throw new System.InvalidOperationException($"{name}: point {k} at {points[k]} does not reach {points[(k + 1) % points.Count]}");
            Report.Add($"{name}: {points.Count} points, all connected");
        }

        internal static WalkRoute Route(string name, Transform life, IEnumerable<Vector3> points, float within = 1.2f)
        {
            WalkRoute route = Group(name, life).gameObject.AddComponent<WalkRoute>();
            int i = 0;
            foreach (Vector3 p in points) Group("Point " + i++, route.transform).position = OnGround(p, within);
            Connected(name, route.transform.Cast<Transform>().Select(t => t.position).ToArray(), true);
            return route;
        }

        // prefab: a ready walker, or the name of a person who then gets what a walker needs.
        internal static GameObject Walk(string prefab, Transform life, WalkRoute route, int point, int direction, bool solid)
        {
            Vector3 at = OnGround(route.Point(point - direction, direction, 0.45f), 1.5f), next = route.Point(point, direction, 0.45f), way = next - at;
            GameObject g = prefab.StartsWith("Person") ? CharacterSetup.Walker(prefab, life) : Person(prefab, life, at, 0f);
            g.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, 0f));
            if (!solid) Ghost(g);
            Set(g.GetComponentInChildren<Stroller>(), ("route", route), ("startPoint", route.Wrap(point)), ("direction", direction));
            return g;
        }

        internal static float HipHeight(string person, string clip)
        {
            var g = Object.Instantiate(Load(Shared + "Prefabs/People/" + person + ".prefab"));
            var animator = g.GetComponent<Animator>();
            CharacterSetup.Pose(animator, CharacterSetup.Clip(CharacterSetup.PeopleClips, clip), 0f);
            float y = animator.GetBoneTransform(HumanBodyBones.Hips).position.y - g.transform.position.y;
            Object.DestroyImmediate(g);
            return y;
        }

        // Size of a person as the height of the hips when standing (the player's is 0.64).
        internal static float Size(GameObject person) => person.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Hips).position.y - person.transform.position.y;

        // Sits somebody down. seat is the middle of the front edge of the seat, on top of it, facing the way they look.
        internal static SeatedPerson Sit(string person, Transform life, Vector3 seat, float yaw, bool coffee, float floor)
        {
            GameObject g = Person(person, life, seat, yaw, false);
            GameObject cup = coffee ? Cup(g) : null;
            float size = Size(g);
            g.transform.position = seat + g.transform.forward * -0.085f + Vector3.up * (size * 0.13f - HipHeight(person, "SitIdle"));
            var seated = g.AddComponent<SeatedPerson>();
            Set(seated, ("cup", cup), ("ground", floor));
            return seated;
        }

        // The cup stands in the closed right hand: upright when the thumb points up.
        internal static GameObject Cup(GameObject person)
        {
            var animator = person.GetComponent<Animator>();
            Transform hand = animator.GetBoneTransform(HumanBodyBones.RightHand), finger = animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
            float size = Size(person) / 0.64f;
            Vector3 palm = Vector3.Lerp(hand.position, finger.position, 0.85f) + person.transform.up * -0.043f * size + person.transform.forward * 0.012f * size;
            GameObject cup = Place("Assets/EnvironmentEnhanced/Level1_Park/Models/L1_Cup_Coffee", hand, palm, 0f, 1f, false);
            cup.transform.rotation = Quaternion.LookRotation(-person.transform.up, person.transform.forward);
            cup.transform.localScale = Vector3.one * size / hand.lossyScale.x;
            foreach (Transform t in cup.GetComponentsInChildren<Transform>()) t.gameObject.layer = IgnoreRaycast;
            return cup;
        }

        internal static void Talk(string name, Transform life, Vector3 center, float radius, float turn, bool solid, params string[] people)
        {
            Transform group = Group(name, life);
            group.position = center;
            var who = new List<Object>();
            for (int i = 0; i < people.Length; i++)
            {
                float a = turn + 360f * i / people.Length;
                who.Add(Person(people[i], group, center + Quaternion.Euler(0f, a, 0f) * Vector3.forward * radius, a + 180f + (i - 1) * 7f, solid).GetComponent<Animator>());
            }
            Set(group.gameObject.AddComponent<Conversation>(), ("people", who.ToArray()));
        }

        // Walkers go around people who stay in one place: every group and everybody without a route blocks the ground a little.
        internal static void KeepClear(Transform life)
        {
            foreach (Conversation c in life.GetComponentsInChildren<Conversation>()) Block(c.transform, 1.15f);
            foreach (BallGame g in life.GetComponentsInChildren<BallGame>()) Block(g.transform, 2.6f);
            foreach (HoldPose h in life.GetComponentsInChildren<HoldPose>()) Block(h.transform, 0.3f);
            foreach (KiteFlyer k in life.GetComponentsInChildren<KiteFlyer>()) Block(k.transform, 0.35f);
            foreach (VolleyballGame v in life.GetComponentsInChildren<VolleyballGame>())
            {
                NavMeshObstacle o = Block(v.transform, 1f);
                o.shape = NavMeshObstacleShape.Box;
                o.size = new Vector3(9.4f, 1.8f, 9.4f);
                o.center = Vector3.up * 0.9f;
            }
        }

        private static NavMeshObstacle Block(Transform t, float radius)
        {
            var o = t.gameObject.AddComponent<NavMeshObstacle>();
            o.shape = NavMeshObstacleShape.Capsule;
            o.radius = radius;
            o.height = 1.8f;
            o.center = Vector3.up * 0.9f;
            o.carving = true;
            return o;
        }

        internal static void Doing(GameObject person, params string[] activities) => Set(person.AddComponent<HoldPose>(), ("activities", activities));

        internal static void Flock(string name, Transform life, Vector3 center, string[] kinds, int count, float circle, params (Vector3 at, float radius)[] spots)
        {
            Transform flock = Group(name, life);
            flock.position = center;
            var places = new List<Object>();
            foreach (var (at, radius) in spots)
            {
                Transform s = Group("Landing spot", flock);
                s.position = at;
                s.localScale = Vector3.one * radius;
                places.Add(s);
            }
            Set(flock.gameObject.AddComponent<BirdFlock>(), ("kinds", kinds.Select(k => (Object)Load(Shared + "Prefabs/Animals/" + k + ".prefab").GetComponent<Animator>()).ToArray()),
                ("count", count), ("landingSpots", places.ToArray()), ("circleRadius", circle));
        }

        internal static void OnIgnoreLayer(GameObject g)
        {
            foreach (Transform t in g.GetComponentsInChildren<Transform>()) t.gameObject.layer = IgnoreRaycast;
        }
    }
}
