using UnityEngine;

namespace Cyberia
{
    /// <summary>
    /// Rooftop searchlights sweeping the cloud deck and projecting the city emblems into it (skyFx() in world.ts).
    /// </summary>
    [ExecuteAlways]
    public class CyberiaSkyFX : MonoBehaviour
    {
        [System.Serializable]
        public class Lamp
        {
            public Vector3 basePos;  // three.js coordinates
            public Transform head, beam;
            public Color color;
            public float a0, ph, sp;
            public int kind;
        }

        public Lamp[] lamps;
        public Material cloudMaterial;
        public float cloudY = 178;

        readonly Vector4[] spots = new Vector4[8];
        readonly Vector4[] cols = new Vector4[8];

        void Update()
        {
            if (lamps == null) return;
            float t = Application.isPlaying ? Time.time : (float)(Time.realtimeSinceStartupAsDouble % 1000.0);
            for (int i = 0; i < 8; i++) { spots[i] = new Vector4(1e5f, 1e5f, i % 2, 0); cols[i] = Vector4.zero; }
            for (int i = 0; i < lamps.Length && i < 8; i++)
            {
                var L = lamps[i];
                float a = L.a0 + Mathf.Sin(t * L.sp + L.ph) * 1.1f;
                float tilt = .32f + .14f * Mathf.Sin(t * .07f + L.ph * 2f);
                Vector3 dir3 = new Vector3(Mathf.Sin(a) * tilt, 1, Mathf.Cos(a) * tilt).normalized;
                float len = (cloudY - L.basePos.y) / dir3.y;
                Vector3 dirU = ThreeSpace.P(dir3);
                Quaternion q = Quaternion.FromToRotation(Vector3.up, dirU);
                if (L.beam) { L.beam.SetPositionAndRotation(ThreeSpace.P(L.basePos), q); L.beam.localScale = new Vector3(24, len, 24); }
                if (L.head) L.head.rotation = q;
                Vector3 hit = ThreeSpace.P(L.basePos + dir3 * len);
                spots[i] = new Vector4(hit.x, hit.z, L.kind, 0);
                cols[i] = L.color;
            }
            if (cloudMaterial)
            {
                cloudMaterial.SetVectorArray("_Spots", spots);
                cloudMaterial.SetVectorArray("_SpotCols", cols);
            }
        }
    }
}
