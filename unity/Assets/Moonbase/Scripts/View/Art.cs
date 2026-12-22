using System.Collections.Generic;
using UnityEngine;

namespace Moonbase
{
    /// <summary>Seconds since the game started, and lamps that blink in step.</summary>
    public static class Clock
    {
        public static float Now; public static float Dt;
        /// <summary>True for half of the time, changing `hz` times a second.</summary>
        public static bool Blink(float hz) => Mathf.FloorToInt(Now * hz) % 2 == 0;
        static readonly Dictionary<string, float> last = new Dictionary<string, float>();
        /// <summary>True at most once every `gap` seconds for each key.</summary>
        public static bool Once(string key, float gap = 1) { if (last.TryGetValue(key, out float t) && Now - t < gap) return false; last[key] = Now; return true; }
    }

    /// <summary>The pictures: dials, digits, icons, boards and letters, all cut from three sheets (Resources/Sprites, Resources/Data/sprites.json).</summary>
    public static class Art
    {
        public struct Cut { public int Page; public Vector4 St; public float W, H; }
        static readonly Dictionary<string, Cut> cuts = new Dictionary<string, Cut>(); static readonly Dictionary<string, Dictionary<int, float>> widths = new Dictionary<string, Dictionary<int, float>>(); static Texture2D[] pages;
        static readonly int Map = Shader.PropertyToID("_BaseMap"), St = Shader.PropertyToID("_BaseMap_ST");
        public const float Em = 44;

        static void Load()
        {
            if (pages != null) return; var j = J.Parse(Resources.Load<TextAsset>("Data/sprites").text); int n = 0;
            foreach (var kv in j["sprites"].Keys) { var a = kv.Value; cuts[kv.Key] = new Cut { Page = a[0].Int, St = new Vector4(a[3].F, a[4].F, a[1].F, a[2].F), W = a[5].F, H = a[6].F }; n = Mathf.Max(n, a[0].Int + 1); }
            foreach (var f in j["fonts"].Keys) { var w = widths[f.Key] = new Dictionary<int, float>(); foreach (var kv in f.Value["adv"].Keys) w[int.Parse(kv.Key)] = kv.Value.F; }
            pages = new Texture2D[n]; for (int i = 0; i < n; i++) pages[i] = Resources.Load<Texture2D>("Sprites/sheet" + i);
        }
        public static Texture2D Sheet(int page) { Load(); return pages[page]; }
        public static bool Has(string name) { Load(); return cuts.ContainsKey(name); }
        public static Cut Get(string name) { Load(); if (cuts.TryGetValue(name, out var c)) return c; throw new KeyNotFoundException("no picture called " + name); }
        /// <summary>Show this picture on a material.</summary>
        public static void Aim(Material m, string name) { var c = Get(name); m.SetTexture(Map, pages[c.Page]); m.SetVector(St, c.St); }
        public static Material Mat(string name, int blend = 0, bool over = false) { var m = Look.Flat(Color.white, null, blend, false, over); Aim(m, name); return m; }
        public static float Width(string font, string text, float size) { Load(); float w = 0; foreach (char ch in text) w += widths[font].TryGetValue(ch, out float a) ? a : Em * 0.6f; return w * size / Em; }
    }

    /// <summary>
    /// A flat instrument face, put together from pictures: positions are pixels from its top left corner, as the web page's canvas
    /// has them. Later things cover earlier ones.
    /// </summary>
    public sealed class Face
    {
        readonly float w, h, s; readonly bool over; readonly Mesh mesh; readonly MeshRenderer r; public readonly Transform T; readonly int queue;
        readonly List<Vector3> v = new List<Vector3>(); readonly List<Vector2> uv = new List<Vector2>(); readonly List<Color> c = new List<Color>(); readonly List<List<int>> runs = new List<List<int>>(); readonly List<int> page = new List<int>(); readonly List<Material> mats = new List<Material>(); Material[] shown = new Material[0];
        public Face(string name, Transform parent, float w, float h, float metres, Vector3 at = default, bool over = false)
        {
            this.w = w; this.h = h; this.over = over; s = metres / w; queue = over ? 3600 : 3010; mesh = new Mesh { name = name }; mesh.MarkDynamic(); r = Look.Shape(name, mesh, null, parent, at); T = r.transform;
        }
        public Face Clear() { v.Clear(); uv.Clear(); c.Clear(); runs.Clear(); page.Clear(); return this; }

