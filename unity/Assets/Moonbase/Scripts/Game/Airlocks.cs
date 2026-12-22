using System.Collections.Generic;
using UnityEngine;

namespace Moonbase
{
    /// <summary>One airlock chamber, outside on the habitat or its twin in the hall. Inner hatch at z 0, outer hatch at z = depth.</summary>
    public sealed class Chamber
    {
        const float Open = 1.9f; public readonly string Id; public readonly Transform Root, Inner, Outer, GlassInner, GlassOuter; readonly Transform wheelIn, wheelOut, needle; readonly Material lamp; public float InnerT, OuterT;
        public Chamber(string id, Transform root)
        {
            Id = id; Root = root; Inner = Look.Get(root, "Hatch_Inner"); Outer = Look.Get(root, "Hatch_Outer"); wheelIn = Look.Get(root, "Wheel_Inner"); wheelOut = Look.Get(root, "Wheel_Outer");
            GlassInner = Look.Get(root, "Porthole_Inner"); GlassOuter = Look.Get(root, "Porthole_Outer"); needle = Look.Get(Look.Get(root, "Dial_Pressure"), "Needle"); lamp = Look.Own(Look.Get(root, "Lamp_Status"));
        }
        public void SetInner(float t) { InnerT = t; Inner.localRotation = Place.Yaw(-Open * t); wheelIn.localRotation = Quaternion.Euler(0, 0, -(1 - t) * 4 * Mathf.Rad2Deg); }
        public void SetOuter(float t) { OuterT = t; Outer.localRotation = Place.Yaw(Open * t); wheelOut.localRotation = Quaternion.Euler(0, 0, -(1 - t) * 4 * Mathf.Rad2Deg); }
        public void Lamp(Color c) => Look.Tint(lamp, c);
        public void Pressure(float p) => needle.localRotation = Quaternion.Euler(0, 0, -(180 * (0.75f - 1.5f * p) - 90));
        /// <summary>How it stands with nobody in it: open to where you are, with that side's air in it.</summary>
        public void Rest(bool hall) { SetInner(hall ? 1 : 0); SetOuter(hall ? 0 : 1); Pressure(hall ? 1 : 0); Lamp(Look.Green); }
        public bool Triggered(Vector3 l) => Mathf.Abs(l.x) <= Cfg.ChamberW / 2 - 0.15f && l.z >= 0.15f && l.z <= Cfg.ChamberD - 0.12f;
    }

    /// <summary>
    /// Walking between the Moon and the hall. Stand in a chamber: the hatch behind you shuts; with both shut you are moved to
    /// the identical chamber in the other place; the air hisses and the hatch in front opens.
    /// </summary>
    public sealed class Airlocks
    {
        public readonly Dictionary<string, Chamber> Moon = new Dictionary<string, Chamber>(), Hall = new Dictionary<string, Chamber>();
        enum Step { None, Close, Back, Repress, Open }
        Step step; string id; float t, dwell; bool armed = true, fromHall; readonly Rig rig; readonly App app;
        public bool Cycling => step != Step.None; public bool InChamber { get; private set; }

        public Airlocks(App app, Transform world, Transform hall)
        {
            this.app = app; rig = app.Rig; var hab = Look.Get(world, "Habitat");
            foreach (var d in Cfg.Doors) { Moon[d.Id] = new Chamber(d.Id, Look.Get(hab, "Airlock_" + d.Id)); Hall[d.Id] = new Chamber(d.Id, Look.Get(hall, "Airlock_" + d.Id)); }
            AllAtRest();
        }
        public void AllAtRest() { step = Step.None; dwell = 0; armed = true; foreach (var c in Moon.Values) c.Rest(false); foreach (var c in Hall.Values) c.Rest(true); }
        public Dictionary<string, Chamber> Here => rig.InHall ? Hall : Moon;
        static float Ease(float k) => k < 0.5f ? 2 * k * k : 1 - 2 * (1 - k) * (1 - k);
        static void Near(Chamber c, bool hall, float v) { if (hall) c.SetInner(v); else c.SetOuter(v); }
        void Noise(string kind, Chamber c, bool hall) => app.Sound.At(kind, c.Root.TransformPoint(0, 1.2f, hall ? 0 : Cfg.ChamberD), 1);

