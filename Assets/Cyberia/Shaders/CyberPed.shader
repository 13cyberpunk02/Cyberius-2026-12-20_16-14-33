// Citizens: legs, knees and arms swing in the vertex shader so hundreds stay instanced (pedVert/pedFrag in world.ts).
// Mesh channels: uv1.x = limb part, uv2.xyz = joint pivot, uv3.xyz = hip pivot (shins), uv4 = colour rgb + kind.
// Per instance: _Walk (phase, amount), _Tint (coat colour for kind 3).  Pass 1 draws glowing umbrella canopies.
Shader "Cyberia/Ped"
{
    Properties { _Canopy ("Canopy (umbrella, additive)", Float) = 0 }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "CyberCommon.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float _Canopy;
        CBUFFER_END
        UNITY_INSTANCING_BUFFER_START(Props)
            UNITY_DEFINE_INSTANCED_PROP(float4, _Walk)
            UNITY_DEFINE_INSTANCED_PROP(float4, _Tint)
        UNITY_INSTANCING_BUFFER_END(Props)
        struct A { float4 pos : POSITION; float3 n : NORMAL; float2 part : TEXCOORD1; float3 piv : TEXCOORD2; float3 piv2 : TEXCOORD3; float4 col : TEXCOORD4; UNITY_VERTEX_INPUT_INSTANCE_ID };
        struct V2F { float4 pos : SV_POSITION; float3 n : TEXCOORD0; float3 w : TEXCOORD1; float4 col : TEXCOORD2; float depth : TEXCOORD3; };
        // the model is mirrored in z (three.js -> Unity), which flips the sense of turns about x
        float3x3 rx(float a) { a = -a; float c = cos(a), s = sin(a); return float3x3(1, 0, 0, 0, c, -s, 0, s, c); }
        V2F vertPed(A v)
        {
            V2F o;
            UNITY_SETUP_INSTANCE_ID(v);
            float4 walk = UNITY_ACCESS_INSTANCED_PROP(Props, _Walk);
            float4 tint = UNITY_ACCESS_INSTANCED_PROP(Props, _Tint);
            float ph = walk.x, w = walk.y, sw = sin(ph);
            float3 p = v.pos.xyz, n = v.n;
            float part = floor(v.part.x + 0.5);
            if (part > 0.5 && part < 4.5)
            {
                bool left = fmod(part, 2.0) > 0.5;
                float s = left ? 1.0 : -1.0;
                float hip = -s * sw * 0.48 * w;
                if (part > 2.5)
                {
                    float knee = max(0.0, sin(ph * s + (left ? -1.1 : 2.04))) * 0.9 * w;
                    float3x3 K = rx(knee); p = mul(K, p - v.piv) + v.piv; n = mul(K, n);
                    float3x3 H = rx(hip); p = mul(H, p - v.piv2) + v.piv2; n = mul(H, n);
                }
                else { float3x3 H = rx(hip); p = mul(H, p - v.piv) + v.piv; n = mul(H, n); }
            }
            else if (part > 4.5 && part < 6.5)
            {
                float s = part < 5.5 ? 1.0 : -1.0;
                float3x3 Am = rx(s * sw * 0.4 * w); p = mul(Am, p - v.piv) + v.piv; n = mul(Am, n);
            }
            o.col = v.col;
            if (v.col.a > 2.5) o.col.rgb = tint.rgb;
            o.w = TransformObjectToWorld(p);
            o.n = TransformObjectToWorldNormal(n);
            o.depth = -TransformWorldToView(o.w).z;
            o.pos = TransformWorldToHClip(o.w);
            return o;
        }
        ENDHLSL
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vertPed
            #pragma fragment frag
            #pragma multi_compile_instancing
            float4 frag(V2F i) : SV_Target
            {
                float3 N = normalize(i.n); float kind = floor(i.col.a + 0.5);
                float3 col;
                if (kind > 3.5) col = i.col.rgb;
                else
                {
                    float3 V = normalize(GetCameraPositionWS() - i.w);
                    float up = N.y * 0.5 + 0.5;
                    float rim = pow(1.0 - max(dot(N, V), 0.0), 3.0);
                    float3 light = float3(0.2, 0.2, 0.32) * (0.5 + up) + float3(0.55, 0.22, 0.5) * (1.0 - up) * 0.6 + float3(0.3, 0.6, 0.75) * rim * 0.8;
                    col = i.col.rgb * light * 1.4;
                    if (kind > 0.5 && kind < 1.5) col += float3(0.25, 0.3, 0.45) * pow(1.0 - max(dot(N, V), 0.0), 2.0) * 0.5;
                }
                float fog = 1.0 - exp(-_CyFogD * _CyFogD * i.depth * i.depth);
                float hz = (1.0 - exp(-i.depth * 0.009)) * 0.6;
                col = lerp(col, _CyHaze, hz);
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
            #pragma vertex vertPed
            #pragma fragment fragD
            #pragma multi_compile_instancing
            half fragD(V2F i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
