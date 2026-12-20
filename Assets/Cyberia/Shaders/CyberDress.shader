// Everything on a building that is not a facade or cladding: concrete, metal, chrome, dark glass.
// _Kind: 0 = matte, 1 = metal, 2 = polished (chrome/glass). Port of dressMat.
Shader "Cyberia/Dress"
{
    Properties
    {
        _Color ("Albedo (display)", Color) = (0.5,0.5,0.5,1)
        _Kind ("Kind (0 matte, 1 metal, 2 polished)", Float) = 0
        _FogMul ("Fog Distance Multiplier (0 = no fog)", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "CyberCommon.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _Color;
        float _Kind;
        float _FogMul;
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
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 positionWS : TEXCOORD1; float2 info : TEXCOORD2; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                o.positionWS = ws;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.positionCS = TransformWorldToHClip(ws);
                float sid, acc; CyBuildingInfo(sid, acc);
                o.info = float2(acc, -TransformWorldToView(ws).z);
                return o;
            }
            float4 frag(Varyings i) : SV_Target
            {
                float3 N = normalize(i.normalWS);
                float3 V = normalize(GetCameraPositionWS() - i.positionWS);
                float kind = floor(_Kind + 0.5);
                float3 alb = _Color.rgb * 0.55;
                float3 acc = CyAccent(floor(i.info.x + 0.5));
                float up = N.y * 0.5 + 0.5;
                float y = i.positionWS.y;
                float3 light = float3(0.12, 0.12, 0.2) * (0.6 + 0.8 * up) + float3(0.36, 0.13, 0.32) * exp(-y / 30.0) * (1.0 - up * 0.6) + acc * 0.9 * exp(-y / 8.0) * (1.0 - up);
                light += float3(0.22, 0.34, 0.55) * max(dot(N, normalize(float3(0.55, 0.3, -0.78))), 0.0)
                       + float3(0.32, 0.1, 0.28) * max(dot(N, normalize(float3(-0.7, 0.1, 0.5))), 0.0);
                float fres = 0.04 + 0.96 * pow(1.0 - saturate(dot(V, N)), 5.0);
                float3 R = reflect(-V, N);
                float3 col = alb * light;
                if (kind > 0.5 && kind < 1.5) col = alb * light * 0.7 + CyEnvRefl(R) * (0.1 + fres * 0.45) * (alb * 1.4 + 0.15);
                else if (kind > 1.5) col = alb * light * 0.3 + CyEnvRefl(R) * (0.025 + fres * 0.32) + float3(0.003, 0.005, 0.01);
                col = CyFogHaze(col, i.info.y * _FogMul, lerp(1e4, y, _FogMul));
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
