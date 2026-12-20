using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Cyberia.EditorTools
{
    /// <summary>
    /// Accumulates geometry authored in three.js coordinates (the numbers of world.ts) and converts it
    /// to a Unity mesh: z is mirrored and the winding flipped, so it looks exactly like the original.
    /// Matrices passed in are three.js transforms (Unity Matrix4x4 used as plain math).
    /// </summary>
    public class MeshBuilder3
    {
        readonly List<Vector3> v = new List<Vector3>();
        readonly List<Vector3> n = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<int> t = new List<int>();

        public int VertexCount => v.Count;

        int Add(Vector3 p, Vector3 nn, Vector2 u, Matrix4x4 m)
        {
            v.Add(m.MultiplyPoint3x4(p));
            n.Add(m.MultiplyVector(nn).normalized);
            uv.Add(u);
            return v.Count - 1;
        }

        void Tri(int a, int b, int c) { t.Add(a); t.Add(b); t.Add(c); }

        /// <summary>Quad with corners counter-clockwise seen from the front (three.js convention).</summary>
        void Quad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 nn, Matrix4x4 m)
        {
            int a = Add(p0, nn, new Vector2(0, 0), m), b = Add(p1, nn, new Vector2(1, 0), m), c = Add(p2, nn, new Vector2(1, 1), m), d = Add(p3, nn, new Vector2(0, 1), m);
            Tri(a, b, c); Tri(a, c, d);
        }

        public void Box(float w, float h, float d, Matrix4x4 m)
        {
            float x = w / 2, y = h / 2, z = d / 2;
            Quad(new Vector3(-x, -y, z), new Vector3(x, -y, z), new Vector3(x, y, z), new Vector3(-x, y, z), Vector3.forward, m);
            Quad(new Vector3(x, -y, -z), new Vector3(-x, -y, -z), new Vector3(-x, y, -z), new Vector3(x, y, -z), Vector3.back, m);
            Quad(new Vector3(x, -y, z), new Vector3(x, -y, -z), new Vector3(x, y, -z), new Vector3(x, y, z), Vector3.right, m);
            Quad(new Vector3(-x, -y, -z), new Vector3(-x, -y, z), new Vector3(-x, y, z), new Vector3(-x, y, -z), Vector3.left, m);
            Quad(new Vector3(-x, y, z), new Vector3(x, y, z), new Vector3(x, y, -z), new Vector3(-x, y, -z), Vector3.up, m);
            Quad(new Vector3(-x, -y, -z), new Vector3(x, -y, -z), new Vector3(x, -y, z), new Vector3(-x, -y, z), Vector3.down, m);
        }

        public void Box(float w, float h, float d, float x, float y, float z) => Box(w, h, d, Matrix4x4.Translate(new Vector3(x, y, z)));

        /// <summary>three.js CylinderGeometry (centred, along y). uv.y = 0 at the bottom, 1 at the top.</summary>
        public void Cylinder(float rTop, float rBottom, float h, int seg, Matrix4x4 m, bool open = false)
        {
            float slope = (rBottom - rTop) / h;
            int start = v.Count;
            for (int yI = 0; yI <= 1; yI++)
            {
                float r = yI == 0 ? rTop : rBottom, y = yI == 0 ? h / 2 : -h / 2;
                for (int i = 0; i <= seg; i++)
                {
                    float a = i / (float)seg * Mathf.PI * 2;
                    float s = Mathf.Sin(a), c = Mathf.Cos(a);
                    Add(new Vector3(r * s, y, r * c), new Vector3(s, slope, c).normalized, new Vector2(i / (float)seg, 1 - yI), m);
                }
            }
            for (int i = 0; i < seg; i++)
            {
                int a = start + i, b = start + seg + 1 + i, c = b + 1, d = a + 1;
                Tri(a, b, d); Tri(b, c, d);
            }
            if (open) return;
            Cap(rTop, h / 2, seg, true, m);
            Cap(rBottom, -h / 2, seg, false, m);
        }

        void Cap(float r, float y, int seg, bool top, Matrix4x4 m)
        {
            if (r <= 0) return;
            Vector3 nn = top ? Vector3.up : Vector3.down;
            int c0 = Add(new Vector3(0, y, 0), nn, new Vector2(.5f, .5f), m);
            int s0 = v.Count;
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2;
                Add(new Vector3(r * Mathf.Sin(a), y, r * Mathf.Cos(a)), nn, new Vector2(.5f + Mathf.Sin(a) * .5f, .5f + Mathf.Cos(a) * .5f), m);
            }
            for (int i = 0; i < seg; i++)
                if (top) Tri(c0, s0 + i, s0 + i + 1); else Tri(c0, s0 + i + 1, s0 + i);
        }

        public void Sphere(float r, int wSeg, int hSeg, Matrix4x4 m)
        {
            int start = v.Count;
            for (int y = 0; y <= hSeg; y++)
            {
                float vv = y / (float)hSeg, th = vv * Mathf.PI;
                for (int x = 0; x <= wSeg; x++)
                {
                    float uu = x / (float)wSeg, ph = uu * Mathf.PI * 2;
                    var p = new Vector3(-r * Mathf.Cos(ph) * Mathf.Sin(th), r * Mathf.Cos(th), r * Mathf.Sin(ph) * Mathf.Sin(th));
                    Add(p, p.normalized, new Vector2(uu, 1 - vv), m);
                }
            }
            for (int y = 0; y < hSeg; y++)
            for (int x = 0; x < wSeg; x++)
            {
                int a = start + y * (wSeg + 1) + x + 1, b = start + y * (wSeg + 1) + x, c = start + (y + 1) * (wSeg + 1) + x, d = start + (y + 1) * (wSeg + 1) + x + 1;
                if (y != 0) Tri(a, b, d);
                if (y != hSeg - 1) Tri(b, c, d);
            }
        }

        /// <summary>PlaneGeometry(w, h) facing +z.</summary>
        public void Plane(float w, float h, Matrix4x4 m) =>
            Quad(new Vector3(-w / 2, -h / 2, 0), new Vector3(w / 2, -h / 2, 0), new Vector3(w / 2, h / 2, 0), new Vector3(-w / 2, h / 2, 0), Vector3.forward, m);

        /// <summary>Flat ring in the xy plane (RingGeometry), facing +z.</summary>
        public void Ring(float inner, float outer, int seg, Matrix4x4 m)
        {
            int s = v.Count;
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2;
                var d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                Add(d * inner, Vector3.forward, new Vector2(i / (float)seg, 0), m);
                Add(d * outer, Vector3.forward, new Vector2(i / (float)seg, 1), m);
            }
            for (int i = 0; i < seg; i++) { int a = s + i * 2; Tri(a, a + 1, a + 3); Tri(a, a + 3, a + 2); }
        }

        /// <summary>Tube along a polyline (already sampled densely enough).</summary>
        public void Tube(IList<Vector3> pts, float radius, int radial, bool closed)
        {
            int count = pts.Count, rings = closed ? count + 1 : count;
            int start = v.Count;
            Vector3 prevN = Vector3.zero;
            for (int i = 0; i < rings; i++)
            {
                Vector3 p = pts[i % count];
                Vector3 a = pts[closed ? (i - 1 + count) % count : Mathf.Max(0, i - 1)];
                Vector3 b = pts[closed ? (i + 1) % count : Mathf.Min(count - 1, i + 1)];
                Vector3 tan = (b - a).normalized;
                Vector3 nrm = i == 0 ? Vector3.Cross(tan, Mathf.Abs(tan.y) < .9f ? Vector3.up : Vector3.right).normalized
                                     : Vector3.Cross(Vector3.Cross(tan, prevN), tan).normalized;
                prevN = nrm;
                Vector3 bin = Vector3.Cross(tan, nrm);
                for (int j = 0; j <= radial; j++)
                {
                    float ang = j / (float)radial * Mathf.PI * 2;
                    Vector3 d = nrm * Mathf.Cos(ang) + bin * Mathf.Sin(ang);
                    Add(p + d * radius, d, new Vector2(i / (float)(rings - 1), j / (float)radial), Matrix4x4.identity);
                }
            }
            for (int i = 0; i < rings - 1; i++)
            for (int j = 0; j < radial; j++)
            {
                int a = start + i * (radial + 1) + j, b = start + (i + 1) * (radial + 1) + j;
                Tri(a, b, a + 1); Tri(b, b + 1, a + 1);
            }
        }

        /// <summary>Rectangle (width x height) swept along a closed, horizontal path.</summary>
        public void Sweep(IList<Vector3> pts, float width, float height)
        {
            Vector2[] prof = { new Vector2(-width / 2, -height / 2), new Vector2(width / 2, -height / 2), new Vector2(width / 2, height / 2), new Vector2(-width / 2, height / 2) };
            Vector2[] pn = { Vector2.down, Vector2.right, Vector2.up, Vector2.left };
            int count = pts.Count;
            for (int f = 0; f < 4; f++)
            {
                int start = v.Count;
                for (int i = 0; i <= count; i++)
                {
                    Vector3 p = pts[i % count];
                    Vector3 tan = (pts[(i + 1) % count] - pts[(i - 1 + count) % count]).normalized;
                    Vector3 side = Vector3.Cross(Vector3.up, tan).normalized;
                    Vector2 a = prof[f], b = prof[(f + 1) % 4];
                    Vector3 nn = side * pn[f].x + Vector3.up * pn[f].y;
                    Add(p + side * a.x + Vector3.up * a.y, nn, new Vector2(i, 0), Matrix4x4.identity);
                    Add(p + side * b.x + Vector3.up * b.y, nn, new Vector2(i, 1), Matrix4x4.identity);
                }
                for (int i = 0; i < count; i++)
                {
                    int a = start + i * 2;
                    Tri(a, a + 2, a + 3); Tri(a, a + 3, a + 1);
                }
            }
        }

        /// <summary>Unity mesh: three.js z mirrored, winding flipped.</summary>
        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            var vv = new Vector3[v.Count]; var nn = new Vector3[n.Count];
            for (int i = 0; i < v.Count; i++) { vv[i] = new Vector3(v[i].x, v[i].y, -v[i].z); nn[i] = new Vector3(n[i].x, n[i].y, -n[i].z); }
            var tt = new int[t.Count];
            for (int i = 0; i < t.Count; i += 3) { tt[i] = t[i]; tt[i + 1] = t[i + 2]; tt[i + 2] = t[i + 1]; }
            mesh.vertices = vv; mesh.normals = nn; mesh.uv = uv.ToArray(); mesh.triangles = tt;
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
