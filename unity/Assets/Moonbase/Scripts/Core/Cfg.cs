using System;
using System.Collections.Generic;

namespace Moonbase
{
    /// <summary>
    /// The game's numbers, read from Resources/Data/game.json. That file is exported from client/shared/config.js, so
    /// the headset and the server work from the same values. Positions here are the server's; Place.cs turns them into Unity's.
    /// </summary>
    public static class Cfg
    {
        public struct Spot { public float X, Y, Z, Ry; public Spot(J j) { X = j["x"].F; Y = j["y"].F; Z = j["z"].F; Ry = j["ry"].F; } }
        public struct Circle { public float X, Z, R; }
        public struct Crack { public float[][] Pts; public float[] Normal, Centre; }
        public struct Panel { public float[] P, Q; }
        public sealed class Door { public string Id; public Spot Out, Hall; }

        public static J C, Places;
        public static float Round, MeteorGrace, CrouchHeight, CoverRadius, Bounds, HabRadius, HopRecharge, MountReach, DrillReach, WaypointReach;
        public static int Manifest;
        public static float Dwell, CloseT, RepressT, OpenT, AbortT, DarkMs, RampMs, RestrikeMs;
        public static float ChamberW, ChamberD, ChamberH, DoorHw, DoorHh, PortY, PortR, Outset;
        public static readonly List<Door> Doors = new List<Door>();
        public static Spot Spawn, WindowHall, WindowOut, Port;
        public static readonly Dictionary<string, Spot> ToolHomes = new Dictionary<string, Spot>();
        public static readonly Dictionary<string, float> Mass = new Dictionary<string, float>();
        public static float[] Sun, Earth; public static string[] Looks; public static Crack[] Cracks; public static Panel[] Panels;
        public static float PlateX, PlateY, PlateZ, PlateHw, PlateHd;

        public static void Load(string json, byte[] heights)
        {
            var j = J.Parse(json); C = j["cfg"]; Places = j["places"];
            Round = C["roundSeconds"].F; MeteorGrace = C["meteorGraceSeconds"].F; CrouchHeight = C["crouchHeight"].F; CoverRadius = C["roverCoverRadius"].F;
            Bounds = C["bounds"].F; HabRadius = C["habRadius"].F; HopRecharge = C["teleportRecharge"].F; MountReach = C["ride"]["mountReach"].F;
            DrillReach = C["drill"]["reach"].F; WaypointReach = C["waypoint"]["reach"].F; Manifest = C["sample"]["manifest"].Int;
            var a = C["airlock"]; Dwell = a["dwell"].F; CloseT = a["close"].F; RepressT = a["repress"].F; OpenT = a["open"].F; AbortT = a["abort"].F;
            var p = C["power"]; DarkMs = p["darkMs"].F; RampMs = p["rampMs"].F; RestrikeMs = p["restrikeMs"].F;
            var c = j["chamber"]; ChamberW = c["width"].F; ChamberD = c["depth"].F; ChamberH = c["height"].F; DoorHw = c["door"]["hw"].F; DoorHh = c["door"]["hh"].F;
            PortY = c["port"]["y"].F; PortR = c["port"]["r"].F; Outset = c["outset"].F;
            Doors.Clear(); foreach (var kv in Places["doors"].Keys) Doors.Add(new Door { Id = kv.Key, Out = new Spot(kv.Value), Hall = new Spot(kv.Value["hall"]) });
            Spawn = new Spot(C["spawn"]); WindowHall = new Spot(Places["window"]["hall"]); WindowOut = new Spot(Places["window"]["out"]); Port = new Spot(Places["port"]);
            ToolHomes.Clear(); foreach (var kv in Places["toolHomes"].Keys) ToolHomes[kv.Key] = new Spot(kv.Value);
            Mass.Clear(); foreach (var kv in j["tools"].Keys) Mass[kv.Key] = kv.Value["mass"].F;
            Sun = Floats(j["sun"]); Earth = Floats(j["earth"]);
            Looks = new string[j["looks"].Items.Count]; for (int i = 0; i < Looks.Length; i++) Looks[i] = j["looks"][i].Str;
            Cracks = new Crack[j["cracks"].Items.Count];
            for (int i = 0; i < Cracks.Length; i++)
            {
                var k = j["cracks"][i]; var pts = new float[k["pts"].Items.Count][]; for (int n = 0; n < pts.Length; n++) pts[n] = Floats(k["pts"][n]);
                Cracks[i] = new Crack { Pts = pts, Normal = Floats(k["normal"]), Centre = Floats(k["centre"]) };
            }
            Panels = new Panel[j["panels"].Items.Count]; for (int i = 0; i < Panels.Length; i++) Panels[i] = new Panel { P = Floats(j["panels"][i]["p"]), Q = Floats(j["panels"][i]["q"]) };
            var pl = j["hauler"]["plate"]; PlateX = pl["x"].F; PlateY = pl["y"].F; PlateZ = pl["z"].F; PlateHw = pl["hw"].F; PlateHd = pl["hd"].F;
            Field.Load(j["solid"], j["lattice"], heights);
        }
        static float[] Floats(J a) { var f = new float[a.Items.Count]; for (int i = 0; i < f.Length; i++) f[i] = a[i].F; return f; }
        public static Door DoorOf(string id) { foreach (var d in Doors) if (d.Id == id) return d; return Doors[0]; }
    }

