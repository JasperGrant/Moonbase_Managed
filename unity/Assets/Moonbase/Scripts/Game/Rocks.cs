using System.Collections.Generic;
using UnityEngine;

namespace Moonbase
{
    /// <summary>The rock samples: where each one is drawn, picking them up, and letting them go into a cup, the port or onto the ground.</summary>
    public sealed class Rocks
    {
        sealed class Rock { public Transform T, Stain; public float Up = -1; public bool Seen; }
        sealed class Fall { public string Id; public Vector3 P, V; public bool Sent, Hall; public float At; }
        readonly App app; readonly Transform root, looks; readonly Dictionary<string, Rock> rocks = new Dictionary<string, Rock>(); readonly List<Fall> falling = new List<Fall>(); readonly Dictionary<string, float> asked = new Dictionary<string, float>();
        readonly Material stain; readonly Vector3[] was = new Vector3[2], speed = new Vector3[2];
        public Rocks(App app, Transform root) { this.app = app; this.root = root; looks = MoonModel.Make("Samples", root, Look.LayerMoon); looks.gameObject.SetActive(false); stain = Art.Mat("stain", 1); Look.Tint(stain, Color.white, 0.6f); }

        static float Hash(string id) { int h = 7; foreach (char c in id) h = (h * 31 + c) % 9973; return h / 9973f; }
        public static float Size(string id) => 0.17f + Hash(id) * 0.12f;
        public static bool NeedsDrill(GameState.Sample s) => s.At == "ground" && !s.Inside && !s.Cored;
        public bool Reachable(GameState.Sample s) => app.Rig.InHall ? s.At == "ground" && s.Inside : (s.At == "ground" && !s.Inside) || s.At == "tray" || s.At == "drill";
        public Vector3 At(GameState.Sample s)
        {
            if (s.Inside) return Place.Hall(s.X, Size(s.Id) * 0.3f, s.Z);
            if (s.At == "tray" && s.Slot >= 0 && s.Slot < 4) return app.Surface.Cups[s.Slot].position + Vector3.up * 0.09f;
            return s.At == "drill" ? app.Drill.Seat.position : Place.OnGround(s.X, s.Z, Size(s.Id) * 0.3f);
        }
        public bool Mine(string id) => app.Work.HandOf(id) >= 0 || falling.Exists(f => f.Id == id);
        public bool Free(int slot) => app.State?.World != null && !app.State.World.Tray[slot];

        public bool Pick(string id, Hand h)
        {
            var s = app.State.Find(id); if (s == null) return false; app.Work.Held[h.Side] = new Held { What = Grab.Sample, Id = id }; asked[id] = Clock.Now; var p = At(s);
            if (s.At == "ground" && !s.Inside) { app.Surface.Puff(p, 8, 0.4f); app.Sound.At("scrape", p, 0.8f); } else app.Sound.Play("clink"); h.Buzz(0.5f, 40); app.Do("pick", id); return true;
        }
        public void LetGo(Hand h, Vector3? to = null)
        {
            string id = app.Work.Held[h.Side].Id; app.Work.Held[h.Side] = default; asked.Remove(id); var p = to ?? (app.Rig.VR ? h.Point : app.Rig.Head + app.Rig.Fwd * 0.5f + Vector3.down * 0.5f);
            if (!app.Rig.InHall)
            {
                int slot = -1; float best = 0.22f; for (int n = 0; n < 4; n++) { float d = Vector3.Distance(app.Surface.Cups[n].position + Vector3.up * 0.08f, p); if (d < best && Free(n)) { best = d; slot = n; } }
                if (slot >= 0) { app.Do("tray", id, "slot", slot); app.Sound.Play("clink"); h.Buzz(0.6f, 50); return; }
            }
            else if (Vector3.Distance(app.Hall.Mouth, p) < 0.35f) { app.Do("bank", id); app.Sound.At("lid", app.Hall.Mouth, 1); h.Buzz(0.8f, 80); return; }
            falling.Add(new Fall { Id = id, P = p, V = app.Rig.VR ? Vector3.ClampMagnitude(speed[h.Side], 5) : Vector3.zero, At = Clock.Now, Hall = app.Rig.InHall });
        }
        void Put(string id, Vector3 p) => app.Do("put", id, "x", -p.x, "z", p.z); // the hall's own coordinates are the same but for the height

        public void Reset() { falling.Clear(); asked.Clear(); }
        public void Sync(GameState s)
        {
            if (s.World == null) return;
            foreach (var id in new List<string>(asked.Keys))
            {
                var x = s.Find(id); if (x != null && x.At == "hand") asked.Remove(id);
                else if (Clock.Now - asked[id] > 3) { asked.Remove(id); int k = app.Work.HandOf(id); if (k >= 0) app.Work.Held[k] = default; app.Sound.Play("refuse"); } // out of reach, or both hands full
            }
            foreach (var id in s.Carry) if (!Mine(id) && !asked.ContainsKey(id)) Put(id, app.Rig.Head); // it thinks we carry it: we do not
            falling.RemoveAll(f => f.Sent && (s.Find(f.Id) is var x && (x == null || x.At != "hand") || Clock.Now - f.At > 3));
        }

