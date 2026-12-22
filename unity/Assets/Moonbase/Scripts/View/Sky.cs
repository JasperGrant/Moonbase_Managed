using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Moonbase
{
    /// <summary>Every light in the game, handed to the shaders once a frame (Resources/Shaders/MoonbaseCommon.hlsl). Strengths are the web page's, divided by pi.</summary>
    public sealed class Sky
    {
        readonly App app; readonly Light sun; readonly Vector4[] pos = new Vector4[4], dir = new Vector4[4], col = new Vector4[4], cone = new Vector4[4];
        public Sky(App app, Light sun)
        {
            this.app = app; this.sun = sun; var to = Place.V(Cfg.Sun).normalized; sun.type = LightType.Directional; sun.transform.rotation = Quaternion.LookRotation(-to); sun.shadows = LightShadows.Hard; sun.color = Look.Hex(0xfff0d8); sun.intensity = 1; sun.cullingMask = ~0; RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = Color.black; RenderSettings.skybox = null; RenderSettings.fog = false;
            Shader.SetGlobalVector("_MB_SunDir", to); Set("_MB_SunCol", 0xfff0d8, 3.1f); Set("_MB_MoonSky", 0x4a5560, 0.25f); Set("_MB_MoonGround", 0x2a2620, 0.25f); Set("_MB_EnvGround", 0x5c5a56, 0.6f * Mathf.PI); Shader.SetGlobalVector("_MB_HallDir", Place.V(1.2f, 6, 1.4f).normalized);
        }
        static Vector4 Lin(Color c, float k) { var l = c.linear * (k / Mathf.PI); l.a = 1; return l; }
        static void Set(string name, int hex, float strength) => Shader.SetGlobalVector(name, Lin(Look.Hex(hex), strength));

        void Lamp(int i, Vector3 at, Vector3 toward, Color c, float candela, float range, float angle, float soft, float decay)
        {
            var d = (toward - at).normalized; pos[i] = new Vector4(at.x, at.y, at.z, range); dir[i] = new Vector4(d.x, d.y, d.z, decay); col[i] = Lin(c, candela); col[i].w = angle <= 0 ? -2 : Mathf.Cos(angle); cone[i] = new Vector4(angle <= 0 ? 0 : Mathf.Cos(angle * (1 - soft)), 0, 0, 0);
        }
        public void Update(bool moonInView)
        {
            if (sun.enabled != moonInView) sun.enabled = moonInView; var hall = app.Hall; bool dark = app.Running && app.State.Dark; float fill = 0.035f + 1.75f * hall.Main, red = 0.2f * hall.Backup;
            Shader.SetGlobalVector("_MB_HallSky", Lin(Look.Hex(0xe8dcc4), fill) + Lin(Look.Hex(0x8a2e1e), red)); Shader.SetGlobalVector("_MB_HallGround", Lin(Look.Hex(0x6e675a), fill) + Lin(Look.Hex(0x3a140c), red)); Shader.SetGlobalVector("_MB_HallDown", Lin(Look.Incandescent, 1.4f * hall.Main));
            var eye = app.Rig.Eye; Lamp(0, eye.position, eye.TransformPoint(0, -0.15f, -1), Look.Incandescent, 14, 16, 0.65f, 0.7f, 1.4f); // on the helmet, always lit
            var s = app.Locks.Moon["S"].Root; Lamp(1, s.TransformPoint(0, Cfg.ChamberH + 0.1f, Cfg.ChamberD + 0.2f), s.TransformPoint(0, 0, Cfg.ChamberD + 3), Look.Incandescent, dark ? 0 : 25, 10, 0.7f, 0.6f, 1.2f);
            var h = app.Surface.Head; Lamp(2, h.TransformPoint(0, 0.9f, 1.2f), h.TransformPoint(0, 0.2f, 7), Look.Incandescent, 30, 18, 0.55f, 0.6f, 1.2f); var bulb = Place.Hall(-2.5f, 1.7f, -7.7f); Lamp(3, bulb, bulb + Vector3.down, Look.Hex(0xb8402a), 9 * hall.Backup, 7, 0, 0, 1.4f);
            Shader.SetGlobalVectorArray("_MB_LampPos", pos); Shader.SetGlobalVectorArray("_MB_LampDir", dir); Shader.SetGlobalVectorArray("_MB_LampCol", col); Shader.SetGlobalVectorArray("_MB_LampCone", cone);
        }
    }

    /// <summary>
    /// A second camera, for looking through glass: the portholes and the hall's window show the other place, and the visor's
    /// scope shows this one, closer. It draws at most one picture a frame.
    /// </summary>
    public sealed class Portals
    {
        sealed class Pane { public Transform Glass, Here, There, Hide; public float Near, Radius; public bool Hall; public Material Mat; }
        const float ScopeR = 0.3f, ScopeD = 1.3f; readonly App app; readonly Rig rig; readonly Camera cam; readonly RenderTexture view; readonly System.Collections.Generic.List<Pane> panes = new System.Collections.Generic.List<Pane>(); readonly Transform scope; readonly Texture blank; Transform hidden; public bool Moon { get; private set; }
        public float Zoom = 1; public bool Zooming; public bool ScopeOn => Zoom > 1.01f || Zooming;

        public Portals(App app)
        {
            this.app = app; rig = app.Rig; view = new RenderTexture(1024, 1024, 24, RenderTextureFormat.Default) { name = "Second_View", antiAliasing = 2 }; var go = new GameObject("Second_Camera"); cam = go.AddComponent<Camera>(); cam.enabled = false; cam.targetTexture = view; cam.depth = -10; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Look.Hex(0x050505); cam.stereoTargetEye = StereoTargetEyeMask.None; cam.farClipPlane = 2600;
            var more = cam.GetUniversalAdditionalCameraData(); more.allowXRRendering = false; more.renderPostProcessing = false; blank = Texture2D.blackTexture;
            foreach (var d in Cfg.Doors) { var m = app.Locks.Moon[d.Id]; var h = app.Locks.Hall[d.Id]; Add(m.GlassInner, m.Root, h.Root, h.Inner, -0.08f, false); Add(m.GlassOuter, m.Root, h.Root, h.Outer, Cfg.ChamberD + 0.08f, false); Add(h.GlassInner, h.Root, m.Root, m.Inner, -0.08f, true); Add(h.GlassOuter, h.Root, m.Root, m.Outer, Cfg.ChamberD + 0.08f, true); }
            var w = Look.Node("Window_Partner", app.Surface.Root, Place.V(Cfg.WindowOut.X, Cfg.WindowOut.Y, Cfg.WindowOut.Z)); w.localRotation = Place.Yaw(Cfg.WindowOut.Ry + Mathf.PI); Add(Look.Get(app.Hall.Root, "Window_Glass"), Look.Get(app.Hall.Root, "Window_Hall"), w, null, -0.05f, true);
            var mat = new Material(Look.Find("Portal")); mat.SetTexture("_View", view); mat.SetFloat("_Round", 1); mat.SetFloat("_ZTest", (float)CompareFunction.Always); mat.renderQueue = 2300; var s = Look.Shape("Scope", Look.Card(), mat, rig.Eye, new Vector3(0, 0.03f, -ScopeD)); s.gameObject.layer = Look.LayerNear; scope = s.transform; scope.localScale = new Vector3(ScopeR * 2, ScopeR * 2, 1); scope.gameObject.SetActive(false);
        }
        void Add(Transform glass, Transform here, Transform there, Transform hide, float near, bool hall)
        {
            var r = glass.GetComponentInChildren<Renderer>(true); var m = new Material(Look.Find("Portal")); m.SetTexture("_View", Texture2D.blackTexture); r.sharedMaterial = m; panes.Add(new Pane { Glass = r.transform, Here = here, There = there, Hide = hide, Near = near, Hall = hall, Mat = m, Radius = 0.25f });
        }

        /// <summary>Aim the second camera. Last thing before the frame is drawn.</summary>
        public void Aim()
        {
            if (hidden != null) { hidden.gameObject.SetActive(true); hidden = null; } bool on = ScopeOn; if (scope.gameObject.activeSelf != on) scope.gameObject.SetActive(on); Moon = !rig.InHall; cam.enabled = false; var eye = rig.Cam.transform;
            if (on)
            {
                foreach (var p in panes) p.Mat.SetTexture("_View", blank); cam.ResetProjectionMatrix(); cam.transform.SetPositionAndRotation(eye.position, eye.rotation * Quaternion.Euler(-Mathf.Atan(0.03f / ScopeD) * Mathf.Rad2Deg, 0, 0)); cam.nearClipPlane = 0.1f; cam.aspect = 1; cam.fieldOfView = 2 * Mathf.Atan(ScopeR / (ScopeD * Zoom)) * Mathf.Rad2Deg; cam.cullingMask = 1 << (rig.InHall ? Look.LayerHall : Look.LayerMoon); cam.enabled = true; return;
            }
            Pane best = null; float bd = 10; foreach (var p in panes)
            {
                if (p.Hall != rig.InHall) continue; var to = p.Glass.position - eye.position; float d = to.magnitude; if (d < bd && Vector3.Dot(to / Mathf.Max(d, 1e-3f), eye.forward) > 0.35f - p.Radius / Mathf.Max(d, 0.1f)) { bd = d; best = p; }
            }
            foreach (var p in panes) if (p != best) p.Mat.SetTexture("_View", blank); if (best == null) return;
            // Stand the camera in the other place as the eye stands in this one, and cut away everything on the near side of the glass.
            var m = best.There.localToWorldMatrix * best.Here.worldToLocalMatrix; cam.transform.SetPositionAndRotation(m.MultiplyPoint3x4(eye.position), m.rotation * eye.rotation); cam.nearClipPlane = 0.05f; cam.aspect = 1; cam.ResetProjectionMatrix(); cam.transform.rotation = Quaternion.LookRotation(m.MultiplyPoint3x4(best.Glass.position) - cam.transform.position, Vector3.up);
            float away = Vector3.Distance(eye.position, best.Glass.position); cam.fieldOfView = Mathf.Clamp(2 * Mathf.Atan((best.Radius + 0.05f) / Mathf.Max(0.05f, away)) * Mathf.Rad2Deg, 2, 120); // no more of a picture than the glass can show
            var n = best.There.forward * (best.Near > 0 || best.Hide == null ? 1 : -1); var at = best.There.TransformPoint(0, 0, best.Near); if (Vector3.Dot(n, at - cam.transform.position) < 0) n = -n; var v = cam.worldToCameraMatrix; var cp = v.MultiplyPoint3x4(at); var cn = v.MultiplyVector(n).normalized; float w = -Vector3.Dot(cp, cn); if (w < -0.02f) cam.projectionMatrix = cam.CalculateObliqueMatrix(new Vector4(cn.x, cn.y, cn.z, w));
            cam.cullingMask = 1 << (rig.InHall ? Look.LayerMoon : Look.LayerHall); if (rig.InHall) Moon = true; if (best.Hide != null) { hidden = best.Hide; hidden.gameObject.SetActive(false); }
            best.Mat.SetTexture("_View", view); best.Mat.SetMatrix("_ViewProj", cam.projectionMatrix * v * m); cam.enabled = true; // the picture's x and y for a point of this glass
        }
        public void SetZoom(float z) => Zoom = Mathf.Clamp(z, 1, 6);
    }
}
