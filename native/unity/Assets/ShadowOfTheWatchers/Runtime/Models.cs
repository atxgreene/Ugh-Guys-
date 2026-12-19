using System.Collections.Generic;
using UnityEngine;
using Watchers.Core;

namespace Watchers.Unity
{
    // Original procedural models. Static parts are merged by material before
    // cloning, so small silhouette details do not each add a draw call per unit.
    public sealed class Models
    {
        readonly Transform cache;
        readonly Dictionary<string, GameObject> templates = new Dictionary<string, GameObject>();
        readonly Dictionary<Color, Material> materials = new Dictionary<Color, Material>();
        readonly List<Mesh> meshes = new List<Mesh>();
        readonly Color stone = new Color(.64f, .52f, .34f), linen = new Color(.84f, .78f, .59f), bronze = new Color(.48f, .29f, .1f), skin = new Color(.46f, .28f, .18f), ash = new Color(.19f, .16f, .14f), bone = new Color(.69f, .61f, .45f);
        public Models(Transform parent)
        {
            cache = new GameObject("Shared model templates").transform;
            cache.SetParent(parent);
        }

        public Material Material(Color color)
        {
            Material m;
            if (materials.TryGetValue(color, out m))
                return m;
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
                throw new System.InvalidOperationException("URP/Lit is missing. Run Watchers > Prepare Project.");
            m = new Material(shader)
            {
                color = color,
                enableInstancing = true
            };
            m.SetFloat("_Smoothness", .2f);
            if (color == bronze)
            {
                m.SetFloat("_Metallic", .72f);
                m.SetFloat("_Smoothness", .42f);
            }
            else if (color == stone || color == ash)
                m.SetFloat("_Smoothness", .08f);
            else if (color.r > .9f && color.g < .75f && color.b < .25f)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", color * 2.2f);
            }

            materials[color] = m;
            return m;
        }

