#ifndef CYBER_FX_INCLUDED
#define CYBER_FX_INCLUDED
// Procedural instanced quads for the weather effects (buildAtmos() in world.ts).
// Drawn with Graphics.RenderPrimitives: 6 vertices per instance, per-instance data in _Data.
#include "CyberCommon.hlsl"

StructuredBuffer<float4> _Data;   // per instance: seeds or position/size
StructuredBuffer<float4> _Data2;  // optional second stream (colour)

static const float2 kQuadUp[6] = { float2(-.5, 0), float2(.5, 0), float2(.5, 1), float2(-.5, 0), float2(.5, 1), float2(-.5, 1) };
static const float2 kQuadMid[6] = { float2(-.5, -.5), float2(.5, -.5), float2(.5, .5), float2(-.5, -.5), float2(.5, .5), float2(-.5, .5) };

float3 CyCamPos() { return _WorldSpaceCameraPos; }

float4 CyViewToClip(float3 viewPos) { return mul(UNITY_MATRIX_P, float4(viewPos, 1.0)); }

// three.js view space looks down -Z like Unity's view matrix, so camera-facing sprites carry over directly
float3 CyWorldToView(float3 w) { return mul(UNITY_MATRIX_V, float4(w, 1.0)).xyz; }
#endif
