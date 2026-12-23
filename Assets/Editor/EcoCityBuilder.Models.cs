using System;
using System.Collections.Generic;
using System.IO;
using EcoClean.Environment;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// Detailed models for the City builder: trees, vehicles, traffic lights, train, people and sounds.
public static partial class EcoCityBuilder
{
    // ---------------------------------------------------------------- mesh toolkit

    private sealed class MeshBuilder
    {
        private readonly List<Vector3> v = new List<Vector3>();
        private readonly List<Vector3> n = new List<Vector3>();
        private readonly List<int> t = new List<int>();

        // Adds a flat-shaded triangle whose normal points toward outwardHint.
        public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 outwardHint)
        {
            Vector3 cross = Vector3.Cross(b - a, c - a);
            if (cross.sqrMagnitude < 1e-10f) return;
            Vector3 nrm = cross.normalized;
            if (Vector3.Dot(nrm, outwardHint) < 0f) { Vector3 tmp = b; b = c; c = tmp; nrm = -nrm; }
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c);
            n.Add(nrm); n.Add(nrm); n.Add(nrm);
            t.Add(i); t.Add(i + 1); t.Add(i + 2);
        }

        public Mesh ToMesh()
        {
            Mesh m = new Mesh();
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }
    }

    private static Mesh Cached(string key, Func<Mesh> make)
    {
        if (Meshes.TryGetValue(key, out Mesh m)) return m;
        m = make();
        m.name = key;
        string path = ModelRoot + "Meshes/CityMeshes.asset";
        if (firstCityMesh == null)
        {
            AssetDatabase.CreateAsset(m, path);
            firstCityMesh = m;
        }
        else
        {
            AssetDatabase.AddObjectToAsset(m, firstCityMesh);
        }

        Meshes[key] = m;
        return m;
    }

    // Tapered column from y = 0 to h; rt = 0 gives a cone.
    private static Mesh FrustumMesh(float rb, float rt, float h, int sides = 7) => Cached($"F{rb}_{rt}_{h}_{sides}", () =>
    {
        MeshBuilder b = new MeshBuilder();
        for (int i = 0; i < sides; i++)
        {
            float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
            Vector3 b0 = new Vector3(Mathf.Cos(a0) * rb, 0, Mathf.Sin(a0) * rb), b1 = new Vector3(Mathf.Cos(a1) * rb, 0, Mathf.Sin(a1) * rb);
            Vector3 t0 = new Vector3(Mathf.Cos(a0) * rt, h, Mathf.Sin(a0) * rt), t1 = new Vector3(Mathf.Cos(a1) * rt, h, Mathf.Sin(a1) * rt);
            Vector3 mid = new Vector3(Mathf.Cos((a0 + a1) / 2f), 0, Mathf.Sin((a0 + a1) / 2f));
            b.Tri(b0, b1, t1, mid);
            b.Tri(b0, t1, t0, mid);
            b.Tri(new Vector3(0, h, 0), t0, t1, Vector3.up);
            b.Tri(Vector3.zero, b0, b1, Vector3.down);
        }
        return b.ToMesh();
    });

    // Lumpy low-poly foliage ball of radius about 1.
    private static Mesh BlobMesh(int seed) => Cached("Blob" + seed, () =>
    {
        float g = (1f + Mathf.Sqrt(5f)) / 2f;
        Vector3[] ico =
        {
            new Vector3(-1, g, 0), new Vector3(1, g, 0), new Vector3(-1, -g, 0), new Vector3(1, -g, 0),
            new Vector3(0, -1, g), new Vector3(0, 1, g), new Vector3(0, -1, -g), new Vector3(0, 1, -g),
            new Vector3(g, 0, -1), new Vector3(g, 0, 1), new Vector3(-g, 0, -1), new Vector3(-g, 0, 1)
        };
        int[] f =
        {
            0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
            3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1
        };
        Vector3 Jit(Vector3 p)
        {
            p.Normalize();
            float h = Mathf.Abs(Mathf.Sin(p.x * 12.9898f + p.y * 78.233f + p.z * 37.719f + seed * 4.1f) * 43758.5453f) % 1f;
            return p * (1f + (h - .5f) * .3f);
        }

        MeshBuilder b = new MeshBuilder();
        for (int i = 0; i < f.Length; i += 3)
        {
            Vector3 a = ico[f[i]].normalized, bb = ico[f[i + 1]].normalized, c = ico[f[i + 2]].normalized;
            Vector3 ab = ((a + bb) / 2f).normalized, bc = ((bb + c) / 2f).normalized, ca = ((c + a) / 2f).normalized;
            foreach ((Vector3 p, Vector3 q, Vector3 r) in new[] { (a, ab, ca), (ab, bb, bc), (ca, bc, c), (ab, bc, ca) })
                b.Tri(Jit(p), Jit(q), Jit(r), p + q + r);
        }
        return b.ToMesh();
    });

    // Convex 2D profile (x, y) extruded along z, centred on z = 0.
    private static Mesh PrismMesh(Vector2[] profile, float width) => Cached("P" + string.Join("_", Array.ConvertAll(profile, p => p.x + "," + p.y)) + "w" + width, () =>
    {
        MeshBuilder b = new MeshBuilder();
        float h = width / 2f;
        Vector2 centre = Vector2.zero;
        foreach (Vector2 p in profile) centre += p;
        centre /= profile.Length;
        for (int i = 1; i < profile.Length - 1; i++)
        {
            b.Tri(new Vector3(profile[0].x, profile[0].y, h), new Vector3(profile[i].x, profile[i].y, h), new Vector3(profile[i + 1].x, profile[i + 1].y, h), Vector3.forward);
            b.Tri(new Vector3(profile[0].x, profile[0].y, -h), new Vector3(profile[i].x, profile[i].y, -h), new Vector3(profile[i + 1].x, profile[i + 1].y, -h), Vector3.back);
        }

        for (int i = 0; i < profile.Length; i++)
        {
            Vector2 p = profile[i], q = profile[(i + 1) % profile.Length];
            Vector2 outward = (p + q) / 2f - centre;
            Vector3 hint = new Vector3(outward.x, outward.y, 0);
            b.Tri(new Vector3(p.x, p.y, -h), new Vector3(q.x, q.y, -h), new Vector3(q.x, q.y, h), hint);
            b.Tri(new Vector3(p.x, p.y, -h), new Vector3(q.x, q.y, h), new Vector3(p.x, p.y, h), hint);
        }
        return b.ToMesh();
    });

    private static GameObject Part(string name, Transform parent, Mesh mesh, Vector3 pos, Vector3 scale, Vector3 euler, Material mat, bool collider = false) =>
        Prim(name, parent, mesh, pos, scale, mat, collider, euler);

    private static AudioSource Src(GameObject owner, string name, AudioClip clip, bool loop, bool playOnAwake, float maxDistance, float volume, bool spatial = true)
    {
        GameObject c = new GameObject(name);
        c.transform.SetParent(owner.transform, false);
        AudioSource a = c.AddComponent<AudioSource>();
        a.clip = clip; a.loop = loop; a.playOnAwake = playOnAwake; a.volume = volume;
        a.spatialBlend = spatial ? 1f : 0f;
        a.rolloffMode = AudioRolloffMode.Linear; a.minDistance = 2.5f; a.maxDistance = maxDistance;
        a.dopplerLevel = 0.5f;
        return a;
    }

    private static void ZoneAudio(GameObject go, int zone, float volume)
    {
        ZonedAudio z = go.AddComponent<ZonedAudio>();
        Set(z, "zone", p => p.enumValueIndex = zone);
        Set(z, "volume", p => p.floatValue = volume);
    }

    // ---------------------------------------------------------------- sounds

    private static void MakeAudio()
    {
        const int R = 22050;
        System.Random n = new System.Random(7);
        float Noise() => (float)(n.NextDouble() * 2.0 - 1.0);
        float[] Lowpass(float[] s, float k) { float y = 0; for (int i = 0; i < s.Length; i++) { y += (s[i] - y) * k; s[i] = y; } return s; }
        float[] Noises(int len) { float[] s = new float[len]; for (int i = 0; i < len; i++) s[i] = Noise(); return s; }
        float[] Band(int len, float lo, float hi)
        {
            float[] a = Lowpass(Noises(len), hi), b = Lowpass(Noises(len), lo);
            float[] o = new float[len];
            for (int i = 0; i < len; i++) o[i] = a[i] - b[i];
            return o;
        }
        void Echo(float[] s, int d, float gain) { for (int i = d; i < s.Length; i++) s[i] += s[i - d] * gain; }
        float Tau(float x) => Mathf.PI * 2f * x;

        Clips["city"] = Wav("CityAmbience", 12f, R, null, buf =>
        {
            float[] rumble = Lowpass(Noises(buf.Length), 0.012f), traffic = Lowpass(Noises(buf.Length), 0.07f);
            for (int i = 0; i < buf.Length; i++)
            {
                float t = i / (float)R;
                float swell = 0.45f + 0.3f * Mathf.Sin(Tau(t / 6f)) + 0.2f * Mathf.Sin(Tau(t / 4f + 1f));
                buf[i] = rumble[i] * 5f + traffic[i] * 1.6f * swell + 0.05f * Mathf.Sin(Tau(60 * t));
                float d = t - 5.1f;
                if (d > 0f && d < 0.5f) buf[i] += 0.05f * (Mathf.Sin(Tau(420 * t)) + Mathf.Sin(Tau(525 * t))) * Mathf.Sin(Mathf.PI * d / 0.5f);
            }
        }, true);

        Clips["birds"] = Wav("Birds", 10f, R, null, buf =>
        {
            System.Random r = new System.Random(3);
            for (int k = 0; k < 16; k++)
            {
                float start = (float)r.NextDouble() * 9.4f, dur = 0.1f + (float)r.NextDouble() * 0.2f;
                float f0 = 2600f + (float)r.NextDouble() * 1800f, sweep = 600f + (float)r.NextDouble() * 1200f, trill = 18f + (float)r.NextDouble() * 20f;
                int i0 = (int)(start * R), len = (int)(dur * R);
                for (int i = 0; i < len && i0 + i < buf.Length; i++)
                {
                    float tt = i / (float)R, env = Mathf.Sin(Mathf.PI * tt / dur);
                    buf[i0 + i] += Mathf.Sin(Tau(f0 * tt + sweep * tt * tt / dur)) * env * (0.6f + 0.4f * Mathf.Sin(Tau(trill * tt))) * 0.5f;
                }
            }
        }, true);

        // Engines: low filtered rumble pulsed at the firing rate plus a soft harmonic hum (no harsh buzz).
        Clips["car"] = Wav("EngineCar", 2f, R, null, buf =>
        {
            float[] rumble = Lowpass(Noises(buf.Length), 0.025f), mid = Lowpass(Noises(buf.Length), 0.1f);
            for (int i = 0; i < buf.Length; i++)
            {
                float t = i / (float)R, hum = 0f;
                for (int h = 1; h <= 4; h++) hum += Mathf.Sin(Tau(48f * h * t)) / Mathf.Pow(h, 1.6f);
                float pulse = 0.65f + 0.35f * Mathf.Max(0f, Mathf.Sin(Tau(24f * t)));
                buf[i] = (rumble[i] * 3.2f + mid[i] * 0.5f) * pulse + hum * 0.12f;
            }
        }, true);

        Clips["bus"] = Wav("EngineBus", 2f, R, null, buf =>
        {
            float[] rumble = Lowpass(Noises(buf.Length), 0.018f), mid = Lowpass(Noises(buf.Length), 0.08f);
            for (int i = 0; i < buf.Length; i++)
            {
                float t = i / (float)R, hum = 0f;
                for (int h = 1; h <= 5; h++) hum += Mathf.Sin(Tau(32f * h * t)) / Mathf.Pow(h, 1.3f);
                float pulse = 0.55f + 0.45f * Mathf.Max(0f, Mathf.Sin(Tau(16f * t)));
                buf[i] = (rumble[i] * 3.6f + mid[i] * 0.8f) * pulse + hum * 0.16f;
            }
        }, true);

        Clips["tyres"] = Wav("TyreRoll", 3f, R, null, buf =>
        {
            float[] band = Band(buf.Length, 0.04f, 0.4f);
            for (int i = 0; i < buf.Length; i++) buf[i] = band[i] * (0.8f + 0.2f * Mathf.Sin(Tau(i / (float)R * 2f)));
        }, true);

        Clips["beep"] = Wav("WalkBeep", 1f, R, null, buf =>
        {
            for (int i = 0; i < buf.Length; i++)
            {
                float t = i / (float)R, p = t % 0.5f;
                buf[i] = p < 0.11f ? Mathf.Sin(Tau(880f * t)) * Mathf.Sin(Mathf.PI * p / 0.11f) * 0.5f : 0f;
            }
        });

        Clips["motor"] = Wav("TrainMotor", 2f, R, null, buf =>
        {
            float[] air = Lowpass(Noises(buf.Length), 0.05f);
            for (int i = 0; i < buf.Length; i++)
            {
                float t = i / (float)R, v = 0f;
                for (int h = 1; h <= 6; h++) v += Mathf.Sin(Tau(140f * h * t)) / h;
                v += 0.5f * Mathf.Sin(Tau(560f * t)) + 0.3f * Mathf.Sin(Tau(700f * t));
                buf[i] = v * (1f + 0.15f * Mathf.Sin(Tau(3f * t))) * 0.3f + air[i];
            }
        }, true);

        Clips["rails"] = Wav("RailClack", 1.2f, R, null, buf =>
        {
            float[] rumble = Lowpass(Noises(buf.Length), 0.02f);
            float[] hits = { 0f, 0.14f, 0.6f, 0.74f };
            for (int i = 0; i < buf.Length; i++)
            {
                float t = i / (float)R, v = rumble[i] * 2.2f;
                foreach (float h in hits)
                {
                    float d = t - h;
                    if (d < 0f) continue;
                    v += (Noise() * Mathf.Exp(-d * 90f) + Mathf.Sin(Tau(85f * d)) * Mathf.Exp(-d * 22f) * 0.7f) * 0.8f;
                }
                buf[i] = v;
            }
        }, true);

        Clips["brake"] = Wav("BrakeSqueal", 3f, R, null, buf =>
        {
            float[] band = Band(buf.Length, 0.2f, 0.6f);
            float phase = 0f;
            for (int i = 0; i < buf.Length; i++)
            {
                float t = i / (float)R, env = Mathf.Pow(Mathf.Sin(Mathf.PI * t / 3f), 1.4f);
                phase += Tau((3800f - 1400f * t / 3f + 90f * Mathf.Sin(Tau(7f * t))) / R);
                buf[i] = (Mathf.Sin(phase) * 0.35f + band[i] * 1.2f) * env;
            }
        });

        Clips["doorchime"] = Wav("DoorChime", 1.3f, R, null, buf =>
        {
            for (int i = 0; i < buf.Length; i++)
            {
                float t = i / (float)R, p = t % 0.4f;
                float e = t < 1.15f && p < 0.22f ? Mathf.Sin(Mathf.PI * p / 0.22f) : 0f;
                buf[i] = (Mathf.Sin(Tau(1175f * t)) + 0.4f * Mathf.Sin(Tau(1760f * t))) * e * 0.4f;
            }
        });

        Clips["chime"] = Wav("StationChime", 2f, R, null, buf =>
        {
            for (int i = 0; i < buf.Length; i++)
            {
                float t = i / (float)R, f = t < 0.8f ? 659f : 523f, d = t < 0.8f ? t : t - 0.8f;
                buf[i] = (Mathf.Sin(Tau(f * t)) + 0.3f * Mathf.Sin(Tau(f * 2f * t)) + 0.1f * Mathf.Sin(Tau(f * 3f * t))) * Mathf.Exp(-d * 3.2f) * 0.5f;
            }
        });

        Clips["station"] = Wav("StationAmbience", 8f, R, null, buf =>
        {
            float[] s = Lowpass(Noises(buf.Length), 0.015f);
            for (int i = 0; i < buf.Length; i++)
            {
                float t = i / (float)R;
                buf[i] = s[i] * 4f + 0.12f * Mathf.Sin(Tau(50f * t)) + 0.07f * Mathf.Sin(Tau(100f * t)) + 0.03f * Mathf.Sin(Tau(7f * t)) * Noise();
            }
            Echo(buf, (int)(0.09f * R), 0.4f);
            Echo(buf, (int)(0.23f * R), 0.25f);
        }, true);
    }

    // ---------------------------------------------------------------- trees

    private static void MakeTrees()
    {
        Material bark = C("Bark", .42f, .27f, .15f), birchBark = C("BirchBark", .92f, .9f, .86f), mark = C("BirchMark", .15f, .15f, .15f);
        Material[] oak = { C("OakLeafA", .2f, .52f, .17f), C("OakLeafB", .3f, .65f, .2f), C("OakLeafC", .42f, .75f, .25f) };
        Material[] birch = { C("BirchLeafA", .5f, .74f, .25f), C("BirchLeafB", .64f, .83f, .33f) };
        Material[] pine = { C("PineA", .09f, .34f, .19f), C("PineB", .13f, .42f, .22f) };

        void Trunk(Transform p, Mesh mesh, Material m, float height, float girth)
        {
            Part("Trunk", p, mesh, Vector3.zero, Vector3.one, Vector3.zero, m);
            GameObject box = new GameObject("Trunk collider");
            box.transform.SetParent(p, false);
            BoxCollider bc = box.AddComponent<BoxCollider>();
            bc.center = new Vector3(0, height / 2f, 0); bc.size = new Vector3(girth, height, girth);
        }

        void Canopy(Transform p, Vector4[] balls, Material[] mats, float squash)
        {
            for (int i = 0; i < balls.Length; i++)
                Part("Leaves", p, BlobMesh(i % 4), new Vector3(balls[i].x, balls[i].y, balls[i].z),
                    new Vector3(balls[i].w, balls[i].w * squash, balls[i].w), new Vector3(0, i * 67f, 0), mats[i % mats.Length]);
        }

        // Lets FoliageFader make the leaves see-through when they hide the player.
        GameObject Fadeable(GameObject tree)
        {
            List<Renderer> leaves = new List<Renderer>();
            foreach (Transform c in tree.transform)
                if (c.name == "Leaves" || c.name == "Tier") leaves.Add(c.GetComponent<Renderer>());
            FoliageFadeGroup g = tree.AddComponent<FoliageFadeGroup>();
            Set(g, "leaves", p =>
            {
                p.arraySize = leaves.Count;
                for (int i = 0; i < leaves.Count; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = leaves[i];
            });
            return tree;
        }

        GameObject oakT = new GameObject("Tree_Oak");
        Trunk(oakT.transform, FrustumMesh(.34f, .2f, 2.7f), bark, 2.7f, .5f);
        for (int i = 0; i < 3; i++)
            Part("Branch", oakT.transform, FrustumMesh(.14f, .06f, 1.6f, 6), new Vector3(0, 2.0f, 0), Vector3.one, new Vector3(0, i * 120f + 20f, 38f), bark);
        Canopy(oakT.transform, new[]
        {
            new Vector4(0f, 4.3f, 0f, 1.7f), new Vector4(1.1f, 3.8f, .4f, 1.2f), new Vector4(-1f, 3.9f, -.5f, 1.3f),
            new Vector4(.2f, 3.7f, 1.1f, 1.15f), new Vector4(-.4f, 3.6f, -1.1f, 1.1f), new Vector4(.1f, 5.1f, .1f, 1f), new Vector4(.9f, 4.7f, -.7f, .9f)
        }, oak, .85f);
        Props["TreeRound"] = SavePrefab(Fadeable(oakT), PrefabRoot + "Props/Tree_Oak.prefab");

        GameObject birchT = new GameObject("Tree_Birch");
        Trunk(birchT.transform, FrustumMesh(.17f, .09f, 4.4f, 8), birchBark, 4.4f, .35f);
        for (int i = 0; i < 6; i++)
            Cube("Bark mark", birchT.transform, new Vector3(0, .6f + i * .65f, 0), new Vector3(.3f - i * .02f, .05f, .12f), mark, false, new Vector3(0, i * 53f, 0));
        for (int i = 0; i < 3; i++)
            Part("Branch", birchT.transform, FrustumMesh(.07f, .03f, 1.2f, 5), new Vector3(0, 3.2f + i * .4f, 0), Vector3.one, new Vector3(0, i * 130f, 32f), birchBark);
        Canopy(birchT.transform, new[]
        {
            new Vector4(0f, 4.9f, 0f, 1.05f), new Vector4(.6f, 5.5f, .2f, .85f), new Vector4(-.5f, 5.3f, -.3f, .9f),
            new Vector4(.1f, 6.2f, 0f, .7f), new Vector4(.45f, 4.4f, .5f, .75f)
        }, birch, 1.1f);
        Props["TreeBirch"] = SavePrefab(Fadeable(birchT), PrefabRoot + "Props/Tree_Birch.prefab");

        GameObject pineT = new GameObject("Tree_Pine");
        Trunk(pineT.transform, FrustumMesh(.26f, .1f, 3.4f, 7), bark, 3.4f, .4f);
        float[] ty = { 1.2f, 2.1f, 3.0f, 3.9f, 4.8f }, tr = { 1.95f, 1.65f, 1.35f, 1.05f, .7f }, th = { 1.9f, 1.8f, 1.7f, 1.6f, 1.4f };
        for (int i = 0; i < ty.Length; i++)
            Part("Tier", pineT.transform, FrustumMesh(tr[i], 0f, th[i], 8), new Vector3(0, ty[i], 0), Vector3.one, new Vector3(0, i * 20f, 0), pine[i % 2]);
        Props["TreePine"] = SavePrefab(Fadeable(pineT), PrefabRoot + "Props/Tree_Pine.prefab");

        GameObject bush = new GameObject("Bush");
        Canopy(bush.transform, new[] { new Vector4(0f, .55f, 0f, .75f), new Vector4(.65f, .42f, .2f, .55f), new Vector4(-.55f, .4f, -.15f, .5f), new Vector4(.1f, .4f, -.6f, .5f) }, oak, .85f);
        GameObject bushBody = new GameObject("Bush collider");
        bushBody.transform.SetParent(bush.transform, false);
        BoxCollider bb = bushBody.AddComponent<BoxCollider>(); bb.center = new Vector3(0, .5f, 0); bb.size = new Vector3(1.4f, 1f, 1.2f);
        Props["Bush"] = SavePrefab(Fadeable(bush), PrefabRoot + "Props/Bush.prefab");
    }

    // ---------------------------------------------------------------- traffic light

    private static void MakeTrafficLight()
    {
        Material pole = C("SignalPole", .22f, .24f, .26f, .4f), housing = C("SignalHousing", .07f, .07f, .08f);
        Material lens = Unlit("SignalLamp", new Color(.1f, .1f, .1f)), button = C("PushButton", .95f, .8f, .1f);
        GameObject tl = new GameObject("TrafficLight");
        Transform t = tl.transform;
        Cube("Base", t, new Vector3(0, .08f, 0), new Vector3(.46f, .16f, .46f), pole);
        Part("Pole", t, FrustumMesh(.13f, .085f, 4.3f, 10), new Vector3(0, .16f, 0), Vector3.one, Vector3.zero, pole, true);
        Cube("Housing", t, new Vector3(0, 3.7f, .22f), new Vector3(.48f, 1.75f, .34f), housing, false);
        Cube("Backplate", t, new Vector3(0, 3.7f, .4f), new Vector3(.82f, 2.0f, .04f), housing, false);
        Cube("Backplate edge", t, new Vector3(0, 3.7f, .425f), new Vector3(.86f, 2.04f, .01f), C("SignalEdge", .95f, .85f, .2f), false);
        Renderer[] lamps = new Renderer[3];
        for (int i = 0; i < 3; i++)
        {
            float y = 4.25f - i * .55f;
            lamps[i] = Cyl("Lens" + i, t, new Vector3(0, y, .45f), .17f, .06f, lens, false, new Vector3(90, 0, 0)).GetComponent<Renderer>();
            Cube("Visor", t, new Vector3(0, y + .2f, .56f), new Vector3(.4f, .03f, .24f), housing, false, new Vector3(18, 0, 0));
        }

        Cube("Pedestrian arm", t, new Vector3(.25f, 2.6f, 0), new Vector3(.42f, .06f, .06f), pole, false);
        Cube("Pedestrian housing", t, new Vector3(.58f, 2.6f, 0), new Vector3(.3f, .8f, .5f), housing, false);
        Cube("Pedestrian backplate", t, new Vector3(.74f, 2.6f, 0), new Vector3(.03f, .9f, .62f), housing, false);
        Renderer pedStop = Cyl("Stop lens", t, new Vector3(.76f, 2.82f, 0), .13f, .05f, lens, false, new Vector3(0, 0, 90)).GetComponent<Renderer>();
        Renderer pedWalk = Cyl("Walk lens", t, new Vector3(.76f, 2.4f, 0), .13f, .05f, lens, false, new Vector3(0, 0, 90)).GetComponent<Renderer>();
        Cube("Push button", t, new Vector3(.12f, 1.2f, 0), new Vector3(.1f, .16f, .1f), button, false);
        TrafficLightHead head = tl.AddComponent<TrafficLightHead>();
        Set(head, "red", p => p.objectReferenceValue = lamps[0]);
        Set(head, "yellow", p => p.objectReferenceValue = lamps[1]);
        Set(head, "green", p => p.objectReferenceValue = lamps[2]);
        Set(head, "pedStop", p => p.objectReferenceValue = pedStop);
        Set(head, "pedWalk", p => p.objectReferenceValue = pedWalk);
        Props["TrafficLight"] = SavePrefab(tl, PrefabRoot + "Props/TrafficLight.prefab");
    }

    // ---------------------------------------------------------------- vehicles

    private static Transform Wheel(Transform parent, string name, Vector3 pos, float r, float w, Material tyre, Material rim)
    {
        Transform pivot = Group(name, parent);
        pivot.localPosition = pos;
        Vector3 axis = new Vector3(90, 0, 0);
        Cyl("Tyre", pivot, Vector3.zero, r, w, tyre, false, axis);
        Cyl("Rim", pivot, Vector3.zero, r * .62f, w + .02f, rim, false, axis);
        Cyl("Hub", pivot, Vector3.zero, r * .2f, w + .05f, tyre, false, axis);
        for (int k = 0; k < 5; k++)
        {
            Vector3 dir = Quaternion.Euler(0, 0, k * 72f) * Vector3.right;
            foreach (float side in new[] { -1f, 1f })
                Cube("Spoke", pivot, dir * r * .32f + new Vector3(0, 0, side * (w / 2f + .015f)), new Vector3(r * .5f, r * .09f, .02f), tyre, false, new Vector3(0, 0, k * 72f));
        }
        return pivot;
    }

    private static void FinishVehicle(GameObject v, float length, float width, float height, bool bus, List<Transform> wheels, float wheelRadius)
    {
        BoxCollider bc = v.AddComponent<BoxCollider>();
        bc.center = new Vector3(0, height / 2f, 0);
        bc.size = new Vector3(length, height, width);
        Rigidbody rb = v.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.useGravity = false;
        AudioSource engine = Src(v, "Engine", bus ? Clips["bus"] : Clips["car"], true, true, 45f, 0f);
        AudioSource tyres = Src(v, "Tyres", Clips["tyres"], true, true, 30f, 0f);
        CityVehicle cv = v.AddComponent<CityVehicle>();
        Set(cv, "length", p => p.floatValue = length);
        Set(cv, "isBus", p => p.boolValue = bus);
        Set(cv, "engine", p => p.objectReferenceValue = engine);
        Set(cv, "tyres", p => p.objectReferenceValue = tyres);
        Set(cv, "wheelRadius", p => p.floatValue = wheelRadius);
        Set(cv, "wheels", p =>
        {
            p.arraySize = wheels.Count;
            for (int i = 0; i < wheels.Count; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = wheels[i];
        });
    }

    private static void MakeVehicles()
    {
        Material tyre = C("Tyre", .07f, .07f, .08f, .05f), rim = C("RimSilver", .72f, .74f, .78f, .7f), arch = C("WheelArch", .05f, .05f, .06f, .05f);
        Material glass = C("VehicleGlass", .12f, .17f, .21f, .85f), plastic = C("VehiclePlastic", .08f, .08f, .09f, .2f);
        Material white = Unlit("Headlight", new Color(1f, .97f, .8f)), red = Unlit("TailLight", new Color(.85f, .08f, .08f));
        Material plate = C("Plate", .93f, .93f, .9f), paint = C("CarPaint", .89f, .29f, .29f, .55f);

        void Lights(Transform p, float frontX, float rearX, float y, float z, float h = .14f)
        {
            foreach (float s in new[] { -1f, 1f })
            {
                Cube("Headlight", p, new Vector3(frontX, y, s * z), new Vector3(.06f, h, .32f), white, false);
                Cube("Tail light", p, new Vector3(rearX, y, s * z), new Vector3(.06f, h, .3f), red, false);
            }
        }

        // Wheels sit just outside the body sides, under a dark arch cut into the bodywork.
        List<Transform> Wheels(Transform p, float[] xs, float bodyHalf, float r, float w)
        {
            List<Transform> list = new List<Transform>();
            foreach (float x in xs)
            {
                Cyl("Wheel arch", p, new Vector3(x, r, 0), r + .08f, bodyHalf * 2f + .03f, arch, false, new Vector3(90, 0, 0));
                foreach (float s in new[] { -1f, 1f })
                    list.Add(Wheel(p, "Wheel", new Vector3(x, r, s * (bodyHalf + w / 2f - .07f)), r, w, tyre, rim));
            }
            return list;
        }

        // Car (body 1.7 wide)
        GameObject car = new GameObject("Car");
        Transform pt = Group("Paint", car.transform);
        Part("Body", pt, PrismMesh(new[] { new Vector2(-2.2f, .42f), new Vector2(2.2f, .42f), new Vector2(2.2f, .85f), new Vector2(1.5f, .98f), new Vector2(-1.6f, .98f), new Vector2(-2.2f, .9f) }, 1.7f), Vector3.zero, Vector3.one, Vector3.zero, paint);
        Part("Cabin glass", car.transform, PrismMesh(new[] { new Vector2(-1.15f, .98f), new Vector2(.95f, .98f), new Vector2(.3f, 1.55f), new Vector2(-.75f, 1.55f) }, 1.52f), Vector3.zero, Vector3.one, Vector3.zero, glass);
        Cube("Roof", pt, new Vector3(-.22f, 1.585f, 0), new Vector3(1.12f, .07f, 1.56f), paint, false);
        foreach (float s in new[] { -1f, 1f })
        {
            Cube("A pillar", pt, new Vector3(.625f, 1.265f, s * .77f), new Vector3(.87f, .07f, .06f), paint, false, new Vector3(0, 0, 138.8f));
            Cube("C pillar", pt, new Vector3(-.95f, 1.265f, s * .77f), new Vector3(.7f, .07f, .06f), paint, false, new Vector3(0, 0, 55f));
            Cube("B pillar", pt, new Vector3(-.2f, 1.27f, s * .77f), new Vector3(.08f, .57f, .06f), paint, false);
            Cube("Mirror", pt, new Vector3(.8f, 1.05f, s * .93f), new Vector3(.12f, .1f, .14f), paint, false);
            Cube("Door line", car.transform, new Vector3(-.2f, .7f, s * .855f), new Vector3(.02f, .42f, .01f), plastic, false);
            Cube("Door handle", car.transform, new Vector3(.3f, .82f, s * .86f), new Vector3(.18f, .04f, .02f), plastic, false);
            Cube("Skirt", car.transform, new Vector3(0, .47f, s * .85f), new Vector3(1.5f, .1f, .03f), plastic, false);
        }
        Cube("Front bumper", car.transform, new Vector3(2.2f, .52f, 0), new Vector3(.14f, .22f, 1.72f), plastic, false);
        Cube("Rear bumper", car.transform, new Vector3(-2.2f, .52f, 0), new Vector3(.14f, .22f, 1.72f), plastic, false);
        Cube("Grille", car.transform, new Vector3(2.21f, .72f, 0), new Vector3(.04f, .16f, .7f), plastic, false);
        Cube("Front plate", car.transform, new Vector3(2.24f, .52f, 0), new Vector3(.03f, .12f, .44f), plate, false);
        Cube("Rear plate", car.transform, new Vector3(-2.24f, .57f, 0), new Vector3(.03f, .12f, .44f), plate, false);
        Lights(car.transform, 2.2f, -2.2f, .78f, .58f);
        FinishVehicle(car, 4.4f, 1.9f, 1.6f, false, Wheels(car.transform, new[] { -1.35f, 1.35f }, .85f, .36f, .22f), .36f);
        Props["Car"] = SavePrefab(car, PrefabRoot + "Props/Car.prefab");

        // Van (body 1.8 wide)
        GameObject van = new GameObject("Van");
        Transform vp = Group("Paint", van.transform);
        Cube("Cargo box", vp, new Vector3(-1.1f, 1.45f, 0), new Vector3(2.9f, 1.75f, 1.8f), paint, false);
        Part("Cab", vp, PrismMesh(new[] { new Vector2(.3f, .5f), new Vector2(2.5f, .5f), new Vector2(2.5f, 1.0f), new Vector2(2.05f, 1.15f), new Vector2(1.35f, 1.95f), new Vector2(.3f, 1.95f) }, 1.8f), Vector3.zero, Vector3.one, Vector3.zero, paint);
        Cube("Lower body", vp, new Vector3(-1.1f, .64f, 0), new Vector3(2.9f, .3f, 1.8f), paint, false);
        Cube("Windscreen", van.transform, new Vector3(1.72f, 1.56f, 0), new Vector3(1.07f, .04f, 1.62f), glass, false, new Vector3(0, 0, 131.2f));
        foreach (float s in new[] { -1f, 1f })
        {
            Cube("Side window", van.transform, new Vector3(1.55f, 1.55f, s * .91f), new Vector3(.95f, .6f, .04f), glass, false);
            Cube("Mirror", van.transform, new Vector3(1.9f, 1.25f, s * 1.02f), new Vector3(.1f, .22f, .1f), plastic, false);
            Cube("Cargo door line", van.transform, new Vector3(-.4f, 1.3f, s * .905f), new Vector3(.02f, 1.4f, .01f), plastic, false);
            Cube("Door handle", van.transform, new Vector3(.9f, 1.05f, s * .91f), new Vector3(.18f, .04f, .02f), plastic, false);
        }
        Cube("Front bumper", van.transform, new Vector3(2.5f, .57f, 0), new Vector3(.16f, .24f, 1.82f), plastic, false);
        Cube("Rear bumper", van.transform, new Vector3(-2.55f, .57f, 0), new Vector3(.16f, .24f, 1.82f), plastic, false);
        Cube("Grille", van.transform, new Vector3(2.51f, .8f, 0), new Vector3(.04f, .18f, .8f), plastic, false);
        Cube("Front plate", van.transform, new Vector3(2.57f, .57f, 0), new Vector3(.03f, .12f, .44f), plate, false);
        Cube("Rear plate", van.transform, new Vector3(-2.6f, .62f, 0), new Vector3(.03f, .12f, .44f), plate, false);
        Lights(van.transform, 2.5f, -2.5f, .87f, .66f, .18f);
        FinishVehicle(van, 5.1f, 2f, 2.3f, false, Wheels(van.transform, new[] { -1.65f, 1.65f }, .9f, .4f, .24f), .4f);
        Props["Van"] = SavePrefab(van, PrefabRoot + "Props/Van.prefab");

        // Bus (body 2.4 wide, kerb side and doors on +Z)
        GameObject bus = new GameObject("Bus");
        Transform bp = Group("Paint", bus.transform);
        Material accent = C("BusAccent", .15f, .5f, .3f);
        Cube("Lower body", bp, new Vector3(0, 1.1f, 0), new Vector3(9f, .95f, 2.4f), paint, false);
        Cube("Roof", bp, new Vector3(0, 2.72f, 0), new Vector3(9f, .2f, 2.4f), paint, false);
        Cube("Windows", bus.transform, new Vector3(0, 2.15f, 0), new Vector3(8.9f, .95f, 2.36f), glass, false);
        for (int i = -3; i <= 3; i++) Cube("Pillar", bp, new Vector3(i * 1.25f, 2.15f, 0), new Vector3(.12f, .95f, 2.42f), paint, false);
        Cube("Accent stripe", bus.transform, new Vector3(0, .88f, 0), new Vector3(9.02f, .12f, 2.42f), accent, false);
        Cube("Roof AC", bus.transform, new Vector3(-1f, 3f, 0), new Vector3(2.6f, .3f, 1.6f), C("BusRoofUnit", .7f, .72f, .75f), false);
        Cube("Windscreen", bus.transform, new Vector3(4.51f, 2.05f, 0), new Vector3(.05f, 1.35f, 2.2f), glass, false);
        Cube("Destination sign", bus.transform, new Vector3(4.53f, 2.85f, 0), new Vector3(.05f, .32f, 1.7f), C("BusSign", .05f, .05f, .05f), false);
        Label(bus.transform, "42 ECO CENTRE", new Vector3(4.57f, 2.85f, 0), -90f, 1.5f, new Color(1f, .7f, .1f));
        Cube("Front bumper", bus.transform, new Vector3(4.5f, .62f, 0), new Vector3(.18f, .3f, 2.42f), plastic, false);
        Cube("Rear bumper", bus.transform, new Vector3(-4.5f, .62f, 0), new Vector3(.18f, .3f, 2.42f), plastic, false);
        Cube("Front plate", bus.transform, new Vector3(4.6f, .66f, 0), new Vector3(.03f, .14f, .5f), plate, false);
        Cube("Rear plate", bus.transform, new Vector3(-4.6f, .66f, 0), new Vector3(.03f, .14f, .5f), plate, false);
        Lights(bus.transform, 4.5f, -4.5f, .9f, .92f, .2f);
        foreach (float x in new[] { 3.1f, 1.7f })
            Cube("Door", bus.transform, new Vector3(x, 1.55f, 1.21f), new Vector3(.62f, 1.9f, .05f), C("BusDoor", .12f, .2f, .26f, .8f), false);
        foreach (float s in new[] { -1f, 1f }) Cube("Mirror", bus.transform, new Vector3(4.3f, 1.8f, s * 1.38f), new Vector3(.1f, .45f, .08f), plastic, false);
        FinishVehicle(bus, 9f, 2.6f, 3.15f, true, Wheels(bus.transform, new[] { -3f, 3f }, 1.2f, .5f, .3f), .5f);
        Props["Bus"] = SavePrefab(bus, PrefabRoot + "Props/Bus.prefab");
    }

    // ---------------------------------------------------------------- people

    private static readonly string[] OutfitNames = { "Office", "Student", "Tourist", "Jogger", "Winter", "Casual" };

    private static Transform FindBone(Transform root, string suffix)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            if (t.name.EndsWith(suffix)) return t;
        return null;
    }

    private static void Accessory(Transform bone, Mesh mesh, Vector3 worldPos, Vector3 size, Vector3 euler, Material m)
    {
        if (bone == null) return;
        GameObject a = Prim("Accessory", null, mesh, worldPos, size, m, false, euler);
        a.transform.SetParent(bone, true);
    }

    private static void MakePeople()
    {
        const string modelPath = "Assets/Models/Characters/Player/Ch09_nonPBR.fbx";
        const string texPath = "Assets/Models/Characters/Player/Textures/Ch09_1001_Diffuse.png";
        const string matPath = "Assets/Models/Characters/Player/Materials/Ch09_body.mat";
        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
        RuntimeAnimatorController controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Animations/Player/TimmyAnimator.controller");
        Material source = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (model == null || controller == null || source == null) throw new Exception("Player model, animator or material not found.");

        Texture2D big = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        big.LoadImage(File.ReadAllBytes(texPath));
        const int size = 1024;
        int f = big.width / size;
        Color32[] src = big.GetPixels32();
        Color[] small = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float r = 0, g = 0, b = 0;
                for (int dy = 0; dy < f; dy++)
                    for (int dx = 0; dx < f; dx++)
                    {
                        Color32 c = src[(y * f + dy) * big.width + x * f + dx];
                        r += c.r; g += c.g; b += c.b;
                    }
                float k = 255f * f * f;
                small[y * size + x] = new Color(r / k, g / k, b / k, 1f);
            }
        Object.DestroyImmediate(big);

        (float hue, float sat, float val)[] outfit = { (0f, .15f, .5f), (.45f, 1f, 1f), (.13f, 1.05f, 1.1f), (.68f, 1.2f, 1.15f), (.82f, .9f, .9f), (.3f, .8f, 1.05f) };
        Material[] skin = new Material[outfit.Length];
        for (int i = 0; i < outfit.Length; i++)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] px = new Color[small.Length];
            for (int p = 0; p < px.Length; p++)
            {
                Color.RGBToHSV(small[p], out float h, out float s, out float v);
                bool isSkin = (h < .075f || h > .95f) && s > .1f && s < .6f && v > .55f;
                if (!isSkin)
                {
                    h = Mathf.Repeat(h + outfit[i].hue, 1f);
                    s = Mathf.Clamp01(s * outfit[i].sat);
                    v = Mathf.Clamp01(v * outfit[i].val);
                }
                px[p] = Color.HSVToRGB(h, s, v);
            }
            tex.SetPixels(px);
            string path = ModelRoot + "Textures/Person_" + OutfitNames[i] + ".png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            string mp = ModelRoot + "Materials/Person_" + OutfitNames[i] + ".mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(mp);
            if (m == null) { m = new Material(source); AssetDatabase.CreateAsset(m, mp); }
            m.CopyPropertiesFromMaterial(source);
            Texture2D t = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            foreach (string prop in new[] { "_BaseMap", "_MainTex" }) if (m.HasProperty(prop)) m.SetTexture(prop, t);
            EditorUtility.SetDirty(m);
            skin[i] = m;
        }

        Material cloth = C("AccessoryDark", .12f, .12f, .14f), red = C("AccessoryRed", .8f, .15f, .15f), tan = C("AccessoryTan", .8f, .65f, .4f);
        Material bright = C("AccessoryBright", 1f, .85f, .1f), grey = C("AccessoryGrey", .45f, .47f, .5f), navy = C("AccessoryNavy", .12f, .2f, .45f);

        for (int i = 0; i < outfit.Length; i++)
        {
            GameObject root = new GameObject("Person_" + OutfitNames[i]);
            GameObject body = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
            body.transform.localPosition = Vector3.zero; body.transform.localRotation = Quaternion.identity;
            foreach (SkinnedMeshRenderer smr in body.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                Material[] ms = new Material[smr.sharedMaterials.Length];
                for (int k = 0; k < ms.Length; k++) ms[k] = skin[i];
                smr.sharedMaterials = ms;
            }

            Animator anim = body.GetComponentInChildren<Animator>();
            if (anim == null) anim = body.AddComponent<Animator>();
            anim.runtimeAnimatorController = controller;
            anim.applyRootMotion = false;
            float height = 0.96f + 0.025f * i;
            root.transform.localScale = Vector3.one * height;

            Transform head = FindBone(body.transform, ":Head"), chest = FindBone(body.transform, ":Spine2"), neck = FindBone(body.transform, ":Neck");
            Vector3 hp = head != null ? head.position : new Vector3(0, 1.55f, 0), cp = chest != null ? chest.position : new Vector3(0, 1.2f, 0);
            Vector3 np = neck != null ? neck.position : new Vector3(0, 1.45f, 0);
            switch (i)
            {
                case 0:
                    Accessory(chest, cube, cp + new Vector3(0, -.05f, .14f), new Vector3(.07f, .38f, .03f), Vector3.zero, red);
                    Accessory(chest, cube, cp + new Vector3(.2f, -.35f, .05f), new Vector3(.12f, .05f, .26f), Vector3.zero, cloth);
                    break;
                case 1:
                    Accessory(chest, cube, cp + new Vector3(0, -.02f, -.19f), new Vector3(.34f, .44f, .2f), Vector3.zero, navy);
                    Accessory(head, cylinder, hp + new Vector3(0, .17f, 0), new Vector3(.3f, .035f, .3f), Vector3.zero, red);
                    Accessory(head, cube, hp + new Vector3(0, .13f, .17f), new Vector3(.2f, .02f, .16f), new Vector3(15, 0, 0), red);
                    break;
                case 2:
                    Accessory(head, cylinder, hp + new Vector3(0, .17f, 0), new Vector3(.6f, .018f, .6f), Vector3.zero, tan);
                    Accessory(head, cylinder, hp + new Vector3(0, .24f, 0), new Vector3(.3f, .08f, .3f), Vector3.zero, tan);
                    Accessory(chest, cube, cp + new Vector3(.12f, -.18f, .12f), new Vector3(.22f, .16f, .08f), new Vector3(0, 0, -20), cloth);
                    break;
                case 3:
                    Accessory(head, cylinder, hp + new Vector3(0, .1f, 0), new Vector3(.3f, .03f, .3f), Vector3.zero, bright);
                    break;
                case 4:
                    Accessory(head, sphere, hp + new Vector3(0, .12f, 0), new Vector3(.31f, .24f, .31f), Vector3.zero, red);
                    Accessory(neck, cylinder, np + new Vector3(0, -.02f, 0), new Vector3(.27f, .06f, .27f), Vector3.zero, red);
                    break;
                default:
                    Accessory(head, cube, hp + new Vector3(0, .02f, .15f), new Vector3(.19f, .035f, .04f), Vector3.zero, cloth);
                    Accessory(chest, cube, cp + new Vector3(0, -.3f, .14f), new Vector3(.3f, .24f, .1f), Vector3.zero, grey);
                    break;
            }

            CapsuleCollider cap = root.AddComponent<CapsuleCollider>();
            cap.center = new Vector3(0, .85f, 0); cap.radius = .27f; cap.height = 1.7f;
            Rigidbody rb = root.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.useGravity = false;
            GameObject baseAsset = SavePrefab(root, PrefabRoot + "Props/Person_" + OutfitNames[i] + ".prefab");

            GameObject walker = (GameObject)PrefabUtility.InstantiatePrefab(baseAsset);
            CityPedestrian cp2 = walker.AddComponent<CityPedestrian>();
            Animator wa = walker.GetComponentInChildren<Animator>();
            Set(cp2, "animator", p => p.objectReferenceValue = wa);
            Props["Pedestrian" + i] = SavePrefab(walker, PrefabRoot + "Props/Pedestrian_" + OutfitNames[i] + ".prefab");

            GameObject rider = (GameObject)PrefabUtility.InstantiatePrefab(baseAsset);
            StationPassenger sp = rider.AddComponent<StationPassenger>();
            Animator ra = rider.GetComponentInChildren<Animator>();
            Set(sp, "animator", p => p.objectReferenceValue = ra);
            Props["Passenger" + i] = SavePrefab(rider, PrefabRoot + "Props/Passenger_" + OutfitNames[i] + ".prefab");
        }
    }

    // ---------------------------------------------------------------- train and station crowd

    private static void Bogie(Transform parent, float x, Material frame, Material steel)
    {
        Cube("Bogie frame", parent, new Vector3(x, .52f, 0), new Vector3(1.9f, .18f, 1.5f), frame, false);
        foreach (float ox in new[] { -.65f, .65f }) foreach (float z in new[] { -.72f, .72f })
            Wheel(parent, "Train wheel", new Vector3(x + ox, .45f, z), .42f, .14f, steel, steel);
    }

    private static void Carriage(Transform train, float cx, List<(Transform l, Transform r, Transform bay)> doors, List<Transform> spots)
    {
        Material silver = C("TrainSilver", .86f, .88f, .91f, .45f), stripe = C("TrainStripe", .1f, .5f, .3f), roofM = C("TrainRoof", .3f, .32f, .35f);
        Material under = C("TrainUnder", .1f, .1f, .12f), steel = C("WheelSteel", .55f, .57f, .6f, .6f), seat = C("TrainSeat", .14f, .33f, .68f);
        Material floor = C("TrainFloor", .45f, .47f, .5f), glass = Glass("TrainGlass", new Color(.55f, .78f, .9f, .4f)), doorM = C("TrainDoor", .3f, .34f, .4f, .4f);
        Material strip = Unlit("TrainLight", new Color(1f, .97f, .85f));
        const float len = 8.4f;
        Transform c = Group("Carriage", train);
        c.localPosition = new Vector3(cx, 0, 0);
        Cube("Floor", c, new Vector3(0, .575f, 0), new Vector3(len, .15f, 2.7f), floor);
        Cube("Underframe", c, new Vector3(0, .33f, 0), new Vector3(len - 1.6f, .3f, 1.9f), under, false);
        Cube("Roof", c, new Vector3(0, 2.88f, 0), new Vector3(len, .14f, 2.78f), roofM);
        foreach (float x in new[] { -2.2f, 2.2f }) Cube("Roof AC", c, new Vector3(x, 3.05f, 0), new Vector3(1.8f, .22f, 1.4f), silver, false);
        Cube("Light strip", c, new Vector3(0, 2.77f, 0), new Vector3(len - 1f, .03f, .3f), strip, false);
        foreach (float s in new[] { -1f, 1f })
        {
            Cube("End wall", c, new Vector3(s * (len / 2f - .05f), 1.75f, 0), new Vector3(.1f, 2.15f, 2.7f), silver);
            Cube("End window", c, new Vector3(s * (len / 2f - .05f), 1.9f, 0), new Vector3(.12f, .7f, .9f), glass, false);
        }

        float[] bayX = { -2.6f, 2.6f };
        (float a, float b)[] spans = { (-4.2f, -3.25f), (-1.95f, 1.95f), (3.25f, 4.2f) };
        foreach (float sz in new[] { -1f, 1f })
        {
            float z = sz * 1.35f;
            Cube("Upper panel", c, new Vector3(0, 2.555f, z), new Vector3(len - .2f, .51f, .08f), silver, false);
            Cube("Stripe", c, new Vector3(0, 1.0f, sz * 1.395f), new Vector3(len - .1f, .12f, .02f), stripe, false);
            foreach ((float a, float b) in spans)
            {
                float mid = (a + b) / 2f, w = b - a;
                Cube("Lower panel", c, new Vector3(mid, 1.025f, z), new Vector3(w, .75f, .08f), silver, false);
                Cube("Window", c, new Vector3(mid, 1.85f, z), new Vector3(w, .9f, .04f), glass, false);
            }

            foreach (float bx in bayX)
            {
                Transform leftLeaf = null, rightLeaf = null;
                foreach (float side in new[] { -1f, 1f })
                {
                    GameObject leaf = Cube("Door leaf", c, new Vector3(bx + side * .325f, 1.49f, sz * 1.27f), new Vector3(.64f, 1.62f, .05f), doorM, true);
                    Cube("Door window", leaf.transform, new Vector3(0, .25f, 0), new Vector3(.6f, .35f, 1.5f), glass, false);
                    if (side < 0) leftLeaf = leaf.transform; else rightLeaf = leaf.transform;
                }

                if (sz < 0f)
                {
                    Transform bay = Group("Door bay", c);
                    bay.localPosition = new Vector3(bx, .65f, -1.39f);
                    doors.Add((leftLeaf, rightLeaf, bay));
                }
            }

            Cube("Bench", c, new Vector3(0, .88f, sz * 1.05f), new Vector3(3.6f, .12f, .5f), seat, false);
            Cube("Bench base", c, new Vector3(0, .72f, sz * 1.1f), new Vector3(3.6f, .24f, .4f), under, false);
            Cube("Seat back", c, new Vector3(0, 1.25f, sz * 1.28f), new Vector3(3.6f, .55f, .07f), seat, false);
        }

        foreach (float x in new[] { -1.6f, -.5f, .5f, 1.6f })
            foreach (float z in new[] { -.45f, .45f })
            {
                Transform spot = Group("Rider spot", c);
                spot.localPosition = new Vector3(x, .65f, z);
                spot.localRotation = Quaternion.LookRotation(new Vector3(0, 0, -Mathf.Sign(z)));
                spots.Add(spot);
            }
        foreach (float x in new[] { -1f, 1f }) Cyl("Pole", c, new Vector3(x, 1.7f, 0), .03f, 2.1f, steel, false);
        foreach (float bx in bayX) foreach (float z in new[] { -.55f, .55f }) Cyl("Door pole", c, new Vector3(bx, 1.7f, z), .03f, 2.1f, steel, false);
        foreach (float x in new[] { -2.9f, 2.9f }) Bogie(c, x, under, steel);
        GameObject lightObj = new GameObject("Interior light");
        lightObj.transform.SetParent(c, false);
        lightObj.transform.localPosition = new Vector3(0, 2.4f, 0);
        Light l = lightObj.AddComponent<Light>();
        l.type = LightType.Point; l.color = new Color(1f, .96f, .85f); l.intensity = 2.5f; l.range = 7f; l.shadows = LightShadows.None;
    }

    private static void Engine(Transform train, float cx)
    {
        Material yellow = C("EngineYellow", .97f, .72f, .12f, .5f), black = C("EngineBlack", .08f, .08f, .09f), under = C("TrainUnder", .1f, .1f, .12f);
        Material steel = C("WheelSteel", .55f, .57f, .6f, .6f), glass = C("VehicleGlass", .12f, .17f, .21f, .85f), roofM = C("TrainRoof", .3f, .32f, .35f);
        Material head = Unlit("Headlight", new Color(1f, .97f, .8f)), cabDoor = C("EngineDoor", .85f, .6f, .1f, .4f);
        Transform e = Group("Engine", train);
        e.localPosition = new Vector3(cx, 0, 0);
        Part("Body", e, PrismMesh(new[] { new Vector2(-3.25f, .55f), new Vector2(3.25f, .55f), new Vector2(3.25f, 2.95f), new Vector2(-2f, 2.95f), new Vector2(-3.25f, 1.55f) }, 2.7f),
            Vector3.zero, Vector3.one, Vector3.zero, yellow, true);
        Cube("Underframe", e, new Vector3(0, .4f, 0), new Vector3(4.6f, .3f, 1.9f), under, false);
        Cube("Windscreen", e, new Vector3(-2.64f, 2.27f, 0), new Vector3(1.82f, .04f, 2.3f), glass, false, new Vector3(0, 0, 48.2f));
        Cube("Roof AC", e, new Vector3(1.5f, 3.1f, 0), new Vector3(1.8f, .3f, 1.3f), roofM, false);
        Cube("Roof vent", e, new Vector3(-.4f, 3.05f, 0), new Vector3(.8f, .2f, .8f), roofM, false);
        foreach (float s in new[] { -1f, 1f })
        {
            Cube("Stripe", e, new Vector3(0, 1.0f, s * 1.36f), new Vector3(6.4f, .16f, .03f), black, false);
            Cube("Cab window", e, new Vector3(-1.45f, 2.35f, s * 1.36f), new Vector3(1.3f, .75f, .04f), glass, false);
            Cube("Cab door", e, new Vector3(-1.45f, 1.6f, s * 1.36f), new Vector3(1.2f, 1.7f, .03f), cabDoor, false);
            Cube("Headlight", e, new Vector3(-3.27f, 1.0f, s * .85f), new Vector3(.06f, .26f, .36f), head, false);
            Label(e, "METRO", new Vector3(1.4f, 1.9f, s * 1.38f), s < 0 ? 0f : 180f, 3.5f, Color.black);
        }
        Cube("Front plate", e, new Vector3(-3.27f, .95f, 0), new Vector3(.04f, .55f, 1.0f), black, false);
        Cube("Front bumper", e, new Vector3(-3.3f, .68f, 0), new Vector3(.2f, .24f, 2.72f), black, false);
        Cube("Coupler", e, new Vector3(-3.6f, .68f, 0), new Vector3(.5f, .16f, .3f), under, false);
        foreach (float x in new[] { -2f, 2f }) Bogie(e, x, under, steel);
    }

    private static void BuildTrainAndCrowd(Transform t)
    {
        GameObject train = new GameObject("Train");
        train.transform.SetParent(t, false);
        train.transform.localPosition = new Vector3(75f, TrackFloor + .3f, 24.5f);
        List<(Transform l, Transform r, Transform bay)> doors = new List<(Transform, Transform, Transform)>();
        Engine(train.transform, -7.45f);
        List<Transform> spots = new List<Transform>();
        Carriage(train.transform, 0.1f, doors, spots);
        Carriage(train.transform, 8.6f, doors, spots);

        AudioSource motor = Src(train, "Motor", Clips["motor"], true, true, 55f, 0f);
        AudioSource rails = Src(train, "Rails", Clips["rails"], true, true, 55f, 0f);
        AudioSource brake = Src(train, "Brake", Clips["brake"], false, false, 55f, 0f);
        AudioSource chime = Src(train, "Door chime", Clips["doorchime"], false, false, 45f, 0f);
        AudioSource announcement = Src(train, "Announcement", Clips["chime"], false, false, 45f, 0f);
        SubwayTrain st = train.AddComponent<SubwayTrain>();
        Set(st, "motor", p => p.objectReferenceValue = motor);
        Set(st, "rails", p => p.objectReferenceValue = rails);
        Set(st, "brake", p => p.objectReferenceValue = brake);
        Set(st, "doorChime", p => p.objectReferenceValue = chime);
        Set(st, "announcement", p => p.objectReferenceValue = announcement);
        Set(st, "riderSpots", p =>
        {
            p.arraySize = spots.Count;
            for (int i = 0; i < spots.Count; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = spots[i];
        });
        Set(st, "platformBarrier", p => p.objectReferenceValue = t.Find("Platform edge barrier").GetComponent<Collider>());
        Set(st, "doors", p =>
        {
            p.arraySize = doors.Count;
            for (int i = 0; i < doors.Count; i++)
            {
                SerializedProperty e = p.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("leftLeaf").objectReferenceValue = doors[i].l;
                e.FindPropertyRelative("rightLeaf").objectReferenceValue = doors[i].r;
                e.FindPropertyRelative("bay").objectReferenceValue = doors[i].bay;
            }
        });

        Transform Marker(string name, Vector3 pos)
        {
            Transform m = Group(name, t);
            m.localPosition = pos;
            return m;
        }

        Transform plaza = Marker("Plaza point", new Vector3(24f, Pave, 8f));
        Transform exit = Marker("Stairs exit", new Vector3(11f, Pave, 8f));
        List<Transform> doorsOut = new List<Transform>();
        foreach (Vector3 d in plazaShopDoors) doorsOut.Add(Marker("Shop door", d));
        Transform top = Marker("Stairs top", new Vector3(11f, .06f, 9.1f));
        Transform bottom = Marker("Stairs bottom", new Vector3(11f, -5.95f, 19.1f));
        Transform platform = Marker("Platform point", new Vector3(11f, HallFloor, 20.3f));
        GameObject crowd = new GameObject("Station crowd");
        crowd.transform.SetParent(t, false);
        StationPassengers sp = crowd.AddComponent<StationPassengers>();
        Set(sp, "train", p => p.objectReferenceValue = st);
        Set(sp, "plazaPoint", p => p.objectReferenceValue = plaza);
        Set(sp, "stairsExit", p => p.objectReferenceValue = exit);
        Set(sp, "shopDoors", p =>
        {
            p.arraySize = doorsOut.Count;
            for (int i = 0; i < doorsOut.Count; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = doorsOut[i];
        });
        Set(sp, "stairsTop", p => p.objectReferenceValue = top);
        Set(sp, "stairsBottom", p => p.objectReferenceValue = bottom);
        Set(sp, "platformPoint", p => p.objectReferenceValue = platform);
        Set(sp, "passengerPrefabs", p =>
        {
            p.arraySize = OutfitNames.Length;
            for (int i = 0; i < OutfitNames.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = Props["Passenger" + i].GetComponent<StationPassenger>();
        });

        GameObject ambience = new GameObject("Station ambience");
        ambience.transform.SetParent(t, false);
        ambience.transform.localPosition = new Vector3(17f, -4f, 15f);
        AudioSource a = ambience.AddComponent<AudioSource>();
        a.clip = Clips["station"]; a.loop = true; a.playOnAwake = true; a.spatialBlend = 1f;
        a.rolloffMode = AudioRolloffMode.Linear; a.minDistance = 6f; a.maxDistance = 40f;
        ZoneAudio(ambience, 1, .55f);
    }
}
