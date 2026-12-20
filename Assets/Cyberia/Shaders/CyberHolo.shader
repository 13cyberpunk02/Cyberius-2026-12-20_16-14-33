// Holographic projection for ad screens and signs: additive, double-sided, scanlines,
// a slow light sweep, a cyan frame, and a fade when seen edge-on. Port of holoMat().
Shader "Cyberia/Holo"
{
    Properties
    {
        _MainTex ("Image", 2D) = "black" {}
        _Off ("U Offset (scroll)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+4" }
        HLSLINCLUDE
        #include "CyberCommon.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _MainTex_ST;
        float _Off;
        CBUFFER_END
        ENDHLSL
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float2 info : TEXCOORD1; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(ws);
                o.uv = v.uv;
                // signs are merged into shared meshes, so the projection plane normal comes from the mesh
                float3 n = TransformObjectToWorldNormal(v.normalOS);
                float facing = abs(dot(n, normalize(GetCameraPositionWS() - ws)));
                o.info = float2(facing, -TransformWorldToView(ws).z);
                return o;
            }
            float4 frag(Varyings i) : SV_Target
            {
                float2 uv = i.uv;
                float3 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, float2(uv.x + _Off, uv.y)).rgb;
                float lum = dot(c, float3(0.3, 0.59, 0.11));
                float3 col = c * (0.14 + 0.72 * smoothstep(0.06, 0.55, lum));
                float sl = uv.y * 110.0; float w = fwidth(sl);
                float scan = 0.8 + 0.2 * smoothstep(0.15, 0.85, abs(frac(sl - _Time.y * 0.4) - 0.5) * 2.0);
                col *= lerp(scan, 0.9, smoothstep(0.25, 0.9, w));
                float sw = (frac(uv.y * 0.6 - _Time.y * 0.06) - 0.5) * 10.0;
                col *= 1.0 + exp(-sw * sw) * 0.22;
                float2 e = min(uv, 1.0 - uv); float ew = max(fwidth(uv.x), fwidth(uv.y)) * 1.5;
                col += float3(0.24, 0.95, 1.0) * (1.0 - smoothstep(0.012, 0.012 + ew, min(e.x, e.y))) * 0.45;
                col += float3(0.02, 0.05, 0.07);
                float fog = 1.0 - exp(-_CyFogD * _CyFogD * i.info.y * i.info.y);
                col *= smoothstep(0.1, 0.35, i.info.x);
                return CyOut(col * (1.0 - fog) * 0.95);
            }
            ENDHLSL
        }
    }
}