        public void Update(float dt)
        {
            if (step == Step.None)
            {
                Chamber at = null; foreach (var c in Here.Values) if (c.Triggered(c.Root.InverseTransformPoint(rig.Head))) { at = c; break; }
                if (at == null) { dwell = 0; armed = true; return; }
                if (!armed || app.Ride.On || (dwell += dt) < Cfg.Dwell) return;
                dwell = 0; armed = false; id = at.Id; step = Step.Close; t = 0; fromHall = rig.InHall; at.Lamp(Look.Amber); Noise("creak", at, fromHall); return;
            }
            var ch = Here[id]; t += dt;
            switch (step)
            {
                case Step.Close:
                    float k = Mathf.Min(1, t / Cfg.CloseT); Near(ch, fromHall, 1 - Ease(k));
                    if (t < Cfg.AbortT && !ch.Triggered(ch.Root.InverseTransformPoint(rig.Head))) { step = Step.Back; t = (1 - Ease(k)) * Cfg.CloseT; return; } // changed your mind
                    if (k < 1) return;
                    Noise("hatch", ch, fromHall); rig.Buzz(0.6f, 60); Swap(ch); step = Step.Repress; t = 0; app.Sound.Play("repress"); rig.Buzz(0.25f, Cfg.RepressT * 1000); break;
                case Step.Back: k = Mathf.Min(1, t / Cfg.CloseT); Near(ch, fromHall, Ease(k)); if (k >= 1) { ch.Lamp(Look.Green); step = Step.None; } break;
                case Step.Repress: k = Mathf.Min(1, t / Cfg.RepressT); ch.Pressure(rig.InHall ? k : 1 - k); if (k >= 1) { step = Step.Open; t = 0; Noise("creak", ch, rig.InHall); } break;
                case Step.Open: k = Mathf.Min(1, t / Cfg.OpenT); Near(ch, rig.InHall, Ease(k)); if (k >= 1) { ch.Lamp(Look.Green); step = Step.None; } break;
            }
        }
        void Swap(Chamber from)
        {
            bool toHall = !rig.InHall; var to = (toHall ? Hall : Moon)[from.Id];
            rig.Carry(to.Root.localToWorldMatrix * from.Root.worldToLocalMatrix); rig.Door = from.Id; rig.FloorY = toHall ? Place.HallY : 0; app.Show(toHall);
            from.Rest(!toHall); to.SetInner(0); to.SetOuter(0); to.Pressure(toHall ? 0 : 1); to.Lamp(Look.Amber); app.SendPose();
        }

        // ---------- walls ----------
        Chamber At(out Vector3 l)
        {
            bool hall = rig.InHall; l = default;
            foreach (var c in Here.Values) { l = c.Root.InverseTransformPoint(rig.Head); if (Mathf.Abs(l.x) < Cfg.ChamberW / 2 - 0.05f && l.z > (hall ? -0.45f : -0.1f) && l.z < Cfg.ChamberD + (hall ? 0.1f : 0.35f)) return c; }
            return null;
        }
        /// <summary>Keep the head out of walls, hatches, boulders and the habitat, and inside the field.</summary>
        public void Clamp()
        {
            InChamber = false; if (app.Ride.On) return;
            Vector3 l; Chamber c; if (Cycling) { c = Here[id]; l = c.Root.InverseTransformPoint(rig.Head); } else c = At(out l);
            if (c != null)
            {
                InChamber = true; float lim = l.z < 0.12f || l.z > Cfg.ChamberD - 0.12f ? Cfg.DoorHw - 0.12f : Cfg.ChamberW / 2 - 0.25f, x = Mathf.Clamp(l.x, -lim, lim), z = l.z;
                if (c.InnerT < 0.5f) z = Mathf.Max(z, 0.25f); if (c.OuterT < 0.5f) z = Mathf.Min(z, Cfg.ChamberD - 0.25f);
                if (x != l.x || z != l.z) rig.MoveHead(c.Root.TransformPoint(x, l.y, z)); return;
            }
            float wx = -rig.Head.x, wz = rig.Head.z;
            if (rig.InHall) { Room.Clamp(ref wx, ref wz); rig.MoveHead(new Vector3(-wx, 0, wz)); return; }
            float d = Mathf.Sqrt(wx * wx + wz * wz);
            if (d > Cfg.Bounds - 1) { wx *= (Cfg.Bounds - 1) / d; wz *= (Cfg.Bounds - 1) / d; } else if (d < Cfg.HabRadius && d > 0.01f) { wx *= Cfg.HabRadius / d; wz *= Cfg.HabRadius / d; }
            if (Field.InModule(wx, wz, out float dx, out float dz)) { wx += dx; wz += dz; }
            if (wx * wx + wz * wz > 144) Field.PushOut(ref wx, ref wz, 0.35f);
            rig.MoveHead(new Vector3(-wx, 0, wz));
            foreach (var o in Moon.Values) // the outside of a chamber is solid
            {
                l = o.Root.InverseTransformPoint(rig.Head); float side = Cfg.ChamberW / 2 + 0.3f;
                if (Mathf.Abs(l.x) < side && l.z > -0.3f && l.z < Cfg.ChamberD + 0.05f) rig.MoveHead(o.Root.TransformPoint(l.x < 0 ? -side : side, l.y, l.z));
            }
        }
    }

