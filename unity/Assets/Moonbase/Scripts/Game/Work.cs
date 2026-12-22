using System;
using System.Collections.Generic;
using UnityEngine;

namespace Moonbase
{
    public enum Grab { Nothing, Tool, Drill, Grip, Sample, Rail, Cord, Wheel, Bedrock }
    /// <summary>What one hand has hold of.</summary>
    public struct Held { public Grab What; public string Id; public int K; public Vector3 Start; }

    /// <summary>
    /// What the hands do: reach, grab, brush, weld, patch, fit, pull, and what can be pointed at. A thing is taken where the hand is;
    /// pointing is for a desk, and for things just out of reach (client/stations.js).
    /// </summary>
    public sealed class Work
    {
        const float Reach = 0.2f, BigReach = 0.35f, CordReach = 0.14f, WheelReach = 0.5f, SampleReach = 0.24f, RailReach = 0.3f, GripReach = 0.16f,
            WheelPull = 0.3f, CordPull = 0.4f, TireFit = 0.25f, PatchRange = 0.13f, WeldRange = 0.12f, WeldDwell = 0.4f;
        struct Offer { public Grab What; public string Id; public int K; public Vector3 At; public string Cue; }
        /// <summary>Something that can be pointed at: a ball in the air, and what a click on it does with hand i.</summary>
        public sealed class Target { public Vector3 At; public float R, Far; public string Cue; public bool Hold, Pickup; public Func<int, bool> Use; public Vector3 Hit; }

        readonly App app; readonly Rig rig; public readonly Held[] Held = new Held[2]; readonly Grab[] had = new Grab[2]; readonly string[] hover = new string[2]; readonly float[] fist = new float[2]; readonly Vector3[] fistAt = new Vector3[2];
        readonly Badge[] badges = new Badge[2]; readonly Badge pointer; readonly Dictionary<string, Badge> hints = new Dictionary<string, Badge>(); readonly Transform cord, spot; readonly List<Target> targets = new List<Target>();
        readonly int[] brushOn = { -1, -1 }; readonly Vector2[] brushAt = new Vector2[2]; readonly float[] dwell = new float[6]; Vector3 needAt; float needUntil; string keyGot;
        readonly Transform[] gloves = new Transform[2], tips = new Transform[2]; readonly SkinnedMeshRenderer[][] curls = new SkinnedMeshRenderer[2][]; readonly float[] curl = new float[2];
        public float[] Heat => dwell; public Vector3 Spot => spot.position;
        public Vector3? Fingertip(int i) => rig.Hands[i].Tip ?? (rig.VR && rig.Hands[i].Present ? tips[i].position : (Vector3?)null);

        public Work(App app, Transform root)
        {
            this.app = app; rig = app.Rig; for (int i = 0; i < 2; i++) badges[i] = new Badge("Cue_" + i, root, "cue-open-TAKE"); pointer = new Badge("Cue_Point", root, "cue-open-TAKE");
            foreach (var k in new[] { "brush", "welder", "tire", "drill" }) hints[k] = new Badge("Hint_" + k, root, "hint-" + k);
            cord = Look.Shape("Cord_Pull", Look.Pipe(), Look.Paint(Look.Hex(0xa8402f), 0.9f, 0), root).transform; Look.SetLayer(cord, Look.LayerNear); cord.gameObject.SetActive(false);
            spot = Look.Shape("Leak_Suit", Look.Ball(), Look.Flat(Look.Red), root).transform; Look.SetLayer(spot, Look.LayerNear); spot.gameObject.SetActive(false);
            var pair = MoonModel.Make("Gloves", root, Look.LayerNear);
            for (int i = 0; i < 2; i++)
            {
                gloves[i] = Look.Get(pair, i == 0 ? "Hand_L" : "Hand_R"); tips[i] = Look.Get(gloves[i], "Tip_Index"); curls[i] = gloves[i].GetComponentsInChildren<SkinnedMeshRenderer>(true);
                // Fingers along the pointing ray, thumb on top, tilted down so the glove stays out of the line of sight.
                var turn = gloves[i].localRotation; gloves[i].SetParent(rig.Hands[i].T, false); gloves[i].localPosition = Vector3.zero; gloves[i].localRotation = Place.E(0.6f, 0, 0) * turn; gloves[i].gameObject.SetActive(false);
            }
        }

