using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Cyberia
{
    /// <summary>
    /// Draws the Neo-Eden weather (CyberiaWeather) after the transparent objects, exactly once per camera.
    /// The street-reflection camera and previews are skipped, so puddles do not reflect the rain (as in world.ts).
    /// </summary>
    public class CyberiaWeatherFeature : ScriptableRendererFeature
    {
        class WeatherPass : ScriptableRenderPass
        {
            class PassData { public Camera camera; }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                var weather = CyberiaWeather.Active;
                if (weather == null) return;
                var cameraData = frameData.Get<UniversalCameraData>();
                var resources = frameData.Get<UniversalResourceData>();
                using (var builder = renderGraph.AddRasterRenderPass<PassData>("Cyberia Weather", out var data))
                {
                    data.camera = cameraData.camera;
                    builder.SetRenderAttachment(resources.activeColorTexture, 0);
                    builder.SetRenderAttachmentDepth(resources.activeDepthTexture, AccessFlags.Read);
                    builder.AllowPassCulling(false);
                    builder.SetRenderFunc((PassData d, RasterGraphContext ctx) => CyberiaWeather.Active?.Record(ctx.cmd, d.camera));
                }
            }
        }

        WeatherPass pass;

        public override void Create()
        {
            pass = new WeatherPass { renderPassEvent = RenderPassEvent.AfterRenderingTransparents };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            var type = renderingData.cameraData.cameraType;
            if (type == CameraType.Reflection || type == CameraType.Preview) return;
            renderer.EnqueuePass(pass);
        }
    }
}
