using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EcoClean.Environment
{
    // Living park for Level 1: people walking the ring path (some with puppies on a leash), a flock of
    // birds overhead, pigeons on the fountain plaza that fly off when the player comes near, and
    // butterflies at the flowers. Also keeps the player off the fountain and the benches.
    // Installed from Resources/ParkLife on any scene that has the park's "Circular walking path".
    public sealed class ParkLife : MonoBehaviour
    {
        [Tooltip("People prefabs (City Person_* variants) who walk the ring path.")]
        [SerializeField] private GameObject[] people;
        [SerializeField, Min(0.5f)] private float walkSpeed = 1.35f;
        [SerializeField, Min(0)] private int flockSize = 7;
        [SerializeField, Min(0)] private int pigeonCount = 4;
        [SerializeField, Min(0)] private int butterflyCount = 8;

        private const int IgnoreRaycastLayer = 2;
        private static readonly int SpeedParameter = Animator.StringToHash("Speed");

        private Transform player;
        private Vector3 centre;
        private float ground, pathRadius, plazaInner, plazaOuter;
        private readonly List<Walker> walkers = new List<Walker>();
        private readonly List<Puppy> puppies = new List<Puppy>();
        private readonly List<Bird> birds = new List<Bird>();
        private readonly List<Butterfly> butterflies = new List<Butterfly>();
        private readonly List<Material> materials = new List<Material>();
        private AudioClip bark, chirp, flap;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (GameObject.Find("Circular walking path") == null || FindFirstObjectByType<ParkLife>() != null) return;
            ParkLife prefab = Resources.Load<ParkLife>("ParkLife");
            if (prefab != null) Instantiate(prefab).name = "Park Life";
        }

        private void Start()
        {
            GameObject path = GameObject.Find("Circular walking path");
            GameObject fountain = GameObject.Find("Fountain");
            PlayerMovement pm = FindFirstObjectByType<PlayerMovement>();
            if (path == null || pm == null) { enabled = false; return; }
            player = pm.transform;

            Bounds ring = path.GetComponent<Renderer>().bounds;
            centre = ring.center;
            ground = ring.center.y;
            pathRadius = ring.extents.x - 1f;
            float fountainRadius = fountain != null ? WorldBounds(fountain.transform).extents.x : 3.7f;
            plazaInner = fountainRadius + 0.6f;
            plazaOuter = fountainRadius + 2.2f;

            if (fountain != null) KeepOffFountain(fountain.transform, fountainRadius);
            KeepOffBenches();

            bark = MakeBark();
            chirp = MakeChirp();
            flap = MakeFlap();
            SpawnWalkers();
            for (int i = 0; i < flockSize; i++) birds.Add(new Bird(this, false, i));
            for (int i = 0; i < pigeonCount; i++) birds.Add(new Bird(this, true, i));
            SpawnButterflies();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            foreach (Walker w in walkers) w.Tick(this, dt);
            foreach (Puppy p in puppies) p.Tick(this, dt);
            foreach (Bird b in birds) b.Tick(this, dt);
            foreach (Butterfly b in butterflies) b.Tick(dt);
        }

        private void OnDestroy()
        {
            foreach (Material m in materials) if (m != null) Destroy(m);
        }

        // ------------------------------------------------------------------ keep-off volumes

        // Invisible, tall colliders: the player walks around the fountain and benches but can no longer step up onto them.
        // Ignore Raycast keeps the camera and clicks from hitting them; the CharacterController still collides.
        private void KeepOffFountain(Transform fountain, float radius)
        {
            GameObject keep = new GameObject("Keep off fountain") { layer = IgnoreRaycastLayer };
            keep.transform.SetParent(transform, false);
            keep.transform.position = new Vector3(fountain.position.x, ground + 2f, fountain.position.z);
            CapsuleCollider c = keep.AddComponent<CapsuleCollider>();
            c.radius = radius + 0.1f;
            c.height = Mathf.Max(4f, 2f * c.radius + 0.1f);
        }

        private void KeepOffBenches()
        {
            foreach (Transform t in FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (!IsBench(t) || (t.parent != null && IsBench(t.parent))) continue;
                Quaternion frame = Quaternion.Euler(0f, t.eulerAngles.y, 0f);
                Bounds local = new Bounds();
                bool any = false;
                // Only what is drawn: bench models can carry hidden helper meshes with far larger bounds.
                foreach (Renderer r in t.GetComponentsInChildren<Renderer>())
                {
                    if (!r.enabled) continue;
                    Bounds mb = r.localBounds;
                    for (int i = 0; i < 8; i++)
                    {
                        Vector3 corner = mb.center + Vector3.Scale(mb.extents, new Vector3(i & 1, (i >> 1) & 1, (i >> 2) & 1) * 2f - Vector3.one);
                        Vector3 p = Quaternion.Inverse(frame) * (r.transform.TransformPoint(corner) - t.position);
                        if (!any) { local = new Bounds(p, Vector3.zero); any = true; } else local.Encapsulate(p);
                    }
                }
                if (!any) continue;
                GameObject keep = new GameObject("Keep off " + t.name) { layer = IgnoreRaycastLayer };
                keep.transform.SetParent(transform, false);
                keep.transform.SetPositionAndRotation(t.position, frame);
                BoxCollider box = keep.AddComponent<BoxCollider>();
                float top = local.max.y + 1f; // well above the seat, so the step-up can never reach a standing spot
                box.center = new Vector3(local.center.x, (local.min.y + top) / 2f, local.center.z);
                box.size = new Vector3(local.size.x + 0.1f, top - local.min.y, local.size.z + 0.1f);
            }
        }

        private static bool IsBench(Transform t) => t.name.IndexOf("bench", System.StringComparison.OrdinalIgnoreCase) >= 0;

        private static Bounds WorldBounds(Transform t)
        {
            Renderer[] rs = t.GetComponentsInChildren<Renderer>();
            Bounds b = rs.Length > 0 ? rs[0].bounds : new Bounds(t.position, Vector3.zero);
            foreach (Renderer r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        // ------------------------------------------------------------------ people and puppies

        private void SpawnWalkers()
        {
            if (people == null || people.Length == 0) return;
            // Two lanes on the ring, one each way; walkers in a lane keep the same speed, so nobody walks through anyone.
            int count = Mathf.Min(people.Length, 4);
            for (int i = 0; i < count; i++)
            {
                int lane = i % 2;
                float radius = pathRadius + (lane == 0 ? -0.45f : 0.45f);
                float angle = (i / 2) * Mathf.PI + lane * 1.2f + 0.4f;
                GameObject person = Instantiate(people[i], transform);
                person.name = "Park visitor " + (i + 1);
                var w = new Walker(person.transform, person.GetComponentInChildren<Animator>(), radius, angle, lane == 0 ? 1 : -1,
                    walkSpeed * Random.Range(0.92f, 1.05f));
                walkers.Add(w);
                w.Place(this);
                if (i != 1) puppies.Add(new Puppy(this, w, i)); // most visitors bring a dog
            }
            // Same lane, same speed: use the slowest one so spacing never closes.
            for (int lane = 0; lane < 2; lane++)
            {
                float slowest = float.MaxValue;
                foreach (Walker w in walkers) if (w.Lane == lane) slowest = Mathf.Min(slowest, w.Speed);
                foreach (Walker w in walkers) if (w.Lane == lane) w.Speed = slowest;
            }
        }

        private sealed class Walker
        {
            public readonly Transform Body;
            public readonly int Lane;
            public float Speed;
            private readonly Animator animator;
            private readonly float radius;
            private readonly int direction;
            private float angle;

            public Walker(Transform body, Animator animator, float radius, float angle, int direction, float speed)
            {
                Body = body; this.animator = animator; this.radius = radius; this.angle = angle;
                this.direction = direction; Speed = speed; Lane = direction > 0 ? 0 : 1;
                if (animator != null) animator.applyRootMotion = false;
            }

            public void Place(ParkLife park)
            {
                Vector3 pos = park.OnRing(radius, angle);
                Vector3 next = park.OnRing(radius, angle + direction * 0.05f);
                Body.SetPositionAndRotation(pos, Quaternion.LookRotation(next - pos));
            }

            public void Tick(ParkLife park, float dt)
            {
                // Wait politely when the player stands in the way.
                Vector3 toPlayer = park.player.position - Body.position;
                toPlayer.y = 0f;
                bool blocked = toPlayer.magnitude < 1.3f && Vector3.Dot(toPlayer.normalized, Body.forward) > 0.3f;
                if (!blocked) angle += direction * Speed * dt / radius;
                Place(park);
                if (animator != null) animator.SetFloat(SpeedParameter, blocked ? 0f : 1f, 0.15f, dt);
            }
        }

        private sealed class Puppy
        {
            private readonly Walker owner;
            private readonly Transform body, head, tail;
            private readonly Transform[] legs;
            private readonly LineRenderer leash;
            private readonly AudioSource voice;
            private float phase, nextBark, lastNearBark = -10f;

            public Puppy(ParkLife park, Walker owner, int index)
            {
                this.owner = owner;
                Color[] coats = { new Color(.86f, .62f, .32f), new Color(.95f, .93f, .88f), new Color(.2f, .17f, .15f), new Color(.68f, .45f, .25f) };
                Color coat = coats[index % coats.Length], dark = coat * .55f;
                dark.a = 1f;
                body = new GameObject("Puppy").transform;
                body.SetParent(park.transform, false);
                Material fur = park.Mat(coat), furDark = park.Mat(dark), nose = park.Mat(new Color(.08f, .07f, .07f));
                park.Part(PrimitiveType.Capsule, body, new Vector3(0, .26f, 0), new Vector3(.2f, .2f, .22f), new Vector3(90, 0, 0), fur);
                head = park.Part(PrimitiveType.Sphere, body, new Vector3(0, .4f, .2f), Vector3.one * .19f, Vector3.zero, fur).transform;
                park.Part(PrimitiveType.Cube, head, new Vector3(0, -.12f, .48f), new Vector3(.45f, .4f, .55f), Vector3.zero, fur);
                park.Part(PrimitiveType.Sphere, head, new Vector3(0, -.04f, .78f), Vector3.one * .2f, Vector3.zero, nose);
                foreach (int s in new[] { -1, 1 })
                {
                    park.Part(PrimitiveType.Cube, head, new Vector3(s * .42f, .05f, -.05f), new Vector3(.18f, .6f, .35f), new Vector3(0, 0, s * 18), furDark);
                    park.Part(PrimitiveType.Sphere, head, new Vector3(s * .2f, .15f, .42f), Vector3.one * .12f, Vector3.zero, nose);
                }
                tail = park.Part(PrimitiveType.Cylinder, body, new Vector3(0, .34f, -.17f), new Vector3(.035f, .08f, .035f), new Vector3(-40, 0, 0), furDark).transform;
                legs = new Transform[4];
                int k = 0;
                foreach (float z in new[] { .1f, -.1f })
                    foreach (float x in new[] { -.06f, .06f })
                    {
                        Transform hip = new GameObject("Leg").transform;
                        hip.SetParent(body, false);
                        hip.localPosition = new Vector3(x, .2f, z);
                        park.Part(PrimitiveType.Cylinder, hip, new Vector3(0, -.1f, 0), new Vector3(.05f, .1f, .05f), Vector3.zero, k < 2 ? fur : furDark);
                        legs[k++] = hip;
                    }

                leash = body.gameObject.AddComponent<LineRenderer>();
                leash.positionCount = 2;
                leash.widthMultiplier = .015f;
                leash.sharedMaterial = park.Mat(new Color(.85f, .2f, .2f));
                leash.numCapVertices = 2;

                voice = park.Voice(body.gameObject, .55f);
                voice.clip = park.bark;
                nextBark = Time.time + Random.Range(4f, 14f);
            }

            public void Tick(ParkLife park, float dt)
            {
                Transform o = owner.Body;
                // Trots a little behind the owner, on the side away from the other lane.
                Vector3 target = o.position - o.forward * 1.05f - o.right * .35f;
                target.y = park.ground;
                Vector3 move = target - body.position;
                float dist = move.magnitude;
                if (dist > 3f) body.position = target; // first frame
                else body.position = Vector3.MoveTowards(body.position, target, Mathf.Max(owner.Speed * 1.3f, dist * 3f) * dt);
                if (move.sqrMagnitude > 1e-4f) body.rotation = Quaternion.Slerp(body.rotation, Quaternion.LookRotation(new Vector3(move.x, 0, move.z)), 8f * dt);

                bool walking = dist > .05f;
                phase += dt * (walking ? 14f : 4f);
                for (int i = 0; i < legs.Length; i++)
                    legs[i].localRotation = Quaternion.Euler((walking ? 30f : 0f) * Mathf.Sin(phase + (i == 0 || i == 3 ? 0f : Mathf.PI)), 0, 0);
                tail.localRotation = Quaternion.Euler(-40f, 0, 35f * Mathf.Sin(phase * 1.6f));
                head.localPosition = new Vector3(0, .4f + .015f * Mathf.Sin(phase * 2f), .2f);

                leash.SetPosition(0, o.position + Vector3.up * .95f + o.right * .25f);
                leash.SetPosition(1, head.position - head.forward * .05f - Vector3.up * .06f);

                float toPlayer = Vector3.Distance(body.position, park.player.position);
                if (toPlayer < 2.5f && Time.time - lastNearBark > 4f) { Bark(); lastNearBark = Time.time; }
                else if (Time.time > nextBark && toPlayer < 14f) { Bark(); nextBark = Time.time + Random.Range(9f, 20f); }
            }

            private void Bark()
            {
                voice.pitch = Random.Range(.9f, 1.2f);
                voice.PlayOneShot(voice.clip);
            }
        }

        // ------------------------------------------------------------------ birds

        private sealed class Bird
        {
            private readonly bool pigeon;
            private readonly Transform body;
            private readonly Transform[] wings = new Transform[2];
            private readonly Transform head;
            private readonly AudioSource voice;
            private enum State { Circling, Grounded, Leaving, Landing }
            private State state;
            private float orbitAngle, orbitRadius, orbitHeight, orbitSpeed, flapPhase, timer, nextChirp;
            private Vector3 landing, hopTarget;

            public Bird(ParkLife park, bool pigeon, int index)
            {
                this.pigeon = pigeon;
                Color[] plumage = pigeon
                    ? new[] { new Color(.55f, .57f, .62f), new Color(.45f, .47f, .52f) }
                    : new[] { new Color(.25f, .45f, .85f), new Color(.85f, .3f, .2f), new Color(.95f, .8f, .2f), new Color(.3f, .3f, .32f) };
                Color c = plumage[index % plumage.Length];
                Material feathers = park.Mat(c), beakMat = park.Mat(new Color(.95f, .6f, .15f)), eye = park.Mat(Color.black);
                body = new GameObject(pigeon ? "Pigeon" : "Bird").transform;
                body.SetParent(park.transform, false);
                float s = pigeon ? 1.15f : 1f;
                park.Part(PrimitiveType.Sphere, body, Vector3.zero, new Vector3(.12f, .11f, .2f) * s, Vector3.zero, feathers);
                head = park.Part(PrimitiveType.Sphere, body, new Vector3(0, .07f, .1f) * s, Vector3.one * .09f * s, Vector3.zero, feathers).transform;
                park.Part(PrimitiveType.Cube, head, new Vector3(0, -.1f, .6f), new Vector3(.25f, .2f, .5f), Vector3.zero, beakMat);
                foreach (int side in new[] { -1, 1 })
                    park.Part(PrimitiveType.Sphere, head, new Vector3(side * .38f, .15f, .3f), Vector3.one * .18f, Vector3.zero, eye);
                park.Part(PrimitiveType.Cube, body, new Vector3(0, .01f, -.13f) * s, new Vector3(.07f, .015f, .1f) * s, new Vector3(-10, 0, 0), feathers);
                for (int i = 0; i < 2; i++)
                {
                    int side = i == 0 ? -1 : 1;
                    Transform shoulder = new GameObject("Wing").transform;
                    shoulder.SetParent(body, false);
                    shoulder.localPosition = new Vector3(side * .05f, .03f, 0) * s;
                    park.Part(PrimitiveType.Cube, shoulder, new Vector3(side * .1f, 0, 0) * s, new Vector3(.2f, .012f, .1f) * s, Vector3.zero, feathers);
                    wings[i] = shoulder;
                }
                voice = park.Voice(body.gameObject, pigeon ? .25f : .4f);
                voice.clip = park.chirp;

                orbitAngle = index * 0.9f + Random.Range(0f, 1f);
                orbitRadius = Random.Range(9f, 17f);
                orbitHeight = Random.Range(6.5f, 10f);
                orbitSpeed = Random.Range(.25f, .4f) * (index % 3 == 0 ? -1f : 1f);
                nextChirp = Time.time + Random.Range(2f, 12f);
                if (pigeon)
                {
                    landing = park.PlazaSpot(index);
                    body.position = landing;
                    state = State.Grounded;
                    timer = Random.Range(1f, 3f);
                    hopTarget = landing;
                }
                else body.position = park.Orbit(orbitRadius, orbitAngle, orbitHeight);
            }

            public void Tick(ParkLife park, float dt)
            {
                switch (state)
                {
                    case State.Circling:
                        orbitAngle += orbitSpeed * dt;
                        Vector3 goal = park.Orbit(orbitRadius, orbitAngle, orbitHeight + Mathf.Sin(orbitAngle * 3f) * .6f);
                        FlyTowards(goal, 7f, dt);
                        if (pigeon && (timer -= dt) <= 0f)
                        {
                            landing = park.PlazaSpot(Random.Range(0, 100));
                            if ((landing - park.player.position).sqrMagnitude > 25f) state = State.Landing;
                            else timer = 3f;
                        }
                        break;
                    case State.Landing:
                        FlyTowards(landing + Vector3.up * .02f, 4.5f, dt);
                        if ((body.position - landing).sqrMagnitude < .02f)
                        {
                            state = State.Grounded;
                            hopTarget = landing;
                            timer = Random.Range(1f, 3f);
                        }
                        break;
                    case State.Grounded:
                        Peck(park, dt);
                        if ((park.player.position - body.position).sqrMagnitude < 3.5f * 3.5f)
                        {
                            state = State.Leaving;
                            voice.pitch = Random.Range(.9f, 1.1f);
                            voice.PlayOneShot(park.flap, .9f);
                            timer = Random.Range(10f, 16f);
                        }
                        break;
                    case State.Leaving:
                        FlyTowards(body.position + (body.position - park.player.position).normalized * 2f + Vector3.up * 3f, 5f, dt);
                        if (body.position.y > park.ground + orbitHeight - 1f) state = State.Circling;
                        break;
                }

                if (Time.time > nextChirp)
                {
                    nextChirp = Time.time + Random.Range(pigeon ? 8f : 4f, pigeon ? 18f : 12f);
                    voice.pitch = Random.Range(.85f, 1.25f);
                    voice.Play();
                }
            }

            private void FlyTowards(Vector3 goal, float speed, float dt)
            {
                Vector3 step = goal - body.position;
                if (step.sqrMagnitude > 1e-4f)
                    body.rotation = Quaternion.Slerp(body.rotation, Quaternion.LookRotation(step), 5f * dt);
                body.position = Vector3.MoveTowards(body.position, goal, speed * dt);
                flapPhase += dt * 22f;
                float a = 55f * Mathf.Sin(flapPhase);
                wings[0].localRotation = Quaternion.Euler(0, 0, -a);
                wings[1].localRotation = Quaternion.Euler(0, 0, a);
            }

            private void Peck(ParkLife park, float dt)
            {
                wings[0].localRotation = Quaternion.Euler(0, 0, -8f);
                wings[1].localRotation = Quaternion.Euler(0, 0, 8f);
                timer -= dt;
                if (timer <= 0f)
                {
                    // Small hop to a nearby spot that stays on the plaza ring.
                    Vector3 offset = Random.insideUnitSphere * .6f;
                    offset.y = 0f;
                    hopTarget = park.ClampToPlaza(body.position + offset);
                    timer = Random.Range(1.2f, 3.5f);
                }
                Vector3 hop = hopTarget - body.position;
                hop.y = 0f;
                if (hop.sqrMagnitude > 1e-3f)
                {
                    body.rotation = Quaternion.Slerp(body.rotation, Quaternion.LookRotation(hop), 6f * dt);
                    Vector3 p = Vector3.MoveTowards(body.position, hopTarget, .8f * dt);
                    p.y = park.ground + .08f + .05f * Mathf.Abs(Mathf.Sin(Time.time * 14f));
                    body.position = p;
                    head.localRotation = Quaternion.identity;
                }
                else
                {
                    body.position = new Vector3(body.position.x, park.ground + .08f, body.position.z);
                    head.localRotation = Quaternion.Euler(Mathf.Max(0f, Mathf.Sin(Time.time * 5f + flapPhase)) * 45f, 0, 0);
                }
            }
        }

        // ------------------------------------------------------------------ butterflies

        private void SpawnButterflies()
        {
            var flowers = new List<Vector3>();
            foreach (Transform t in FindObjectsByType<Transform>(FindObjectsSortMode.None))
                if (t.name == "Flower") flowers.Add(t.position);
            if (flowers.Count == 0) return;
            Color[] colours = { new Color(1f, .55f, .1f), new Color(.35f, .6f, 1f), new Color(1f, .9f, .25f), new Color(.95f, .45f, .8f), Color.white };
            for (int i = 0; i < butterflyCount; i++)
                butterflies.Add(new Butterfly(this, flowers[(i * 7919) % flowers.Count], colours[i % colours.Length]));
        }

        private sealed class Butterfly
        {
            private readonly Transform body;
            private readonly Transform[] wings = new Transform[2];
            private readonly Vector3 home;
            private Vector3 target;
            private float phase, retarget;

            public Butterfly(ParkLife park, Vector3 flower, Color colour)
            {
                home = flower;
                body = new GameObject("Butterfly").transform;
                body.SetParent(park.transform, false);
                body.position = flower + Vector3.up * .6f;
                Material wing = park.Mat(colour), dark = park.Mat(new Color(.1f, .08f, .08f));
                park.Part(PrimitiveType.Capsule, body, Vector3.zero, new Vector3(.012f, .03f, .012f), new Vector3(90, 0, 0), dark);
                for (int i = 0; i < 2; i++)
                {
                    int side = i == 0 ? -1 : 1;
                    Transform hinge = new GameObject("Wing").transform;
                    hinge.SetParent(body, false);
                    park.Part(PrimitiveType.Cube, hinge, new Vector3(side * .045f, 0, .01f), new Vector3(.08f, .004f, .07f), Vector3.zero, wing);
                    wings[i] = hinge;
                }
                phase = Random.Range(0f, 10f);
                target = body.position;
            }

            public void Tick(float dt)
            {
                if ((retarget -= dt) <= 0f || (body.position - target).sqrMagnitude < .01f)
                {
                    Vector3 r = Random.insideUnitSphere * 1.6f;
                    target = home + new Vector3(r.x, .35f + Mathf.Abs(r.y) * .5f, r.z);
                    retarget = Random.Range(1.5f, 3.5f);
                }
                Vector3 step = target - body.position;
                if (step.sqrMagnitude > 1e-4f) body.rotation = Quaternion.Slerp(body.rotation, Quaternion.LookRotation(new Vector3(step.x, 0, step.z) + Vector3.forward * 1e-3f), 4f * dt);
                body.position = Vector3.MoveTowards(body.position, target, .9f * dt) + Vector3.up * Mathf.Sin(phase * .5f) * .004f;
                phase += dt * 24f;
                float a = 50f * Mathf.Sin(phase);
                wings[0].localRotation = Quaternion.Euler(0, 0, -a);
                wings[1].localRotation = Quaternion.Euler(0, 0, a);
            }
        }

        // ------------------------------------------------------------------ geometry and helpers

        private Vector3 OnRing(float radius, float angle) => new Vector3(centre.x + Mathf.Cos(angle) * radius, ground, centre.z + Mathf.Sin(angle) * radius);

        private Vector3 Orbit(float radius, float angle, float height) => OnRing(radius, angle) + Vector3.up * height;

        private Vector3 PlazaSpot(int seed)
        {
            float angle = seed * 2.39996f + Random.Range(-.3f, .3f);
            return OnRing(Random.Range(plazaInner, plazaOuter), angle) + Vector3.up * .08f;
        }

        private Vector3 ClampToPlaza(Vector3 p)
        {
            Vector3 flat = new Vector3(p.x - centre.x, 0f, p.z - centre.z);
            float r = Mathf.Clamp(flat.magnitude, plazaInner, plazaOuter);
            Vector3 dir = flat.sqrMagnitude > 1e-4f ? flat.normalized : Vector3.forward;
            return new Vector3(centre.x, ground + .08f, centre.z) + dir * r;
        }

        private GameObject Part(PrimitiveType type, Transform parent, Vector3 localPos, Vector3 scale, Vector3 euler, Material m)
        {
            GameObject g = GameObject.CreatePrimitive(type);
            Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = localPos;
            g.transform.localRotation = Quaternion.Euler(euler);
            g.transform.localScale = scale;
            Renderer r = g.GetComponent<Renderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g;
        }

        private Material Mat(Color c)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            Material m = new Material(shader) { color = c };
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", .2f);
            materials.Add(m);
            return m;
        }

        private AudioSource Voice(GameObject host, float volume)
        {
            AudioSource a = host.AddComponent<AudioSource>();
            a.playOnAwake = false;
            a.spatialBlend = 1f;
            a.rolloffMode = AudioRolloffMode.Linear;
            a.minDistance = 1.5f;
            a.maxDistance = 22f;
            a.volume = volume;
            return a;
        }

        // Sounds are synthesized once at start, so no audio assets are needed.
        internal static AudioClip MakeBark()
        {
            const int rate = 22050;
            float length = .62f;
            float[] d = new float[(int)(rate * length)];
            System.Random rnd = new System.Random(3);
            foreach (float start in new[] { 0f, .34f }) // "woof woof"
            {
                double ph = 0;
                for (int i = 0; i < rate * .2f; i++)
                {
                    float t = i / (float)rate;
                    float env = Mathf.Min(1f, t / .008f) * Mathf.Exp(-t * 14f);
                    float f = Mathf.Lerp(620f, 360f, t / .2f);
                    ph += 2 * Mathf.PI * f / rate;
                    float v = (float)(System.Math.Sin(ph) * .6 + System.Math.Sin(ph * 2) * .25 + System.Math.Sin(ph * 3) * .12) + (float)(rnd.NextDouble() * 2 - 1) * .25f;
                    int j = (int)(start * rate) + i;
                    if (j < d.Length) d[j] += v * env * .8f;
                }
            }
            return Clip("Puppy bark", d, rate);
        }

        internal static AudioClip MakeChirp()
        {
            const int rate = 22050;
            float[] d = new float[(int)(rate * .42f)];
            for (int n = 0; n < 3; n++)
            {
                double ph = 0;
                int start = (int)(n * .13f * rate);
                for (int i = 0; i < rate * .07f; i++)
                {
                    float t = i / (float)rate;
                    float f = Mathf.Lerp(2900f, 4300f, t / .07f) + 300f * Mathf.Sin(t * 260f);
                    ph += 2 * Mathf.PI * f / rate;
                    float env = Mathf.Sin(Mathf.PI * t / .07f);
                    if (start + i < d.Length) d[start + i] = (float)System.Math.Sin(ph) * env * .5f;
                }
            }
            return Clip("Bird chirp", d, rate);
        }

        internal static AudioClip MakeFlap()
        {
            const int rate = 22050;
            float[] d = new float[(int)(rate * .5f)];
            System.Random rnd = new System.Random(7);
            float lp = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)rate;
                float beat = Mathf.Pow(Mathf.Abs(Mathf.Sin(t * Mathf.PI * 11f)), 6f);
                lp += ((float)(rnd.NextDouble() * 2 - 1) - lp) * .25f;
                d[i] = lp * beat * Mathf.Exp(-t * 3f) * .9f;
            }
            return Clip("Wing flaps", d, rate);
        }

        private static AudioClip Clip(string name, float[] data, int rate)
        {
            AudioClip clip = AudioClip.Create(name, data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

    }
}
