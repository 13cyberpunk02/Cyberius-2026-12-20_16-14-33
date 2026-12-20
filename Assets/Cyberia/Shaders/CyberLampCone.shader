// Light cones under the street lamps, with rain glinting inside.
// Mesh: open cone, apex at y = 0, base at y = -5. Per instance (_Data): position xyz, colour index w.
Shader "Cyberia/FX/LampCone"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+4" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One One ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5
            #include "CyberFX.hlsl"
            struct A { float3 pos : POSITION; float3 n : NORMAL; uint iid : SV_InstanceID; };
            struct V2F { float4 pos : SV_POSITION; float3 w : TEXCOORD0; float3 n : TEXCOORD1; float3 c : TEXCOORD2; float h : TEXCOORD3; float depth : TEXCOORD4; };
            float3 lampCol(float k) { return k < 0.5 ? float3(0.243, 0.949, 1.0) : (k < 1.5 ? float3(1.0, 0.243, 0.647) : float3(1.0, 0.769, 0.42)); }
            V2F vert(A v)
            {
                V2F o;
                float4 d = _Data[v.iid];
                float3 w = v.pos + d.xyz;
                o.w = w; o.n = v.n;
                o.h = saturate(-v.pos.y / 5.0);
                o.c = lampCol(d.w);
                o.depth = -CyWorldToView(w).z;
                o.pos = TransformWorldToHClip(w);
                return o;
            }
            float h1(float2 p) { return frac(sin(dot(floor(p), float2(12.9898, 78.233))) * 43758.5453); }
            float4 frag(V2F i) : SV_Target
            {
                float3 V = normalize(CyCamPos() - i.w);
                float edge = pow(abs(dot(normalize(i.n), V)), 2.0);
                float a = edge * smoothstep(0.0, 0.15, i.h) * (1.0 - i.h) * (1.0 - i.h) * 0.075;
                float2 g = float2((i.w.x - i.w.z) * 9.0, i.w.y * 1.6 + _Time.y * 14.0);
                float glint = step(0.93, h1(g)) * smoothstep(0.0, 0.25, frac(g.y)) * (1.0 - smoothstep(25.0, 60.0, i.depth));
                a += glint * edge * 0.25 * (1.0 - i.h * 0.5);
                a *= exp(-_CyFogD * _CyFogD * i.depth * i.depth * 0.6) * smoothstep(3.0, 11.0, i.depth);
                return float4(i.c * a, 1.0);
            }
            ENDHLSL
        }
    }
}
