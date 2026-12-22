using UnityEngine;
using UnityEngine.InputSystem;

namespace Moonbase
{
    /// <summary>Moving, looking, and what the buttons do: walk, turn, hop, teleport, zoom, talk, and closing the hands (client/astronaut.js).</summary>
    public sealed class Body
    {
        const float Walk = 4, Helmet = 0.22f, TurnDrag = 0.1f, Teleport = 14;
        readonly App app; readonly Rig rig; readonly bool[] trig = new bool[2], grip = new bool[2], byGrip = new bool[2]; readonly Transform ring, ringBack; readonly Material ringMat; readonly LineRenderer ray;
        bool turned, helmet, wasE; float dragAt, hopAt = -9, gap0, zoom0, nextUse; bool dragging, pressing;
        public Body(App app)
        {
            this.app = app; rig = app.Rig; ringMat = Look.Flat(Look.Amber, null, 1); ring = Look.Shape("Teleport_Charge", Look.Ring(0.73f), ringMat, null).transform; ring.gameObject.layer = Look.LayerNear; ringBack = Look.Shape("Teleport_Ring", Look.Ring(0.96f), ringMat, null).transform; ringBack.gameObject.layer = Look.LayerNear; ring.gameObject.SetActive(false); ringBack.gameObject.SetActive(false);
            var t = Look.Node("Ray", rig.Hands[1].T); t.gameObject.layer = Look.LayerNear; ray = t.gameObject.AddComponent<LineRenderer>(); ray.sharedMaterial = Look.Flat(Look.InkDim, null, 1); ray.positionCount = 2; ray.startWidth = 0.003f; ray.endWidth = 0.001f; ray.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; ray.receiveShadows = false; ray.enabled = false;
        }

        public void Update(float dt)
        {
            bool ptt = false, wait = app.State != null && app.State.Phase == "lobby" && rig.VR; Vector2 go = rig.Hands[0].Stick; if (Mathf.Abs(go.x) < 0.15f) go.x = 0; if (Mathf.Abs(go.y) < 0.15f) go.y = 0;
            if (rig.VR) Hands(ref ptt); else Keys(ref ptt);
            app.Cuff.Follow(dt); if (rig.VR && app.Cuff.Reading) ptt = true; // raising the arm to read it and keying the radio are one action
            app.Radio.Keyed = ptt;
            if (rig.VR && !rig.Hands[1].Bare) { float x = rig.Hands[1].Stick.x; if (Mathf.Abs(x) > 0.6f && !turned) { turned = true; rig.Turn(Mathf.Sign(x) * 30); } if (Mathf.Abs(x) < 0.3f) turned = false; }
            if (app.Ride.On) { if (rig.VR && rig.Hands[0].Stick.magnitude > 0.7f) app.Ride.Dismount(rig.Hands[0].Stick.x); }
            else if (!wait) { var d = (rig.Fwd * go.y + rig.Right * go.x) * Walk * dt; rig.Shift(d.x, d.z); }
            app.Ride.Update();
            float floor = app.Ride.On ? app.Ride.Floor : rig.InHall ? Place.HallY : app.Locks.Cycling || app.Locks.InChamber ? 0 : Place.Ground(rig.Head);
            if (rig.Hands[1].Jump && rig.Grounded && !wait && !app.Ride.On) { rig.Vy = 2; rig.Grounded = false; }
            rig.Vy -= 1.62f * dt; float y = rig.FloorY + rig.Vy * dt; if (rig.Grounded && y - floor < 0.3f) y = floor; if (y <= floor) { y = floor; rig.Vy = 0; rig.Grounded = true; } else rig.Grounded = false; rig.FloorY = y; // a hop is a slow lunar arc; walking downhill stays on the slope
            app.Locks.Update(dt); app.Locks.Clamp();
        }

