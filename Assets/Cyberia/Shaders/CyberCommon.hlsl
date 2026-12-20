#ifndef CYBER_COMMON_INCLUDED
#define CYBER_COMMON_INCLUDED

// Shared pieces of the Neo-Eden look, ported from the WebGL engine (world.ts).
// Colours in these shaders are tuned as raw display values (the web version had no colour management),
// so every shader converts its final colour with CyOut() before URP writes it to the sRGB target.

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

// Set by CyberiaAtmosphere (globals, so they don't break the SRP batcher)
float3 _CyFog;      // FOG   0x101a2a
float  _CyFogD;     // FOG_D 0.0052
float3 _CyHaze;     // HAZE  0x2a2c52
float  _CyBass;     // music bass 0..1
TEXTURECUBE(_CySky); SAMPLER(sampler_CySky);

float CyHash(float2 p)
{
    float3 p3 = frac(float3(p.xyx) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return frac((p3.x + p3.y) * p3.z);
}

float CyNoise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(CyHash(i), CyHash(i + float2(1, 0)), f.x),
                lerp(CyHash(i + float2(0, 1)), CyHash(i + float2(1, 1)), f.x), f.y);
}

float3 CyAccent(float k)
{
    return k < 0.5 ? float3(0.24, 0.95, 1.0) : k < 1.5 ? float3(1.0, 0.24, 0.65) : k < 2.5 ? float3(1.0, 0.62, 0.3) : float3(0.6, 0.36, 1.0);
}

// Glass and metal reflect the blurred nebula above the horizon and the lit city below it.
float3 CyEnvRefl(float3 R)
{
    float3 sky = SAMPLE_TEXTURECUBE_LOD(_CySky, sampler_CySky, R, 5.0).rgb;
    float3 city = lerp(float3(0.04, 0.03, 0.07), float3(0.24, 0.08, 0.24), smoothstep(-0.5, 0.0, R.y));
    return lerp(city, sky, smoothstep(-0.02, 0.08, R.y));
}

// Exponential-squared fog plus the low violet haze that hugs the streets.
float3 CyFogHaze(float3 col, float depth, float worldY)
{
    float fog = 1.0 - exp(-_CyFogD * _CyFogD * depth * depth);
    float hz = (1.0 - exp(-depth * 0.009)) * exp(-max(worldY, 0.0) / 48.0) * 0.75;
    col = lerp(col, _CyHaze, hz);
    return lerp(col, _CyFog, fog);
}

float3 CyFogOnly(float3 col, float depth)
{
    float fog = 1.0 - exp(-_CyFogD * _CyFogD * depth * depth);
    return lerp(col, _CyFog, fog);
}

// The whole scene is rendered in raw display values, like the web version (no colour management):
// additive effects and bloom then behave as they did there. Hidden/Cyberia/Grade converts to linear at the very end.
float4 CyOut(float3 col)
{
    return float4(max(col, 0.0), 1.0);
}

// Per-building seed, accent colour and roof height, derived from the object transform
// (the web version passed them as instanced attributes).
void CyBuildingInfo(out float sid, out float acc)
{
    float3 o = UNITY_MATRIX_M._m03_m13_m23;
    float h = CyHash(o.xz * 0.0137 + 0.5);
    sid = floor(h * 997.0) + 1.0;
    acc = floor(CyHash(o.xz * 0.031 + 7.1) * 4.0);
}

float CyScaleY()
{
    return length(float3(UNITY_MATRIX_M._m01, UNITY_MATRIX_M._m11, UNITY_MATRIX_M._m21));
}

#endif
