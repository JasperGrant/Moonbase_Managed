using System.Collections.Generic;
using UnityEngine;

namespace Moonbase
{
    /// <summary>Specks: dust kicked up, sparks, vapour. One Unity particle system per kind, fed by hand.</summary>
    public sealed class Specks
    {
        readonly ParticleSystem p; ParticleSystem.EmitParams e;
        public Specks(string name, Transform parent, int layer, int max, float gravity, float grow, bool added)
        {
            var t = Look.Node(name, parent); t.gameObject.layer = layer; t.gameObject.SetActive(false); p = t.gameObject.AddComponent<ParticleSystem>(); var m = p.main; m.loop = false; m.playOnAwake = false; m.maxParticles = max; m.gravityModifier = gravity; m.simulationSpace = ParticleSystemSimulationSpace.World; // Physics.gravity is the Moon's already
            var em = p.emission; em.enabled = false; var sh = p.shape; sh.enabled = false;
            var c = p.colorOverLifetime; c.enabled = true; var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0, 1) }); c.color = g;
            var s = p.sizeOverLifetime; s.enabled = true; s.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 1 / grow, 1, 1));
            var r = t.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = Art.Mat("dot", added ? 2 : 1); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; grown = grow; t.gameObject.SetActive(true); p.Play();
        }
        readonly float grown;
        public void Emit(Vector3 at, Vector3 v, float size, float life, Color c) { e.position = at; e.velocity = v; e.startSize = size * grown; e.startLifetime = life; e.startColor = c; p.Emit(e, 1); }
    }

    /// <summary>The Moon: the panels and their dust, the crack, the rovers, the meteors, and the Earth (client/world.js, client/dust.js).</summary>
    public sealed class Surface
    {
        public sealed class Rover { public Transform T, Hub, Broken; public Transform[] Wheels; public Quaternion Heading = Quaternion.identity; public float Ry, V, Radius, Thrown; public int State; public Vector3 Rest; public Material Warn, Beacon; public bool Placed; }
        public sealed class Panel
        {
            public Transform T; public int N; public DustMask Mask; public Texture2D Tex; public byte[] Bytes; public Renderer Layer, Ground; public Material Lamp, GroundMat; readonly List<float[]> spill = new List<float[]>(); public Surface World;
            public Vector3 CellAt(int c) { DustMask.Centre(c, out float x, out float y); return T.TransformPoint(-x, y, 0); }
            /// <summary>Wipe from a to b (metres on the panel, x to its right). The cell that is now clean, or -1.</summary>
            public int Stroke(Vector2 a, Vector2 b, float dt)
            {
                int cell = Mask.Stroke(a.x, a.y, b.x, b.y, dt, out float gone); int n = Mathf.Min(6, Mathf.CeilToInt(gone * 300));
                for (int i = 0; i < n; i++) World.grains.Emit(T.TransformPoint(-b.x + Random.Range(-0.1f, 0.1f), b.y - 0.02f, 0.05f), T.TransformDirection(-(b.x - a.x) / Mathf.Max(dt, 0.008f) * 0.3f, 0, 0.15f + Random.value * 0.2f), 0.012f + Random.value * 0.012f, 1.5f, Look.InkDim); return cell;
            }
            /// <summary>From a desk: one stroke along the whole width of a cell, at the height that was clicked.</summary>
            public void Sweep(int c, float y) { DustMask.Centre(c, out float x, out _); float half = DustMask.W / DustMask.Cols / 2; var a = new Vector2(x - half, y); for (int i = 1; i <= 8; i++) { var b = new Vector2(x - half + half * 2 * i / 8, y); Stroke(a, b, 0.03f); a = b; } }
            public void Step(float dt)
            {
                spill.Clear(); Mask.Step(dt, spill); foreach (var s in spill) World.grains.Emit(T.TransformPoint(-s[0], s[1], 0.05f), new Vector3(0, -0.05f, 0), 0.014f, 1.5f, Look.InkDim);
                if (Mask.Dirty) { bool any = Mask.Write(Bytes); Tex.LoadRawTextureData(Bytes); Tex.Apply(false); Layer.enabled = any; }
                Look.Tint(Lamp, Mask.Dusty ? (Clock.Blink(2) ? Look.Amber : Look.AmberOff) : Look.Green);
                float a = Mathf.Min(0.55f, Mask.Fallen * 4); Ground.enabled = a > 0.01f; var c = Look.Regolith; c.a = a; Look.Tint(GroundMat, c);
            }
        }
        sealed class Rock { public Transform Streak, Burst; public Material Fade; }

        readonly App app; public readonly Transform Root; public readonly Dictionary<string, Rover> Rovers = new Dictionary<string, Rover>(); public readonly List<Panel> Panels = new List<Panel>();
        public readonly Transform Plate, Rack, Rail, Head; public readonly Transform[] Cups = new Transform[4]; public readonly Vector3[] CrackPts = new Vector3[6]; public Vector3 CrackAt, CrackOut;
        readonly Specks dust, grains, vapour; readonly Transform crack, clouds, turn; readonly Transform[] lines = new Transform[5], beads = new Transform[6]; readonly Material[] beadMats = new Material[6]; readonly Rock[] rocks = new Rock[9]; readonly HashSet<Material> windows = new HashSet<Material>(); int spot = -1; float steam; readonly Quaternion turnRest, cloudRest; bool dark, fresh = true;

        public Surface(App app)
        {
            this.app = app; Root = MoonModel.Make("World", null, Look.LayerMoon);
            foreach (var id in new[] { "hauler", "scout" })
            {
                var t = Look.Get(Root, "Rover_" + id); var r = Rovers[id] = new Rover { T = t, Broken = Look.Get(t, "Wheel_Broken"), Hub = Look.Get(t, "Hub_Broken"), Warn = Look.Own(Look.Get(t, "Lamp_Wheel")), Beacon = Look.Own(Look.Get(t, "Lamp_Beacon")) };
                r.Wheels = new[] { Look.Get(t, "Wheel_FL"), r.Broken, Look.Get(t, "Wheel_RL"), Look.Get(t, "Wheel_RR") }; r.Rest = r.Broken.localPosition; r.Radius = r.Rest.y; t.position = Place.OnGround(id == "hauler" ? 4 : -4, id == "hauler" ? 9 : 8);
            }
            var h = Rovers["hauler"].T; Plate = Look.Get(h, "Plate_Stand"); Rail = Look.Get(h, "Rail_Hold"); Rack = Look.Get(h, "Rack_Drill"); Head = h; for (int i = 0; i < 4; i++) Cups[i] = Look.Get(h, "Cup_" + i);
            for (int i = Rack.childCount - 1; i >= 0; i--) { var c = Rack.GetChild(i); c.SetParent(null); Object.Destroy(c.gameObject); } // the drill has a model of its own (Drill.cs)
            clouds = Look.Get(Look.Get(Root, "Earth"), "Clouds"); cloudRest = clouds.localRotation; var hab = Look.Get(Root, "Habitat"); turn = Look.Get(hab, "Turntable"); turnRest = turn.localRotation;
            var glow = Look.Flat(Look.Hex(0xe8b872)).GetVector("_BaseColor"); foreach (var r in hab.GetComponentsInChildren<Renderer>(true)) foreach (var m in r.sharedMaterials) if (m != null && m.shader == Look.Find("Unlit") && Vector4.Distance(m.GetVector("_BaseColor"), glow) < 0.02f) windows.Add(m);

            var fx = Look.Node("Effects", Root); fx.gameObject.layer = Look.LayerMoon;
            dust = new Specks("Dust", fx, Look.LayerMoon, 400, 1, 2.2f, false); grains = new Specks("Grains", fx, Look.LayerMoon, 300, 1, 1, false); vapour = new Specks("Vapour", fx, Look.LayerMoon, 60, 0, 3, false);
            var found = new List<Transform>(); foreach (var t in Root.GetComponentsInChildren<Transform>(true)) if (t.name == "Panel_Solar") found.Add(t);
            for (int n = 0; n < Cfg.Panels.Length; n++)
            {
                var at = Place.V(Cfg.Panels[n].P); found.Sort((a, b) => Vector3.Distance(a.position, at).CompareTo(Vector3.Distance(b.position, at))); var t = found[0];
                var p = new Panel { T = t, N = n, Mask = new DustMask(n), World = this, Tex = new Texture2D(DustMask.MW, DustMask.MH, TextureFormat.R8, false, true) { wrapMode = TextureWrapMode.Clamp }, Bytes = new byte[DustMask.MW * DustMask.MH], Lamp = Look.Own(Look.Get(t, "Lamp_Panel")) };
                var m = new Material(Look.Find("Dust")); m.SetTexture("_Mask", p.Tex); p.Layer = Look.Shape("Dust", Look.Card(), m, t, new Vector3(0, 0, 0.034f)); p.Layer.transform.localScale = new Vector3(DustMask.W, DustMask.H, 1); p.Layer.enabled = false;
                p.GroundMat = Art.Mat("dustpatch", 1); p.Ground = Look.Shape("Dust_Fallen", Look.Card(), p.GroundMat, fx); var g = t.TransformPoint(0, -0.7f, 0.12f); p.Ground.transform.position = new Vector3(g.x, Place.Ground(g) + 0.02f, g.z); p.Ground.transform.rotation = Quaternion.LookRotation(Vector3.up, Vector3.ProjectOnPlane(t.forward, Vector3.up)); p.Ground.transform.localScale = new Vector3(2.2f, 0.8f, 1); p.Ground.enabled = false; Panels.Add(p);
            }
            crack = Look.Node("Crack", fx); var black = Look.Flat(Look.Hex(0x050505)); for (int i = 0; i < 5; i++) lines[i] = Look.Shape("Line", Look.Pipe(), black, crack).transform;
            for (int i = 0; i < 6; i++) { beadMats[i] = Look.Flat(Color.black); beads[i] = Look.Shape("Bead_" + i, Look.Ball(), beadMats[i], crack).transform; } crack.gameObject.SetActive(false);
            var streak = Look.Flat(Look.Hex(0xfff1d0)); var fall = Quaternion.LookRotation(Falling);
            for (int i = 0; i < rocks.Length; i++) { var k = rocks[i] = new Rock { Fade = Look.Flat(Look.Hex(0xb8b1a4), null, 1) }; k.Streak = Look.Shape("Meteor", Look.Box(0.07f, 0.07f, 5, 0.02f), streak, fx).transform; k.Streak.rotation = fall; k.Burst = Look.Shape("Burst", Look.Ball(true), k.Fade, fx).transform; k.Streak.gameObject.SetActive(false); k.Burst.gameObject.SetActive(false); }
        }
        static readonly Vector3 Falling = Place.V(0.35f, -0.85f, 0.25f).normalized;

        /// <summary>A puff of n specks of dust at p, thrown about as far as `size`.</summary>
        public void Puff(Vector3 p, int n, float size) { for (int i = 0; i < n; i++) { float a = Random.value * 6.28f; var o = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); Speck(p + o * 0.05f, o * size * (0.3f + Random.value * 0.7f) + Vector3.up * size * (0.4f + Random.value * 0.6f), 0.05f + size * 0.06f, 1.6f, 0.4f); } }
        public void Kick(Vector3 p, Vector3 v) => Speck(p, v, 0.05f, 2, 0.55f);
        void Speck(Vector3 p, Vector3 v, float size, float life, float alpha) { var c = Look.Regolith; c.a = alpha; dust.Emit(p, v, size, life, c); }

        public void Reset() { fresh = true; }
        static float Hash(float a, float b) { float s = Mathf.Sin(a * 127.1f + b * 311.7f) * 43758.5453f; return s - Mathf.Floor(s); }

        public void Update(float dt)
        {
            var s = app.State; var w = app.Running ? s.World : null; float now = Clock.Now; if (s != null) Drive(s, dt);
            foreach (var p in Panels) { p.Mask.Apply(w?.Dust, p.N * 6); p.Step(dt); }
            bool lost = w != null && w.Dark; if (lost != dark || fresh) { dark = lost; fresh = false; foreach (var m in windows) Look.Tint(m, dark ? Look.Hex(0x120d05) : Look.Hex(0xe8b872)); }
            Crack(w?.Hull, dt); Meteors(w); clouds.localRotation = cloudRest * Quaternion.Euler(0, -0.004f * now * Mathf.Rad2Deg % 360, 0); turn.localRotation = turnRest * Place.Yaw(Mathf.Sin(now * 0.05f) * 0.4f);
        }

        void Drive(GameState s, float dt)
        {
            float k = 1 - Mathf.Exp(-10 * Mathf.Min(1, dt));
            foreach (var kv in Rovers)
            {
                var r = kv.Value; var t = r.T; if (s.Rovers.TryGetValue(kv.Key, out var x))
                {
                    if (!r.Placed) { r.Placed = true; t.position = Place.Moon(x.X, 0, x.Z); r.Ry = x.Ry; } var p = t.position; float wx = -p.x + (x.X + p.x) * k, wz = p.z + (x.Z - p.z) * k; r.Ry += Mathf.Atan2(Mathf.Sin(x.Ry - r.Ry), Mathf.Cos(x.Ry - r.Ry)) * k; r.V = x.V;
                    r.Heading = Place.Yaw(r.Ry); t.position = Place.OnGround(wx, wz); t.rotation = Quaternion.FromToRotation(Vector3.up, Place.Normal(wx, wz)) * r.Heading;
                }
                int state = app.Running && s.World != null && s.World.Wheels.TryGetValue(kv.Key, out int n) ? n : 0; int hand = -1; for (int i = 0; i < 2; i++) if (app.Work.Held[i].What == Grab.Wheel && app.Work.Held[i].Id == kv.Key) hand = i;
                foreach (var wheel in r.Wheels) if (state == 0 || wheel != r.Broken) wheel.localRotation *= Quaternion.Euler(r.V * dt / r.Radius * Mathf.Rad2Deg, 0, 0);
                if (state != r.State && state != 1 && r.State == 1) Puff(r.Hub.position, 10, 0.5f);
                if (state == 1) { r.Broken.localPosition = hand >= 0 ? t.InverseTransformPoint(app.Rig.Hands[hand].Point) : r.Rest + Place.V(0.12f, -0.07f, 0); r.Broken.localRotation = Place.E(0, 0.25f, -0.5f); }
                else if (state == 2) { r.Broken.localPosition = Place.V(-r.Rest.x + 0.9f, 0.1f, r.Rest.z - 0.25f); r.Broken.localRotation = Place.E(0, 0, -Mathf.PI / 2); }
                else if (r.State != 0) { r.Broken.localPosition = r.Rest; r.Broken.localRotation = Quaternion.identity; } r.State = state;
                Look.Tint(r.Warn, state > 0 && Clock.Blink(4) ? Look.Red : Look.RedOff); Look.Tint(r.Beacon, Clock.Blink(state > 0 ? 6 : 2) ? Look.Amber : Look.AmberOff);
                float v = Mathf.Abs(r.V); if (v < 0.4f) continue; var f = r.Heading * Vector3.forward; // each wheel throws a slow fan of dust
                for (r.Thrown += v * dt * 5; r.Thrown >= 1; r.Thrown--) { var at = r.Wheels[Random.Range(0, 4)].position + Vector3.down * r.Radius * 0.5f; var side = new Vector3(Random.Range(-0.4f, 0.4f), 1 + Random.value * v * 0.35f, Random.Range(-0.4f, 0.4f)); Speck(at, f * (-Mathf.Sign(r.V) * v * (0.5f + Random.value * 0.4f)) + side, 0.07f, 3, 0.55f); }
            }
        }

        void Crack(GameState.Hull hull, float dt)
        {
            if (crack.gameObject.activeSelf != (hull != null)) crack.gameObject.SetActive(hull != null); if (hull == null) { spot = -1; return; }
            if (hull.Spot != spot)
            {
                spot = hull.Spot; var c = Cfg.Cracks[Mathf.Clamp(spot, 0, Cfg.Cracks.Length - 1)]; for (int i = 0; i < 6; i++) { CrackPts[i] = Place.V(c.Pts[i]); beads[i].position = CrackPts[i]; } CrackAt = Place.V(c.Centre); CrackOut = Place.V(c.Normal); for (int i = 0; i < 5; i++) Look.Span(lines[i], CrackPts[i], CrackPts[i + 1], 0.012f);
            }
            int open = 0; for (int i = 0; i < 6; i++)
            {
                bool done = i < hull.Welded.Length && hull.Welded[i]; float h = app.Work.HeatOf(i); if (!done) open++; beads[i].localScale = Vector3.one * 0.045f * (1 + h * 0.5f);
                if (done) Look.Tint(beadMats[i], Look.Hex(0x7a6a58)); else beadMats[i].SetVector("_BaseColor", new Vector4(0.04f + 0.96f * h, 0.04f + 0.25f * h, 0.04f, 1));
            }
            for (steam += dt * 13 * open / 6f; steam >= 1; steam--) { int i = Random.Range(0, 6); if (i < hull.Welded.Length && hull.Welded[i]) continue; var c = Look.Hex(0xcfc8b8); c.a = 0.22f; vapour.Emit(CrackPts[i], CrackOut * 0.65f + Random.insideUnitSphere * 0.12f, 0.08f, 0.77f, c); }
        }

        void Meteors(GameState.Scene w)
        {
            for (int i = 0; i < rocks.Length; i++)
            {
                var r = rocks[i]; bool streak = false, burst = false;
                if (w?.Meteor != null)
                {
                    bool close = w.Meteor.Value > Cfg.MeteorGrace; float len = 0.9f + 0.06f * i, at = w.Meteor.Value + 0.31f * i; int k = Mathf.FloorToInt(at / len); float u = at / len - k, a = Hash(i, k) * Mathf.PI * 2, d = close ? 5 + 20 * Hash(k, i + 9) : 45 + 50 * Hash(k, i + 9);
                    var land = Place.OnGround(Mathf.Cos(a) * d, Mathf.Sin(a) * d);
                    if (u < 0.55f) { streak = true; r.Streak.position = land - Falling * ((0.55f - u) * 130); }
                    else { burst = true; float v = (u - 0.55f) / 0.45f; r.Burst.position = land; float q = close ? 0.4f + 1.6f * v : 2 + 9 * v; r.Burst.localScale = new Vector3(q, q * 0.6f, q); var c = Look.Hex(0xb8b1a4); c.a = 0.7f * (1 - v); Look.Tint(r.Fade, c); }
                }
                if (r.Streak.gameObject.activeSelf != streak) r.Streak.gameObject.SetActive(streak); if (r.Burst.gameObject.activeSelf != burst) r.Burst.gameObject.SetActive(burst);
            }
        }
    }
}
