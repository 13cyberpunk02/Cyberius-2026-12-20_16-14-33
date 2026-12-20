using UnityEngine;

namespace Cyberia
{
    /// <summary>
    /// three.js (right-handed) -> Unity (left-handed) conversion used across the port.
    /// World positions mirror z: (x, y, z) -> (x, y, -z).
    /// Imported FBX models arrive mirrored in x instead, which differs from the world mirror by a half turn.
    /// </summary>
    public static class ThreeSpace
    {
        public static Vector3 P(Vector3 t) => new Vector3(t.x, t.y, -t.z);
        public static Vector3 P(float x, float y, float z) => new Vector3(x, y, -z);

        /// <summary>
        /// Converts a three.js orientation. <paramref name="imported"/>: a joined building FBX (mirrored in x on import);
        /// otherwise world-convention geometry: MeshBuilder3 meshes and the hierarchy FBX models (mirrored in z).
        /// </summary>
        public static Quaternion Q(Quaternion three, bool imported)
        {
            var q = new Quaternion(-three.x, -three.y, three.z, three.w);
            return imported ? q * Quaternion.Euler(0, 180, 0) : q;
        }

        /// <summary>three.js Euler angles (radians) in the given order, e.g. "XYZ" (default) or "YXZ".</summary>
        public static Quaternion Euler(float x, float y, float z, string order = "XYZ")
        {
            Quaternion qx = Quaternion.AngleAxis(x * Mathf.Rad2Deg, Vector3.right);
            Quaternion qy = Quaternion.AngleAxis(y * Mathf.Rad2Deg, Vector3.up);
            Quaternion qz = Quaternion.AngleAxis(z * Mathf.Rad2Deg, Vector3.forward);
            // three.js applies the rotations right to left in the order string: XYZ -> Rx * Ry * Rz
            Quaternion r = Quaternion.identity;
            foreach (char c in order) r = r * (c == 'X' ? qx : c == 'Y' ? qy : qz);
            return r;
        }

        public static void Place(Transform t, Vector3 pos3, Quaternion rot3, Vector3 scale, bool imported)
        {
            t.SetPositionAndRotation(P(pos3), Q(rot3, imported));
            t.localScale = scale;
        }

        /// <summary>Unity matrix for an instance given its three.js TRS.</summary>
        public static Matrix4x4 TRS(Vector3 pos3, Quaternion rot3, Vector3 scale, bool imported) =>
            Matrix4x4.TRS(P(pos3), Q(rot3, imported), scale);

        /// <summary>three.js-style colour from a hex value, as raw display values.</summary>
        public static Color Hex(int hex, float mul = 1f) =>
            new Color(((hex >> 16) & 255) / 255f * mul, ((hex >> 8) & 255) / 255f * mul, (hex & 255) / 255f * mul, 1f);
    }
}
