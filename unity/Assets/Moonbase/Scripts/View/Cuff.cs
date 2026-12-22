using UnityEngine;

namespace Moonbase
{
    /// <summary>
    /// The instrument cluster on the left forearm: oxygen, clock, radio, warnings, hands, samples, zoom, one line of label tape,
    /// and the EXIT button. The only gauges the astronaut has (client/arm.js).
    /// </summary>
    public sealed class Cuff
    {
        const float Wrist = 0.125f, Az = -0.073f, UpperLen = 0.36f, FaceW = 0.17f, FaceH = FaceW * 374 / 640;
        static readonly Matrix4x4 OnController = Place.Fit(0.6f, new Vector3(0, 0, -1), new Vector3(0, -1, 0), new Vector3(-1, 0, 0), new Vector3(Wrist + 0.172f, 0, Az)), OnHand = Place.Fit(0, new Vector3(0, 0, -1), new Vector3(-1, 0, 0), new Vector3(0, 1, 0), new Vector3(Wrist + 0.05f, 0, Az));
        readonly App app; readonly Rig rig; readonly Transform root, upper, cap; readonly Material exit, strip; readonly Quaternion upperRest; readonly Vector3 capRest; readonly Face face; readonly Guide guide = new Guide(); string key = "";
        float raise, lost = 9, readFor, held, tipLost; bool touched, gone; public bool Reading { get; private set; } public bool Shown => root.gameObject.activeSelf; public float Raise => raise;

