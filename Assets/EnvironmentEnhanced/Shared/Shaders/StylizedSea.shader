Shader "EcoClean/Enhanced/Stylized Sea"
{
    // Cartoon sea: small waves roll to the beach and break in foam, shallow water is clear and turquoise,
    // deep water is blue. Seen from below it is a bright rippling ceiling.
    Properties
    {
        _Shallow ("Shallow colour", Color) = (0.38, 0.84, 0.82, 1)
        _Middle ("Middle colour", Color) = (0.10, 0.62, 0.74, 1)
        _Deep ("Deep colour", Color) = (0.05, 0.40, 0.62, 1)
        _Foam ("Foam colour", Color) = (0.97, 0.99, 0.98, 1)
        _Under ("Surface seen from below", Color) = (0.45, 0.80, 0.85, 1)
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
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "StylizedShore.hlsl"

            CBUFFER_START(UnityPerMaterial)
            half4 _Shallow, _Middle, _Deep, _Foam, _Under;
            CBUFFER_END

            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float fog : TEXCOORD1; };

            Varyings Vert(float4 positionOS : POSITION)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(positionOS.xyz);
                float2 p = o.positionWS.xz;
                float size = smoothstep(ShoreX, 19, p.x) * (1 - smoothstep(26, 46, p.x)) * (1 - smoothstep(160, 182, abs(p.y)));
                float crest = pow(0.5 + 0.5 * sin(WavePhase(p, _Time.y)), 2.2);
                o.positionWS.y += size * 0.26 * crest;
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float t = _Time.y;
                float3 camera = GetCameraPositionWS();
                float2 p = i.positionWS.xz;
                float2 cell = p * 0.95 + 0.55 * float2(Noise(p * 0.5 + t * 0.10), Noise(p * 0.5 + 40 - t * 0.08));
                float fine = saturate(1.15 - fwidth(cell.x + cell.y) * 1.4);     // calm down far away
                float2 a = Cells(cell + float2(t * 0.16, t * 0.05), t * 0.9);

                if (camera.y < i.positionWS.y)
                {
                    half3 under = _Under.rgb * (0.86 + 0.28 * (a.y - 0.5)) + (1 - smoothstep(0, 0.07, a.x)) * 0.22;
                    return half4(MixFog(under, i.fog), 0.55);
                }

                float2 b = Cells(cell * 1.7 + 3.1 - t * 0.12, t * 1.6);
                float depth = p.x - ShoreX;                                       // the coast is straight, so distance stands for depth
                half3 colour = lerp(_Shallow.rgb, _Middle.rgb, smoothstep(1, 16, depth));
                colour = lerp(colour, _Deep.rgb, smoothstep(14, 75, depth));
                float broad = Noise(p * 0.035 + t * 0.02);
                colour *= 0.93 + 0.14 * broad;
                colour *= 1 + (a.y - 0.5) * 0.12 * fine;                                    // facets
                colour += (1 - smoothstep(0, 0.045, a.x)) * 0.07 * fine;                      // ripple lines

                // Breaking waves: a foam ridge just behind each crest, ragged and thinner further out.
                float phase = WavePhase(p, t);
                float crest = sin(phase);
                float ragged = b.y * 0.30 + Noise(p * float2(0.9, 0.35) + t * 0.2) * 0.35;
                float breaking = smoothstep(1.5, 5, depth) * (1 - smoothstep(11, 19, depth));
                float foam = smoothstep(0.80, 0.86, crest - ragged * (1.15 - breaking * 0.8) + 0.20 * breaking) * breaking;
                foam = max(foam, smoothstep(0.93, 0.95, crest * 0.6 + b.y * 0.45) * (1 - smoothstep(18, 45, depth)) * 0.22 * fine);      // small caps
                float lace = 1 - smoothstep(0.03, 0.10, b.x);                                 // broken foam left behind near the sand
                foam = max(foam, lace * (1 - smoothstep(0.5, 6, depth)) * 0.75);

                Light light = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half3 view = SafeNormalize(camera - i.positionWS);
                half3 normal = normalize(half3((a.y - 0.5) * 0.34, 1, (b.y - 0.5) * 0.34));
                half glint = pow(saturate(dot(normal, normalize(light.direction + view))), 160) * 0.45 * fine;
                half fresnel = pow(1 - saturate(view.y), 4);
                colour = lerp(colour, half3(0.56, 0.82, 0.93), fresnel * 0.42);
                colour = lerp(colour, _Foam.rgb, saturate(foam));
                colour *= lerp(0.70, 1, light.shadowAttenuation);
                colour += glint * light.shadowAttenuation;
                half alpha = lerp(0.46, 0.82, smoothstep(0, 14, depth));
                alpha = saturate(max(alpha, foam) + fresnel * 0.3);
                return half4(MixFog(colour, i.fog), alpha);
            }
            ENDHLSL
        }
    }
}
