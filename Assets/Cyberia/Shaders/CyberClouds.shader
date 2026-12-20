// Cloud deck at y = 178 lit by the city from below, with the searchlight spots projecting
// two city emblems (the eye and the ringed planet). Port of buildCloudsAndBeams() cloud material.
Shader "Cyberia/Clouds"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+2" "RenderPipeline"="UniversalPipeline" }
        HLSLINCLUDE
        #include "CyberCommon.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float _Pad;
        CBUFFER_END
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5
            #include "CyberNoise.hlsl"
            float4 _Spots[8];     // xy = spot centre (Unity xz), z = emblem kind
            float4 _SpotCols[8];
            struct A { float4 pos : POSITION; };
            struct V2F { float4 pos : SV_POSITION; float3 w : TEXCOORD0; };
            V2F vert(A v) { V2F o; o.w = TransformObjectToWorld(v.pos.xyz); o.pos = TransformWorldToHClip(o.w); return o; }
            float aas(float e, float x, float w) { return smoothstep(e - w, e + w, x); }
            float emblem(float2 r, float kind, float w)
            {
                if (kind < 0.5)
                {
                    float lens = aas(0.0, 0.36 * (1.0 - r.x * r.x / 0.5) - abs(r.y), w) * aas(0.0, 0.7 - abs(r.x), w);
                    float iris = 1.0 - aas(0.21, length(r), w);
                    float pupil = 1.0 - aas(0.085, length(r), w);
                    return saturate(lens - iris + pupil);
                }
                float planet = 1.0 - aas(0.3, length(r), w);
                float2 e = float2(r.x, (r.y + r.x * 0.28) * 3.0);
                float ring = 1.0 - aas(0.075, abs(length(e) - 0.66), w * 3.0);
                float front = step(0.0, r.y + r.x * 0.28);
                return saturate(planet * (1.0 - ring * front) + ring * (1.0 - planet * (1.0 - front)));
            }
            float4 frag(V2F i) : SV_Target
            {
                float time = _Time.y;
                float2 p = i.w.xz;
                float px = length(fwidth(p));
                float3 s = float3(p * 0.0042 + float2(time * 0.006, time * 0.003), time * 0.008);
                float n = fbm(s);
                float n2 = fbm(float3(p * 0.011 - time * 0.004, 3.0));
                float dens = smoothstep(0.5, 0.74, n * 0.72 + n2 * 0.38);
                float city = exp(-length(p) / 340.0);
                float3 col = (float3(0.06, 0.06, 0.12) + float3(0.42, 0.12, 0.36) * city * 0.8 + float3(0.04, 0.2, 0.26) * city * n) * (0.65 + 0.7 * n2);
                float alpha = dens * 0.9;
                float3 spot = 0; float spotA = 0;
                [unroll] for (int k = 0; k < 8; k++)
                {
                    float2 r = (p - _Spots[k].xy) / 24.0;
                    // emblems are drawn in three.js space (z mirrored)
                    r.y = -r.y;
                    float rr = length(r);
                    if (rr > 1.6) continue;
                    float w = length(fwidth(r)) * 0.8 + 0.004;
                    float disk = 1.0 - aas(0.92, rr, w * 2.0);
                    float glow = exp(-rr * rr * 1.6) * 0.3;
                    float lit = disk * (1.0 - emblem(r, _Spots[k].z, w) * 0.92) + glow;
                    spot += _SpotCols[k].rgb * lit;
                    spotA = max(spotA, disk * 0.5 + glow);
                }
                col += spot * (0.8 + 1.1 * dens);
                alpha = max(alpha, spotA * (0.35 + 0.5 * dens));
                float hd = length(i.w.xz - GetCameraPositionWS().xz);
                alpha *= (1.0 - smoothstep(550.0, 1300.0, hd)) * (1.0 - smoothstep(4.0, 14.0, px));
                col = lerp(col, _CyFog, smoothstep(300.0, 1200.0, hd) * 0.6);
                return float4(col, saturate(alpha));
            }
            ENDHLSL
        }
    }
}
