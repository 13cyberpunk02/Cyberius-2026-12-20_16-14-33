// Wet streets: asphalt, sidewalks, curb neon, markings, crossings, lamp pools, puddles and
// planar neon reflections with rain ripples. Port of the ground ShaderMaterial in world.ts.
// The city grid is 45 m; world.ts coordinates are (x, -z) of Unity's.
Shader "Cyberia/Ground"
{
    Properties { }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry-10" }
        HLSLINCLUDE
        #include "CyberCommon.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float _Pad;
        CBUFFER_END
        ENDHLSL
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            TEXTURE2D(_CyReflTex); SAMPLER(sampler_CyReflTex);
            float4x4 _CyReflVP;
            float _CyReflOn;

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float4 refl : TEXCOORD1; float depth : TEXCOORD2; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                o.positionWS = ws;
                o.positionCS = TransformWorldToHClip(ws);
                o.refl = mul(_CyReflVP, float4(ws, 1.0));
                o.depth = -TransformWorldToView(ws).z;
                return o;
            }

            float band(float x, float a, float b, float h) { return saturate((min(b, x + h) - max(a, x - h)) / (2.0 * h)); }
            float3 lampCol(float k) { float m = fmod(k, 3.0); return m < 0.5 ? float3(0.24, 0.95, 1.0) : (m < 1.5 ? float3(1.0, 0.24, 0.65) : float3(1.0, 0.77, 0.42)); }

            float4 frag(Varyings i) : SV_Target
            {
                float2 p = float2(i.positionWS.x, -i.positionWS.z);
                float2 cell = floor(p / 45.0 + 0.5);
                float2 q = p - 45.0 * cell; float2 aq = abs(q);
                float2 fw = fwidth(p); float h = max(max(fw.x, fw.y), 1e-3) * 0.5;
                float far = smoothstep(0.04, 0.3, h);
                const float ROAD = 3.0; const float WALK = 4.6;
                float rA = band(aq.x, -1.0, ROAD, h), rB = band(aq.y, -1.0, ROAD, h);
                float road = max(rA, rB);
                float walk = max(band(aq.x, ROAD, WALK, h), band(aq.y, ROAD, WALK, h)) * (1.0 - road);
                float3 col = float3(0.012, 0.008, 0.022);
                col = lerp(col, float3(0.022, 0.02, 0.034), road);
                float2 tg = abs(frac(p / 1.5) - 0.5);
                float tile = lerp(smoothstep(0.44, 0.5, max(tg.x, tg.y)), 0.15, far);
                col = lerp(col, float3(0.05, 0.042, 0.07) - tile * 0.02, walk);
                float curb = max(band(aq.x, ROAD - 0.07, ROAD + 0.07, h) * (1.0 - rB), band(aq.y, ROAD - 0.07, ROAD + 0.07, h) * (1.0 - rA));
                col += float3(0.3, 0.95, 0.9) * curb * (0.35 + _CyBass * 0.4);
                float onlyA = rA * (1.0 - band(aq.y, -1.0, WALK, h));
                float onlyB = rB * (1.0 - band(aq.x, -1.0, WALK, h));
                float mark = band(aq.x, -1.0, 0.08, h) * lerp(step(0.5, frac(p.y / 5.0)), 0.5, far) * onlyA
                           + band(aq.y, -1.0, 0.08, h) * lerp(step(0.5, frac(p.x / 5.0)), 0.5, far) * onlyB;
                mark += rA * band(aq.y, ROAD + 0.15, WALK - 0.1, h) * lerp(step(0.5, frac(q.x / 0.8)), 0.5, far);
                mark += rB * band(aq.x, ROAD + 0.15, WALK - 0.1, h) * lerp(step(0.5, frac(q.y / 0.8)), 0.5, far);
                col += float3(0.62, 0.64, 0.74) * saturate(mark) * 0.22;
                float idA = floor((p.y - 7.5) / 15.0 + 0.5), idB = floor((p.x - 7.5) / 15.0 + 0.5);
                float alA = p.y - (idA * 15.0 + 7.5), alB = p.x - (idB * 15.0 + 7.5);
                float poolA = exp(-((aq.x - 2.7) * (aq.x - 2.7) + alA * alA) / 6.0);
                float poolB = exp(-((aq.y - 2.7) * (aq.y - 2.7) + alB * alB) / 6.0);
                float3 lightC = lampCol(abs(cell.x * 7.0 + idA * 3.0 + (q.x > 0.0 ? 1.0 : 0.0))) * poolA
                              + lampCol(abs(cell.y * 5.0 + idB * 2.0 + (q.y > 0.0 ? 1.0 : 0.0) + 1.0)) * poolB;
                float pud = lerp(smoothstep(0.5, 0.68, CyNoise(p * 0.16) * 0.7 + CyNoise(p * 0.55) * 0.3), 0.3, smoothstep(0.3, 1.5, h));
                float wetArea = road + walk;
                col += lightC * (0.16 + pud * 0.3) * (wetArea + 0.25);

                float3 refl = 0;
                if (_CyReflOn > 0.5)
                {
                    float2 rip = float2(CyNoise(p * 2.3 + float2(0.0, _Time.y * 1.7)), CyNoise(p * 2.1 + float2(_Time.y * 1.5, 0.0))) - 0.5;
                    rip *= lerp(1.0, 0.25, far);
                    float4 pr = i.refl;
                    pr.xy += rip * lerp(0.016, 0.005, pud) * pr.w * 2.0;
                    float st = lerp(0.009, 0.002, pud) * pr.w * 2.0;
                    [unroll] for (int k = -3; k <= 3; k++)
                    {
                        float4 qq = pr; qq.y += k * st;
                        // _CyReflVP uses the GL-style projection; Unity stores camera RTs the same way
                        float2 ruv = qq.xy / qq.w * 0.5 + 0.5;
                        refl += SAMPLE_TEXTURE2D_LOD(_CyReflTex, sampler_CyReflTex, ruv, 0).rgb;
                    }
                    refl /= 7.0;
                }
                float3 V = normalize(GetCameraPositionWS() - i.positionWS);
                float fres = 0.18 + 0.82 * pow(1.0 - saturate(V.y), 3.0);
                float rk = saturate(wetArea) * lerp(0.42, 1.0, pud) * fres;
                col = col * (1.0 - rk * 0.5) + refl * rk * 1.1;
                float f = 1.0 - exp(-_CyFogD * _CyFogD * i.depth * i.depth);
                float hz = (1.0 - exp(-i.depth * 0.009)) * 0.72;
                col = lerp(col, _CyHaze, hz);
                return CyOut(lerp(col, _CyFog, f));
            }
            ENDHLSL
        }
    }
}
