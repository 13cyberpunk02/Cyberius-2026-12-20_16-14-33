// Neon tubes, lamps and beacons: flat emissive colour with fog (MeshBasicMaterial in the web version).
// _Color is a raw display value and may exceed 1 so bloom picks it up.
Shader "Cyberia/Glow"
{
    Properties
    {
        _Color ("Color (display, HDR)", Color) = (1,1,1,1)
        _FogMul ("Fog Distance Multiplier (0 = no fog)", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "CyberCommon.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _Color;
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
            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float depth : TEXCOORD0; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(ws);
                o.depth = -TransformWorldToView(ws).z;
                return o;
            }
            float4 frag(Varyings i) : SV_Target
            {
                return CyOut(CyFogOnly(_Color.rgb, i.depth * _FogMul));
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
