// Splashes: tiny rings that bloom and fade on the wet ground around the camera.
Shader "Cyberia/FX/Splash"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+5" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One One ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5
            #include "CyberFX.hlsl"
            struct V2F { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float ph : TEXCOORD1; float a : TEXCOORD2; };
            V2F vert(uint vid : SV_VertexID, uint iid : SV_InstanceID)
            {
                V2F o;
                float2 corner = kQuadUp[vid];
                float4 s = _Data[iid];
                const float S = 56.0;
                float t = _Time.y * (1.4 + s.w) + s.z * 13.0;
                float ph = frac(t), cyc = floor(t);
                float2 base = frac(s.xy + float2(cyc * 0.618, cyc * 0.382)) * S;
                float3 cam = CyCamPos();
                float2 lo = cam.xz - S * 0.5;
                float2 xz = (base - lo) - S * floor((base - lo) / S) + lo;
                float r = 0.06 + ph * 0.22;
                float3 pos = float3(xz.x + corner.x * r * 2.0, 0.03, xz.y + (corner.y - 0.5) * r * 2.0);
                o.uv = float2(corner.x, corner.y - 0.5) * 2.0; o.ph = ph;
                o.a = (1.0 - smoothstep(14.0, 28.0, distance(xz, cam.xz))) * (1.0 - smoothstep(25.0, 50.0, cam.y));
                o.pos = TransformWorldToHClip(pos);
                return o;
            }
            float4 frag(V2F i) : SV_Target
            {
                float d = length(i.uv);
                float ring = smoothstep(0.62, 0.86, d) * (1.0 - smoothstep(0.86, 1.0, d));
                float a = ring * (1.0 - i.ph) * i.a * 0.5;
                return float4(float3(0.7, 0.8, 1.0) * a, 1.0);
            }
            ENDHLSL
        }
    }
}