        public Cuff(App app)
        {
            this.app = app; rig = app.Rig; root = MoonModel.Make("Arm", rig.Space, Look.LayerNear); root.name = "Arm_Left"; upper = Look.Get(root, "Upper"); upperRest = upper.localRotation; exit = Look.Own(Look.Get(root, "Lamp_Exit")); strip = Look.Own(Look.Get(root, "Lamp_Radio")); cap = Look.Get(root, "Cap"); capRest = cap.localPosition;
            face = new Face("Face", root, 640, 374, FaceW, new Vector3(0, 0, 0.0004f)); face.T.gameObject.layer = Look.LayerNear;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true)) foreach (var m in r.sharedMaterials) if (m != null && m.renderQueue < 3000) m.renderQueue = 2400; // after the scope, which is drawn over everything else
        }

        // ---------- where it is ----------
        public void Follow(float dt)
        {
            if (!rig.VR)
            {   // a desk: Tab swings the arm up in front of the face
                raise += ((app.Radio.Keyed || app.Debrief != null ? 1 : 0) - raise) * (1 - Mathf.Exp(-dt * 11)); if (raise < 0.004f && !app.Radio.Keyed && app.Debrief == null) raise = 0; Show(raise > 0); if (raise <= 0) return;
                float e = raise * raise * (3 - 2 * raise); root.position = rig.Eye.TransformPoint(Vector3.Lerp(Place.V(-0.16f, -0.58f, -0.24f), Place.V(0.01f, -0.015f, -0.3f), e)); root.rotation = rig.Eye.rotation * Place.E(Mathf.Lerp(0.5f, 0, e), 0, Mathf.Lerp(-0.9f, 0.07f, e)); upper.localRotation = upperRest; upper.localScale = Vector3.one; return;
            }
            var h = rig.Hands[0]; if (h.Present) { lost = 0; Place.Set(root, h.Bare ? h.Wrist.localToWorldMatrix * OnHand : h.T.localToWorldMatrix * OnController); } else lost += dt;
            Show(lost < 0.4f); if (!Shown) { Reading = false; readFor = 0; return; } // a hand covering a hand hides it for a moment: the cuff stays put
            var to = root.InverseTransformPoint(rig.Head - rig.Right * 0.19f + Vector3.down * 0.26f) - upper.localPosition; float len = to.magnitude; if (len > 0.05f) { upper.localRotation = Quaternion.FromToRotation(Vector3.up, to / len); upper.localScale = new Vector3(1, Mathf.Clamp(len / UpperLen, 0.5f, 1.3f), 1); }
            // Can it be read? Its face to the eyes, close, near the middle of the view. Looser to stay on than to come on.
            var eyes = rig.Head - root.position; float far = eyes.magnitude; eyes /= Mathf.Max(far, 1e-4f); bool r = Reading; bool ok = Vector3.Dot(root.forward, eyes) > (r ? 0.5f : 0.7f) && far < (r ? 0.68f : 0.55f) && -Vector3.Dot(rig.Cam.transform.forward, eyes) > (r ? 0.62f : 0.8f);
            readFor = ok ? readFor + dt : 0; Reading = ok && (r || readFor >= 0.25f);
        }
        void Show(bool on) { if (root.gameObject.activeSelf != on) root.gameObject.SetActive(on); }

        // ---------- the EXIT button: touched, or pointed at with the trigger held, for 0.6 s ----------
        public bool Exit(float dt, bool deskKey)
        {
            var h = rig.Hands[1]; h.ExitAim = false; bool near = deskKey, aimed = false, have = !rig.VR; dt = Mathf.Min(dt, 0.25f);
            if (rig.VR && Shown)
            {
                var at = root.TransformPoint(Place.V(-FaceW / 2 + 0.026f, FaceH / 2 + 0.039f, 0.012f));
                if (h.Present)
                {
                    float along = Vector3.Dot(at - h.RayFrom, h.RayDir); aimed = along > 0.02f && along < 1.2f && Vector3.Distance(h.RayFrom + h.RayDir * along, at) < 0.03f; h.ExitAim = aimed;
                    var tip = app.Work.Fingertip(1); have = tip != null; near = have && Vector3.Distance(tip.Value, at) < 0.045f || aimed && h.Pinched && !h.Zoomed && !h.Closed;
                }
            }
            if (gone) { if (!near) gone = false; near = false; } if (near && !touched) { app.Sound.Play("click"); h.Buzz(0.3f, 25); } touched = near; tipLost = have || !Shown ? 0 : tipLost + dt;
            if (near) held += dt; else if (!(held > 0 && tipLost > 0 && tipLost < 0.4f)) held = Mathf.Max(0, held - dt * 3);
            float f = Mathf.Clamp01(held / 0.6f); bool invite = app.Debrief != null && Clock.Blink(2) || aimed && !gone; cap.localPosition = capRest + Vector3.back * 0.004f * f; Look.Tint(exit, f > 0 ? Look.Red : invite ? Look.Amber : Look.RedOff, f > 0 && f < 1 ? 0.55f + 0.45f * f : 1);
            if (held < 0.6f || gone) return false; gone = true; held = 0; app.Sound.Play("relay"); h.Buzz(1, 90); return true;
        }

        // ---------- its face ----------
        public void Draw(string status, float zoom)
        {
            var s = app.State; if (s != null && guide.Step(s, !rig.InHall, Clock.Now)) { app.Sound.Play("click"); rig.Hands[0].Buzz(0.6f, 90); }
            string radio = app.Radio.Lamp; Look.Tint(strip, radio == "tx" ? Look.Red : radio == "rx" ? Look.Blue : radio == "nomic" ? Look.Amber : Look.ConsoleDeep, radio == "tx" ? 0.75f + 0.25f * Mathf.Sin(Clock.Now * 9) : 1);
            bool brief = app.Debrief != null, live = s != null && s.Running; int o2 = s == null ? 0 : Mathf.RoundToInt(s.Oxygen), t = s == null ? 0 : Mathf.Max(0, Mathf.CeilToInt(s.TimeLeft)), level = zoom > 1.01f ? Mathf.Clamp(Mathf.RoundToInt(zoom - 1), 1, 5) : 0; bool alarm = live && Trouble(s); string tape = brief ? "" : guide.Text ?? "", l = app.Work.InHand(0), r = app.Work.InHand(1);
            string k = $"{o2}|{t}|{level}|{alarm}|{radio}|{status}|{l ?? "-"}|{r ?? "-"}|{brief}|{(live && s.HasTally ? s.Banked + "/" + s.Wanted : "")}|{tape}|{guide.Tier}"; if (k == key || !Shown) return; key = k;
            var g = face.Clear().Pic("cuff", 320, 187); void Jewel(float x, float y, float rad, string c, bool on) => g.Pic("jewel-" + c + (on ? "-1" : "-0"), x, y, rad / 20);
            if (brief) { g.Pic("cuff-debrief", 44 + 201, 34 + 153); if (status == "won") g.Pic("tick", 262, 187, 2.5f, 0, null, 50, 42); else g.Pic("cross", 262, 187, 2.5f); }
            else
            {
                float frac = s == null ? 0 : Mathf.Clamp01(s.Oxygen / Mathf.Max(1, s.O2Max)); bool low = s != null && s.Oxygen < 25; g.Pic("dial-o2", 122, 182).Pic("bottle-" + (low ? "low-" : "ok-") + Mathf.RoundToInt(frac * 10), 122, 236, 0.5f, 0, null, 26, 50); Needle(g, 122, frac); Jewel(122, 330, 13, "red", low);
                bool running = s != null && status != "standby", hurry = running && t <= 30; float left = running ? Mathf.Clamp01(s.TimeLeft / Mathf.Max(1, Cfg.Round)) : 0; g.Pic("dial-clock", 338, 182).Pic(running ? (hurry ? "glass-low-" : "glass-ok-") + Mathf.RoundToInt(left * 10) : "glass-off", 338, 236, 0.5f, 0, null, 40, 49); Needle(g, 338, left);
                if (status == "ok" || status == "won") g.Pic("tick", 338, 182, 1.15f, 0, null, 50, 42); else if (status == "bad" || status == "lost") g.Pic("cross", 338, 182, 1.15f); Jewel(338, 330, 13, "amber", hurry);
            }
            if (tape != "")
            {   // the one line of words: embossed capitals on black tape, stuck on a hair off level
                float size = 26; while (Art.Width("label", tape, size) > 380 && size > 16) size--; float w = Mathf.Min(420, Art.Width("label", tape, size) + 36), x = 30 + w / 2; const float rot = -0.012f; var shade = Color.black; shade.a = 0.35f;
                g.Box(x + 2, 55, w, 44, shade, rot).Box(x, 52, w, 44, Look.Bakelite, rot); shade.a = 0.6f; g.Text("label", tape, x, 54, size, shade, 0.5f, rot).Text("label", tape, x, 52, size, guide.Tier == 1 ? Look.Red : guide.Tier == 2 ? Look.Amber : Look.Dial, 0.5f, rot);
            }
            Jewel(506, 70, 17, radio == "tx" ? "red" : radio == "rx" ? "blue" : radio == "nomic" ? "amber" : "white", radio != ""); if (radio == "rx") g.Pic("speaker", 506, 196, 1, 0, null, 66, 68); else g.Pic(radio == "tx" ? "mic-tx" : radio == "nomic" ? "mic-none" : "mic-off", 506, 198, 1, 0, null, 66, 70);
            for (int n = 0; n < 2; n++) { string id = n == 0 ? l : r; float x = 452 + n * 82; Jewel(x, 330, 10, "green", id != null); if (id != null && Art.Has("tool-" + id)) g.Pic("tool-" + id, x + 36, 326, 34 / 44f); }
            g.Pic(alarm ? "warning-1" : "warning-0", 592, 96, 0.78f, 0, null, 48, 46);
            if (live && s.HasTally) { g.Pic("rock", 592, 168); int n = Mathf.Max(1, s.Wanted); float w = Mathf.Min(17, 70f / n); for (int i = 0; i < n; i++) Jewel(592 - (n - 1) * w / 2 + i * w, 204, 5.5f, "green", i < s.Banked); }
            g.Pic("zoom-" + level, 594, 258, 0.88f, 0, null, 46, 34).Apply();
        }
        static void Needle(Face g, float x, float frac) => g.Pic("needle", x, 182, 1, Mathf.PI * (0.75f + 1.5f * frac), null, 30, 14);
        /// <summary>Something is visibly broken. The cuff says so, and never what: that is Mission Control's to say.</summary>
        static bool Trouble(GameState s) { if (s.Suit) return true; var w = s.World; if (w == null) return false; if (w.Dust != null || w.Hull != null) return true; foreach (var v in w.Wheels.Values) if (v > 0) return true; return false; }
    }
}