        // ---------- what is what ----------
        GameState S => app.State; GameState.Scene Now => app.Running ? app.State.World : null;
        public int HandOf(string id) { for (int i = 0; i < 2; i++) if (id != null && Held[i].Id == id) return i; return -1; }
        public bool Has(string tool) => HandOf(tool) >= 0;
        string BrokenRover { get { if (Now != null) foreach (var kv in Now.Wheels) if (kv.Value > 0) return kv.Key; return null; } }
        int WheelOf(string rover) => Now != null && rover != null && Now.Wheels.TryGetValue(rover, out int n) ? n : 0;
        int FreeHand() => Held[1].What == Grab.Nothing ? 1 : Held[0].What == Grab.Nothing ? 0 : -1;
        /// <summary>For the two lamps on the cuff.</summary>
        public string InHand(int i) => !app.Running || Held[i].What == Grab.Nothing || Held[i].What == Grab.Rail ? null : Held[i].Id ?? "";
        public void Reset() { app.Kit.Reset(); app.Rocks.Reset(); app.Drill.Reset(); Held[0] = Held[1] = default; keyGot = null; Array.Clear(dwell, 0, dwell.Length); }

        public void Sync(GameState s)
        {
            for (int i = 0; i < 2; i++) { if (Held[i].What == Grab.Wheel && WheelOf(Held[i].Id) != 1) Held[i] = default; if (Held[i].What == Grab.Cord && app.Kit.Tools["gen"].State == Tool.Where.Gone) Held[i] = default; } // you cannot work what is already fixed
        }

        // ---------- the repairs ----------
        bool Brush(int panel, int cell)
        {
            int n = panel * 6 + cell; if (Now?.Dust == null || n >= Now.Dust.Length || !Now.Dust[n] || !Has("brush") || !Clock.Once("dust" + n)) return false; app.Do("fix", "dust", "cell", n); return true;
        }
        bool Weld(int n) { if (Now?.Hull == null || Now.Hull.Welded[n] || !Has("welder") || !Clock.Once("weld" + n)) return false; app.Do("fix", "hull", "point", n); app.Sound.At("weld", app.Surface.CrackPts[n], 1); return true; }
        public bool Patch() { if (!app.Running || !S.Suit || !Has("patch") || !Clock.Once("patch")) return false; app.Do("fix", "suit"); app.Sound.Play("click"); return true; }
        bool Pull(string rover) { if (!Clock.Once("pull")) return false; app.Sound.At("click", app.Surface.Rovers[rover].Hub.position, 1); app.Do("fix", "wheel", "pull", true); return true; }
        bool Fit(string rover) { if (!Has("tire") || !Clock.Once("fit")) return false; app.Sound.At("clank", app.Surface.Rovers[rover].Hub.position, 1); app.Do("fix", "wheel", "fit", true); return true; }
        /// <summary>Pull the generator's cord. Whether that starts it (the right place, the power out) is for the server to say.</summary>
        public void PullCord() { if (!app.Running || app.Kit.Tools["gen"].State == Tool.Where.Gone || !Clock.Once("gen")) return; app.Do("gen", true); app.Sound.At("snap", app.Kit.Tools["gen"].T.position, 1); }

        void NeedDrill(GameState.Sample s, int hand)
        {
            needAt = Place.OnGround(s.X, s.Z, 0.45f); needUntil = Clock.Now + 2.5f; if (!Clock.Once("needDrill", 0.6f)) return; app.Sound.Play("refuse"); rig.Hands[hand].Buzz(0.6f, 40); app.Later(0.12f, () => rig.Hands[hand].Buzz(0.6f, 40));
        }

