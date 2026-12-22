using System.Collections.Generic;
using UnityEngine;

namespace Moonbase
{
    /// <summary>The room inside: its lights when the battery dies, the sample port, the rack, and everything that can come loose (client/interior.js, client/damage.js).</summary>
    public sealed class Hall
    {
        enum Phase { Main, Fail, Dark, Backup, Restore }
        sealed class Piece { public Transform T; public int Why; public bool Wall; public float D, H; public Vector3 Home, In; public Quaternion Rest; public int State; public float Y, Out, Vy, Th, W, Back, Y0, Out0, Th0; public bool Landed; } // State: 0 in place, 1 falling, 2 down, 3 going back
        sealed class Cable { public int Why; public Vector3[] Rest, P, Was; public Transform[] Seg; public Transform End; public float Len, R, Back, Next; public int State; public bool Sparks; }

        readonly App app; public readonly Transform Root, Port; public Vector3 Mouth => Port.TransformPoint(0, 1.06f, 0.02f); public bool Lost => phase != Phase.Main;
        Phase phase; float t, alert; int struck; bool outage; float backup; readonly float[] rows = { 1, 1, 1, 1 }; readonly int[] order = { 0, 1, 2, 3 }; static readonly float[] RowZ = { -1.5f, -4.2f, -6.9f, -9.6f };
        readonly Material[] roof = new Material[8], red = new Material[6]; readonly Material beacon, life, bus, portLamp; readonly Transform lid, vent; readonly Transform[] rack; readonly List<Piece> pieces = new List<Piece>(); readonly List<Cable> cables = new List<Cable>(); readonly bool[] broken = new bool[3]; readonly Specks sparks, vapour; int assay; float flash = -9; bool good; string count = "";
        public float Main { get { float m = 0; foreach (float r in rows) m += r; return m / 4; } } public float Backup => backup;

        public Hall(App app)
        {
            this.app = app; Root = MoonModel.Make("Hall", null, Look.LayerHall); Root.position = new Vector3(0, Place.HallY, 0);
            for (int i = 0; i < 8; i++) roof[i] = Look.Own(Look.Get(Root, "Roof_" + i)); for (int i = 0; i < 6; i++) red[i] = Look.Own(Look.Get(Root, "Backup_" + i)); beacon = Look.Own(Look.Get(Root, "Beacon_Power")); System.Array.Sort(order, (a, b) => Mathf.Abs(RowZ[a] + 7.7f).CompareTo(Mathf.Abs(RowZ[b] + 7.7f)));
            life = Art.Mat("life-main"); var l = Look.Shape("Screen_Life", Look.Card(), life, Root, Place.V(-2.945f, 1.25f, -10.75f)).transform; l.localRotation = Place.Yaw(Mathf.PI / 2); l.localScale = new Vector3(0.5f, 0.5f, 1);
            bus = Art.Mat("bus-main"); var b = Look.Shape("Screen_Bus", Look.Card(), bus, Root, Place.V(3.415f, 1.6f, -10.3f)).transform; b.localRotation = Place.Yaw(-Mathf.PI / 2); b.localScale = new Vector3(1.1f, 0.6f, 1);
            Port = Look.Get(Root, "Port_Sample"); lid = Look.Get(Port, "Hinge_Lid"); portLamp = Look.Own(Look.Get(Port, "Lamp_Port")); counterFace = new Face("Counter_Port", Port, 256, 96, 0.34f, Place.V(-0.05f, 1.56f, -0.135f));
            rack = new Transform[Cfg.Manifest + 2]; for (int n = 0; n < rack.Length; n++) { var c = rack[n] = Object.Instantiate(app.Kit.Canister.gameObject, Root).transform; c.name = "Rack_Canister_" + n; c.localPosition = Place.V(1 - n % 3 * 0.14f, 0.96f, -4.72f + n / 3 * 0.14f); c.localRotation = Quaternion.identity; c.gameObject.SetActive(false); }
            sparks = new Specks("Sparks", Root, Look.LayerHall, 120, 1.5f, 1, true); vapour = new Specks("Vapour", Root, Look.LayerHall, 80, 0, 3, false); vent = Look.Get(Root, "Cavity_1");
            Slab("Break_0", 0, false, 0.9f); Slab("Break_1", 1, true, 1.5f); Slab("Break_2", 2, false, 0.9f);
            Run(0, new Vector3(-3.33f, 2.6f, -5), new Vector3(-3.33f, 2.6f, -7.25f), 12, 1.15f, 0.018f, true); Run(2, new Vector3(0.9f, 2.26f, -5.35f), new Vector3(1.4f, 2.28f, -5.5f), 9, 2.6f, 0.022f, false); Lights();
        }
        readonly Face counterFace;

