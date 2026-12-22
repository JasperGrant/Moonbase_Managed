using UnityEngine;

namespace Moonbase
{
    /// <summary>The boards in the hall (flight status, mission, briefing), the result board, and Mission Control's waypoint beacon.</summary>
    public sealed class Boards
    {
        sealed class Mark { public Transform Root, Disc, Chevron; public Material DiscMat, InnerMat; public float Lift; }
        readonly App app; readonly Transform status, brief, result; readonly Face face, end; string key = "", endKey = ""; bool go; readonly Mark outside, inside; int seen = -1;

        public Boards(App app, Transform hall)
        {
            this.app = app; var steel = Look.Paint(Look.Console, 0.7f, 0.35f); status = Look.Node("Board_Status", hall, Place.V(0, 0, Cfg.Spawn.Z - 1.9f));
            Look.Shape("Back", Look.Box(1.06f, 0.69f, 0.06f, 0.008f), steel, status, new Vector3(0, 1.62f, 0)); Look.Shape("Post", Look.Lathe("Post", new[] { new Vector2(0, 0), new Vector2(0.18f, 0), new Vector2(0.18f, 0.03f), new Vector2(0.04f, 0.06f), new Vector2(0.03f, 1.3f), new Vector2(0, 1.3f) }, 16), steel, status); face = new Face("Face", status, 768, 480, 1, new Vector3(0, 1.62f, 0.032f));
            brief = Look.Node("Board_Brief", status, Place.V(1.6f, 0, 0.55f)); brief.localRotation = Place.Yaw(-0.55f); Look.Shape("Back", Look.Box(1.56f, 1.46f, 0.06f, 0.008f), steel, brief, new Vector3(0, 1.5f, 0)); foreach (int x in new[] { -1, 1 }) Look.Shape("Leg", Look.Lathe("Leg", new[] { new Vector2(0, 0), new Vector2(0.12f, 0), new Vector2(0.12f, 0.025f), new Vector2(0.03f, 0.05f), new Vector2(0.025f, 0.8f), new Vector2(0, 0.8f) }, 12), steel, brief, new Vector3(0.6f * x, 0, 0));
            var card = Look.Shape("Face", Look.Card(), Art.Mat("brief"), brief, new Vector3(0, 1.5f, 0.032f)); card.transform.localScale = new Vector3(1.5f, 1.4f, 1); result = Look.Node("Board_Result", null); result.gameObject.layer = Look.LayerNear; end = new Face("Face", result, 768, 480, 1.2f, default, true); result.gameObject.SetActive(false);
            outside = Beacon("Waypoint_Surface", Look.LayerMoon, 30, 0.18f, Cfg.WaypointReach); inside = Beacon("Waypoint_Hall", Look.LayerHall, 2.6f, 0.05f, 0.36f);
        }

        public void Update()
        {
            var s = app.State; bool lobby = s != null && s.Phase == "lobby", now = lobby && s.AstronautGo; if (now && !go) { app.Sound.Play("go"); app.Rig.Buzz(0.8f, 120); } go = now;
            bool show = lobby || app.Running; if (status.gameObject.activeSelf != show) status.gameObject.SetActive(show); if (brief.gameObject.activeSelf != lobby) brief.gameObject.SetActive(lobby); if (show) Draw(s, lobby); Result(); Way(s);
        }
        void Draw(GameState s, bool lobby)
        {
            int n = lobby && s.Countdown != null ? Mathf.Max(1, Mathf.CeilToInt(s.Countdown.Value)) : -1; string lamps = ""; foreach (var r in new[] { "astronaut", "ops", "sci", "tech" }) lamps += GameState.Covers(s.Ready, r) ? 'g' : GameState.Covers(s.Crew, r) ? 'a' : '-'; bool dark = !s.Powered || s.Dark;
            string k = lobby ? $"L{lamps}{n}{go}{s.Suited}" : $"M{s.Banked}/{s.Wanted}{dark}"; if (k == key) return; key = k; face.Clear();
            if (lobby)
            {
                face.Pic("board-status", 384, 240); for (int i = 0; i < 4; i++) face.Pic(lamps[i] == 'g' ? "jewel-green-1" : lamps[i] == 'a' ? "jewel-amber-1" : "jewel-green-0", 132 + i * 168, 150, 1.1f);
                string d = n < 0 ? "--" : n.ToString("00"); face.Nixie(d, 332, 304, 108, 104).Text("bold", n >= 0 ? "LAUNCH" : go ? "GO FOR EVA" : s.Suited ? "AWAIT GO FROM MISSION OPS" : "NOT SUITED", 384, 412, 28, go ? Look.Green : Look.Ink);
            }
            else face.Pic("board-mission", 384, 240).Text("bold", $"BRING {s.Wanted} SAMPLES HOME", 384, 140, 32, Look.Ink).Nixie(s.Banked.ToString(), 244, 258, 108, 60).Nixie(s.Wanted.ToString(), 524, 258, 108, 60).Text("bold", dark ? "BASE DARK: NO REFILL" : "OXYGEN REFILLS IN HERE", 384, 400, 28, dark ? Look.Amber : Look.Ink);
            face.Apply();
        }
        /// <summary>The mission is over: a board in the world, 1.4 m in front of the astronaut, that stays where it appeared.</summary>
        public void Stand() { var r = app.Rig; result.position = r.Head + r.Fwd * 1.4f + Vector3.down * 0.05f; result.rotation = Quaternion.LookRotation(-r.Fwd); }
        void Result()
        {
            var d = app.Debrief; if (result.gameObject.activeSelf != (d != null)) result.gameObject.SetActive(d != null); if (d == null) { endKey = ""; return; } string k = d.Won + "|" + d.Score + "|" + d.Reason; if (k == endKey) return; endKey = k;
            end.Clear().Pic(d.Won ? "board-won" : "board-lost", 384, 240).Text("bold", d.Reason ?? "", 384, 288, 28, Look.Ink).Nixie(d.Score.ToString(), 414, 352, 40, 27).Apply();
        }

