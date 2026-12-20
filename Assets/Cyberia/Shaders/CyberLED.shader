// LED screens (screen_atlas): one atlas for every billboard, poster and sign, with a pixel grid
// that fades out before it can shimmer and a slow refresh sweep. Port of ledMat().
Shader "Cyberia/LED"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Atlas", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+3" }
        HLSLINCLUDE
        #include "CyberCommon.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float _Pad;
        CBUFFER_END
        ENDHLSL
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float2 info : TEXCOORD1; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(ws);
                // the web version loads the atlas with flipY = true over glTF UVs
                o.uv = float2(v.uv.x, 1.0 - v.uv.y);
                float sid, acc; CyBuildingInfo(sid, acc);
                o.info = float2(sid, -TransformWorldToView(ws).z);
                return o;
            }
            float4 frag(Varyings i) : SV_Target
            {
                float3 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).rgb;
                float2 px = i.uv * 2048.0 / 3.0;
                float2 fw = fwidth(px);
                float2 gp = abs(frac(px) - 0.5);
                float grid = lerp(1.0 - 0.35 * smoothstep(0.32, 0.5, max(gp.x, gp.y)), 0.88, smoothstep(0.3, 0.8, max(fw.x, fw.y)));
                float s = frac(i.uv.y * 1.5 - _Time.y * 0.15 + i.info.x * 0.37) - 0.5;
                float sweep = 1.0 + 0.18 * exp(-s * s * 120.0);
                c = min(c * 0.8 * grid * sweep, 0.9);
                float fog = 1.0 - exp(-_CyFogD * _CyFogD * i.info.y * i.info.y);
                return CyOut(lerp(c, _CyFog, fog * 0.9));
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing
            #include "CyberDepth.hlsl"
            ENDHLSL
        }
    }
}
