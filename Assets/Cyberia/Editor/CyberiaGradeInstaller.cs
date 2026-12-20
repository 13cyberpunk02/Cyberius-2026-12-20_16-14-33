using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Cyberia.EditorTools
{
    /// <summary>
    /// Adds the Neo-Eden renderer features to the active URP renderer (safe to run repeatedly):
    /// the weather pass (CyberiaWeatherFeature) and the final grade (Hidden/Cyberia/Grade) after post-processing.
    /// </summary>
    public static class CyberiaGradeInstaller
    {
        [MenuItem("Cyberia/Install Renderer Features")]
        public static void Install()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(CyberiaData.MatDir + "/Scene/Grade.mat");
            if (mat == null)
            {
                System.IO.Directory.CreateDirectory(CyberiaData.MatDir + "/Scene");
                mat = new Material(Shader.Find("Hidden/Cyberia/Grade"));
                AssetDatabase.CreateAsset(mat, CyberiaData.MatDir + "/Scene/Grade.mat");
            }

            var rpAsset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (rpAsset == null) { Debug.LogWarning("[Cyberia] URP asset not active, features not installed"); return; }
            var list = (ScriptableRendererData[])typeof(UniversalRenderPipelineAsset)
                .GetField("m_RendererDataList", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(rpAsset);
            int def = (int)typeof(UniversalRenderPipelineAsset).GetField("m_DefaultRendererIndex", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(rpAsset);
            var data = list[def];

            Add<CyberiaWeatherFeature>(data, "Cyberia Weather", null);
            Add<FullScreenPassRendererFeature>(data, "Cyberia Grade", f =>
            {
                f.passMaterial = mat;
                f.injectionPoint = FullScreenPassRendererFeature.InjectionPoint.AfterRenderingPostProcessing;
                f.fetchColorBuffer = true;
                f.requirements = ScriptableRenderPassInput.Color;
            });
            AssetDatabase.SaveAssets();
        }

        static void Add<T>(ScriptableRendererData data, string name, System.Action<T> setup) where T : ScriptableRendererFeature
        {
            foreach (var f in data.rendererFeatures)
                if (f != null && f.name == name) return;
            var feature = ScriptableObject.CreateInstance<T>();
            feature.name = name;
            setup?.Invoke(feature);
            AssetDatabase.AddObjectToAsset(feature, data);
            data.rendererFeatures.Add(feature);
            if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out _, out long localId))
            {
                var mapField = typeof(ScriptableRendererData).GetField("m_RendererFeatureMap", BindingFlags.NonPublic | BindingFlags.Instance);
                ((List<long>)mapField.GetValue(data)).Add(localId);
            }
            data.SetDirty();
            EditorUtility.SetDirty(data);
            Debug.Log($"[Cyberia] {name} installed on {data.name}");
        }
    }
}
