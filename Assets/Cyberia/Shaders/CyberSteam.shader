// Neon haze (big soft glows hanging in the street canyons) and steam rising from street vents.
// Pass 0 haze: _Data = position xyz + size w, _Data2 = colour.  Pass 1 steam: _Data = (vent x, vent z, phase, seed).
Shader "Cyberia/FX/Steam"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+3" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Steam"
            Tags { "LightMode"="UniversalForward" }
            Blend One One ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5
            #include "CyberFX.hlsl"
            struct V2F { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float a : TEXCOORD1; };
            V2F vert(uint vid : SV_VertexID, uint iid : SV_InstanceID)
            {
                V2F o;
                float2 corner = kQuadMid[vid];
                float4 s = _Data[iid];
                float ph = frac(s.z + _Time.y * 0.12 + s.w * 0.1);
                float3 c = float3(s.x + sin(ph * 5.0 + s.w * 6.0) * 0.6 + ph * 1.5, 0.3 + ph * 9.0, s.y - cos(ph * 4.0 + s.w * 5.0) * 0.6);
                float3 mv = CyWorldToView(c);
                mv.xy += corner * (1.2 + ph * 5.5);
                o.uv = corner * 2.0;
                o.a = smoothstep(0.0, 0.12, ph) * (1.0 - ph) * smoothstep(3.0, 9.0, -mv.z) * (1.0 - smoothstep(80.0, 160.0, -mv.z));
                o.pos = CyViewToClip(mv);
                return o;
            }
            float4 frag(V2F i) : SV_Target
            {
                float a = exp(-dot(i.uv, i.uv) * 2.6) * i.a * 0.09;
                return float4(float3(0.75, 0.72, 0.95) * a, 1.0);
            }
            ENDHLSL
        }
    }
}
