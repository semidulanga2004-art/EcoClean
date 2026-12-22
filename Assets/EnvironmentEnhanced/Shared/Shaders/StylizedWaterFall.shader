Shader "EcoClean/Enhanced/Stylized Water Fall"
{
    // Falling sheets of water: bright streaks that run down the flow and break up near the edges and the foot.
    // UV: x across the sheet, y metres along the flow. Vertex colour: R foot, G edge, B random phase.
    Properties
    {
        _Colour ("Water colour", Color) = (0.62, 0.88, 0.96, 1)
        _Bright ("Streak colour", Color) = (0.97, 1, 1, 1)
        _Speed ("Fall speed", Range(0, 6)) = 2.4
        _Opacity ("Opacity", Range(0, 1)) = 0.72
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
            half4 _Colour, _Bright;
            float _Speed;
            half _Opacity;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; float fog : TEXCOORD1; };

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                float4 h = frac(sin(float4(dot(i, float2(12.98, 78.23)), dot(i + float2(1, 0), float2(12.98, 78.23)),
                    dot(i + float2(0, 1), float2(12.98, 78.23)), dot(i + 1, float2(12.98, 78.23)))) * 43758.5);
                return lerp(lerp(h.x, h.y, f.x), lerp(h.z, h.w, f.x), f.y);
            }

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 p = TransformObjectToWorld(v.positionOS.xyz);
                p.xz += sin(_Time.y * 5 + v.color.b * 30 + v.uv.y * 5) * 0.012 * v.uv.y;
                o.positionCS = TransformWorldToHClip(p);
                o.uv = v.uv;
                o.color = v.color;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float run = i.uv.y - _Time.y * _Speed;
                float seed = i.color.b * 37;
                float streaks = Noise(float2(i.uv.x * 7 + seed, run * 2.2)) * 0.65 + Noise(float2(i.uv.x * 15 + seed, run * 4.5)) * 0.35;
                half bright = smoothstep(0.50, 0.58, streaks);
                half side = 1 - smoothstep(0.55, 1.0, i.color.g + (streaks - 0.5) * 0.7); // ragged edges
                half foot = 1 - smoothstep(0.75, 1.0, i.color.r + (streaks - 0.5) * 0.6);
                half3 colour = lerp(_Colour.rgb, _Bright.rgb, max(bright, i.color.r * 0.7));
                colour *= 0.72 + 0.28 * GetMainLight().color;
                half alpha = saturate(lerp(_Opacity * 0.62, 1, bright)) * side * foot;
                return half4(MixFog(colour, i.fog), alpha);
            }
            ENDHLSL
        }
    }
}