        // ---------- the waypoint ----------
        Mark Beacon(string name, int layer, float height, float radius, float ring)
        {
            var t = Look.Node(name, null); t.gameObject.layer = layer; var m = new Mark { Root = t, Lift = ring * 0.8f }; float s = ring * 0.5f; var c = Look.Amber; c.a = 0.4f; var col = Art.Mat("fade", 1); Look.Tint(col, c); col.SetFloat("_Cull", 0);
            Look.Shape("Column", Look.Pipe(), col, t).transform.localScale = new Vector3(radius, height, radius); m.DiscMat = Look.Flat(Look.Amber, null, 1); m.Disc = Look.Shape("Ring", Look.Ring(0.86f), m.DiscMat, t, new Vector3(0, 0.02f, 0)).transform; m.Disc.localScale = Vector3.one * ring; m.InnerMat = Look.Flat(Look.Amber, null, 1); Look.Shape("Ring_Inner", Look.Ring(0.83f), m.InnerMat, t, new Vector3(0, 0.02f, 0)).transform.localScale = Vector3.one * ring * 0.36f;
            m.Chevron = Look.Node("Chevron", t); Look.Shape("Point", Look.Lathe("Chevron", new[] { new Vector2(0, -0.4f), new Vector2(0.5f, 0.4f), new Vector2(0, 0.4f) }, 4), Look.Flat(Look.Amber), m.Chevron).transform.localScale = Vector3.one * s; Look.Shape("Collar", Look.Lathe("Collar", new[] { new Vector2(0, 0.38f), new Vector2(0.52f, 0.38f), new Vector2(0.52f, 0.46f), new Vector2(0, 0.46f) }, 4), Look.Flat(Look.AmberOff), m.Chevron).transform.localScale = Vector3.one * s; t.gameObject.SetActive(false); return m;
        }
        void Way(GameState s)
        {
            var w = app.Running ? s.Way : null; bool hall = app.Rig.InHall; foreach (var x in new[] { outside, inside }) { bool on = w != null && x == (hall ? inside : outside); if (x.Root.gameObject.activeSelf != on) x.Root.gameObject.SetActive(on); }
            if (w == null) { seen = -1; return; } var m = hall ? inside : outside; Vector3 at; var S = Cfg.DoorOf("S");
            if (w.Inside != hall) { float d = Cfg.Outset + Cfg.ChamberD + 1.2f; at = hall ? Place.Hall(S.Hall.X, 0, S.Hall.Z - 0.9f) : Place.OnGround(S.Out.X + Mathf.Sin(S.Out.Ry) * d, S.Out.Z + Mathf.Cos(S.Out.Ry) * d); } // in the other place: this door is the way
            else if (w.Tool != null && app.Kit.Tools.TryGetValue(w.Tool, out var o) && o.State != Tool.Where.Gone && o.InHall == hall) { at = o.T.position; at.y = hall ? at.y - 0.06f : Place.Ground(at); }
            else at = hall ? Place.Hall(w.X, w.Y, w.Z) : Place.OnGround(w.X, w.Z);
            float b = 0.5f + 0.5f * Mathf.Sin(Clock.Now * Mathf.PI * 1.4f); m.Root.position = at; var c = Look.Amber; c.a = 0.55f + 0.3f * b; Look.Tint(m.DiscMat, c); c.a = 0.35f + 0.3f * (1 - b); Look.Tint(m.InnerMat, c); m.Chevron.localPosition = new Vector3(0, m.Lift * (1 + 0.12f * Mathf.Sin(Clock.Now * 2.2f)), 0); m.Chevron.localRotation = Place.Yaw(Clock.Now * 0.8f % 6.2832f);
            if (w.N != seen) { seen = w.N; app.Sound.At("ping", at, 1); app.Rig.Buzz(0.3f, 40); }
        }
    }
}
