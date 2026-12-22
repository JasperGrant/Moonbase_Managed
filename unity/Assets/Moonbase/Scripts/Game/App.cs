using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace Moonbase
{
    /// <summary>
    /// The astronaut's headset app. It is a client of the same game server as the web pages: it sends what the astronaut does and
    /// draws what the server says. The server keeps the rules, the faults, the oxygen and the score.
    /// </summary>
    public sealed class App : MonoBehaviour
    {
        public sealed class Outcome { public bool Won, Read; public int Score; public string Reason; public float Looked, Beep; }
        [Tooltip("The game server. A file called server.txt in the app's files folder, or the launch extra 'server', is used instead if there is one.")] public string server = "https://moonbasemanagedfrom.earth";
        public Camera view; public Light sun;

        public Rig Rig; public Link Link; public GameState State; public Work Work; public Kit Kit; public Rocks Rocks; public Drill Drill; public Surface Surface; public Hall Hall; public Airlocks Locks; public Ride Ride; public Cuff Cuff; public Boards Boards; public Portals Portals; public Sound Sound; public Radio Radio; public Outcome Debrief; Body body; Sky sky;
        string phase = ""; int ev; float poseAt, suitedAt = -9, thump, flashUntil; string flash = ""; bool ready, worn = true, wasWorn, fell; Face note; Transform noteAt; string said = ""; readonly List<(float at, Action act)> later = new List<(float, Action)>();
        public bool Running => State != null && State.Running;
        public void Do(params object[] pairs) => Link.Send(Msg.Do(pairs));
        public void Later(float seconds, Action act) => later.Add((Clock.Now + seconds, act));

        void Awake()
        {
            Application.targetFrameRate = -1; QualitySettings.vSyncCount = 0; Screen.sleepTimeout = SleepTimeout.NeverSleep; Application.runInBackground = true;
            Cfg.Load(Resources.Load<TextAsset>("Data/game").text, Resources.Load<TextAsset>("Data/height").bytes); Clock.Now = Time.realtimeSinceStartup;
            Rig = new Rig(transform, view); var things = Look.Node("Things", null); Sound = new Sound(things); Surface = new Surface(this); Ride = new Ride(this); Kit = new Kit(this, things); Hall = new Hall(this); Locks = new Airlocks(this, Surface.Root, Hall.Root); Rocks = new Rocks(this, things); Drill = new Drill(this, things); Work = new Work(this, things); Radio = new Radio(this, things); Cuff = new Cuff(this); Boards = new Boards(this, Hall.Root); sky = new Sky(this, sun); Portals = new Portals(this); body = new Body(this);
            Application.onBeforeRender += Rig.Pose; noteAt = Look.Node("Note", null); noteAt.gameObject.layer = Look.LayerNear; note = new Face("Note_Face", noteAt, 900, 120, 0.9f, default, true); PlaceInside(); Connect(); ready = true;
        }

        void Connect()
        {
            string at = Server(); Debug.Log("Moonbase: server " + at); Link = new Link(at);
            Link.OnState += s => { State = s; Work.Sync(s); if (s.Running) { Kit.Sync(s); Rocks.Sync(s); Drill.Sync(s); } Ride.Sync(s); };
            Link.OnVoice += Radio.Hear; Link.OnMessage += m => { if (m["t"].Str == "ptt") Radio.Marker(m["on"].Bool); };
        }
        string Server()
        {
            try { string f = System.IO.Path.Combine(Application.persistentDataPath, "server.txt"); if (System.IO.File.Exists(f)) { string s = System.IO.File.ReadAllText(f).Trim(); if (s != "") return s; } } catch (Exception e) { Debug.LogWarning("server.txt: " + e.Message); }
#if UNITY_ANDROID && !UNITY_EDITOR
            try { using (var p = new AndroidJavaClass("com.unity3d.player.UnityPlayer")) using (var a = p.GetStatic<AndroidJavaObject>("currentActivity")) using (var i = a.Call<AndroidJavaObject>("getIntent")) { string s = i.Call<string>("getStringExtra", "server"); if (!string.IsNullOrEmpty(s)) return s.Trim(); } } catch (Exception e) { Debug.LogWarning("server extra: " + e.Message); }
#endif
            return server;
        }

        /// <summary>Draw one place and not the other.</summary>
        public void Show(bool hall) { Rig.InHall = hall; Kit.Jumped(); }
        void PlaceInside()
        {
            Locks.AllAtRest(); Ride.Reset(); Show(true); Rig.Door = "S"; Rig.Vy = 0; Rig.Grounded = true; Rig.Root.rotation = Quaternion.identity;
            var f = Rig.Fwd; if (Rig.VR) Rig.Turn(Vector3.SignedAngle(f, Vector3.back, Vector3.up)); else Rig.Root.rotation = Quaternion.Euler(0, 180, 0); Rig.FloorY = Place.HallY; Rig.MoveHead(Place.Hall(Cfg.Spawn.X, 0, Cfg.Spawn.Z)); StandNote();
        }
        public void SendPose()
        {
            var h = Rig.Head; var d = Cfg.DoorOf(Rig.Door); poseAt = Clock.Now + 0.1f; Link.Send(Msg.Of("t", "pose", "x", Rig.InHall ? d.Out.X : -h.x, "z", Rig.InHall ? d.Out.Z : h.z, "ry", Place.Ry(Rig.Fwd), "h", Rig.HeadHeight, "inside", Rig.InHall, "door", Rig.Door, "riding", Ride.On, "arms", new[] { Rig.Arm(0), Rig.Arm(1) }));
        }

        void Update()
        {
            if (!ready) return; Clock.Now = Time.realtimeSinceStartup; float dt = Clock.Dt = Mathf.Min(0.05f, Time.unscaledDeltaTime); bool was = Rig.VR; Rig.Read(dt); if (Rig.VR && !was) { fell = true; } if (fell && Rig.VR && Rig.Head.y - Rig.FloorY > 0.3f) { fell = false; PlaceInside(); } // the headset's first pose: stand on the start point
            for (int i = later.Count - 1; i >= 0; i--) if (Clock.Now >= later[i].at) { var a = later[i].act; later.RemoveAt(i); a(); }
            Link.Pump(); if (State != null) { Phases(); Events(); }
            body.Update(dt); Kit.Update(dt); Work.Update(dt); Rocks.Update(dt); Drill.Update(dt); Surface.Update(dt); Hall.Update(dt); Rocks.Draw(); Work.DeskCue(); Boards.Update(); Rumble(); Wear();
            if (Cuff.Exit(dt, !Rig.VR && UnityEngine.InputSystem.Keyboard.current?.xKey.isPressed == true)) Leave(); Reminder(dt); Cuff.Draw(Status(), Portals.ScopeOn ? Portals.Zoom : 1); Note();
            var hull = Running ? State.World?.Hull : null; Sound.Update(dt, Rig.InHall ? (Hall.Lost ? 0.15f : 1) : 0, Running && State.Suit, hull == null ? (Vector3?)null : Rig.InHall ? Locks.Hall[Rig.Door].Root.position + Vector3.up * 1.6f : Surface.CrackAt, Radio.Receiving, !Running); Radio.Update(); if (Clock.Now >= poseAt) SendPose();
        }
        void LateUpdate() { if (!ready) return; view.cullingMask = 1 | 1 << Look.LayerNear | 1 << (Rig.InHall ? Look.LayerHall : Look.LayerMoon); Portals.Aim(); sky.Update(Portals.Moon); }

        // ---------- the game's turns ----------
        void Phases()
        {
            if (State.Phase == phase) return; phase = State.Phase; if (Running) { flashUntil = 0; Debrief = null; Work.Reset(); Surface.Reset(); PlaceInside(); Kit.Sync(State); return; }
            Ride.Reset(); if (phase != "results" || Debrief != null) return;
            Debrief = new Outcome { Won = State.Won, Score = State.Score, Reason = State.Reason, Beep = Clock.Now + 6 }; Boards.Stand(); if (Debrief.Won) for (int i = 0; i < 3; i++) Later(i * 0.18f, () => Rig.Hands[0].Buzz(0.6f, 60)); else Rig.Buzz(0.9f, 600);
        }
        void Events()
        {
            if (State.EvN == ev) return; ev = State.EvN;
            switch (State.EvKind) // the astronaut is never told what broke or where: that is Mission Control's job
            {
                case "found": Sound.At("found", Hall.Mouth, 1); Rig.Buzz(0.5f, 60); if (State.HasTally && State.Banked >= State.Wanted) { Sound.Play("go"); Rig.Buzz(1, 160); } break;
                case "dud": Sound.At("dud", Hall.Mouth, 1); Rig.Hands[0].Buzz(0.8f, 90); Later(0.15f, () => Rig.Hands[0].Buzz(0.8f, 90)); break;
                case "end": Sound.Play(State.Won ? "won" : "lost"); break; case "solve": Sound.Play("solve"); flash = "ok"; flashUntil = Clock.Now + 4; break; case "hit": Sound.Play("hit"); flash = "bad"; flashUntil = Clock.Now + 5; Rig.Buzz(1, 250); break;
            }
        }
        string Status() => Debrief != null ? (Debrief.Won ? "won" : "lost") : State == null || State.Phase == "lobby" ? "standby" : State.Phase == "results" ? (State.Won ? "won" : "lost") : Clock.Now < flashUntil ? flash : "";
        void Rumble()
        {
            if (!Running || State.World?.Meteor == null || Clock.Now < thump) return; bool close = State.World.Meteor > Cfg.MeteorGrace; thump = Clock.Now + (close ? UnityEngine.Random.Range(0.25f, 0.55f) : UnityEngine.Random.Range(0.6f, 1.2f)); var h = Surface.Rovers["hauler"].T.position; bool dull = Rig.InHall || Rig.HeadHeight < Cfg.CrouchHeight && Vector2.Distance(new Vector2(h.x, h.z), new Vector2(Rig.Head.x, Rig.Head.z)) < Cfg.CoverRadius;
            Sound.Play(!close ? "impact-far" : dull ? "impact-dull" : "impact"); if (close) Rig.Buzz(dull ? 0.15f : 0.45f, 60); // duller under cover: that is how you know you are safe
        }
        void Reminder(float dt)
        {
            var d = Debrief; if (d == null || d.Read) return; d.Looked = (Rig.VR ? Cuff.Reading : Cuff.Raise > 0.9f) ? d.Looked + dt : 0; if (d.Looked >= 1) d.Read = true; else if (Clock.Now >= d.Beep) { d.Beep = Clock.Now + 6; Sound.Play("watch"); Rig.Hands[0].Buzz(0.25f, 30); }
        }
        void Leave()
        {
            if (Debrief != null) { if (State?.Phase == "results") Link.Send(Msg.Of("t", "lobby")); Debrief = null; PlaceInside(); return; }
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
        // Suited means the headset is on. The server forgets it when the link drops, so say it again while it is true.
        void Wear()
        {
            var head = InputDevices.GetDeviceAtXRNode(XRNode.Head); worn = !Rig.VR || !head.isValid || !head.TryGetFeatureValue(CommonUsages.userPresence, out bool on) || on; if (State == null || State.Phase != "lobby") { wasWorn = worn; return; }
            if (worn != wasWorn && !worn || worn && !State.Suited && Clock.Now - suitedAt > 2) { suitedAt = Clock.Now; Link.Send(Msg.Of("t", "suited", "on", worn)); } wasWorn = worn;
        }
        void StandNote() { noteAt.position = Rig.Head + Rig.Fwd * 1.2f + Vector3.down * 0.15f; noteAt.rotation = Quaternion.LookRotation(-Rig.Fwd); }
        // A placard in the world, only while there is no game to be in: why not.
        void Note()
        {
            string t = Link.State == Link.Status.Open && State != null ? "" : Link.State != Link.Status.Waiting ? "CALLING MISSION CONTROL" : Link.Why == "nomode" ? "WAITING: CHOOSE 2 OR 4 PLAYERS ON THE WEB PAGE" : Link.Why == "taken" ? "ASTRONAUT SEAT TAKEN: WAITING FOR IT" : "MISSION CONTROL IS NOT READY: WAITING"; if (t == said) return; said = t; noteAt.gameObject.SetActive(t != ""); if (t == "") return; StandNote();
            float size = Mathf.Min(34, 34 * 840 / Mathf.Max(1, Art.Width("label", t, 34))); note.Clear().Box(450, 60, 900, 120, Look.Bezel).Box(450, 60, 888, 108, Look.ConsoleDeep).Text("label", t, 450, 60, size, Look.Amber).Apply();
        }
        void OnApplicationPause(bool on) { if (ready) { Radio.Sleep(on); if (on) Link.Send(Msg.Of("t", "suited", "on", false)); } }
        void OnDestroy() { if (Rig != null) Application.onBeforeRender -= Rig.Pose; Link?.Dispose(); }
    }
}
