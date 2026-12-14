using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Watchers.Core;
using Object = UnityEngine.Object;

namespace Watchers.Unity
{
    public sealed class BattleView : IDisposable
    {
        public readonly Transform Root;
        public readonly Camera Camera;
        public readonly Models Models;
        public readonly Texture2D Minimap;
        public readonly Battle Game;
        readonly Texture2D fog, groundTexture;
        readonly Material fogMaterial, groundMaterial, effectMaterial;
        readonly Mesh terrain;
        readonly Dictionary<int, GameObject> actors = new Dictionary<int, GameObject>();
        readonly Dictionary<int, GameObject> nodes = new Dictionary<int, GameObject>();
        readonly Dictionary<int, LineRenderer> selections = new Dictionary<int, LineRenderer>();
        readonly List<Effect> effects = new List<Effect>();
        readonly Color[] fogPixels = new Color[64 * 64], miniPixels = new Color[64 * 64];
        readonly AudioSource audio;
        readonly AudioClip impact, ritual;
        readonly Light sun;
        float mapTimer;
        int effectCursor;
        public static float Height(float x, float z)
        {
            return .14f * Mathf.Sin(x * .11f) * Mathf.Cos(z * .09f);
        }

        public static Vector3 Position(Point p)
        {
            return new Vector3(p.x, Height(p.x, p.z), p.z);
        }

