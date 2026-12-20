// Glowing umbrella canopies of the citizens: additive, tinted per instance (canopyMat in world.ts).
Shader "Cyberia/PedCanopy"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" }
        HLSLINCLUDE
        #include "CyberCommon.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float _Pad;
        CBUFFER_END
        UNITY_INSTANCING_BUFFER_START(Props)
            UNITY_DEFINE_INSTANCED_PROP(float4, _Walk)
            UNITY_DEFINE_INSTANCED_PROP(float4, _Tint)
        UNITY_INSTANCING_BUFFER_END(Props)
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One One ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            struct A { float4 pos : POSITION; float4 col : TEXCOORD4; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V2F { float4 pos : SV_POSITION; float3 c : TEXCOORD0; float depth : TEXCOORD1; };
            V2F vert(A v)
            {
                V2F o;
                UNITY_SETUP_INSTANCE_ID(v);
                float4 tint = UNITY_ACCESS_INSTANCED_PROP(Props, _Tint);
                o.c = v.col.a > 2.5 ? tint.rgb : v.col.rgb;
                float3 w = TransformObjectToWorld(v.pos.xyz);
                o.depth = -TransformWorldToView(w).z;
                o.pos = TransformWorldToHClip(w);
                return o;
            }
            float4 frag(V2F i) : SV_Target
            {
                float fog = 1.0 - exp(-_CyFogD * _CyFogD * i.depth * i.depth);
                return float4(i.c * 0.42 * (1.0 - fog), 1.0);
            }
            ENDHLSL
        }
    }
}
