using System.Collections.Generic;
using UnityEngine;

namespace Moonbase
{
    /// <summary>
    /// The core drill. One hand on a grip holds on; the second, on the other grip, lifts it. Lower its foot over a rock still in
    /// the ground and it locks on, counts down on its five tubes, and the core comes up onto its tray. Let go by the Hauler's rack and it goes in.
    /// </summary>
    public sealed class Drill
    {
        const float Aim = 0.8f, Lock = 0.3f, Low = 0.22f, RackSnap = 0.5f, Lag = 12, HandleY = 0.82f;
        enum Mine { No, Hand, Rover, Site, Ground, Falling } // our word on it, until the server agrees
        Mine mine; float since, fall, motor, left = -1, leftAt, cuttings; bool fresh; Vector3 pos; float ry; int lit; string face = "";
        readonly App app; readonly Transform root, auger; readonly Material lamp, counter; readonly Transform ring; readonly Material ringMat; readonly HashSet<string> cores = new HashSet<string>();
        public readonly Transform T, Seat; public readonly Transform[] Grips; public string Orphan; float orphanAt = -9;
        public bool Carried => mine == Mine.Hand;

        public Drill(App app, Transform root)
        {
            this.app = app; this.root = root; T = MoonModel.Make("Drill", root, Look.LayerMoon); Seat = Look.Get(T, "Core_Seat"); Grips = new[] { Look.Get(T, "Handle_L"), Look.Get(T, "Handle_R") }; auger = Look.Get(T, "Auger"); lamp = Look.Own(Look.Get(T, "Lamp_Core"));
            counter = Art.Mat("drill-0"); var c = Look.Shape("Nixie_Count", Look.Card(), counter, T, Place.V(0, 0.99f, 0.02f)); c.transform.localScale = new Vector3(0.21f, 0.066f, 1);
            ringMat = Look.Flat(Look.Amber, null, 1, false, true); ring = Look.Shape("Ring_Drill", Look.Ring(0.88f), ringMat, root).transform; ring.gameObject.layer = Look.LayerMoon; ring.gameObject.SetActive(false);
        }
        GameState.Drill Server => app.Running ? app.State.World?.Drill : null;
        public bool Free { get { var d = Server; return d != null && !app.Rig.InHall && mine == Mine.No && d.At != "hand" && !(d.At == "site" && d.Left > 0); } }
        bool NearRack => Vector3.Distance(app.Surface.Rack.position, pos) < RackSnap;
        void Say(Mine m) { mine = m; since = Clock.Now; }
        void Empty() { for (int i = 0; i < 2; i++) if (app.Work.Held[i].What == Grab.Drill || app.Work.Held[i].What == Grab.Grip) app.Work.Held[i] = default; }

        public bool Lift()
        {
            if (!Free) return false; var held = app.Work.Held;
            for (int i = 0; i < 2; i++) if (held[i].What != Grab.Nothing && held[i].What != Grab.Grip) { app.Sound.Play("refuse"); return false; } // it takes both hands
            for (int i = 0; i < 2; i++) held[i] = new Held { What = Grab.Drill, K = held[i].K };
            pos = T.position; ry = Place.Ry(T.forward); fresh = true; Say(Mine.Hand); app.Do("drill", "take"); app.Sound.At("clank", pos, 0.8f); app.Rig.Buzz(0.8f, 70); return true;
        }
        public void Release() { if (NearRack) Stow(); else Drop(); }
        public void Stow() { Empty(); Say(Mine.Rover); app.Do("drill", "stow"); app.Sound.At("lock", app.Surface.Rack.position, 0.9f); app.Rig.Buzz(0.9f, 80); }
        public void Drop() { Empty(); Say(Mine.Falling); fall = 0; }
        public void Set(GameState.Sample s)
        {
            Empty(); pos = Place.OnGround(s.X, s.Z); ry = Place.Ry(app.Rig.Head - pos); Say(Mine.Site); app.Do("drill", "set", "id", s.Id, "ry", ry); app.Sound.At("lock", pos, 1); app.Surface.Puff(pos, 12, 0.5f); app.Rig.Buzz(1, 120);
        }
        /// <summary>From a desk: set it on the rock that was clicked, if that is close enough.</summary>
        public void SetFrom(GameState.Sample s) { var h = app.Rig.Head; if (Vector2.Distance(new Vector2(-h.x, h.z), new Vector2(s.X, s.Z)) > Cfg.DrillReach) app.Sound.Play("refuse"); else Set(s); }
        public void Reset() { Empty(); mine = Mine.No; cores.Clear(); lit = 0; }

        public void Sync(GameState s)
        {
            var d = s.World?.Drill; if (d == null) return; float age = Clock.Now - since;
            if (mine == Mine.Hand) { if (d.At != "hand" && age > 2) { Empty(); mine = Mine.No; app.Sound.Play("refuse"); } }
            else if (mine != Mine.No) { if (mine != Mine.Falling && (d.At == mine.ToString().ToLowerInvariant() || age > 2.5f)) mine = Mine.No; }
            else if (d.At == "hand" && !app.Rig.InHall && Clock.Now - orphanAt > 2) { orphanAt = Clock.Now; var h = app.Rig.Head; app.Do("drill", "put", "x", -h.x, "z", h.z); } // it thinks we carry it: stand it here
        }

