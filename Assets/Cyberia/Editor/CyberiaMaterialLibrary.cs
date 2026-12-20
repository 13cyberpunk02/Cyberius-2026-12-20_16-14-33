using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Cyberia.EditorTools
{
    /// <summary>
    /// Builds Assets/Cyberia/Materials/Building/*.mat from the glTF material parameters (materials.json),
    /// using the same rules as instance() in world.ts:
    ///   facade_*      -> Cyberia/Facade (type)       kit_*         -> Cyberia/Kit (texture set)
    ///   screen_atlas  -> Cyberia/LED                 screen_*      -> Cyberia/Holo (embedded image)
    ///   neon*/light*/water* -> Cyberia/Glow (sRGB emissive * min(1.2, strength/3.6))
    ///   anything else -> Cyberia/Dress (sRGB base colour, kind from metalness/roughness)
    /// </summary>
    public static class CyberiaMaterialLibrary
    {
        public const string Dir = CyberiaData.MatDir + "/Building";

        public static Material Find(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            return AssetDatabase.LoadAssetAtPath<Material>($"{Dir}/{Sanitize(name)}.mat");
        }

        static string Sanitize(string n)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) n = n.Replace(c, '_');
            return n;
        }

        public static float ToSRGB(float c) => c < 0.0031308f ? c * 12.92f : 1.055f * Mathf.Pow(c, 0.41666f) - 0.055f;

        [MenuItem("Cyberia/1. Build Materials")]
        public static void Build()
        {
            Directory.CreateDirectory(Dir);
            var json = MiniJson.Parse(File.ReadAllText(CyberiaData.MaterialsJson)) as Dictionary<string, object>;
            if (json == null) { Debug.LogError("[Cyberia] materials.json not found or invalid"); return; }

            // k_* models first: their shared materials define the look
            var ids = new List<string>(json.Keys);
            ids.Sort((a, b) => (a.StartsWith("k_") ? 0 : 1).CompareTo(b.StartsWith("k_") ? 0 : 1));
            var done = new HashSet<string>();
            int count = 0;
            foreach (var id in ids)
            {
                if (!CyberiaData.IsBuildingModel(id)) continue;
                var mats = json[id] as Dictionary<string, object>;
                foreach (var kv in mats)
                {
                    string name = kv.Key;
                    if (!done.Add(name)) continue;
                    var p = kv.Value as Dictionary<string, object>;
                    MakeMaterial(id, name, p);
                    count++;
                }
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[Cyberia] {count} building materials written to {Dir}");
        }

        static float F(Dictionary<string, object> p, string k, float def) => p.TryGetValue(k, out var v) && v != null ? System.Convert.ToSingle(v) : def;

        static Color Col(Dictionary<string, object> p, string k)
        {
            if (!p.TryGetValue(k, out var v) || !(v is List<object> l)) return Color.black;
            return new Color(System.Convert.ToSingle(l[0]), System.Convert.ToSingle(l[1]), System.Convert.ToSingle(l[2]), l.Count > 3 ? System.Convert.ToSingle(l[3]) : 1f);
        }

        static Material Save(string name, Shader shader)
        {
            string path = $"{Dir}/{Sanitize(name)}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(shader) { name = name }; AssetDatabase.CreateAsset(m, path); }
            else m.shader = shader;
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Texture2D KitTex(string set, string kind) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{CyberiaData.KitTextures}/{set}_{kind}.jpg");

        static void MakeMaterial(string modelId, string name, Dictionary<string, object> p)
        {
            if (CyberiaData.FacadeTypes.TryGetValue(name, out int type))
            {
                var m = Save(name, Shader.Find("Cyberia/Facade"));
                m.SetFloat("_Type", type);
            }
            else if (name.StartsWith("kit_"))
            {
                var m = Save(name, Shader.Find("Cyberia/Kit"));
                if (CyberiaData.KitMats.TryGetValue(name, out var k))
                {
                    m.SetTexture("_TexA", KitTex(k.set, "a"));
                    m.SetTexture("_TexE", KitTex(k.set, "e"));
                    m.SetTexture("_TexN", KitTex(k.set, "n"));
                    m.SetFloat("_Rep", k.rep);
                    m.SetFloat("_Emi", k.emi);
                }
            }
            else if (name == "screen_atlas")
            {
                var m = Save(name, Shader.Find("Cyberia/LED"));
                m.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>($"{CyberiaData.KitTextures}/atlas.jpg"));
            }
            else if (name.StartsWith("screen"))
            {
                var m = Save(name, Shader.Find("Cyberia/Holo"));
                string tex = p.TryGetValue("emissiveTex", out var t) ? t as string : null;
                if (tex != null)
                    m.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>($"{CyberiaData.ModelTextures}/{modelId}__{tex}.png"));
            }
            else if (name.StartsWith("neon") || name.StartsWith("light") || name.StartsWith("water"))
            {
                var m = Save(name, Shader.Find("Cyberia/Glow"));
                Color e = Col(p, "emissive");
                float k = Mathf.Min(1.2f, F(p, "emissiveStrength", 1f) / 3.6f);
                m.SetColor("_Color", new Color(ToSRGB(e.r) * k, ToSRGB(e.g) * k, ToSRGB(e.b) * k, 1));
            }
            else
            {
                var m = Save(name, Shader.Find("Cyberia/Dress"));
                Color c = Col(p, "baseColor");
                float metal = F(p, "metallic", 1f), rough = F(p, "roughness", 1f);
                m.SetColor("_Color", new Color(ToSRGB(c.r), ToSRGB(c.g), ToSRGB(c.b), 1));
                m.SetFloat("_Kind", metal > 0.5f && rough < 0.2f ? 2 : metal > 0.5f ? 1 : 0);
            }
        }
    }

    /// <summary>Tiny JSON reader (objects, arrays, strings, numbers, true/false/null).</summary>
    public static class MiniJson
    {
        public static object Parse(string s) { int i = 0; return Value(s, ref i); }

        static void Ws(string s, ref int i) { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }

        static object Value(string s, ref int i)
        {
            Ws(s, ref i);
            char c = s[i];
            if (c == '{')
            {
                var d = new Dictionary<string, object>(); i++;
                Ws(s, ref i);
                if (s[i] == '}') { i++; return d; }
                while (true)
                {
                    Ws(s, ref i); string k = Str(s, ref i); Ws(s, ref i); i++; // ':'
                    d[k] = Value(s, ref i); Ws(s, ref i);
                    if (s[i++] == '}') return d;
                }
            }
            if (c == '[')
            {
                var l = new List<object>(); i++;
                Ws(s, ref i);
                if (s[i] == ']') { i++; return l; }
                while (true)
                {
                    l.Add(Value(s, ref i)); Ws(s, ref i);
                    if (s[i++] == ']') return l;
                }
            }
            if (c == '"') return Str(s, ref i);
            if (string.CompareOrdinal(s, i, "true", 0, 4) == 0) { i += 4; return true; }
            if (string.CompareOrdinal(s, i, "false", 0, 5) == 0) { i += 5; return false; }
            if (string.CompareOrdinal(s, i, "null", 0, 4) == 0) { i += 4; return null; }
            int st = i;
            while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
            return double.Parse(s.Substring(st, i - st), System.Globalization.CultureInfo.InvariantCulture);
        }

        static string Str(string s, ref int i)
        {
            var sb = new System.Text.StringBuilder(); i++;
            while (s[i] != '"')
            {
                if (s[i] == '\\')
                {
                    i++;
                    char e = s[i];
                    if (e == 'u') { sb.Append((char)System.Convert.ToInt32(s.Substring(i + 1, 4), 16)); i += 4; }
                    else sb.Append(e == 'n' ? '\n' : e == 't' ? '\t' : e);
                }
                else sb.Append(s[i]);
                i++;
            }
            i++;
            return sb.ToString();
        }
    }
}
