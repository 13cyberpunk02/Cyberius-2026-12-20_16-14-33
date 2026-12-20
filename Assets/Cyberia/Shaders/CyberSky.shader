// Skybox that shows the baked deep-field cubemap. The cubemap holds raw display values.
Shader "Cyberia/Sky"
{
    Properties
    {
        [NoScaleOffset] _Tex ("Cubemap", Cube) = "black" {}
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURECUBE(_Tex); SAMPLER(sampler_Tex);
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.dir = v.positionOS.xyz;
                return o;
            }
            float4 frag(Varyings i) : SV_Target
            {
                float3 c = SAMPLE_TEXTURECUBE_LOD(_Tex, sampler_Tex, normalize(i.dir), 0).rgb;
                return float4(max(c, 0.0), 1.0); // display values, like every Cyberia shader
            }
            ENDHLSL
        }
    }
}