        // ---------- reach and grab ----------
        bool Nearest(int i, Vector3 p, out Offer best)
        {
            Offer b = default; float bd = 1; void Try(Grab what, string id, int k, Vector3 at, float reach, string cue) { float d = Vector3.Distance(at, p) / reach; if (d < bd) { bd = d; b = new Offer { What = what, Id = id, K = k, At = at, Cue = cue }; } }
            foreach (var o in app.Kit.Tools.Values) if (o.State == Tool.Where.Loose && o.InHall == rig.InHall) Try(Grab.Tool, o.Id, 0, o.T.position, o.Big ? BigReach : Reach, "cue-open-TAKE");
            var gen = app.Kit.Tools["gen"]; if (gen.State == Tool.Where.Loose && gen.InHall == rig.InHall || gen.State == Tool.Where.Held && HandOf("gen") != i) Try(Grab.Cord, null, 0, gen.Cord.position, CordReach, "cue-open-PULL CORD");
            if (!rig.InHall)
            {
                foreach (var kv in app.Surface.Rovers) if (WheelOf(kv.Key) == 1) Try(Grab.Wheel, kv.Key, 0, kv.Value.Broken.position, WheelReach, "cue-open-PULL");
                if (app.Drill.Free) for (int k = 0; k < 2; k++) { var other = Held[1 - i]; if (other.What == Grab.Grip && other.K == k) continue; Try(Grab.Grip, null, k, app.Drill.Grips[k].position, GripReach, other.What == Grab.Nothing || other.What == Grab.Grip ? "cue-open-LIFT" : "cue-open-LIFT-dim"); }
                Try(Grab.Rail, null, 0, app.Surface.Rail.position, RailReach, app.Ride.Cue);
            }
            if (Now != null) foreach (var s in Now.Samples) if (app.Rocks.Reachable(s) && !app.Rocks.Mine(s.Id)) { bool stuck = Rocks.NeedsDrill(s); Try(stuck ? Grab.Bedrock : Grab.Sample, s.Id, 0, app.Rocks.At(s), SampleReach, stuck ? "cue-open-DRILL-dim" : "cue-open-TAKE"); }
            best = b; return b.What != Grab.Nothing;
        }

        /// <summary>A hand closed here. True if it took hold of something.</summary>
        public bool Close(int i)
        {
            if (Held[i].What != Grab.Nothing) return true; var h = rig.Hands[i]; if (!app.Running || !Nearest(i, h.Point, out var o)) return false;
            switch (o.What)
            {
                case Grab.Tool: return app.Kit.Take(app.Kit.Tools[o.Id], h);
                case Grab.Bedrock: NeedDrill(S.Find(o.Id), i); return false;
                case Grab.Sample: return app.Rocks.Pick(o.Id, h);
                case Grab.Rail: if (!app.Ride.Mount(h)) return false; Held[i] = new Held { What = Grab.Rail }; app.Sound.Play("clank"); h.Buzz(0.9f, 70); return true;
                case Grab.Grip: Held[i] = new Held { What = Grab.Grip, K = o.K }; app.Sound.Play("click"); h.Buzz(0.5f, 40); if (Held[1 - i].What == Grab.Grip) app.Drill.Lift(); return true;
                default: Held[i] = new Held { What = o.What, Id = o.Id, Start = h.Point }; app.Sound.Play("click"); h.Buzz(0.7f, 50); return true;
            }
        }
        /// <summary>The hand opened: what was in it falls, flies, or goes where it belongs.</summary>
        public void Open(int i)
        {
            var h = rig.Hands[i];
            switch (Held[i].What)
            {
                case Grab.Nothing: return;
                case Grab.Tool: app.Kit.Drop(h); return;
                case Grab.Sample: app.Rocks.LetGo(h); return;
                case Grab.Drill: app.Drill.Release(); return;
                default: Held[i] = default; return;
            }
        }

