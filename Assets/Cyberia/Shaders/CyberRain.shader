// Rain streaks in three nested boxes that travel with the camera (near drops, main layer, far layer).
Shader "Cyberia/FX/Rain"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+6" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One One ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5
            #include "CyberFX.hlsl"
            float3 _Box;   // (64, 56, 64)
            float2 _Wind;  // xz wind in Unity space
            struct V2F { float4 pos : SV_POSITION; float a : TEXCOORD0; float2 q : TEXCOORD1; float3 tint : TEXCOORD2; };
            V2F vert(uint vid : SV_VertexID, uint iid : SV_InstanceID)
            {
                V2F o;
                float2 corner = kQuadUp[vid];
                float4 s = _Data[iid];
                float time = _Time.y;
                float layer = step(0.5, s.w), nearL = step(s.w, 0.1);
                float3 box = _Box * lerp(lerp(float3(1, 1, 1), float3(2.6, 2.2, 2.6), layer), float3(0.28, 0.4, 0.28), nearL);
                float r2 = frac(s.w * 7.31), r3 = frac(s.w * 13.7 + s.x * 3.1);
                float sp = 26.0 + r2 * 12.0;
                float3 cam = CyCamPos();
                float3 p = s.xyz * box + float3(_Wind.x, -sp, _Wind.y) * time;
                float3 lo = cam - box * 0.5;
                float3 w = (p - lo) - box * floor((p - lo) / box) + lo;
                float3 dir = normalize(float3(_Wind.x, -sp, _Wind.y));
                float3 toCam = cam - w; float dist = length(toCam);
                float3 side = normalize(cross(dir, toCam / dist));
                float wid = max(0.03, dist * 0.0032) * lerp(1.0, 3.2, nearL);
                float len = lerp(1.3, 3.0, r3) * lerp(1.0, 1.6, layer) * lerp(1.0, 0.7, nearL);
                float3 pos = w + side * corner.x * wid - dir * corner.y * len;
                float a = smoothstep(0.0, 2.0, w.y) * (1.0 - smoothstep(box.x * 0.32, box.x * 0.5, dist)) * smoothstep(0.5, 2.0, dist) * lerp(1.0, 0.75, layer) * lerp(1.0, 0.45, nearL);
                a *= 0.8 + 0.6 * exp(-max(w.y, 0.0) / 34.0);
                o.a = a; o.q = corner;
                float k = frac(s.x * 7.13 + s.z * 3.7);
                o.tint = k < 0.12 ? float3(0.55, 0.95, 1.0) : (k < 0.18 ? float3(1.0, 0.6, 0.85) : float3(0.82, 0.92, 0.96));
                o.pos = TransformWorldToHClip(pos);
                return o;
            }
            float4 frag(V2F i) : SV_Target
            {
                float x = 1.0 - abs(i.q.x) * 2.0;
                float a = i.a * x * (0.2 + 0.8 * i.q.y) * 1.05;
                return float4(i.tint * a, 1.0);
            }
            ENDHLSL
        }
    }
}