        void Part(Transform root, PrimitiveType type, Color color, Vector3 position, Vector3 scale, Vector3 rotation = default(Vector3))
        {
            var part = GameObject.CreatePrimitive(type);
            part.transform.SetParent(root, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            part.transform.localEulerAngles = rotation;
            part.GetComponent<Renderer>().sharedMaterial = Material(color);
            var col = part.GetComponent<Collider>();
            col.enabled = false;
            Object.Destroy(col);
        }

        void Box(Transform root, Color color, float x, float y, float z, float sx, float sy, float sz)
        {
            Part(root, PrimitiveType.Cube, color, new Vector3(x, y, z), new Vector3(sx, sy, sz));
        }

        void Beam(Transform root, Color color, Vector3 a, Vector3 b, float thickness)
        {
            Vector3 delta = b - a;
            var part = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            part.transform.SetParent(root, false);
            part.transform.localPosition = (a + b) * .5f;
            part.transform.localRotation = Quaternion.FromToRotation(Vector3.up, delta);
            part.transform.localScale = new Vector3(thickness, delta.magnitude * .5f, thickness);
            part.GetComponent<Renderer>().sharedMaterial = Material(color);
            var col = part.GetComponent<Collider>();
            col.enabled = false;
            Object.Destroy(col);
        }

        public GameObject Actor(Definition d, Transform parent)
        {
            GameObject template;
            if (!templates.TryGetValue(d.id, out template))
            {
                var raw = new GameObject(d.name);
                var t = raw.transform;
                var cloth = d.faction == "covenant" ? new Color(.12f, .32f, .46f) : new Color(.44f, .09f, .05f);
                if (d.building)
                    Building(t, d, cloth);
                else
                    Unit(t, d, cloth);
                template = Combine(raw);
                template.transform.SetParent(cache, false);
                template.SetActive(false);
                templates[d.id] = template;
            }

            var model = Object.Instantiate(template, parent);
            model.name = d.name;
            model.SetActive(true);
            return model;
        }

        void Building(Transform t, Definition d, Color cloth)
        {
            float s = d.size;
            if (d.id == "city_center")
            {
                for (int i = 0; i < 4; i++)
                    Box(t, stone, 0, .42f + i * .7f, 0, 7.7f - i * 1.35f, .8f, 7.7f - i * 1.35f);
                for (int i = 0; i < 9; i++)
                    Box(t, linen, 0, .12f + i * .15f, 4 - i * .3f, 1.8f, .25f, .55f);
                Box(t, cloth, 0, 3.4f, 0, 2.4f, 1.4f, 2.4f);
                Box(t, bronze, 0, 4.2f, 0, 3, .25f, 3);
                for (int x = -1; x <= 1; x += 2)
                    for (int z = -1; z <= 1; z += 2)
                        Part(t, PrimitiveType.Cylinder, linen, new Vector3(x * 1.2f, 3.4f, z * 1.2f), new Vector3(.35f, .8f, .35f));
                for (int x = -1; x <= 1; x += 2)
                {
                    Beam(t, bronze, new Vector3(x * 3, 0, 3), new Vector3(x * 3, 3, 3), .15f);
                    Box(t, cloth, x * 3, 2.2f, 3, 1.1f, 1.2f, .06f);
                }
            }
            else if (d.faction == "nephilim")
            {
                Part(t, PrimitiveType.Cylinder, ash, new Vector3(0, .6f, 0), new Vector3(s * 1.8f, .6f, s * 1.8f));
                Box(t, cloth, 0, 1.4f, 0, s * 1.3f, 1.6f, s * 1.3f);
                for (int z = -1; z <= 1; z++)
                    for (int sign = -1; sign <= 1; sign += 2)
                    {
                        Vector3 a = new Vector3(sign * s * .8f, .3f, z * s * .5f), b = new Vector3(sign * s * .6f, 2.7f, z * s * .5f), c = new Vector3(sign * .4f, 3.8f, z * s * .5f);
                        Beam(t, bone, a, b, .3f);
                        Beam(t, bone, b, c, .24f);
                    }

                Part(t, PrimitiveType.Sphere, new Color(.95f, .37f, .06f), new Vector3(0, 2.4f, 0), new Vector3(.8f, 1.6f, .8f));
                Part(t, PrimitiveType.Sphere, bone, new Vector3(0, 3.8f, s * .55f), new Vector3(.8f, .7f, .7f));
            }
            else
            {
                Box(t, stone, 0, .35f, 0, s * 1.9f, .7f, s * 1.9f);
                float height = d.id == "watchtower" ? 4.5f : d.id == "temple" ? 3 : 1.8f;
                Box(t, stone, 0, height * .5f + .5f, 0, s * 1.5f, height, s * 1.4f);
                Box(t, bronze, 0, height + 1, 0, s * 1.75f, .35f, s * 1.65f);
                Box(t, ash, 0, 1, s * .72f, 1.1f, 1.6f, .1f);
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    Beam(t, linen, new Vector3(sign * s * .65f, .5f, s * .7f), new Vector3(sign * s * .65f, height + .8f, s * .7f), .32f);
                    Box(t, cloth, sign * s * .65f, height * .65f + .6f, s * .75f, .7f, 1.2f, .08f);
                }

                if (d.id == "foundry")
                {
                    Box(t, ash, s * .4f, height + 1.4f, 0, .8f, 1.7f, .8f);
                    Box(t, new Color(.95f, .35f, .06f), -s * .4f, 1, s * .73f, .7f, .6f, .1f);
                }

                if (d.id == "granary")
                    for (int i = 0; i < 3; i++)
                        Part(t, PrimitiveType.Sphere, linen, new Vector3(-s * .5f + i * .6f, .6f, s * .85f), new Vector3(.6f, .8f, .6f));
            }
        }

