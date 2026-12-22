using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;
using UnityEngine.Rendering;

namespace Moonbase.EditorTools
{
    /// <summary>
    /// Reads the models that unity/Tools~/export writes. They are GLB files that use only what that exporter writes, under a
    /// name of their own (.moonglb) so that no glTF package is needed. right-handed (x, y, z) becomes Unity's (-x, y, z).
    /// </summary>
    [ScriptedImporter(3, "moonglb")]
    public sealed class MoonGlbImporter : ScriptedImporter
    {
        const float Tile = 40; // metres of ground per piece of baked rocks
        J j; byte[] bin; int binAt; AssetImportContext ctx;
        readonly List<MoonModel.Use> uses = new List<MoonModel.Use>(); MoonModel.Surface[] surfaces;
        readonly Dictionary<int, Mesh> meshes = new Dictionary<int, Mesh>(); int made;

        public override void OnImportAsset(AssetImportContext context)
        {
            ctx = context; bin = File.ReadAllBytes(ctx.assetPath);
            if (BitConverter.ToUInt32(bin, 0) != 0x46546C67) throw new InvalidDataException(ctx.assetPath + " is not a GLB file. If it is a few lines of text, Git LFS has not fetched it.");
            int json = BitConverter.ToInt32(bin, 12); j = J.Parse(Encoding.UTF8.GetString(bin, 20, json)); binAt = 28 + json;
            ctx.DependsOnBuildTarget();
            Surfaces();
            var root = Node(j["scenes"][0]["nodes"][0].Int, null);
            var model = root.AddComponent<MoonModel>(); model.surfaces = surfaces; model.uses = uses.ToArray();
            ctx.AddObjectToAsset("root", root); ctx.SetMainObject(root);
        }

        // ---------- pictures and surfaces ----------
        void Surfaces()
        {
            var normal = new HashSet<int>(); foreach (var m in j["materials"].Items) if (!m["normalTexture"].IsNull) normal.Add(m["normalTexture"]["index"].Int);
            var tex = new Texture2D[j["textures"].Items.Count];
            for (int i = 0; i < tex.Length; i++)
            {
                var image = j["images"][j["textures"][i]["source"].Int]; var view = j["bufferViews"][image["bufferView"].Int];
                var data = new byte[view["byteLength"].Int]; Array.Copy(bin, binAt + view["byteOffset"].Int, data, 0, data.Length);
                var t = new Texture2D(2, 2, TextureFormat.RGBA32, true, normal.Contains(i)) { name = "Picture" + i, wrapMode = TextureWrapMode.Repeat, anisoLevel = 4, filterMode = FilterMode.Trilinear };
                if (!t.LoadImage(data, false)) throw new InvalidDataException("Picture " + i + " of " + ctx.assetPath + " could not be read");
                bool png = image["mimeType"].Str == "image/png", android = ctx.selectedBuildTarget == BuildTarget.Android;
                if (android) EditorUtility.CompressTexture(t, TextureFormat.ASTC_6x6, UnityEditor.TextureCompressionQuality.Normal);
                else if (t.width % 4 == 0 && t.height % 4 == 0) EditorUtility.CompressTexture(t, png ? TextureFormat.DXT5 : normal.Contains(i) ? TextureFormat.BC7 : TextureFormat.DXT1, UnityEditor.TextureCompressionQuality.Normal);
                t.Apply(false, true); ctx.AddObjectToAsset("picture" + i, t); tex[i] = t;
            }
            surfaces = new MoonModel.Surface[j["materials"].Items.Count];
            for (int i = 0; i < surfaces.Length; i++)
            {
                var m = j["materials"][i]; var p = m["pbrMetallicRoughness"]; string name = m["name"].Str ?? ""; var c = p["baseColorFactor"]; var e = m["emissiveFactor"];
                surfaces[i] = new MoonModel.Surface
                {
                    name = name.Substring(name.LastIndexOf('|') + 1), color = c.IsNull ? Vector4.one : new Vector4(c[0].F, c[1].F, c[2].F, c[3].F), emission = new Vector4(e[0].F, e[1].F, e[2].F, 0),
                    metallic = p["metallicFactor"].Or(1), roughness = p["roughnessFactor"].Or(1),
                    map = p["baseColorTexture"].IsNull ? null : tex[p["baseColorTexture"]["index"].Int], normal = m["normalTexture"].IsNull ? null : tex[m["normalTexture"]["index"].Int],
                    unlit = !m["extensions"]["KHR_materials_unlit"].IsNull, additive = name.Contains("Add|"), toneMapped = name.Contains("Tone|"), lifted = name.Contains("Lift|"),
                    blend = m["alphaMode"].Str == "BLEND", doubleSided = m["doubleSided"].Bool,
                };
            }
        }