        public void Update(float dt)
        {
            var rig = app.Rig; var d = Server; bool showRing = false; if (mine != Mine.No && rig.InHall) { Empty(); mine = Mine.No; } // carried through a hatch: the server stands it outside the door
            if (Carried)
            {
                Vector3 want; float turn; var a = rig.Hands[0]; var b = rig.Hands[1];
                if (!a.Present || !b.Present) { Drop(); }
                else
                {
                    if (rig.VR)
                    {   // upright between the hands, its face toward you
                        want = (a.Point + b.Point) / 2; var line = b.Point - a.Point; line.y = 0; var me = rig.Head - want; me.y = 0; var f = line.sqrMagnitude < 0.01f ? me : Vector3.Cross(line, Vector3.up); if (Vector3.Dot(f, me) < 0) f = -f; turn = Place.Ry(f); want.y -= HandleY;
                    }
                    else { want = rig.Head + rig.Fwd * 0.85f; want.y = rig.Head.y - 1.25f; turn = Place.Ry(-rig.Fwd); }
                    want.y = Mathf.Max(want.y, Place.Ground(want)); float k = fresh ? 1 : 1 - Mathf.Exp(-dt * Lag); fresh = false; pos = Vector3.Lerp(pos, want, k); ry += Mathf.Atan2(Mathf.Sin(turn - ry), Mathf.Cos(turn - ry)) * k;
                    GameState.Sample best = null; float bd = Aim; if (app.State.World != null) foreach (var s in app.State.World.Samples) { if (!Rocks.NeedsDrill(s)) continue; float q = Vector2.Distance(new Vector2(s.X, s.Z), new Vector2(-pos.x, pos.z)); if (q < bd) { bd = q; best = s; } }
                    if (best != null && rig.VR && bd < Lock && pos.y - Place.Ground(pos) < Low) Set(best);
                    else if (NearRack) { showRing = true; ring.position = app.Surface.Rack.position; ring.rotation = Quaternion.identity; ring.localScale = Vector3.one * 0.24f; Look.Tint(ringMat, Look.Green); }
                    else if (best != null) { showRing = true; ring.position = Place.OnGround(best.X, best.Z, 0.03f); ring.rotation = Quaternion.FromToRotation(Vector3.up, Place.Normal(best.X, best.Z)); ring.localScale = Vector3.one * 0.24f * (0.94f + Mathf.Sin(Clock.Now * 8) * 0.06f); Look.Tint(ringMat, bd < Lock || !rig.VR ? Look.Green : Look.Amber); }
                }
            }
            if (mine == Mine.Falling)
            {
                fall -= 1.62f * dt; pos.y += fall * dt; float g = Place.Ground(pos);
                if (pos.y <= g) { pos.y = g; if (Vector3.Distance(pos, rig.Head) < 5) app.Sound.At("thud-heavy", pos, 0.7f); app.Surface.Puff(pos, 14, 0.6f); app.Do("drill", "put", "x", -pos.x, "z", pos.z, "ry", ry); Say(Mine.Ground); }
            }
            if (ring.gameObject.activeSelf != showRing) ring.gameObject.SetActive(showRing);

            // Where it stands: our word while we have it, otherwise the server's.
            bool racked = mine == Mine.Rover || (mine == Mine.No && (d == null || d.At == "rover"));
            if (racked) { if (T.parent != app.Surface.Rack) { T.SetParent(app.Surface.Rack, false); T.localPosition = Vector3.zero; T.localRotation = Quaternion.identity; } }
            else { if (T.parent != root) T.SetParent(root, true); if (mine != Mine.No) T.SetPositionAndRotation(pos, Place.Yaw(ry)); else if (d.At != "hand") T.SetPositionAndRotation(Place.OnGround(d.X, d.Z), Place.Yaw(d.Ry)); }

            // At work: the tubes go out a second apart, the auger turns, the cuttings spill.
            float now = d != null && d.At == "site" && mine == Mine.No ? d.Left : 0; if (now != left) { left = now; leftAt = Clock.Now; } int show = left > 0 ? Mathf.Clamp(Mathf.CeilToInt(left - (Clock.Now - leftAt) - 1e-3f), 1, 5) : 0;
            if (face != "drill-" + show) { face = "drill-" + show; Art.Aim(counter, face); }
            bool near = !rig.InHall && Vector3.Distance(T.position, rig.Head) < 6, core = false;
            if (show != lit) { if (show > 0 && show < lit && near) app.Sound.At("tick", Seat.position, 0.8f); lit = show; }
            if (show > 0)
            {
                auger.localRotation = Quaternion.Euler(0, -Clock.Now * 16 * Mathf.Rad2Deg % 360, 0); if (near && Clock.Now > motor) { motor = Clock.Now + 0.28f; app.Sound.At("drill", T.position, 0.7f); }
                if (Clock.Now > cuttings) { cuttings = Clock.Now + 0.09f; float a = Random.value * 6.28f; var o = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); app.Surface.Kick(T.position + o * 0.12f, o * 0.5f + Vector3.up * (0.4f + Random.value * 0.5f)); }
            }
            if (app.Running && app.State.World != null) foreach (var s in app.State.World.Samples) if (s.At == "drill") { core = true; if (cores.Add(s.Id) && !rig.InHall) { app.Sound.At("core", Seat.position, 1); rig.Buzz(0.5f, 60); } }
            Look.Tint(lamp, show > 0 ? (Clock.Blink(2) ? Look.Amber : Look.AmberOff) : core ? Look.Green : Look.GreenOff);
        }
    }
}