        void Unit(Transform t, Definition d, Color cloth)
        {
            float scale = d.hero ? 1.5f : d.id == "champion" ? 1.45f : 1;
            var armor = d.faction == "covenant" ? bronze : ash;
            Part(t, PrimitiveType.Capsule, d.worker ? linen : armor, new Vector3(0, 1.1f, 0), new Vector3(.72f, .65f, .44f));
            Part(t, PrimitiveType.Sphere, skin, new Vector3(0, 1.95f, 0), new Vector3(.44f, .5f, .44f));
            Box(t, cloth, 0, .7f, 0, .78f, .65f, .5f);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Beam(t, skin, new Vector3(sign * .42f, 1.5f, 0), new Vector3(sign * .62f, .95f, .1f), .18f);
                Beam(t, ash, new Vector3(sign * .22f, .55f, 0), new Vector3(sign * .25f, .1f, .06f), .23f);
            }

            if (d.worker)
            {
                Beam(t, bronze, new Vector3(.6f, .45f, .1f), new Vector3(.6f, 2.2f, .1f), .1f);
                Box(t, ash, .6f, 2.2f, .1f, .7f, .12f, .17f);
                Box(t, bronze, 0, 1.2f, -.4f, .65f, .7f, .5f);
            }
            else if (d.hero)
            {
                Part(t, PrimitiveType.Cylinder, bronze, new Vector3(0, 2.2f, 0), new Vector3(.58f, .12f, .58f));
                Beam(t, bronze, new Vector3(.7f, .1f, 0), new Vector3(.7f, 2.8f, 0), .12f);
                Part(t, PrimitiveType.Sphere, new Color(1, .7f, .2f), new Vector3(.7f, 2.9f, 0), Vector3.one * .38f);
                Box(t, cloth, 0, 1.2f, -.4f, .9f, 1.45f, .08f);
            }
            else if (d.id == "spearman")
            {
                Beam(t, bronze, new Vector3(.65f, .15f, 0), new Vector3(.65f, 3.1f, 0), .1f);
                Part(t, PrimitiveType.Cylinder, cloth, new Vector3(-.6f, 1.15f, .2f), new Vector3(.8f, .08f, .8f), new Vector3(90, 0, 0));
                Part(t, PrimitiveType.Sphere, bronze, new Vector3(0, 2.1f, 0), new Vector3(.55f, .3f, .55f));
            }
            else if (d.id == "archer")
            {
                Beam(t, bronze, new Vector3(.55f, 1.2f, 0), new Vector3(.9f, 1.9f, .1f), .06f);
                Box(t, ash, 0, 1.4f, -.35f, .3f, .85f, .3f);
            }
            else
            {
                Beam(t, bone, new Vector3(.65f, .6f, 0), new Vector3(.65f, 2.5f, 0), .15f);
                Box(t, ash, .6f, 2.2f, 0, .8f, .5f, .2f);
            }

            t.localScale = Vector3.one * scale;
        }

        GameObject Combine(GameObject raw)
        {
            var buckets = new Dictionary<Material, List<CombineInstance>>();
            foreach (var filter in raw.GetComponentsInChildren<MeshFilter>())
            {
                var material = filter.GetComponent<Renderer>().sharedMaterial;
                List<CombineInstance> parts;
                if (!buckets.TryGetValue(material, out parts))
                {
                    parts = new List<CombineInstance>();
                    buckets[material] = parts;
                }

                parts.Add(new CombineInstance { mesh = filter.sharedMesh, transform = filter.transform.localToWorldMatrix });
            }

            var result = new GameObject(raw.name);
            foreach (var pair in buckets)
            {
                var mesh = new Mesh
                {
                    name = raw.name + " batch"
                };
                mesh.CombineMeshes(pair.Value.ToArray());
                meshes.Add(mesh);
                var part = new GameObject("Surface");
                part.transform.SetParent(result.transform, false);
                part.AddComponent<MeshFilter>().sharedMesh = mesh;
                part.AddComponent<MeshRenderer>().sharedMaterial = pair.Key;
            }

            Object.Destroy(raw);
            return result;
        }

        public void Dispose()
        {
            foreach (var m in materials.Values)
                Object.Destroy(m);
            foreach (var mesh in meshes)
                Object.Destroy(mesh);
            if (cache != null)
                Object.Destroy(cache.gameObject);
        }
    }
}