        // ---------- numbers ----------
        float[] Floats(int accessor)
        {
            var a = j["accessors"][accessor]; int n = a["type"].Str == "SCALAR" ? 1 : a["type"].Str == "VEC2" ? 2 : a["type"].Str == "VEC3" ? 3 : 4;
            var f = new float[a["count"].Int * n]; Buffer.BlockCopy(bin, binAt + j["bufferViews"][a["bufferView"].Int]["byteOffset"].Int + a["byteOffset"].Int, f, 0, f.Length * 4); return f;
        }
        int[] Whole(int accessor)
        {
            var a = j["accessors"][accessor]; var ix = new int[a["count"].Int]; int at = binAt + j["bufferViews"][a["bufferView"].Int]["byteOffset"].Int + a["byteOffset"].Int; bool wide = a["componentType"].Int == 5125;
            for (int i = 0; i < ix.Length; i++) ix[i] = wide ? BitConverter.ToInt32(bin, at + i * 4) : BitConverter.ToUInt16(bin, at + i * 2); return ix;
        }
        static Vector3[] V3(float[] f) { var v = new Vector3[f.Length / 3]; for (int i = 0; i < v.Length; i++) v[i] = new Vector3(-f[i * 3], f[i * 3 + 1], f[i * 3 + 2]); return v; }
        static Vector3 P(J t) => t.IsNull ? Vector3.zero : new Vector3(-t[0].F, t[1].F, t[2].F);
        static Quaternion Q(J r) => r.IsNull ? Quaternion.identity : new Quaternion(r[0].F, -r[1].F, -r[2].F, r[3].F);

