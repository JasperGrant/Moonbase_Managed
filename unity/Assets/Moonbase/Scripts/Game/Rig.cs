using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using UnityEngine.XR.Hands;
// The Input System has its own types with these names: here they mean the XR ones.
using CommonUsages = UnityEngine.XR.CommonUsages;
using InputDevice = UnityEngine.XR.InputDevice;

namespace Moonbase
{
    /// <summary>One hand: a controller, a bare tracked hand, or (at a desk) a spot in the view. T's +z points back at the wearer, as the models expect.</summary>
    public sealed class Hand
    {
        public readonly int Side; public readonly Transform T, Wrist; // 0 left, 1 right
        public bool Present, Bare, Trigger, Grip, Jump; public float Squeeze; public Vector2 Stick;
        public Vector3 Point, RayFrom, RayDir; public Vector3? Tip; // the index fingertip, if tracked
        public bool Closed, Pinched, Zoomed, ExitAim;       // Closed: this hand took hold of something, and lets go when it opens
        public InputDevice Device; float buzzUntil, buzzAt;
        public Hand(int side, Transform parent) { Side = side; T = Look.Node(side == 0 ? "Hand_Left" : "Hand_Right", parent); Wrist = Look.Node("Wrist", parent); }
        /// <summary>A buzz in the controller. A bare hand has nothing to buzz.</summary>
        public void Buzz(float strength, float ms)
        {
            if (Bare || !Device.isValid || (Time.unscaledTime < buzzUntil && strength < buzzAt)) return;
            buzzUntil = Time.unscaledTime + ms / 1000; buzzAt = strength; Device.SendHapticImpulse(0, Mathf.Clamp01(strength), ms / 1000);
        }
    }

    /// <summary>The astronaut's body: the headset, the two hands and the rig they stand in. Reads the devices once a frame.</summary>
    public sealed class Rig
    {
        public readonly Transform Root, Space, Eye; public readonly Camera Cam; public readonly Hand[] Hands;
        public bool VR { get; private set; } public bool InHall = true; public string Door = "S";
        public float Vy; public bool Grounded = true; float standing = 1.2f, pitch; bool crouch; double lookFrom;
        XRHandSubsystem bare; XRDisplaySubsystem display; readonly Transform[] joints = new Transform[52]; Material glove;
        static readonly InputFeatureUsage<Vector3> AimPos = new InputFeatureUsage<Vector3>("PointerPosition"); static readonly InputFeatureUsage<Quaternion> AimRot = new InputFeatureUsage<Quaternion>("PointerRotation");
        static readonly List<XRHandSubsystem> hs = new List<XRHandSubsystem>(); static readonly List<XRDisplaySubsystem> ds = new List<XRDisplaySubsystem>();

        public Rig(Transform root, Camera cam)
        {
            Root = root; Cam = cam; Space = cam.transform.parent; cam.nearClipPlane = 0.05f; cam.farClipPlane = 2600; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Look.Hex(0x050505); cam.fieldOfView = 70;
            Eye = Look.Node("Eye", cam.transform); Eye.localRotation = Quaternion.Euler(0, 180, 0); // the view, with +z back at the wearer
            Hands = new[] { new Hand(0, Space), new Hand(1, Space) }; Look.SetLayer(Space, Look.LayerNear);
        }

