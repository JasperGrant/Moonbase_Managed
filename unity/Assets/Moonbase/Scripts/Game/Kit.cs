using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Moonbase
{
    /// <summary>One loose thing you can carry: a tool, or a spare that nothing uses. Its own -z points away from the hand.</summary>
    public sealed class Tool
    {
        public enum Where { Loose, Held, Gone }
        public string Id; public Transform T, Cord; public Rigidbody Body; public bool Decoy, Big; public Vector3 Tip; public float Lift, Mass; public Quaternion Lying; public Vector3 Home;
        public Where State; public bool InHall = true, Asleep; public string Seen = ""; public float Dropped = -9, Took = -9, Quiet, Hit = -9; public Vector2 Told; public bool TellsHall, HasTold;
        public bool Gripped; public Vector3 GripAt; public Quaternion GripTurn; public readonly List<KeyValuePair<Vector3, float>> Trail = new List<KeyValuePair<Vector3, float>>();
        public Vector3 TipAt => T.TransformPoint(Tip);
        /// <summary>Where it is, as the server counts: the hall's own coordinates indoors.</summary>
        public Vector3 Wire { get { var p = T.position; return new Vector3(-p.x, InHall ? p.y - Place.HallY : p.y, p.z); } }
    }

    /// <summary>Tells the kit that a tool struck something.</summary>
    public sealed class Knock : MonoBehaviour { public Action<float, Vector3> Struck; void OnCollisionEnter(Collision c) => Struck?.Invoke(c.relativeVelocity.magnitude, c.contactCount > 0 ? c.GetContact(0).point : transform.position); }

    /// <summary>The tools and the spares: PhysX bodies at lunar gravity that lie where they were left, and can be thrown (client/physics.js, client/stations.js).</summary>
    public sealed class Kit
    {
        const float HeavyLag = 9; readonly App app; readonly Transform root; readonly PhysicsMaterial grit;
        public readonly Dictionary<string, Tool> Tools = new Dictionary<string, Tool>(); readonly Rigidbody[] palms = new Rigidbody[2]; readonly SphereCollider[] palmShapes = new SphereCollider[2]; Rigidbody rover;
        public Transform Spark; public readonly Transform Canister;

        public Kit(App app, Transform root)
        {
            this.app = app; this.root = root; Physics.gravity = new Vector3(0, -1.62f, 0); Physics.bounceThreshold = 0.2f;
            grit = new PhysicsMaterial("Grit") { dynamicFriction = 0.55f, staticFriction = 0.6f, bounciness = 0.18f };
            var kit = MoonModel.Make("Tools", root, Look.LayerHall);
            Add(kit, "brush", new Vector3(0, 0, -0.3f), 0.035f, Quaternion.identity, B(0.04f, 0.04f, 0.24f, 0, 0, -0.08f), B(0.2f, 0.065f, 0.1f, 0, 0, -0.25f));
            Add(kit, "patch", new Vector3(0, 0, -0.07f), 0.02f, Quaternion.Euler(-90, 0, 0), B(0.15f, 0.15f, 0.03f, 0, 0, -0.06f));
            Add(kit, "welder", new Vector3(0, 0.107f, -0.27f), 0.04f, Quaternion.Euler(0, 0, -90), B(0.05f, 0.15f, 0.06f, 0, -0.06f, 0), B(0.065f, 0.07f, 0.28f, 0, 0.03f, -0.1f));
            Add(kit, "tire", Vector3.zero, 0.09f, Quaternion.Euler(0, 0, -90));
            var disc = Look.Node("Collider", Tools["tire"].T); disc.localRotation = Quaternion.Euler(0, 0, 90); var mc = disc.gameObject.AddComponent<MeshCollider>(); mc.sharedMesh = Look.Lathe("TireHull", new[] { new Vector2(0, -0.09f), new Vector2(0.41f, -0.09f), new Vector2(0.41f, 0.09f), new Vector2(0, 0.09f) }, 16); mc.convex = true; mc.sharedMaterial = grit;
            Add(kit, "gen", Vector3.zero, 0.21f, Quaternion.identity, B(0.46f, 0.36f, 0.34f, 0, -0.03f, 0)); Tools["gen"].Cord = Look.Get(Tools["gen"].T, "Handle_Cord");
            Canister = Look.Get(kit, "Canister"); Canister.gameObject.SetActive(false);
            Spark = Look.Get(Tools["welder"].T, "Spark"); Spark.gameObject.SetActive(false);
            Spare(kit, "wrench", 0.3f, -0.9f, 0.96f, -4.45f); Spare(kit, "ratchet", 0.5f, 1.3f, 0.96f, -4.75f); Spare(kit, "hammer", 1.0f, -2.6f, 1.78f, -11.2f); Spare(kit, "grease-gun", 1.2f, 0.45f, 0.96f, -4.3f);
            for (int i = 0; i < 2; i++) { var p = Look.Node("Palm", root); palmShapes[i] = p.gameObject.AddComponent<SphereCollider>(); palmShapes[i].radius = 0.05f; palms[i] = p.gameObject.AddComponent<Rigidbody>(); palms[i].isKinematic = true; palms[i].collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative; }
            Statics();
        }
        static Bounds B(float w, float h, float d, float x, float y, float z) => new Bounds(Place.V(x, y, z), new Vector3(w, h, d));

        Tool Make(Transform t, string id, float mass, Bounds[] boxes)
        {
            t.SetParent(root, true); var o = new Tool { Id = id, T = t, Mass = mass, Big = id == "tire" || id == "gen" };
            foreach (var b in boxes) { var c = t.gameObject.AddComponent<BoxCollider>(); c.center = b.center; c.size = b.size; c.sharedMaterial = grit; }
            var r = o.Body = t.gameObject.AddComponent<Rigidbody>(); r.mass = mass; r.linearDamping = 0.02f; r.angularDamping = 0.12f; r.sleepThreshold = 0.0018f; r.interpolation = RigidbodyInterpolation.Interpolate; r.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            t.gameObject.AddComponent<Knock>().Struck = (v, p) => Struck(o, v, p); return Tools[id] = o;
        }
        void Add(Transform kit, string id, Vector3 tip, float lift, Quaternion lying, params Bounds[] boxes)
        {
            var o = Make(Look.Get(kit, "Tool_" + id), id, Cfg.Mass[id], boxes); o.Tip = Place.V(tip.x, tip.y, tip.z); o.Lift = lift; o.Lying = lying; var h = Cfg.ToolHomes[id]; o.Home = new Vector3(h.X, h.Y, h.Z); Lay(o, true, h.X, h.Y, h.Z);
        }
        void Spare(Transform kit, string id, float mass, float x, float y, float z)
        {
            var t = Look.Get(kit, "Decoy_" + id); var inv = t.worldToLocalMatrix; Bounds b = default; bool any = false;
            foreach (var f in t.GetComponentsInChildren<MeshFilter>(true))
            {
                if (f.name == "Tag") continue; var m = inv * f.transform.localToWorldMatrix; var mb = f.sharedMesh.bounds;
                for (int k = 0; k < 8; k++) { var c = m.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3((k & 1) * 2 - 1, (k >> 1 & 1) * 2 - 1, (k >> 2) * 2 - 1))); if (!any) { b = new Bounds(c, Vector3.zero); any = true; } else b.Encapsulate(c); }
            }
            var o = Make(t, id, mass, new[] { b }); o.Decoy = true; o.Lift = b.extents.y; o.Lying = Quaternion.identity; o.Home = new Vector3(x, y, z); Lay(o, true, x, y, z);
        }

        public void Lay(Tool o, bool hall, float x, float y, float z)
        {
            if (o.T.parent != root) o.T.SetParent(root, true); o.T.gameObject.SetActive(true); o.T.localScale = Vector3.one; o.InHall = hall; Look.SetLayer(o.T, hall ? Look.LayerHall : Look.LayerMoon);
            var p = hall ? Place.Hall(x, y + o.Lift + 0.03f, z) : Place.Moon(x, Mathf.Max(y, Field.Height(x, z)) + o.Lift + 0.03f, z);
            o.Body.isKinematic = false; o.Body.position = p; o.Body.rotation = o.Lying; o.T.SetPositionAndRotation(p, o.Lying); o.Body.linearVelocity = o.Body.angularVelocity = Vector3.zero; o.Body.WakeUp(); o.Asleep = false; o.State = Tool.Where.Loose; o.Quiet = Clock.Now + 0.8f; // settling into place makes no noise
        }

        // ---------- in and out of the hands ----------
        public bool Take(Tool o, Hand h)
        {
            if (o.State != Tool.Where.Loose || app.Work.Held[h.Side].What != Grab.Nothing) return false;
            app.Work.Held[h.Side] = new Held { What = Grab.Tool, Id = o.Id };
            o.Gripped = o.Big && app.Rig.VR && Vector3.Distance(h.T.position, o.T.position) < 0.52f; // heavy things are held where the hand closed on them
            if (o.Gripped) { o.GripAt = h.T.InverseTransformPoint(o.T.position); o.GripTurn = Quaternion.Inverse(h.T.rotation) * o.T.rotation; }
            o.State = Tool.Where.Held; o.Took = Clock.Now; o.Trail.Clear(); o.Body.isKinematic = true; o.Body.interpolation = RigidbodyInterpolation.None; o.T.SetParent(app.Rig.Space, true); Look.SetLayer(o.T, Look.LayerNear);
            if (!o.Decoy) app.Do("take", o.Id, "hand", h.Side); app.Sound.Play("click"); h.Buzz(0.7f, 50); return true;
        }
        public void Drop(Hand h, Vector3? speed = null, bool quiet = false)
        {
            var o = Tools[app.Work.Held[h.Side].Id]; app.Work.Held[h.Side] = default; var v = speed ?? Speed(o); o.InHall = app.Rig.InHall; o.T.SetParent(root, true); o.T.localScale = Vector3.one; Look.SetLayer(o.T, o.InHall ? Look.LayerHall : Look.LayerMoon);
            o.State = Tool.Where.Loose; o.Dropped = Clock.Now; o.Asleep = false; o.Body.isKinematic = false; o.Body.interpolation = RigidbodyInterpolation.Interpolate; o.Body.position = o.T.position; o.Body.rotation = o.T.rotation; o.Body.linearVelocity = Vector3.ClampMagnitude(v, 6); o.Body.angularVelocity = Vector3.zero; o.Body.WakeUp();
            if (!o.Decoy) { var w = o.Wire; app.Do("drop", o.Id, "x", w.x, "z", w.z); } if (!quiet) app.Sound.Play("click"); if (v.magnitude > 1.5f) h.Buzz(0.8f, 60);
        }
        // The held tool's speed over the last few frames: a fast hand throws.
        static Vector3 Speed(Tool o) { int n = o.Trail.Count; if (n < 2) return Vector3.zero; return (o.Trail[n - 1].Key - o.Trail[0].Key) / Mathf.Max(1e-3f, o.Trail[n - 1].Value - o.Trail[0].Value); }
        /// <summary>You came through an airlock: the jump is not a throw.</summary>
        public void Jumped() { foreach (var o in Tools.Values) o.Trail.Clear(); }

        public void Update(float dt)
        {
            var rig = app.Rig;
            for (int i = 0; i < 2; i++)
            {
                var h = rig.Hands[i]; var held = app.Work.Held[i];
                bool near = rig.VR && h.Present && held.What == Grab.Nothing && !h.Trigger && !h.Grip; if (palmShapes[i].enabled != near) palmShapes[i].enabled = near; // an open hand pushes things about
                if (near) { if (Vector3.Distance(palms[i].position, h.Point) > 0.4f) palms[i].position = h.Point; else palms[i].MovePosition(h.Point); }
                if (held.What != Grab.Tool) continue; var o = Tools[held.Id]; if (!h.Present) { Drop(h, Vector3.zero); continue; }
                var at = o.Gripped ? h.T.TransformPoint(o.GripAt) : h.T.position; var turn = o.Gripped ? h.T.rotation * o.GripTurn : h.T.rotation; float k = o.Big && rig.VR ? 1 - Mathf.Exp(-dt * HeavyLag) : 1;
                var s = rig.Space; o.T.localPosition = Vector3.Lerp(o.T.localPosition, s.InverseTransformPoint(at), k); o.T.localRotation = Quaternion.Slerp(o.T.localRotation, Quaternion.Inverse(s.rotation) * turn, k);
                o.Trail.Add(new KeyValuePair<Vector3, float>(o.T.position, Clock.Now)); if (o.Trail.Count > 4) o.Trail.RemoveAt(0);
            }
            var r = app.Surface.Rovers["hauler"].T; rover.MovePosition(r.TransformPoint(0, 0.75f, 0)); rover.MoveRotation(r.rotation);
            foreach (var o in Tools.Values)
            {
                if (o.State != Tool.Where.Loose) continue; var p = o.T.position; float floor = o.InHall ? Place.HallY : Place.Ground(p);
                if (p.y < floor - 1) { var w = o.Wire; if (o.InHall) { Room.Clamp(ref w.x, ref w.z); Lay(o, true, w.x, 0, w.z); } else Lay(o, false, w.x, 0, w.z); continue; } // it slipped through: back on the floor
                bool still = o.Body.IsSleeping(); if (still && !o.Asleep) AtRest(o); o.Asleep = still;
            }
        }
        // It came to rest. If it is somewhere new, tell the server, and so Mission Ops.
        void AtRest(Tool o)
        {
            if (o.Decoy || !app.Running) return; var w = o.Wire; var s = app.State.Tools != null && app.State.Tools.TryGetValue(o.Id, out var x) ? x : null;
            if (s != null && s.At == "loose" && s.Inside == o.InHall && Vector2.Distance(new Vector2(s.X, s.Z), new Vector2(w.x, w.z)) < 0.05f && Clock.Now - o.Dropped > 2) return;
            o.HasTold = true; o.TellsHall = o.InHall; o.Told = new Vector2(w.x, w.z); app.Do("rest", o.Id, "inside", o.InHall, "x", w.x, "y", w.y, "z", w.z);
        }
        void Struck(Tool o, float v, Vector3 p)
        {
            if (o.State != Tool.Where.Loose || v < 0.6f || o.InHall != app.Rig.InHall || Clock.Now < o.Quiet || Clock.Now < o.Hit + 0.09f) return; o.Hit = Clock.Now;
            if (!o.InHall && Vector3.Distance(p, app.Rig.Head) > 3) return; // outside you hear it through your boots, close by
            app.Sound.At(o.Mass > 5 ? "thud-heavy" : "thud", p, Mathf.Min(1, v / 3) * (o.InHall ? 1 : 0.35f)); if (!o.InHall) app.Surface.Puff(p, 6, 0.2f + Mathf.Min(0.4f, v * 0.1f));
        }

        // ---------- the server's word ----------
        public void Reset() { foreach (var h in app.Rig.Hands) if (app.Work.Held[h.Side].What == Grab.Tool) Drop(h, Vector3.zero, true); foreach (var o in Tools.Values) { o.Seen = ""; o.HasTold = false; o.Dropped = -9; if (o.Decoy) Lay(o, true, o.Home.x, o.Home.y, o.Home.z); } }
        public void Sync(GameState s)
        {
            if (s.Tools == null) return;
            foreach (var kv in s.Tools)
            {
                if (!Tools.TryGetValue(kv.Key, out var o)) continue; var t = kv.Value; string key = $"{t.At}|{t.Inside}|{t.X:0.00}|{t.Z:0.00}"; bool changed = key != o.Seen; o.Seen = key; int k = app.Work.HandOf(o.Id);
                if (t.At == "gone") { if (k >= 0) app.Work.Held[k] = default; if (o.State != Tool.Where.Gone) { o.State = Tool.Where.Gone; o.Body.isKinematic = true; o.T.SetParent(root, true); o.T.gameObject.SetActive(false); } }
                else if (o.State == Tool.Where.Gone) Lay(o, t.Inside, t.X, t.Y, t.Z); // restocked
                else if (t.At == "loose" && o.State == Tool.Where.Held) { if (Clock.Now - o.Took > 1.5f && k >= 0) { Drop(app.Rig.Hands[k], Vector3.zero, true); app.Sound.Play("refuse"); } } // it would not let us have it
                else if (t.At == "hand" && o.State == Tool.Where.Loose) { if (Clock.Now - o.Dropped > 2) { var w = o.Wire; app.Do("drop", o.Id, "x", w.x, "z", w.z); o.Dropped = Clock.Now; } } // it thinks we hold it: we do not
                else if (t.At == "loose" && o.State == Tool.Where.Loose && changed && Clock.Now - o.Dropped > 2.5f)
                {
                    var w = o.Wire; bool ours = o.HasTold && o.TellsHall == t.Inside && Vector2.Distance(o.Told, new Vector2(t.X, t.Z)) < 0.05f;
                    if (!ours && (o.InHall != t.Inside || Vector2.Distance(new Vector2(w.x, w.z), new Vector2(t.X, t.Z)) > 0.05f)) Lay(o, t.Inside, t.X, t.Y, t.Z);
                }
            }
        }

        // ---------- things to land on ----------
        void Statics()
        {
            var st = Look.Node("Solid_Hall", root); st.position = new Vector3(0, Place.HallY, 0); var mo = Look.Node("Solid_Moon", root);
            void Box(Transform t, float w, float h, float d, float x, float y, float z) { var c = t.gameObject.AddComponent<BoxCollider>(); c.center = Place.V(x, y, z); c.size = new Vector3(w, h, d); c.sharedMaterial = grit; }
            void Cell(Transform parent, float x, float z, float ry, bool inner, bool outer) // the walls of an airlock chamber
            {
                var t = Look.Node("Chamber", parent, Place.V(x, 0, z)); t.localRotation = Place.Yaw(ry); float W = Cfg.ChamberW, D = Cfg.ChamberD, H = Cfg.ChamberH;
                foreach (int s in new[] { -1, 1 }) Box(t, 0.1f, H, D + 0.1f, s * (W / 2 + 0.05f), H / 2, D / 2); Box(t, W, 0.1f, D, 0, H + 0.05f, D / 2); Box(t, W, 0.1f, D + 0.2f, 0, -0.05f, D / 2);
                if (inner) Box(t, W, H, 0.1f, 0, H / 2, -0.05f); if (outer) Box(t, W, H, 0.1f, 0, H / 2, D + 0.05f);
            }
            float rh = Room.Height, gap = Cfg.DoorHw + 0.02f; Box(st, 16, 0.2f, 24, 0, -0.1f, -6); Box(st, 16, 0.2f, 24, 0, rh + 0.1f, -6);
            void Wall(bool alongX, float at, float from, float to, float hole, int side)
            {
                var cuts = float.IsNaN(hole) ? new[] { from, to } : new[] { from, hole - gap, hole + gap, to };
                for (int n = 0; n < cuts.Length; n += 2) { float len = cuts[n + 1] - cuts[n], mid = (cuts[n] + cuts[n + 1]) / 2; if (len > 0.01f) { if (alongX) Box(st, len, rh, 0.2f, mid, rh / 2, at + side * 0.1f); else Box(st, 0.2f, rh, len, at + side * 0.1f, rh / 2, mid); } }
            }
            var S = Cfg.DoorOf("S"); var N = Cfg.DoorOf("N"); var E = Cfg.DoorOf("E"); var Wd = Cfg.DoorOf("W");
            Wall(true, Room.Z1, Room.X0, Room.X1, S.Hall.X, 1); Wall(false, Room.X0, Room.Z0, Room.Z1, Wd.Hall.Z, -1); Wall(false, Room.X1, Room.CZ0, Room.Z1, E.Hall.Z, 1);
            Wall(true, Room.Z0, Room.X0, Room.CX0, float.NaN, -1); Wall(false, Room.CX0, Room.CZ0, Room.Z0, float.NaN, -1); Wall(true, Room.CZ0, Room.CX0, Room.X1, N.Hall.X, -1);
            foreach (var s in Room.Solids) Box(st, s[1] - s[0], s[4], s[3] - s[2], (s[0] + s[1]) / 2, s[4] / 2, (s[2] + s[3]) / 2); foreach (var s in Room.Shelves) Box(st, s[1] - s[0], s[5] - s[4], s[3] - s[2], (s[0] + s[1]) / 2, (s[4] + s[5]) / 2, (s[2] + s[3]) / 2);
            foreach (var d in Cfg.Doors) { Cell(st, d.Hall.X, d.Hall.Z, d.Hall.Ry, false, true); Cell(mo, d.Out.X + Mathf.Sin(d.Out.Ry) * Cfg.Outset, d.Out.Z + Mathf.Cos(d.Out.Ry) * Cfg.Outset, d.Out.Ry, true, false); }
            Box(mo, 2.4f, 2.6f, 1.9f, -3.4f, 1.3f, 0); Box(mo, 5.2f, 2.8f, 2.9f, 4.8f, 1.4f, 0); var core = mo.gameObject.AddComponent<CapsuleCollider>(); core.center = new Vector3(0, 1, 0); core.radius = 2.5f; core.height = 8;
            // The ground, triangle for triangle as it is drawn.
            int w1 = Field.N + 1; var v = new Vector3[w1 * w1]; var ix = new int[Field.N * Field.N * 6]; for (int j = 0; j < w1; j++) for (int i = 0; i < w1; i++) v[j * w1 + i] = Place.Moon(i * Field.Step - Field.Half, Field.Lattice[j * w1 + i], j * Field.Step - Field.Half);
            for (int j = 0, n = 0; j < Field.N; j++) for (int i = 0; i < Field.N; i++) { int a = j * w1 + i, b = a + w1; foreach (int q in new[] { a, a + 1, b, a + 1, b + 1, b }) ix[n++] = q; }
            var g = new Mesh { name = "Ground_Solid", indexFormat = IndexFormat.UInt32, vertices = v, triangles = ix }; var gc = mo.gameObject.AddComponent<MeshCollider>(); gc.sharedMesh = g; gc.sharedMaterial = grit;
            var rb = Look.Node("Solid_Hauler", root, new Vector3(0, -20, 0)); var rc = rb.gameObject.AddComponent<BoxCollider>(); rc.size = new Vector3(2.2f, 1.2f, 3.2f); rover = rb.gameObject.AddComponent<Rigidbody>(); rover.isKinematic = true;
        }
    }
}
