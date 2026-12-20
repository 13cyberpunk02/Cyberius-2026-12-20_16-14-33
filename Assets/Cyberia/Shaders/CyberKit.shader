// Kitbash cladding (kit_dark / kit_mid / kit_grey / kit_hex): shared panel textures tiled in metres,
// with normal map, emissive panel lights and the same sky/city lighting model as the facades. Port of kitFrag.
Shader "Cyberia/Kit"
{
    Properties
    {
        [NoScaleOffset] _TexA ("Albedo", 2D) = "grey" {}
        [NoScaleOffset] _TexE ("Emission", 2D) = "black" {}
        [NoScaleOffset] _TexN ("Normal (raw)", 2D) = "bump" {}
        _Rep ("UV Repeat", Float) = 0.125
        _Emi ("Emission Strength", Float) = 2.2
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "CyberCommon.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float _Rep;
        float _Emi;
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

            TEXTURE2D(_TexA); SAMPLER(sampler_TexA);
            TEXTURE2D(_TexE); SAMPLER(sampler_TexE);
            TEXTURE2D(_TexN); SAMPLER(sampler_TexN);

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float3 info : TEXCOORD3; // acc, sid, depth
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                o.positionWS = ws;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.positionCS = TransformWorldToHClip(ws);
                float sid, acc; CyBuildingInfo(sid, acc);
                o.uv = float2(v.uv.x, 1.0 - v.uv.y) * _Rep + float2(frac(sid * 0.137), frac(sid * 0.311));
                o.info = float3(acc, sid, -TransformWorldToView(ws).z);
                return o;
            }

            float4 frag(Varyings i) : SV_Target
            {
                float3 N = normalize(i.normalWS);
                float3 V = normalize(GetCameraPositionWS() - i.positionWS);
                float3 T = abs(N.y) < 0.5 ? normalize(cross(N, float3(0, 1, 0))) : float3(1, 0, 0);
                float3 B = normalize(cross(T, N));
                float3 nt = SAMPLE_TEXTURE2D(_TexN, sampler_TexN, i.uv).xyz * 2.0 - 1.0;
                float3 Np = normalize(T * nt.x + B * nt.y + N * max(nt.z, 0.2));
                float3 alb = SAMPLE_TEXTURE2D(_TexA, sampler_TexA, i.uv).rgb; alb = alb * alb * 1.15;
                float3 acc = CyAccent(floor(i.info.x + 0.5));
                float up = Np.y * 0.5 + 0.5;
                float y = i.positionWS.y;
                float3 light = float3(0.16, 0.16, 0.26) * (0.6 + 0.8 * up) + float3(0.4, 0.14, 0.36) * exp(-y / 30.0) * (1.0 - up * 0.6) + acc * 1.1 * exp(-y / 9.0) * (1.0 - up);
                light += float3(0.34, 0.46, 0.7) * max(dot(Np, normalize(float3(0.55, 0.3, -0.78))), 0.0)
                       + float3(0.42, 0.13, 0.36) * max(dot(Np, normalize(float3(-0.7, 0.1, 0.5))), 0.0);
                float fres = 0.04 + 0.96 * pow(1.0 - saturate(dot(V, Np)), 5.0);
                float3 col = alb * light * 1.5 + CyEnvRefl(reflect(-V, Np)) * (0.05 + fres * 0.35) * (0.4 + alb * 2.0);
                float3 e = SAMPLE_TEXTURE2D(_TexE, sampler_TexE, i.uv).rgb;
                col += e * e * _Emi * (1.0 + 0.25 * sin(_Time.y * 0.7 + i.info.y));
                col = CyFogHaze(col, i.info.z, y);
                return CyOut(col);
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