        // ---------- pointing ----------
        void Point(Vector3 at, float r, string cue, Func<int, bool> use, bool hold = false, bool pickup = false) => targets.Add(new Target { At = at, R = r, Cue = cue, Use = use, Hold = hold, Pickup = pickup });
        /// <summary>What the hand (or the middle of a desk's view) points at within `far` metres.</summary>
        public Target Pointed(Vector3 from, Vector3 dir, float far)
        {
            targets.Clear(); if (!app.Running) return null; bool lifting = app.Drill.Carried;
            foreach (var o in app.Kit.Tools.Values) if (!lifting && o.State == Tool.Where.Loose && o.InHall == rig.InHall) Point(o.T.position, o.Big ? 0.38f : 0.17f, "cue-open-TAKE", i => i >= 0 && app.Kit.Take(o, rig.Hands[i]), false, true);
            if (S.Suit && spot.gameObject.activeSelf && Has("patch")) Point(spot.position, 0.1f, "cue-point-PATCH", i => Patch());
            if (Now != null) foreach (var s in Now.Samples)
                {
                    if (!app.Rocks.Reachable(s) || app.Rocks.Mine(s.Id)) continue; bool stuck = Rocks.NeedsDrill(s); if (lifting && !stuck) continue;
                    Point(app.Rocks.At(s), 0.22f, lifting ? "cue-point-DRILL" : stuck ? "cue-open-DRILL-dim" : "cue-open-TAKE", i => { if (lifting) { app.Drill.SetFrom(s); return true; } if (stuck) { NeedDrill(s, 1); return false; } if (i < 0) { app.Sound.Play("refuse"); return false; } return app.Rocks.Pick(s.Id, rig.Hands[i]); }, false, true);
                }
            int rock = Held[1].What == Grab.Sample ? 1 : Held[0].What == Grab.Sample ? 0 : -1;
            if (rig.InHall) { if (rock >= 0) Point(app.Hall.Mouth, 0.3f, "cue-point-BANK", i => { app.Rocks.LetGo(rig.Hands[rock], app.Hall.Mouth); return true; }); }
            else
            {
                var f = app.Surface;
                if (rock >= 0) for (int n = 0; n < 4; n++) { var cup = f.Cups[n].position + Vector3.up * 0.08f; if (app.Rocks.Free(n)) Point(cup, 0.14f, "cue-point-STOW", i => { app.Rocks.LetGo(rig.Hands[rock], cup); return true; }); }
                if (lifting) Point(f.Rack.position + Vector3.up * 0.6f, 0.45f, "cue-point-STOW", i => { app.Drill.Stow(); return true; }); else if (app.Drill.Free) Point(app.Drill.T.TransformPoint(0, 0.7f, 0), 0.32f, "cue-open-LIFT", i => app.Drill.Lift(), false, true);
                if (app.Ride.Cue != null) Point(f.Rail.position, 0.35f, app.Ride.Cue, i => { if (app.Ride.On) { app.Ride.Dismount(-1); return true; } return app.Ride.Mount(null); });
                foreach (var kv in f.Rovers) { string id = kv.Key; if (WheelOf(id) == 1) Point(kv.Value.Broken.position, 0.45f, "cue-open-PULL", i => Pull(id)); else if (WheelOf(id) == 2 && Has("tire")) Point(kv.Value.Hub.position, 0.3f, "cue-point-FIT", i => Fit(id)); }
                if (Now?.Hull != null && Has("welder")) for (int n = 0; n < f.CrackPts.Length; n++) { int k = n; if (!Now.Hull.Welded[k]) Point(f.CrackPts[k], 0.09f, "cue-point-WELD", i => Weld(k), true); }
                if (Now?.Dust != null && Has("brush")) foreach (var p in f.Panels)
                    {   // the panel's face, a cell at a time
                        var o = p.T.InverseTransformPoint(from); var d = p.T.InverseTransformDirection(dir); if (d.z >= -1e-3f || o.z < 0) continue; var q = o + d * (-o.z / d.z); float x = -q.x; if (Mathf.Abs(x) > DustMask.W / 2 || Mathf.Abs(q.y) > DustMask.H / 2) continue;
                        int c = Mathf.Clamp((int)((x / DustMask.W + 0.5f) * DustMask.Cols), 0, DustMask.Cols - 1) + DustMask.Cols * Mathf.Clamp((int)((0.5f - q.y / DustMask.H) * DustMask.Rows), 0, DustMask.Rows - 1); if (!Now.Dust[p.N * 6 + c]) continue;
                        Point(p.T.TransformPoint(q), 0.05f, "cue-point-BRUSH", i => { p.Sweep(c, q.y); app.Sound.At("brush", p.T.TransformPoint(q), 0.8f); return Brush(p.N, c); }, true);
                    }
            }
            Target best = null; float bd = far;
            foreach (var t in targets) { var to = t.At - from; float along = Vector3.Dot(to, dir); if (along < 0) continue; float miss = to.sqrMagnitude - along * along; if (miss > t.R * t.R) continue; float d = Mathf.Max(0, along - Mathf.Sqrt(t.R * t.R - miss)); if (d < bd) { bd = d; best = t; best.Far = d; } }
            return best;
        }
        /// <summary>Click on what is pointed at. In a headset the pointing hand takes it; at a desk, a free one.</summary>
        public Target Use(Vector3 from, Vector3 dir, float far, int hand, bool holding)
        {
            var t = Pointed(from, dir, far); if (t == null || holding && !t.Hold) return null; t.Use(hand >= 0 ? (Held[hand].What == Grab.Nothing ? hand : -1) : FreeHand()); return t;
        }

