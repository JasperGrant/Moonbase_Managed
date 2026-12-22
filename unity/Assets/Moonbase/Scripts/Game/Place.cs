using UnityEngine;

namespace Moonbase
{
    /// <summary>
    /// The server's coordinates (x east, y up, z south, right-handed) and Unity's. x changes sign, everything else stays. The
    /// hall is not where the habitat is: it stands 600 m above the Moon, and the airlocks join the two.
    /// </summary>
    public static class Place
    {
        public const float HallY = 600;
        public static Vector3 Moon(float x, float y, float z) => new Vector3(-x, y, z);
        public static Vector3 Hall(float x, float y, float z) => new Vector3(-x, HallY + y, z);
        public static Vector3 V(float x, float y, float z) => new Vector3(-x, y, z);
        public static Vector3 V(float[] p) => new Vector3(-p[0], p[1], p[2]);
        public static Quaternion Q(float[] q) => new Quaternion(q[0], -q[1], -q[2], q[3]);
        public static Quaternion Yaw(float ry) => Quaternion.Euler(0, -ry * Mathf.Rad2Deg, 0);
        /// <summary>three.js's Euler angles (order XYZ, radians) as a Unity rotation.</summary>
        public static Quaternion E(float x, float y, float z) => Quaternion.AngleAxis(x * Mathf.Rad2Deg, Vector3.right) * Quaternion.AngleAxis(-y * Mathf.Rad2Deg, Vector3.up) * Quaternion.AngleAxis(-z * Mathf.Rad2Deg, Vector3.forward);
        /// <summary>The yaw the server would call a direction, 0 toward +z.</summary>
        public static float Ry(Vector3 fwd) => Mathf.Atan2(-fwd.x, fwd.z);
        /// <summary>Height of the ground under a Unity position on the Moon.</summary>
        public static float Ground(Vector3 p) => Field.Height(-p.x, p.z);
        public static Vector3 OnGround(float x, float z, float up = 0) => new Vector3(-x, Field.Height(x, z) + up, z);
        public static Vector3 Normal(float x, float z) { const float e = 0.4f; return new Vector3(Field.Height(x + e, z) - Field.Height(x - e, z), 2 * e, -(Field.Height(x, z + e) - Field.Height(x, z - e))).normalized; }

        /// <summary>A turn about x (radians), then axes, then a step back to `anchor`: a pose as client/arm.js writes it, in Unity's axes.</summary>
        public static Matrix4x4 Fit(float tilt, Vector3 x, Vector3 y, Vector3 z, Vector3 anchor)
        {
            var r = Matrix4x4.identity; float c = Mathf.Cos(tilt), s = Mathf.Sin(tilt); r.m11 = c; r.m12 = -s; r.m21 = s; r.m22 = c;
            var b = new Matrix4x4(x, y, z, new Vector4(0, 0, 0, 1)); var flip = Matrix4x4.Scale(new Vector3(-1, 1, 1));
            return flip * r * b * Matrix4x4.Translate(-anchor) * flip;
        }
        public static void Set(Transform t, Matrix4x4 m) => t.SetPositionAndRotation(m.GetColumn(3), m.rotation);
    }
}
