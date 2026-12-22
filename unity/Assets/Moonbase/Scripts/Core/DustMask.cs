using System;
using System.Collections.Generic;

namespace Moonbase
{
    /// <summary>The dust on one solar panel: a mask the brush wipes a streaky path through (client/dust.js). x runs right and y up, in metres from the middle of the face.</summary>
    public sealed class DustMask
    {
        public const float W = 2.16f, H = 1.26f; public const int MW = 256, MH = 150, Cols = 3, Rows = 2;
        const float Px = MW / W, CellW = W / Cols, CellH = H / Rows, Swept = 0.12f, Left = 0.35f, Slump = 2.5f; public const float Brush = 0.1f;
        const int Tufts = 9;
        readonly float[] fresh = new float[MW * MH], amount = new float[MW * MH], swept = new float[Cols * Rows], slide = new float[Cols * Rows], tuft = new float[Tufts];
        readonly bool[] server = new bool[Cols * Rows]; readonly Random rnd;
        public bool Dirty { get; private set; } = true; public bool Dusty { get; private set; } public float Fallen;

        public DustMask(int n)
        {
            rnd = new Random(n);
            var clumps = Noise(91 + n * 17, 14, 8); var drifts = Noise(7 + n * 31, 4, 3); var grain = Noise(301 + n, 64, 38);
            for (int y = 0; y < MH; y++) for (int x = 0; x < MW; x++)
                {
                    float u = x / (float)MW, v = y / (float)MH; // v is 0 at the top edge: dust settles low
                    float a = 0.58f + 0.3f * v + 0.22f * (clumps(u, v) - 0.5f) + 0.3f * Smooth(0.55f, 0.85f, drifts(u, v)) + 0.12f * (grain(u, v) - 0.5f) + 0.25f * Smooth(0.86f, 1, v);
                    fresh[y * MW + x] = Math.Max(0.35f, Math.Min(1, a));
                }
            for (int i = 0; i < Tufts; i++) tuft[i] = 0.4f + 0.6f * (float)Math.Abs(Math.Sin(i * 12.9898 + 4.1));
        }
        static float Smooth(float a, float b, float x) { float t = Math.Max(0, Math.Min(1, (x - a) / (b - a))); return t * t * (3 - 2 * t); }
        static Func<float, float, float> Noise(int seed, int gw, int gh)
        {
            uint s = (uint)seed; var g = new float[(gw + 1) * (gh + 1)];
            for (int i = 0; i < g.Length; i++) { s = unchecked(s * 1664525 + 1013904223); g[i] = s / 4294967296f; }
            return (u, v) =>
            {
                float x = u * gw, y = v * gh; int i = Math.Min(gw - 1, (int)x), j = Math.Min(gh - 1, (int)y); float fx = Smooth(0, 1, x - i), fy = Smooth(0, 1, y - j); int w = gw + 1;
                float a = g[j * w + i] + (g[j * w + i + 1] - g[j * w + i]) * fx, b = g[(j + 1) * w + i] + (g[(j + 1) * w + i + 1] - g[(j + 1) * w + i]) * fx; return a + (b - a) * fy;
            };
        }
        static void Rect(int cell, out int x0, out int x1, out int y0, out int y1)
        {
            int c = cell % Cols, r = cell / Cols;
            x0 = (int)Math.Round(c * CellW * Px); x1 = (int)Math.Round((c + 1) * CellW * Px); y0 = (int)Math.Round(r * CellH * Px); y1 = Math.Min(MH, (int)Math.Round((r + 1) * CellH * Px));
        }

        /// <summary>The server's word on this panel's six cells (null: no dust anywhere).</summary>
        public void Apply(bool[] dust, int first)
        {
            Dusty = false;
            for (int c = 0; c < Cols * Rows; c++)
            {
                bool now = dust != null && first + c < dust.Length && dust[first + c]; Dusty |= now;
                if (now && !server[c]) // dust settled: a fresh layer
                {
                    Rect(c, out int x0, out int x1, out int y0, out int y1);
                    for (int y = y0; y < y1; y++) Array.Copy(fresh, y * MW + x0, amount, y * MW + x0, x1 - x0);
                    swept[c] = 0; slide[c] = 0; Dirty = true;
                }
                if (!now && server[c]) slide[c] = Slump; // brushed: what is left slumps down and off
                server[c] = now;
            }
        }

