using System;
using System.Collections.Generic;
using System.IO;
using EcoClean.Environment;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// One-time scaffolding for the City environment. Menu: Tools/EcoClean/Build City Environment.
/// Writes materials, meshes, audio and prefabs under Assets/Models|Prefabs/Environment/City and the City scene.
/// After the first run, edit the prefabs directly (every block is its own prefab); re-running overwrites them.
/// Layout: junction centre at the origin, roads along X and Z, ground top at y = 0, pavements at y = 0.12.
/// </summary>
public static class EcoCityBuilder
{
    private const string ModelRoot = "Assets/Models/Environment/City/";
    private const string PrefabRoot = "Assets/Prefabs/Environment/City/";
    private const string ScenePath = "Assets/Scenes/City.unity";
    private const string BeachScenePath = "Assets/Scenes/Beach.unity";
    private const float Pave = 0.12f;
    private const float HoleX0 = 9f, HoleX1 = 13f, HoleZ0 = 9f, HoleZ1 = 19f;
    private const float HallFloor = -6f, TrackFloor = -6.9f;

    private static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>();
    private static readonly Dictionary<string, Mesh> Meshes = new Dictionary<string, Mesh>();
    private static readonly Dictionary<string, GameObject> Props = new Dictionary<string, GameObject>();
    private static readonly Dictionary<string, AudioClip> Clips = new Dictionary<string, AudioClip>();
    private static Mesh cube, cylinder, sphere;
    private static Mesh firstCityMesh;
    private static System.Random rng;

    private static readonly string[] FacadeNames = { "Clay", "Sky", "Lilac", "Sand", "Mint", "Rose", "Slate" };
    private static readonly Color[] FacadeColors =
    {
        new Color(.85f, .53f, .35f), new Color(.56f, .69f, .81f), new Color(.79f, .66f, .87f), new Color(.89f, .76f, .48f),
        new Color(.62f, .81f, .6f), new Color(.91f, .63f, .63f), new Color(.72f, .77f, .81f)
    };
    private static readonly string[] ShopNames = { "CAFE", "BOOKS", "PHARMACY", "BAKERY", "GROCERY", "TOYS", "MARKET", "FLOWERS" };