        // ---------- shapes ----------
        sealed class Part { public Vector3[] P, N; public Vector2[] U; public Color[] C; public int[] I; public bool Lines; public int Surface; public List<Vector3[]> MP = new List<Vector3[]>(), MN = new List<Vector3[]>(); }
        List<Part> Parts(int mesh)
        {
            var list = new List<Part>();
            foreach (var pr in j["meshes"][mesh]["primitives"].Items)
            {
                var at = pr["attributes"]; var p = new Part { P = V3(Floats(at["POSITION"].Int)), Surface = pr["material"].Int, Lines = pr["mode"].Or(4) == 3 }; int n = p.P.Length;
                p.N = at["NORMAL"].IsNull ? null : V3(Floats(at["NORMAL"].Int)); p.U = new Vector2[n]; p.C = new Color[n];
                if (!at["TEXCOORD_0"].IsNull) { var u = Floats(at["TEXCOORD_0"].Int); for (int i = 0; i < n; i++) p.U[i] = new Vector2(u[i * 2], 1 - u[i * 2 + 1]); }
                var c = at["COLOR_0"].IsNull ? null : Floats(at["COLOR_0"].Int); for (int i = 0; i < n; i++) p.C[i] = c == null ? Color.white : new Color(c[i * 3], c[i * 3 + 1], c[i * 3 + 2], 1);
                if (pr["indices"].IsNull) { p.I = new int[n]; for (int i = 0; i < n; i++) p.I[i] = i; } else p.I = Whole(pr["indices"].Int);
                if (!p.Lines) for (int i = 0; i + 2 < p.I.Length; i += 3) { int k = p.I[i + 1]; p.I[i + 1] = p.I[i + 2]; p.I[i + 2] = k; }
                foreach (var t in pr["targets"].Items) { p.MP.Add(V3(Floats(t["POSITION"].Int))); p.MN.Add(V3(Floats(t["NORMAL"].Int))); }
                list.Add(p);
            }
            return list;
        }
        static Part Moved(Part p, Matrix4x4 m, Color tint)
        {
            var o = new Part { P = new Vector3[p.P.Length], N = p.N == null ? null : new Vector3[p.P.Length], U = p.U, C = new Color[p.P.Length], I = p.I, Surface = p.Surface, Lines = p.Lines }; var nm = m.inverse.transpose;
            for (int i = 0; i < p.P.Length; i++) { o.P[i] = m.MultiplyPoint3x4(p.P[i]); if (p.N != null) o.N[i] = nm.MultiplyVector(p.N[i]).normalized; o.C[i] = p.C[i] * tint; }
            if (m.determinant < 0) { o.I = (int[])p.I.Clone(); for (int i = 0; i + 2 < o.I.Length; i += 3) { int k = o.I[i + 1]; o.I[i + 1] = o.I[i + 2]; o.I[i + 2] = k; } }
            return o;
        }
        // One Unity mesh, a submesh per surface.
        Mesh Build(List<Part> parts, string name, out int[] used)
        {
            var by = new SortedDictionary<int, List<Part>>(); foreach (var p in parts) { if (!by.TryGetValue(p.Surface, out var l)) by[p.Surface] = l = new List<Part>(); l.Add(p); }
            var P = new List<Vector3>(); var N = new List<Vector3>(); var U = new List<Vector2>(); var C = new List<Color>(); var ix = new List<List<int>>(); var lines = new List<bool>(); used = new int[by.Count]; int s = 0; bool bumps = false; var order = new List<Part>();
            foreach (var kv in by)
            {
                var I = new List<int>();
                foreach (var p in kv.Value) { int at = P.Count; P.AddRange(p.P); N.AddRange(p.N ?? new Vector3[p.P.Length]); U.AddRange(p.U); C.AddRange(p.C); foreach (int i in p.I) I.Add(i + at); order.Add(p); }
                ix.Add(I); lines.Add(kv.Value[0].Lines); bumps |= surfaces[kv.Key].normal != null; used[s++] = kv.Key;
            }
            var m = new Mesh { name = name + "_" + made, indexFormat = P.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.SetVertices(P); m.SetNormals(N); m.SetUVs(0, U); m.SetColors(C); m.subMeshCount = ix.Count; // colours always: the shaders multiply by them
            for (int i = 0; i < ix.Count; i++) m.SetIndices(ix[i], lines[i] ? MeshTopology.LineStrip : MeshTopology.Triangles, i);
            if (bumps) m.RecalculateTangents();
            int poses = parts[0].MP.Count;
            for (int k = 0; k < poses; k++) // the poses of one movement: half way, and all the way
            {
                var dp = new List<Vector3>(); var dn = new List<Vector3>(); foreach (var p in order) { dp.AddRange(p.MP[k]); dn.AddRange(p.MN[k]); }
                m.AddBlendShapeFrame("Curl", 100f * (k + 1) / poses, dp.ToArray(), dn.ToArray(), null);
            }
            m.RecalculateBounds(); if (poses == 0) m.UploadMeshData(false);
            ctx.AddObjectToAsset("mesh" + made++, m); return m;
        }
        readonly Dictionary<int, int[]> meshUses = new Dictionary<int, int[]>();
        void Show(GameObject go, Mesh m, int[] used)
        {
            Renderer r;
            if (m.blendShapeCount > 0) { var s = go.AddComponent<SkinnedMeshRenderer>(); s.sharedMesh = m; s.updateWhenOffscreen = true; r = s; }
            else { go.AddComponent<MeshFilter>().sharedMesh = m; r = go.AddComponent<MeshRenderer>(); }
            r.sharedMaterials = new Material[used.Length]; uses.Add(new MoonModel.Use { renderer = r, surfaces = used });
        }

        // ---------- the tree ----------
        static Matrix4x4 Local(J n) => Matrix4x4.TRS(P(n["translation"]), Q(n["rotation"]), n["scale"].IsNull ? Vector3.one : new Vector3(n["scale"][0].F, n["scale"][1].F, n["scale"][2].F));
        bool Plain(J n) => n["name"].Str == "n" && !n["mesh"].IsNull && n["children"].Items.Count == 0 && n["extensions"].IsNull && j["meshes"][n["mesh"].Int]["weights"].IsNull;

        GameObject Node(int index, Transform parent)
        {
            var n = j["nodes"][index]; var go = new GameObject(n["name"].Str ?? "n"); var t = go.transform;
            if (parent != null) t.SetParent(parent, false);
            t.localPosition = P(n["translation"]); t.localRotation = Q(n["rotation"]); if (!n["scale"].IsNull) t.localScale = new Vector3(n["scale"][0].F, n["scale"][1].F, n["scale"][2].F);
            if (!n["mesh"].IsNull)
            {
                int id = n["mesh"].Int; var inst = n["extensions"]["EXT_mesh_gpu_instancing"]["attributes"];
                if (inst.IsNull)
                {
                    if (!meshes.TryGetValue(id, out var m)) { meshes[id] = m = Build(Parts(id), go.name, out var used); meshUses[id] = used; }
                    Show(go, m, meshUses[id]);
                }
                else Copies(go, Parts(id), inst);
            }
            // Nameless pieces side by side never move against each other: one mesh for all of them.
            var still = new List<Part>(); int lone = -1, count = 0;
            foreach (var c in n["children"].Items) if (Plain(j["nodes"][c.Int])) { lone = c.Int; count++; }
            foreach (var c in n["children"].Items)
            {
                var k = j["nodes"][c.Int];
                if (count > 1 && Plain(k)) foreach (var p in Parts(k["mesh"].Int)) still.Add(Moved(p, Local(k), Color.white)); else Node(c.Int, t);
            }
            if (still.Count > 0) { var g = new GameObject("Still"); g.transform.SetParent(t, false); Show(g, Build(still, go.name, out var used), used); }
            return go;
        }

        // Many copies of one shape: baked into tiles of ground, so that what is behind you is not drawn.
        void Copies(GameObject go, List<Part> parts, J at)
        {
            var T = Floats(at["TRANSLATION"].Int); var R = Floats(at["ROTATION"].Int); var S = Floats(at["SCALE"].Int); var C = Floats(at["_COLOR_0"].Int); var tiles = new SortedDictionary<string, List<Part>>(StringComparer.Ordinal);
            for (int i = 0; i < T.Length / 3; i++)
            {
                var p = new Vector3(-T[i * 3], T[i * 3 + 1], T[i * 3 + 2]); string key = Mathf.FloorToInt(p.x / Tile) + "," + Mathf.FloorToInt(p.z / Tile);
                if (!tiles.TryGetValue(key, out var l)) tiles[key] = l = new List<Part>();
                var m = Matrix4x4.TRS(p, new Quaternion(R[i * 4], -R[i * 4 + 1], -R[i * 4 + 2], R[i * 4 + 3]), new Vector3(S[i * 3], S[i * 3 + 1], S[i * 3 + 2]));
                foreach (var part in parts) l.Add(Moved(part, m, new Color(C[i * 3], C[i * 3 + 1], C[i * 3 + 2], 1)));
            }
            foreach (var kv in tiles) { var g = new GameObject("Tile_" + kv.Key); g.transform.SetParent(go.transform, false); Show(g, Build(kv.Value, go.name, out var used), used); }
        }
    }
}