        void Slab(string name, int why, bool wall, float size) { var t = Look.Get(Root, name); pieces.Add(new Piece { T = t, Why = why, Wall = wall, D = size, H = size, Home = t.localPosition, Y = t.localPosition.y, Rest = t.localRotation, In = t.localRotation * Vector3.forward }); }
        void Run(int why, Vector3 a, Vector3 b, int n, float slack, float r, bool sparks)
        {
            a.x = -a.x; b.x = -b.x; var c = new Cable { Why = why, Rest = new Vector3[n], P = new Vector3[n], Was = new Vector3[n], Seg = new Transform[n - 1], Len = Vector3.Distance(a, b) / (n - 1) * slack, R = r, Sparks = sparks }; var skin = Look.Paint(Look.ConsoleDeep, 0.8f, 0); var root = Look.Node("Cable_" + why, Root);
            for (int i = 0; i < n; i++) c.Rest[i] = c.P[i] = c.Was[i] = Vector3.Lerp(a, b, i / (n - 1f)); for (int i = 0; i < n - 1; i++) c.Seg[i] = Look.Shape("Seg", Look.Pipe(), skin, root).transform; c.End = Look.Shape("End", Look.Lathe("CableEnd", new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) }, 8), Look.Paint(Look.Hex(0xb87333), 0.4f, 0.8f), root).transform; cables.Add(c); Draw(c);
        }

        public void Update(float dt)
        {
            var w = app.Running ? app.State.World : null; Power(w != null && w.Dark, dt); Damage(w, dt); PortStep(w, dt); int banked = w?.PortBanked ?? 0; for (int n = 0; n < rack.Length; n++) if (rack[n].gameObject.activeSelf != n < banked) rack[n].gameObject.SetActive(n < banked);
        }

        // ---------- the lights ----------
        void Power(bool isOut, float dt)
        {
            if (isOut != outage) { outage = isOut; t = 0; Art.Aim(life, isOut ? "life-dark" : "life-main"); Art.Aim(bus, isOut ? "bus-dark" : "bus-main"); if (isOut) { phase = Phase.Fail; Noise("powerdown"); } else { phase = Phase.Restore; struck = 0; for (int i = 0; i < 4; i++) rows[i] = 0; Noise("breaker"); } }
            t += dt * 1000;
            switch (phase)
            {
                case Phase.Fail: float lv = t < 80 ? 0 : t < 160 ? 0.6f : t < 240 ? 0 : t < 320 ? 0.3f : 0; for (int i = 0; i < 4; i++) rows[i] = lv; backup = 0; if (t >= 320) phase = Phase.Dark; break; // two flickers, then nothing
                case Phase.Dark: if (t >= Cfg.DarkMs) { phase = Phase.Backup; alert = t + 900; Noise("relay"); } break;
                case Phase.Backup: backup = 0.3f + 0.7f * Mathf.Min(1, (t - Cfg.DarkMs) / Cfg.RampMs); if (t >= alert) { alert = t + 3000; Noise("alert"); } break;
                case Phase.Restore: while (struck < 4 && t >= struck * Cfg.RestrikeMs) { rows[order[struck++]] = 1; Noise("restrike"); } if (t >= 1000 && struck == 4) { backup = 0; phase = Phase.Main; } break;
            }
            Lights();
        }
        void Lights()
        {
            var on = Look.Hex(0xffe8c4); var off = Look.Hex(0x2b2a26); for (int i = 0; i < 8; i++) roof[i].SetVector("_BaseColor", Vector4.Lerp(off.linear, on.linear, rows[i / 2])); for (int i = 0; i < 6; i++) red[i].SetVector("_BaseColor", Vector4.Lerp(Look.RedOff.linear, Look.Red.linear, backup));
            Look.Tint(beacon, backup > 0.2f && Clock.Blink(3) ? Look.Amber : Look.AmberOff);
        }
        void Noise(string kind) { if (app.Rig.InHall) app.Sound.Play(kind); }

        // ---------- the sample port ----------
        void PortStep(GameState.Scene w, float dt)
        {
            if (w != null && w.AssayN != assay) { assay = w.AssayN; if (assay > 0) { flash = Clock.Now; good = w.AssayKind != "dud"; } } else if (w == null) assay = 0;
            float since = Clock.Now - flash, want = since < 1.6f ? 0 : -1.25f, x = lidAt += (want - lidAt) * Mathf.Min(1, dt * 14); lid.localRotation = Place.E(x, 0, 0); // it shuts on what went in, then opens for the next
            Look.Tint(portLamp, since < 3 ? (good ? Look.Green : Look.Amber) : Look.GreenOff); string c = (w?.PortBanked ?? 0) + "/" + (w?.PortWanted ?? 0); if (c == count) return; count = c; string a = (w?.PortBanked ?? 0).ToString(), b = (w?.PortWanted ?? 0).ToString(); if (w == null) a = b = "-";
            counterFace.Clear().Pic("port", 128, 48).Nixie(a, 74, 48, 56, 34).Nixie(b, 182, 48, 56, 34).Apply(); Look.SetLayer(counterFace.T, Look.LayerHall);
        }
        float lidAt = -1.25f;

        // ---------- things that come loose, at lunar gravity ----------
        const float G = 1.62f;
        void Damage(GameState.Scene w, float dt)
        {
            Trip(0, w != null && w.Dark); Trip(1, w?.Hull != null); Trip(2, w?.Meteor != null && w.Meteor > 0.5f); dt = Mathf.Min(dt, 1 / 30f); foreach (var p in pieces) Step(p, dt); foreach (var c in cables) Step(c, dt);
            if (broken[1] && pieces[1].State != 0 && Random.value < dt * 30) { var at = vent.TransformPoint(Place.V(0.43f, 0.32f, 0.06f)); var c = Look.Hex(0xcfc8b8); c.a = 0.3f; vapour.Emit(at, Place.V(0.84f, 0.3f, -1.12f) + Random.insideUnitSphere * 0.2f, 0.05f, 0.9f + Random.value * 0.6f, c); } // a breached hull vents through the pipe behind the fallen panel
        }
        void Trip(int why, bool on)
        {
            if (broken[why] == on) return; broken[why] = on;
            foreach (var p in pieces) { if (p.Why != why) continue; if (on) { p.State = 1; p.Vy = 0; p.Landed = false; p.Th = 0; p.W = p.Wall ? 0 : 0.4f; p.Out = p.Wall ? 0.04f : 0; p.Y = p.Home.y; Noise("pop"); } else if (p.State != 0) { p.State = 3; p.Back = 0; p.Y0 = p.Y; p.Out0 = p.Out; p.Th0 = p.Th; } }
            foreach (var c in cables) { if (c.Why != why) continue; if (on) { c.State = 1; for (int i = 0; i < c.P.Length; i++) c.Was[i] = c.P[i] + new Vector3(0, 0.004f * i, 0.002f * i); Noise("snap"); } else if (c.State == 1) { c.State = 3; c.Back = 0; } }
        }
        void Step(Piece p, float dt)
        {
            if (p.State == 0 || p.State == 2) return;
            if (p.State == 3) { p.Back = Mathf.Min(1, p.Back + dt / 0.8f); float k = 1 - Mathf.Pow(1 - p.Back, 3); p.Y = Mathf.Lerp(p.Y0, p.Home.y, k); p.Out = p.Out0 * (1 - k); p.Th = p.Th0 * (1 - k); if (p.Back >= 1) p.State = 0; }
            else if (p.Wall)
            {
                if (p.Y > 0) { p.Vy -= G * dt; p.Y = Mathf.Max(0, p.Y + p.Vy * dt); if (p.Y == 0) Noise("clank"); } // drops upright, then tips over onto its face
                else { p.W += 3 * G / (2 * p.H) * Mathf.Sin(Mathf.Max(p.Th, 0.03f)) * dt; p.Th += p.W * dt; if (p.Th >= Mathf.PI / 2) { p.Th = Mathf.PI / 2; if (Mathf.Abs(p.W) > 0.4f) { if (!p.Landed) Noise("clang"); p.Landed = true; p.W *= -0.22f; } else { p.W = 0; p.State = 2; } } }
            }
            else { p.W += (3 * G / (2 * p.D) * Mathf.Cos(p.Th) - 0.55f * p.W) * dt; p.Th += p.W * dt; if (Mathf.Abs(p.Th - Mathf.PI / 2) < 0.01f && Mathf.Abs(p.W) < 0.02f) { p.Th = Mathf.PI / 2; p.State = 2; } } // swings on its hinge until it hangs
            if (p.Wall) p.T.localPosition = new Vector3(p.Home.x, p.Y, p.Home.z) + p.In * p.Out; p.T.localRotation = p.Rest * Quaternion.AngleAxis(p.Th * Mathf.Rad2Deg, Vector3.right);
        }
        void Step(Cable c, float dt)
        {
            if (c.State == 0) return; int n = c.P.Length;
            if (c.State == 3) { c.Back = Mathf.Min(1, c.Back + dt / 0.9f); float k = 1 - Mathf.Pow(1 - c.Back, 3); for (int i = 0; i < n; i++) c.Was[i] = c.P[i] = Vector3.Lerp(c.P[i], c.Rest[i], k); if (c.Back >= 1) c.State = 0; Draw(c); return; }
            for (int i = 1; i < n; i++) { var v = (c.P[i] - c.Was[i]) * 0.992f; c.Was[i] = c.P[i]; c.P[i] += v + Vector3.down * G * dt * dt; }
            for (int k = 0; k < 10; k++) { c.P[0] = c.Rest[0]; for (int i = 0; i < n - 1; i++) { var v = c.P[i + 1] - c.P[i]; float d = Mathf.Max(1e-4f, v.magnitude), e = (d - c.Len) / d; if (i == 0) c.P[1] -= v * e; else { c.P[i] += v * e / 2; c.P[i + 1] -= v * e / 2; } } for (int i = 1; i < n; i++) { c.P[i].y = Mathf.Max(0.02f, c.P[i].y); c.P[i].x = Mathf.Clamp(c.P[i].x, -3.45f, 3.45f); } }
            Draw(c); if (!c.Sparks || Clock.Now < c.Next) return; c.Next = Clock.Now + 0.4f + Random.value * 1.6f; var at = Root.TransformPoint(c.P[n - 1]);
            for (int i = Random.Range(8, 18); i > 0; i--) { float a = Random.value * 6.28f, s = 0.6f + Random.value * 1.6f; sparks.Emit(at, new Vector3(Mathf.Cos(a) * s, Random.value * 1.2f - 0.2f, Mathf.Sin(a) * s), 0.05f, 0.35f + Random.value * 0.4f, Look.Amber); } if (app.Rig.InHall) app.Sound.At("spark", at, 1);
        }
        void Draw(Cable c) { int n = c.P.Length; for (int i = 0; i < n - 1; i++) Look.Span(c.Seg[i], Root.TransformPoint(c.P[i]), Root.TransformPoint(c.P[i + 1]), c.R); var last = c.P[n - 1]; Look.Span(c.End, Root.TransformPoint(last), Root.TransformPoint(last + (last - c.P[n - 2]).normalized * 0.06f), c.R * 1.8f); }
    }
}
