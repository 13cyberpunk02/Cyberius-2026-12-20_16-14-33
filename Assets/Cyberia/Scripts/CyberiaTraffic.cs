using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Cyberia
{
    /// <summary>
    /// Everything that moves through Neo-Eden's streets and sky, drawn with GPU instancing:
    /// air traffic lanes (buildVehicles), ground cars that obey the traffic lights, the signal heads,
    /// and pedestrians who wait at the kerb (buildStreets). All logic runs in three.js coordinates
    /// and is converted when the instance matrices are written.
    /// </summary>
    [ExecuteAlways]
    public class CyberiaTraffic : MonoBehaviour
    {
        public const int TagNone = 0, TagPaint = 1, TagGlow = 2, TagLed = 3;

        [System.Serializable]
        public class InstModel
        {
            public string id;
            public Mesh mesh;
            public Material[] mats;   // one per submesh
            public int[] tags;        // per submesh: which per-instance colour tints it
        }

        [System.Serializable]
        public class PedModel
        {
            public string id;
            public Mesh body, canopy;
            public Material bodyMat, canopyMat;
        }

        [Header("Models")]
        public InstModel aircar, glider, aircab, drone, scout, shuttle;   // air traffic
        public InstModel sedan, cab, van;                                 // ground traffic
        public InstModel signalHead;                                      // traffic-light lamp
        public PedModel[] peds;
        public int seed = 4242;

        // ---------------------------------------------------------------- fleets

        class Fleet
        {
            public InstModel model;
            public readonly List<Matrix4x4> m = new List<Matrix4x4>();
            public Color[] paint, glow, led;
        }

        class Lane { public bool axisX; public int dir; public float lane, y, v, o, ph; public int paint, glow; }
        class Scout { public float cx, cz, cy, r, w, ph; public int led; }
        class GCar { public bool axisX; public int dir, k, idx, type; public float lane, p, v, vmax, ph; public int paint, glow; }
        class Ped { public bool axisX; public int k, dir, model, slot; public float line, p, sp, ph, s, walking = 1; public int coat, umb; }
        class Inter { public float x, z, off; }
        struct PoleRef { public Inter it; public bool axisA; public Matrix4x4 m; }

        List<Lane> coupes, wedges, taxis, dels, haul;
        List<Scout> scouts;
        List<GCar> gcars;
        Dictionary<string, List<GCar>> lanes;
        List<Ped> pedList;
        Dictionary<string, Inter> inter;
        List<PoleRef> poles;
        Fleet fCoupe, fWedge, fTaxi, fDel, fScout, fHaul, fSedan, fCab, fVan, fSignal;
        readonly List<Fleet>[] pedFleets = new List<Fleet>[0];
        List<Matrix4x4>[] pedM; List<Vector4>[] pedWalk; List<Vector4>[] pedTint, pedCanopyTint;
        bool built;

        static readonly int[] GlowC = { 0x3ef2ff, 0xff3ea5, 0xffc46b, 0x9b5bff };
        const float Cycle = 16;

        System.Random rng;
        float R() => (float)rng.NextDouble();
        T Pick<T>(T[] a) => a[(int)Mathf.Floor(R() * a.Length)];

        static readonly (float x, float z)[] LocObj = { (0, 0), (-78, -42), (64, -76), (26, 78), (-45, 45) };

        void OnEnable() { built = false; RenderPipelineManager.endContextRendering += OnFrameRendered; }
        void OnDisable() { RenderPipelineManager.endContextRendering -= OnFrameRendered; }

        // queued draws live until the next render: draw once per rendered frame, however often Update runs
        bool drawn;
        void OnFrameRendered(ScriptableRenderContext ctx, List<Camera> cams) => drawn = false;

        void Build()
        {
            rng = new System.Random(seed);
            int LaneK() { int k; do { k = (int)Mathf.Floor(R() * 13) - 6; } while (k == 0); return k; }
            Lane MakeLane(float y0, float ys, float v0, float vs, float off)
            {
                int dir = R() < .5f ? 1 : -1;
                bool ax = R() < .5f;
                return new Lane { axisX = ax, dir = dir, lane = LaneK() * 45 + dir * off, y = y0 + R() * ys, v = v0 + R() * vs, o = R() * 640, ph = R() * 6 };
            }
            float Corridor() => new[] { 15, 22, 29, 36 }[(int)Mathf.Floor(R() * 4)];
            List<Lane> Mk(int n, System.Func<Lane> f) { var l = new List<Lane>(); for (int i = 0; i < n; i++) l.Add(f()); return l; }

            coupes = Mk(50, () => { var c = MakeLane(0, 1.2f, 16, 20, 1.9f); c.paint = Pick(new[] { 0x7a0f2a, 0x18245e, 0x111016, 0x2c2c36, 0x3b1458, 0x0f4a4e, 0xc9ccd8 }); c.glow = Pick(GlowC); return c; });
            foreach (var c in coupes) c.y += Corridor();
            wedges = Mk(36, () => { var c = MakeLane(0, 1.2f, 22, 22, 1.9f); c.paint = Pick(new[] { 0xa01236, 0x101015, 0x2a1b6a, 0xd06a12, 0x116a52 }); c.glow = Pick(GlowC); return c; });
            foreach (var c in wedges) c.y += Corridor();
            taxis = Mk(30, () => { var c = MakeLane(0, 1.2f, 14, 14, 1.9f); c.paint = Pick(new[] { 0xd6a21e, 0xe0b030, 0xc58a18 }); c.glow = Pick(new[] { 0xffc46b, 0x3ef2ff }); return c; });
            foreach (var c in taxis) c.y += Corridor();
            dels = Mk(40, () => MakeLane(7, 6, 6, 6, (R() - .5f) * 5));
            haul = Mk(14, () => { var c = MakeLane(46, 14, 8, 5, 2.6f); c.paint = Pick(new[] { 0x2a3a5a, 0x4a2032, 0x3a3a42, 0x1e4a40 }); c.glow = Pick(GlowC); return c; });
            scouts = new List<Scout>();
            for (int i = 0; i < 40; i++)
            {
                var s = new Scout();
                if (i < 18) { var L = LocObj[i % 4]; bool hub = i % 4 == 0; s.cx = L.x; s.cz = L.z; s.r = (hub ? 22 : 15) + R() * 6; s.cy = 8 + R() * (hub ? 60 : 30); }
                else { int kx, kz; do { kx = (int)Mathf.Floor(R() * 11) - 5; kz = (int)Mathf.Floor(R() * 11) - 5; } while (kx == 0 && kz == 0); s.cx = kx * 45; s.cz = kz * 45; s.r = 1.5f + R() * 2.5f; s.cy = 8 + R() * 40; }
                s.w = (.25f + R() * .35f) * (R() < .5f ? 1 : -1); s.ph = R() * 6.28f; s.led = Pick(new[] { 0x3ef2ff, 0xff3ea5 });
                scouts.Add(s);
            }
            fCoupe = MakeFleet(aircar, coupes.Count, i => coupes[i].paint, i => coupes[i].glow);
            fWedge = MakeFleet(glider, wedges.Count, i => wedges[i].paint, i => wedges[i].glow);
            fTaxi = MakeFleet(aircab, taxis.Count, i => taxis[i].paint, i => taxis[i].glow);
            fDel = MakeFleet(drone, dels.Count, _ => 0xb4b8c8, _ => 0x39ff9c);
            fScout = MakeFleet(scout, scouts.Count, _ => 0x2b2340, i => scouts[i].led);
            fHaul = MakeFleet(shuttle, haul.Count, i => haul[i].paint, i => haul[i].glow);

            // intersections and traffic-light poles
            inter = new Dictionary<string, Inter>();
            poles = new List<PoleRef>();
            for (int kx = -6; kx <= 6; kx++)
            for (int kz = -6; kz <= 6; kz++)
            {
                float x = kx * 45, z = kz * 45;
                bool nearLoc = false;
                foreach (var l in LocObj) if (Mathf.Sqrt((x - l.x) * (x - l.x) + (z - l.z) * (z - l.z)) < 12) nearLoc = true;
                if (nearLoc) continue;
                var it = new Inter { x = x, z = z, off = (((kx * 37 + kz * 61) % (int)Cycle) + Cycle) % Cycle };
                inter[kx + "," + kz] = it;
                poles.Add(new PoleRef { it = it, axisA = true, m = ThreeSpace.TRS(new Vector3(x + 3.9f, 0, z + 3.9f), ThreeSpace.Euler(0, Mathf.Atan2(0, -1), 0), Vector3.one, false) });
                poles.Add(new PoleRef { it = it, axisA = false, m = ThreeSpace.TRS(new Vector3(x - 3.9f, 0, z - 3.9f), ThreeSpace.Euler(0, Mathf.Atan2(-1, 0), 0), Vector3.one, false) });
            }
            fSignal = new Fleet { model = signalHead, led = new Color[poles.Count] };

            // ground cars
            gcars = new List<GCar>();
            int RoadK() { int k; do { k = (int)Mathf.Floor(R() * 11) - 5; } while (k == 0); return k; }
            var counts = new int[3];
            for (int i = 0; i < 96; i++)
            {
                bool ax = R() < .5f; int dir = R() < .5f ? 1 : -1, k = RoadK();
                var c = new GCar { axisX = ax, dir = dir, k = k, lane = k * 45 + (ax ? dir * 1.5f : -dir * 1.5f), p = R() * 540 - 270, v = 6, vmax = 8 + R() * 5, type = i % 3, ph = R() * 6 };
                c.paint = Pick(new[] { 0x7a0f2a, 0x18245e, 0x111016, 0x2c2c36, 0x3b1458, 0xd6a21e, 0xc9ccd8 }); c.glow = Pick(new[] { 0x3ef2ff, 0xff3ea5, 0xffc46b });
                c.idx = counts[c.type]++;
                gcars.Add(c);
            }
            var byType = new List<GCar>[3]; for (int t = 0; t < 3; t++) byType[t] = gcars.FindAll(c => c.type == t);
            fSedan = MakeFleet(sedan, byType[0].Count, i => byType[0][i].paint, i => byType[0][i].glow);
            fCab = MakeFleet(cab, byType[1].Count, _ => 0xd6a21e, i => byType[1][i].glow);
            fVan = MakeFleet(van, byType[2].Count, i => byType[2][i].paint, i => byType[2][i].glow);
            lanes = new Dictionary<string, List<GCar>>();
            foreach (var c in gcars) { string key = (c.axisX ? "x" : "z") + c.k + ":" + c.dir; if (!lanes.TryGetValue(key, out var l)) lanes[key] = l = new List<GCar>(); l.Add(c); }

            // pedestrians
            pedList = new List<Ped>();
            int[] coats = { 0x2a2236, 0x3a2a2a, 0x1d2a3a, 0x4a3a2e, 0x2e2e34, 0x5a2440, 0x1f3a34, 0x6a6a72 };
            int[] umbC = { 0x3ef2ff, 0xff3ea5, 0xffc46b, 0x9b5bff, 0x5dff9e };
            for (int i = 0; i < 560; i++)
            {
                bool ax = R() < .5f;
                int k; do { k = (int)Mathf.Floor(R() * 9) - 4; } while (k == 0);
                int side = R() < .5f ? -1 : 1;
                var p = new Ped { axisX = ax, k = k, line = k * 45 + side * (3.3f + R() * 1.0f), p = R() * 320 - 160, dir = R() < .5f ? 1 : -1, sp = .9f + R() * .7f, ph = R() * 6.28f, s = .92f + R() * .16f, coat = Pick(coats), umb = R() < .33f ? Pick(umbC) : 0 };
                pedList.Add(p);
            }
            // umbrella carriers use the trench/visor models, everyone else one of the four walkers
            string[] umbModels = { "person_trench_lo", "person_visor_lo" }, walkModels = { "person_hoodie_lo", "person_tech_lo", "person_cyborg_lo", "person_rain_lo" };
            int np = peds?.Length ?? 0;
            pedM = new List<Matrix4x4>[np]; pedWalk = new List<Vector4>[np]; pedTint = new List<Vector4>[np]; pedCanopyTint = new List<Vector4>[np];
            for (int m = 0; m < np; m++) { pedM[m] = new List<Matrix4x4>(); pedWalk[m] = new List<Vector4>(); pedTint[m] = new List<Vector4>(); pedCanopyTint[m] = new List<Vector4>(); }
            for (int i = 0; i < pedList.Count; i++)
            {
                var p = pedList[i];
                string id = p.umb != 0 ? umbModels[i % 2] : walkModels[i % 4];
                p.model = System.Array.FindIndex(peds ?? new PedModel[0], x => x.id == id);
                if (p.model < 0) continue;
                p.slot = pedM[p.model].Count;
                pedM[p.model].Add(Matrix4x4.identity); pedWalk[p.model].Add(Vector4.zero);
                Color cc = ThreeSpace.Hex(p.coat, 1.6f); pedTint[p.model].Add(new Vector4(cc.r, cc.g, cc.b, 1));
                Color uc = ThreeSpace.Hex(p.umb != 0 ? p.umb : 0x3ef2ff); pedCanopyTint[p.model].Add(new Vector4(uc.r, uc.g, uc.b, 1));
            }
            built = true;
        }

        Fleet MakeFleet(InstModel model, int n, System.Func<int, int> paint, System.Func<int, int> glow)
        {
            var f = new Fleet { model = model, paint = new Color[n], glow = new Color[n] };
            for (int i = 0; i < n; i++) { f.paint[i] = ThreeSpace.Hex(paint(i)); f.glow[i] = ThreeSpace.Hex(glow(i)); f.m.Add(Matrix4x4.identity); }
            return f;
        }

        // ---------------------------------------------------------------- update

        static string LightState(Inter it, float t, bool axisA)
        {
            float ph = ((t + it.off) % Cycle + Cycle) % Cycle;
            if (axisA) return ph < 7 ? "g" : ph < 8.5f ? "y" : "r";
            return ph < 8.5f ? "r" : ph < 15 ? "g" : "y";
        }

        static Matrix4x4 OnLane(Lane c, float y, float pitch, float t)
        {
            float p = ((((c.o + c.v * t * c.dir) % 640) + 640) % 640) - 320;
            Vector3 pos; float yaw;
            if (c.axisX) { pos = new Vector3(p, y, c.lane); yaw = c.dir > 0 ? Mathf.PI / 2 : -Mathf.PI / 2; }
            else { pos = new Vector3(c.lane, y, p); yaw = c.dir > 0 ? 0 : Mathf.PI; }
            return ThreeSpace.TRS(pos, ThreeSpace.Euler(pitch, yaw, 0, "YXZ"), Vector3.one, false);
        }

        float lastT = -1;

        void Update()
        {
            if (!built) Build();
            float t = Application.isPlaying ? Time.time : (float)(Time.realtimeSinceStartupAsDouble % 1000.0);
            float dt = lastT < 0 ? 0 : Mathf.Clamp(t - lastT, 0, .05f);
            lastT = t;
            Step(t, dt);
            Draw();
        }

        /// <summary>Advances the simulation to time t (seconds).</summary>
        public void Step(float t, float dt)
        {
            if (!built) Build();
            for (int i = 0; i < coupes.Count; i++) fCoupe.m[i] = OnLane(coupes[i], coupes[i].y + Mathf.Sin(t * 1.3f + coupes[i].ph) * .25f, 0, t);
            for (int i = 0; i < wedges.Count; i++) fWedge.m[i] = OnLane(wedges[i], wedges[i].y + Mathf.Sin(t * 1.1f + wedges[i].ph) * .2f, 0, t);
            for (int i = 0; i < taxis.Count; i++) fTaxi.m[i] = OnLane(taxis[i], taxis[i].y + Mathf.Sin(t * 1.2f + taxis[i].ph) * .25f, 0, t);
            for (int i = 0; i < dels.Count; i++) fDel.m[i] = OnLane(dels[i], dels[i].y + Mathf.Sin(t * 2f + dels[i].ph) * .3f, .12f, t);
            for (int i = 0; i < haul.Count; i++) fHaul.m[i] = OnLane(haul[i], haul[i].y + Mathf.Sin(t * .6f + haul[i].ph) * .5f, 0, t);
            for (int i = 0; i < scouts.Count; i++)
            {
                var s = scouts[i]; float a = s.ph + s.w * t;
                var pos = new Vector3(s.cx + Mathf.Cos(a) * s.r, s.cy + Mathf.Sin(t * .9f + s.ph) * .7f, s.cz + Mathf.Sin(a) * s.r);
                fScout.m[i] = ThreeSpace.TRS(pos, ThreeSpace.Euler(.16f, Mathf.Atan2(-Mathf.Sin(a) * s.w, Mathf.Cos(a) * s.w), 0, "YXZ"), Vector3.one, false);
            }

            // signal heads
            fSignal.m.Clear();
            for (int i = 0; i < poles.Count; i++)
            {
                fSignal.m.Add(poles[i].m);
                string st = LightState(poles[i].it, t, poles[i].axisA);
                fSignal.led[i] = ThreeSpace.Hex(st == "g" ? 0x2bff8a : st == "y" ? 0xffc030 : 0xff2a40);
            }

            // ground cars: follow the car ahead, stop at red
            foreach (var list in lanes.Values)
            {
                int dir = list[0].dir;
                list.Sort((a, b) => ((a.p - b.p) * dir).CompareTo(0));
                for (int i = 0; i < list.Count; i++)
                {
                    var c = list[i];
                    float tv = c.vmax;
                    if (i + 1 < list.Count) { float gap = (list[i + 1].p - c.p) * dir; tv = Mathf.Min(tv, Mathf.Max(0, gap - 6) * 1.4f); }
                    int m; float stop;
                    if (dir > 0) { m = Mathf.CeilToInt((c.p + 5.2f + .01f) / 45); stop = m * 45 - 5.2f; } else { m = Mathf.FloorToInt((c.p - 5.2f - .01f) / 45); stop = m * 45 + 5.2f; }
                    float dist = (stop - c.p) * dir;
                    inter.TryGetValue(c.axisX ? m + "," + c.k : c.k + "," + m, out var it);
                    if (it != null && dist < 16)
                    {
                        string st = LightState(it, t, !c.axisX);
                        if (st == "r" || (st == "y" && dist > 4)) tv = Mathf.Min(tv, Mathf.Max(0, dist - .4f) * .9f);
                    }
                    c.v += (tv - c.v) * Mathf.Min(1, dt * 2.2f);
                    c.p += dir * c.v * dt;
                    if (c.p > 270) c.p -= 540; else if (c.p < -270) c.p += 540;
                    Vector3 pos; float yaw;
                    if (c.axisX) { pos = new Vector3(c.p, .02f, c.lane); yaw = dir > 0 ? Mathf.PI / 2 : -Mathf.PI / 2; }
                    else { pos = new Vector3(c.lane, .02f, c.p); yaw = dir > 0 ? 0 : Mathf.PI; }
                    var f = c.type == 0 ? fSedan : c.type == 1 ? fCab : fVan;
                    f.m[c.idx] = ThreeSpace.TRS(pos, ThreeSpace.Euler(0, yaw, 0), Vector3.one, false);
                }
            }

            // pedestrians wait at the kerb while cars on the crossing road have green
            foreach (var p in pedList)
            {
                if (p.model < 0) continue;
                float go = 1;
                int m; float edge;
                if (p.dir > 0) { m = Mathf.CeilToInt((p.p + 3.4f) / 45); edge = m * 45 - 3.4f; } else { m = Mathf.FloorToInt((p.p - 3.4f) / 45); edge = m * 45 + 3.4f; }
                float dist = (edge - p.p) * p.dir;
                if (dist < .6f && dist > -.05f && inter.TryGetValue(p.axisX ? m + "," + p.k : p.k + "," + m, out var it))
                    if (LightState(it, t, p.axisX) != "r") go = 0;
                p.walking += (go - p.walking) * Mathf.Min(1, dt * 6);
                p.p += p.dir * p.sp * p.walking * dt;
                if (p.p > 160) p.p -= 320; else if (p.p < -160) p.p += 320;
                p.ph += p.sp * 3.6f * p.walking * dt;
                float bob = Mathf.Abs(Mathf.Sin(p.ph)) * .04f * p.walking;
                Vector3 pos = p.axisX ? new Vector3(p.p, bob, p.line) : new Vector3(p.line, bob, p.p);
                float yaw = p.axisX ? (p.dir > 0 ? Mathf.PI / 2 : -Mathf.PI / 2) : (p.dir > 0 ? 0 : Mathf.PI);
                pedM[p.model][p.slot] = ThreeSpace.TRS(pos, ThreeSpace.Euler(0, yaw, 0), Vector3.one * p.s, false);
                pedWalk[p.model][p.slot] = new Vector4(p.ph, p.walking, 0, 0);
            }
        }

        // ---------------------------------------------------------------- drawing

        readonly Matrix4x4[] mBuf = new Matrix4x4[1023];
        readonly Vector4[] cBuf = new Vector4[1023], wBuf = new Vector4[1023];
        MaterialPropertyBlock mpb;
        static readonly int TintId = Shader.PropertyToID("_Tint"), WalkId = Shader.PropertyToID("_Walk");

        void Draw()
        {
            if (drawn) return;
            drawn = true;
            mpb ??= new MaterialPropertyBlock();
            foreach (var f in new[] { fCoupe, fWedge, fTaxi, fDel, fScout, fHaul, fSedan, fCab, fVan, fSignal }) DrawFleet(f);
            for (int m = 0; peds != null && m < peds.Length; m++)
            {
                var pm = peds[m];
                if (pm.body) DrawPed(pm.body, pm.bodyMat, pedM[m], pedWalk[m], pedTint[m]);
                if (pm.canopy) DrawPed(pm.canopy, pm.canopyMat, pedM[m], pedWalk[m], pedCanopyTint[m]);
            }
        }

        void DrawFleet(Fleet f)
        {
            if (f == null || f.model == null || f.model.mesh == null) return;
            int n = f.m.Count;
            for (int sub = 0; sub < f.model.mesh.subMeshCount && sub < f.model.mats.Length; sub++)
            {
                var mat = f.model.mats[sub]; if (mat == null) continue;
                int tag = f.model.tags[sub];
                for (int start = 0; start < n; start += 1023)
                {
                    int cnt = Mathf.Min(1023, n - start);
                    for (int i = 0; i < cnt; i++)
                    {
                        mBuf[i] = f.m[start + i];
                        Color c = tag == TagPaint ? f.paint[start + i] : tag == TagGlow ? f.glow[start + i] : tag == TagLed ? (f.led != null ? f.led[start + i] : f.glow[start + i]) : Color.white;
                        cBuf[i] = new Vector4(c.r, c.g, c.b, 1);
                    }
                    mpb.Clear();
                    mpb.SetVectorArray(TintId, cBuf);
                    Graphics.DrawMeshInstanced(f.model.mesh, sub, mat, mBuf, cnt, mpb, ShadowCastingMode.Off, false, 0, null, LightProbeUsage.Off);
                }
            }
        }

        void DrawPed(Mesh mesh, Material mat, List<Matrix4x4> ms, List<Vector4> walk, List<Vector4> tint)
        {
            if (mat == null) return;
            int n = ms.Count;
            for (int start = 0; start < n; start += 1023)
            {
                int cnt = Mathf.Min(1023, n - start);
                for (int i = 0; i < cnt; i++) { mBuf[i] = ms[start + i]; wBuf[i] = walk[start + i]; cBuf[i] = tint[start + i]; }
                mpb.Clear();
                mpb.SetVectorArray(WalkId, wBuf);
                mpb.SetVectorArray(TintId, cBuf);
                Graphics.DrawMeshInstanced(mesh, 0, mat, mBuf, cnt, mpb, ShadowCastingMode.Off, false, 0, null, LightProbeUsage.Off);
            }
        }
    }
}