        /// <summary>The bristles moved from a to b over dt seconds. Returns the cell brushed enough to count, or -1. `removed`: how much came off, in square metres.</summary>
        public int Stroke(float ax, float ay, float bx, float by, float dt, out float removed)
        {
            removed = 0; float len = (float)Math.Sqrt((bx - ax) * (bx - ax) + (by - ay) * (by - ay)); if (len < 0.002f) return -1;
            float speed = len / Math.Max(dt, 1 / 120f), strength = Math.Max(0.5f, Math.Min(0.92f, 1.05f - speed * 0.22f));
            float x0 = (ax + W / 2) * Px, y0 = (H / 2 - ay) * Px, x1 = (bx + W / 2) * Px, y1 = (H / 2 - by) * Px, half = Brush * Px, lp = len * Px, ux = (x1 - x0) / lp, uy = (y1 - y0) / lp;
            int xa = Math.Max(0, (int)(Math.Min(x0, x1) - half)), xb = Math.Min(MW - 1, (int)Math.Ceiling(Math.Max(x0, x1) + half)), ya = Math.Max(0, (int)(Math.Min(y0, y1) - half)), yb = Math.Min(MH - 1, (int)Math.Ceiling(Math.Max(y0, y1) + half));
            for (int y = ya; y <= yb; y++) for (int x = xa; x <= xb; x++)
                {
                    float px = x + 0.5f - x0, py = y + 0.5f - y0, along = px * ux + py * uy, across = -px * uy + py * ux;
                    if (along < 0 || along >= lp || Math.Abs(across) > half) continue;
                    int i = y * MW + x; float was = amount[i]; if (was <= 0) continue;
                    float now = was * (1 - strength * tuft[Math.Min(Tufts - 1, (int)((across + half) / (2 * half) * Tufts))] * (1 - Smooth(0.72f, 1, Math.Abs(across) / half)));
                    amount[i] = now < 0.02f ? 0 : now; removed += was - amount[i];
                }
            if (removed > 0) Dirty = true;
            removed /= Px * Px;
            int cell = CellAt((ax + bx) / 2, (ay + by) / 2); if (cell < 0) return -1;
            swept[cell] += len;
            return server[cell] && (swept[cell] >= Swept || CellLeft(cell) < Left) ? cell : -1;
        }
        static int CellAt(float x, float y) { int c = (int)Math.Floor((x + W / 2) / CellW), r = (int)Math.Floor((H / 2 - y) / CellH); return c >= 0 && c < Cols && r >= 0 && r < Rows ? r * Cols + c : -1; }
        public static void Centre(int cell, out float x, out float y) { x = (cell % Cols - (Cols - 1) / 2f) * CellW; y = ((Rows - 1) / 2f - cell / Cols) * CellH; }
        public float CellLeft(int cell)
        {
            Rect(cell, out int x0, out int x1, out int y0, out int y1); float sum = 0; int n = 0;
            for (int y = y0; y < y1; y += 2) for (int x = x0; x < x1; x += 2) { sum += amount[y * MW + x]; n++; }
            return n > 0 ? sum / n : 0;
        }

        /// <summary>Let brushed cells slump. `spill` gets the x, y of each grain that pours over an edge.</summary>
        public void Step(float dt, List<float[]> spill)
        {
            for (int c = 0; c < Cols * Rows; c++)
            {
                if (slide[c] <= 0) continue;
                slide[c] = Math.Max(0, slide[c] - dt); Rect(c, out int x0, out int x1, out int y0, out int y1);
                int shift = rnd.NextDouble() < dt * 24 ? 1 : 0; float keep = slide[c] <= 0 ? 0 : (float)Math.Exp(-dt * (slide[c] < 0.5f ? 7 : 0.9f)), over = 0;
                for (int x = x0; x < x1; x++)
                {
                    over += amount[(y1 - 1) * MW + x];
                    for (int y = y1 - 1; y >= y0; y--) amount[y * MW + x] = (y - shift >= y0 ? amount[(y - shift) * MW + x] : 0) * keep;
                }
                Dirty = true; Fallen += over / (MW * MH);
                int n = Math.Min(2, (int)Math.Round(over / (x1 - x0) * 3 * shift));
                for (int k = 0; k < n; k++) spill?.Add(new[] { -W / 2 + (c % Cols + (float)rnd.NextDouble()) * CellW, H / 2 - (c / Cols + 1) * CellH });
            }
        }

        /// <summary>The mask as bytes, bottom row first (as Unity stores a texture). Returns false if there is no dust left to draw.</summary>
        public bool Write(byte[] into)
        {
            Dirty = false; bool any = false;
            for (int y = 0; y < MH; y++) for (int x = 0; x < MW; x++) { float a = amount[y * MW + x]; any |= a > 0; into[(MH - 1 - y) * MW + x] = (byte)(Math.Min(1, a * 1.15f) * 255); }
            return any;
        }
    }
}