    [MenuItem("Tools/EcoClean/Build City Environment", priority = 202)]
    public static void Build()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabRoot + "EcoCity.prefab") != null &&
            !EditorUtility.DisplayDialog("Rebuild city?",
                "The city prefabs already exist. Rebuilding overwrites every City prefab and loses manual edits.",
                "Rebuild", "Cancel"))
        {
            return;
        }

        StageUtility.GoToMainStage();
        Scene previous = SceneManager.GetActiveScene();
        try
        {
            rng = new System.Random(2026);
            Mats.Clear(); Meshes.Clear(); Props.Clear(); Clips.Clear();
            cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            cylinder = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
            sphere = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
            foreach (string f in new[] { "Materials", "Textures", "Audio", "Meshes" }) Dir(ModelRoot + f);
            foreach (string f in new[] { "Props", "Blocks" }) Dir(PrefabRoot + f);
            Dir("Assets/Scenes/Environment/City");

            string meshPath = ModelRoot + "Meshes/CityMeshes.asset";
            AssetDatabase.DeleteAsset(meshPath);
            firstCityMesh = null;

            MakeAudio();
            MakeProps();
            MakeBlocks();
            MakeEcoCity();
            AssetDatabase.SaveAssets();
            MakeScene();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[EcoCityBuilder] City environment built. Open Assets/Scenes/City.unity.");
        }
        catch (Exception e)
        {
            Debug.LogError("[EcoCityBuilder] Failed: " + e);
        }
        finally
        {
            if (previous.IsValid()) SceneManager.SetActiveScene(previous);
        }
    }

    // ---------------------------------------------------------------- helpers

    private static void Dir(string path)
    {
        if (!AssetDatabase.IsValidFolder(path))
        {
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            Dir(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }

    private static Material M(string name, Color c, float smooth = 0.12f)
    {
        string key = name;
        if (Mats.TryGetValue(key, out Material cached)) return cached;
        string path = ModelRoot + "Materials/" + name + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.shader = Shader.Find("Universal Render Pipeline/Lit");
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Smoothness", smooth);
        m.SetFloat("_Metallic", 0f);
        EditorUtility.SetDirty(m);
        Mats[key] = m;
        return m;
    }

    private static Material Unlit(string name, Color c)
    {
        if (Mats.TryGetValue(name, out Material cached)) return cached;
        string path = ModelRoot + "Materials/" + name + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.shader = Shader.Find("Universal Render Pipeline/Unlit");
        m.SetColor("_BaseColor", c);
        EditorUtility.SetDirty(m);
        Mats[name] = m;
        return m;
    }

    private static Material Glass(string name, Color c)
    {
        Material m = M(name, c, 0.8f);
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetOverrideTag("RenderType", "Transparent");
        m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.SetInt("_ZWrite", 0);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = 3000;
        return m;
    }

    private static Material C(string name, float r, float g, float b, float smooth = 0.12f) => M(name, new Color(r, g, b), smooth);

    private static GameObject Prim(string name, Transform parent, Mesh mesh, Vector3 pos, Vector3 scale, Material mat,
        bool collider = true, Vector3 euler = default)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.transform.localRotation = Quaternion.Euler(euler);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        if (collider) go.AddComponent<BoxCollider>();
        return go;
    }

    private static GameObject Cube(string n, Transform p, Vector3 pos, Vector3 size, Material m, bool col = true, Vector3 euler = default) =>
        Prim(n, p, cube, pos, size, m, col, euler);

    private static GameObject Cyl(string n, Transform p, Vector3 pos, float radius, float height, Material m, bool col = true, Vector3 euler = default) =>
        Prim(n, p, cylinder, pos, new Vector3(radius * 2f, height / 2f, radius * 2f), m, col, euler);

    private static GameObject Sph(string n, Transform p, Vector3 pos, float radius, Material m, bool col = false) =>
        Prim(n, p, sphere, pos, Vector3.one * radius * 2f, m, col);

    private static Transform Group(string name, Transform parent = null)
    {
        GameObject g = new GameObject(name);
        if (parent != null) g.transform.SetParent(parent, false);
        return g.transform;
    }

    private static void Label(Transform parent, string text, Vector3 pos, float yaw, float size, Color color)
    {
        GameObject go = new GameObject("Label " + text);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        TextMeshPro t = go.AddComponent<TextMeshPro>();
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.rectTransform.sizeDelta = new Vector2(10f, 2f);
    }

    private static GameObject SavePrefab(GameObject root, string path)
    {
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    private static GameObject Spawn(GameObject prefab, Transform parent, Vector3 pos, float yaw = 0f)
    {
        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        return go;
    }

    private static void Set(Object target, string field, Action<SerializedProperty> set)
    {
        SerializedObject so = new SerializedObject(target);
        SerializedProperty p = so.FindProperty(field);
        if (p == null) throw new Exception("Missing field " + field + " on " + target.GetType().Name);
        set(p);
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static float Rand(float a, float b) => a + (float)rng.NextDouble() * (b - a);
    private static int RandInt(int a, int b) => rng.Next(a, b);

    // ---------------------------------------------------------------- audio

    private static void MakeAudio()
    {
        System.Random n = new System.Random(7);
        float Noise() => (float)(n.NextDouble() * 2.0 - 1.0);

        float[] Lowpass(float[] src, float k) { float y = 0; for (int i = 0; i < src.Length; i++) { y += (src[i] - y) * k; src[i] = y; } return src; }

        Clips["ambience"] = Wav("CityAmbience", 12f, 22050, (t, i, len) => 0f, buf =>
        {
            for (int i = 0; i < buf.Length; i++) buf[i] = Noise();
            Lowpass(buf, 0.04f);
            for (int i = 0; i < buf.Length; i++)
            {
                float t = i / 22050f;
                buf[i] = buf[i] * 2.2f + 0.18f * Mathf.Sin(2 * Mathf.PI * 60f * t) + 0.1f * Mathf.Sin(2 * Mathf.PI * 90f * t);
                foreach (float s in new[] { 1.5f, 4.2f, 7.4f, 10.1f })
                {
                    float d = t - s;
                    if (d > 0 && d < 0.35f) buf[i] += 0.12f * Mathf.Sin(2 * Mathf.PI * (2400f + 900f * d) * t) * Mathf.Sin(Mathf.PI * d / 0.35f);
                }
            }
        }, loop: true);

        Clips["car"] = Wav("EngineCar", 1f, 22050, null, buf =>
        {
            for (int i = 0; i < buf.Length; i++)
            {
                float t = i / 22050f; float v = 0;
                for (int h = 1; h <= 6; h++) v += Mathf.Sin(2 * Mathf.PI * 70f * h * t) / h;
                buf[i] = v * 0.3f + Noise() * 0.03f;
            }
        });
        Clips["bus"] = Wav("EngineBus", 1f, 22050, null, buf =>
        {
            for (int i = 0; i < buf.Length; i++)
            {
                float t = i / 22050f; float v = 0;
                for (int h = 1; h <= 8; h++) v += Mathf.Sin(2 * Mathf.PI * 44f * h * t) / h;
                buf[i] = v * 0.34f + Noise() * 0.05f;
            }
        });
        Clips["beep"] = Wav("WalkBeep", 1f, 22050, null, buf =>
        {
            for (int i = 0; i < buf.Length; i++)
            {
                float t = i / 22050f; float p = t % 0.5f;
                buf[i] = p < 0.12f ? Mathf.Sin(2 * Mathf.PI * 1000f * t) * Mathf.Sin(Mathf.PI * p / 0.12f) * 0.5f : 0f;
            }
        });
        Clips["rumble"] = Wav("TrainRumble", 3f, 22050, null, buf =>
        {
            for (int i = 0; i < buf.Length; i++) buf[i] = Noise();
            Lowpass(buf, 0.03f);
            for (int i = 0; i < buf.Length; i++)
            {
                float t = i / 22050f;
                buf[i] = buf[i] * 3f + 0.25f * Mathf.Sin(2 * Mathf.PI * 38f * t) + 0.12f * Mathf.Sin(2 * Mathf.PI * 57f * t);
            }
        }, loop: true);
        Clips["chime"] = Wav("StationChime", 1.6f, 22050, null, buf =>
        {
            for (int i = 0; i < buf.Length; i++)
            {
                float t = i / 22050f;
                float f = t < 0.7f ? 660f : 523f; float local = t < 0.7f ? t : t - 0.7f;
                buf[i] = Mathf.Sin(2 * Mathf.PI * f * t) * Mathf.Exp(-local * 4f) * 0.5f;
            }
        });
    }

    private static AudioClip Wav(string name, float seconds, int rate, Func<float, int, int, float> unused, Action<float[]> fill, bool loop = false)
    {
        float[] buf = new float[(int)(seconds * rate)];
        fill(buf);
        if (loop)
        {
            int x = rate / 5;
            for (int i = 0; i < x; i++)
            {
                float k = i / (float)x;
                buf[i] = buf[i] * k + buf[buf.Length - x + i] * (1f - k);
            }
            Array.Resize(ref buf, buf.Length - x);
        }

        float peak = 0.0001f;
        foreach (float s in buf) peak = Mathf.Max(peak, Mathf.Abs(s));
        byte[] bytes = new byte[44 + buf.Length * 2];
        void W32(int pos, int v) { bytes[pos] = (byte)v; bytes[pos + 1] = (byte)(v >> 8); bytes[pos + 2] = (byte)(v >> 16); bytes[pos + 3] = (byte)(v >> 24); }
        void W16(int pos, int v) { bytes[pos] = (byte)v; bytes[pos + 1] = (byte)(v >> 8); }
        System.Text.Encoding.ASCII.GetBytes("RIFF").CopyTo(bytes, 0); W32(4, 36 + buf.Length * 2);
        System.Text.Encoding.ASCII.GetBytes("WAVEfmt ").CopyTo(bytes, 8); W32(16, 16); W16(20, 1); W16(22, 1);
        W32(24, rate); W32(28, rate * 2); W16(32, 2); W16(34, 16);
        System.Text.Encoding.ASCII.GetBytes("data").CopyTo(bytes, 36); W32(40, buf.Length * 2);
        for (int i = 0; i < buf.Length; i++) W16(44 + i * 2, (short)(Mathf.Clamp(buf[i] / peak * 0.8f, -1f, 1f) * 32767f));
        string path = ModelRoot + "Audio/" + name + ".wav";
        File.WriteAllBytes(path, bytes);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
    }

    private static AudioSource Audio(GameObject go, AudioClip clip, float volume, bool spatial, float maxDistance = 40f, bool playOnAwake = true)
    {
        AudioSource a = go.AddComponent<AudioSource>();
        a.clip = clip; a.loop = true; a.volume = volume; a.playOnAwake = playOnAwake;
        a.spatialBlend = spatial ? 1f : 0f;
        a.rolloffMode = AudioRolloffMode.Linear; a.minDistance = 3f; a.maxDistance = maxDistance;
        return a;
    }

    // ---------------------------------------------------------------- meshes and facades

    private static Mesh BuildingMesh(float w, float h, float d, int tilesW, int tilesD, int floors)
    {
        string key = $"B{w}_{h}_{d}_{tilesW}_{tilesD}";
        if (Meshes.TryGetValue(key, out Mesh cached)) return cached;
        Mesh mesh = new Mesh { name = key };
        List<Vector3> v = new List<Vector3>(); List<Vector3> nrm = new List<Vector3>(); List<Vector2> uv = new List<Vector2>();
        List<int> side = new List<int>(), top = new List<int>();
        float x0 = -w / 2, x1 = w / 2, z0 = -d / 2, z1 = d / 2;

        void Quad(List<int> tris, Vector3 a, Vector3 b, Vector3 c, Vector3 dd, Vector3 outward, float us, float vs)
        {
            int i = v.Count;
            v.AddRange(new[] { a, b, c, dd });
            for (int k = 0; k < 4; k++) nrm.Add(outward);
            uv.AddRange(new[] { new Vector2(0, 0), new Vector2(us, 0), new Vector2(us, vs), new Vector2(0, vs) });
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), outward) >= 0) tris.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            else tris.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
        }

        Quad(side, new Vector3(x1, 0, z1), new Vector3(x0, 0, z1), new Vector3(x0, h, z1), new Vector3(x1, h, z1), Vector3.forward, tilesW, floors);
        Quad(side, new Vector3(x0, 0, z0), new Vector3(x1, 0, z0), new Vector3(x1, h, z0), new Vector3(x0, h, z0), Vector3.back, tilesW, floors);
        Quad(side, new Vector3(x1, 0, z0), new Vector3(x1, 0, z1), new Vector3(x1, h, z1), new Vector3(x1, h, z0), Vector3.right, tilesD, floors);
        Quad(side, new Vector3(x0, 0, z1), new Vector3(x0, 0, z0), new Vector3(x0, h, z0), new Vector3(x0, h, z1), Vector3.left, tilesD, floors);
        Quad(top, new Vector3(x0, h, z0), new Vector3(x1, h, z0), new Vector3(x1, h, z1), new Vector3(x0, h, z1), Vector3.up, 1, 1);

        mesh.SetVertices(v); mesh.SetNormals(nrm); mesh.SetUVs(0, uv);
        mesh.subMeshCount = 2;
        mesh.SetTriangles(side, 0); mesh.SetTriangles(top, 1);
        mesh.RecalculateBounds();

        string path = ModelRoot + "Meshes/CityMeshes.asset";
        if (firstCityMesh == null)
        {
            AssetDatabase.CreateAsset(mesh, path);
            firstCityMesh = mesh;
        }
        else
        {
            AssetDatabase.AddObjectToAsset(mesh, firstCityMesh);
        }

        Meshes[key] = mesh;
        return mesh;
    }

    private static Material Facade(int ci)
    {
        string name = "Facade_" + FacadeNames[ci];
        if (Mats.TryGetValue(name, out Material cached)) return cached;
        string texPath = ModelRoot + "Textures/" + name + ".png";
        Texture2D t = new Texture2D(64, 48, TextureFormat.RGBA32, false);
        Color wall = FacadeColors[ci];
        for (int y = 0; y < 48; y++)
            for (int x = 0; x < 64; x++)
            {
                Color c = wall;
                if (y < 8) c *= 0.88f;
                bool frame = x >= 13 && x < 51 && y >= 12 && y < 36;
                bool glass = x >= 15 && x < 49 && y >= 14 && y < 34;
                if (frame) c = new Color(.32f, .38f, .44f);
                if (glass) c = y > 24 ? new Color(.62f, .82f, .93f) : new Color(.74f, .9f, .97f);
                if (glass && x >= 31 && x < 33) c = Color.white;
                t.SetPixel(x, y, c);
            }
        File.WriteAllBytes(texPath, t.EncodeToPNG());
        Object.DestroyImmediate(t);
        AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceSynchronousImport);
        Material m = M(name, Color.white, 0.2f);
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
        return m;
    }

    // front: +z faces the road. The group is rotated so local +z points to the road.
    private static void Building(Transform parent, float cx, float cz, float w, float d, int floors, int ci, char frontAxis, int frontSign, bool shop)
    {
        float h = floors * 3f;
        Transform g = Group("Building " + floors + "F", parent);
        g.localPosition = new Vector3(cx, Pave, cz);
        g.localRotation = Quaternion.Euler(0f, frontAxis == 'z' ? (frontSign > 0 ? 0f : 180f) : (frontSign > 0 ? 90f : -90f), 0f);

        GameObject body = new GameObject("Body");
        body.transform.SetParent(g, false);
        body.AddComponent<MeshFilter>().sharedMesh = BuildingMesh(w, h, d, Mathf.Max(1, Mathf.RoundToInt(w / 4f)), Mathf.Max(1, Mathf.RoundToInt(d / 4f)), floors);
        body.AddComponent<MeshRenderer>().sharedMaterials = new[] { Facade(ci), C("Roof", .49f, .51f, .55f) };
        BoxCollider bc = body.AddComponent<BoxCollider>();
        bc.center = new Vector3(0, h / 2f, 0); bc.size = new Vector3(w, h, d);

        Cube("Parapet", g, new Vector3(0, h + 0.25f, 0), new Vector3(w + 0.5f, 0.5f, d + 0.5f), C("Parapet", .55f, .57f, .6f), false);
        if (RandInt(0, 10) < 6) Cube("Rooftop unit", g, new Vector3(Rand(-w / 5, w / 5), h + 1.2f, Rand(-d / 5, d / 5)), new Vector3(w * .3f, 1.4f, d * .25f), C("Steel", .66f, .69f, .73f), false);
        if (!shop) return;

        Material awning = C("Awning" + (ci + floors) % 5, new[] { .89f, .29f, .29f, .18f, .93f }[(ci + floors) % 5], new[] { .29f, .5f, .62f, .6f, .62f }[(ci + floors) % 5], new[] { .29f, .8f, .1f, .35f, .15f }[(ci + floors) % 5]);
        Cube("Shop glass", g, new Vector3(-0.7f, 1.4f, d / 2f + 0.08f), new Vector3(w - 3.2f, 2.4f, 0.16f), C("ShopGlass", .12f, .23f, .3f, .7f), false);
        Cube("Shop door", g, new Vector3(w / 2f - 1.5f, 1.2f, d / 2f + 0.1f), new Vector3(1.3f, 2.2f, 0.2f), C("Door", .95f, .9f, .77f), false);
        Cube("Awning", g, new Vector3(0, 3.1f, d / 2f + 0.8f), new Vector3(w - 0.6f, 0.25f, 1.7f), awning, false, new Vector3(8f, 0, 0));
        Cube("Sign board", g, new Vector3(0, 4.1f, d / 2f + 0.1f), new Vector3(w * .6f, 0.8f, 0.2f), C("SignCream", .99f, .95f, .82f), false);
        Label(g, ShopNames[(ci * 3 + floors) % ShopNames.Length], new Vector3(0, 4.1f, d / 2f + 0.22f), 180f, 4f, new Color(.15f, .15f, .15f));
    }

    private static void RowX(Transform parent, int sx, int sz, float from, float to)
    {
        for (float cur = from; cur < to;)
        {
            float w = 8 + RandInt(0, 3) * 2;
            Building(parent, sx * (cur + w / 2f), sz * 13f, w, 12f, RandInt(3, 7), RandInt(0, 7), 'z', -sz, true);
            cur += w;
        }
    }

    private static void RowZ(Transform parent, int sx, int sz, float from, float to)
    {
        for (float cur = from; cur < to;)
        {
            float w = 8 + RandInt(0, 3) * 2;
            Building(parent, sx * 13f, sz * (cur + w / 2f), 12f, w, RandInt(3, 7), RandInt(0, 7), 'x', -sx, true);
            cur += w;
        }
    }

    private static void Towers(Transform parent, int sx, int sz)
    {
        foreach (float a in new[] { 27f, 39f })
            foreach (float b in new[] { 27f, 39f })
                Building(parent, sx * a, sz * b, 11f, 11f, RandInt(8, 14), RandInt(0, 7), 'z', 1, false);
    }

    // ---------------------------------------------------------------- props

    private static void MakeProps()
    {
        Material lampBody = C("LampBody", .11f, .11f, .11f);
        Material lampOff = Unlit("SignalLamp", new Color(.1f, .1f, .1f));

        // Traffic light pole with vehicle head (+z) and pedestrian head (+x).
        GameObject tl = new GameObject("TrafficLight");
        Cube("Pole", tl.transform, new Vector3(0, 2.25f, 0), new Vector3(.25f, 4.5f, .25f), lampBody);
        Cube("Vehicle head", tl.transform, new Vector3(0, 4.7f, 0), new Vector3(.75f, 1.9f, .5f), C("SignalHousing", .08f, .08f, .08f), false);
        Renderer[] lamps = new Renderer[3];
        for (int i = 0; i < 3; i++) lamps[i] = Sph("Lamp" + i, tl.transform, new Vector3(0, 5.3f - i * .6f, .27f), .22f, lampOff).GetComponent<Renderer>();
        Cube("Pedestrian head", tl.transform, new Vector3(.33f, 3.1f, 0), new Vector3(.45f, .9f, .4f), C("SignalHousing", .08f, .08f, .08f), false);
        Renderer pedStop = Sph("PedStop", tl.transform, new Vector3(.56f, 3.3f, 0), .15f, lampOff).GetComponent<Renderer>();
        Renderer pedWalk = Sph("PedWalk", tl.transform, new Vector3(.56f, 2.95f, 0), .15f, lampOff).GetComponent<Renderer>();
        pedStop.transform.localScale = pedWalk.transform.localScale = Vector3.one * .3f;
        TrafficLightHead head = tl.AddComponent<TrafficLightHead>();
        Set(head, "red", p => p.objectReferenceValue = lamps[0]);
        Set(head, "yellow", p => p.objectReferenceValue = lamps[1]);
        Set(head, "green", p => p.objectReferenceValue = lamps[2]);
        Set(head, "pedStop", p => p.objectReferenceValue = pedStop);
        Set(head, "pedWalk", p => p.objectReferenceValue = pedWalk);
        Props["TrafficLight"] = SavePrefab(tl, PrefabRoot + "Props/TrafficLight.prefab");

        GameObject lamp = new GameObject("StreetLamp");
        Cube("Pole", lamp.transform, new Vector3(0, 2.6f, 0), new Vector3(.2f, 5.2f, .2f), lampBody);
        Cube("Arm", lamp.transform, new Vector3(.5f, 5.2f, 0), new Vector3(1.1f, .12f, .12f), lampBody, false);
        Sph("Bulb", lamp.transform, new Vector3(1f, 5.05f, 0), .32f, Unlit("LampBulb", new Color(1f, .93f, .62f)));
        Props["StreetLamp"] = SavePrefab(lamp, PrefabRoot + "Props/StreetLamp.prefab");

        GameObject bench = new GameObject("Bench");
        Material wood = C("Timber", .6f, .35f, .16f);
        Cube("Seat", bench.transform, new Vector3(0, .6f, 0), new Vector3(2f, .12f, .6f), wood);
        Cube("Back", bench.transform, new Vector3(0, .95f, -.3f), new Vector3(2f, .5f, .1f), wood, false);
        Cube("Leg L", bench.transform, new Vector3(-.9f, .3f, 0), new Vector3(.1f, .6f, .5f), lampBody, false);
        Cube("Leg R", bench.transform, new Vector3(.9f, .3f, 0), new Vector3(.1f, .6f, .5f), lampBody, false);
        Props["Bench"] = SavePrefab(bench, PrefabRoot + "Props/Bench.prefab");

        foreach ((string n, Color c) in new[] { ("Green", new Color(.2f, .62f, .25f)), ("Blue", new Color(.15f, .45f, .85f)), ("Yellow", new Color(.97f, .76f, .17f)) })
        {
            GameObject bin = new GameObject("RecyclingBin" + n);
            Cube("Body", bin.transform, new Vector3(0, .65f, 0), new Vector3(.9f, 1.3f, .9f), C("Bin" + n, c.r, c.g, c.b));
            Cube("Lid", bin.transform, new Vector3(0, 1.36f, 0), new Vector3(1f, .14f, 1f), lampBody, false);
            Cube("Symbol", bin.transform, new Vector3(0, .8f, .46f), new Vector3(.45f, .45f, .04f), C("BinSymbol", .96f, .96f, .96f), false);
            Props["Bin" + n] = SavePrefab(bin, PrefabRoot + "Props/RecyclingBin" + n + ".prefab");
        }

        GameObject shelter = new GameObject("BusShelter");
        Material blue = C("ShelterBlue", .18f, .5f, .82f);
        Cube("Roof", shelter.transform, new Vector3(0, 2.7f, 0), new Vector3(4.2f, .18f, 1.9f), blue);
        Cube("Back glass", shelter.transform, new Vector3(0, 1.5f, -.78f), new Vector3(4f, 2.3f, .07f), Glass("ShelterGlass", new Color(.75f, .9f, .96f, .45f)));
        foreach (float x in new[] { -1.95f, 1.95f }) foreach (float z in new[] { -.8f, .8f }) Cube("Post", shelter.transform, new Vector3(x, 1.3f, z), new Vector3(.12f, 2.6f, .12f), lampBody);
        Cube("Bench", shelter.transform, new Vector3(0, .65f, -.45f), new Vector3(2.6f, .12f, .5f), wood);
        Cube("Sign pole", shelter.transform, new Vector3(2.7f, 1.8f, .9f), new Vector3(.15f, 3.6f, .15f), lampBody);
        Cube("Sign", shelter.transform, new Vector3(2.7f, 3.5f, .9f), new Vector3(1.2f, .75f, .1f), C("BusSign", .88f, .29f, .29f), false);
        Label(shelter.transform, "BUS", new Vector3(2.7f, 3.5f, .83f), 180f, 4f, Color.white);
        Props["BusShelter"] = SavePrefab(shelter, PrefabRoot + "Props/BusShelter.prefab");

        Material trunk = C("Trunk", .48f, .29f, .14f);
        GameObject round = new GameObject("Tree_Round");
        Cyl("Trunk", round.transform, new Vector3(0, 1f, 0), .22f, 2f, trunk);
        Sph("Crown", round.transform, new Vector3(0, 3.1f, 0), 1.8f, C("Leaf", .25f, .6f, .17f));
        Sph("Crown top", round.transform, new Vector3(.7f, 3.9f, .3f), 1.2f, C("LeafLight", .42f, .76f, .24f));
        Props["TreeRound"] = SavePrefab(round, PrefabRoot + "Props/Tree_Round.prefab");

        GameObject pine = new GameObject("Tree_Pine");
        Cyl("Trunk", pine.transform, new Vector3(0, 1f, 0), .2f, 2f, trunk);
        for (int i = 0; i < 3; i++) Sph("Tier", pine.transform, new Vector3(0, 2.6f + i * 1.2f, 0), 1.5f - i * .4f, C("Pine", .18f, .49f, .23f));
        Props["TreePine"] = SavePrefab(pine, PrefabRoot + "Props/Tree_Pine.prefab");

        MakeVehicle("Car", 3.4f, false);
        MakeVehicle("Van", 4.4f, false);
        MakeVehicle("Bus", 8.5f, true);

        GameObject ped = new GameObject("Pedestrian");
        Material shirt = C("PedShirt", .2f, .5f, .85f);
        Cube("Torso", ped.transform, new Vector3(0, 1.15f, 0), new Vector3(.5f, .7f, .3f), shirt, false);
        Sph("Head", ped.transform, new Vector3(0, 1.75f, 0), .22f, C("Skin", .94f, .73f, .6f));
        Transform legL = Group("Leg L", ped.transform); legL.localPosition = new Vector3(-.12f, .8f, 0);
        Transform legR = Group("Leg R", ped.transform); legR.localPosition = new Vector3(.12f, .8f, 0);
        Cube("Mesh", legL, new Vector3(0, -.4f, 0), new Vector3(.18f, .8f, .2f), C("PedTrousers", .2f, .22f, .3f), false);
        Cube("Mesh", legR, new Vector3(0, -.4f, 0), new Vector3(.18f, .8f, .2f), C("PedTrousers", .2f, .22f, .3f), false);
        CapsuleCollider cap = ped.AddComponent<CapsuleCollider>(); cap.center = new Vector3(0, .9f, 0); cap.radius = .3f; cap.height = 1.8f;
        Rigidbody prb = ped.AddComponent<Rigidbody>(); prb.isKinematic = true; prb.useGravity = false;
        CityPedestrian cp = ped.AddComponent<CityPedestrian>();
        Set(cp, "leftLeg", p => p.objectReferenceValue = legL);
        Set(cp, "rightLeg", p => p.objectReferenceValue = legR);
        Props["Pedestrian"] = SavePrefab(ped, PrefabRoot + "Props/Pedestrian.prefab");
    }

    private static void MakeVehicle(string kind, float length, bool bus)
    {
        GameObject v = new GameObject(kind);
        Material tyre = C("Tyre", .08f, .08f, .08f);
        Material glass = C("VehicleGlass", .75f, .9f, .97f, .6f);
        float width = bus ? 2.3f : 1.7f;
        if (bus)
        {
            Cube("Body", v.transform, new Vector3(0, 1.75f, 0), new Vector3(length, 2.5f, width), C("BusBody", .95f, .76f, .17f), false);
            Cube("Windows", v.transform, new Vector3(0, 2.35f, 0), new Vector3(length - .3f, .8f, width + .04f), glass, false);
            Cube("Stripe", v.transform, new Vector3(0, 1.1f, 0), new Vector3(length + .02f, .25f, width + .04f), C("BusStripe", .2f, .55f, .3f), false);
            Label(v.transform, "ECO 42", new Vector3(length / 2f + .02f, 2.9f, 0), -90f, 2f, Color.black);
        }
        else if (kind == "Van")
        {
            Cube("Body", v.transform, new Vector3(0, 1.15f, 0), new Vector3(length, 1.5f, width), C("VanBody", .93f, .93f, .93f), false);
            Cube("Cab glass", v.transform, new Vector3(length / 2f - .65f, 1.7f, 0), new Vector3(1.3f, .7f, width + .03f), glass, false);
        }
        else
        {
            Cube("Body", v.transform, new Vector3(0, .8f, 0), new Vector3(length, .9f, width), C("CarBody", .89f, .29f, .29f), false);
            Cube("Cabin", v.transform, new Vector3(-.2f, 1.5f, 0), new Vector3(1.9f, .7f, width - .1f), glass, false);
        }

        v.transform.Find("Body").name = "Body";
        foreach (float x in bus ? new[] { -2.8f, 2.8f } : new[] { -length / 3f, length / 3f })
            foreach (float z in new[] { -1f, 1f })
                Cyl("Wheel", v.transform, new Vector3(x, .4f, z * (width / 2f)), .4f, .3f, tyre, false, new Vector3(90f, 0, 0));
        foreach (float z in new[] { -.55f, .55f })
        {
            Cube("Headlight", v.transform, new Vector3(length / 2f + .02f, bus ? .9f : .85f, z * (width / 1.7f)), new Vector3(.08f, .2f, .3f), Unlit("Headlight", new Color(1f, .96f, .75f)), false);
            Cube("Tail light", v.transform, new Vector3(-length / 2f - .02f, bus ? .9f : .85f, z * (width / 1.7f)), new Vector3(.08f, .2f, .3f), Unlit("TailLight", new Color(.9f, .1f, .1f)), false);
        }

        BoxCollider bc = v.AddComponent<BoxCollider>();
        bc.center = new Vector3(0, bus ? 1.6f : 1f, 0);
        bc.size = new Vector3(length, bus ? 3.2f : 1.9f, width);
        Rigidbody rb = v.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.useGravity = false;
        AudioSource engine = Audio(v, bus ? Clips["bus"] : Clips["car"], 0.2f, true, 45f);
        CityVehicle cv = v.AddComponent<CityVehicle>();
        Set(cv, "length", p => p.floatValue = length);
        Set(cv, "isBus", p => p.boolValue = bus);
        Set(cv, "engine", p => p.objectReferenceValue = engine);
        Props[kind] = SavePrefab(v, PrefabRoot + "Props/" + kind + ".prefab");
    }

    // ---------------------------------------------------------------- blocks

    private static void Slab(Transform parent, string name, float x0, float x1, float z0, float z1, float top, float thickness, Material m, bool collider = true)
    {
        Cube(name, parent, new Vector3((x0 + x1) / 2f, top - thickness / 2f, (z0 + z1) / 2f), new Vector3(x1 - x0, thickness, z1 - z0), m, collider);
    }

    private static void StreetTrees(Transform parent, int sx, int sz)
    {
        GameObject tree = Props["TreeRound"];
        for (int k = 0; k < 5; k++)
        {
            if (k == 2) continue;
            float d = 12f + k * 8f;
            Spawn(tree, parent, new Vector3(sx * d, Pave, sz * 5.9f)).transform.localScale = Vector3.one * .6f;
            Spawn(tree, parent, new Vector3(sx * 5.9f, Pave, sz * d)).transform.localScale = Vector3.one * .6f;
        }
    }

    private static void MakeBlocks()
    {
        Material pave = C("Pavement", .81f, .79f, .73f);
        Material plaza = C("Plaza", .89f, .84f, .68f);
        Material grass = C("Grass", .4f, .64f, .22f);
        Material tile = C("MetroTile", .82f, .82f, .8f);
        Material wallTile = C("MetroWall", .9f, .9f, .86f);

        // Roads, crossings, rails, lamps and signals.
        GameObject roads = new GameObject("CityRoads");
        Material asphalt = C("Asphalt", .27f, .29f, .31f);
        Material asphaltJ = C("AsphaltJunction", .23f, .25f, .27f);
        Material white = C("RoadWhite", .95f, .95f, .92f);
        Material yellow = C("RoadYellow", .96f, .82f, .3f);
        Slab(roads.transform, "Road X", -250, 250, -4, 4, 0f, .5f, asphalt);
        Slab(roads.transform, "Road Z", -4, 4, -250, 250, .005f, .5f, asphalt);
        Slab(roads.transform, "Junction", -4, 4, -4, 4, .01f, .5f, asphaltJ);
        foreach ((float x0, float x1, float z0, float z1, string n) in new[]
        {
            (-250f, 250f, 46f, 250f, "Grass N"), (-250f, 250f, -250f, -46f, "Grass S"),
            (46f, 250f, -46f, 46f, "Grass E"), (-250f, -46f, -46f, 46f, "Grass W")
        })
        {
            Slab(roads.transform, n, x0, x1, z0, z1, -.02f, .3f, grass);
        }
        // Road X and Z cut through the grass strips visually (asphalt is above the grass top).
        for (float i = -120f; i < 120f; i += 5f)
        {
            if (Mathf.Abs(i) < 10.5f) continue;
            Cube("Centre X", roads.transform, new Vector3(i, .03f, 0), new Vector3(2.2f, .02f, .2f), yellow, false);
            Cube("Centre Z", roads.transform, new Vector3(0, .035f, i), new Vector3(.2f, .02f, 2.2f), yellow, false);
        }
        foreach (int sgn in new[] { 1, -1 })
            for (int k = 0; k < 5; k++)
            {
                float d = sgn * (5.2f + k * .9f);
                Cube("Zebra Z", roads.transform, new Vector3(0, .04f, d), new Vector3(7.6f, .02f, .5f), white, false);
                Cube("Zebra X", roads.transform, new Vector3(d, .035f, 0), new Vector3(.5f, .02f, 7.6f), white, false);
            }
        Cube("Stop 0", roads.transform, new Vector3(-10.2f, .04f, 2f), new Vector3(.35f, .02f, 3.6f), white, false);
        Cube("Stop 1", roads.transform, new Vector3(10.2f, .04f, -2f), new Vector3(.35f, .02f, 3.6f), white, false);
        Cube("Stop 2", roads.transform, new Vector3(-2f, .045f, -10.2f), new Vector3(3.6f, .02f, .35f), white, false);
        Cube("Stop 3", roads.transform, new Vector3(2f, .045f, 10.2f), new Vector3(3.6f, .02f, .35f), white, false);

        Material rail = C("Railing", .37f, .37f, .36f);
        foreach (int sd in new[] { 1, -1 })
            foreach (int sg in new[] { 1, -1 })
                foreach ((float a, float b) in new[] { (10f, 20f), (28f, 50f) })
                {
                    float mid = sg * (a + b) / 2f, len = b - a;
                    AddRail(roads.transform, new Vector3(mid, 0, sd * 4.6f), new Vector3(len, .9f, .12f), rail);
                    AddRail(roads.transform, new Vector3(sd * 4.6f, 0, mid), new Vector3(.12f, .9f, len), rail);
                }

        foreach (CrossSpec z in new[]
        {
            new CrossSpec(RoadAxis.X, 1), new CrossSpec(RoadAxis.X, -1), new CrossSpec(RoadAxis.Z, 1), new CrossSpec(RoadAxis.Z, -1)
        })
        {
            GameObject zone = new GameObject("Crosswalk " + z.axis + (z.side > 0 ? "+" : "-"));
            zone.transform.SetParent(roads.transform, false);
            BoxCollider bc = zone.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bool x = z.axis == RoadAxis.X;
            zone.transform.localPosition = x ? new Vector3(z.side * 7.2f, 1.2f, 0) : new Vector3(0, 1.2f, z.side * 7.2f);
            bc.size = x ? new Vector3(4.8f, 2.4f, 9f) : new Vector3(9f, 2.4f, 4.8f);
            CrosswalkZone cz = zone.AddComponent<CrosswalkZone>();
            Set(cz, "axis", p => p.enumValueIndex = (int)z.axis);
            Set(cz, "side", p => p.intValue = z.side);
        }

        foreach ((float x, float z, float yaw, RoadAxis axis, RoadAxis crosses) in new[]
        {
            (-5.2f, 5.2f, -90f, RoadAxis.X, RoadAxis.X), (5.2f, -5.2f, 90f, RoadAxis.X, RoadAxis.X),
            (-5.2f, -5.2f, 180f, RoadAxis.Z, RoadAxis.Z), (5.2f, 5.2f, 0f, RoadAxis.Z, RoadAxis.Z)
        })
        {
            GameObject light = Spawn(Props["TrafficLight"], roads.transform, new Vector3(x, Pave, z), yaw);
            TrafficLightHead h = light.GetComponent<TrafficLightHead>();
            Set(h, "axis", p => p.enumValueIndex = (int)axis);
            Set(h, "crossesRoad", p => p.enumValueIndex = (int)crosses);
        }

        for (int i = 0; i < 5; i++)
        {
            float d = 15f + i * 8f;
            if (i == 1) continue;
            Spawn(Props["StreetLamp"], roads.transform, new Vector3(-d, Pave, 4.9f));
            Spawn(Props["StreetLamp"], roads.transform, new Vector3(d, Pave, -4.9f), 180f);
            Spawn(Props["StreetLamp"], roads.transform, new Vector3(4.9f, Pave, d), 90f);
            Spawn(Props["StreetLamp"], roads.transform, new Vector3(-4.9f, Pave, -d), -90f);
        }
        SavePrefab(roads, PrefabRoot + "Blocks/CityRoads.prefab");

        // Plaza block with the metro entrance and its stairwell.
        GameObject plazaBlock = new GameObject("CityBlock_Plaza");
        Transform pt = plazaBlock.transform;
        Slab(pt, "Plaza west", 4, HoleX0, 4, 46, Pave, .5f, plaza);
        Slab(pt, "Plaza south", HoleX0, HoleX1, 4, HoleZ0, Pave, .5f, plaza);
        Slab(pt, "Plaza north", HoleX0, HoleX1, HoleZ1, 46, Pave, .5f, plaza);
        Slab(pt, "Plaza east", HoleX1, 46, 4, 46, Pave, .5f, plaza);
        MetroEntrance(pt);
        RowX(pt, 1, 1, 26, 46); RowZ(pt, 1, 1, 26, 46); Towers(pt, 1, 1);
        Spawn(Props["BusShelter"], pt, new Vector3(5.4f, Pave, 24f), -90f);
        for (int i = 0; i < 3; i++)
        {
            Spawn(Props[new[] { "BinGreen", "BinBlue", "BinYellow" }[i]], pt, new Vector3(16f + i * 1.4f, Pave, 6.8f));
            Spawn(Props["Bench"], pt, new Vector3(18f + i * 3f, Pave, 22.5f), 180f);
        }
        Spawn(Props["TreeRound"], pt, new Vector3(20f, Pave, 14f)); Spawn(Props["TreeRound"], pt, new Vector3(22f, Pave, 20f)).transform.localScale = Vector3.one * .8f;
        Spawn(Props["TreePine"], pt, new Vector3(7f, Pave, 14f)).transform.localScale = Vector3.one * .7f;
        StreetTrees(pt, 1, 1);
        SavePrefab(plazaBlock, PrefabRoot + "Blocks/CityBlock_Plaza.prefab");

        GameObject nw = new GameObject("CityBlock_NW");
        Slab(nw.transform, "Pavement", 4, 46, 4, 46, Pave, .5f, pave, true);
        foreach (Transform t in nw.transform) t.localPosition = new Vector3(-t.localPosition.x, t.localPosition.y, t.localPosition.z);
        RowX(nw.transform, -1, 1, 7, 46); RowZ(nw.transform, -1, 1, 21, 46); Towers(nw.transform, -1, 1);
        Spawn(Props["BusShelter"], nw.transform, new Vector3(-24f, Pave, 5.4f), 180f);
        StreetTrees(nw.transform, -1, 1);
        Spawn(Props["BinGreen"], nw.transform, new Vector3(-8.5f, Pave, 6.8f)); Spawn(Props["BinBlue"], nw.transform, new Vector3(-9.9f, Pave, 6.8f)); Spawn(Props["BinYellow"], nw.transform, new Vector3(-11.3f, Pave, 6.8f));
        SavePrefab(nw, PrefabRoot + "Blocks/CityBlock_NW.prefab");

        GameObject se = new GameObject("CityBlock_SE");
        Slab(se.transform, "Pavement", 4, 46, -46, -4, Pave, .5f, pave);
        RowX(se.transform, 1, -1, 7, 46); RowZ(se.transform, 1, -1, 21, 46); Towers(se.transform, 1, -1);
        Spawn(Props["BusShelter"], se.transform, new Vector3(24f, Pave, -5.4f), 0f);
        StreetTrees(se.transform, 1, -1);
        Spawn(Props["BinGreen"], se.transform, new Vector3(8.5f, Pave, -6.8f)); Spawn(Props["BinBlue"], se.transform, new Vector3(9.9f, Pave, -6.8f)); Spawn(Props["BinYellow"], se.transform, new Vector3(11.3f, Pave, -6.8f));
        SavePrefab(se, PrefabRoot + "Blocks/CityBlock_SE.prefab");

        MakePark(grass);

        GameObject sky = new GameObject("CitySkyline");
        for (int ix = -6; ix <= 6; ix++)
            for (int iz = -6; iz <= 6; iz++)
            {
                int cx = ix * 16, cz = iz * 16;
                if (Mathf.Max(Mathf.Abs(cx), Mathf.Abs(cz)) < 64 || Mathf.Abs(cx) < 10 || Mathf.Abs(cz) < 10) continue;
                BuildingAt(sky.transform, cx, cz, 12f, 12f, RandInt(9, 20), RandInt(0, 7));
            }
        foreach (int sz in new[] { -1, 1 })
            for (int ix = -3; ix <= 3; ix++)
            {
                if (Mathf.Abs(ix * 16) < 10) continue;
                BuildingAt(sky.transform, ix * 16, sz * 52, 12f, 10f, RandInt(6, 12), RandInt(0, 7));
            }
        SavePrefab(sky, PrefabRoot + "Blocks/CitySkyline.prefab");

        MakeSubway(tile, wallTile);
        MakeTraffic();
    }

    private struct CrossSpec
    {
        public RoadAxis axis; public int side;
        public CrossSpec(RoadAxis a, int s) { axis = a; side = s; }
    }

    private static void AddRail(Transform parent, Vector3 pos, Vector3 size, Material m)
    {
        GameObject r = Cube("Railing", parent, pos + new Vector3(0, Pave + size.y / 2f, 0), size, m, true);
        BoxCollider bc = r.GetComponent<BoxCollider>();
        bc.size = new Vector3(1f, 3f / size.y, 1f);
    }

    private static void BuildingAt(Transform parent, float cx, float cz, float w, float d, int floors, int ci)
    {
        float h = floors * 3f;
        GameObject b = new GameObject("Tower " + floors + "F");
        b.transform.SetParent(parent, false);
        b.transform.localPosition = new Vector3(cx, 0, cz);
        b.AddComponent<MeshFilter>().sharedMesh = BuildingMesh(w, h, d, 3, 3, floors);
        b.AddComponent<MeshRenderer>().sharedMaterials = new[] { Facade(ci), C("Roof", .49f, .51f, .55f) };
        BoxCollider bc = b.AddComponent<BoxCollider>();
        bc.center = new Vector3(0, h / 2f, 0); bc.size = new Vector3(w, h, d);
    }

    private static void MetroEntrance(Transform parent)
    {
        Material step = C("StairStone", .62f, .62f, .6f);
        Material wall = C("StairWall", .75f, .74f, .7f);
        const int steps = 30;
        float run = (HoleZ1 - HoleZ0) / steps;
        for (int i = 0; i < steps; i++)
        {
            float top = Pave - 0.2f * (i + 1);
            float z = HoleZ0 + run * (i + .5f);
            Cube("Step " + i, parent, new Vector3((HoleX0 + HoleX1) / 2f, (top + HallFloor - 0.3f) / 2f, z),
                new Vector3(HoleX1 - HoleX0, top - (HallFloor - 0.3f), run), step);
        }
        float wallBottom = HallFloor - 0.3f, wallTop = Pave + 1f;
        foreach (float x in new[] { HoleX0 - 0.15f, HoleX1 + 0.15f })
            Cube("Stair wall", parent, new Vector3(x, (wallBottom + wallTop) / 2f, (HoleZ0 + HoleZ1) / 2f + .2f), new Vector3(.3f, wallTop - wallBottom, HoleZ1 - HoleZ0 + .4f), wall);
        Material post = C("MetroPost", .15f, .15f, .15f);
        foreach (float x in new[] { HoleX0 - .5f, HoleX1 + .5f }) Cube("Sign post", parent, new Vector3(x, Pave + 1.8f, HoleZ0 - .4f), new Vector3(.2f, 3.6f, .2f), post);
        Cube("Sign board", parent, new Vector3((HoleX0 + HoleX1) / 2f, Pave + 3.4f, HoleZ0 - .4f), new Vector3(5.2f, 1.1f, .25f), C("MetroRed", .85f, .2f, .18f), false);
        Label(parent, "METRO", new Vector3((HoleX0 + HoleX1) / 2f, Pave + 3.4f, HoleZ0 - .55f), 0f, 7f, Color.white);
        Label(parent, "METRO", new Vector3((HoleX0 + HoleX1) / 2f, Pave + 3.4f, HoleZ0 - .25f), 180f, 7f, Color.white);
    }

    private static void MakePark(Material grass)
    {
        GameObject park = new GameObject("CityBlock_Park");
        Transform t = park.transform;
        Slab(t, "Park lawn", -46, -4, -46, -4, Pave, .5f, grass);
        Material path = C("ParkPath", .85f, .75f, .54f);
        Cube("Path Z", t, new Vector3(-26, Pave + .02f, -26), new Vector3(2.4f, .04f, 40f), path, false);
        Cube("Path X", t, new Vector3(-26, Pave + .025f, -26), new Vector3(40f, .04f, 2.4f), path, false);
        Cyl("Pond rim", t, new Vector3(-36, Pave + .02f, -34), 1f, .1f, C("PondRim", .62f, .6f, .56f)).transform.localScale = new Vector3(19.6f, .05f, 13.6f);
        Cyl("Pond", t, new Vector3(-36, Pave + .08f, -34), 1f, .1f, C("Water", .25f, .62f, .85f, .9f), false).transform.localScale = new Vector3(18f, .05f, 12f);
        Cyl("Fountain basin", t, new Vector3(-26, Pave + .4f, -26), 3f, .8f, C("Stone", .73f, .72f, .68f));
        Cyl("Fountain water", t, new Vector3(-26, Pave + .78f, -26), 2.6f, .1f, C("FountainWater", .34f, .71f, .92f, .9f), false);
        Cyl("Fountain stem", t, new Vector3(-26, Pave + 1.5f, -26), .2f, 1.8f, C("Stone", .73f, .72f, .68f));
        Sph("Fountain jet", t, new Vector3(-26, Pave + 2.8f, -26), .7f, C("FountainJet", .6f, .84f, .96f, .9f));
        for (int i = 0; i < 48; i++)
        {
            float x = -8 - Rand(0, 36), z = -8 - Rand(0, 36);
            if (Mathf.Abs(x + 26) < 2.6f || Mathf.Abs(z + 26) < 2.6f) continue;
            if (Mathf.Pow((x + 36) / 10.2f, 2) + Mathf.Pow((z + 34) / 7.2f, 2) < 1f) continue;
            GameObject tree = Spawn(Props[RandInt(0, 10) < 3 ? "TreePine" : "TreeRound"], t, new Vector3(x, Pave, z), Rand(0, 360));
            tree.transform.localScale = Vector3.one * Rand(.9f, 1.5f);
        }
        for (int i = 0; i < 70; i++)
        {
            float x = -8 - Rand(0, 36), z = -8 - Rand(0, 36);
            if (Mathf.Abs(x + 26) < 2.2f || Mathf.Abs(z + 26) < 2.2f || Mathf.Pow((x + 36) / 10.6f, 2) + Mathf.Pow((z + 34) / 7.6f, 2) < 1f) continue;
            Color[] cols = { new Color(1f, .44f, .65f), new Color(1f, .82f, .25f), Color.white, new Color(.69f, .42f, 1f) };
            Color c = cols[i % 4];
            Sph("Flower", t, new Vector3(x, Pave + .2f, z), .22f, C("Flower" + i % 4, c.r, c.g, c.b));
        }
        foreach ((float x, float z, float yaw) in new[] { (-26f, -21.5f, 180f), (-26f, -30.5f, 0f), (-21.5f, -26f, -90f), (-30.5f, -26f, 90f), (-12f, -8.6f, 0f), (-8.6f, -12f, 90f) })
            Spawn(Props["Bench"], t, new Vector3(x, Pave, z), yaw);
        Spawn(Props["BinGreen"], t, new Vector3(-8.5f, Pave, -6.8f)); Spawn(Props["BinBlue"], t, new Vector3(-9.9f, Pave, -6.8f)); Spawn(Props["BinYellow"], t, new Vector3(-11.3f, Pave, -6.8f));
        Spawn(Props["BusShelter"], t, new Vector3(-5.4f, Pave, -24f), 90f);
        Material fence = C("ParkFence", .55f, .36f, .2f);
        Cube("Fence N", t, new Vector3(-25, Pave + .5f, -46.2f), new Vector3(42f, 1f, .15f), fence, true);
        Cube("Fence W", t, new Vector3(-46.2f, Pave + .5f, -25), new Vector3(.15f, 1f, 42f), fence, true);
        StreetTrees(t, -1, -1);
        SavePrefab(park, PrefabRoot + "Blocks/CityBlock_Park.prefab");
    }

    // ---------------------------------------------------------------- subway

    private static void MakeSubway(Material tile, Material wallTile)
    {
        GameObject sw = new GameObject("CitySubway");
        Transform t = sw.transform;
        Material concrete = C("MetroConcrete", .5f, .5f, .5f);
        Material dark = C("TunnelDark", .13f, .13f, .15f);
        Slab(t, "Platform floor", 8, 26, 8, 23, HallFloor, .5f, tile);
        Slab(t, "Track bed", -42, 72, 23, 26, TrackFloor, .5f, C("TrackBed", .33f, .31f, .28f));
        Cube("Hall wall W", t, new Vector3(7.85f, (HallFloor + -.4f) / 2f, 15.5f), new Vector3(.3f, 5.6f, 15f), wallTile);
        Cube("Hall wall E", t, new Vector3(26.15f, (HallFloor + -.4f) / 2f, 15.5f), new Vector3(.3f, 5.6f, 15f), wallTile);
        Cube("Hall wall S", t, new Vector3(17f, (HallFloor + -.4f) / 2f, 7.85f), new Vector3(18.6f, 5.6f, .3f), wallTile);
        Cube("Platform edge", t, new Vector3(17f, HallFloor + .02f, 22.7f), new Vector3(18f, .04f, .5f), C("PlatformEdge", .96f, .82f, .2f), false);
        Cube("Tunnel back wall", t, new Vector3(17f, (TrackFloor + -.4f) / 2f, 26.15f), new Vector3(114f, 6.5f, .3f), dark);
        Cube("Tunnel ceiling W", t, new Vector3(-17f, -3f, 24.5f), new Vector3(50f, .4f, 3.4f), dark);
        Cube("Tunnel ceiling E", t, new Vector3(49f, -3f, 24.5f), new Vector3(46f, .4f, 3.4f), dark);
        Cube("Tunnel wall W front", t, new Vector3(-17f, (TrackFloor - 3f) / 2f, 22.9f), new Vector3(50f, 3.9f, .3f), dark);
        Cube("Tunnel wall E front", t, new Vector3(49f, (TrackFloor - 3f) / 2f, 22.9f), new Vector3(46f, 3.9f, .3f), dark);
        foreach (float z in new[] { 23.9f, 25.1f })
            Cube("Rail", t, new Vector3(15f, TrackFloor + .27f, z), new Vector3(114f, .12f, .12f), C("RailSteel", .6f, .62f, .65f), false);
        foreach (float x in new[] { 11f, 17f, 23f })
        {
            GameObject lightObj = new GameObject("Hall light");
            lightObj.transform.SetParent(t, false);
            lightObj.transform.localPosition = new Vector3(x, -1.6f, 15f);
            Light l = lightObj.AddComponent<Light>();
            l.type = LightType.Point; l.color = new Color(1f, .95f, .8f); l.intensity = 6f; l.range = 14f; l.shadows = LightShadows.None;
            Cube("Light panel", t, new Vector3(x, -.5f, 15f), new Vector3(3f, .1f, .6f), Unlit("LightPanel", new Color(1f, .97f, .85f)), false);
        }
        GameObject trackLight = new GameObject("Track light");
        trackLight.transform.SetParent(t, false);
        trackLight.transform.localPosition = new Vector3(17f, -4f, 24.5f);
        Light tl = trackLight.AddComponent<Light>();
        tl.type = LightType.Point; tl.color = new Color(1f, .9f, .7f); tl.intensity = 5f; tl.range = 14f; tl.shadows = LightShadows.None;
        Label(t, "PLATFORM 1", new Vector3(17f, -2.6f, 22.4f), 0f, 8f, Color.white);
        Cube("Platform sign", t, new Vector3(17f, -2.6f, 22.7f), new Vector3(6f, 1.1f, .15f), C("MetroBlue", .1f, .3f, .65f), false);
        Label(t, "EXIT", new Vector3(8.1f, -2.6f, 15f), -90f, 6f, new Color(.3f, 1f, .5f));

        GameObject train = new GameObject("Train");
        train.transform.SetParent(t, false);
        train.transform.localPosition = new Vector3(70f, TrackFloor + .3f, 24.5f);
        Material trainBody = C("TrainBody", .9f, .91f, .94f);
        for (int i = 0; i < 3; i++)
        {
            float x = (i - 1) * 8.2f;
            Cube("Car " + i, train.transform, new Vector3(x, 1.6f, 0), new Vector3(8f, 3.1f, 2.7f), trainBody);
            Cube("Stripe " + i, train.transform, new Vector3(x, 1.1f, 0), new Vector3(8.02f, .35f, 2.72f), C("TrainStripe", .15f, .55f, .3f), false);
            Cube("Windows " + i, train.transform, new Vector3(x, 2.2f, 0), new Vector3(7.5f, .9f, 2.74f), C("TrainWindow", .5f, .75f, .9f, .7f), false);
            Cube("Door " + i, train.transform, new Vector3(x, 1.3f, -1.37f), new Vector3(1.6f, 2.2f, .06f), C("TrainDoor", .25f, .28f, .33f), false);
        }
        AudioSource rumble = Audio(train, Clips["rumble"], 0f, true, 50f);
        GameObject chimeObj = new GameObject("Chime");
        chimeObj.transform.SetParent(train.transform, false);
        AudioSource chime = Audio(chimeObj, Clips["chime"], .8f, true, 40f, false);
        chime.loop = false;
        SubwayTrain st = train.AddComponent<SubwayTrain>();
        Set(st, "rumble", p => p.objectReferenceValue = rumble);
        Set(st, "chime", p => p.objectReferenceValue = chime);
        SavePrefab(sw, PrefabRoot + "Blocks/CitySubway.prefab");
    }

    // ---------------------------------------------------------------- traffic

    private static void MakeTraffic()
    {
        GameObject traffic = new GameObject("CityTraffic");
        CityTraffic manager = traffic.AddComponent<CityTraffic>();
        GameObject signals = new GameObject("Signals");
        signals.transform.SetParent(traffic.transform, false);
        signals.transform.localPosition = new Vector3(5.2f, 3f, 5.2f);
        TrafficSignalController controller = signals.AddComponent<TrafficSignalController>();
        AudioSource beep = Audio(signals, Clips["beep"], .35f, true, 30f, false);
        Set(controller, "walkBeep", p => p.objectReferenceValue = beep);
        Set(manager, "signals", p => p.objectReferenceValue = controller);

        float[] starts = { -78f, -56f, -36f, -14f, 18f, 44f };
        (RoadAxis axis, int sign, float offset)[] lanes =
        {
            (RoadAxis.X, 1, 2f), (RoadAxis.X, -1, -2f), (RoadAxis.Z, 1, -2f), (RoadAxis.Z, -1, 2f)
        };
        Color[] palette =
        {
            new Color(.89f, .29f, .29f), new Color(.18f, .5f, .82f), new Color(.95f, .76f, .17f), Color.white,
            new Color(.25f, .7f, .29f), new Color(.94f, .5f, .15f), new Color(.54f, .36f, .78f)
        };
        Transform fleet = Group("Vehicles", traffic.transform);
        for (int li = 0; li < lanes.Length; li++)
            for (int k = 0; k < starts.Length; k++)
            {
                bool bus = k == 2;
                string kind = bus ? "Bus" : RandInt(0, 4) == 0 ? "Van" : "Car";
                GameObject v = Spawn(Props[kind], fleet, Vector3.zero);
                v.name = kind + " L" + li + "_" + k;
                float s = starts[k] + li * 2f;
                CityVehicle cv = v.GetComponent<CityVehicle>();
                Set(cv, "lane", p => p.intValue = li);
                Set(cv, "startS", p => p.floatValue = s);
                Transform body = v.transform.Find("Body");
                Material tint = bus ? C(li % 2 == 0 ? "BusBody" : "BusBodyRed", li % 2 == 0 ? .95f : .88f, li % 2 == 0 ? .76f : .27f, li % 2 == 0 ? .17f : .27f)
                                    : kind == "Van" ? C("VanBody" + (k % 3), palette[(li + k) % 7].r, palette[(li + k) % 7].g, palette[(li + k) % 7].b)
                                                    : C("CarBody" + (li * 3 + k) % 7, palette[(li * 3 + k) % 7].r, palette[(li * 3 + k) % 7].g, palette[(li * 3 + k) % 7].b);
                if (body != null) body.GetComponent<MeshRenderer>().sharedMaterial = tint;
                (RoadAxis axis, int sign, float offset) lane = lanes[li];
                float along = lane.sign * s;
                v.transform.localPosition = lane.axis == RoadAxis.X ? new Vector3(along, .02f, lane.offset) : new Vector3(lane.offset, .02f, along);
                v.transform.localRotation = Quaternion.Euler(0, lane.axis == RoadAxis.X ? (lane.sign > 0 ? 0 : 180) : (lane.sign > 0 ? -90 : 90), 0);
            }

        Transform people = Group("Pedestrians", traffic.transform);
        foreach ((RoadAxis axis, float dist) in new[] { (RoadAxis.X, 7.2f), (RoadAxis.X, -7.2f), (RoadAxis.Z, 7.2f), (RoadAxis.Z, -7.2f) })
            foreach (float start in new[] { -5.5f, 5.5f })
            {
                GameObject p = Spawn(Props["Pedestrian"], people, Vector3.zero);
                CityPedestrian cp = p.GetComponent<CityPedestrian>();
                Set(cp, "crossesRoad", sp => sp.enumValueIndex = (int)axis);
                Set(cp, "crossingDistance", sp => sp.floatValue = dist);
                Set(cp, "startOffset", sp => sp.floatValue = start);
                p.transform.localPosition = axis == RoadAxis.X ? new Vector3(dist, Pave, start) : new Vector3(start, Pave, dist);
            }
        SavePrefab(traffic, PrefabRoot + "Blocks/CityTraffic.prefab");
    }

    // ---------------------------------------------------------------- assembly

    private static void MakeEcoCity()
    {
        GameObject root = new GameObject("EcoCity");
        foreach (string b in new[] { "CityRoads", "CityBlock_Plaza", "CityBlock_NW", "CityBlock_SE", "CityBlock_Park", "CitySkyline", "CitySubway", "CityTraffic" })
            PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabRoot + "Blocks/" + b + ".prefab"), root.transform);
        GameObject city = SavePrefab(root, PrefabRoot + "EcoCity.prefab");

        GameObject level = new GameObject("EcoCityLevel");
        PrefabUtility.InstantiatePrefab(city, level.transform);
        GameObject spawn = new GameObject("PlayerSpawn");
        spawn.transform.SetParent(level.transform, false);
        spawn.transform.localPosition = new Vector3(7.5f, .2f, 6.6f);
        GameObject amb = new GameObject("City ambience");
        amb.transform.SetParent(level.transform, false);
        Audio(amb, Clips["ambience"], .3f, false);
        SavePrefab(level, PrefabRoot + "EcoCityLevel.prefab");
    }

    private static void MakeScene()
    {
        AssetDatabase.DeleteAsset(ScenePath);
        if (!AssetDatabase.CopyAsset(BeachScenePath, ScenePath)) throw new Exception("Could not copy the Beach scene.");
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        try
        {
            SceneManager.SetActiveScene(scene);
            List<GameObject> remove = new List<GameObject>();
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (Transform tr in root.GetComponentsInChildren<Transform>(true))
                {
                    GameObject go = tr.gameObject;
                    if (PrefabUtility.IsOutermostPrefabInstanceRoot(go))
                    {
                        string srcPath = AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(go));
                        if (srcPath.Contains("/Beach/")) remove.Add(go);
                    }
                    else if (tr.name == "Boat Prompt" && !PrefabUtility.IsPartOfPrefabInstance(go))
                    {
                        remove.Add(go);
                    }
                }
            foreach (GameObject g in remove) if (g != null) Object.DestroyImmediate(g);

            GameObject level = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabRoot + "EcoCityLevel.prefab"), scene);
            PlayerMovement player = null;
            foreach (GameObject root in scene.GetRootGameObjects())
                if (player == null) player = root.GetComponentInChildren<PlayerMovement>(true);
            if (player != null)
            {
                CharacterController cc = player.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                player.transform.SetPositionAndRotation(level.transform.Find("PlayerSpawn").position, Quaternion.Euler(0f, 90f, 0f));
                if (cc != null) cc.enabled = true;
            }
            EditorSceneManager.SaveScene(scene);
        }
        finally
        {
            EditorSceneManager.CloseScene(scene, true);
        }
    }
}
