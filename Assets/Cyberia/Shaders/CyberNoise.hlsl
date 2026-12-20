#ifndef CYBER_NOISE_INCLUDED
#define CYBER_NOISE_INCLUDED
// 3D value noise and fbm (NOISE block of world.ts)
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
    [unroll] for (int i = 0; i < 6; i++) { s += a * vnoise(p); p = p * 2.03 + float3(1.7, 9.2, 3.4); a *= .5; }
    return s;
}
#endif
