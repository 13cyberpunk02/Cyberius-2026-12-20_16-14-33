using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Cyberia.EditorTools
{
    /// <summary>
    /// Static dressing of Neo-Eden, ported from world.ts in the original order so the shared rnd() stream
    /// matches: cables / lantern strings / sky bridges and the monorail (buildCityExtras), searchlights and
    /// clouds (buildCloudsAndBeams), billboards (buildBillboards), and the street furniture of buildStreets.
    /// Geometry is authored in three.js coordinates through MeshBuilder3.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class CyberiaExtrasBuilder
    {
        public class Solid { public float x, z, hw, hd, top; }

        static Transform root;
        static string meshDir;

        static Material Mat(string name, string shader, System.Action<Material> setup)
        {
            string dir = CyberiaData.MatDir + "/Scene";
            Directory.CreateDirectory(dir);
            string path = $"{dir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find(shader)); AssetDatabase.CreateAsset(m, path); }
            else m.shader = Shader.Find(shader);
            setup?.Invoke(m);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        public static Material Glow(int hex, float mul = 1f, string name = null) =>
            Mat(name ?? $"Glow_{hex:x6}_{mul:0.00}", "Cyberia/Glow", m => m.SetColor("_Color", ThreeSpace.Hex(hex, mul)));

        public static Material Dress(int hex, int kind, string name = null) =>
            Mat(name ?? $"Dress_{hex:x6}_{kind}", "Cyberia/Dress", m => { m.SetColor("_Color", ThreeSpace.Hex(hex)); m.SetFloat("_Kind", kind); });

        static GameObject Emit(string name, MeshBuilder3 mb, Material mat, Transform parent, bool shadows = false)
        {
            if (mb.VertexCount == 0) return null;
            var mesh = mb.ToMesh(name);
            AssetDatabase.CreateAsset(mesh, $"{meshDir}/{name}.asset");
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            return go;
        }

        static Transform Group(string name, Transform parent)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        static Matrix4x4 T(float x, float y, float z) => Matrix4x4.Translate(new Vector3(x, y, z));
        static Matrix4x4 TRS(float x, float y, float z, float ry, float sx, float sy, float sz) =>
            Matrix4x4.TRS(new Vector3(x, y, z), Quaternion.Euler(0, ry * Mathf.Rad2Deg, 0), new Vector3(sx, sy, sz));

        // ------------------------------------------------------------------ entry

        public static void Build(Transform parentRoot, List<CyberiaCityBuilder.Placement> place, Mulberry32 rnd)
        {
            root = Group("Extras", parentRoot);
            meshDir = CyberiaData.GenDir + "/Meshes";
            if (AssetDatabase.IsValidFolder(meshDir)) AssetDatabase.DeleteAsset(meshDir);
            Directory.CreateDirectory(meshDir);
            AssetDatabase.Refresh();

            // SOLID: 9 m grid of building footprints (put() in world.ts)
            var solid = new Dictionary<(int, int), Solid>();
            foreach (var p in place)
            {
                var s = new Solid { x = p.x, z = p.z, hw = p.w / 2, hd = p.d / 2, top = p.h };
                for (int i = Mathf.CeilToInt((p.x - p.w / 2 - 1) / 9f); i <= Mathf.FloorToInt((p.x + p.w / 2 + 1) / 9f); i++)
                for (int j = Mathf.CeilToInt((p.z - p.d / 2 - 1) / 9f); j <= Mathf.FloorToInt((p.z + p.d / 2 + 1) / 9f); j++)
                    solid[(i, j)] = s;
            }

            BuildCityExtras(solid, rnd);
            BuildCloudsAndBeams(place, rnd);
            BuildBillboards(place, rnd);
            BuildStreetFurniture();
        }

        // ------------------------------------------------------------------ cables, beads, bridges, monorail

        static void BuildCityExtras(Dictionary<(int, int), Solid> solid, Mulberry32 rnd)
        {
            var g = Group("StreetCanyons", root);
            var cables = new MeshBuilder3();
            var beads = new Dictionary<int, MeshBuilder3>();
            var bridgeBody = new MeshBuilder3();
            var bands = new Dictionary<int, MeshBuilder3>();
            float R() => (float)rnd.Next();

            void Span(Solid A, Solid B, bool axisX)
            {
                float topMin = Mathf.Min(A.top, B.top);
                if (topMin < 10) return;
                float faceA = axisX ? A.x + A.hw : A.z + A.hd, faceB = axisX ? B.x - B.hw : B.z - B.hd;
                float alongA = axisX ? A.z : A.x, ext = Mathf.Min(axisX ? A.hd : A.hw, axisX ? B.hd : B.hw) * 0.8f;
                float r = R();
                if (r < .34f)
                {
                    int n = 1 + (int)Mathf.Floor(R() * 3);
                    for (int k = 0; k < n; k++)
                    {
                        float al = alongA + (R() - .5f) * 2 * ext, y = 6 + R() * Mathf.Min(28, topMin - 8), sag = .5f + R() * 1.5f;
                        var pts = new List<Vector3>();
                        for (int s = 0; s <= 14; s++)
                        {
                            float u = s / 14f, c = faceA - .3f + (faceB - faceA + .6f) * u, yy = y - sag * 4 * u * (1 - u);
                            pts.Add(axisX ? new Vector3(c, yy, al + (R() - .5f) * .02f) : new Vector3(al, yy, c));
                        }
                        cables.Tube(CatmullRom(pts, 18, false), .03f, 3, false);
                        if (R() < .35f)
                        {
                            int hue = rnd.Pick(new[] { 0xff3a50, 0xffa02a, 0xff3ea5, 0x3ef2ff });
                            if (!beads.TryGetValue(hue, out var mb)) beads[hue] = mb = new MeshBuilder3();
                            for (int s = 1; s < 14; s++) mb.Sphere(.13f, 8, 6, T(pts[s].x, pts[s].y - .12f, pts[s].z));
                        }
                    }
                }
                else if (r < .44f && topMin > 36)
                {
                    float al = alongA + (R() - .5f) * ext, y = 18 + R() * Mathf.Min(40, topMin - 26);
                    float x = axisX ? (faceA + faceB) / 2 : al, z = axisX ? al : (faceA + faceB) / 2, len = Mathf.Abs(faceB - faceA) + .6f;
                    int c = rnd.Pick(new[] { 0x3ef2ff, 0xff3ea5, 0xffc46b });
                    bridgeBody.Box(axisX ? len : 3.2f, 2.8f, axisX ? 3.2f : len, T(x, y, z));
                    if (!bands.TryGetValue(c, out var bm)) bands[c] = bm = new MeshBuilder3();
                    bm.Box(axisX ? len - .4f : 3.26f, .55f, axisX ? 3.26f : len - .4f, T(x, y + .25f, z));
                }
            }

            for (int k = -5; k <= 5; k++)
            for (int j = -29; j <= 29; j++)
            {
                if (j % 5 == 0) continue;
                if (solid.TryGetValue((5 * k - 1, j), out var A) && solid.TryGetValue((5 * k + 1, j), out var B)) Span(A, B, true);
                if (solid.TryGetValue((j, 5 * k - 1), out A) && solid.TryGetValue((j, 5 * k + 1), out B)) Span(A, B, false);
            }
            Emit("Cables", cables, Glow(0x07050c), g);
            foreach (var kv in beads) Emit($"Lanterns_{kv.Key:x6}", kv.Value, Glow(kv.Key), g);
            Emit("SkyBridges", bridgeBody, Dress(0x15111f, 1), g, true);
            foreach (var kv in bands) Emit($"SkyBridgeBand_{kv.Key:x6}", kv.Value, Glow(kv.Key, .75f), g);

            BuildMonorail(g);
        }

        public static List<Vector3> CatmullRom(List<Vector3> p, int segments, bool closed)
        {
            var outp = new List<Vector3>();
            int n = p.Count;
            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments * (closed ? n : n - 1);
                int k = Mathf.Min((int)t, closed ? n - 1 : n - 2);
                float u = t - k;
                Vector3 P(int idx) => closed ? p[(idx % n + n) % n] : p[Mathf.Clamp(idx, 0, n - 1)];
                Vector3 p0 = P(k - 1), p1 = P(k), p2 = P(k + 1), p3 = P(k + 2);
                outp.Add(0.5f * (2 * p1 + (-p0 + p2) * u + (2 * p0 - 5 * p1 + 4 * p2 - p3) * u * u + (-p0 + 3 * p1 - 3 * p2 + p3) * u * u * u));
            }
            if (closed) outp.RemoveAt(outp.Count - 1);
            return outp;
        }

        /// <summary>The monorail loop (three.js coordinates): straight runs over the avenues and true circular corners.</summary>
        public static List<Vector3> MonorailPath()
        {
            float Y = CyberiaData.MonoY, X0 = CyberiaData.MonoX0, Z0 = CyberiaData.MonoZ0, RC = CyberiaData.MonoR;
            var pts = new List<Vector3>();
            void Corner(float cx, float cz, float a0) { for (int i = 0; i <= 30; i++) { float a = a0 + Mathf.PI / 2 * i / 30; pts.Add(new Vector3(cx + Mathf.Cos(a) * RC, Y, cz + Mathf.Sin(a) * RC)); } }
            void Straight(float ax, float az, float bx, float bz) { int n = Mathf.CeilToInt(Mathf.Sqrt((bx - ax) * (bx - ax) + (bz - az) * (bz - az)) / 3); for (int i = 1; i < n; i++) pts.Add(new Vector3(ax + (bx - ax) * i / n, Y, az + (bz - az) * i / n)); }
            Corner(X0 - RC, Z0 - RC, 0); Straight(X0 - RC, Z0, -X0 + RC, Z0);
            Corner(-X0 + RC, Z0 - RC, Mathf.PI / 2); Straight(-X0, Z0 - RC, -X0, -Z0 + RC);
            Corner(-X0 + RC, -Z0 + RC, Mathf.PI); Straight(-X0 + RC, -Z0, X0 - RC, -Z0);
            Corner(X0 - RC, -Z0 + RC, Mathf.PI * 1.5f); Straight(X0, -Z0 + RC, X0, Z0 - RC);
            // drop the duplicated corner/straight joints
            var clean = new List<Vector3>();
            foreach (var p in pts) if (clean.Count == 0 || (clean[clean.Count - 1] - p).sqrMagnitude > 0.01f) clean.Add(p);
            if ((clean[0] - clean[clean.Count - 1]).sqrMagnitude < 0.01f) clean.RemoveAt(clean.Count - 1);
            return clean;
        }

        static void BuildMonorail(Transform parent)
        {
            var g = Group("Monorail", parent);
            var path = MonorailPath();
            var beam = new MeshBuilder3();
            beam.Sweep(path, 1.4f, .7f);
            Emit("MonorailBeam", beam, Dress(0x221c30, 1), g, true);

            List<Vector3> Offset(float d, float dy)
            {
                var o = new List<Vector3>();
                for (int i = 0; i < path.Count; i++)
                {
                    Vector3 t = (path[(i + 1) % path.Count] - path[(i - 1 + path.Count) % path.Count]).normalized;
                    o.Add(path[i] + new Vector3(-t.z, 0, t.x).normalized * d + Vector3.up * dy);
                }
                return o;
            }
            var railA = new MeshBuilder3(); railA.Tube(Offset(.72f, .2f), .045f, 4, true);
            var railB = new MeshBuilder3(); railB.Tube(Offset(-.72f, .2f), .045f, 4, true);
            Emit("MonorailRailCyan", railA, Glow(0x3ef2ff), g);
            Emit("MonorailRailMagenta", railB, Glow(0xff3ea5), g);

            // pillars every ~22.5 m of arc length
            var arc = Arc(path, out float L);
            int nP = Mathf.FloorToInt(L / 22.5f);
            var pil = new MeshBuilder3();
            for (int i = 0; i < nP; i++)
            {
                Vector3 p = PointAt(path, arc, L, i / (float)nP * L);
                pil.Cylinder(.45f, .6f, CyberiaData.MonoY - .5f, 12, T(p.x, (CyberiaData.MonoY - .5f) / 2, p.z));
                pil.Box(2.2f, .5f, 2.2f, p.x, CyberiaData.MonoY - .6f, p.z);
            }
            Emit("MonorailPillars", pil, Dress(0x1b1626, 1), g, true);

            // the train itself is animated at runtime
            var trainGo = new GameObject("Train");
            trainGo.transform.SetParent(g, false);
            var train = trainGo.AddComponent<MonorailTrain>();
            train.path = path.ToArray();
            var head = AssetDatabase.LoadAssetAtPath<GameObject>($"{CyberiaData.ModelsCity}/train_head.fbx");
            var mid = AssetDatabase.LoadAssetAtPath<GameObject>($"{CyberiaData.ModelsCity}/train_mid.fbx");
            string[] consist = { "train_head", "train_mid", "train_mid", "train_mid", "train_head" };
            var cars = new List<Transform>(); var lens = new List<float>();
            for (int i = 0; i < consist.Length; i++)
            {
                var holder = new GameObject("Car" + i).transform;
                holder.SetParent(trainGo.transform, false);
                var model = (GameObject)PrefabUtility.InstantiatePrefab(consist[i] == "train_head" ? head : mid, holder);
                bool tail = i == consist.Length - 1;
                // hierarchy models import mirrored in z like the world, so only the tail car needs its half turn
                // keep the prefab root rotation (Unity's axis conversion); only the tail car gets its half turn on top
                model.transform.localRotation = Quaternion.Euler(0, tail ? 180 : 0, 0) * model.transform.localRotation;
                CyberiaVehicleMaterials.Apply(model, tail ? 0xff2a3c : 0xf2f8ff);
                cars.Add(holder); lens.Add(consist[i] == "train_head" ? 14 : 13);
            }
            train.cars = cars.ToArray(); train.lengths = lens.ToArray();
        }

        public static float[] Arc(List<Vector3> path, out float L)
        {
            var a = new float[path.Count + 1];
            for (int i = 1; i <= path.Count; i++) a[i] = a[i - 1] + Vector3.Distance(path[i - 1], path[i % path.Count]);
            L = a[path.Count];
            return a;
        }

        public static Vector3 PointAt(List<Vector3> path, float[] arc, float L, float s)
        {
            s = ((s % L) + L) % L;
            int i = System.Array.BinarySearch(arc, s);
            if (i < 0) i = ~i - 1;
            i = Mathf.Clamp(i, 0, path.Count - 1);
            float u = (s - arc[i]) / Mathf.Max(1e-5f, arc[i + 1] - arc[i]);
            return Vector3.Lerp(path[i], path[(i + 1) % path.Count], u);
        }

        // ------------------------------------------------------------------ searchlights + clouds

        const float CloudY = 178;

        static void BuildCloudsAndBeams(List<CyberiaCityBuilder.Placement> place, Mulberry32 rnd)
        {
            var g = Group("SkyFX", root);
            // TOPS: same order as the placements; pick up to 7 tall, well separated towers
            var chosen = new List<CyberiaCityBuilder.Placement>();
            foreach (var t in place.Where(p => p.h > 50).OrderByDescending(p => p.h))
            {
                if (chosen.Count >= 7) break;
                if (chosen.Any(c => Mathf.Sqrt((c.x - t.x) * (c.x - t.x) + (c.z - t.z) * (c.z - t.z)) < 70)) continue;
                if (CyberiaData.LOCS.Any(l => Mathf.Sqrt((l.obj.x - t.x) * (l.obj.x - t.x) + (l.obj.z - t.z) * (l.obj.z - t.z)) < 20)) continue;
                chosen.Add(t);
            }

            // cloud deck
            var cloudMat = Mat("Clouds", "Cyberia/Clouds", null);
            var cloud = new MeshBuilder3();
            cloud.Plane(3600, 3600, Matrix4x4.TRS(new Vector3(0, CloudY, 0), Quaternion.Euler(90, 0, 0), Vector3.one));
            var cloudGo = Emit("CloudDeck", cloud, cloudMat, g);

            int[] beamCols = { 0xbfe9ff, 0xffd6ec, 0xfff0c8 };
            var fx = g.gameObject.AddComponent<CyberiaSkyFX>();
            fx.cloudMaterial = cloudMat;
            fx.cloudY = CloudY;
            var beamMesh = new MeshBuilder3();
            beamMesh.Cylinder(1, .035f, 1, 40, T(0, .5f, 0), true);
            var bm = beamMesh.ToMesh("SearchlightBeam");
            AssetDatabase.CreateAsset(bm, $"{meshDir}/SearchlightBeam.asset");
            var housingMesh = new MeshBuilder3(); housingMesh.Cylinder(1.1f, 1.3f, .6f, 16, T(0, -1.1f, 0));
            var hm = housingMesh.ToMesh("SearchlightHousing"); AssetDatabase.CreateAsset(hm, $"{meshDir}/SearchlightHousing.asset");
            var headMesh = new MeshBuilder3(); headMesh.Cylinder(.85f, .95f, 1.4f, 20, Matrix4x4.identity);
            var hdm = headMesh.ToMesh("SearchlightHead"); AssetDatabase.CreateAsset(hdm, $"{meshDir}/SearchlightHead.asset");
            var lensMesh = new MeshBuilder3(); lensMesh.Cylinder(.8f, .8f, .02f, 24, T(0, .71f, 0));
            var lm = lensMesh.ToMesh("SearchlightLens"); AssetDatabase.CreateAsset(lm, $"{meshDir}/SearchlightLens.asset");

            var lamps = new List<CyberiaSkyFX.Lamp>();
            for (int i = 0; i < chosen.Count; i++)
            {
                var t = chosen[i];
                var basePos = new Vector3(t.x, t.h + 1.4f, t.z);
                var housing = new GameObject("Searchlight" + i).transform;
                housing.SetParent(g, false);
                housing.position = ThreeSpace.P(basePos);
                MeshGO("Housing", hm, Dress(0x16121e, 1, "VehDark"), housing);
                var head = new GameObject("Head").transform; head.SetParent(housing, false);
                MeshGO("Body", hdm, Dress(0xb9bfd0, 2, "VehChrome"), head);
                MeshGO("Lens", lm, Glow(0xffffff), head);
                var beam = MeshGO("Beam", bm, Mat("Beam_" + i % 3, "Cyberia/Beam", m => m.SetColor("_Color", ThreeSpace.Hex(beamCols[i % 3]))), g);
                lamps.Add(new CyberiaSkyFX.Lamp
                {
                    basePos = basePos, head = head, beam = beam.transform, color = ThreeSpace.Hex(beamCols[i % 3]),
                    a0 = (float)(rnd.Next() * Mathf.PI * 2), ph = (float)(rnd.Next() * 6.28), sp = (float)(.05 + rnd.Next() * .05), kind = i % 2,
                });
            }
            fx.lamps = lamps.ToArray();
        }

        static GameObject MeshGO(string name, Mesh mesh, Material mat, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        // ------------------------------------------------------------------ billboards

        static readonly string[] AdH = { "ad_synth", "ad_orbit", "ad_nocturne", "ad_garden", "ad_taxi", "ad_neo" };
        static readonly string[] AdV = { "vad_ramen", "vad_dream", "vad_hotel", "vad_bar" };

        static void BuildBillboards(List<CyberiaCityBuilder.Placement> place, Mulberry32 rnd)
        {
            var g = Group("Billboards", root);
            float R() => (float)rnd.Next();
            int nH = AdH.Length, nV = AdV.Length;
            var slots = Enumerable.Range(0, nH + nV).Select(_ => new MeshBuilder3()).ToArray();
            var housing = new MeshBuilder3(); var lens = new MeshBuilder3();
            float[][] faces = { new[] { 1f, 0f, Mathf.PI / 2 }, new[] { -1f, 0f, -Mathf.PI / 2 }, new[] { 0f, 1f, 0f }, new[] { 0f, -1f, Mathf.PI } };
            var cams = CyberiaData.LOCS.Select(l => new Vector2(l.cam.x, l.cam.z)).ToArray();

            bool BlocksView(float x, float z, float bw) => CyberiaData.LOCS.Any(l =>
            {
                float ax = l.cam.x, az = l.cam.z, bx = l.obj.x, bz = l.obj.z, dx = bx - ax, dz = bz - az, L2 = dx * dx + dz * dz;
                float t = ((x - ax) * dx + (z - az) * dz) / L2; if (t < .1f || t > 1.05f) return false;
                float ex = x - (ax + dx * t), ez = z - (az + dz * t);
                return Mathf.Sqrt(ex * ex + ez * ez) < 9 + bw / 2 + 14 * t;
            });
            void PushSign(int slot, float x, float y, float z, float ry, float bw, float bh)
            {
                if (BlocksView(x, z, bw)) return;
                slots[slot].Plane(1, 1, TRS(x, y, z, ry, bw, bh, 1));
                float ey = y - bh / 2 - .2f;
                housing.Box(1, 1, 1, TRS(x, ey, z, ry, bw * .9f, .24f, .45f));
                lens.Box(1, 1, 1, TRS(x, ey + .13f, z, ry, bw * .86f, .05f, .08f));
            }
            bool RoadSide(CyberiaCityBuilder.Placement b, float[] f)
            {
                float c = f[0] != 0 ? b.x + f[0] * b.w / 2 : b.z + f[1] * b.d / 2, m = ((c % 45) + 45) % 45;
                return Mathf.Min(m, 45 - m) < 8;
            }
            bool NoSign(CyberiaCityBuilder.Placement b) => CyberiaData.CLS[ClassOfId(b.id)] == CyberiaData.CLS["big"];

            foreach (var b in place)
            {
                if (b.h < 20 || NoSign(b)) continue;
                if (R() > (b.h > 45 ? .85f : b.h > 30 ? .6f : .35f)) continue;
                float[] face;
                if (R() < .7f)
                {
                    Vector2 best = cams[0]; float bd = 1e9f;
                    foreach (var c in cams) { float d = Mathf.Sqrt((c.x - b.x) * (c.x - b.x) + (c.y - b.z) * (c.y - b.z)); if (d < bd) { bd = d; best = c; } }
                    float vx = best.x - b.x, vz = best.y - b.z;
                    face = Mathf.Abs(vx) > Mathf.Abs(vz) ? (vx > 0 ? faces[0] : faces[1]) : (vz > 0 ? faces[2] : faces[3]);
                }
                else face = rnd.Pick(faces);
                float fx = face[0], fz = face[1], ry = face[2];
                float fw = fx != 0 ? b.d : b.w;
                bool horiz = R() < (b.h > 45 ? .6f : .45f);
                if (horiz)
                {
                    bool big = b.h > 40 && RoadSide(b, face) && R() < .6f;
                    float bw = big ? 11 + R() * 7 : fw * (1.0f + R() * .3f), bh = bw / 2;
                    float outD = big ? 2.4f : .6f;
                    float y = Mathf.Min(b.h - bh / 2 - 1.5f, b.h * (.5f + R() * .3f));
                    if (y - bh / 2 < 4) continue;
                    PushSign((int)Mathf.Floor(R() * nH), b.x + fx * (b.w / 2 + outD), y, b.z + fz * (b.d / 2 + outD), ry, bw, bh);
                }
                else
                {
                    float bw = 2.2f + R() * 1.2f, bh = bw * 4, side = (R() < .5f ? -1 : 1) * Mathf.Max(0, fw / 2 - bw / 2 - .2f);
                    float y = Mathf.Min(b.h - bh / 2 - 1, b.h * (.4f + R() * .3f));
                    if (y - bh / 2 < 3) continue;
                    PushSign(nH + (int)Mathf.Floor(R() * nV), b.x + fx * (b.w / 2 + .6f) + (fz != 0 ? side : 0), y, b.z + fz * (b.d / 2 + .6f) + (fx != 0 ? side : 0), ry, bw, bh);
                }
            }
            // small signs at street level
            foreach (var b in place)
            {
                if (b.h < 9 || R() > .6f) continue;
                var opts = faces.Where(f => RoadSide(b, f)).ToArray(); if (opts.Length == 0) continue;
                var face = rnd.Pick(opts);
                float fx = face[0], fz = face[1], ry = face[2], fw = fx != 0 ? b.d : b.w;
                int n = 1 + (R() < .45f ? 1 : 0);
                for (int k = 0; k < n; k++)
                {
                    float side = (R() - .5f) * Mathf.Max(0, fw - 2);
                    if (R() < .6f)
                    {
                        float bw = 1.0f + R() * .5f, bh = bw * 4, y = 3.8f + bh / 2 + R() * 5;
                        if (y + bh / 2 > b.h - .5f) continue;
                        float outD = b.w / 2 * Mathf.Abs(fx) + b.d / 2 * Mathf.Abs(fz) + bw / 2 + .25f;
                        PushSign(nH + (int)Mathf.Floor(R() * nV), b.x + fx * outD + (fz != 0 ? side : 0), y, b.z + fz * outD + (fx != 0 ? side : 0), ry + Mathf.PI / 2, bw, bh);
                    }
                    else
                    {
                        float bw = 2.4f + R() * 1.8f, bh = bw / 2, y = 4.2f + bh / 2 + R() * 4;
                        if (y + bh / 2 > b.h - .5f) continue;
                        PushSign((int)Mathf.Floor(R() * nH), b.x + fx * (b.w / 2 + .45f) + (fz != 0 ? side : 0), y, b.z + fz * (b.d / 2 + .45f) + (fx != 0 ? side : 0), ry, bw, bh);
                    }
                }
            }
            // hero billboards inside each viewpoint's frame
            foreach (var l in CyberiaData.LOCS)
            {
                float vx = l.look.x - l.cam.x, vz = l.look.z - l.cam.z, va = Mathf.Atan2(vx, vz);
                var cand = new List<(CyberiaCityBuilder.Placement b, float d, float side)>();
                foreach (var b in place)
                {
                    if (b.h < 26 || NoSign(b)) continue;
                    float dx = b.x - l.cam.x, dz = b.z - l.cam.z, d = Mathf.Sqrt(dx * dx + dz * dz);
                    float da = Mathf.Atan2(dx, dz) - va; da = Mathf.Atan2(Mathf.Sin(da), Mathf.Cos(da));
                    if (d > 30 && d < 150 && Mathf.Abs(da) < .5f) cand.Add((b, d, Mathf.Sign(da)));
                }
                var used = new HashSet<string>(); int placed = 0;
                foreach (var c in cand.OrderBy(c => c.d))
                {
                    if (placed >= 4) break;
                    string key = c.side + ":" + Mathf.Floor(c.d / 30); if (!used.Add(key)) continue;
                    var b = c.b;
                    float tx = l.cam.x - b.x, tz = l.cam.z - b.z;
                    var face = Mathf.Abs(tx) > Mathf.Abs(tz) ? (tx > 0 ? faces[0] : faces[1]) : (tz > 0 ? faces[2] : faces[3]);
                    bool vertical = placed % 2 == 1;
                    float bw = vertical ? 3.4f : 13 + R() * 5, bh = vertical ? 13.6f : bw / 2;
                    float y = Mathf.Max(bh / 2 + 4, Mathf.Min(b.h - bh / 2 - 1, l.look.y + (R() - .3f) * 12));
                    if (y + bh / 2 > b.h) continue;
                    float outD = vertical ? .7f : 1.8f;
                    PushSign(vertical ? nH + (int)Mathf.Floor(R() * nV) : (int)Mathf.Floor(R() * nH), b.x + face[0] * (b.w / 2 + outD), y, b.z + face[1] * (b.d / 2 + outD), face[2], bw, bh);
                    placed++;
                }
            }
            for (int i = 0; i < slots.Length; i++)
            {
                string tex = i < nH ? AdH[i] : AdV[i - nH];
                var mat = Mat("Sign_" + tex, "Cyberia/Holo", m => m.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>($"{CyberiaData.Root}/Textures/Signs/{tex}.png")));
                Emit("Signs_" + tex, slots[i], mat, g);
            }
            Emit("SignProjectors", housing, Dress(0x16121e, 1, "VehDark"), g);
            Emit("SignProjectorLenses", lens, Glow(0x3ef2ff), g);
        }

        static string ClassOfId(string id) => CyberiaData.ClassOrder.First(c => CyberiaData.KIT[c].Values.Any(l => l.Contains(id)));

        // ------------------------------------------------------------------ street lamps and traffic-light poles

        public static readonly int[] LampHex = { 0x3ef2ff, 0xff3ea5, 0xffc46b };

        static void BuildStreetFurniture()
        {
            var g = Group("StreetFurniture", root);
            const int R = 6;
            var dark = new MeshBuilder3();
            var leds = LampHex.Select(_ => new MeshBuilder3()).ToArray();
            for (int k = -R; k <= R; k++)
            for (int id = -20; id <= 19; id++)
            {
                float al = id * 15 + 7.5f;
                for (int side = 0; side <= 1; side++)
                {
                    float s = side == 1 ? 1 : -1;
                    Lamp(dark, leds, k * 45 + s * 3.9f, al, -s, 0, Mathf.Abs(k * 7 + id * 3 + side) % 3);
                    Lamp(dark, leds, al, k * 45 + s * 3.9f, 0, -s, Mathf.Abs(k * 5 + id * 2 + side + 1) % 3);
                }
            }
            Emit("LampPoles", dark, Dress(0x16121e, 1, "VehDark"), g);
            for (int i = 0; i < 3; i++) Emit($"LampHeads_{LampHex[i]:x6}", leds[i], Glow(LampHex[i]), g);

            // traffic lights: two per crossing; the signal heads change colour at runtime (CyberiaStreetLife)
            var poles = new MeshBuilder3();
            foreach (var p in TrafficPoles())
            {
                var m = TRS(p.x, 0, p.z, p.yaw, 1, 1, 1);
                poles.Cylinder(.09f, .11f, 5.4f, 8, m * T(0, 2.7f, 0));
                poles.Box(2.7f, .09f, .09f, m * T(1.35f, 5.3f, 0));
                poles.Box(.34f, 1.0f, .34f, m * T(2.55f, 4.85f, 0));
            }
            Emit("TrafficLightPoles", poles, Dress(0x16121e, 1, "VehDark"), g);
        }

        static void Lamp(MeshBuilder3 dark, MeshBuilder3[] leds, float x, float z, float ax, float az, int c)
        {
            var m = TRS(x, 0, z, Mathf.Atan2(-az, ax), 1, 1, 1);
            dark.Cylinder(.07f, .1f, 5.2f, 8, m * T(0, 2.6f, 0));
            dark.Box(1.35f, .07f, .07f, m * T(.62f, 5.15f, 0));
            leds[c].Box(.9f, .07f, .26f, m * T(1.2f, 5.08f, 0));
            leds[c].Box(.12f, .5f, .12f, m * T(0, 3.4f, 0));
        }

        public struct Pole { public float x, z, yaw; public int kx, kz; public bool axisA; }

        /// <summary>Traffic-light poles in three.js coordinates (buildStreets in world.ts).</summary>
        public static List<Pole> TrafficPoles()
        {
            var list = new List<Pole>();
            for (int kx = -6; kx <= 6; kx++)
            for (int kz = -6; kz <= 6; kz++)
            {
                float x = kx * 45, z = kz * 45;
                if (CyberiaData.LOCS.Any(l => Mathf.Sqrt((x - l.obj.x) * (x - l.obj.x) + (z - l.obj.z) * (z - l.obj.z)) < 12)) continue;
                list.Add(new Pole { x = x + 3.9f, z = z + 3.9f, yaw = Mathf.Atan2(0, -1), kx = kx, kz = kz, axisA = true });
                list.Add(new Pole { x = x - 3.9f, z = z - 3.9f, yaw = Mathf.Atan2(-1, 0), kx = kx, kz = kz, axisA = false });
            }
            return list;
        }
    }
}
