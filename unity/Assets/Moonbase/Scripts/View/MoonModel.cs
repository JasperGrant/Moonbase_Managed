using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Moonbase
{
    /// <summary>
    /// What the importer (Editor/MoonGlbImporter.cs) could not put in a prefab: how each surface looks. The materials are
    /// made from it when the model is first used, from the shaders in Resources/Shaders.
    /// </summary>
    public sealed class MoonModel : MonoBehaviour
    {
        [Serializable]
        public struct Surface
        {
            public string name; public Vector4 color; public Vector4 emission; public float metallic, roughness;
            public Texture2D map, normal; public bool unlit, additive, toneMapped, lifted, blend, doubleSided, vertexColour;
        }
        [Serializable] public struct Use { public Renderer renderer; public int[] surfaces; }
        public Surface[] surfaces = Array.Empty<Surface>(); public Use[] uses = Array.Empty<Use>();

        static readonly Dictionary<string, Transform> prefabs = new Dictionary<string, Transform>();

        /// <summary>A copy of an exported model: "World", "Hall", "Tools", "Drill", "Samples", "Gloves" or "Arm".</summary>
        public static Transform Make(string model, Transform parent, int layer)
        {
            var prefab = Resources.Load<GameObject>("Models/" + model);
            if (prefab == null) throw new InvalidOperationException("Models/" + model + " did not import. Look at the Console for MoonGlbImporter errors.");
            var go = Instantiate(prefab, parent, false); go.name = model;
            var m = go.GetComponent<MoonModel>(); if (m != null) m.Dress();
            Look.SetLayer(go.transform, layer);
            return go.transform;
        }

        void Dress()
        {
            var made = new Material[surfaces.Length];
            for (int i = 0; i < made.Length; i++) made[i] = Look.From(surfaces[i]);
            foreach (var u in uses)
            {
                if (u.renderer == null) continue;
                var list = new Material[u.surfaces.Length]; bool solid = false;
                for (int i = 0; i < list.Length; i++) { list[i] = made[u.surfaces[i]]; var s = surfaces[u.surfaces[i]]; solid |= !s.unlit && !s.blend; }
                u.renderer.sharedMaterials = list;
                u.renderer.shadowCastingMode = solid ? ShadowCastingMode.On : ShadowCastingMode.Off;
                u.renderer.receiveShadows = solid; u.renderer.lightProbeUsage = LightProbeUsage.Off; u.renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }
        }
    }

    /// <summary>Materials, colours and small shapes. Colours are the palette in docs/DESIGN.md.</summary>
    public static class Look
    {
        public const int LayerMoon = 8, LayerHall = 9, LayerNear = 10; // Near: what you carry, drawn wherever you are

        public static readonly Color Bakelite = Hex(0x1d1c19), Console = Hex(0x3f4a47), ConsoleDeep = Hex(0x2b3230), Bezel = Hex(0x8b887d), Dial = Hex(0xe3d9bf), Enamel = Hex(0xd8d2c2), FoilGold = Hex(0xb8913f), Regolith = Hex(0xa8a397),
            Ink = Hex(0xd6ccb4), InkDim = Hex(0x8f8a78), InkDial = Hex(0x24221e), GreenOff = Hex(0x2c3a22), Green = Hex(0x8fb05a), AmberOff = Hex(0x4a3514), Amber = Hex(0xe0a347), RedOff = Hex(0x3d1a14), Red = Hex(0xc4523a),
            Blue = Hex(0x7a99b0), Incandescent = Hex(0xffe2b0), Orange = Hex(0xb85a2c), Aluminium = Hex(0xa7a59c);
        public static Color Hex(int h) => new Color((h >> 16 & 255) / 255f, (h >> 8 & 255) / 255f, (h & 255) / 255f, 1);

        static readonly Dictionary<string, Shader> shaders = new Dictionary<string, Shader>();
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor"), BaseMap = Shader.PropertyToID("_BaseMap");
        public static Shader Find(string name)
        {
            if (shaders.TryGetValue(name, out var s) && s != null) return s;
            s = Resources.Load<Shader>("Shaders/" + name); if (s == null) throw new InvalidOperationException("No shader Shaders/" + name);
            return shaders[name] = s;
        }

        public static Material From(MoonModel.Surface s)
        {
            Material m;
            if (s.unlit)
            {
                m = Flat(Color.white, s.map, s.additive ? 2 : s.blend ? 1 : 0, s.toneMapped);
                m.SetVector(BaseColor, s.color);
            }
            else
            {
                m = new Material(Find("Surface"));
                m.SetVector(BaseColor, s.color); m.SetVector("_Emission", s.emission); m.SetFloat("_Metallic", s.metallic); m.SetFloat("_Roughness", Mathf.Max(0.05f, s.roughness));
                if (s.map != null) m.SetTexture(BaseMap, s.map);
                if (s.normal != null) { m.SetTexture("_NormalMap", s.normal); m.EnableKeyword("_NORMALMAP"); }
                if (s.blend) { m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha); m.SetFloat("_ZWrite", 0); m.renderQueue = 3000; }
            }
            m.name = s.name; if (s.doubleSided) m.SetFloat("_Cull", 0);
            if (s.lifted) { m.SetFloat("_OffsetFactor", -1); m.SetFloat("_OffsetUnits", -1); }
            return m;
        }

        /// <summary>A surface that makes its own light. blend: 0 solid, 1 see-through, 2 added. over: drawn whatever is in front.</summary>
        public static Material Flat(Color c, Texture map = null, int blend = 0, bool toneMapped = false, bool over = false, bool twoSided = false)
        {
            var m = new Material(Find("Unlit")); Tint(m, c); if (map != null) m.SetTexture(BaseMap, map);
            if (blend > 0) { m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)(blend == 2 ? BlendMode.One : BlendMode.OneMinusSrcAlpha)); m.SetFloat("_ZWrite", 0); m.renderQueue = over ? 3500 : 3000; }
            if (over) { m.SetFloat("_ZTest", (float)CompareFunction.Always); m.renderQueue = 3500; }
            if (toneMapped) m.SetFloat("_Tone", 1); if (twoSided) m.SetFloat("_Cull", 0);
            return m;
        }
        public static Material Paint(Color c, float rough, float metal) { var m = new Material(Find("Surface")); m.SetVector(BaseColor, Lin(c)); m.SetFloat("_Roughness", rough); m.SetFloat("_Metallic", metal); return m; }
        static Vector4 Lin(Color c) { var l = c.linear; return new Vector4(l.r, l.g, l.b, c.a); }
        public static void Tint(Material m, Color c) => m.SetVector(BaseColor, Lin(c));
        public static void Tint(Material m, Color c, float times) { var l = c.linear; m.SetVector(BaseColor, new Vector4(l.r * times, l.g * times, l.b * times, c.a)); }
        /// <summary>The glowing part of a lamp, given a material of its own: its colour can change without changing every other lamp of the same make.</summary>
        public static Material Own(Transform t)
        {
            var glow = Find("Unlit");
            foreach (var r in t.GetComponentsInChildren<Renderer>(true))
            {
                var list = r.sharedMaterials;
                for (int i = 0; i < list.Length; i++) if (list[i] != null && list[i].shader == glow) { var m = list[i] = new Material(list[i]); r.sharedMaterials = list; return m; }
            }
            throw new InvalidOperationException("Nothing glows in '" + t.name + "': export the models again (unity/Tools~/export).");
        }
        /// <summary>Stretch a pipe (radius 1, y 0 to 1) from a to b.</summary>
        public static void Span(Transform pipe, Vector3 a, Vector3 b, float r) { var d = b - a; float len = Mathf.Max(1e-4f, d.magnitude); pipe.position = a; pipe.rotation = Quaternion.FromToRotation(Vector3.up, d / len); pipe.localScale = new Vector3(r, len, r); }
        /// <summary>Turn a card's face to the eye.</summary>
        public static void Face(Transform card, Vector3 eye) { var d = eye - card.position; if (d.sqrMagnitude > 1e-6f) card.rotation = Quaternion.LookRotation(d); }

        public static void SetLayer(Transform t, int layer) { t.gameObject.layer = layer; for (int i = 0; i < t.childCount; i++) SetLayer(t.GetChild(i), layer); }

        /// <summary>The first thing with this name under `t`, however deep. A missing name is a broken export, so it throws.</summary>
        public static Transform Get(Transform t, string name) => Seek(t, name) ?? throw new InvalidOperationException("No '" + name + "' in " + t.name + ": export the models again (unity/Tools~/export).");
        public static Transform Seek(Transform t, string name)
        {
            for (int i = 0; i < t.childCount; i++) if (t.GetChild(i).name == name) return t.GetChild(i);
            for (int i = 0; i < t.childCount; i++) { var f = Seek(t.GetChild(i), name); if (f != null) return f; }
            return null;
        }
        public static Transform Node(string name, Transform parent, Vector3 at = default) { var t = new GameObject(name).transform; t.SetParent(parent, false); t.localPosition = at; t.gameObject.layer = parent != null ? parent.gameObject.layer : 0; return t; }
        public static MeshRenderer Shape(string name, Mesh mesh, Material mat, Transform parent, Vector3 at = default, bool shadows = false)
        {
            var t = Node(name, parent, at); t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh; var r = t.gameObject.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off; r.receiveShadows = shadows; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; return r;
        }

        static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
        static Mesh Cached(string key, Func<Mesh> make) { if (!meshes.TryGetValue(key, out var m) || m == null) { m = make(); m.name = key; meshes[key] = m; } return m; }
        /// <summary>A shape turned about y, from (radius, height) pairs, outside faces out.</summary>
        public static Mesh Lathe(string key, Vector2[] p, int n = 14) => Cached(key, () =>
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var ix = new List<int>();
            for (int i = 0; i < p.Length; i++) for (int k = 0; k <= n; k++) { float a = k * Mathf.PI * 2 / n; v.Add(new Vector3(Mathf.Cos(a) * p[i].x, p[i].y, Mathf.Sin(a) * p[i].x)); uv.Add(new Vector2(k / (float)n, i / (float)(p.Length - 1))); }
            for (int i = 0; i + 1 < p.Length; i++) for (int k = 0; k < n; k++) { int a = i * (n + 1) + k, b = a + n + 1; ix.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 }); }
            var m = new Mesh(); m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(ix, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m;
        });
        /// <summary>A ball of radius 1, or (half) its upper half.</summary>
        public static Mesh Ball(bool half = false) { var p = new Vector2[half ? 6 : 9]; for (int i = 0; i < p.Length; i++) { float a = half ? i / 5f * Mathf.PI / 2 : -Mathf.PI / 2 + i / 8f * Mathf.PI; p[i] = new Vector2(Mathf.Max(0, Mathf.Cos(a)), Mathf.Sin(a)); } return Lathe(half ? "Dome" : "Ball", p, 12); }
        /// <summary>A tube of radius 1 from y 0 to 1, open at the ends.</summary>
        public static Mesh Pipe() => Lathe("Pipe", new[] { new Vector2(1, 0), new Vector2(1, 1) }, 10);
        /// <summary>A flat ring lying on the ground, face up, outer radius 1.</summary>
        public static Mesh Ring(float inner) => Cached("Ring" + inner, () =>
        {
            const int n = 40; var v = new Vector3[n * 2]; var ix = new int[n * 6];
            for (int k = 0; k < n; k++)
            {
                float a = k * Mathf.PI * 2 / n; v[k * 2] = new Vector3(Mathf.Cos(a) * inner, 0, Mathf.Sin(a) * inner); v[k * 2 + 1] = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                int a0 = k * 2, b0 = (k + 1) % n * 2; ix[k * 6] = a0; ix[k * 6 + 1] = b0; ix[k * 6 + 2] = a0 + 1; ix[k * 6 + 3] = a0 + 1; ix[k * 6 + 4] = b0; ix[k * 6 + 5] = b0 + 1;
            }
            var m = new Mesh { vertices = v, triangles = ix, uv = new Vector2[n * 2] }; m.RecalculateNormals(); m.RecalculateBounds(); return m;
        });
        /// <summary>A 1 x 1 card facing +z.</summary>
        public static Mesh Card() => Cached("Card", () => { var m = new Mesh { vertices = new[] { new Vector3(.5f, -.5f), new Vector3(-.5f, -.5f), new Vector3(-.5f, .5f), new Vector3(.5f, .5f) }, uv = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up }, triangles = new[] { 0, 2, 1, 0, 3, 2 }, normals = new[] { Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward } }; m.RecalculateBounds(); return m; });
        /// <summary>A box with its edges cut off, w x h x d.</summary>
        public static Mesh Box(float w, float h, float d, float bevel) => Cached($"Box{w},{h},{d},{bevel}", () =>
        {
            var v = new List<Vector3>(); var ix = new List<int>(); var half = new Vector3(w, h, d) / 2;
            void Face(params Vector3[] p) { var n = Vector3.Cross(p[1] - p[0], p[2] - p[0]); Vector3 mid = Vector3.zero; foreach (var q in p) mid += q; bool flip = Vector3.Dot(n, mid) < 0; int s = v.Count; v.AddRange(p); for (int i = 1; i + 1 < p.Length; i++) { ix.Add(s); ix.Add(s + (flip ? i + 1 : i)); ix.Add(s + (flip ? i : i + 1)); } }
            Vector3 P(int axis, float sx, float sy, float sz) { var s = new Vector3(sx, sy, sz); var q = Vector3.Scale(half, s); for (int k = 0; k < 3; k++) if (k != axis) q[k] -= s[k] * bevel; return q; } // the corner of the face across `axis`
            for (int ax = 0; ax < 3; ax++) foreach (int s in new[] { -1, 1 })
                {
                    Vector3 C(float a, float b) { var q = new Vector3(); q[ax] = s; q[(ax + 1) % 3] = a; q[(ax + 2) % 3] = b; return P(ax, q.x, q.y, q.z); }
                    Face(C(-1, -1), C(1, -1), C(1, 1), C(-1, 1));
                    foreach (int t in new[] { -1, 1 }) // the chamfer to the next axis
                    {
                        int bx = (ax + 1) % 3, cx = (ax + 2) % 3;
                        Vector3 E(int face, float c) { var q = new Vector3(); q[ax] = s; q[bx] = t; q[cx] = c; return P(face, q.x, q.y, q.z); }
                        Face(E(ax, -1), E(ax, 1), E(bx, 1), E(bx, -1));
                    }
                }
            foreach (int x in new[] { -1, 1 }) foreach (int y in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 }) Face(P(0, x, y, z), P(1, x, y, z), P(2, x, y, z));
            var m = new Mesh(); m.SetVertices(v); m.SetTriangles(ix, 0); m.RecalculateNormals(); m.RecalculateBounds(); m.uv = new Vector2[v.Count]; return m;
        });
    }
}
