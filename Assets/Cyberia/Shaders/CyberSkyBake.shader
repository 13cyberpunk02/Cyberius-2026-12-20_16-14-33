// Hubble-style deep field (galactic band, nebulae, three star layers, bright stars with spikes, low rain haze).
// Used once by the editor to bake an equirectangular image that becomes the sky cubemap. Port of buildSky().
Shader "Hidden/Cyberia/SkyBake"
{
    Properties { }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 4.5
            #include "UnityCG.cginc"

            float3 _CyFogBake;
            float4 _Stars[18];

            float h13(float3 p) { p = frac(p * .1031); p += dot(p, p.zyx + 31.32); return frac((p.x + p.y) * p.z); }
            float3 h33(float3 p) { p = frac(p * float3(.1031, .1030, .0973)); p += dot(p, p.yxz + 33.33); return frac((p.xxy + p.yxx) * p.zyx); }
            float vnoise(float3 p)
            {
                float3 i = floor(p), f = frac(p); f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(h13(i), h13(i + float3(1, 0, 0)), f.x), lerp(h13(i + float3(0, 1, 0)), h13(i + float3(1, 1, 0)), f.x), f.y),
                            lerp(lerp(h13(i + float3(0, 0, 1)), h13(i + float3(1, 0, 1)), f.x), lerp(h13(i + float3(0, 1, 1)), h13(i + float3(1, 1, 1)), f.x), f.y), f.z);
            }
            float fbm(float3 p)
            {
                float a = .5, s = 0.0;
                for (int i = 0; i < 6; i++) { s += a * vnoise(p); p = p * 2.03 + float3(1.7, 9.2, 3.4); a *= .5; }
                return s;
            }
            float starLayer(float3 d, float s, float thr)
            {
                float3 p = d * s; float3 c = floor(p); float3 r = h33(c + 17.0);
                if (r.x < thr) return 0.0;
                float3 sp = normalize(c + 0.15 + 0.7 * h33(c + 3.1));
                float dist = length(cross(sp, d)) * s;
                float pr = 0.0011 * s;
                return exp(-dist * dist / (pr * pr)) * (0.06 + pow(r.y, 6.0) * 1.3);
            }

            float4 frag(v2f_img i) : SV_Target
            {
                float lon = (i.uv.x - 0.5) * 6.28318530718, lat = (i.uv.y - 0.5) * 3.14159265359;
                float3 d = float3(cos(lat) * sin(lon), sin(lat), cos(lat) * cos(lon));
                float3 col = float3(0.004, 0.005, 0.016);
                float3 bn = normalize(float3(0.35, 0.6, 0.72)); float bd = dot(d, bn);
                float band = exp(-bd * bd * 14.0);
                col += float3(0.13, 0.12, 0.2) * band * (0.3 + fbm(d * 6.0 + 2.0) * 0.9);
                float reg = smoothstep(0.45, 0.97, dot(d, normalize(float3(-0.5, 0.42, -0.78))))
                          + 0.8 * smoothstep(0.62, 0.97, dot(d, normalize(float3(0.62, 0.5, -0.55))))
                          + 0.7 * smoothstep(0.66, 0.97, dot(d, normalize(float3(-0.85, 0.35, 0.35))))
                          + 0.5 * smoothstep(0.7, 0.97, dot(d, normalize(float3(0.3, 0.55, 0.8))));
                float3 q = d * 2.6;
                float3 w = float3(fbm(q + float3(1.7, 9.2, 3.1)), fbm(q + float3(8.3, 2.8, 5.5)), fbm(q + float3(4.1, 6.6, 1.2)));
                float n1 = fbm(q + w * 2.4);
                float n2 = fbm(q * 1.9 - w * 1.6 + 4.0);
                float n3 = fbm(q * 4.5 + w * 3.0 + 9.0);
                float3 teal = float3(0.04, 0.30, 0.42), pink = float3(0.70, 0.15, 0.42), gold = float3(0.92, 0.56, 0.22);
                float3 neb = teal * smoothstep(0.32, 0.85, n1) * 1.05
                           + pink * pow(smoothstep(0.38, 0.9, n2), 1.4) * 1.15
                           + gold * pow(smoothstep(0.5, 0.9, n1 * n2 * 1.9), 2.0) * 1.05;
                float dust = smoothstep(0.5, 0.74, n3);
                neb *= lerp(1.0, 0.1, dust);
                neb = neb / (1.0 + neb * 1.3);
                col = col * lerp(1.0, 0.35, dust * min(reg, 1.0)) + neb * reg;
                float st = starLayer(d, 90.0, 0.9) + starLayer(d, 180.0, 0.955) + starLayer(d, 300.0, 0.975);
                float3 sc = lerp(float3(0.7, 0.8, 1.0), float3(1.0, 0.86, 0.68), h13(floor(d * 160.0)));
                col += sc * st * (1.0 + reg * 0.6);
                for (int k = 0; k < 18; k++)
                {
                    float3 s = _Stars[k].xyz;
                    if (dot(d, s) < 0.985) continue;
                    float3 T = normalize(cross(s, float3(0.0, 1.0, 0.001))); float3 B = cross(T, s);
                    float2 l = float2(dot(d, T), dot(d, B)); float r = length(l);
                    float core = exp(-r * r / (0.0021 * 0.0021));
                    float halo = exp(-r / 0.007) * 0.22;
                    float sp = exp(-abs(l.x) / 0.0006) * exp(-abs(l.y) / 0.022) + exp(-abs(l.y) / 0.0006) * exp(-abs(l.x) / 0.022);
                    float3 c = lerp(float3(0.72, 0.84, 1.0), float3(1.0, 0.84, 0.62), frac(k * 0.37));
                    col += c * (core * 1.3 + halo + sp * 0.5);
                }
                float h = d.y;
                float2 cp = d.xz / (max(h, 0.0) + 0.12);
                float m1 = fbm(float3(cp * 0.9, 1.3)), m2 = fbm(float3(cp * 2.7 + m1 * 1.5, 4.1));
                float wisp = smoothstep(0.45, 0.85, m1 * 0.7 + m2 * 0.4) * (1.0 - smoothstep(0.04, 0.3, h));
                col = lerp(col, float3(0.1, 0.08, 0.18) + float3(0.2, 0.05, 0.18) * m2, wisp * 0.6);
                col += float3(0.5, 0.08, 0.35) * exp(-max(h, 0.0) * 9.0) * 0.4 + float3(0.03, 0.14, 0.2) * exp(-max(h, 0.0) * 4.0) * 0.35;
                col = lerp(_CyFogBake, col, smoothstep(-0.03, 0.12, h));
                return float4(col, 1.0);
            }
            ENDCG
        }
    }
}