        public Vector3 Head => Cam.transform.position;
        public Vector3 Fwd { get { var f = Cam.transform.forward; f.y = 0; return f.sqrMagnitude > 1e-4f ? f.normalized : Vector3.ProjectOnPlane(Cam.transform.up, Vector3.up).normalized; } }
        public Vector3 Right => Vector3.Cross(Vector3.up, Fwd);
        public float FloorY { get => Root.position.y; set { var p = Root.position; p.y = value; Root.position = p; } }
        public void Shift(float x, float z) => Root.position += new Vector3(x, 0, z);
        public void MoveHead(Vector3 to) => Shift(to.x - Head.x, to.z - Head.z);
        public void Turn(float degrees) => Root.RotateAround(Head, Vector3.up, degrees);
        /// <summary>Move the whole rig rigidly: through an airlock, or with the Hauler.</summary>
        public void Carry(Matrix4x4 m) => Root.SetPositionAndRotation(m.MultiplyPoint3x4(Root.position), Quaternion.Euler(0, (m.rotation * Root.rotation).eulerAngles.y, 0));
        public void Buzz(float strength, float ms) { Hands[0].Buzz(strength, ms); Hands[1].Buzz(strength, ms); }
        /// <summary>How tall they stand is measured as they play, so crouching means the same for everyone: heights are scaled to 1.65 m.</summary>
        public float HeadHeight { get { float h = Head.y - Root.position.y; if (!VR) return h; standing = Mathf.Min(2.1f, Mathf.Max(standing, h)); return h * Scale; } }
        public float Scale => VR ? 1.65f / standing : 1;
        /// <summary>Hand `i` in the body's frame (right, up from the floor, ahead), or null.</summary>
        public float[] Arm(int i)
        {
            var h = Hands[i]; if (!VR || !h.Present) return null; var d = h.Point - Head;
            return new[] { Vector3.Dot(d, Right) * Scale, (h.Point.y - Root.position.y) * Scale, Vector3.Dot(d, Fwd) * Scale };
        }

        // ---------- reading the devices ----------
        public void Read(float dt)
        {
            if (display == null || !display.running) { display = null; SubsystemManager.GetSubsystems(ds); foreach (var d in ds) if (d.running) display = d; }
            if (bare == null || !bare.running) { bare = null; SubsystemManager.GetSubsystems(hs); foreach (var h in hs) if (h.running) bare = h; }
            VR = display != null;
            if (!VR) { Desk(dt); return; }
            Pose(); for (int i = 0; i < 2; i++) { var h = Hands[i]; if (!Controller(h) && !Tracked(h)) { h.Present = h.Trigger = h.Grip = h.Jump = false; h.Squeeze = 0; h.Stick = default; h.Tip = null; } Balls(h, i); }
        }

        /// <summary>Put the camera where the headset is. Once for the game, and again just before the frame is drawn.</summary>
        public void Pose()
        {
            if (!VR) return; var d = InputDevices.GetDeviceAtXRNode(XRNode.CenterEye); if (!d.isValid) return;
            if (d.TryGetFeatureValue(CommonUsages.centerEyePosition, out var p)) Cam.transform.localPosition = p; if (d.TryGetFeatureValue(CommonUsages.centerEyeRotation, out var q)) Cam.transform.localRotation = q;
        }

        bool Controller(Hand h)
        {
            var d = h.Device; if (!d.isValid) d = h.Device = InputDevices.GetDeviceAtXRNode(h.Side == 0 ? XRNode.LeftHand : XRNode.RightHand);
            if (!d.isValid || (d.characteristics & InputDeviceCharacteristics.Controller) == 0) return false;
            if (d.TryGetFeatureValue(CommonUsages.isTracked, out bool on) && !on) return false;
            Vector3 p; Quaternion q;
            if (!(d.TryGetFeatureValue(AimPos, out p) && d.TryGetFeatureValue(AimRot, out q)) && !(d.TryGetFeatureValue(CommonUsages.devicePosition, out p) & d.TryGetFeatureValue(CommonUsages.deviceRotation, out q))) return false;
            if (p == Vector3.zero) return false; // not placed yet
            h.T.localPosition = p; h.T.localRotation = q * Quaternion.Euler(0, 180, 0);
            d.TryGetFeatureValue(CommonUsages.trigger, out float t); d.TryGetFeatureValue(CommonUsages.grip, out float g); d.TryGetFeatureValue(CommonUsages.primary2DAxis, out h.Stick); d.TryGetFeatureValue(CommonUsages.primaryButton, out h.Jump);
            h.Trigger = t > (h.Trigger ? 0.35f : 0.55f); h.Grip = g > (h.Grip ? 0.35f : 0.55f); h.Squeeze = Mathf.Max(t, g);
            h.Present = true; h.Bare = false; h.Tip = null; h.Point = h.RayFrom = h.T.position; h.RayDir = -h.T.forward; return true;
        }