        // ---------- a desk's keys ----------
        /// <summary>E: take what is in view and keep it while E is down. False if there was nothing to take.</summary>
        public bool KeyTake()
        {
            var t = Pointed(rig.Head, rig.Cam.transform.forward, 3.2f); if (t == null || !t.Pickup) return false; string a = Held[0].Id, b = Held[1].Id; t.Use(FreeHand()); keyGot = Held[1].Id != b ? Held[1].Id : Held[0].Id != a ? Held[0].Id : null; return true;
        }
        public void KeyLetGo() { int i = HandOf(keyGot); keyGot = null; if (i >= 0) PutDown(i); }
        public void PutDown(int i = -1)
        {
            if (app.Drill.Carried) { app.Drill.Release(); app.Sound.Play("click"); return; } if (i < 0) i = Held[1].What != Grab.Nothing ? 1 : 0; if (Held[i].What != Grab.Tool) { Open(i); return; }
            var o = app.Kit.Tools[Held[i].Id]; var at = rig.Head + rig.Fwd * 0.6f; at.y = Mathf.Max(rig.FloorY + 0.4f, at.y - 0.45f); o.T.position = at; app.Kit.Drop(rig.Hands[i], rig.Fwd * 1.2f + Vector3.up * 0.4f);
        }

        // ---------- every frame ----------
        public void Update(float dt)
        {
            bool welding = false; cord.gameObject.SetActive(false); var w = Now;
            var lit = new bool[dwell.Length];
            for (int i = 0; i < 2; i++)
            {
                var h = rig.Hands[i]; if (!h.Present) { brushOn[i] = -1; if (Held[i].What != Grab.Tool && Held[i].What != Grab.Sample && Held[i].What != Grab.Drill) Held[i] = default; continue; }
                switch (Held[i].What)
                {
                    case Grab.Cord:
                        float pulled = Vector3.Distance(h.Point, Held[i].Start); cord.gameObject.SetActive(true); Look.Span(cord, app.Kit.Tools["gen"].Cord.position, h.Point, 0.004f); if (Clock.Once("cord" + i, 0.08f)) h.Buzz(0.2f + pulled / CordPull * 0.6f, 40);
                        if (pulled > CordPull) { PullCord(); h.Buzz(1, 200); Held[i] = default; } break;
                    case Grab.Wheel:
                        float off = Vector3.Distance(h.Point, Held[i].Start); if (Clock.Once("wheel" + i, 0.08f)) h.Buzz(0.3f + off / WheelPull * 0.5f, 40); // it resists
                        if (off > WheelPull) { Pull(Held[i].Id); h.Buzz(1, 200); Held[i] = default; } break;
                    case Grab.Tool: if (rig.VR) UseTool(i, h, app.Kit.Tools[Held[i].Id], dt, lit, ref welding); break;
                }
                if (Held[i].What != Grab.Tool || Held[i].Id != "brush") brushOn[i] = -1;
            }
            for (int n = 0; n < dwell.Length; n++) if (w?.Hull == null || n < w.Hull.Welded.Length && w.Hull.Welded[n]) dwell[n] = 0; else if (!lit[n]) dwell[n] = Mathf.Max(0, dwell[n] - dt * 2);
            if (app.Kit.Spark.gameObject.activeSelf != welding) app.Kit.Spark.gameObject.SetActive(welding);
            if (welding) { app.Kit.Spark.localScale = Vector3.one * (0.8f + UnityEngine.Random.value * 1.6f); if (Clock.Once("weldSound", 0.12f)) app.Sound.At("weld", app.Kit.Spark.position, 1); }
            Leak(); for (int i = 0; i < 2; i++) { Glove(i, dt); Cue(i); } Hints();
        }