    /// <summary>The ground outside and what stands on it (client/shared/field.js, the lattice in client/world.js). Server coordinates.</summary>
    public static class Field
    {
        public static float Half, Step; public static int N; public static float[] Lattice;
        public static readonly List<Cfg.Circle> Solid = new List<Cfg.Circle>();
        static readonly float[][] Modules = { new[] { 2.2f, 7.6f, 1.45f }, new[] { -4.6f, -2.2f, 1.35f } }; // the habitat's two side modules: x0, x1, half depth

        public static void Load(J solid, J lattice, byte[] heights)
        {
            Solid.Clear(); foreach (var s in solid.Items) Solid.Add(new Cfg.Circle { X = s["x"].F, Z = s["z"].F, R = s["r"].F });
            Half = lattice["IN"].F; Step = lattice["STEP"].F; N = lattice["NI"].Int;
            Lattice = new float[(N + 1) * (N + 1)]; Buffer.BlockCopy(heights, 0, Lattice, 0, Lattice.Length * 4);
        }

        /// <summary>The height of the ground as drawn: the lattice, read triangle for triangle.</summary>
        public static float Height(float x, float z)
        {
            float u = Math.Max(0, Math.Min(N - 0.0001f, (x + Half) / Step)), v = Math.Max(0, Math.Min(N - 0.0001f, (z + Half) / Step));
            int i = (int)u, j = (int)v, w = N + 1; float fx = u - i, fz = v - j;
            float ha = Lattice[j * w + i], hd = Lattice[j * w + i + 1], hb = Lattice[(j + 1) * w + i], hc = Lattice[(j + 1) * w + i + 1];
            return fx + fz <= 1 ? ha + (hd - ha) * fx + (hb - ha) * fz : hc + (hb - hc) * (1 - fx) + (hd - hc) * (1 - fz);
        }

        /// <summary>Move (x, z) out of the boulders and landmarks. True if it moved.</summary>
        public static bool PushOut(ref float x, ref float z, float r)
        {
            bool hit = false;
            foreach (var o in Solid)
            {
                float dx = x - o.X, dz = z - o.Z, min = o.R + r, d2 = dx * dx + dz * dz;
                if (d2 >= min * min) continue;
                hit = true; float d = (float)Math.Sqrt(d2);
                if (d > 1e-6f) { x = o.X + dx / d * min; z = o.Z + dz / d * min; } else x = o.X + min;
            }
            return hit;
        }

        /// <summary>Is (x, z) in one of the habitat's side modules? Then the shortest step back out.</summary>
        public static bool InModule(float x, float z, out float dx, out float dz)
        {
            const float pad = 0.3f; dx = dz = 0;
            foreach (var m in Modules)
            {
                if (x < m[0] - pad || x > m[1] + pad || Math.Abs(z) > m[2] + pad) continue;
                float a = m[0] - pad - x, b = m[1] + pad - x, c = (z < 0 ? -1 : 1) * (m[2] + pad) - z;
                if (Math.Abs(c) <= Math.Abs(a) && Math.Abs(c) <= Math.Abs(b)) dz = c; else dx = Math.Abs(a) < Math.Abs(b) ? a : b;
                return true;
            }
            return false;
        }

