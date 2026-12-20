using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Cyberia
{
    /// <summary>
    /// Weather and atmosphere of Neo-Eden (buildAtmos() in world.ts): rain streaks around the camera, rain curtains,
    /// splashes, light cones under every street lamp, neon haze in the canyons and steam from street vents.
    /// Everything is drawn procedurally (no GameObjects) and only for the main camera, so the street
    /// reflection does not see it - as in the web version.
    /// </summary>
    [ExecuteAlways]
    public class CyberiaWeather : MonoBehaviour
    {
        [Header("Quality (world.ts QUALITY)")]
        [Range(0, 34000)] public int rainDrops = 22000; // "Средняя", the desktop default of the web version
        public bool lampCones = true;
        public bool steam = true;

        public Material rainMat, sheetMat, splashMat, coneMat, hazeMat, steamMat;
        public int seed = 7;

        const int RainMax = 34000, Sheets = 90, Splashes = 2400, Haze = 220, Vents = 46, PerVent = 14;
        GraphicsBuffer rainBuf, sheetBuf, splashBuf, coneBuf, hazeBuf, hazeColBuf, steamBuf;
        Mesh coneMesh;
        int coneCount;
        MaterialPropertyBlock rainP, sheetP, splashP, coneP, hazeP, steamP;
        static readonly int DataId = Shader.PropertyToID("_Data"), Data2Id = Shader.PropertyToID("_Data2");

        /// <summary>The weather drawn by CyberiaWeatherFeature (one per scene).</summary>
        public static CyberiaWeather Active { get; private set; }

        void OnEnable() { Init(); Active = this; }
        void OnDisable() { Release(); if (Active == this) Active = null; }

        System.Random rng;
        float R() => (float)rng.NextDouble();

        GraphicsBuffer Buffer(Vector4[] data)
        {
            var b = new GraphicsBuffer(GraphicsBuffer.Target.Structured, data.Length, 16);
            b.SetData(data);
            return b;
        }

        void Init()
        {
            Release();
            rng = new System.Random(seed);
            var seeds = new Vector4[RainMax];
            for (int i = 0; i < RainMax; i++) seeds[i] = new Vector4(R(), R(), R(), R());
            rainBuf = Buffer(seeds);

            var sheets = new Vector4[Sheets];
            for (int i = 0; i < Sheets; i++)
            {
                float a = R() * Mathf.PI * 2, r = 30 + Mathf.Sqrt(R()) * 300;
                sheets[i] = new Vector4(Mathf.Cos(a) * r, -Mathf.Sin(a) * r, 50 + R() * 60, R());
            }
            sheetBuf = Buffer(sheets);

            var sp = new Vector4[Splashes];
            for (int i = 0; i < Splashes; i++) sp[i] = new Vector4(R(), R(), R(), R());
            splashBuf = Buffer(sp);

            // one cone under every street lamp (same grid as the lamps and the light pools on the ground)
            var cones = new List<Vector4>();
            for (int k = -6; k <= 6; k++)
            for (int id = -20; id <= 19; id++)
            {
                float al = id * 15 + 7.5f;
                for (int side = 0; side <= 1; side++)
                {
                    float s = side == 1 ? 1 : -1;
                    cones.Add(new Vector4(k * 45 + s * 3.9f - s * 1.2f, 5.05f, -al, Mathf.Abs(k * 7 + id * 3 + side) % 3));
                    cones.Add(new Vector4(al, 5.05f, -(k * 45 + s * 3.9f - s * 1.2f), Mathf.Abs(k * 5 + id * 2 + side + 1) % 3));
                }
            }
            coneCount = cones.Count;
            coneBuf = Buffer(cones.ToArray());
            coneMesh = MakeCone(2.5f, 5f, 24);

            var haze = new Vector4[Haze]; var hazeC = new Vector4[Haze];
            Vector4[] pal = { new Vector4(0.24f, 0.95f, 1f, 1), new Vector4(1f, 0.24f, 0.65f, 1), new Vector4(1f, 0.62f, 0.3f, 1), new Vector4(0.6f, 0.36f, 1f, 1) };
            for (int i = 0; i < Haze; i++)
            {
                int k; do { k = (int)Mathf.Floor(R() * 11) - 5; } while (k == 0);
                float along = (R() - .5f) * 420; bool axis = R() < .5f;
                float x = axis ? k * 45 + (R() - .5f) * 6 : along;
                float y = 3 + R() * 22;
                float z = axis ? along : k * 45 + (R() - .5f) * 6;
                haze[i] = new Vector4(x, y, -z, 10 + R() * 22);
                hazeC[i] = pal[(int)Mathf.Floor(R() * pal.Length)];
            }
            hazeBuf = Buffer(haze); hazeColBuf = Buffer(hazeC);

            var st = new Vector4[Vents * PerVent];
            for (int v = 0; v < Vents; v++)
            {
                int k; do { k = (int)Mathf.Floor(R() * 11) - 5; } while (k == 0);
                float along = (R() - .5f) * 420;
                Vector2 p = R() < .5f ? new Vector2(k * 45 + (R() - .5f) * 3, along) : new Vector2(along, k * 45 + (R() - .5f) * 3);
                for (int j = 0; j < PerVent; j++) st[v * PerVent + j] = new Vector4(p.x, -p.y, j / (float)PerVent, R());
            }
            steamBuf = Buffer(st);

            rainP = Block(rainBuf); sheetP = Block(sheetBuf); splashP = Block(splashBuf); coneP = Block(coneBuf); steamP = Block(steamBuf);
            hazeP = Block(hazeBuf); hazeP.SetBuffer(Data2Id, hazeColBuf);
            if (rainMat) { rainMat.SetVector("_Box", new Vector4(64, 56, 64)); rainMat.SetVector("_Wind", new Vector4(3.5f, -1.5f)); }
        }

        static MaterialPropertyBlock Block(GraphicsBuffer b)
        {
            var p = new MaterialPropertyBlock();
            p.SetBuffer(DataId, b);
            return p;
        }

        static Mesh MakeCone(float r, float h, int seg)
        {
            // open cone: apex at the origin, base ring at y = -h (ConeGeometry translated by -h/2 in world.ts)
            var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
            float slope = r / h;
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2;
                Vector3 dir = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                Vector3 nn = new Vector3(dir.x, slope, dir.z).normalized;
                v.Add(Vector3.zero); n.Add(nn);
                v.Add(dir * r + Vector3.down * h); n.Add(nn);
            }
            for (int i = 0; i < seg; i++)
            {
                int a = i * 2, b = i * 2 + 2;
                t.AddRange(new[] { a, b + 1, a + 1, a, b, b + 1 });
            }
            var m = new Mesh { name = "LampCone" };
            m.SetVertices(v); m.SetNormals(n); m.SetTriangles(t, 0);
            m.bounds = new Bounds(Vector3.zero, Vector3.one * 2000);
            return m;
        }

        void Release()
        {
            foreach (var b in new[] { rainBuf, sheetBuf, splashBuf, coneBuf, hazeBuf, hazeColBuf, steamBuf }) b?.Release();
            rainBuf = sheetBuf = splashBuf = coneBuf = hazeBuf = hazeColBuf = steamBuf = null;
            if (coneMesh) DestroyImmediate(coneMesh);
        }

        /// <summary>Records the weather into a render pass of the camera being rendered (see CyberiaWeatherFeature).</summary>
        public void Record(RasterCommandBuffer cmd, Camera cam)
        {
            if (rainBuf == null) return;
            var m = Matrix4x4.identity;
            if (rainMat && rainDrops > 0) cmd.DrawProcedural(m, rainMat, 0, MeshTopology.Triangles, 6, Mathf.Min(rainDrops, RainMax), rainP);
            if (sheetMat) cmd.DrawProcedural(m, sheetMat, 0, MeshTopology.Triangles, 6, Sheets, sheetP);
            if (splashMat) cmd.DrawProcedural(m, splashMat, 0, MeshTopology.Triangles, 6, Splashes, splashP);
            if (hazeMat) cmd.DrawProcedural(m, hazeMat, 0, MeshTopology.Triangles, 6, Haze, hazeP);
            if (steam && steamMat) cmd.DrawProcedural(m, steamMat, 0, MeshTopology.Triangles, 6, Vents * PerVent, steamP);
            if (lampCones && coneMat && coneMesh) cmd.DrawMeshInstancedProcedural(coneMesh, 0, coneMat, 0, coneCount, coneP);
        }
    }
}
