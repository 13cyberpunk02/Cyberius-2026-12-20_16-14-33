using System.Collections.Generic;
using UnityEngine;

namespace Cyberia.EditorTools
{
    /// <summary>
    /// Tables copied from the WebGL project (src/app/engine/world.ts and config.ts).
    /// Coordinates here stay in three.js space; CyberiaCityBuilder converts them (z is flipped).
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class CyberiaData
    {
        public const string Root = "Assets/Cyberia";
        public const string ModelsCity = Root + "/Models/City";
        public const string ModelsCars = Root + "/Models/Cars";
        public const string ModelTextures = Root + "/Models/Textures";
        public const string MaterialsJson = Root + "/Models/materials.json";
        public const string KitTextures = Root + "/Textures/Kit";
        public const string MatDir = Root + "/Materials";
        public const string GenDir = Root + "/Generated";
        public const string ScenePath = "Assets/Scenes/Cyberia.unity";

        /// <summary>Body height and top (with antennas) of each building model, metres.</summary>
        public static readonly Dictionary<string, (float h, float top)> BMETA = new Dictionary<string, (float, float)>
        {
            {"arcology",(110.7f,131.2f)},{"blade_a",(200f,222.1f)},{"blade_b",(150f,172.1f)},{"bunker",(46f,55.5f)},
            {"capsule",(70f,87.1f)},{"capsule_slab",(96f,113.3f)},{"exo_a",(224f,235.9f)},{"exo_b",(174f,184.9f)},
            {"industrial",(17.7f,70.6f)},{"industrial_slab",(16.5f,86.2f)},{"k_block_a",(213.3f,236f)},{"k_block_b",(243.9f,254.1f)},
            {"k_block_c",(277.9f,298.8f)},{"k_block_d",(189.4f,214.4f)},{"k_slab_a",(149.2f,167.8f)},{"k_slab_b",(184.5f,205.9f)},
            {"k_tower_a",(121.7f,126.5f)},{"k_tower_b",(106.8f,121.5f)},{"k_tower_c",(91.9f,110.2f)},{"k_tower_d",(76.7f,86.6f)},
            {"k_tower_e",(141.8f,160.7f)},{"k_tower_f",(62f,80.1f)},{"k_tower_g",(116.8f,126f)},{"k_tower_h",(96.6f,112f)},
            {"k_tower_i",(56.5f,80.2f)},{"k_tower_j",(161.9f,174.5f)},{"kowloon",(65f,65.2f)},{"mega_a",(230f,254.3f)},
            {"mega_b",(190f,205.3f)},{"mega_c",(160f,183.1f)},{"mega_d",(250f,274f)},{"needle",(95f,112.2f)},
            {"neonslim_a",(130f,135.4f)},{"neonslim_b",(95f,100.4f)},{"nexus",(180f,187.2f)},{"octo",(115f,137.1f)},
            {"pagoda",(94.6f,120f)},{"rotunda",(193.2f,232.7f)},{"slab_a",(82f,99f)},{"slab_b",(64f,78.7f)},
            {"slab_tower",(135f,163.3f)},{"spire_a",(250f,276.8f)},{"spire_b",(200f,233.4f)},{"stack",(175f,198.8f)},
            {"twins",(72f,89.6f)},{"twist",(122.4f,144.4f)},{"walkup_a",(28f,33.7f)},{"walkup_b",(38f,43.7f)},
            {"ziggurat",(120f,142.4f)},
        };

        // footprint classes: big = whole block, slab = half a block, small = a quarter
        public static readonly Dictionary<string, Vector2> CLS = new Dictionary<string, Vector2>
        {
            {"big", new Vector2(34, 34)}, {"slab", new Vector2(33, 15)}, {"small", new Vector2(15, 15)},
        };

        public static readonly string[] ClassOrder = { "big", "slab", "small" };

        public static readonly Dictionary<string, Dictionary<string, string[]>> KIT = new Dictionary<string, Dictionary<string, string[]>>
        {
            {"big", new Dictionary<string, string[]> {
                {"tall", new[]{"k_block_a","k_block_b","k_block_c","k_block_d","spire_a","k_block_b"}},
                {"mid",  new[]{"k_block_a","k_block_d","k_block_c","kowloon"}},
                {"low",  new[]{"k_block_d","kowloon","industrial"}}}},
            {"slab", new Dictionary<string, string[]> {
                {"tall", new[]{"k_slab_a","k_slab_b"}},
                {"mid",  new[]{"k_slab_a","k_slab_b","capsule_slab"}},
                {"low",  new[]{"k_slab_a","capsule_slab"}}}},
            {"small", new Dictionary<string, string[]> {
                {"tall", new[]{"k_tower_a","k_tower_e","k_tower_j","k_tower_g","k_tower_b"}},
                {"mid",  new[]{"k_tower_c","k_tower_h","k_tower_b","k_tower_g","k_tower_d","pagoda"}},
                {"low",  new[]{"k_tower_d","k_tower_f","k_tower_i","k_tower_i","walkup_b"}}}},
        };

        public struct Loc
        {
            public string key; public Vector3 obj, cam, look; public float tagY;
            public Loc(string k, Vector3 o, Vector3 c, Vector3 l, float t) { key = k; obj = o; cam = c; look = l; tagY = t; }
        }

        /// <summary>Points of interest (config.ts LOCS). The layout keeps them and their camera paths clear.</summary>
        public static readonly Loc[] LOCS =
        {
            new Loc("hub",      new Vector3(0, 0, 0),     new Vector3(58, 30, 74),   new Vector3(0, 40, 0),       94),
            new Loc("about",    new Vector3(-78, 0, -42), new Vector3(-48, 18, -8),  new Vector3(-78, 20, -42),   40),
            new Loc("projects", new Vector3(64, 0, -76),  new Vector3(62, 15, -40),  new Vector3(57, 12.5f, -76), 30),
            new Loc("contact",  new Vector3(26, 0, 78),   new Vector3(72, 22, 112),  new Vector3(26, 36, 78),     77),
            new Loc("fly",      new Vector3(-45, 0, 45),  new Vector3(-27, 34, 45),  new Vector3(-45, 30, 45),    40),
        };

        /// <summary>Monorail loop: straight runs over the avenues joined by curves of radius R.</summary>
        public const float MonoY = 27, MonoX0 = 135, MonoZ0 = 90, MonoR = 20;

        /// <summary>Models whose materials are replaced with the Cyberia building shaders.</summary>
        public static bool IsBuildingModel(string id) =>
            BMETA.ContainsKey(id) || id.StartsWith("landmark_") || id == "gallery_dais" || id == "holo_projector";

        public static readonly Dictionary<string, int> FacadeTypes = new Dictionary<string, int>
        {
            {"facade_glass", 0}, {"facade_concrete", 1}, {"facade_ribbon", 2}, {"facade_brick", 3}, {"facade_panel", 4},
        };

        /// <summary>kit material -> (texture set, uv repeat, emission)</summary>
        public static readonly Dictionary<string, (string set, float rep, float emi)> KitMats = new Dictionary<string, (string, float, float)>
        {
            {"kit_dark", ("dark", 1f / 8f, 2.6f)}, {"kit_mid", ("mid", 1f / 8f, 2.2f)},
            {"kit_grey", ("grey", 1f / 8f, 2.0f)}, {"kit_hex", ("hex", 1f / 3f, 2.2f)},
        };
    }

    /// <summary>mulberry32, bit-exact with the rnd() of world.ts so the same seed gives the same city.</summary>
    public class Mulberry32
    {
        int seed;
        public Mulberry32(int seed) { this.seed = seed; }

        public double Next()
        {
            unchecked
            {
                seed = seed + 0x6D2B79F5;
                int t = Imul(seed ^ (int)((uint)seed >> 15), 1 | seed);
                t = (t + Imul(t ^ (int)((uint)t >> 7), 61 | t)) ^ t;
                return (uint)(t ^ (int)((uint)t >> 14)) / 4294967296.0;
            }
        }

        static int Imul(int a, int b) { unchecked { return a * b; } }

        public T Pick<T>(T[] a) => a[(int)System.Math.Floor(Next() * a.Length)];
    }
}