        public BattleView(Battle game, Transform parent)
        {
            Game = game;
            Root = new GameObject("Covenant battlefield").transform;
            Root.SetParent(parent, false);
            Models = new Models(Root);
            var camera = new GameObject("RTS Camera");
            camera.transform.SetParent(Root, false);
            Camera = camera.AddComponent<Camera>();
            Camera.tag = "MainCamera";
            Camera.fieldOfView = 44;
            Camera.nearClipPlane = .2f;
            Camera.farClipPlane = 320;
            Camera.backgroundColor = new Color(.11f, .12f, .14f);
            Camera.clearFlags = CameraClearFlags.SolidColor;
            camera.AddComponent<AudioListener>();
            audio = camera.AddComponent<AudioSource>();
            audio.spatialBlend = 0;
            impact = Tone(130, .07f);
            ritual = Tone(440, .23f);
            var light = new GameObject("Late bronze sun");
            light.transform.SetParent(Root, false);
            sun = light.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1, .81f, .58f);
            sun.intensity = 1.8f;
            sun.shadows = LightShadows.Soft;
            light.transform.rotation = Quaternion.Euler(48, -35, 0);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.38f, .43f, .52f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = Camera.backgroundColor;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = .006f;
            terrain = GroundMesh();
            groundTexture = GroundTexture();
            groundMaterial = new Material(Models.Material(Color.white));
            groundMaterial.SetTexture("_BaseMap", groundTexture);
            Surface("Floodplain", terrain, groundMaterial, 0);
            fog = new Texture2D(64, 64, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            Minimap = new Texture2D(64, 64, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            fogMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            fogMaterial.SetColor("_BaseColor", Color.white);
            fogMaterial.SetTexture("_BaseMap", fog);
            fogMaterial.SetFloat("_Surface", 1);
            fogMaterial.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            fogMaterial.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            fogMaterial.SetFloat("_ZWrite", 0);
            fogMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            fogMaterial.renderQueue = 3000;
            Surface("Fog of war", terrain, fogMaterial, .45f);
            effectMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            effectMaterial.color = new Color(1, .65f, .2f);
            for (int i = 0; i < 40; i++)
            {
                var go = new GameObject("Pooled battle effect");
                go.transform.SetParent(Root, false);
                var line = go.AddComponent<LineRenderer>();
                line.sharedMaterial = effectMaterial;
                line.widthMultiplier = .09f;
                line.shadowCastingMode = ShadowCastingMode.Off;
                line.enabled = false;
                effects.Add(new Effect { line = line });
            }

            var random = new System.Random(game.State.seed);
            for (int i = 0; i < 90; i++)
            {
                float x = (float)random.NextDouble() * 128, z = i % 2 == 0 ? (float)random.NextDouble() * 3 : 125 + (float)random.NextDouble() * 3;
                var rock = GameObject.CreatePrimitive(PrimitiveType.Cube);
                rock.name = "Boundary basalt";
                rock.transform.SetParent(Root, false);
                rock.transform.position = new Vector3(x, 1, z);
                rock.transform.localScale = new Vector3(2 + (float)random.NextDouble() * 3, 2 + (float)random.NextDouble() * 4, 3);
                rock.transform.rotation = Quaternion.Euler(0, (float)random.NextDouble() * 90, 12);
                rock.GetComponent<Renderer>().sharedMaterial = Models.Material(new Color(.25f, .24f, .22f));
                Object.Destroy(rock.GetComponent<Collider>());
            }

            Sync(0, new HashSet<int>());
        }

        void Surface(string name, Mesh mesh, Material material, float y)
        {
            var go = new GameObject(name);
            go.transform.SetParent(Root, false);
            go.transform.position = Vector3.up * y;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        Mesh GroundMesh()
        {
            const int n = 65;
            var vertices = new Vector3[n * n];
            var uv = new Vector2[n * n];
            var triangles = new int[(n - 1) * (n - 1) * 6];
            int ti = 0;
            for (int z = 0; z < n; z++)
                for (int x = 0; x < n; x++)
                {
                    int i = z * n + x;
                    vertices[i] = new Vector3(x * 2, Height(x * 2, z * 2), z * 2);
                    uv[i] = new Vector2(x / 64f, z / 64f);
                    if (x < 64 && z < 64)
                    {
                        triangles[ti++] = i;
                        triangles[ti++] = i + n;
                        triangles[ti++] = i + 1;
                        triangles[ti++] = i + 1;
                        triangles[ti++] = i + n;
                        triangles[ti++] = i + n + 1;
                    }
                }

            var mesh = new Mesh
            {
                name = "Seeded floodplain"
            };
            mesh.vertices = vertices;
            mesh.uv = uv;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            return mesh;
        }

        Texture2D GroundTexture()
        {
            var texture = new Texture2D(256, 256);
            var colors = new Color[256 * 256];
            for (int z = 0; z < 256; z++)
                for (int x = 0; x < 256; x++)
                {
                    float noise = Mathf.PerlinNoise(x * .05f + Game.State.seed * .001f, z * .05f);
                    Color c = Color.Lerp(new Color(.19f, .23f, .17f), new Color(.42f, .38f, .27f), noise);
                    float road = Mathf.Abs(z - (x * .93f + 5));
                    if (road < 5)
                        c = Color.Lerp(c, new Color(.45f, .37f, .25f), .7f);
                    colors[z * 256 + x] = c;
                }

            texture.SetPixels(colors);
            texture.Apply();
            return texture;
        }

        public void Sync(float dt, HashSet<int> selected)
        {
            foreach (var a in Game.State.actors)
            {
                GameObject go;
                if (!a.Alive)
                {
                    if (actors.TryGetValue(a.id, out go))
                    {
                        Object.Destroy(go);
                        actors.Remove(a.id);
                        selections.Remove(a.id);
                    }

                    continue;
                }

                if (!actors.TryGetValue(a.id, out go))
                {
                    go = new GameObject(Game.Def(a).name + " #" + a.id);
                    go.transform.SetParent(Root, false);
                    go.transform.position = Position(a.pos);
                    var visual = Models.Actor(Game.Def(a), go.transform);
                    visual.name = "Model";
                    var marker = go.AddComponent<EntityMarker>();
                    marker.id = a.id;
                    var collider = go.AddComponent<BoxCollider>();
                    float radius = Game.Def(a).radius;
                    collider.center = Vector3.up * (Game.Def(a).building ? 2 : 1);
                    collider.size = Game.Def(a).building ? new Vector3(radius * 2, 4, radius * 2) : new Vector3(radius * 2, 2.8f, radius * 2);
                    var ring = new GameObject("Selection");
                    ring.transform.SetParent(go.transform, false);
                    var line = ring.AddComponent<LineRenderer>();
                    line.sharedMaterial = effectMaterial;
                    line.useWorldSpace = false;
                    line.loop = true;
                    line.positionCount = 32;
                    line.widthMultiplier = .07f;
                    line.shadowCastingMode = ShadowCastingMode.Off;
                    for (int i = 0; i < 32; i++)
                    {
                        float angle = i * Mathf.PI / 16;
                        line.SetPosition(i, new Vector3(Mathf.Cos(angle) * (radius + .4f), .16f, Mathf.Sin(angle) * (radius + .4f)));
                    }

                    actors[a.id] = go;
                    selections[a.id] = line;
                }

                bool visible = a.owner == 0 || Game.VisibleAt(a.pos);
                go.SetActive(visible);
                if (!visible)
                    continue;
                Vector3 target = Position(a.pos), delta = target - go.transform.position;
                go.transform.position = Vector3.Lerp(go.transform.position, target, 1 - Mathf.Exp(-dt * 20));
                var model = go.transform.GetChild(0);
                if (!Game.Def(a).building && delta.sqrMagnitude > .001f)
                {
                    model.rotation = Quaternion.Slerp(model.rotation, Quaternion.LookRotation(delta.normalized, Vector3.up), 1 - Mathf.Exp(-dt * 14));
                    model.localPosition = Vector3.up * (Mathf.Sin(Time.time * 15 + a.id) * .045f);
                }
                else
                    model.localPosition = Vector3.zero;
                model.localScale = Vector3.one * (a.complete ? 1 : Mathf.Lerp(.15f, 1, a.construction / Game.Def(a).buildTime));
                selections[a.id].enabled = selected.Contains(a.id);
                selections[a.id].startColor = selections[a.id].endColor = a.owner == 0 ? new Color(1, .8f, .2f) : Color.red;
            }

            foreach (var n in Game.State.nodes)
            {
                GameObject go;
                if (!nodes.TryGetValue(n.id, out go))
                {
                    go = Resource(n);
                    nodes[n.id] = go;
                }

                go.SetActive(n.amount > 0 && Game.State.explored[Navigation.Index(n.pos)]);
            }

            int sounds = 0;
            foreach (var e in Game.Events)
                if (Game.VisibleAt(e.from) || Game.VisibleAt(e.to))
                {
                    var effect = effects[effectCursor++ % effects.Count];
                    effect.time = e.kind == "projectile" ? .25f : .45f;
                    effect.total = effect.time;
                    effect.from = Position(e.from) + Vector3.up;
                    effect.to = Position(e.to) + Vector3.up;
                    effect.burst = e.kind != "projectile";
                    effect.line.enabled = true;
                    effect.line.loop = effect.burst;
                    effect.line.positionCount = effect.burst ? 16 : 2;
                    if (sounds++ < 2)
                        audio.PlayOneShot(e.kind == "rite" || e.kind == "ability" ? ritual : impact, .2f);
                }

            Game.Events.Clear();
            foreach (var e in effects)
                if (e.time > 0)
                {
                    e.time -= dt;
                    if (e.time <= 0)
                    {
                        e.line.enabled = false;
                        continue;
                    }

                    float t = 1 - e.time / e.total;
                    if (e.burst)
                    {
                        for (int i = 0; i < 16; i++)
                        {
                            float angle = i * Mathf.PI / 8;
                            e.line.SetPosition(i, e.to + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * (.4f + t * 2.5f));
                        }
                    }
                    else
                    {
                        e.line.SetPosition(0, Vector3.Lerp(e.from, e.to, Mathf.Max(0, t - .2f)));
                        e.line.SetPosition(1, Vector3.Lerp(e.from, e.to, t));
                    }
                }

            mapTimer -= dt;
            if (mapTimer <= 0)
            {
                mapTimer = .2f;
                RefreshMaps();
            }
        }

        GameObject Resource(ResourceNode n)
        {
            var root = new GameObject(n.type == 0 ? "Wild grain" : n.type == 1 ? "Cedar stand" : "Bronze lode");
            root.transform.SetParent(Root, false);
            root.transform.position = Position(n.pos);
            root.AddComponent<EntityMarker>().id = n.id;
            root.GetComponent<EntityMarker>().resource = true;
            for (int i = 0; i < (n.type == 0 ? 9 : 4); i++)
            {
                var part = GameObject.CreatePrimitive(n.type == 0 ? PrimitiveType.Cube : n.type == 1 ? PrimitiveType.Capsule : PrimitiveType.Sphere);
                part.transform.SetParent(root.transform, false);
                part.transform.localPosition = new Vector3(i % 3 * .8f - .8f, n.type == 1 ? 2 : .6f, i / 3 * .8f - .8f);
                part.transform.localScale = n.type == 0 ? new Vector3(.16f, 1.3f, .16f) : n.type == 1 ? new Vector3(1.3f, 2, 1.3f) : new Vector3(1.2f, .9f, 1.1f);
                part.GetComponent<Renderer>().sharedMaterial = Models.Material(n.type == 0 ? new Color(.71f, .54f, .19f) : n.type == 1 ? new Color(.13f, .25f, .17f) : new Color(.41f, .27f, .17f));
                Object.Destroy(part.GetComponent<Collider>());
            }

            var col = root.AddComponent<BoxCollider>();
            col.center = Vector3.up;
            col.size = new Vector3(4, 3, 4);
            return root;
        }

        void RefreshMaps()
        {
            for (int i = 0; i < fogPixels.Length; i++)
            {
                fogPixels[i] = new Color(.03f, .035f, .045f, Game.Visible[i] ? 0 : Game.State.explored[i] ? .58f : .97f);
                miniPixels[i] = Game.Visible[i] ? new Color(.3f, .32f, .23f) : Game.State.explored[i] ? new Color(.13f, .15f, .12f) : new Color(.035f, .04f, .05f);
            }

            foreach (var n in Game.State.nodes)
                if (n.amount > 0 && Game.State.explored[Navigation.Index(n.pos)])
                    miniPixels[Navigation.Index(n.pos)] = n.type == 0 ? new Color(.8f, .65f, .2f) : n.type == 1 ? Color.green : new Color(.65f, .4f, .2f);
            foreach (var a in Game.State.actors)
                if (a.Alive && (a.owner == 0 || Game.VisibleAt(a.pos)))
                    miniPixels[Navigation.Index(a.pos)] = a.owner == 0 ? new Color(1, .8f, .25f) : Color.red;
            fog.SetPixels(fogPixels);
            fog.Apply(false);
            Minimap.SetPixels(miniPixels);
            Minimap.Apply(false);
        }

        public void SetBrightness(float value)
        {
            sun.intensity = value;
        }

        static AudioClip Tone(float frequency, float duration)
        {
            int samples = (int)(22050 * duration);
            var wave = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = i / 22050f;
                wave[i] = Mathf.Sin(t * frequency * Mathf.PI * 2) * Mathf.Exp(-t * 35) * .3f;
            }

            var clip = AudioClip.Create("Procedural bronze pulse", samples, 1, 22050, false);
            clip.SetData(wave, 0);
            return clip;
        }

        public void Dispose()
        {
            if (Root != null)
            {
                Root.gameObject.SetActive(false);
                Object.Destroy(Root.gameObject);
            }

            Models.Dispose();
            Object.Destroy(fog);
            Object.Destroy(Minimap);
            Object.Destroy(groundTexture);
            Object.Destroy(fogMaterial);
            Object.Destroy(groundMaterial);
            Object.Destroy(effectMaterial);
            Object.Destroy(terrain);
            Object.Destroy(impact);
            Object.Destroy(ritual);
        }

        sealed class Effect
        {
            public LineRenderer line;
            public float time, total;
            public Vector3 from, to;
            public bool burst;
        }
    }
}
