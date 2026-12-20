using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Cyberia.EditorTools
{
    /// <summary>
    /// Builds Neo-Eden in Unity: the block-by-block building layout of world.ts (same seed, same rnd() sequence),
    /// wet streets with planar reflections, the deep-field sky, bloom and the final grade.
    /// three.js -> Unity: (x, y, z) -> (x, y, -z); a rotation of r quarter turns becomes -r * 90 degrees.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class CyberiaCityBuilder
    {
        public const int Seed = 1337;

        // ------------------------------------------------------------------ coordinates

        public static Vector3 U(float x, float y, float z) => new Vector3(x, y, -z);
        public static Vector3 U(Vector3 three) => new Vector3(three.x, three.y, -three.z);

        // ------------------------------------------------------------------ layout (world.ts "Buildings")

        public class Placement
        {
            public string id; public float x, z; public int rot; public float sy; public int acc, sid;
            public float w, d, h;
        }

        static bool Near(float x, float z) =>
            CyberiaData.LOCS.Any(l => Mathf.Sqrt((x - l.obj.x) * (x - l.obj.x) + (z - l.obj.z) * (z - l.obj.z)) < (l.key == "hub" ? 26 : 22));

        static bool Blocked(float x, float z)
        {
            foreach (var l in CyberiaData.LOCS)
            {
                float bx = l.obj.x, bz = l.obj.z;
                float dx = l.cam.x - bx, dz = l.cam.z - bz;
                float len = Mathf.Sqrt(dx * dx + dz * dz); dx /= len; dz /= len;
                float ax = l.cam.x + dx * 25, az = l.cam.z + dz * 25, vx = ax - bx, vz = az - bz;
                float t = Mathf.Max(0, Mathf.Min(1, ((x - bx) * vx + (z - bz) * vz) / (vx * vx + vz * vz)));
                float ex = x - (bx + vx * t), ez = z - (bz + vz * t);
                if (Mathf.Sqrt(ex * ex + ez * ez) < 11 + 12 * t) return true;
                float cx = x - l.cam.x, cz = z - l.cam.z;
                if (Mathf.Sqrt(cx * cx + cz * cz) < 24) return true;
            }
            return false;
        }

        static bool MonoHit(float x, float z, float hw, float hd)
        {
            int[,] q = { { 1, 1 }, { -1, 1 }, { -1, -1 }, { 1, -1 } };
            for (int k = 0; k < 4; k++)
            {
                float sx = q[k, 0], sz = q[k, 1];
                float cx = sx * (CyberiaData.MonoX0 - CyberiaData.MonoR), cz = sz * (CyberiaData.MonoZ0 - CyberiaData.MonoR);
                for (int i = 0; i <= 16; i++)
                {
                    float a = i / 16f * Mathf.PI / 2;
                    float px = cx + sx * Mathf.Cos(a) * CyberiaData.MonoR, pz = cz + sz * Mathf.Sin(a) * CyberiaData.MonoR;
                    if (Mathf.Abs(px - x) < hw + 3.2f && Mathf.Abs(pz - z) < hd + 3.2f) return true;
                }
            }
            return false;
        }

        static readonly float[,] Probe = { { 0, 0 }, { 1, 1 }, { 1, -1 }, { -1, 1 }, { -1, -1 }, { 1, 0 }, { -1, 0 }, { 0, 1 }, { 0, -1 }, { .5f, .5f }, { .5f, -.5f }, { -.5f, .5f }, { -.5f, -.5f } };

        static bool Free(float x, float z, float hw, float hd)
        {
            if (MonoHit(x, z, hw, hd)) return false;
            for (int i = 0; i < Probe.GetLength(0); i++)
            {
                float px = x + Probe[i, 0] * hw, pz = z + Probe[i, 1] * hd;
                if (Near(px, pz) || Blocked(px, pz)) return false;
            }
            return true;
        }

        static string ClassOf(string id) =>
            CyberiaData.ClassOrder.First(c => CyberiaData.KIT[c].Values.Any(l => l.Contains(id)));

        /// <summary>Returns the building placements in three.js coordinates, exactly as world.ts computes them.</summary>
        public static List<Placement> Layout(Mulberry32 rnd)
        {
            var place = new List<Placement>();
            int sid = 1;

            void Put(string id, float x, float z, int rot, float sy)
            {
                Vector2 c = CyberiaData.CLS[ClassOf(id)];
                var m = CyberiaData.BMETA[id];
                float w = rot % 2 == 1 ? c.y : c.x, d = rot % 2 == 1 ? c.x : c.y, h = m.h * sy;
                int acc = (int)System.Math.Floor(rnd.Next() * 4);
                place.Add(new Placement { id = id, x = x, z = z, rot = rot, sy = sy, acc = acc, sid = sid++, w = w, d = d, h = h });
            }

            string TierPick(string cls, string tier) => rnd.Pick(CyberiaData.KIT[cls][tier]);

            for (int bi = -6; bi <= 5; bi++)
            for (int bj = -6; bj <= 5; bj++)
            {
                float cx = bi * 45 + 22.5f, cz = bj * 45 + 22.5f, dist = Mathf.Sqrt(cx * cx + cz * cz);
                float f = 1 - Mathf.Min(dist / 330f, 1);
                bool edge = Mathf.Max(Mathf.Abs(bi + .5f), Mathf.Abs(bj + .5f)) > 5;
                string Tier()
                {
                    double t = rnd.Next() * (0.35 + f * 1.05);
                    return edge ? (t > .7 ? "mid" : "low") : t > .62 ? "tall" : t > .3 ? "mid" : "low";
                }
                float Sy(string t) =>
                    (float)((t == "tall" ? .85 + rnd.Next() * .3 : t == "mid" ? .8 + rnd.Next() * .4 : .8 + rnd.Next() * .35) * (0.8 + f * 0.3));
                int Rot4() => (int)System.Math.Floor(rnd.Next() * 4);

                string tb = Tier();
                if ((tb == "tall" || (tb == "mid" && rnd.Next() < .5)) && rnd.Next() < .75 && Free(cx, cz, 17, 17))
                {
                    string id = TierPick("big", tb); int r = Rot4(); float sy = Sy(tb);
                    Put(id, cx, cz, r, sy);
                    continue;
                }
                double rr = rnd.Next();
                if (rr < .3)
                {
                    bool alongX = rnd.Next() < .5;
                    foreach (int s in new[] { -1, 1 })
                    {
                        float x = alongX ? cx : cx + s * 9.5f, z = alongX ? cz + s * 9.5f : cz;
                        string t = Tier();
                        if (Free(x, z, alongX ? 16.5f : 7.5f, alongX ? 7.5f : 16.5f))
                        {
                            string id = TierPick("slab", t); float sy = Sy(t);
                            Put(id, x, z, (alongX ? 0 : 1) + (s > 0 ? 2 : 0), sy);
                        }
                        else
                        {
                            foreach (int k in new[] { -1, 1 })
                            {
                                float x2 = alongX ? cx + k * 9.5f : x, z2 = alongX ? z : cz + k * 9.5f;
                                string t2 = Tier();
                                if (Free(x2, z2, 7.5f, 7.5f)) { string id = TierPick("small", t2); int r = Rot4(); float sy = Sy(t2); Put(id, x2, z2, r, sy); }
                            }
                        }
                    }
                }
                else if (rr < .55)
                {
                    bool alongX = rnd.Next() < .5; int s = rnd.Next() < .5 ? -1 : 1;
                    float x = alongX ? cx : cx + s * 9.5f, z = alongX ? cz + s * 9.5f : cz;
                    string t = Tier();
                    if (Free(x, z, alongX ? 16.5f : 7.5f, alongX ? 7.5f : 16.5f))
                    {
                        string id = TierPick("slab", t); float sy = Sy(t);
                        Put(id, x, z, (alongX ? 0 : 1) + (s > 0 ? 2 : 0), sy);
                    }
                    foreach (int k in new[] { -1, 1 })
                    {
                        float x2 = alongX ? cx + k * 9.5f : cx - s * 9.5f, z2 = alongX ? cz - s * 9.5f : cz + k * 9.5f;
                        string t2 = Tier();
                        if (Free(x2, z2, 7.5f, 7.5f)) { string id = TierPick("small", t2); int r = Rot4(); float sy = Sy(t2); Put(id, x2, z2, r, sy); }
                    }
                }
                else
                {
                    foreach (int a in new[] { -1, 1 })
                    foreach (int b in new[] { -1, 1 })
                    {
                        float x = cx + a * 9.5f, z = cz + b * 9.5f;
                        string t = Tier();
                        if (Free(x, z, 7.5f, 7.5f)) { string id = TierPick("small", t); int r = Rot4(); float sy = Sy(t); Put(id, x, z, r, sy); }
                    }
                }
            }
            return place;
        }

        // ------------------------------------------------------------------ build

        [MenuItem("Cyberia/3. Build City Scene")]
        public static void Build()
        {
            Directory.CreateDirectory(CyberiaData.GenDir);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var root = new GameObject("NeoEden").transform;
            var bld = new GameObject("Buildings").transform; bld.SetParent(root, false);

            var rnd = new Mulberry32(Seed);
            var place = Layout(rnd);
            var prefabs = new Dictionary<string, GameObject>();
            int missing = 0;
            foreach (var p in place)
            {
                if (!prefabs.TryGetValue(p.id, out var prefab))
                    prefabs[p.id] = prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{CyberiaData.ModelsCity}/{p.id}.fbx");
                if (prefab == null) { missing++; continue; }
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, bld);
                go.name = $"{p.id}_{p.sid}";
                go.transform.localPosition = U(p.x, 0, p.z);
                go.transform.localRotation = Quaternion.Euler(0, -p.rot * 90f + ModelYawFix, 0);
                go.transform.localScale = new Vector3(1, p.sy, 1);
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            }

            BuildBeacons(root, place);
            BuildGround(root);
            var sky = BakeSky(rnd);
            var atm = new GameObject("Atmosphere").AddComponent<CyberiaAtmosphere>();
            atm.transform.SetParent(root, false);
            atm.sky = sky;
            atm.Apply();
            var skyMat = SaveMaterial("Sky", Shader.Find("Cyberia/Sky"));
            skyMat.SetTexture("_Tex", sky);
            RenderSettings.skybox = skyMat;
            RenderSettings.fog = false;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = Color.black;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = sky;

            CyberiaExtrasBuilder.Build(root, place, rnd);
            CyberiaLifeBuilder.Build(root);
            BuildWeather(root);

            BuildVolume(root);
            CyberiaGradeInstaller.Install();
            BuildCamera();

            Directory.CreateDirectory(Path.GetDirectoryName(CyberiaData.ScenePath));
            EditorSceneManager.SaveScene(scene, CyberiaData.ScenePath);
            Debug.Log($"[Cyberia] {place.Count} buildings placed ({missing} missing models). Scene saved to {CyberiaData.ScenePath}");
        }

        /// <summary>Extra yaw so imported models face the same way as in three.js (set after checking the import).</summary>
        public static float ModelYawFix = 180f; // FBX import mirrors X, the layout mirrors Z: they differ by a half turn

        static Material SaveMaterial(string name, Shader shader)
        {
            string dir = CyberiaData.MatDir + "/Scene";
            Directory.CreateDirectory(dir);
            string path = $"{dir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            else m.shader = shader;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Mesh primitiveSphere, primitiveCube;
        static Mesh Primitive(PrimitiveType t)
        {
            var go = GameObject.CreatePrimitive(t);
            var m = go.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(go);
            return m;
        }

        /// <summary>Red aircraft-warning lights on the corners of non-kit buildings (world.ts, end of buildGLBCity).</summary>
        static void BuildBeacons(Transform root, List<Placement> place)
        {
            primitiveSphere = primitiveSphere ? primitiveSphere : Primitive(PrimitiveType.Sphere);
            var mat = SaveMaterial("Beacon", Shader.Find("Cyberia/Glow"));
            mat.SetColor("_Color", new Color32(0xff, 0x2a, 0x34, 0xff));
            mat.enableInstancing = true;
            var parent = new GameObject("Beacons").transform; parent.SetParent(root, false);
            foreach (var p in place)
            {
                if (p.id.StartsWith("k_")) continue;
                float top = CyberiaData.BMETA[p.id].h * p.sy;
                float ex = p.w / 2 + .15f, ez = p.d / 2 + .15f;
                int[,] c = { { 1, 1 }, { -1, 1 }, { 1, -1 }, { -1, -1 } };
                for (int k = 0; k < 4; k++)
                {
                    Beacon(parent, mat, U(p.x + c[k, 0] * ex, top + .4f, p.z + c[k, 1] * ez));
                    if (top > 60 && k < 2)
                        for (float y = 40; y < top - 10; y += 38 + (p.sid % 3) * 6)
                            Beacon(parent, mat, U(p.x + c[k, 0] * ex, y, p.z + c[k, 1] * ez));
                }
            }
        }

        static void Beacon(Transform parent, Material mat, Vector3 pos)
        {
            var go = new GameObject("Beacon");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = Vector3.one * 0.6f;
            go.AddComponent<MeshFilter>().sharedMesh = primitiveSphere;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        static void BuildGround(Transform root)
        {
            var mat = SaveMaterial("Ground", Shader.Find("Cyberia/Ground"));
            var go = new GameObject("Ground") { layer = 4 }; // Water: hidden from the reflection camera
            go.transform.SetParent(root, false);
            var mesh = new Mesh { name = "GroundQuad" };
            const float S = 1200f;
            mesh.vertices = new[] { new Vector3(-S, 0, -S), new Vector3(-S, 0, S), new Vector3(S, 0, S), new Vector3(S, 0, -S) };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.normals = Enumerable.Repeat(Vector3.up, 4).ToArray();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, CyberiaData.GenDir + "/GroundQuad.asset");
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0, -.5f, 0);
            col.size = new Vector3(2 * S, 1, 2 * S);
        }

        /// <summary>Renders the deep-field sky into an equirectangular EXR and imports it as a cubemap.</summary>
        public static Cubemap BakeSky(Mulberry32 rnd)
        {
            string path = CyberiaData.GenDir + "/SkyDeepField.exr";
            const int W = 4096, H = 2048;
            var mat = new Material(Shader.Find("Hidden/Cyberia/SkyBake"));
            var stars = new Vector4[18];
            for (int i = 0; i < 18; i++)
            {
                float az = (float)(rnd.Next() * Mathf.PI * 2), el = (float)(.08 + rnd.Next() * .85);
                stars[i] = new Vector4(Mathf.Cos(el) * Mathf.Sin(az), Mathf.Sin(el), Mathf.Cos(el) * Mathf.Cos(az), 0);
            }
            mat.SetVectorArray("_Stars", stars);
            Color fog = new Color32(0x10, 0x1a, 0x2a, 0xff);
            mat.SetVector("_CyFogBake", new Vector4(fog.r, fog.g, fog.b, 1));
            var prev = RenderTexture.active;
            var rt = new RenderTexture(W, H, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
            Graphics.Blit(null, rt, mat);
            RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGBAHalf, false, true);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(path, tex.EncodeToEXR(Texture2D.EXRFlags.CompressZIP));
            Object.DestroyImmediate(tex); rt.Release(); Object.DestroyImmediate(rt); Object.DestroyImmediate(mat);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.textureShape = TextureImporterShape.TextureCube;
            ti.generateCubemap = TextureImporterGenerateCubemap.Cylindrical;
            ti.sRGBTexture = false;
            ti.mipmapEnabled = true;
            ti.filterMode = FilterMode.Trilinear;
            ti.maxTextureSize = 4096;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            var ps = ti.GetDefaultPlatformTextureSettings();
            ps.format = TextureImporterFormat.RGBAHalf;
            ti.SetPlatformTextureSettings(ps);
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Cubemap>(path);
        }

        static void BuildVolume(Transform root)
        {
            string path = CyberiaData.GenDir + "/CyberiaVolume.asset";
            AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
            // UnrealBloomPass(strength .8, radius .42, threshold .74)
            var bloom = profile.Add<Bloom>(true);
            bloom.intensity.Override(0.8f);
            // 0.74 in the display values the scene is rendered in; URP compares in gamma: 0.74^(1/2.2)
            bloom.threshold.Override(0.87f);
            bloom.scatter.Override(0.62f);
            bloom.highQualityFiltering.Override(true);
            var tm = profile.Add<Tonemapping>(true);
            tm.mode.Override(TonemappingMode.None);
            var vig = profile.Add<Vignette>(true);
            vig.intensity.Override(0f);
            var ca = profile.Add<ChromaticAberration>(true);
            ca.intensity.Override(0f);
            foreach (var c in profile.components) AssetDatabase.AddObjectToAsset(c, profile);
            EditorUtility.SetDirty(profile);
            var go = new GameObject("PostProcess");
            go.transform.SetParent(root, false);
            var vol = go.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 100;
            vol.sharedProfile = profile;
        }

        static void BuildWeather(Transform root)
        {
            var go = new GameObject("Weather");
            go.transform.SetParent(root, false);
            var w = go.AddComponent<CyberiaWeather>();
            w.rainMat = SaveMaterial("FX_Rain", Shader.Find("Cyberia/FX/Rain"));
            w.sheetMat = SaveMaterial("FX_RainSheet", Shader.Find("Cyberia/FX/RainSheet"));
            w.splashMat = SaveMaterial("FX_Splash", Shader.Find("Cyberia/FX/Splash"));
            w.coneMat = SaveMaterial("FX_LampCone", Shader.Find("Cyberia/FX/LampCone"));
            w.hazeMat = SaveMaterial("FX_Haze", Shader.Find("Cyberia/FX/Haze"));
            w.steamMat = SaveMaterial("FX_Steam", Shader.Find("Cyberia/FX/Steam"));
        }

        static void BuildCamera()
        {
            var go = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = go.AddComponent<Camera>();
            go.AddComponent<AudioListener>();
            cam.fieldOfView = 58;
            cam.nearClipPlane = 1.5f;
            cam.farClipPlane = 3300;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.allowHDR = true;
            cam.allowMSAA = true;
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            // world.ts camPos (0, 200, 380) looking at (0, 10, 0)
            go.transform.position = U(0, 200, 380);
            go.transform.LookAt(U(0, 10, 0));
            go.AddComponent<PlanarReflection>();
            go.AddComponent<Cyberius.FlyCamera>();
        }
    }
}