        void Quad(int pg, float x, float y, float l, float t, float qw, float qh, float rot, Vector4 st, Color tint)
        {
            if (page.Count == 0 || page[page.Count - 1] != pg) { page.Add(pg); runs.Add(new List<int>()); }
            float cs = Mathf.Cos(rot), sn = Mathf.Sin(rot); int n = v.Count; var lin = tint.linear; lin.a = tint.a;
            for (int k = 0; k < 4; k++)
            {
                float u = k == 1 || k == 2 ? 1 : 0, d = k >= 2 ? 1 : 0, px = l + u * qw, py = t + d * qh; // the corners, clockwise from the top left
                v.Add(new Vector3(-(x + px * cs - py * sn - w / 2) * s, -(y + px * sn + py * cs - h / 2) * s, 0)); uv.Add(new Vector2(st.z + u * st.x, st.w + (1 - d) * st.y)); c.Add(lin);
            }
            runs[runs.Count - 1].AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 });
        }
        /// <summary>A picture with its middle (or its own spot hx, hy) at x, y.</summary>
        public Face Pic(string name, float x, float y, float scale = 1, float rot = 0, Color? tint = null, float hx = -1, float hy = -1)
        {
            var k = Art.Get(name); if (hx < 0) { hx = k.W / 2; hy = k.H / 2; } Quad(k.Page, x, y, -hx * scale, -hy * scale, k.W * scale, k.H * scale, rot, k.St, tint ?? Color.white); return this;
        }
        public Face Box(float x, float y, float bw, float bh, Color tint, float rot = 0) { var k = Art.Get("white"); var st = new Vector4(0, 0, k.St.z + k.St.x / 2, k.St.w + k.St.y / 2); Quad(k.Page, x, y, -bw / 2, -bh / 2, bw, bh, rot, st, tint); return this; }
        /// <summary>A line of text. align: 0 from the left, 0.5 centred.</summary>
        public Face Text(string font, string text, float x, float y, float size, Color tint, float align = 0.5f, float rot = 0)
        {
            float k = size / Art.Em, at = -Art.Width(font, text, size) * align, cs = Mathf.Cos(rot), sn = Mathf.Sin(rot);
            foreach (char ch in text)
            {
                string g = font + ":" + (int)ch; if (Art.Has(g)) { var q = Art.Get(g); Quad(q.Page, x, y, at - 4 * k, -30 * k, q.W * k, q.H * k, rot, q.St, tint); }
                at += Art.Width(font, ch.ToString(), size);
            }
            return this;
        }
        /// <summary>Digits on Nixie tubes; the middle of the first at x.</summary>
        public Face Nixie(string digits, float x, float y, float size, float step) { for (int i = 0; i < digits.Length; i++) Pic(digits[i] >= '0' && digits[i] <= '9' ? "nixie-" + digits[i] : "nixie-off", x + i * step, y, size / 108); return this; }

        public void Apply()
        {
            mesh.Clear(); mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetColors(c); mesh.subMeshCount = runs.Count; for (int i = 0; i < runs.Count; i++) mesh.SetTriangles(runs[i], i); mesh.RecalculateBounds();
            for (int i = 0; i < runs.Count; i++) { if (i == mats.Count) { var m = Look.Flat(Color.white, null, 1, false, over); m.renderQueue = queue + i; mats.Add(m); } mats[i].SetTexture("_BaseMap", Art.Sheet(page[i])); }
            if (shown.Length != runs.Count) shown = mats.GetRange(0, runs.Count).ToArray(); r.sharedMaterials = shown;
        }
    }

    /// <summary>A small picture that turns to face you: a hint over a fixture, a hand by something you can grab.</summary>
    public sealed class Badge
    {
        public readonly Transform T; readonly Material m; string now;
        public Badge(string name, Transform parent, string first) { m = Art.Mat(first, 1, true); m.renderQueue = 3550; now = first; T = Look.Shape(name, Look.Card(), m, parent).transform; T.gameObject.layer = Look.LayerNear; T.gameObject.SetActive(false); }
        public void Hide() { if (T.gameObject.activeSelf) T.gameObject.SetActive(false); }
        public void Show(string picture, Vector3 at, Vector3 eye, float width)
        {
            if (picture != now) Art.Aim(m, now = picture); var c = Art.Get(picture); if (!T.gameObject.activeSelf) T.gameObject.SetActive(true);
            T.position = at; T.localScale = new Vector3(width, width * c.H / c.W, 1); Look.Face(T, eye);
        }
    }
}