        bool Tracked(Hand h)
        {
            if (bare == null) return false; var x = h.Side == 0 ? bare.leftHand : bare.rightHand; if (!x.isTracked) return false;
            if (!At(x, XRHandJointID.Wrist, out var w) || !At(x, XRHandJointID.ThumbTip, out var a) || !At(x, XRHandJointID.IndexTip, out var b)) return false;
            float gap = Vector3.Distance(a.position, b.position); h.Trigger = h.Present && h.Bare ? gap < (h.Trigger ? 0.035f : 0.018f) : gap < 0.018f; h.Grip = false; h.Squeeze = h.Trigger ? 1 : 0; h.Jump = false; h.Stick = default;
            h.Wrist.SetPositionAndRotation(Space.TransformPoint(w.position), Space.rotation * w.rotation * Quaternion.Euler(0, 180, 0));
            h.Tip = Space.TransformPoint(b.position); h.Point = Space.TransformPoint((a.position + b.position) / 2);
            // A bare hand points along the line from its shoulder through the pinch: steadier than any finger.
            var shoulder = Head + Right * (h.Side == 0 ? -0.17f : 0.17f) + Vector3.down * 0.22f; h.RayFrom = h.Point; h.RayDir = (h.Point - shoulder).normalized;
            h.T.SetPositionAndRotation(h.Point, Quaternion.LookRotation(-h.RayDir)); h.Present = h.Bare = true; return true;
        }
        static bool At(XRHand h, XRHandJointID id, out Pose p) => h.GetJoint(id).TryGetPose(out p);

        // Bare hands: a small white ball on every joint, a glove without a model.
        void Balls(Hand h, int side)
        {
            bool show = h.Present && h.Bare; if (!show && joints[side * 26] == null) return;
            for (int k = 0; k < 26; k++)
            {
                ref var t = ref joints[side * 26 + k];
                if (t == null) { glove = glove ? glove : Look.Paint(Look.Enamel, 0.85f, 0); t = Look.Shape("Joint", Look.Ball(), glove, Space).transform; }
                var j = default(XRHandJoint); bool on = show; Pose p = default;
                if (on) { j = (side == 0 ? bare.leftHand : bare.rightHand).GetJoint(XRHandJointIDUtility.FromIndex(k)); on = j.TryGetPose(out p); }
                if (t.gameObject.activeSelf != on) t.gameObject.SetActive(on);
                if (on) { t.localPosition = p.position; t.localScale = Vector3.one * (j.TryGetRadius(out float r) && r > 0 ? r : 0.009f); }
            }
        }

        // ---------- a desk: the mouse looks, W A S D walk. For the Unity editor. ----------
        void Desk(float dt)
        {
            var k = Keyboard.current; var m = Mouse.current; if (k == null || m == null) return;
            if (m.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked) { Cursor.lockState = CursorLockMode.Locked; lookFrom = Time.unscaledTimeAsDouble + 0.1; }
            else if (Cursor.lockState == CursorLockMode.Locked && Time.unscaledTimeAsDouble > lookFrom)
            {
                var d = m.delta.ReadValue(); Root.Rotate(0, Mathf.Clamp(d.x, -60, 60) * 0.126f, 0); pitch = Mathf.Clamp(pitch - Mathf.Clamp(d.y, -60, 60) * 0.126f, -80, 80);
            }
            crouch = k.cKey.isPressed; var p = Cam.transform.localPosition; p.x = p.z = 0; if (p.y < 0.5f) p.y = 1.65f; p.y += ((crouch ? 0.9f : 1.65f) - p.y) * Mathf.Min(1, dt * 10);
            Cam.transform.localPosition = p; Cam.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
            foreach (var h in Hands)
            {
                h.T.SetPositionAndRotation(Eye.TransformPoint(Place.V(h.Side == 0 ? -0.24f : 0.24f, -0.26f, -0.55f)), Eye.rotation); h.Present = true; h.Bare = false; h.Tip = null; h.Trigger = h.Grip = h.Jump = false; h.Squeeze = 0; h.Stick = default;
                h.Point = h.T.position; h.RayFrom = Head; h.RayDir = Cam.transform.forward;
            }
            Hands[0].Stick = new Vector2((k.dKey.isPressed ? 1 : 0) - (k.aKey.isPressed ? 1 : 0), (k.wKey.isPressed ? 1 : 0) - (k.sKey.isPressed ? 1 : 0)); Hands[1].Jump = k.spaceKey.isPressed;
        }
    }
}
