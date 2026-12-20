// Neon haze (big soft glows hanging in the street canyons) and steam rising from street vents.
// Pass 0 haze: _Data = position xyz + size w, _Data2 = colour.  Pass 1 steam: _Data = (vent x, vent z, phase, seed).
Shader "Cyberia/FX/Haze"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+3" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Haze"
            Tags { "LightMode"="UniversalForward" }
            Blend One One ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5
            #include "CyberFX.hlsl"
            struct V2F { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 c : TEXCOORD1; float f : TEXCOORD2; };
            V2F vert(uint vid : SV_VertexID, uint iid : SV_InstanceID)
            {
                V2F o;
                float2 corner = kQuadMid[vid];
                float4 p = _Data[iid];
                float t = _Time.y;
                float3 mv = CyWorldToView(p.xyz + float3(sin(t * 0.05 + p.x) * 2.0, 0, -cos(t * 0.04 - p.z) * 2.0));
                mv.xy += corner * p.w;
                o.uv = corner * 2.0; o.c = _Data2[iid].rgb;
                o.f = smoothstep(4.0, 18.0, -mv.z);
                o.pos = CyViewToClip(mv);
                return o;
            }
            float4 frag(V2F i) : SV_Target
            {
                float d = dot(i.uv, i.uv);
                return float4(i.c * exp(-d * 3.0) * 0.07 * i.f, 1.0);
            }
            ENDHLSL
        }
    }
}
