using System.IO;
using UnityEditor;
using UnityEngine;

namespace Cyberia.EditorTools
{
    /// <summary>
    /// Copies the Neo-Eden assets into the project:
    /// - FBX/PNG/materials.json produced by Tools/Blender/convert_glb.py (see its header),
    /// - the kit cladding textures and LED atlas straight from the web project.
    /// Then rebuilds the material library and reimports the models so they pick it up.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class CyberiaAssetImport
    {
        public static string WebProject = @"D:\Projects\Web\InteractiveCyberia";
        public static string ConvertedDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Tools", "Blender", "out"));

        [MenuItem("Cyberia/0. Import Assets (converted FBX + kit textures)")]
        public static void Import() => Import(ConvertedDir);

        public static void Import(string converted)
        {
            string assets = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string P(string unityPath) => Path.Combine(assets, unityPath);

            CopyDir(Path.Combine(WebProject, "public", "models", "kit"), P(CyberiaData.KitTextures), "*.jpg");
            CopyDir(Path.Combine(converted, "Textures"), P(CyberiaData.ModelTextures), "*.png");
            Directory.CreateDirectory(P(CyberiaData.Root + "/Models"));
            File.Copy(Path.Combine(converted, "materials.json"), P(CyberiaData.MaterialsJson), true);
            AssetDatabase.Refresh();

            // materials need the textures, models need the materials
            CyberiaMaterialLibrary.Build();
            CopyDir(Path.Combine(converted, "City"), P(CyberiaData.ModelsCity), "*.fbx");
            CopyDir(Path.Combine(converted, "Cars"), P(CyberiaData.ModelsCars), "*.fbx");
            AssetDatabase.Refresh();
            Debug.Log("[Cyberia] assets imported from " + converted);
        }

        static void CopyDir(string src, string dst, string pattern)
        {
            Directory.CreateDirectory(dst);
            foreach (var f in Directory.GetFiles(src, pattern))
                File.Copy(f, Path.Combine(dst, Path.GetFileName(f)), true);
        }
    }
}
