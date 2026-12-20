// The ringed gas giant of the sky set-piece (buildSkyPlanet in world.ts). No fog: it hangs beyond it.
// _Mode 0 surface (texture lit by the far sun + blue rim), 1 atmosphere (additive rim), 2 rings (additive texture).
Shader "Cyberia/Planet"
{
    Properties
    {
        _MainTex ("Map", 2D) = "white" {}
        _Mode ("Mode", Float) = 0
        _Color ("Ring Tint", Color) = (0.604, 0.565, 0.659, 1)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+50" }
        HLSLINCLUDE
        #include "CyberCommon.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _MainTex_ST;
        float4 _Color;
        float _Mode;
        CBUFFER_END
        TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
        struct A { float4 pos : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; };
        struct V2F { float4 pos : SV_POSITION; float3 n : TEXCOORD0; float3 v : TEXCOORD1; float2 uv : TEXCOORD2; };
        V2F vert(A v)
        {
            V2F o;
            float3 w = TransformObjectToWorld(v.pos.xyz);
            o.n = TransformObjectToWorldNormal(v.n);
            o.v = GetCameraPositionWS() - w;
            o.uv = v.uv;
            o.pos = TransformWorldToHClip(w);
            return o;
        }
        static const float3 L = normalize(float3(0.8, 0.35, -0.3));
        ENDHLSL
        Pass
        {
            Name "Surface"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 frag(V2F i) : SV_Target
            {
                float3 N = normalize(i.n), V = normalize(i.v);
                if (_Mode < 0.5)
                {
                    float3 base = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).rgb;
                    float d = smoothstep(-0.12, 0.65, dot(N, L));
                    float rim = pow(1.0 - max(dot(N, V), 0.0), 3.0);
                    return float4(base * (0.03 + d * 0.6) + float3(0.3, 0.7, 1.0) * rim * (0.1 + d * 0.35), 1.0);
                }
                clip(-1);
                return 0;
            }
            ENDHLSL
        }
        Pass
        {
            Name "Glow"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend One One ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 frag(V2F i) : SV_Target
            {
                float3 N = normalize(i.n), V = normalize(i.v);
                if (_Mode > 0.5 && _Mode < 1.5)
                {
                    float f = pow(1.0 - max(dot(N, V), 0.0), 4.0);
                    float d = smoothstep(-0.3, 0.6, dot(N, L));
                    return float4(float3(0.35, 0.75, 1.0) * f * (0.15 + d) * 0.7, 1.0);
                }
                if (_Mode > 1.5)
                    return float4(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).rgb * _Color.rgb, 1.0);
                return 0;
            }
            ENDHLSL
        }
    }
}
