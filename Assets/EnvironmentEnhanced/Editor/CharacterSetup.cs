using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace EcoClean.Environment.Enhanced.EditorTools
{
    // Turns the exported people, dogs and birds into ready prefabs: materials, animators, agents, colliders and leash.
    // Safe to run again after a new Blender export; it only writes inside Assets/EnvironmentEnhanced/Shared.
    internal static class CharacterSetup
    {
        internal const string Shared = "Assets/EnvironmentEnhanced/Shared/";
        internal const string PeopleClips = Shared + "Animations/People/PeopleClips.fbx";
        internal const string PlayerClips = "Assets/Models/Characters/Player/"; // read only
        // The PC quality level has a detail bias of 2: it keeps every step until twice the distance the limit asks for.
        internal const float DetailBias = 2f;
        private const int IgnoreRaycast = 2; // the camera and clicks look through walkers

        // person, dog, side the dog walks on
        private static readonly (string person, string dog, int side)[] Pairs =
        {
            ("Person_Omar", "Dog_Shadow", 1), ("Person_Maya", "Dog_Patch", -1), ("Person_Edwin", "Dog_Honey", 1), ("Person_Lena", "Dog_Honey", -1),
        };
        private static readonly string[] WalkingAlone = { "Person_Kofi" };

        [MenuItem("Tools/EcoClean Enhanced/Rebuild People And Animals")]
        internal static void Rebuild()
        {
            foreach (string folder in new[] { "Prefabs/People", "Prefabs/Animals", "Materials/Characters" }) Directory.CreateDirectory(Shared + folder);
            RuntimeAnimatorController body = PersonController();
            foreach (string path in Models("People")) Person(path, body);
            foreach (string path in Models("Animals"))
                if (Path.GetFileName(path).StartsWith("Bird")) Bird(path);
                else Dog(path);
            foreach (var pair in Pairs) Pair(pair.person, pair.dog, pair.side);
            foreach (string person in WalkingAlone)
            {
                GameObject walker = Walker(person, null);
                walker.name = "Walker_" + person.Substring(person.IndexOf('_') + 1);
                Save(walker, "People/");
            }
            AssetDatabase.SaveAssets();
        }

        // Adds people and animals that have no prefab yet and refreshes the shared animator. Existing prefabs, which the
        // finished levels point at, are not written again.
        [MenuItem("Tools/EcoClean Enhanced/Add New People And Animals")]
        internal static void AddNew()
        {
            RuntimeAnimatorController body = PersonController();
            foreach (string path in Models("People").Where(p => IsNew("People", p))) Person(path, body);
            foreach (string path in Models("Animals").Where(p => IsNew("Animals", p) && Path.GetFileName(p).StartsWith("Bird"))) Bird(path);
            AssetDatabase.SaveAssets();
        }

        private static bool IsNew(string folder, string model) => !File.Exists(Shared + "Prefabs/" + folder + "/" + Path.GetFileNameWithoutExtension(model) + ".prefab");

        private static IEnumerable<string> Models(string folder) =>
            AssetDatabase.FindAssets("t:Model", new[] { Shared + "Models/" + folder }).Select(AssetDatabase.GUIDToAssetPath);

        private static Material Skin(string name, float smoothness)
        {
            string path = Shared + "Materials/Characters/M_" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            string folder = name.StartsWith("Dog") || name.StartsWith("Bird") ? "Animals" : "People";
            string texture = Shared + "Models/" + folder + "/Textures/T_" + name;
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texture + "_Diffuse.png"));
            var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(texture + "_Normal.png");
            if (normal != null)
            {
                material.SetTexture("_BumpMap", normal);
                material.EnableKeyword("_NORMALMAP");
            }
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(material);
            return material;
        }

        internal static AnimationClip Clip(string path, string name = null) =>
            AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().First(c => !c.name.StartsWith("__") && (name == null || c.name == name));

        // rated: states whose speed follows the "Rate" parameter, so feet match the ground.
        private static AnimatorController Controller(string name, bool ik, string[] rated, IEnumerable<(string state, AnimationClip clip)> states)
        {
            string path = Shared + "Animations/" + name + ".controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            while (controller.parameters.Length > 0) controller.RemoveParameter(0);
            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            foreach (ChildAnimatorState old in machine.states) machine.RemoveState(old.state);
            controller.AddParameter(new AnimatorControllerParameter { name = "Rate", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
            controller.AddParameter(new AnimatorControllerParameter { name = "Phase", type = AnimatorControllerParameterType.Float });
            AnimatorControllerLayer[] layers = controller.layers;
            layers[0].iKPass = ik;
            controller.layers = layers;
            foreach (var (state, clip) in states)
            {
                AnimatorState s = machine.AddState(state);
                s.motion = clip;
                s.speedParameterActive = rated.Contains(state);
                if (s.speedParameterActive) s.speedParameter = "Rate";
                s.timeParameterActive = state == "Swing";
                if (s.timeParameterActive) s.timeParameter = "Phase";
            }
            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static RuntimeAnimatorController PersonController()
        {
            var states = new List<(string, AnimationClip)> { ("Idle", Clip(PlayerClips + "Ch09_nonPBR@Idle.fbx")), ("Walk", Clip(PlayerClips + "Walking.fbx")) };
            foreach (string name in new[] { "SitIdle", "SitCup", "SitSip", "SitTalk", "TalkA", "TalkB", "Listen", "Laugh", "Run", "Kick", "Ready", "Cheer", "Swing",
                "Bump", "SetBall", "Spike", "Serve", "KiteFly", "Chop", "Prepare", "Give", "SitEat", "LieBack", "LieFlat", "Phone", "Browse", "StandSip", "Wave", "Drive" })
                states.Add((name, Clip(PeopleClips, name)));
            AnimatorController controller = Controller("Person", true, new[] { "Idle", "Walk", "Run" }, states);
            CarryingArm(controller);
            return controller;
        }

        // A second layer that only moves the right arm: carrying something while the legs walk. Off unless a script turns it up.
        private static void CarryingArm(AnimatorController controller)
        {
            const string path = Shared + "Animations/RightArm.mask";
            var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(path);
            if (mask == null)
            {
                mask = new AvatarMask();
                for (var part = AvatarMaskBodyPart.Root; part < AvatarMaskBodyPart.LastBodyPart; part++)
                    mask.SetHumanoidBodyPartActive(part, part == AvatarMaskBodyPart.RightArm || part == AvatarMaskBodyPart.RightFingers);
                AssetDatabase.CreateAsset(mask, path);
            }
            while (controller.layers.Length > 1) controller.RemoveLayer(1);
            controller.AddLayer("Right arm");
            AnimatorControllerLayer[] layers = controller.layers;
            layers[1].avatarMask = mask;
            layers[1].defaultWeight = 0f;
            controller.layers = layers;
            controller.layers[1].stateMachine.AddState("Carry").motion = Clip(PeopleClips, "Carry");
            EditorUtility.SetDirty(controller);
        }

        // near and gone: share of the screen height below which the light version shows, or nothing at all.
        private static GameObject Instance(string modelPath, float smoothness, float near, float gone = 0.03f)
        {
            var root = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(modelPath));
            Material skin = Skin(Path.GetFileNameWithoutExtension(modelPath), smoothness);
            SkinnedMeshRenderer[] meshes = root.GetComponentsInChildren<SkinnedMeshRenderer>();
            foreach (SkinnedMeshRenderer r in meshes)
            {
                r.sharedMaterials = Enumerable.Repeat(skin, r.sharedMesh.subMeshCount).ToArray();
                r.skinnedMotionVectors = false;
                if (r.name.EndsWith("_LOD1")) r.quality = SkinQuality.Bone2;
            }
            SkinnedMeshRenderer far = meshes.FirstOrDefault(r => r.name.EndsWith("_LOD1"));
            LODGroup group = root.GetComponent<LODGroup>();
            if (group == null) group = root.AddComponent<LODGroup>();
            Renderer[] closeUp = meshes.Where(r => r != far).ToArray<Renderer>();
            group.SetLODs(far == null
                ? new[] { new LOD(gone * DetailBias, closeUp) }
                : new[] { new LOD(near * DetailBias, closeUp), new LOD(gone * DetailBias, new Renderer[] { far }) });
            group.RecalculateBounds();
            foreach (Transform t in root.GetComponentsInChildren<Transform>()) t.gameObject.layer = IgnoreRaycast;
            return root;
        }

        private static void Body(GameObject root, float radius, float height, float length)
        {
            var capsule = root.AddComponent<CapsuleCollider>();
            capsule.radius = radius;
            capsule.center = Vector3.up * (length > 0f ? height * 0.55f : height * 0.5f);
            capsule.height = length > 0f ? length : height;
            capsule.direction = length > 0f ? 2 : 1;
            var rigidbody = root.AddComponent<Rigidbody>();
            rigidbody.isKinematic = true;
            rigidbody.useGravity = false;
        }

        internal static void Agent(GameObject root, float radius, float height)
        {
            var agent = root.AddComponent<NavMeshAgent>();
            agent.radius = radius;
            agent.height = height;
            agent.angularSpeed = 0f;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
        }

        // The plain person: everybody who sits, talks, plays or walks starts from this prefab.
        private static void Person(string path, RuntimeAnimatorController controller)
        {
            GameObject root = Instance(path, 0.28f, 0.24f);
            Animator animator = root.GetComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            float height = Size(root).y;
            Body(root, height < 1.4f ? 0.2f : 0.24f, height, 0f);
            Save(root, "People/");
        }

        internal static GameObject Walker(string person, Transform parent)
        {
            var root = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Shared + "Prefabs/People/" + person + ".prefab"), parent);
            Agent(root, 0.3f, root.GetComponent<CapsuleCollider>().height);
            float natural = NaturalSpeed(root.GetComponent<Animator>(), Clip(PlayerClips + "Walking.fbx"));
            var so = new SerializedObject(root.AddComponent<Stroller>());
            so.FindProperty("gait.walkSpeed").floatValue = natural;
            so.FindProperty("speed").floatValue = Mathf.Min(1.0f, natural * 1.12f);
            so.ApplyModifiedPropertiesWithoutUndo();
            return root;
        }

        private static void Dog(string path)
        {
            string name = Path.GetFileNameWithoutExtension(path);
            GameObject root = Instance(path, 0.12f, 0.13f, 0.014f);
            Animator animator = Animated(root, Controller(name, false, new[] { "Idle", "Walk", "Trot" },
                new[] { "Idle", "Walk", "Trot", "Sniff", "Sit" }.Select(s => (s, Clip(path, s)))));
            Vector3 size = Size(root);
            Body(root, 0.15f, size.y * 0.8f, size.z * 0.75f);
            Agent(root, 0.2f, size.y * 0.8f);

            var rope = new GameObject("Leash") { layer = IgnoreRaycast }.AddComponent<LineRenderer>();
            rope.transform.SetParent(root.transform, false);
            rope.useWorldSpace = true;
            rope.widthMultiplier = 0.018f;
            rope.numCapVertices = 2;
            rope.numCornerVertices = 2;
            rope.sharedMaterial = LeashMaterial();

            Transform[] bones = root.GetComponentsInChildren<Transform>();
            var dog = root.AddComponent<LeashedDog>();
            var so = new SerializedObject(dog);
            so.FindProperty("collar").objectReferenceValue = bones.First(t => t.name == "Leash" && t != rope.transform);
            so.FindProperty("leash").objectReferenceValue = rope;
            so.FindProperty("gait.walkSpeed").floatValue = PawSpeed(animator, Clip(path, "Walk"), bones);
            so.FindProperty("gait.trotSpeed").floatValue = PawSpeed(animator, Clip(path, "Trot"), bones);
            so.ApplyModifiedPropertiesWithoutUndo();
            Save(root, "Animals/");
        }

        private static void Bird(string path)
        {
            string name = Path.GetFileNameWithoutExtension(path);
            GameObject root = Instance(path, 0.1f, 0.07f, 0.005f);
            Animated(root, Controller(name, false, new string[0], new[] { "Idle", "Peck", "Hop", "Fly", "Glide", "Land" }.Select(s => (s, Clip(path, s)))));
            Save(root, "Animals/");
        }

        private static Animator Animated(GameObject root, RuntimeAnimatorController controller)
        {
            Animator animator = root.GetComponent<Animator>();
            if (animator == null) animator = root.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            return animator;
        }

        // Real size of the posed mesh; renderer bounds of skinned meshes are padded.
        internal static Vector3 Size(GameObject root)
        {
            var skin = root.GetComponentInChildren<SkinnedMeshRenderer>();
            var baked = new Mesh();
            skin.BakeMesh(baked, true);
            var bounds = new Bounds();
            bool first = true;
            foreach (Vector3 v in baked.vertices)
            {
                Vector3 p = root.transform.InverseTransformPoint(skin.transform.TransformPoint(v));
                if (first) { bounds = new Bounds(p, Vector3.zero); first = false; }
                else bounds.Encapsulate(p);
            }
            Object.DestroyImmediate(baked);
            return bounds.size;
        }

        private static Material LeashMaterial()
        {
            const string path = Shared + "Materials/Characters/M_Leash.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.SetColor("_BaseColor", new Color(0.45f, 0.16f, 0.13f));
            material.SetFloat("_Smoothness", 0.1f);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static void Pair(string person, string dog, int side)
        {
            var root = new GameObject("DogWalker_" + person.Substring(person.IndexOf('_') + 1));
            GameObject p = Walker(person, root.transform);
            var d = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Shared + "Prefabs/Animals/" + dog + ".prefab"), root.transform);
            d.transform.localPosition = new Vector3(side * 0.55f, 0f, 0.3f);
            var so = new SerializedObject(d.GetComponent<LeashedDog>());
            so.FindProperty("owner").objectReferenceValue = p.GetComponent<Stroller>();
            so.FindProperty("side").intValue = side;
            so.ApplyModifiedPropertiesWithoutUndo();
            Save(root, "People/");
        }

        private static void Save(GameObject root, string folder)
        {
            PrefabUtility.SaveAsPrefabAsset(root, Shared + "Prefabs/" + folder + root.name + ".prefab");
            Object.DestroyImmediate(root);
        }

        // Puts a character into one moment of a clip, in edit mode.
        internal static void Pose(Animator animator, AnimationClip clip, float time)
        {
            AnimatorCullingMode culling = animator.cullingMode;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            PlayableGraph graph = PlayableGraph.Create("Pose");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            AnimationClipPlayable playable = AnimationClipPlayable.Create(graph, clip);
            AnimationPlayableOutput.Create(graph, "out", animator).SetSourcePlayable(playable);
            playable.SetTime(time);
            graph.Evaluate(0f);
            graph.Destroy();
            animator.cullingMode = culling;
        }

        // One frozen pose of the light model as a plain mesh, for people seen only through a vehicle's windows.
        internal static Mesh Frozen(string person, string clip, float time, string path)
        {
            var g = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Shared + "Prefabs/People/" + person + ".prefab"));
            g.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            Pose(g.GetComponent<Animator>(), Clip(PeopleClips, clip), time);
            var skin = g.GetComponentsInChildren<SkinnedMeshRenderer>().First(r => r.name.EndsWith("_LOD1"));
            var mesh = new Mesh { name = Path.GetFileNameWithoutExtension(path) };
            skin.BakeMesh(mesh, true);
            Matrix4x4 m = skin.transform.localToWorldMatrix;
            // Origin at the hips, so a seat position is all a vehicle needs.
            Vector3 hips = g.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Hips).position;
            mesh.vertices = mesh.vertices.Select(v => m.MultiplyPoint3x4(v) - hips).ToArray();
            mesh.normals = mesh.normals.Select(n => m.MultiplyVector(n).normalized).ToArray();
            mesh.tangents = null;
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            Object.DestroyImmediate(g);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (old == null) { AssetDatabase.CreateAsset(mesh, path); return mesh; }
            EditorUtility.CopySerialized(mesh, old);
            return old;
        }

        // Speed at which the planted foot travels backwards, which is the only speed that does not slide.
        internal static float NaturalSpeed(Animator animator, AnimationClip clip)
        {
            Transform[] feet = { animator.GetBoneTransform(HumanBodyBones.LeftToes), animator.GetBoneTransform(HumanBodyBones.RightToes) };
            return PlantedSpeed(animator, clip, feet, 0.02f);
        }

        private static float PawSpeed(Animator animator, AnimationClip clip, Transform[] bones) =>
            PlantedSpeed(animator, clip, bones.Where(t => t.name.EndsWith("_Toe")).ToArray(), 0.004f);

        private static float PlantedSpeed(Animator animator, AnimationClip clip, Transform[] feet, float contact)
        {
            const int Steps = 120;
            AnimatorCullingMode culling = animator.cullingMode;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate; // nothing is on screen while measuring
            PlayableGraph graph = PlayableGraph.Create("Measure");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            AnimationClipPlayable playable = AnimationClipPlayable.Create(graph, clip);
            AnimationPlayableOutput.Create(graph, "out", animator).SetSourcePlayable(playable);
            var z = new float[feet.Length, Steps + 1];
            var y = new float[feet.Length, Steps + 1];
            for (int i = 0; i <= Steps; i++)
            {
                playable.SetTime(clip.length * i / Steps);
                graph.Evaluate(0f);
                for (int f = 0; f < feet.Length; f++)
                {
                    Vector3 p = animator.transform.InverseTransformPoint(feet[f].position);
                    z[f, i] = p.z;
                    y[f, i] = p.y;
                }
            }
            graph.Destroy();
            animator.cullingMode = culling;
            var speeds = new List<float>();
            for (int f = 0; f < feet.Length; f++)
            {
                float low = Enumerable.Range(0, Steps + 1).Min(i => y[f, i]);
                for (int i = 0; i < Steps; i++)
                    if (y[f, i] < low + contact && y[f, i + 1] < low + contact && z[f, i + 1] < z[f, i])
                        speeds.Add((z[f, i] - z[f, i + 1]) / (clip.length / Steps));
            }
            speeds.Sort();
            if (speeds.Count == 0) throw new System.InvalidOperationException("No ground contact found in " + clip.name + " for " + animator.name);
            return speeds[speeds.Count / 2];
        }
    }
}
