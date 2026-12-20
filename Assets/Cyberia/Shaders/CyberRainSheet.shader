// Rain curtains: tall veils between the towers that make the downpour readable at any distance.
// _Data: (x, z, width, unused) in Unity space.
Shader "Cyberia/FX/RainSheet"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+5" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One One ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5
            #include "CyberFX.hlsl"
            struct V2F { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float2 q : TEXCOORD1; float a : TEXCOORD2; float y : TEXCOORD3; float depth : TEXCOORD4; };
            V2F vert(uint vid : SV_VertexID, uint iid : SV_InstanceID)
            {
                V2F o;
                float2 corner = kQuadUp[vid];
                float4 c4 = _Data[iid];
                float3 c = float3(c4.x, 0, c4.y);
                float3 toCam = CyCamPos() - c; toCam.y = 0;
                float3 sx = normalize(float3(-toCam.z, 0, toCam.x) + 1e-4);
                const float H = 230.0;
                float3 w = c + sx * corner.x * c4.z + float3(0, corner.y * H, 0);
                w.x += corner.y * H * 0.09; w.z -= corner.y * H * 0.04;
                o.uv = corner + float2(0.5, 0);
                o.q = float2(corner.x * c4.z, corner.y * H);
                o.a = smoothstep(35.0, 90.0, length(CyCamPos() - w));
                o.y = w.y;
                o.depth = -CyWorldToView(w).z;
                o.pos = TransformWorldToHClip(w);
                return o;
            }
            float h1(float n) { return frac(sin(n * 12.9898) * 43758.5453); }
            float4 frag(V2F i) : SV_Target
            {
                float2 q = float2(i.q.x / 0.9, i.q.y / 14.0 + _Time.y * 1.9);
                float id = floor(q.x), r = h1(id);
                float fx = abs(frac(q.x) - 0.5) * 2.0;
                float fy = frac(q.y + r * 7.0);
                float streak = (1.0 - smoothstep(0.2, 1.0, fx)) * smoothstep(0.0, 0.5, fy) * (1.0 - smoothstep(0.6, 1.0, fy)) * (0.4 + 0.6 * r);
                float lod = smoothstep(0.25, 0.7, fwidth(q.x));
                float v = lerp(streak, 0.22, lod);
                float edge = smoothstep(0.0, 0.25, i.uv.x) * smoothstep(1.0, 0.75, i.uv.x) * smoothstep(0.0, 6.0, i.y) * (1.0 - smoothstep(110.0, 200.0, i.y));
                float glow = 0.35 + 1.1 * exp(-i.y / 40.0);
                float fog = 1.0 - exp(-_CyFogD * _CyFogD * i.depth * i.depth);
                float a = v * edge * glow * i.a * 0.11 * (1.0 - fog * 0.7);
                return float4(float3(0.604, 0.659, 0.878) * a, 1.0); // 0x9aa8e0
            }
            ENDHLSL
        }
    }
}
