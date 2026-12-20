// Final grade (GradeShader in world.ts): chromatic aberration toward the edges, cool shadows,
// warm highlights, a touch of contrast, rain streaks on the lens and a heavy vignette.
// Runs as a Full Screen Pass after URP post-processing; works in display space like the original.
Shader "Hidden/Cyberia/Grade"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        ZWrite Off Cull Off ZTest Always
        Pass
        {
            Name "Grade"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float _CyRain;

            float h1(float n) { return frac(sin(n * 12.9898) * 43758.5453); }
            float rainLayer(float2 uv, float aspect, float cols, float speed, float len, float seed)
            {
                float2 q = float2((uv.x * aspect + uv.y * 0.09) * cols, uv.y);
                float id = floor(q.x), fx = frac(q.x);
                float r = h1(id + seed);
                float x = abs(fx - 0.5);
                float line_ = 1.0 - smoothstep(0.08, 0.22, x);
                float y = frac(q.y * (1.4 + r) + _Time.y * speed * (0.8 + r * 0.4) + r * 10.0);
                float seg = smoothstep(0.0, 0.05, y) * (1.0 - smoothstep(len * 0.6, len, y));
                return line_ * seg * step(0.55, r);
            }
            // the scene is already in display values (see CyOut); only the output is converted to linear
            float3 toDisplay(float3 c) { return max(c, 0.0); }

            float4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                float aspect = _ScreenParams.x / _ScreenParams.y;
                float2 d = uv - 0.5; float r2 = dot(d, d);
                float ca = 0.011 * r2 + 0.0004;
                float3 c = float3(
                    toDisplay(SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv + d * ca).rgb).r,
                    toDisplay(SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv).rgb).g,
                    toDisplay(SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv - d * ca).rgb).b);
                float l = dot(c, float3(0.3, 0.59, 0.11));
                c = lerp(c, c * float3(0.88, 0.97, 1.15) + float3(0.004, 0.004, 0.016), 1.0 - smoothstep(0.0, 0.3, l));
                c = lerp(c, c * float3(1.05, 0.98, 1.0), smoothstep(0.45, 1.0, l));
                c = max((c - 0.5) * 1.05 + 0.5, 0.0) + float3(0.004, 0.006, 0.012);
                // texcoord.y grows upward here; the web version's vUv did too
                float rn = rainLayer(uv, aspect, 180.0, 1.9, 0.18, 1.0) * 0.5 + rainLayer(uv, aspect, 95.0, 1.3, 0.12, 7.0) * 0.35;
                c += float3(0.75, 0.85, 0.9) * rn * 0.16 * _CyRain;
                c *= lerp(1.0, 0.58, smoothstep(0.12, 0.62, r2 * 2.0));
                return float4(pow(max(c, 0.0), 2.2), 1.0);
            }
            ENDHLSL
        }
    }
}