    /// <summary>Riding the Hauler: stand on its footplate, hold the rail, and the Technician drives.</summary>
    public sealed class Ride
    {
        readonly App app; readonly Rig rig; float at = -9, rumble; Matrix4x4? was; public bool On { get; private set; }
        public Ride(App app) { this.app = app; rig = app.Rig; }
        Transform Plate => app.Surface.Plate;
        public bool Stopped => app.State == null || !app.State.Rovers.TryGetValue("hauler", out var h) || Mathf.Abs(h.V) < 0.25f;
        float Far => Vector2.Distance(new Vector2(Plate.position.x, Plate.position.z), new Vector2(rig.Head.x, rig.Head.z));
        public float Floor => Plate.position.y;
        public string Cue => On ? (Stopped ? "cue-open-STEP OFF" : null) : !Stopped ? "cue-open-WAIT-dim" : Far > Cfg.MountReach ? "cue-open-CLOSER-dim" : "cue-open-RIDE";
        public void Reset() { On = false; was = null; }

        public bool Mount(Hand h)
        {
            if (On) return true; if (!app.Running || rig.InHall) return false;
            if (!Stopped || app.Drill.Carried) { app.Sound.Play("refuse"); return false; }
            if (Far > Cfg.MountReach) return false;
            app.Do("mount", true); On = true; at = Clock.Now; was = null; rig.MoveHead(Plate.position); rig.Vy = 0; rig.Grounded = true; rig.FloorY = Floor; app.Sound.At("clank", Plate.position, 1); h?.Buzz(1, 90); return true;
        }
        public void Dismount(float side)
        {
            if (!On || !Stopped) return; app.Do("mount", false); On = false; was = null; at = Clock.Now;
            var p = Plate.position + app.Surface.Rovers["hauler"].Heading * Vector3.left * (side >= 0 ? 1.4f : -1.4f); p.y = Place.Ground(p);
            rig.MoveHead(p); rig.Vy = 0; rig.Grounded = true; rig.FloorY = p.y; app.Surface.Puff(p, 14, 0.7f); app.Sound.At("thud-heavy", p, 0.6f); rig.Buzz(0.6f, 60);
        }
        /// <summary>The server's word, once it has had time to answer.</summary>
        public void Sync(GameState s) { if (!s.Running) { Reset(); return; } if (s.Riding != On && Clock.Now - at > 1.5f) { On = s.Riding; was = null; } }

        public void Update()
        {
            if (!On) return; var r = app.Surface.Rovers["hauler"]; var now = Matrix4x4.TRS(new Vector3(r.T.position.x, 0, r.T.position.z), r.Heading, Vector3.one);
            if (was != null) rig.Carry(now * was.Value.inverse); was = now;
            var l = now.inverse.MultiplyPoint3x4(rig.Head); var k = new Vector3(-Mathf.Clamp(-l.x, Cfg.PlateX - Cfg.PlateHw, Cfg.PlateX + Cfg.PlateHw), l.y, Mathf.Clamp(l.z, Cfg.PlateZ - Cfg.PlateHd, Cfg.PlateZ + Cfg.PlateHd)); rig.MoveHead(now.MultiplyPoint3x4(k)); rig.FloorY = Floor;
            float v = Mathf.Abs(r.V); if (v < 0.3f || Clock.Now < rumble) return;
            rumble = Clock.Now + 0.28f; app.Sound.Play("rumble", 0.4f + v * 0.24f); for (int i = 0; i < 2; i++) if (app.Work.Held[i].What == Grab.Rail) rig.Hands[i].Buzz(0.08f + v * 0.03f, 40);
        }
    }
}