        // ---------- a headset ----------
        void Hands(ref bool ptt)
        {
            var a = rig.Hands[0]; var b = rig.Hands[1];
            for (int i = 0; i < 2; i++)
            {
                var h = rig.Hands[i]; if (!h.Present) { if (h.Closed) { h.Closed = false; app.Work.Open(i); } h.Pinched = h.Zoomed = trig[i] = grip[i] = false; if (i == 0) dragging = false; continue; }
                if (h.Closed && app.Work.Held[i].What == Grab.Nothing) h.Closed = false; // what it held was taken from it
                bool t = h.Trigger, g = h.Grip;
                if (g && !grip[i] && !h.Closed && app.Work.Close(i)) { h.Closed = true; byGrip[i] = true; } if (!g && grip[i] && h.Closed && byGrip[i]) { h.Closed = false; app.Work.Open(i); }
                if (t && !trig[i]) Press(i, h, rig.Hands[1 - i]); if (!t && trig[i]) Release(i, h); trig[i] = t; grip[i] = g;
            }
            if (a.Zoomed && b.Zoomed) app.Portals.SetZoom(zoom0 * Gap() / gap0); else if (app.Portals.Zooming) { app.Portals.Zooming = false; if (app.Portals.Zoom < 1.15f) app.Portals.SetZoom(1); }
            if (a.Present && !a.Bare && a.Trigger && !a.Closed) ptt = true;
            if (a.Present && a.Bare) { helmet = Vector3.Distance(a.Tip ?? a.Point, rig.Head) < (helmet ? Helmet + 0.08f : Helmet); ptt |= helmet; if (dragging) { float x = Side(a), d = x - dragAt; if (Mathf.Abs(d) > TurnDrag) { rig.Turn(Mathf.Sign(d) * 30); dragAt = Side(a); } } } else helmet = false;
            if (pressing && b.Trigger && !b.Closed) { if (Clock.Now >= nextUse) { nextUse = Clock.Now + 0.09f; app.Work.Use(b.RayFrom, b.RayDir, 1.6f, 1, true); } } else pressing = false; // holding it keeps brushing or welding
            // Where a bare right hand would take you, if you let go of the pinch now.
            bool show = false; Vector3 at = default; if (b.Present && b.Bare && !b.Closed && !b.ExitAim && !app.Portals.Zooming && !app.Ride.On && app.State?.Phase != "lobby" && app.Work.Pointed(b.RayFrom, b.RayDir, 1.6f) == null) show = Land(b, out at);
            if (ring.gameObject.activeSelf != show) { ring.gameObject.SetActive(show); ringBack.gameObject.SetActive(show); } if (show) { float k = Charge; ring.position = ringBack.position = at + Vector3.up * 0.03f; ringBack.localScale = Vector3.one * 0.3f; ring.localScale = Vector3.one * 0.3f * Mathf.Max(0.05f, k); var c = Look.Amber; c.a = k < 1 ? 0.45f : 0.85f; Look.Tint(ringMat, c); }
            ray.enabled = b.Present && app.Work.Held[1].What == Grab.Nothing; if (ray.enabled) { ray.SetPosition(0, b.RayFrom + b.RayDir * 0.05f); ray.SetPosition(1, b.RayFrom + b.RayDir * 1.2f); }
        }
        void Press(int i, Hand h, Hand other)
        {
            if (h.Closed) return; if (app.Work.Close(i)) { h.Closed = true; byGrip[i] = false; return; } h.Pinched = true;
            if (h.Bare && other.Present && other.Bare && other.Pinched) { h.Zoomed = other.Zoomed = true; dragging = false; gap0 = Gap(); zoom0 = app.Portals.Zoom; app.Portals.Zooming = true; return; }
            if (i == 0) { if (h.Bare) { dragging = true; dragAt = Side(h); } return; }
            if (h.Bare || h.ExitAim) return; // a bare hand acts when the pinch lets go
            if (app.Work.Use(h.RayFrom, h.RayDir, 1.6f, i, false) == null) return; if (app.Work.Held[i].What != Grab.Nothing) { h.Closed = true; byGrip[i] = false; } else { pressing = true; nextUse = Clock.Now + 0.1f; }
        }
        void Release(int i, Hand h)
        {
            if (h.Closed) { if (!byGrip[i]) { h.Closed = false; app.Work.Open(i); } h.Pinched = false; return; } bool act = h.Pinched && !h.Zoomed; h.Pinched = h.Zoomed = false; if (i == 0) { dragging = false; return; }
            if (!h.Bare || !act || h.ExitAim) return; var t = app.Work.Pointed(h.RayFrom, h.RayDir, 1.6f); if (t != null) { if (!t.Pickup) app.Work.Use(h.RayFrom, h.RayDir, 1.6f, i, false); return; } // a pinch that has let go cannot hold what it pointed at
            if (Charge >= 1 && !app.Ride.On && app.State?.Phase != "lobby" && Land(h, out var at)) { hopAt = Clock.Now; rig.MoveHead(at); if (!rig.InHall) { rig.Grounded = true; rig.Vy = 0; rig.FloorY = at.y; } }
        }
        float Side(Hand h) => Vector3.Dot(h.Point - rig.Head, rig.Right); float Gap() => Mathf.Max(0.1f, Vector3.Distance(rig.Hands[0].Point, rig.Hands[1].Point)); float Charge => Mathf.Min(1, (Clock.Now - hopAt) / Cfg.HopRecharge);
        bool Land(Hand h, out Vector3 at)
        {
            at = default; if (app.Locks.Cycling || app.Locks.InChamber) return false;
            for (float t = 0.3f; t <= Teleport; t += 0.15f)
            {
                var p = h.RayFrom + h.RayDir * t; float g = rig.InHall ? Place.HallY : Place.Ground(p); if (p.y > g) continue; at = new Vector3(p.x, g, p.z);
                return rig.InHall ? Room.Walkable(-p.x, p.z) : Field.Standable(-p.x, p.z);
            }
            return false;
        }

        // ---------- a desk ----------
        void Keys(ref bool ptt)
        {
            ray.enabled = false; if (ring.gameObject.activeSelf) { ring.gameObject.SetActive(false); ringBack.gameObject.SetActive(false); } var k = Keyboard.current; var m = Mouse.current; if (k == null || m == null) return; ptt = k.tabKey.isPressed; var f = rig.Cam.transform.forward;
            if (Cursor.lockState == CursorLockMode.Locked) { if (m.leftButton.wasPressedThisFrame) { app.Work.Use(rig.Head, f, 3.2f, -1, false); nextUse = Clock.Now + 0.1f; } else if (m.leftButton.isPressed && Clock.Now >= nextUse) { nextUse = Clock.Now + 0.09f; app.Work.Use(rig.Head, f, 3.2f, -1, true); } }
            bool e = k.eKey.isPressed; if (e && !wasE) { if (app.Ride.On) app.Ride.Dismount(-1); else if (!app.Work.KeyTake()) app.Ride.Mount(null); } if (!e && wasE) app.Work.KeyLetGo(); wasE = e;
            if (k.qKey.wasPressedThisFrame) app.Work.PutDown(); if (k.fKey.wasPressedThisFrame) app.Work.Patch(); if (k.gKey.wasPressedThisFrame) app.Work.PullCord(); if (k.escapeKey.wasPressedThisFrame) Cursor.lockState = CursorLockMode.None;
            float s = m.scroll.ReadValue().y; if (s != 0) app.Portals.SetZoom(app.Portals.Zoom + Mathf.Sign(s) * 0.5f);
        }
    }
}