        void UseTool(int i, Hand h, Tool o, float dt, bool[] lit, ref bool welding)
        {
            var tip = o.TipAt;
            if (o.Id == "brush")
            {   // the bristles wipe the dust where they go; a cell brushed across far enough is reported
                int on = -1; Vector2 at = default; Surface.Panel panel = null;
                if (Now?.Dust != null && !rig.InHall) foreach (var p in app.Surface.Panels) { var l = p.T.InverseTransformPoint(tip); if (Mathf.Abs(l.x) < 1.13f && Mathf.Abs(l.y) < 0.68f && l.z > -0.02f && l.z < 0.15f) { on = p.N; panel = p; at = new Vector2(-l.x, l.y); break; } }
                if (on >= 0 && brushOn[i] == on)
                {
                    float speed = Vector2.Distance(at, brushAt[i]) / Mathf.Max(dt, 1 / 120f); int cell = panel.Stroke(brushAt[i], at, dt); if (cell >= 0 && Brush(on, cell)) h.Buzz(0.5f, 35);
                    if (speed > 0.08f) { if (Clock.Once("brushSound" + i, Mathf.Max(0.06f, 0.16f - speed * 0.05f))) app.Sound.At("brush", tip, Mathf.Min(1, 0.25f + speed * 0.5f)); if (Clock.Once("brushBuzz" + i, 0.07f)) h.Buzz(Mathf.Min(0.45f, 0.12f + speed * 0.15f), 25); }
                }
                brushOn[i] = on; brushAt[i] = at;
            }
            else if (o.Id == "welder" && Now?.Hull != null && !rig.InHall)
            {   // the torch lights by itself when its tip is on the crack
                bool here = false;
                for (int n = 0; n < app.Surface.CrackPts.Length; n++)
                {
                    if (Now.Hull.Welded[n] || Vector3.Distance(tip, app.Surface.CrackPts[n]) >= WeldRange) continue; here = welding = lit[n] = true; dwell[n] = Mathf.Min(WeldDwell, dwell[n] + dt); if (dwell[n] >= WeldDwell && Weld(n)) h.Buzz(1, 120);
                }
                if (here && Clock.Once("weldBuzz" + i, 0.07f)) h.Buzz(0.35f, 60);
            }
            else if (o.Id == "patch") { if (S != null && S.Suit && spot.gameObject.activeSelf && Vector3.Distance(tip, spot.position) < PatchRange && Patch()) h.Buzz(1, 120); }
            else if (o.Id == "tire" && !rig.InHall) { string r = BrokenRover; if (WheelOf(r) == 2 && Vector3.Distance(o.T.position, app.Surface.Rovers[r].Hub.position) < TireFit && Fit(r)) h.Buzz(1, 200); }
        }
        /// <summary>0 to 1: how hot each point of the crack is.</summary>
        public float HeatOf(int n) => dwell[n] / WeldDwell;

        // The suit leak: a pulsing red spot on the arm that is not holding the patch kit.
        void Leak()
        {
            bool on = app.Running && S.Suit; if (spot.gameObject.activeSelf != on) spot.gameObject.SetActive(on); if (!on) return;
            int patch = HandOf("patch"), arm = patch == 0 ? 1 : 0; if (rig.VR && !rig.Hands[arm].Present) arm = 1 - arm; var h = rig.Hands[arm];
            if (rig.VR && h.Present && arm != patch) { spot.position = h.Bare ? h.Wrist.TransformPoint(0, 0.025f, 0.07f) : h.T.TransformPoint(0, -0.03f, 0.125f); if (Clock.Once("leakBuzz", 1.1f)) h.Buzz(0.6f, 120); } else spot.position = rig.Eye.TransformPoint(Place.V(-0.22f, -0.2f, -0.5f));
            spot.localScale = Vector3.one * 0.04f * (0.9f + Mathf.Sin(Clock.Now * 9) * 0.35f);
        }
        void Glove(int i, float dt)
        {
            var h = rig.Hands[i]; bool on = rig.VR && h.Present && !h.Bare; if (gloves[i].gameObject.activeSelf != on) gloves[i].gameObject.SetActive(on); if (!on) return;
            curl[i] += (Mathf.Max(h.Squeeze, Held[i].What != Grab.Nothing ? 0.6f : 0) - curl[i]) * Mathf.Min(1, dt * 22); foreach (var r in curls[i]) if (r.sharedMesh.blendShapeCount > 0) r.SetBlendShapeWeight(0, curl[i] * 100);
        }

