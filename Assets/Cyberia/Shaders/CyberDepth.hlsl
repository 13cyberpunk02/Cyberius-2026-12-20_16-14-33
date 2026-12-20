#ifndef CYBER_DEPTH_INCLUDED
#define CYBER_DEPTH_INCLUDED
// Minimal DepthOnly pass shared by the Cyberia shaders (URP depth prepass / depth texture).
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

struct DepthAttributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
struct DepthVaryings { float4 positionCS : SV_POSITION; UNITY_VERTEX_OUTPUT_STEREO };

DepthVaryings DepthVert(DepthAttributes v)
{
    DepthVaryings o;
    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
    return o;
}

half DepthFrag(DepthVaryings i) : SV_Target { return 0; }
#endif
