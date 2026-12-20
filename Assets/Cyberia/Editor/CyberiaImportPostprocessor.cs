using UnityEditor;
using UnityEngine;

namespace Cyberia.EditorTools
{
    /// <summary>
    /// Import rules for the converted Neo-Eden assets:
    /// - building models get the Cyberia shader materials by material-slot name, keep their authored normals,
    ///   and carry their body height in UV4.x (the facade shader uses it for the glowing crown);
    /// - all Cyberia textures are raw data (no sRGB), because the shaders were tuned on raw values.
    /// </summary>
    public class CyberiaImportPostprocessor : AssetPostprocessor
    {
        static bool IsCyberiaModel(string path) => path.StartsWith(CyberiaData.Root + "/Models/") && path.EndsWith(".fbx");

        static string ModelId(string path) => System.IO.Path.GetFileNameWithoutExtension(path);

        static readonly string[] HierarchyPrefixes = { "tr_", "train_", "koi_", "whale_", "sky_", "landmark_", "person_", "holo_" };
        public static bool KeepsHierarchy(string id) => System.Array.Exists(HierarchyPrefixes, p => id.StartsWith(p));

        void OnPreprocessModel()
        {
            if (!IsCyberiaModel(assetPath)) return;
            var mi = (ModelImporter)assetImporter;
            mi.globalScale = 1f;
            mi.useFileScale = true;
            mi.importNormals = ModelImporterNormals.Import;
            mi.importTangents = ModelImporterTangents.None;
            mi.importBlendShapes = false;
            mi.importCameras = false;
            mi.importLights = false;
            mi.importAnimation = false;
            mi.animationType = ModelImporterAnimationType.None;
            mi.meshCompression = ModelImporterMeshCompression.Off;
            mi.isReadable = false;
            mi.addCollider = false;
            // hierarchy models come from Blender with plain axis conversion (see convert_glb.py): let Unity bake it
            mi.bakeAxisConversion = KeepsHierarchy(ModelId(assetPath)) || assetPath.StartsWith(CyberiaData.ModelsCars);
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
        }

        Material OnAssignMaterialModel(Material material, Renderer renderer)
        {
            if (!IsCyberiaModel(assetPath)) return null;
            string id = ModelId(assetPath);
            if (!CyberiaData.IsBuildingModel(id)) return null;
            var lib = CyberiaMaterialLibrary.Find(material.name);
            return lib; // null -> Unity creates its default material
        }

        void OnPostprocessModel(GameObject root)
        {
            if (!IsCyberiaModel(assetPath)) return;
            string id = ModelId(assetPath);
            float h = CyberiaData.BMETA.TryGetValue(id, out var m) ? m.h : 0f;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = mf.sharedMesh;
                if (mesh == null) continue;
                var uv4 = new Vector2[mesh.vertexCount];
                for (int i = 0; i < uv4.Length; i++) uv4[i] = new Vector2(h, 0);
                mesh.uv4 = uv4;
            }
        }

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(CyberiaData.Root + "/")) return;
            bool signs = assetPath.StartsWith(CyberiaData.Root + "/Textures/Signs");
            if (!(signs || assetPath.StartsWith(CyberiaData.KitTextures) || assetPath.StartsWith(CyberiaData.ModelTextures))) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = false;
            ti.mipmapEnabled = true;
            ti.anisoLevel = 8;
            ti.filterMode = FilterMode.Trilinear;
            bool clamp = assetPath.EndsWith("/atlas.jpg") || (signs && !assetPath.Contains("/banner_"));
            ti.wrapMode = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            ti.maxTextureSize = 4096;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
        }
    }
}