        /// <summary>Can someone stand here (a teleport's landing spot)?</summary>
        public static bool Standable(float x, float z)
        {
            float r = (float)Math.Sqrt(x * x + z * z);
            if (r > Cfg.Bounds - 1 || r < Cfg.HabRadius + 0.3f || InModule(x, z, out _, out _)) return false;
            foreach (var s in Solid) { float dx = x - s.X, dz = z - s.Z, k = s.R + 0.3f; if (dx * dx + dz * dz < k * k) return false; }
            return true;
        }
    }

    /// <summary>The hall inside (client/interior.js), in room coordinates: where a head may be.</summary>
    public static class Room
    {
        public const float OriginX = 500, Height = 3.2f, Body = 0.3f, Eps = 1e-5f;
        public const float X0 = -3.5f, X1 = 3.5f, Z0 = -12, Z1 = 0, CX0 = 1.5f, CZ0 = -15; // the hall, and the corridor stub off its north end
        /// <summary>x0, x1, z0, z1, top: benches, lockers, the life support stack, the port, the spares stand.</summary>
        public static readonly float[][] Solids =
        {
            new[] { -2f, 1.5f, -4.9f, -4f, 0.96f }, new[] { -2f, -1.1f, -6.5f, -4.9f, 0.96f }, new[] { 2.9f, 3.5f, -3.05f, -0.95f, 2.06f }, new[] { 2.9f, 3.5f, -0.95f, -0.05f, 1.85f },
            new[] { -3.5f, -1.95f, -12f, -10.25f, 1.78f }, new[] { 3.1f, 3.5f, -4.85f, -4.35f, 1.08f }, new[] { -1.6f, 1.3f, -12f, -11.7f, 0.6f },
        };
        /// <summary>x0, x1, z0, z1, bottom, top: the wall rack and the top of the spares stand.</summary>
        public static readonly float[][] Shelves = { new[] { -3.5f, -3.12f, -6.85f, -5.15f, 1.06f, 1.1f }, new[] { -1.6f, 1.3f, -12f, -11.1f, 0.56f, 0.6f } };

        static bool InRoom(float x, float z) => x <= X1 - Body + Eps && z <= Z1 - Body + Eps && ((x >= X0 + Body - Eps && z >= Z0 + Body - Eps) || (x >= CX0 + Body - Eps && z >= CZ0 + Body - Eps));
        static bool InSolid(float x, float z) { foreach (var s in Solids) if (x > s[0] - Body + Eps && x < s[1] + Body - Eps && z > s[2] - Body + Eps && z < s[3] + Body - Eps) return true; return false; }
        public static bool Walkable(float x, float z) => InRoom(x, z) && !InSolid(x, z);
        static float Cl(float v, float a, float b) => Math.Max(a, Math.Min(b, v));

        /// <summary>The nearest allowed spot: inside the walls, outside the furniture.</summary>
        public static void Clamp(ref float x, ref float z)
        {
            float hx = Cl(x, X0 + Body, X1 - Body), hz = Cl(z, Z0 + Body, Z1 - Body), cx = Cl(x, CX0 + Body, X1 - Body), cz = Cl(z, CZ0 + Body, Z0 + Body);
            float dh = (hx - x) * (hx - x) + (hz - z) * (hz - z), dc = (cx - x) * (cx - x) + (cz - z) * (cz - z);
            if (dh <= dc) { x = hx; z = hz; } else { x = cx; z = cz; }
            foreach (var s in Solids)
            {
                float l = s[0] - Body, r = s[1] + Body, n = s[2] - Body, f = s[3] + Body;
                if (x - l <= Eps || r - x <= Eps || z - n <= Eps || f - z <= Eps) continue;
                float bestD = float.MaxValue, bx = x, bz = z; int bestRank = 9;
                for (int k = 0; k < 4; k++) // out through the nearest face that does not lead into a wall
                {
                    float px = k == 0 ? l : k == 1 ? r : x, pz = k == 2 ? n : k == 3 ? f : z, d = Math.Abs(px - x) + Math.Abs(pz - z);
                    int rank = !InRoom(px, pz) ? 2 : InSolid(px, pz) ? 1 : 0;
                    if (rank < bestRank || (rank == bestRank && d < bestD)) { bestRank = rank; bestD = d; bx = px; bz = pz; }
                }
                x = bx; z = bz;
            }
        }
    }
}
