// Additive volumetric-looking beams: searchlights, light columns over the landmarks, airship cones.
// Brightest where the surface faces the viewer and at the source (uv.y = 0), fading towards the far end.
Shader "Cyberia/Beam"
{
    Properties
    {
        _Color ("Color (display)", Color) = (1,1,1,1)
        _Strength ("Strength", Float) = 1
        _Mode ("Mode (0 searchlight, 1 flat opacity)", Float) = 0
        _Opacity ("Opacity (mode 1)", Float) = 0.1
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+3" "RenderPipeline"="UniversalPipeline" }
        HLSLINCLUDE
        #include "CyberCommon.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _Color;
        float _Strength;
        float _Mode;
        float _Opacity;
        CBUFFER_END
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One One ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct A { float4 pos : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; };
            struct V2F { float4 pos : SV_POSITION; float3 n : TEXCOORD0; float3 w : TEXCOORD1; float2 uv : TEXCOORD2; float depth : TEXCOORD3; };
            V2F vert(A v)
            {
                V2F o;
                o.w = TransformObjectToWorld(v.pos.xyz);
                o.n = TransformObjectToWorldNormal(v.n);
                o.uv = v.uv;
                o.depth = -TransformWorldToView(o.w).z;
                o.pos = TransformWorldToHClip(o.w);
                return o;
            }
            float4 frag(V2F i) : SV_Target
            {
                float3 col;
                if (_Mode < 0.5)
                {
                    float3 V = normalize(GetCameraPositionWS() - i.w);
                    float edge = pow(abs(dot(normalize(i.n), V)), 1.6);
                    float a = (0.3 * pow(1.0 - i.uv.y, 1.6) + 0.07) * edge;
                    float fog = exp(-_CyFogD * _CyFogD * i.depth * i.depth * 0.35);
                    col = _Color.rgb * a * fog;
                }
                else
                {
                    float fog = 1.0 - exp(-_CyFogD * _CyFogD * i.depth * i.depth);
                    col = _Color.rgb * _Opacity * (1.0 - fog);
                }
                return float4(col * _Strength, 1.0);
            }
            ENDHLSL
        }
    }
}
