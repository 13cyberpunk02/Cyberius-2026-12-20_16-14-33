using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Cyberius.EditorTools
{
    /// <summary>
    /// Procedurally builds a neon cyberpunk city in the active scene.
    /// Menu: Cyberius/Generate Neon City. Re-running replaces the previous "NeonCity" root.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class NeonCityGenerator
    {
        const string RootDir = "Assets/NeonCity";
        const string MatDir = RootDir + "/Materials";
        const string TexDir = RootDir + "/Textures";
        const string GenDir = RootDir + "/Generated";
        const string ScenePath = "Assets/Scenes/NeonCity.unity";

        public static int Seed = 1337;

        const int BlocksX = 10, BlocksZ = 10;
        const float BlockSize = 44f, RoadWidth = 14f, SidewalkH = 0.3f;
        const float WinW = 3f, WinH = 3.6f;
        const int TexCells = 16, CellPx = 32;

        static readonly Color[] Neon =
        {
            new Color(0.00f, 0.90f, 1.00f), // cyan
            new Color(1.00f, 0.10f, 0.75f), // magenta
            new Color(0.60f, 0.20f, 1.00f), // purple
            new Color(1.00f, 0.70f, 0.10f), // amber
            new Color(0.20f, 1.00f, 0.55f), // green
            new Color(1.00f, 0.20f, 0.25f), // red
        };

        static System.Random rng;
        static Mesh cubeMesh, cylMesh, sphereMesh;
        static Material[] facadeMats, adH, adV;
        static Material roofMat, concreteMat, asphaltMat, darkMetalMat, carBodyMat;
        static Material headlightMat, taillightMat, beaconMat, laneMat;
        static readonly Dictionary<string, Material> neonCache = new Dictionary<string, Material>();

        [MenuItem("Cyberius/Generate Neon City")]
        public static void Generate()
        {
            rng = new System.Random(Seed);
            neonCache.Clear();
            Directory.CreateDirectory(MatDir);
            Directory.CreateDirectory(TexDir);
            Directory.CreateDirectory(GenDir);
            Directory.CreateDirectory("Assets/Scenes");

            GrabPrimitiveMeshes();
            CreateMaterials();

            var old = GameObject.Find("NeonCity");
            if (old != null) Object.DestroyImmediate(old);

            var root = new GameObject("NeonCity").transform;
            var ground = Child("Ground", root);
            var blocks = Child("Blocks", root);
            var streets = Child("StreetLights", root);
            var traffic = Child("Traffic", root);

            float pitch = BlockSize + RoadWidth;
            float totalX = BlocksX * pitch, totalZ = BlocksZ * pitch;

            // Ground (wet asphalt)
            var g = Cube("Asphalt", ground, new Vector3(0, -0.5f, 0), new Vector3(totalX + 800, 1, totalZ + 800), asphaltMat, false);
            g.AddComponent<BoxCollider>();

            // Lane markings along every road
            for (int k = 0; k <= BlocksX; k++)
            {
                float x = -totalX / 2 + k * pitch;
                Cube("LaneZ", ground, new Vector3(x - 0.25f, 0.01f, 0), new Vector3(0.15f, 0.02f, totalZ + RoadWidth), laneMat, false);
                Cube("LaneZ", ground, new Vector3(x + 0.25f, 0.01f, 0), new Vector3(0.15f, 0.02f, totalZ + RoadWidth), laneMat, false);
            }
            for (int k = 0; k <= BlocksZ; k++)
            {
                float z = -totalZ / 2 + k * pitch;
                Cube("LaneX", ground, new Vector3(0, 0.01f, z - 0.25f), new Vector3(totalX + RoadWidth, 0.02f, 0.15f), laneMat, false);
                Cube("LaneX", ground, new Vector3(0, 0.01f, z + 0.25f), new Vector3(totalX + RoadWidth, 0.02f, 0.15f), laneMat, false);
            }

            // City blocks
            float maxDist = new Vector2(totalX, totalZ).magnitude * 0.5f;
            for (int bx = 0; bx < BlocksX; bx++)
            for (int bz = 0; bz < BlocksZ; bz++)
            {
                float x0 = -totalX / 2 + bx * pitch + RoadWidth / 2;
                float z0 = -totalZ / 2 + bz * pitch + RoadWidth / 2;
                var center = new Vector3(x0 + BlockSize / 2, 0, z0 + BlockSize / 2);
                float dist = Mathf.Clamp01(new Vector2(center.x, center.z).magnitude / maxDist);
                BuildBlock(blocks, center, dist);
            }

            // Street lamps at intersections
            for (int ix = 0; ix <= BlocksX; ix++)
            for (int iz = 0; iz <= BlocksZ; iz++)
            {
                if (rng.NextDouble() > 0.5) continue;
                float x = -totalX / 2 + ix * pitch + RoadWidth / 2 + 0.8f;
                float z = -totalZ / 2 + iz * pitch + RoadWidth / 2 + 0.8f;
                StreetLamp(streets, new Vector3(x, SidewalkH, z));
            }

            // Flying traffic
            float half = Mathf.Max(totalX, totalZ) / 2 + 60;
            for (int k = 0; k <= BlocksX; k++)
            {
                float x = -totalX / 2 + k * pitch;
                SpawnLane(traffic, new Vector3(x + 3, 0, 0), Vector3.forward, half);
                SpawnLane(traffic, new Vector3(x - 3, 0, 0), Vector3.back, half);
            }
            for (int k = 0; k <= BlocksZ; k++)
            {
                float z = -totalZ / 2 + k * pitch;
                SpawnLane(traffic, new Vector3(0, 0, z - 3), Vector3.right, half);
                SpawnLane(traffic, new Vector3(0, 0, z + 3), Vector3.left, half);
            }

            SetupAtmosphere(root, totalX, totalZ);
            SetupCamera();

            AssetDatabase.SaveAssets();
            var scene = EditorSceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, string.IsNullOrEmpty(scene.path) ? ScenePath : scene.path);

            var sv = SceneView.lastActiveSceneView;
            if (sv != null)
            {
                sv.LookAt(new Vector3(0, 40, 0), Quaternion.Euler(22, 35, 0), 330f);
                sv.Repaint();
            }
            Debug.Log($"[NeonCity] Generated with seed {Seed}: {root.GetComponentsInChildren<Transform>().Length} objects.");
        }

        // ---------------------------------------------------------------- blocks & buildings

        static void BuildBlock(Transform parent, Vector3 center, float dist)
        {
            var block = Child("Block", parent);
            block.position = center;

            Cube("Sidewalk", block, new Vector3(0, SidewalkH / 2, 0), new Vector3(BlockSize, SidewalkH, BlockSize), concreteMat, true);

            // Glowing curb outline
            var curb = NeonMat(Pick(new[] { 0, 1, 2 }), 2.0f);
            float h = BlockSize / 2, t = 0.15f, y = SidewalkH + 0.02f;
            Cube("Curb", block, new Vector3(0, y, -h), new Vector3(BlockSize, 0.06f, t), curb, false);
            Cube("Curb", block, new Vector3(0, y, h), new Vector3(BlockSize, 0.06f, t), curb, false);
            Cube("Curb", block, new Vector3(-h, y, 0), new Vector3(t, 0.06f, BlockSize), curb, false);
            Cube("Curb", block, new Vector3(h, y, 0), new Vector3(t, 0.06f, BlockSize), curb, false);

            // Split block into lots
            const float margin = 2.5f, gap = 1.5f;
            float inner = BlockSize - margin * 2;
            var lots = new List<Rect>();
            double s = rng.NextDouble();
            if (s < 0.25) lots.Add(new Rect(-inner / 2, -inner / 2, inner, inner));
            else if (s < 0.6)
            {
                float a = inner * R(0.4f, 0.6f);
                bool alongX = rng.NextDouble() < 0.5;
                if (alongX)
                {
                    lots.Add(new Rect(-inner / 2, -inner / 2, a - gap / 2, inner));
                    lots.Add(new Rect(-inner / 2 + a + gap / 2, -inner / 2, inner - a - gap / 2, inner));
                }
                else
                {
                    lots.Add(new Rect(-inner / 2, -inner / 2, inner, a - gap / 2));
                    lots.Add(new Rect(-inner / 2, -inner / 2 + a + gap / 2, inner, inner - a - gap / 2));
                }
            }
            else
            {
                float a = inner * R(0.4f, 0.6f), b = inner * R(0.4f, 0.6f);
                lots.Add(new Rect(-inner / 2, -inner / 2, a - gap / 2, b - gap / 2));
                lots.Add(new Rect(-inner / 2 + a + gap / 2, -inner / 2, inner - a - gap / 2, b - gap / 2));
                lots.Add(new Rect(-inner / 2, -inner / 2 + b + gap / 2, a - gap / 2, inner - b - gap / 2));
                lots.Add(new Rect(-inner / 2 + a + gap / 2, -inner / 2 + b + gap / 2, inner - a - gap / 2, inner - b - gap / 2));
            }

            foreach (var lot in lots)
            {
                float w = lot.width - R(0, 2.5f), d = lot.height - R(0, 2.5f);
                if (w < 6 || d < 6) continue;
                float height = Mathf.Lerp(150f, 16f, Mathf.Pow(dist, 0.75f)) * R(0.45f, 1.25f);
                if (rng.NextDouble() < 0.06) height *= 1.8f;
                height = Mathf.Max(10f, height);
                var pos = new Vector3(lot.center.x, SidewalkH, lot.center.y);
                BuildBuilding(block, pos, w, d, height);
            }
        }

        static void BuildBuilding(Transform parent, Vector3 localPos, float w, float d, float h)
        {
            var b = Child("Building", parent);
            b.localPosition = localPos;

            var facade = facadeMats[rng.Next(facadeMats.Length)];
            int neonA = rng.Next(Neon.Length), neonB = rng.Next(Neon.Length);
            bool corners = rng.NextDouble() < 0.35;
            bool bands = rng.NextDouble() < 0.25;
            bool outline = rng.NextDouble() < 0.75;

            int tiers = h > 100 ? (rng.NextDouble() < 0.7 ? 3 : 2) : h > 45 ? (rng.NextDouble() < 0.6 ? 2 : 1) : 1;
            float y = 0, remaining = h, cw = w, cd = d;

            for (int i = 0; i < tiers; i++)
            {
                bool last = i == tiers - 1;
                float th = last ? remaining : remaining * R(0.5f, 0.7f);

                var tier = new GameObject("Tier" + i);
                tier.transform.SetParent(b, false);
                tier.transform.localPosition = new Vector3(0, y, 0);
                var uvOff = new Vector2(rng.Next(TexCells) / (float)TexCells, rng.Next(TexCells) / (float)TexCells);
                tier.AddComponent<MeshFilter>().sharedMesh = BoxMesh(cw, th, cd, uvOff);
                tier.AddComponent<MeshRenderer>().sharedMaterials = new[] { facade, roofMat };
                var col = tier.AddComponent<BoxCollider>();
                col.center = new Vector3(0, th / 2, 0);
                col.size = new Vector3(cw, th, cd);
                GameObjectUtility.SetStaticEditorFlags(tier, StaticEditorFlags.BatchingStatic);

                var na = NeonMat(i % 2 == 0 ? neonA : neonB, 6f);
                const float t = 0.35f;
                if (outline) Ring(b, y + th, cw, cd, t, na);
                if (bands)
                {
                    float step = R(10f, 22f);
                    for (float by = y + step; by < y + th - 3; by += step) Ring(b, by, cw, cd, 0.2f, NeonMat(neonB, 4f));
                }
                if (corners)
                {
                    foreach (var sx in new[] { -1, 1 })
                    foreach (var sz in new[] { -1, 1 })
                        Cube("NeonCorner", b, new Vector3(sx * cw / 2, y + th / 2, sz * cd / 2), new Vector3(t, th, t), na, false);
                }

                if (i == 0 && rng.NextDouble() < 0.6) BladeSign(b, cw, cd, th);
                if (rng.NextDouble() < 0.35) Billboard(b, cw, cd, y, th);
                if (last)
                {
                    if (rng.NextDouble() < 0.15 && h > 30) RoofBillboard(b, cw, cd, y + th);
                    if (h > 70) Antenna(b, y + th);
                    int clutter = rng.Next(4);
                    for (int c = 0; c < clutter; c++)
                    {
                        float sx = R(1.5f, 4.5f), sz = R(1.5f, 4.5f), sy = R(0.8f, 3f);
                        if (sx > cw - 2 || sz > cd - 2) continue;
                        Cube("RoofUnit", b, new Vector3(R(-(cw - sx) / 2 + 1, (cw - sx) / 2 - 1), y + th + sy / 2, R(-(cd - sz) / 2 + 1, (cd - sz) / 2 - 1)),
                            new Vector3(sx, sy, sz), darkMetalMat, true);
                    }
                }

                y += th;
                remaining -= th;
                cw *= R(0.6f, 0.85f);
                cd *= R(0.6f, 0.85f);
            }
        }

        static void Ring(Transform p, float y, float w, float d, float t, Material m)
        {
            Cube("NeonEdge", p, new Vector3(0, y, -d / 2), new Vector3(w + t, t, t), m, false);
            Cube("NeonEdge", p, new Vector3(0, y, d / 2), new Vector3(w + t, t, t), m, false);
            Cube("NeonEdge", p, new Vector3(-w / 2, y, 0), new Vector3(t, t, d + t), m, false);
            Cube("NeonEdge", p, new Vector3(w / 2, y, 0), new Vector3(t, t, d + t), m, false);
        }

        // Picks a random facade: returns (center on face, outward normal, face width).
        static void RandomFace(float w, float d, out Vector3 normal, out Vector3 tangent, out float faceW, out float halfDepth)
        {
            int f = rng.Next(4);
            normal = f == 0 ? Vector3.back : f == 1 ? Vector3.forward : f == 2 ? Vector3.left : Vector3.right;
            tangent = f < 2 ? Vector3.right : Vector3.forward;
            faceW = f < 2 ? w : d;
            halfDepth = f < 2 ? d / 2 : w / 2;
        }

        static void BladeSign(Transform b, float w, float d, float th)
        {
            float hs = Mathf.Min(R(8f, 18f), th - 5f);
            if (hs < 4) return;
            RandomFace(w, d, out var n, out var tan, out var fw, out var hd);
            float along = R(-fw / 2 + 2, fw / 2 - 2);
            float y0 = R(4f, Mathf.Max(4.5f, Mathf.Min(20f, th - hs - 1)));
            var pos = n * (hd + 1.3f) + tan * along + Vector3.up * (y0 + hs / 2);
            var go = Cube("BladeSign", b, pos, new Vector3(0.5f, hs, 2.6f), adV[rng.Next(adV.Length)], false);
            go.transform.localRotation = Quaternion.LookRotation(tan, Vector3.up);
        }

        static void Billboard(Transform b, float w, float d, float y, float th)
        {
            RandomFace(w, d, out var n, out var tan, out var fw, out var hd);
            float bw = Mathf.Min(fw * 0.8f, R(8f, 20f));
            float bh = bw * 0.5f;
            if (bw < 5 || bh > th - 6) return;
            float yb = y + R(6f, th - bh - 2f) + bh / 2;
            var go = Cube("Billboard", b, n * (hd + 0.2f) + Vector3.up * yb, new Vector3(bw, bh, 0.3f), adH[rng.Next(adH.Length)], false);
            go.transform.localRotation = Quaternion.LookRotation(-n, Vector3.up);
        }

        static void RoofBillboard(Transform b, float w, float d, float roofY)
        {
            float bw = Mathf.Min(w * 0.9f, R(12f, 22f)), bh = bw * 0.45f;
            var rot = Quaternion.Euler(0, rng.Next(4) * 90, 0);
            var go = Cube("RoofBillboard", b, new Vector3(0, roofY + 3 + bh / 2, 0), new Vector3(bw, bh, 0.5f), adH[rng.Next(adH.Length)], false);
            go.transform.localRotation = rot;
            Cube("Support", b, new Vector3(0, roofY + 1.5f, 0), new Vector3(0.6f, 3f, 0.6f), darkMetalMat, true);
        }

        static void Antenna(Transform b, float roofY)
        {
            float ah = R(8f, 28f);
            var pole = Prim("Antenna", b, cylMesh, new Vector3(0, roofY + ah / 2, 0), new Vector3(0.4f, ah / 2, 0.4f), darkMetalMat, true);
            Prim("Beacon", b, sphereMesh, new Vector3(0, roofY + ah + 0.4f, 0), Vector3.one * 1.0f, beaconMat, false);
        }

        static void StreetLamp(Transform parent, Vector3 pos)
        {
            var lamp = Child("Lamp", parent);
            lamp.position = pos;
            int c = rng.Next(Neon.Length);
            Prim("Pole", lamp, cylMesh, new Vector3(0, 3.5f, 0), new Vector3(0.18f, 3.5f, 0.18f), darkMetalMat, true);
            Cube("Head", lamp, new Vector3(0, 7.05f, 0), new Vector3(0.9f, 0.15f, 0.9f), NeonMat(c, 8f), false);
            var lgo = new GameObject("Light");
            lgo.transform.SetParent(lamp, false);
            lgo.transform.localPosition = new Vector3(0, 6.5f, 0);
            var l = lgo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = Neon[c];
            l.range = 24f;
            l.intensity = 4f;
            l.shadows = LightShadows.None;
        }

        static void SpawnLane(Transform parent, Vector3 laneOffset, Vector3 dir, float half)
        {
            float alt = R(28f, 90f);
            int count = rng.Next(2, 6);
            for (int i = 0; i < count; i++)
            {
                float along = R(-half, half);
                var car = Child("FlyingCar", parent);
                car.position = laneOffset + dir * along + Vector3.up * (alt + R(-2f, 2f));
                car.rotation = Quaternion.LookRotation(dir);
                Cube("Body", car, Vector3.zero, new Vector3(1.9f, 0.7f, 4.4f), carBodyMat, false);
                Cube("Head", car, new Vector3(0, 0, 2.21f), new Vector3(1.6f, 0.15f, 0.05f), headlightMat, false);
                Cube("Tail", car, new Vector3(0, 0.05f, -2.21f), new Vector3(1.7f, 0.12f, 0.05f), taillightMat, false);
                Cube("Underglow", car, new Vector3(0, -0.37f, 0), new Vector3(1.5f, 0.04f, 3.8f), NeonMat(rng.Next(3), 5f), false);
                var fc = car.gameObject.AddComponent<FlyingCar>();
                fc.direction = dir;
                fc.speed = R(22f, 48f);
                fc.halfExtent = half;
            }
        }

        // ---------------------------------------------------------------- atmosphere / camera

        static void SetupAtmosphere(Transform root, float totalX, float totalZ)
        {
            var fogColor = new Color(0.075f, 0.035f, 0.13f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = 0.0042f;
            RenderSettings.fogColor = fogColor;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.10f, 0.06f, 0.20f);
            RenderSettings.ambientEquatorColor = new Color(0.08f, 0.04f, 0.12f);
            RenderSettings.ambientGroundColor = new Color(0.02f, 0.02f, 0.04f);

            var sky = SaveMat("NightSky", Shader.Find("Skybox/Procedural"), m =>
            {
                m.SetFloat("_SunDisk", 0f);
                m.EnableKeyword("_SUNDISK_NONE");
                m.DisableKeyword("_SUNDISK_SIMPLE");
                m.DisableKeyword("_SUNDISK_HIGH_QUALITY");
                m.SetFloat("_AtmosphereThickness", 0.55f);
                m.SetColor("_SkyTint", new Color(0.45f, 0.2f, 0.65f));
                m.SetColor("_GroundColor", new Color(0.05f, 0.03f, 0.08f));
                m.SetFloat("_Exposure", 0.22f);
            });
            RenderSettings.skybox = sky;

            // Moonlight
            Light sun = null;
            foreach (var l in Object.FindObjectsByType<Light>())
                if (l.type == LightType.Directional) { sun = l; break; }
            if (sun == null) sun = new GameObject("Directional Light").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(0.45f, 0.5f, 0.95f);
            sun.intensity = 0.25f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(40f, -35f, 0f);
            RenderSettings.sun = sun;

            // Post-processing
            string volPath = GenDir + "/NeonCityVolume.asset";
            AssetDatabase.DeleteAsset(volPath);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, volPath);
            var bloom = profile.Add<Bloom>(true);
            bloom.intensity.Override(1.3f);
            bloom.threshold.Override(0.9f);
            bloom.scatter.Override(0.72f);
            var tm = profile.Add<Tonemapping>(true);
            tm.mode.Override(TonemappingMode.ACES);
            var ca = profile.Add<ColorAdjustments>(true);
            ca.postExposure.Override(0.35f);
            ca.contrast.Override(12f);
            ca.saturation.Override(18f);
            var vig = profile.Add<Vignette>(true);
            vig.intensity.Override(0.3f);
            vig.smoothness.Override(0.5f);
            var chrom = profile.Add<ChromaticAberration>(true);
            chrom.intensity.Override(0.03f);
            foreach (var c in profile.components) AssetDatabase.AddObjectToAsset(c, profile);
            EditorUtility.SetDirty(profile);

            var vgo = new GameObject("PostProcessVolume");
            vgo.transform.SetParent(root, false);
            var vol = vgo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 10;
            vol.sharedProfile = profile;

            // Reflection probe so wet asphalt picks up city glow
            var pgo = new GameObject("CityReflectionProbe");
            pgo.transform.SetParent(root, false);
            pgo.transform.position = new Vector3(0, 12, 0);
            var probe = pgo.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Baked;
            probe.size = new Vector3(totalX + 400, 400, totalZ + 400);
            probe.resolution = 256;
            probe.hdr = true;
            try { Lightmapping.BakeReflectionProbe(probe, GenDir + "/CityReflection.exr"); }
            catch (System.Exception e) { Debug.LogWarning("[NeonCity] Reflection probe bake failed: " + e.Message); }
        }

        static void SetupCamera()
        {
            var cam = Camera.main;
            if (cam == null)
            {
                var cgo = new GameObject("Main Camera") { tag = "MainCamera" };
                cam = cgo.AddComponent<Camera>();
                cgo.AddComponent<AudioListener>();
            }
            cam.transform.position = new Vector3(-170f, 95f, -330f);
            cam.transform.rotation = Quaternion.LookRotation(new Vector3(0, 35, 0) - cam.transform.position);
            cam.farClipPlane = 2500f;
            cam.nearClipPlane = 0.3f;
            cam.fieldOfView = 55f;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.allowHDR = true;
            cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            if (cam.GetComponent<FlyCamera>() == null) cam.gameObject.AddComponent<FlyCamera>();
        }

        // ---------------------------------------------------------------- meshes

        static void GrabPrimitiveMeshes()
        {
            cubeMesh = GetPrimitiveMesh(PrimitiveType.Cube);
            cylMesh = GetPrimitiveMesh(PrimitiveType.Cylinder);
            sphereMesh = GetPrimitiveMesh(PrimitiveType.Sphere);
        }

        static Mesh GetPrimitiveMesh(PrimitiveType t)
        {
            var go = GameObject.CreatePrimitive(t);
            var m = go.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(go);
            return m;
        }

        /// <summary>Box with origin at bottom center; submesh 0 = facades (UVs in window units), 1 = roof.</summary>
        static Mesh BoxMesh(float w, float h, float d, Vector2 uvOff)
        {
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var sides = new List<int>();
            float hw = w / 2, hd = d / 2;
            float su = 1f / (TexCells * WinW), sv = 1f / (TexCells * WinH);

            void Face(Vector3 bl, Vector3 right, float len, Vector3 normal)
            {
                int i = v.Count;
                v.Add(bl); v.Add(bl + right * len); v.Add(bl + right * len + Vector3.up * h); v.Add(bl + Vector3.up * h);
                for (int k = 0; k < 4; k++) n.Add(normal);
                float u1 = uvOff.x + len * su, v1 = uvOff.y + h * sv;
                uv.Add(new Vector2(uvOff.x, uvOff.y)); uv.Add(new Vector2(u1, uvOff.y));
                uv.Add(new Vector2(u1, v1)); uv.Add(new Vector2(uvOff.x, v1));
                sides.AddRange(new[] { i, i + 3, i + 2, i, i + 2, i + 1 });
            }

            Face(new Vector3(-hw, 0, -hd), Vector3.right, w, Vector3.back);
            Face(new Vector3(hw, 0, -hd), Vector3.forward, d, Vector3.right);
            Face(new Vector3(hw, 0, hd), Vector3.left, w, Vector3.forward);
            Face(new Vector3(-hw, 0, hd), Vector3.back, d, Vector3.left);

            int t0 = v.Count;
            v.Add(new Vector3(-hw, h, -hd)); v.Add(new Vector3(-hw, h, hd)); v.Add(new Vector3(hw, h, hd)); v.Add(new Vector3(hw, h, -hd));
            for (int k = 0; k < 4; k++) { n.Add(Vector3.up); uv.Add(Vector2.zero); }
            var top = new List<int> { t0, t0 + 1, t0 + 2, t0, t0 + 2, t0 + 3 };

            var mesh = new Mesh { name = "BuildingTier" };
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetUVs(0, uv);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(sides, 0);
            mesh.SetTriangles(top, 1);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }

        // ---------------------------------------------------------------- materials & textures

        static void CreateMaterials()
        {
            facadeMats = new Material[3];
            float[] lit = { 0.42f, 0.55f, 0.3f };
            for (int s = 0; s < 3; s++)
            {
                MakeFacadeTextures(s, lit[s], 100 + s, out var baseTex, out var emisTex);
                facadeMats[s] = Lit("Facade_" + s, Color.white, 0.75f, 0.45f, baseTex, emisTex, Color.white * 2.2f);
            }

            roofMat = Lit("Roof", new Color(0.04f, 0.04f, 0.05f), 0.3f, 0.2f);
            concreteMat = Lit("Sidewalk", new Color(0.09f, 0.09f, 0.11f), 0.55f, 0.1f);
            asphaltMat = Lit("WetAsphalt", new Color(0.025f, 0.025f, 0.035f), 0.92f, 0.35f);
            darkMetalMat = Lit("DarkMetal", new Color(0.06f, 0.06f, 0.07f), 0.6f, 0.8f);
            carBodyMat = Lit("CarBody", new Color(0.05f, 0.05f, 0.07f), 0.85f, 0.9f);
            headlightMat = Unlit("Headlight", new Color(1f, 0.95f, 0.85f) * 7f);
            taillightMat = Unlit("Taillight", new Color(1f, 0.05f, 0.08f) * 6f);
            beaconMat = Unlit("Beacon", new Color(1f, 0.05f, 0.05f) * 9f);
            laneMat = Unlit("LaneMarking", new Color(1f, 0.7f, 0.3f) * 1.2f);

            adH = new Material[6];
            adV = new Material[6];
            for (int i = 0; i < 6; i++)
            {
                adH[i] = Unlit("AdH_" + i, Color.white * 2.4f, MakeAdTexture("AdH_" + i, 512, 256, 200 + i, false));
                adV[i] = Unlit("AdV_" + i, Color.white * 2.4f, MakeAdTexture("AdV_" + i, 128, 512, 300 + i, true));
            }
        }

        static Material NeonMat(int colorIndex, float intensity)
        {
            string key = colorIndex + "_" + intensity.ToString("0.0");
            if (neonCache.TryGetValue(key, out var m)) return m;
            m = Unlit($"Neon_{colorIndex}_{intensity:0.0}", Neon[colorIndex] * intensity);
            neonCache[key] = m;
            return m;
        }

        static Material SaveMat(string name, Shader shader, System.Action<Material> setup)
        {
            string path = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            else m.shader = shader;
            setup(m);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material Lit(string name, Color c, float smooth, float metal, Texture baseMap = null, Texture emisMap = null, Color? emis = null)
        {
            return SaveMat(name, Shader.Find("Universal Render Pipeline/Lit"), m =>
            {
                m.SetColor("_BaseColor", c);
                m.SetTexture("_BaseMap", baseMap);
                m.SetFloat("_Smoothness", smooth);
                m.SetFloat("_Metallic", metal);
                if (emis.HasValue)
                {
                    m.SetKeyword(new LocalKeyword(m.shader, "_EMISSION"), true);
                    m.SetColor("_EmissionColor", emis.Value);
                    m.SetTexture("_EmissionMap", emisMap);
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeDirectEmission;
                }
                else
                {
                    m.SetKeyword(new LocalKeyword(m.shader, "_EMISSION"), false);
                    m.SetColor("_EmissionColor", Color.black);
                }
                m.enableInstancing = true;
            });
        }

        static Material Unlit(string name, Color hdr, Texture tex = null)
        {
            return SaveMat(name, Shader.Find("Universal Render Pipeline/Unlit"), m =>
            {
                m.SetColor("_BaseColor", hdr);
                m.SetTexture("_BaseMap", tex);
                m.enableInstancing = true;
            });
        }

        static void MakeFacadeTextures(int style, float litChance, int seed, out Texture2D baseTex, out Texture2D emisTex)
        {
            var r = new System.Random(seed);
            int size = CellPx * TexCells;
            var bp = new Color32[size * size];
            var ep = new Color32[size * size];
            var frame = new Color(0.07f, 0.075f, 0.09f);
            var glass = new Color(0.12f, 0.14f, 0.19f);
            Color[] warm = { new Color(1f, 0.78f, 0.5f), new Color(1f, 0.9f, 0.75f) };
            Color[] cool = { new Color(0.55f, 0.8f, 1f), new Color(0.75f, 0.9f, 1f) };

            for (int cy = 0; cy < TexCells; cy++)
            {
                bool darkFloor = r.NextDouble() < 0.12;
                for (int cx = 0; cx < TexCells; cx++)
                {
                    bool lit = !darkFloor && r.NextDouble() < litChance;
                    double pick = r.NextDouble();
                    Color lc = pick < 0.55 ? warm[r.Next(2)] : pick < 0.87 ? cool[r.Next(2)] : Neon[r.Next(3)];
                    float br = 0.35f + 0.65f * (float)r.NextDouble();
                    float blinds = r.NextDouble() < 0.3 ? 1f : 0f;

                    for (int py = 0; py < CellPx; py++)
                    for (int px = 0; px < CellPx; px++)
                    {
                        bool win;
                        switch (style)
                        {
                            case 0: win = px >= 5 && px < CellPx - 5 && py >= 6 && py < CellPx - 4; break;
                            case 1: win = py >= 7 && py < CellPx - 7 && px > 1; break;
                            default:
                                int sx = px % 16, sy = py % 16;
                                win = sx >= 3 && sx < 14 && sy >= 3 && sy < 14; break;
                        }
                        int idx = (cy * CellPx + py) * size + cx * CellPx + px;
                        float noise = (float)r.NextDouble() * 0.015f;
                        bp[idx] = (win ? glass : frame) + new Color(noise, noise, noise, 0);
                        if (win && lit)
                        {
                            float f = br * (blinds > 0 && (py % 4) < 1 ? 0.55f : 1f);
                            ep[idx] = lc * f;
                        }
                        else ep[idx] = Color.black;
                    }
                }
            }
            baseTex = SaveTex("Facade_" + style + "_Base", size, size, bp);
            emisTex = SaveTex("Facade_" + style + "_Emission", size, size, ep);
        }

        static Texture2D MakeAdTexture(string name, int w, int h, int seed, bool vertical)
        {
            var r = new System.Random(seed);
            var px = new Color32[w * h];
            Color c1 = Neon[r.Next(Neon.Length)], c2 = Neon[r.Next(Neon.Length)];
            if (c1 == c2) c2 = Color.white;
            var bg = c1 * 0.12f;
            bg.a = 1;
            var buf = new Color[w * h];
            for (int i = 0; i < buf.Length; i++)
            {
                int y = i / w;
                buf[i] = Color.Lerp(bg, c2 * 0.18f, y / (float)h);
            }

            void Rect(int x0, int y0, int rw, int rh, Color c)
            {
                for (int y = Mathf.Max(0, y0); y < Mathf.Min(h, y0 + rh); y++)
                for (int x = Mathf.Max(0, x0); x < Mathf.Min(w, x0 + rw); x++)
                    buf[y * w + x] = c;
            }

            // Border
            int bt = 4;
            Rect(0, 0, w, bt, c1); Rect(0, h - bt, w, bt, c1); Rect(0, 0, bt, h, c1); Rect(w - bt, 0, bt, h, c1);

            // Pseudo-glyphs
            int gs = vertical ? w - 32 : h / 3;
            int count = vertical ? (h - 32) / (gs + 8) : (w - 32) / (gs + 8);
            for (int gi = 0; gi < count; gi++)
            {
                int gx = vertical ? 16 : 16 + gi * (gs + 8);
                int gy = vertical ? h - 16 - (gi + 1) * (gs + 8) + 8 : (h - gs) / 2;
                Color gc = gi % 3 == 0 ? c1 : c2;
                int strokes = r.Next(3, 6);
                for (int s = 0; s < strokes; s++)
                {
                    int th = Mathf.Max(3, gs / 10);
                    if (r.NextDouble() < 0.5)
                        Rect(gx + r.Next(gs / 3), gy + r.Next(gs - th), r.Next(gs / 2, gs), th, gc);
                    else
                        Rect(gx + r.Next(gs - th), gy + r.Next(gs / 3), th, r.Next(gs / 2, gs), gc);
                }
            }

            // Scanlines
            for (int i = 0; i < buf.Length; i++)
            {
                int y = i / w;
                var c = buf[i] * ((y % 3) == 0 ? 0.7f : 1f);
                c.a = 1;
                px[i] = c;
            }
            return SaveTex(name, w, h, px);
        }

        static Texture2D SaveTex(string name, int w, int h, Color32[] px)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            t.SetPixels32(px);
            t.Apply();
            string path = $"{TexDir}/{name}.png";
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.sRGBTexture = true;
            imp.mipmapEnabled = true;
            imp.wrapMode = TextureWrapMode.Repeat;
            imp.filterMode = FilterMode.Trilinear;
            imp.anisoLevel = 8;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // ---------------------------------------------------------------- helpers

        static float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        static int Pick(int[] arr) => arr[rng.Next(arr.Length)];

        static Transform Child(string name, Transform parent)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        static GameObject Cube(string name, Transform parent, Vector3 localPos, Vector3 scale, Material m, bool shadows)
            => Prim(name, parent, cubeMesh, localPos, scale, m, shadows);

        static GameObject Prim(string name, Transform parent, Mesh mesh, Vector3 localPos, Vector3 scale, Material m, bool shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = m;
            mr.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            if (!shadows) mr.receiveShadows = false;
            return go;
        }
    }
}
