using System.IO;
using System.Reflection;
using UnityEngine;

namespace Cyberia.EditorTools
{
    /// <summary>
    /// Renders the main camera from a given viewpoint to a PNG, with everything that is normally queued per frame
    /// (weather, traffic, animated parts, the street reflection) brought up to date first.
    /// </summary>
    public static class CyberiaCapture
    {
        /// <param name="pos3">camera position in three.js coordinates</param>
        /// <param name="look3">look-at point in three.js coordinates</param>
        public static void Shot(string path, Vector3 pos3, Vector3 look3, int width = 1600, int height = 900)
        {
            var cam = Camera.main;
            if (cam == null) return;
            var p0 = cam.transform.position; var r0 = cam.transform.rotation;
            cam.transform.position = ThreeSpace.P(pos3);
            cam.transform.LookAt(ThreeSpace.P(look3));

            foreach (var mb in Object.FindObjectsByType<MonoBehaviour>())
            {
                if (mb == null || !mb.isActiveAndEnabled || mb.GetType().Namespace != "Cyberia") continue;
                if (mb is PlanarReflection) continue;
                mb.GetType().GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)?.Invoke(mb, null);
            }

            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            var pr = cam.GetComponent<PlanarReflection>();
            if (pr != null)
            {
                pr.UpdateReflection();
                if (pr.ReflectionCamera != null && pr.ReflectionCamera.enabled) pr.ReflectionCamera.Render();
            }
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = null;
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            rt.Release();
            Object.DestroyImmediate(rt);
            cam.transform.SetPositionAndRotation(p0, r0);
        }
    }
}
