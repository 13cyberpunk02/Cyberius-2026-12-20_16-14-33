using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Cyberia
{
    /// <summary>
    /// Planar reflection of the city in the wet streets (renderReflection() in world.ts).
    /// A helper camera mirrored below the ground plane renders the scene, minus the ground itself,
    /// into a half-resolution texture that the Cyberia/Ground shader samples projectively.
    /// Attach to the main camera.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(Camera))]
    public class PlanarReflection : MonoBehaviour
    {
        [Range(0.1f, 1f)] public float resolutionScale = 0.5f;
        [Tooltip("Layers hidden from the reflection (the ground lives on Water).")]
        public LayerMask hiddenLayers = 1 << 4;

        Camera main, refl;
        RenderTexture rt;

        static readonly int TexId = Shader.PropertyToID("_CyReflTex");
        static readonly int VpId = Shader.PropertyToID("_CyReflVP");
        static readonly int OnId = Shader.PropertyToID("_CyReflOn");

        public Camera ReflectionCamera => refl;

        void OnEnable()
        {
            main = GetComponent<Camera>();
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
            if (refl != null) DestroyImmediate(refl.gameObject);
            if (rt != null) { rt.Release(); DestroyImmediate(rt); }
            Shader.SetGlobalFloat(OnId, 0);
        }

        void EnsureResources()
        {
            int w = Mathf.Max(64, Mathf.RoundToInt(main.pixelWidth * resolutionScale));
            int h = Mathf.Max(64, Mathf.RoundToInt(main.pixelHeight * resolutionScale));
            if (rt == null || rt.width != w || rt.height != h)
            {
                if (rt != null) { rt.Release(); DestroyImmediate(rt); }
                rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGBHalf) { name = "CityReflection", hideFlags = HideFlags.HideAndDontSave };
                rt.Create();
            }
            if (refl == null)
            {
                var go = new GameObject("ReflectionCamera") { hideFlags = HideFlags.HideAndDontSave };
                refl = go.AddComponent<Camera>();
                var data = refl.GetUniversalAdditionalCameraData();
                data.renderPostProcessing = false;
                data.renderShadows = false;
                data.requiresColorOption = CameraOverrideOption.Off;
                data.requiresDepthOption = CameraOverrideOption.Off;
                refl.depth = main.depth - 10;
                // a Reflection camera skips full-screen renderer features such as the final grade
                refl.cameraType = CameraType.Reflection;
            }
            refl.targetTexture = rt;
            refl.cullingMask = main.cullingMask & ~hiddenLayers.value;
            refl.clearFlags = main.clearFlags;
            refl.backgroundColor = main.backgroundColor;
            refl.allowHDR = true;
            refl.allowMSAA = false;
        }

        /// <summary>Places the mirrored camera; call before rendering the main camera manually.</summary>
        public void UpdateReflection()
        {
            if (main == null) main = GetComponent<Camera>();
            EnsureResources();
            Transform t = main.transform;
            Vector3 p = t.position;
            if (p.y < 0.2f) { Shader.SetGlobalFloat(OnId, 0); refl.enabled = false; return; }
            refl.enabled = true;
            Vector3 f = t.forward, u = t.up;
            refl.transform.SetPositionAndRotation(new Vector3(p.x, -p.y, p.z),
                Quaternion.LookRotation(new Vector3(f.x, -f.y, f.z), new Vector3(u.x, -u.y, u.z)));
            refl.fieldOfView = main.fieldOfView;
            refl.aspect = main.aspect;
            refl.nearClipPlane = main.nearClipPlane;
            refl.farClipPlane = main.farClipPlane;
            Matrix4x4 vp = refl.projectionMatrix * refl.worldToCameraMatrix;
            Shader.SetGlobalMatrix(VpId, vp);
            Shader.SetGlobalTexture(TexId, rt);
        }

        void LateUpdate() => UpdateReflection();

        void OnBeginCamera(ScriptableRenderContext ctx, Camera cam)
        {
            // only the main camera's view has a matching reflection; scene view and the mirror itself get none
            Shader.SetGlobalFloat(OnId, cam == main && refl != null && refl.enabled ? 1f : 0f);
        }
    }
}
