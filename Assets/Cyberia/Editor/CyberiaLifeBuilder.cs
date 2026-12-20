using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Cyberia.EditorTools
{
    /// <summary>
    /// Living parts of Neo-Eden: instanced traffic and pedestrians (meshes baked from the GLB models),
    /// hologram fauna, advertising airships, the three landmarks and the sky planet.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class CyberiaLifeBuilder
    {
        const string BakeDir = CyberiaData.GenDir + "/Baked";
        static Dictionary<string, object> json;

        static Material Mat(string name, string shader, System.Action<Material> setup)
        {
            string dir = CyberiaData.MatDir + "/Life";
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

        static Material Veh(string name, int hex, int kind, float metal = .7f, float rough = .4f) =>
            Mat("Veh_" + name, "Cyberia/Vehicle", m => { m.SetColor("_Color", ThreeSpace.Hex(hex)); m.SetFloat("_Kind", kind); m.SetFloat("_Metal", metal); m.SetFloat("_Rough", rough); });

        /// <summary>TRF_MAT of world.ts: traffic GLB material names onto the shared materials, with the tint tag.</summary>
        public static (Material mat, int tag) Traffic(string name)
        {
            switch (name)
            {
                case "paint": return (Veh("paint", 0xffffff, 0, .75f, .32f), CyberiaTraffic.TagPaint);
                case "paint2": return (Veh("dark", 0x16121e, 0, .7f, .42f), CyberiaTraffic.TagNone);
                case "trim": case "rubber": return (Veh("trim", 0x22242c, 0, .6f, .55f), CyberiaTraffic.TagNone);
                case "cargo": return (Veh("cargo", 0x6b4a2a, 0, .05f, .9f), CyberiaTraffic.TagNone);
                case "glass": return (Veh("glass", 0x0a1828, 2, .95f, .06f), CyberiaTraffic.TagNone);
                case "chrome": return (Veh("chrome", 0xb9bfd0, 1, 1, .18f), CyberiaTraffic.TagNone);
                case "neon": return (Veh("neon", 0xffffff, 3), CyberiaTraffic.TagGlow);
                case "light_head": return (Veh("head", 0xffffff, 3), CyberiaTraffic.TagNone);
                case "light_tail": return (Veh("tail", 0xff3a6a, 3), CyberiaTraffic.TagNone);
                case "light_amber": return (Veh("amber", 0xffb35c, 3), CyberiaTraffic.TagNone);
                case "thrust": return (Veh("thrust", 0x3ef2ff, 3), CyberiaTraffic.TagNone);
                case "rotor_disc": return (Mat("Veh_rotor", "Cyberia/Beam", m => { m.SetColor("_Color", ThreeSpace.Hex(0xb8c6ff)); m.SetFloat("_Mode", 1); m.SetFloat("_Opacity", .18f); }), CyberiaTraffic.TagNone);
                default: return (Veh("dark", 0x16121e, 0, .7f, .42f), CyberiaTraffic.TagNone);
            }
        }

        static Dictionary<string, object> Json => json ??= MiniJson.Parse(File.ReadAllText(CyberiaData.MaterialsJson)) as Dictionary<string, object>;

        static Dictionary<string, object> Params(string model, string mat) =>
            Json.TryGetValue(model, out var m) && ((Dictionary<string, object>)m).TryGetValue(mat, out var p) ? (Dictionary<string, object>)p : null;

        static Color SRGB(Dictionary<string, object> p, string key, float mul = 1)
        {
            if (p == null || !p.TryGetValue(key, out var v) || !(v is List<object> l)) return Color.black;
            return new Color(CyberiaMaterialLibrary.ToSRGB(System.Convert.ToSingle(l[0]) * mul), CyberiaMaterialLibrary.ToSRGB(System.Convert.ToSingle(l[1]) * mul), CyberiaMaterialLibrary.ToSRGB(System.Convert.ToSingle(l[2]) * mul), 1);
        }
        static float F(Dictionary<string, object> p, string key, float def) => p != null && p.TryGetValue(key, out var v) && v != null ? System.Convert.ToSingle(v) : def;

        /// <summary>A glTF material of a non-building model as a Cyberia material (train, planet extras).</summary>
        public static Material FromGltf(string model, string name, float fogMul = 1)
        {
            var p = Params(model, name);
            Color e = SRGB(p, "emissive");
            float strength = F(p, "emissiveStrength", 1);
            string key = $"Gltf_{model}_{name}";
            if (e.maxColorComponent > 0.01f)
            {
                float k = Mathf.Min(1.5f, strength / 2.4f);
                return Mat(key, "Cyberia/Glow", m => { m.SetColor("_Color", e * k); m.SetFloat("_FogMul", fogMul); });
            }
            Color c = SRGB(p, "baseColor");
            float metal = F(p, "metallic", 0), rough = F(p, "roughness", .5f);
            int kind = name.Contains("glass") || name.Contains("window") ? 2 : metal > .5f && rough < .2f ? 1 : 0;
            return Mat(key, "Cyberia/Vehicle", m => { m.SetColor("_Color", c); m.SetFloat("_Kind", kind); m.SetFloat("_Metal", metal); m.SetFloat("_Rough", rough); m.SetFloat("_FogMul", fogMul); });
        }

        // ---------------------------------------------------------------- baking

        struct Part { public Mesh mesh; public int sub; public string mat; public Matrix4x4 m; public Transform node; }

        static List<Part> Parts(GameObject prefab)
        {
            var list = new List<Part>();
            var root = prefab.transform;
            foreach (var mf in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                var r = mf.GetComponent<MeshRenderer>();
                if (mf.sharedMesh == null || r == null) continue;
                // prefab space, including the root rotation Unity adds for the axis conversion
                var m = mf.transform.localToWorldMatrix;
                for (int s = 0; s < mf.sharedMesh.subMeshCount; s++)
                    list.Add(new Part { mesh = mf.sharedMesh, sub = s, mat = s < r.sharedMaterials.Length && r.sharedMaterials[s] ? r.sharedMaterials[s].name : "", m = m, node = mf.transform });
            }
            return list;
        }

        /// <summary>Merges a model into one mesh with a submesh per material name.</summary>
        static Mesh Bake(string name, IEnumerable<Part> parts, out List<string> matNames)
        {
            var groups = parts.GroupBy(p => p.mat).ToList();
            matNames = groups.Select(g => g.Key).ToList();
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>();
            var subs = new List<List<int>>();
            foreach (var g in groups)
            {
                var tri = new List<int>();
                foreach (var p in g)
                {
                    var pv = p.mesh.vertices; var pn = p.mesh.normals; var pu = p.mesh.uv;
                    var idx = p.mesh.GetTriangles(p.sub);
                    var map = new Dictionary<int, int>();
                    foreach (int i in idx)
                    {
                        if (!map.TryGetValue(i, out int o))
                        {
                            o = v.Count; map[i] = o;
                            v.Add(p.m.MultiplyPoint3x4(pv[i]));
                            n.Add(pn.Length > i ? p.m.MultiplyVector(pn[i]).normalized : Vector3.up);
                            uv.Add(pu.Length > i ? pu[i] : Vector2.zero);
                        }
                        tri.Add(o);
                    }
                }
                subs.Add(tri);
            }
            var mesh = new Mesh { name = name, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv);
            mesh.subMeshCount = subs.Count;
            for (int i = 0; i < subs.Count; i++) mesh.SetTriangles(subs[i], i);
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, $"{BakeDir}/{name}.asset");
            return mesh;
        }

        static GameObject Prefab(string id) => AssetDatabase.LoadAssetAtPath<GameObject>($"{CyberiaData.ModelsCity}/{id}.fbx");

        static CyberiaTraffic.InstModel BakeTraffic(string id)
        {
            var prefab = Prefab(id);
            if (prefab == null) return null;
            var mesh = Bake(id, Parts(prefab), out var names);
            var model = new CyberiaTraffic.InstModel { id = id, mesh = mesh, mats = new Material[names.Count], tags = new int[names.Count] };
            for (int i = 0; i < names.Count; i++) { var (m, tag) = Traffic(names[i]); model.mats[i] = m; model.tags[i] = tag; }
            return model;
        }

        static int PartOf(string n) =>
            Regex.IsMatch(n, "thigh_L") ? 1 : Regex.IsMatch(n, "thigh_R") ? 2 : Regex.IsMatch(n, "shin_L") ? 3 : Regex.IsMatch(n, "shin_R") ? 4 :
            Regex.IsMatch(n, "arm_L") ? 5 : Regex.IsMatch(n, "arm_R") ? 6 : Regex.IsMatch(n, "hold_") ? 7 : 0;

        /// <summary>A citizen: limb part and joint pivots per vertex so the walk cycle runs in the vertex shader.</summary>
        static CyberiaTraffic.PedModel BakePed(string id)
        {
            var prefab = Prefab(id);
            if (prefab == null) return null;
            var root = prefab.transform;
            Mesh Build(bool canopy)
            {
                var v = new List<Vector3>(); var n = new List<Vector3>(); var part = new List<Vector2>(); var piv = new List<Vector3>(); var piv2 = new List<Vector3>(); var col = new List<Vector4>();
                var tri = new List<int>();
                foreach (var p in Parts(prefab))
                {
                    string name = Regex.Replace(p.mat, @"\.\d+$", "");
                    bool isCanopy = name == "umbrella";
                    if (name == "raincoat" || isCanopy != canopy) continue;
                    int k = 0; Transform joint = null, hip = null;
                    for (var node = p.node; node != null && node != root; node = node.parent)
                    {
                        int pk = PartOf(node.name);
                        if (pk != 0 && k == 0) { k = pk; joint = node; }
                        if (node.name.Contains("thigh_") && k > 2 && k < 5) hip = node;
                    }
                    Vector3 pv = joint ? joint.position : Vector3.zero;
                    Vector3 pv2 = hip ? hip.position : pv;
                    var prm = Params(id, name);
                    bool glowing = name.StartsWith("neon") || name.StartsWith("light");
                    Color c = glowing ? SRGB(prm, "emissive", 1.4f) : SRGB(prm, "baseColor");
                    float kind = glowing ? 4 : name == "cloth_a" ? 3 : (F(prm, "metallic", 0) > .5f ? 1 : 0);
                    var pvx = p.mesh.vertices; var pn = p.mesh.normals;
                    var map = new Dictionary<int, int>();
                    foreach (int i in p.mesh.GetTriangles(p.sub))
                    {
                        if (!map.TryGetValue(i, out int o))
                        {
                            o = v.Count; map[i] = o;
                            v.Add(p.m.MultiplyPoint3x4(pvx[i])); n.Add(p.m.MultiplyVector(pn[i]).normalized);
                            part.Add(new Vector2(k, 0)); piv.Add(pv); piv2.Add(pv2); col.Add(new Vector4(c.r, c.g, c.b, kind));
                        }
                        tri.Add(o);
                    }
                }
                if (v.Count == 0) return null;
                var mesh = new Mesh { name = id + (canopy ? "_canopy" : "_body"), indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(1, part); mesh.SetUVs(2, piv); mesh.SetUVs(3, piv2); mesh.SetUVs(4, col);
                mesh.SetTriangles(tri, 0);
                mesh.bounds = new Bounds(new Vector3(0, 1, 0), new Vector3(4, 4, 4));
                AssetDatabase.CreateAsset(mesh, $"{BakeDir}/{mesh.name}.asset");
                return mesh;
            }
            return new CyberiaTraffic.PedModel
            {
                id = id, body = Build(false), canopy = Build(true),
                bodyMat = Mat("Ped", "Cyberia/Ped", null), canopyMat = Mat("PedCanopy", "Cyberia/PedCanopy", null),
            };
        }

        // ---------------------------------------------------------------- entry

        public static void Build(Transform root)
        {
            json = MiniJson.Parse(File.ReadAllText(CyberiaData.MaterialsJson)) as Dictionary<string, object>;
            if (AssetDatabase.IsValidFolder(BakeDir)) AssetDatabase.DeleteAsset(BakeDir);
            Directory.CreateDirectory(BakeDir);
            AssetDatabase.Refresh();
            var life = new GameObject("Life").transform; life.SetParent(root, false);

            // traffic, signal heads and citizens
            var tr = life.gameObject.AddComponent<CyberiaTraffic>();
            tr.aircar = BakeTraffic("tr_aircar"); tr.glider = BakeTraffic("tr_glider"); tr.aircab = BakeTraffic("tr_aircab");
            tr.drone = BakeTraffic("tr_drone"); tr.scout = BakeTraffic("tr_scout"); tr.shuttle = BakeTraffic("tr_shuttle");
            tr.sedan = BakeTraffic("tr_sedan"); tr.cab = BakeTraffic("tr_cab"); tr.van = BakeTraffic("tr_van");
            var head = new MeshBuilder3(); head.Sphere(.16f, 10, 8, Matrix4x4.Translate(new Vector3(2.55f, 4.85f, 0)));
            var headMesh = head.ToMesh("SignalHead"); AssetDatabase.CreateAsset(headMesh, $"{BakeDir}/SignalHead.asset");
            tr.signalHead = new CyberiaTraffic.InstModel { id = "signal", mesh = headMesh, mats = new[] { Veh("led", 0xffffff, 3) }, tags = new[] { CyberiaTraffic.TagLed } };
            tr.peds = new[] { "person_trench_lo", "person_visor_lo", "person_hoodie_lo", "person_tech_lo", "person_cyborg_lo", "person_rain_lo" }
                .Select(BakePed).Where(p => p != null).ToArray();

            BuildFish(life);
            BuildAirships(life);
            BuildLandmarks(root);
            BuildPlanet(root);
        }

        // ---------------------------------------------------------------- fish

        static void BuildFish(Transform parent)
        {
            var g = new GameObject("HoloFauna").transform; g.SetParent(parent, false);
            var parts = new Dictionary<string, int> { { "skin", 0 }, { "fin", 1 }, { "gill", 2 }, { "eye", 2 }, { "ridge", 3 }, { "mouth", 3 } };
            void Add(string id, float scale, int colA, int colB, float r, float y, float w, float ph, float bob, int n)
            {
                var prefab = Prefab(id); if (prefab == null) return;
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>($"{BakeDir}/{id}.asset") ?? Bake(id, Parts(prefab), out _);
                var names = Parts(prefab).GroupBy(p => p.mat).Select(x => x.Key).ToList();
                // the model is mirrored in z: the nose sits at min z, so measure from the tail at max z (negative length)
                var b = mesh.bounds; float len = -b.size.z, z0 = b.max.z;
                var go = new GameObject($"{id}_{n}");
                go.transform.SetParent(g, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.sharedMaterials = names.Select(nm =>
                {
                    string clean = Regex.Replace(nm, @"\.\d+$", "");
                    int part = parts.TryGetValue(clean, out int pp) ? pp : 3;
                    var prm = Params(id, clean);
                    string tex = prm != null && prm.TryGetValue("baseTex", out var t) ? t as string : null;
                    var map = tex != null ? AssetDatabase.LoadAssetAtPath<Texture2D>($"{CyberiaData.ModelTextures}/{id}__{tex}.png") : null;
                    return Mat($"Fish_{id}_{n}_{clean}", "Cyberia/Fish", m =>
                    {
                        m.SetTexture("_MainTex", map); m.SetFloat("_HasMap", map ? 1 : 0);
                        m.SetColor("_ColA", ThreeSpace.Hex(colA)); m.SetColor("_ColB", ThreeSpace.Hex(colB));
                        m.SetFloat("_Part", part); m.SetFloat("_Len", len); m.SetFloat("_Z0", z0); m.SetFloat("_Ph", ph);
                    });
                }).ToArray();
                var swim = go.AddComponent<FishSwim>();
                swim.radius = r; swim.height = y; swim.angular = w; swim.phase = ph; swim.bob = bob; swim.scale = scale;
                go.layer = 4; // hidden from the street reflection, as in world.ts
            }
            Add("whale_shark", 4.2f, 0x7ad8ff, 0x6a5cff, 150, 150, .022f, 0, 9, 0);
            Add("whale_shark", 3.4f, 0x3ef2ff, 0xb46bff, 230, 118, -.016f, 2.8f, 7, 1);
            Add("koi_kohaku", 8.5f, 0xff8a4d, 0xff3ea5, 62, 62, .05f, 1.2f, 6, 0);
            Add("koi_showa", 9.5f, 0xffb05a, 0x3ef2ff, 104, 94, -.034f, 4.0f, 6, 0);
        }

        // ---------------------------------------------------------------- airships

        static void BuildAirships(Transform parent)
        {
            var g = new GameObject("Airships").transform; g.SetParent(parent, false);
            string[] banners = { "banner_cyberius", "banner_nocturne", "banner_orbit" };
            // hull: a lathe of a teardrop profile, turned to lie along z
            var hull = new MeshBuilder3();
            var prof = new List<Vector2>();
            for (int i = 0; i <= 24; i++) { float t = i / 24f; float r = 6.5f * Mathf.Pow(Mathf.Sin(Mathf.PI * t), .7f); if (t < .5f) r *= .78f + .22f * (t / .5f); prof.Add(new Vector2(Mathf.Max(r, .001f), (t - .5f) * 48)); }
            Lathe(hull, prof, 40, Matrix4x4.Rotate(Quaternion.Euler(90, 0, 0)));
            for (int k = 0; k < 4; k++) Fin(hull, Matrix4x4.Rotate(Quaternion.Euler(0, 0, k * 90)));
            var hullMesh = hull.ToMesh("AirshipHull"); AssetDatabase.CreateAsset(hullMesh, $"{BakeDir}/AirshipHull.asset");
            var gond = new MeshBuilder3(); gond.Box(3.2f, 1.8f, 8, 0, -7.2f, 2); gond.Box(.3f, 1.6f, .3f, -1, -5.8f, 0); gond.Box(.3f, 1.6f, .3f, 1, -5.8f, 4);
            var gondMesh = gond.ToMesh("AirshipGondola"); AssetDatabase.CreateAsset(gondMesh, $"{BakeDir}/AirshipGondola.asset");
            var amber = new MeshBuilder3(); amber.Box(3.26f, .4f, 6.4f, 0, -7.0f, 2);
            var amberMesh = amber.ToMesh("AirshipAmber"); AssetDatabase.CreateAsset(amberMesh, $"{BakeDir}/AirshipAmber.asset");
            var red = new MeshBuilder3(); red.Sphere(.35f, 8, 6, Matrix4x4.Translate(new Vector3(-6.4f, 0, 6)));
            var green = new MeshBuilder3(); green.Sphere(.35f, 8, 6, Matrix4x4.Translate(new Vector3(6.4f, 0, 6)));
            var redMesh = red.ToMesh("AirshipNavRed"); AssetDatabase.CreateAsset(redMesh, $"{BakeDir}/AirshipNavRed.asset");
            var greenMesh = green.ToMesh("AirshipNavGreen"); AssetDatabase.CreateAsset(greenMesh, $"{BakeDir}/AirshipNavGreen.asset");
            var ban = new MeshBuilder3();
            foreach (int s in new[] { -1, 1 }) ban.Plane(20, 3.2f, Matrix4x4.TRS(new Vector3(s * 6.9f, .8f, 0), Quaternion.Euler(0, s * 90, 0), Vector3.one));
            var banMesh = ban.ToMesh("AirshipBanners"); AssetDatabase.CreateAsset(banMesh, $"{BakeDir}/AirshipBanners.asset");
            var cone = new MeshBuilder3(); cone.Cylinder(0, 16, 110, 32, Matrix4x4.Translate(new Vector3(0, -55, 0)), true);
            var coneMesh = cone.ToMesh("AirshipCone"); AssetDatabase.CreateAsset(coneMesh, $"{BakeDir}/AirshipCone.asset");

            for (int i = 0; i < 3; i++)
            {
                var ship = new GameObject("Airship" + i).transform; ship.SetParent(g, false);
                MeshGO("Hull", hullMesh, Veh("airshipHull", 0x2a2440, 0, .6f, .38f), ship);
                MeshGO("Gondola", gondMesh, Veh("dark", 0x16121e, 0, .7f, .42f), ship);
                MeshGO("Amber", amberMesh, Veh("amber", 0xffb35c, 3), ship);
                MeshGO("NavRed", redMesh, Veh("navRed", 0xff3a5a, 3), ship);
                MeshGO("NavGreen", greenMesh, Veh("navGreen", 0x39ff9c, 3), ship);
                string tex = banners[i];
                var bm = Mat("Banner_" + tex, "Cyberia/Holo", m => m.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>($"{CyberiaData.Root}/Textures/Signs/{tex}.png")));
                MeshGO("Banners", banMesh, bm, ship);
                var coneT = new GameObject("ConePivot").transform; coneT.SetParent(ship, false);
                coneT.localPosition = ThreeSpace.P(0, -8.2f, 2);
                MeshGO("Cone", coneMesh, Mat("AirshipCone", "Cyberia/Beam", m => { m.SetColor("_Color", ThreeSpace.Hex(0x8fe9ff)); m.SetFloat("_Mode", 1); m.SetFloat("_Opacity", .045f); }), coneT);
                var fl = ship.gameObject.AddComponent<AirshipFlight>();
                fl.radius = 170 + i * 38; fl.height = 96 + i * 12; fl.angular = (.02f + i * .006f) * (i % 2 == 1 ? -1 : 1); fl.phase = i * 2.1f; fl.index = i;
                fl.cone = coneT; fl.banner = bm;
            }
        }

        static void Lathe(MeshBuilder3 mb, List<Vector2> prof, int seg, Matrix4x4 m)
        {
            // approximate a LatheGeometry with stacked open cylinders between consecutive profile points
            for (int i = 0; i < prof.Count - 1; i++)
            {
                Vector2 a = prof[i], b = prof[i + 1];
                float h = b.y - a.y; if (Mathf.Abs(h) < 1e-4f) continue;
                mb.Cylinder(b.x, a.x, h, seg, m * Matrix4x4.Translate(new Vector3(0, (a.y + b.y) / 2, 0)), true);
            }
        }

        static void Fin(MeshBuilder3 mb, Matrix4x4 m)
        {
            // profile (x = length axis, y = height) extruded 0.35 thick, then turned so x runs along -z... (world.ts finGeo)
            Vector2[] s = { new Vector2(-16, 2), new Vector2(-23.5f, .8f), new Vector2(-25, 6.5f), new Vector2(-20.5f, 6.5f) };
            Vector2 c = Vector2.zero; foreach (var p in s) c += p; c /= s.Length;
            // a fin is thin: one box per edge of the quad keeps it simple and solid
            var rot = m * Matrix4x4.Rotate(Quaternion.Euler(0, -90, 0));
            float len = Vector2.Distance(s[0], s[2]) * .5f;
            mb.Box(Mathf.Abs(s[2].x - s[0].x) * .8f, Mathf.Abs(s[2].y - s[0].y), .35f, rot * Matrix4x4.Translate(new Vector3(c.x, c.y, 0)));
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

        // ---------------------------------------------------------------- landmarks

        static Transform Holder(string name, Transform parent, Vector3 pos3, float scale)
        {
            var t = new GameObject(name).transform; t.SetParent(parent, false);
            t.localPosition = ThreeSpace.P(pos3); t.localScale = Vector3.one * scale;
            return t;
        }

        static Transform Model(string id, Transform holder)
        {
            var prefab = Prefab(id); if (prefab == null) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, holder);
            // hierarchy models import mirrored in z like the world: no correction needed
            return go.transform;
        }

        static void BuildLandmarks(Transform root)
        {
            var g = new GameObject("Landmarks").transform; g.SetParent(root, false);
            Vector3 Loc(string k) => CyberiaData.LOCS.First(l => l.key == k).obj;

            // hub: the utopia spire with a soft light column above the orb
            var hub = Holder("Spire", g, Loc("hub"), .85f);
            var hubAnim = hub.gameObject.AddComponent<LandmarkAnimator>();
            hubAnim.kind = LandmarkAnimator.Kind.Spire; hubAnim.model = Model("landmark_spire", hub);
            Column(hub, 0x3ef2ff, .3f, 2.2f, 140, 99, .07f);

            // about: the Archive with three orbiting holo panels and a beam into the clouds
            var arc = Holder("Archive", g, Loc("about"), 1);
            var arcAnim = arc.gameObject.AddComponent<LandmarkAnimator>();
            arcAnim.kind = LandmarkAnimator.Kind.Archive; arcAnim.model = Model("landmark_archive", arc);
            Column(arc, 0xff3ea5, .25f, 1.6f, 120, 40, .1f);
            var pm = new MeshBuilder3(); pm.Plane(7, 3.5f, Matrix4x4.identity);
            var panelMesh = pm.ToMesh("ArchivePanel"); AssetDatabase.CreateAsset(panelMesh, $"{BakeDir}/ArchivePanel.asset");
            arcAnim.panels = new[] { "panel_archive", "panel_experience", "panel_data" }.Select(tex =>
                MeshGO(tex, panelMesh, Mat("Panel_" + tex, "Cyberia/Holo", m => m.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>($"{CyberiaData.Root}/Textures/Signs/{tex}.png"))), arc).transform).ToArray();

            // contact: the signal tower; waves roll out over the plaza and around the dish crown
            var sig = Holder("Signal", g, Loc("contact"), 1);
            var sigAnim = sig.gameObject.AddComponent<LandmarkAnimator>();
            sigAnim.kind = LandmarkAnimator.Kind.Signal; sigAnim.model = Model("landmark_signal", sig);
            var ring = new MeshBuilder3(); ring.Ring(.96f, 1, 96, Matrix4x4.Rotate(Quaternion.Euler(-90, 0, 0)));
            var ringMesh = ring.ToMesh("SignalWave"); AssetDatabase.CreateAsset(ringMesh, $"{BakeDir}/SignalWave.asset");
            var waves = new List<Transform>(); var wm = new List<Material>();
            for (int i = 0; i < 3; i++)
            {
                var mat = Mat("SignalWave" + i, "Cyberia/Beam", m => { m.SetColor("_Color", ThreeSpace.Hex(0x3ef2ff)); m.SetFloat("_Mode", 1); });
                var go = MeshGO("Wave" + i, ringMesh, mat, sig); go.transform.localPosition = new Vector3(0, .5f, 0);
                waves.Add(go.transform); wm.Add(mat);
            }
            var sky = new List<Transform>(); var sm = new List<Material>();
            for (int i = 0; i < 2; i++)
            {
                var mat = Mat("SignalSkyWave" + i, "Cyberia/Beam", m => { m.SetColor("_Color", ThreeSpace.Hex(0xff3ea5)); m.SetFloat("_Mode", 1); });
                var go = MeshGO("SkyWave" + i, ringMesh, mat, sig); go.transform.localPosition = new Vector3(0, 54, 0);
                sky.Add(go.transform); sm.Add(mat);
            }
            sigAnim.waves = waves.ToArray(); sigAnim.waveMats = wm.ToArray(); sigAnim.skyWaves = sky.ToArray(); sigAnim.skyWaveMats = sm.ToArray();
        }

        static void Column(Transform parent, int hex, float rTop, float rBottom, float h, float y, float opacity)
        {
            var mb = new MeshBuilder3(); mb.Cylinder(rTop, rBottom, h, 16, Matrix4x4.Translate(new Vector3(0, h / 2, 0)), true);
            var mesh = mb.ToMesh("Column_" + parent.name); AssetDatabase.CreateAsset(mesh, $"{BakeDir}/Column_{parent.name}.asset");
            var go = MeshGO("LightColumn", mesh, Mat("Column_" + parent.name, "Cyberia/Beam", m => { m.SetColor("_Color", ThreeSpace.Hex(hex)); m.SetFloat("_Mode", 1); m.SetFloat("_Opacity", opacity); }), parent);
            go.transform.localPosition = new Vector3(0, y, 0);
        }

        // ---------------------------------------------------------------- sky planet

        static void BuildPlanet(Transform root)
        {
            var prefab = Prefab("sky_planet"); if (prefab == null) return;
            // the planet turns as a whole: a holder carries the motion, the prefab keeps its own root rotation
            var holder = new GameObject("SkyPlanet");
            holder.transform.SetParent(root, false);
            holder.AddComponent<SkyPlanet>();
            holder.layer = 4;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, holder.transform);
            go.layer = 4;
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.gameObject.layer = 4;
                r.sharedMaterials = r.sharedMaterials.Select(src =>
                {
                    string n = src ? Regex.Replace(src.name, @"\.\d+$", "") : "";
                    var prm = Params("sky_planet", n);
                    string tex = prm != null && prm.TryGetValue("baseTex", out var t) ? t as string : null;
                    var map = tex != null ? AssetDatabase.LoadAssetAtPath<Texture2D>($"{CyberiaData.ModelTextures}/sky_planet__{tex}.png") : null;
                    if (n == "planet_surface") return Mat("Planet_surface", "Cyberia/Planet", m => { m.SetTexture("_MainTex", map); m.SetFloat("_Mode", 0); });
                    if (n == "planet_atmo") return Mat("Planet_atmo", "Cyberia/Planet", m => m.SetFloat("_Mode", 1));
                    if (n == "planet_rings") return Mat("Planet_rings", "Cyberia/Planet", m => { m.SetTexture("_MainTex", map); m.SetFloat("_Mode", 2); });
                    return FromGltf("sky_planet", n, 0);
                }).ToArray();
            }
        }
    }

    /// <summary>Material assignment for hierarchy models placed as GameObjects (the train).</summary>
    public static class CyberiaVehicleMaterials
    {
        public static void Apply(GameObject model, int noseHex)
        {
            foreach (var r in model.GetComponentsInChildren<MeshRenderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.sharedMaterials = r.sharedMaterials.Select(src =>
                {
                    string n = src ? Regex.Replace(src.name, @"\.\d+$", "") : "";
                    if (n == "light_tail")
                    {
                        string key = $"Train_nose_{noseHex:x6}";
                        string path = $"{CyberiaData.MatDir}/Life/{key}.mat";
                        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                        if (m == null) { Directory.CreateDirectory(CyberiaData.MatDir + "/Life"); m = new Material(Shader.Find("Cyberia/Glow")); AssetDatabase.CreateAsset(m, path); }
                        m.SetColor("_Color", ThreeSpace.Hex(noseHex, 1.2f));
                        return m;
                    }
                    return CyberiaLifeBuilder.FromGltf("train_head", n);
                }).ToArray();
            }
        }
    }
}
