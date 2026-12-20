// Hologram fauna (whale sharks, koi): the body bends in a travelling wave, more towards the tail,
// drawn additively with a rim glow, scanlines and a light sweep. Port of buildKoi() holo().
// _Part: 0 skin, 1 fins, 2 glowing details (gills, eyes), 3 ridges and lips.
Shader "Cyberia/Fish"
{
    Properties
    {
        _MainTex ("Pattern", 2D) = "grey" {}
        _HasMap ("Has Map", Float) = 0
        _ColA ("Nose Colour", Color) = (1,1,1,1)
        _ColB ("Tail Colour", Color) = (1,1,1,1)
        _Part ("Part", Float) = 0
        _Len ("Body Length (model)", Float) = 1
        _Z0 ("Tail Z (model)", Float) = 0
        _Ph ("Phase", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+7" }
        HLSLINCLUDE
        #include "CyberCommon.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _MainTex_ST;
        float4 _ColA, _ColB;
        float _HasMap, _Part, _Len, _Z0, _Ph;
        CBUFFER_END
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One One ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            struct A { float4 pos : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; };
            struct V2F { float4 pos : SV_POSITION; float3 n : TEXCOORD0; float3 v : TEXCOORD1; float2 uv : TEXCOORD2; float u : TEXCOORD3; float3 p : TEXCOORD4; float depth : TEXCOORD5; };
            V2F vert(A v)
            {
                V2F o;
                float3 p = v.pos.xyz;
                float t = _Time.y;
                float u = saturate((p.z - _Z0) / _Len);
                float k = pow(1.0 - u, 1.6);
                float wave = sin(u * 5.2 - t * 1.7 + _Ph);
                p.x += wave * k * abs(_Len) * 0.11;
                float3 n = v.n; n.x -= cos(u * 5.2 - t * 1.7 + _Ph) * k * 0.5 * n.z;
                o.u = u; o.p = v.pos.xyz; o.uv = v.uv;
                float3 w = TransformObjectToWorld(p);
                o.n = TransformObjectToWorldNormal(n);
                o.v = GetCameraPositionWS() - w;
                o.depth = -TransformWorldToView(w).z;
                o.pos = TransformWorldToHClip(w);
                return o;
            }
            float4 frag(V2F i) : SV_Target
            {
                float t = _Time.y;
                float fr = pow(1.0 - abs(dot(normalize(i.n), normalize(i.v))), 2.0);
                float3 c = lerp(_ColB.rgb, _ColA.rgb, smoothstep(0.1, 0.9, i.u));
                float pat = 0.5;
                if (_HasMap > 0.5) pat = dot(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).rgb, float3(0.3, 0.59, 0.11));
                float scan = 0.75 + 0.25 * sin(i.p.y * 9.0 - t * 3.0);
                float sx = (frac(i.u * 0.8 - t * 0.12) - 0.5) * 9.0;
                float sweep = exp(-sx * sx);
                float3 col;
                if (_Part < 0.5) col = c * (0.04 + fr * 0.85) + c * smoothstep(0.3, 0.95, pat) * 0.16 + lerp(c, 1.0, 0.4) * smoothstep(0.85, 1.0, pat) * 0.07;
                else if (_Part < 1.5) col = c * (0.04 + 0.16 * pat + fr * 0.35);
                else if (_Part < 2.5) col = lerp(c, 1.0, 0.6) * 1.2;
                else col = c * 0.35;
                col *= scan * (1.0 + sweep * 0.5 + _CyBass * 0.4);
                float fog = 1.0 - exp(-_CyFogD * _CyFogD * i.depth * i.depth * 0.5);
                return float4(col * (1.0 - fog), 1.0);
            }
            ENDHLSL
        }
    }
}
