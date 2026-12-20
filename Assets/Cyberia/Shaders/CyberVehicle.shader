// Vehicles, trains, airships and street props (MeshStandardMaterial / MeshBasicMaterial of world.ts).
// _Kind: 0 lit (paint/trim/dark), 1 chrome, 2 glass, 3 emissive (neon, lamps, thrusters).
// Per-instance _Tint multiplies the colour, like InstancedMesh.setColorAt in three.js.
// Lighting: the hemisphere (0x8aa0ff / 0x30183a) and moon (0xc0d0ff) of the web scene plus the sky/city reflection.
Shader "Cyberia/Vehicle"
{
    Properties
    {
        _Color ("Color (display)", Color) = (1,1,1,1)
        _Kind ("Kind (0 lit, 1 chrome, 2 glass, 3 emissive)", Float) = 0
        _Metal ("Metalness", Float) = 0.7
        _Rough ("Roughness", Float) = 0.4
        _FogMul ("Fog Distance Multiplier", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "CyberCommon.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _Color;
        float _Kind, _Metal, _Rough, _FogMul;
        CBUFFER_END
        UNITY_INSTANCING_BUFFER_START(Props)
            UNITY_DEFINE_INSTANCED_PROP(float4, _Tint)
        UNITY_INSTANCING_BUFFER_END(Props)
        ENDHLSL
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            struct A { float4 pos : POSITION; float3 n : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V2F { float4 pos : SV_POSITION; float3 n : TEXCOORD0; float3 w : TEXCOORD1; float depth : TEXCOORD2; float3 tint : TEXCOORD3; };
            V2F vert(A v)
            {
                V2F o;
                UNITY_SETUP_INSTANCE_ID(v);
                float4 tint = UNITY_ACCESS_INSTANCED_PROP(Props, _Tint);
                #ifndef UNITY_INSTANCING_ENABLED
                tint = float4(1, 1, 1, 1);
                #endif
                o.tint = tint.a > 0 ? tint.rgb : float3(1, 1, 1);
                o.w = TransformObjectToWorld(v.pos.xyz);
                o.n = TransformObjectToWorldNormal(v.n);
                o.depth = -TransformWorldToView(o.w).z;
                o.pos = TransformWorldToHClip(o.w);
                return o;
            }
            float4 frag(V2F i) : SV_Target
            {
                float3 c = _Color.rgb * i.tint;
                float3 col;
                if (_Kind > 2.5) col = c;
                else
                {
                    float3 N = normalize(i.n);
                    float3 V = normalize(GetCameraPositionWS() - i.w);
                    float3 R = reflect(-V, N);
                    float3 hemi = lerp(float3(0.188, 0.094, 0.227), float3(0.541, 0.627, 1.0), N.y * 0.5 + 0.5) * 0.9;
                    float3 sun = float3(0.753, 0.816, 1.0) * 0.8 * max(dot(N, normalize(float3(0.6, 0.35, -0.7))), 0.0);
                    float metal = _Kind > 0.5 ? 1.0 : _Metal;
                    float fres = 0.04 + 0.96 * pow(1.0 - saturate(dot(V, N)), 5.0);
                    float3 F0 = lerp(float3(0.04, 0.04, 0.04), c, metal);
                    float3 spec = CyEnvRefl(R) * lerp(F0, 1.0, fres) * (1.0 - _Rough * 0.6) * (_Kind > 1.5 ? 1.4 : 1.0);
                    col = c * (1.0 - metal) * (hemi + sun) + spec + c * metal * hemi * 0.25;
                }
                float fog = 1.0 - exp(-_CyFogD * _CyFogD * i.depth * i.depth * _FogMul * _FogMul);
                return CyOut(lerp(col, _CyFog, fog));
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