        public void Update(float dt)
        {
            foreach (var h in app.Rig.Hands)
            {
                int i = h.Side; if (h.Present && dt > 0) { speed[i] = Vector3.Lerp(speed[i], (h.Point - was[i]) / dt, 0.5f); was[i] = h.Point; }
                if (!h.Present && app.Work.Held[i].What == Grab.Sample) LetGo(h, was[i]);
            }
            foreach (var f in falling)
            {
                if (f.Sent) continue; f.V.y -= 1.62f * dt; f.P += f.V * dt;
                if (f.Hall) { float x = -f.P.x, z = f.P.z; Room.Clamp(ref x, ref z); if (Mathf.Abs(x + f.P.x) > 1e-4f || Mathf.Abs(z - f.P.z) > 1e-4f) { f.P.x = -x; f.P.z = z; f.V.x = f.V.z = 0; } }
                float floor = (f.Hall ? Place.HallY : Place.Ground(f.P)) + Size(f.Id) * 0.3f; if (f.P.y > floor) continue;
                f.P.y = floor; f.Sent = true; if (!f.Hall) app.Surface.Puff(f.P, 8, 0.5f); if (Vector3.Distance(f.P, app.Rig.Head) < 4) app.Sound.At("thud", f.P, 0.4f); Put(f.Id, f.P);
            }
        }
        /// <summary>Stand every sample where it is. Last thing in the frame, once the hands, the drill and the rover are placed.</summary>
        public void Draw()
        {
            foreach (var r in rocks.Values) r.Seen = false;
            var w = app.Running ? app.State.World : null;
            if (w != null) foreach (var s in w.Samples)
                {
                    int hand = app.Work.HandOf(s.Id); var f = falling.Find(x => x.Id == s.Id); if (hand < 0 && f == null && s.At == "hand") continue;
                    if (!rocks.TryGetValue(s.Id, out var r))
                    {
                        var src = Look.Seek(looks, s.Look); if (src == null) continue; r = rocks[s.Id] = new Rock { T = Object.Instantiate(src.gameObject, root).transform }; r.T.name = "Sample_" + s.Id; float h = Hash(s.Id + "r");
                        r.T.rotation = Quaternion.AngleAxis(h * 0.6f * Mathf.Rad2Deg, Vector3.right) * Quaternion.AngleAxis(-h * 6.28f * Mathf.Rad2Deg, Vector3.up) * Quaternion.AngleAxis(-(h - 0.5f) * 0.5f * Mathf.Rad2Deg, Vector3.forward);
                        if (s.Look == "ochre-beads") { r.Stain = Look.Shape("Stain", Look.Card(), stain, root).transform; r.Stain.localScale = Vector3.one * 0.6f * (1 + h); }
                    }
                    r.Seen = true; r.T.gameObject.SetActive(true); float size = Size(s.Id); Vector3 p; int layer = s.Inside ? Look.LayerHall : Look.LayerMoon;
                    if (hand >= 0) { p = app.Rig.Hands[hand].Point + Vector3.down * 0.03f; layer = Look.LayerNear; } else if (f != null) { p = f.P; layer = Look.LayerNear; }
                    else
                    {
                        p = At(s); if (s.At == "tray" || s.At == "drill") size = Mathf.Min(size, 0.13f);
                        if (s.At == "drill") { if (r.Up < 0) r.Up = Clock.Now; float k = Mathf.Min(1, (Clock.Now - r.Up) / 0.9f); p = Vector3.Lerp(app.Drill.T.TransformPoint(0, 0.03f, 0), p, 1 - (1 - k) * (1 - k)); } else r.Up = -1; // up the barrel onto the tray
                    }
                    r.T.position = p; r.T.localScale = Vector3.one * size; if (r.T.gameObject.layer != layer) Look.SetLayer(r.T, layer);
                    if (r.Stain != null) { bool on = s.At == "ground" && !s.Inside && hand < 0 && f == null; r.Stain.gameObject.SetActive(on); if (on) { Look.SetLayer(r.Stain, Look.LayerMoon); r.Stain.SetPositionAndRotation(Place.OnGround(s.X, s.Z, 0.012f), Quaternion.LookRotation(Place.Normal(s.X, s.Z))); } }
                }
            List<string> gone = null; foreach (var kv in rocks) if (!kv.Value.Seen) (gone = gone ?? new List<string>()).Add(kv.Key);
            if (gone != null) foreach (var id in gone) { Object.Destroy(rocks[id].T.gameObject); if (rocks[id].Stain != null) Object.Destroy(rocks[id].Stain.gameObject); rocks.Remove(id); }
        }
    }
}
