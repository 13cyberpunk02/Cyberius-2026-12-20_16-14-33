using UnityEngine;

namespace Cyberia
{
    /// <summary>
    /// Publishes the shared look of Neo-Eden to every Cyberia shader: fog, haze, the sky cubemap used for
    /// reflections, and the music "bass" pulse. Values are raw display colours, as in world.ts.
    /// </summary>
    [ExecuteAlways]
    public class CyberiaAtmosphere : MonoBehaviour
    {
        public Color fog = new Color32(0x10, 0x1a, 0x2a, 0xff);
        public float fogDensity = 0.0052f;
        public Color haze = new Color32(0x2a, 0x2c, 0x52, 0xff);
        public Cubemap sky;
        [Range(0, 1)] public float bass;
        [Range(0, 1)] public float lensRain = 1f;

        static readonly int FogId = Shader.PropertyToID("_CyFog");
        static readonly int FogDId = Shader.PropertyToID("_CyFogD");
        static readonly int HazeId = Shader.PropertyToID("_CyHaze");
        static readonly int SkyId = Shader.PropertyToID("_CySky");
        static readonly int BassId = Shader.PropertyToID("_CyBass");
        static readonly int RainId = Shader.PropertyToID("_CyRain");

        void OnEnable() => Apply();
        void OnValidate() => Apply();
        void Update() => Apply();

        public void Apply()
        {
            // colours are passed through untouched: the shaders treat them as display values
            Shader.SetGlobalVector(FogId, new Vector4(fog.r, fog.g, fog.b, 1));
            Shader.SetGlobalFloat(FogDId, fogDensity);
            Shader.SetGlobalVector(HazeId, new Vector4(haze.r, haze.g, haze.b, 1));
            if (sky != null) Shader.SetGlobalTexture(SkyId, sky);
            Shader.SetGlobalFloat(BassId, bass);
            Shader.SetGlobalFloat(RainId, lensRain);
        }
    }
}
