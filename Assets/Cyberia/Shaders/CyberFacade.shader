// Facade shader (facade_glass/concrete/ribbon/brick/panel): procedural windows with interior mapping,
// ground-floor shops, wall panels, rain streaks, neon spill and circuit traces. Port of buildGLBCity() frag.
Shader "Cyberia/Facade"
{
    Properties
    {
        _Type ("Facade Type (0 glass,1 concrete,2 ribbon,3 brick,4 panel)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "CyberCommon.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float _Type;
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

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                float2 uv2        : TEXCOORD1;  // x = face id
                float2 uv4        : TEXCOORD3;  // x = model height (BMETA.h)
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float4 info       : TEXCOORD2;  // x acc, y sid, z top, w face
                float2 uvDepth    : TEXCOORD3;  // x = u, y = view depth
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                o.positionWS = ws;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.positionCS = TransformWorldToHClip(ws);
                float sid, acc; CyBuildingInfo(sid, acc);
                o.info = float4(acc, sid, v.uv4.x * CyScaleY(), v.uv2.x);
                o.uvDepth = float2(v.uv.x, -TransformWorldToView(ws).z);
                return o;
            }

            // interior mapping: a fake room behind each window
            float3 room(float2 p, float3 d, float3 L, float s)
            {
                float3 tt;
                tt.x = (d.x > 0.0 ? 1.0 - p.x : -p.x) / (abs(d.x) < 1e-4 ? 1e-4 : d.x);
                tt.y = (d.y > 0.0 ? 1.0 - p.y : -p.y) / (abs(d.y) < 1e-4 ? 1e-4 : d.y);
                tt.z = -1.0 / min(d.z, -1e-4);
                float t = min(min(tt.x, tt.y), tt.z);
                float3 h = float3(p, 0.0) + d * t;
                float depth = saturate(-h.z);
                float3 c;
                if (t == tt.z)
                {
                    c = L * 0.5;
                    float fx = frac(s * 7.31) * 0.55;
                    c *= 1.0 - 0.75 * step(h.y, 0.3 + frac(s * 3.7) * 0.15) * step(fx, h.x) * step(h.x, fx + 0.38);
                    c += L * 0.25 * step(0.6, frac(s * 11.0)) * step(0.45, h.y) * step(h.y, 0.75) * step(0.15, h.x) * step(h.x, 0.4);
                }
                else if (t == tt.x) c = L * 0.34 * (1.0 - depth * 0.4);
                else if (d.y < 0.0) c = L * 0.18 * (1.0 - depth * 0.5);
                else
                {
                    c = L * 0.62;
                    c += L * 1.4 * smoothstep(0.22, 0.0, length(float2(h.x - 0.5, (h.z + 0.5) * 1.6)));
                }
                return c * (1.0 - depth * 0.35);
            }

            float4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float type = _Type;
                float vBase = 0.0;
                float vTop = i.info.z;
                float sid = floor(i.info.y + 0.5);
                float2 bid = float2(sid, floor(sid / 7.0));
                float3 acc = CyAccent(floor(i.info.x + 0.5));
                float seed = frac(sid * 0.618034);
                float3 N = normalize(i.normalWS);
                float3 V = normalize(GetCameraPositionWS() - i.positionWS);
                float vdist = i.uvDepth.y;
                float3 col;
                bool side = abs(N.y) < 0.5;
                if (side)
                {
                    // Unity is left-handed: cross(N, up) keeps the tangent running along +u like in three.js
                    float3 T = normalize(cross(N, float3(0, 1, 0)));
                    float u = i.uvDepth.x;
                    float y = i.positionWS.y;
                    float2 cs; float4 gr; float3 alb; float litTh;
                    if (type < 0.5)      { cs = float2(1.5, 3.6); gr = float4(0.04, 0.96, 0.18, 0.97); alb = float3(0.04, 0.05, 0.056); litTh = 0.74; }
                    else if (type < 1.5) { cs = float2(1.8, 3.4); gr = float4(0.24, 0.76, 0.3, 0.8);   alb = float3(0.1, 0.115, 0.12);   litTh = 0.8; }
                    else if (type < 2.5) { cs = float2(1.3, 3.6); gr = float4(0.0, 1.0, 0.42, 0.66);   alb = float3(0.07, 0.085, 0.09);  litTh = 0.48; }
                    else if (type < 3.5) { cs = float2(1.9, 3.2); gr = float4(0.28, 0.72, 0.26, 0.78); alb = float3(0.12, 0.08, 0.07);   litTh = 0.76; }
                    else                 { cs = float2(3.0, 3.6); gr = float4(0.06, 0.94, 0.4, 0.62);  alb = float3(0.05, 0.055, 0.068); litTh = 0.62; }
                    float2 g = float2(u, y) / cs;
                    float2 cell = floor(g), f = frac(g);
                    float2 fw = fwidth(g);
                    float far = smoothstep(0.05, 0.26, max(fw.x, fw.y));
                    float2 e = fw * 0.8 + 0.001;
                    float win = smoothstep(gr.x - e.x, gr.x + e.x, f.x) * (1.0 - smoothstep(gr.y - e.x, gr.y + e.x, f.x))
                              * smoothstep(gr.z - e.y, gr.z + e.y, f.y) * (1.0 - smoothstep(gr.w - e.y, gr.w + e.y, f.y));
                    bool shopRow = vBase < 0.5 && y < 3.2;
                    if (shopRow)
                    {
                        g = float2(u / 3.2, y / 3.2); cell = floor(g); f = frac(g); fw = fwidth(g); e = fw * 0.8 + 0.001;
                        win = smoothstep(0.06 - e.x, 0.06 + e.x, f.x) * (1.0 - smoothstep(0.94 - e.x, 0.94 + e.x, f.x))
                            * smoothstep(0.05 - e.y, 0.05 + e.y, f.y) * (1.0 - smoothstep(0.82 - e.y, 0.82 + e.y, f.y));
                    }
                    float faceId = floor(i.info.w + 0.5);
                    float2 hcell = (type > 1.5 && type < 2.5 && !shopRow) ? float2(floor(u / 10.4) * 8.0, cell.y) : cell;
                    float hc = CyHash(hcell + bid * float2(37.0, 91.0) + faceId * 13.0 + 500.0);
                    float lit = shopRow ? step(0.2, hc) : step(litTh, hc);
                    float3 warm = float3(1.0, 0.74, 0.48), cool = float3(0.72, 0.9, 1.0);
                    float pick = frac(hc * 7.77);
                    float3 L = (shopRow ? pick < 0.45 : pick < 0.12) ? acc * 0.9 : (pick < 0.62 ? warm : cool);
                    L *= (shopRow ? 0.95 : 0.75 + frac(hc * 3.3) * 0.6) * lit;

                    bool brick = type > 2.5 && type < 3.5;
                    float2 pg = float2(u / (brick ? 0.45 : 2.4), y / (brick ? 0.22 : 3.4));
                    float pv = CyHash(floor(pg) + bid * 3.1);
                    float fB = smoothstep(0.25, 0.8, max(fwidth(pg.x), fwidth(pg.y)));
                    alb *= lerp(0.82 + 0.36 * pv, 1.0, max(far, fB));
                    float su = u * 1.6 + seed * 40.0;
                    float fS = smoothstep(0.25, 0.8, fwidth(su));
                    float streak = CyNoise(float2(su, y * 0.07));
                    alb *= lerp(lerp(0.5, 1.0, smoothstep(0.15, 0.75, streak)), 0.8, fS);
                    float seam = 1.0 - smoothstep(0.0, fw.y * 1.5 + 0.004, min(f.y, 1.0 - f.y));
                    alb *= 1.0 - seam * 0.35 * (1.0 - far);

                    float spU = u * 0.18 + seed * 17.0;
                    float spill = lerp(smoothstep(0.35, 0.75, CyNoise(float2(spU, 0.5))), 0.35, smoothstep(0.25, 0.8, fwidth(spU)));
                    float3 light = float3(0.11, 0.11, 0.19) + float3(0.36, 0.13, 0.32) * exp(-y / 30.0) + acc * 1.3 * exp(-y / 9.0) * spill;
                    light += float3(0.12, 0.2, 0.32) * max(dot(N, normalize(float3(0.55, 0.3, -0.78))), 0.0)
                           + float3(0.18, 0.05, 0.15) * max(dot(N, normalize(float3(-0.7, 0.1, 0.5))), 0.0);
                    float crown = exp(-max(vTop - y, 0.0) / 4.0) * step(0.5, frac(seed * 5.0)) * step(24.0, vTop);
                    light += acc * 0.9 * crown;
                    float3 wall = alb * light;

                    float trace = 0.0;
                    if (frac(seed * 3.7) < 0.42 && (type < 2.5 || type > 3.5))
                    {
                        float2 tq = float2(u / 4.2, y / 22.0);
                        float col0 = floor(tq.x), seg0 = floor(tq.y);
                        float on = step(0.62, CyHash(float2(col0, seg0) + bid * 1.7));
                        float lw = fwidth(u) * 0.9 + 0.04;
                        float vline = 1.0 - smoothstep(0.06, 0.06 + lw, abs(frac(tq.x) - 0.5) * 4.2);
                        float gap = smoothstep(0.0, 0.04, frac(tq.y)) * (1.0 - smoothstep(0.86, 0.9, frac(tq.y)));
                        float jog = step(0.5, CyHash(float2(col0, seg0 + 9.0) + bid));
                        float hy = fwidth(y) * 0.9 + 0.04;
                        float hline = (1.0 - smoothstep(0.06, 0.06 + hy, abs(frac(tq.y) - 0.88) * 22.0)) * step(0.5, frac(tq.x)) * jog;
                        float pad = 1.0 - smoothstep(0.18, 0.18 + lw, length(float2((frac(tq.x) - 0.5) * 4.2, (frac(tq.y) - 0.9) * 22.0)) * 0.5);
                        float x = frac(y / 70.0 - _Time.y * 0.12 + CyHash(float2(col0, 3.0) + bid)) - 0.5;
                        float pulse = exp(-pow(x * 9.0, 2.0));
                        trace = on * saturate(vline * gap + hline + pad * 0.6) * (0.55 + 1.6 * pulse);
                        trace = lerp(trace, on * 0.05, smoothstep(0.08, 0.3, fwidth(tq.x)));
                    }
                    float fres = 0.04 + 0.96 * pow(1.0 - saturate(dot(V, N)), 5.0);
                    float3 R = reflect(-V, N);
                    wall += CyEnvRefl(R) * fres * 0.25;

                    float3 d = float3(dot(-V, T), dot(-V, float3(0, 1, 0)), dot(-V, N));
                    float2 wp = float2((f.x - gr.x) / (gr.y - gr.x), (f.y - gr.z) / (gr.w - gr.z));
                    float roomDepth = shopRow ? 6.0 : 4.0;
                    float2 wsz = shopRow ? float2(3.2 * 0.88, 3.2 * 0.77) : float2(cs.x * (gr.y - gr.x), cs.y * (gr.w - gr.z));
                    float3 rd = float3(d.x / wsz.x, d.y / wsz.y, d.z / roomDepth);
                    float3 inside = room(saturate(wp), rd, L, hc);
                    float bl = step(0.55, frac(hc * 13.1)) * smoothstep(1.0 - frac(hc * 5.3) * 0.7, 1.0 - frac(hc * 5.3) * 0.7 + 0.02, wp.y);
                    inside = lerp(inside, L * 0.42 + 0.01, bl * (shopRow ? 0.0 : 0.9));
                    float gf = 0.06 + 0.94 * pow(1.0 - saturate(dot(V, N)), 4.0);
                    float3 glassTint = type < 0.5 ? float3(0.55, 0.75, 0.85) : float3(0.75, 0.8, 0.85);
                    float3 glass = inside * 0.9 * (1.0 - gf * 0.6) + CyEnvRefl(R) * glassTint * (0.12 + gf * 0.75) + float3(0.004, 0.006, 0.012);
                    float mul = (type < 0.5 || shopRow) ? 1.0 - smoothstep(0.0, fw.x * 1.2 + 0.01, abs(wp.x - 0.5) * (gr.y - gr.x)) : 0.0;
                    glass = lerp(glass, alb * light * 0.6, mul * (1.0 - far));
                    float3 nearCol = lerp(wall, glass, win);
                    float area = (gr.y - gr.x) * (gr.w - gr.z);
                    float3 avgRoom = lerp(warm, cool, 0.45) * 0.42 * (1.0 - litTh) * 1.1;
                    float3 farCol = lerp(alb * light + CyEnvRefl(R) * fres * 0.25, avgRoom + CyEnvRefl(R) * glassTint * 0.25, saturate(area));
                    col = lerp(nearCol, farCol, far);
                    if (type > 3.5)
                    {
                        float sx = 1.0 - smoothstep(0.0, fw.x * 1.2 + 0.006, min(f.x, 1.0 - f.x));
                        float sy = 1.0 - smoothstep(0.0, fw.y * 1.2 + 0.006, min(f.y, 1.0 - f.y));
                        float glowP = step(0.78, CyHash(floor(cell / float2(2.0, 3.0)) + bid * 5.3));
                        col += acc * max(sx, sy) * glowP * 0.55 * (1.0 - far) + acc * glowP * 0.04 * far;
                    }
                    col += lerp(float3(0.25, 1.0, 0.92), acc, step(0.6, frac(seed * 7.1))) * trace * 1.2;
                    if (vBase < 0.5 && type < 3.9)
                    {
                        float hy2 = max(fwidth(y), 1e-4) * 0.5;
                        col += acc * saturate((min(3.32, y + hy2) - max(3.2, y - hy2)) / (2.0 * hy2)) * 0.9;
                    }
                }
                else
                {
                    float3 R = reflect(-V, N);
                    col = float3(0.03, 0.026, 0.04) * (0.8 + 0.4 * CyNoise(i.positionWS.xz * 0.5)) + CyEnvRefl(R) * 0.08;
                    if (type > 3.5) col = float3(0.06, 0.055, 0.065);
                }
                col = CyFogHaze(col, vdist, i.positionWS.y);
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