        // ---------- pictures by the hands ----------
        bool Useful(Held h, Vector3 p, out Vector3 at, out string cue)
        {
            Vector3 ba = default; string bc = null; float bd = 9; void Try(Vector3 q, float reach, string c) { float d = Vector3.Distance(q, p); if (d < reach && d < bd) { bd = d; ba = q; bc = c; } }
            if (Now != null)
            {
                if (h.What == Grab.Tool)
                {
                    if (h.Id == "patch" && S.Suit) Try(spot.position, 0.9f, "cue-point-PATCH");
                    if (!rig.InHall)
                    {
                        if (h.Id == "brush" && Now.Dust != null) foreach (var q in app.Surface.Panels) for (int c = 0; c < 6; c++) if (Now.Dust[q.N * 6 + c]) Try(q.CellAt(c), 1.2f, "cue-point-BRUSH");
                        if (h.Id == "welder" && Now.Hull != null) for (int n = 0; n < app.Surface.CrackPts.Length; n++) if (!Now.Hull.Welded[n]) Try(app.Surface.CrackPts[n], 1.2f, "cue-point-WELD");
                        string r = BrokenRover; if (h.Id == "tire" && WheelOf(r) == 2) Try(app.Surface.Rovers[r].Hub.position, 1.5f, "cue-point-FIT");
                    }
                }
                else if (h.What == Grab.Sample) { if (rig.InHall) Try(app.Hall.Mouth, 1.2f, "cue-point-BANK"); else for (int n = 0; n < 4; n++) if (app.Rocks.Free(n)) Try(app.Surface.Cups[n].position, 0.8f, "cue-point-STOW"); }
                else if (h.What == Grab.Drill && !rig.InHall) { Try(app.Surface.Rack.position, 1, "cue-point-STOW"); if (bc == null) foreach (var s in Now.Samples) if (Rocks.NeedsDrill(s)) Try(app.Rocks.At(s), 1, "cue-point-DRILL"); }
            }
            at = ba; cue = bc; return bc != null;
        }
        void Cue(int i)
        {
            var h = rig.Hands[i]; var held = Held[i]; if (held.What != Grab.Nothing && had[i] == Grab.Nothing) { fist[i] = Clock.Now + 0.5f; fistAt[i] = h.Point; } had[i] = held.What; // the grab worked: the hand closes
            string cue = null, name = null; Vector3 at = default;
            if (rig.VR && h.Present && app.Running)
            {
                if (Clock.Now < fist[i]) { cue = "cue-fist-"; at = fistAt[i]; }
                else if (held.What != Grab.Nothing) { if (Useful(held, h.Point, out at, out cue)) name = cue; }
                else if (Nearest(i, h.Point, out var o)) { cue = o.Cue; at = o.At; name = o.What + (o.Id ?? "") + o.K; if (o.What == Grab.Bedrock) { needAt = at + Vector3.up * 0.4f; needUntil = Mathf.Max(needUntil, Clock.Now + 0.1f); } }
            }
            if (cue == null) badges[i].Hide(); else { var d = h.Point - at; float len = d.magnitude; badges[i].Show(cue, at + (len > 1e-3f ? d * (Mathf.Min(0.08f, len) / len) : Vector3.zero) + Vector3.up * 0.05f, rig.Head, 0.07f); }
            if (name != hover[i]) { hover[i] = name; if (name != null) h.Buzz(0.25f, 20); }
        }
        /// <summary>At a desk: the hand on whatever is in the middle of the view.</summary>
        public void DeskCue()
        {
            Target t = rig.VR || !app.Running ? null : Pointed(rig.Head, rig.Cam.transform.forward, 8); if (t == null) { pointer.Hide(); return; }
            pointer.Show(t.Far > 3.2f ? "cue-open-CLOSER-dim" : t.Cue, rig.Head + rig.Cam.transform.forward * 0.7f, rig.Head, 0.07f);
        }
        void Hint(string tool, bool on, Vector3 at, float size = 0.42f)
        {
            var b = hints[tool]; if (!on || rig.InHall || Has(tool) || Vector2.Distance(new Vector2(at.x, at.z), new Vector2(rig.Head.x, rig.Head.z)) >= 3) { b.Hide(); return; } b.Show("hint-" + tool, at + Vector3.up * Mathf.Sin(Clock.Now * 2) * 0.03f, rig.Head, size);
        }
        void Hints()
        {
            var w = Now; Vector3 near = default; float nd = 1e9f; if (w?.Dust != null) foreach (var p in app.Surface.Panels) { float d = Vector3.Distance(p.CellAt(1), rig.Head); if (d < nd) { nd = d; near = p.CellAt(1); near.y = 2.35f; } }
            Hint("brush", w?.Dust != null, near); var c = w?.Hull != null ? app.Surface.CrackAt + app.Surface.CrackOut * 0.25f : default; c.y = 2.1f; Hint("welder", w?.Hull != null, c);
            string r = BrokenRover; Hint("tire", r != null, r != null ? app.Surface.Rovers[r].Hub.position + Vector3.up * 1.1f : default); Hint("drill", Clock.Now < needUntil, needAt, 0.32f);
        }
    }
}
