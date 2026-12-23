Shader "EcoClean/Enhanced/Stylized Water"
{
    // Cartoon pond and fountain water: faceted moving cells, soft depth colour and crisp foam.
    // Vertex colour: R foam, G depth.
    Properties
    {
        _Shallow ("Shallow colour", Color) = (0.42, 0.82, 0.88, 1)
        _Deep ("Deep colour", Color) = (0.09, 0.45, 0.66, 1)
        _Foam ("Foam colour", Color) = (0.95, 0.99, 1, 1)
        _CellSize ("Cells per metre", Range(0.2, 6)) = 1.7
        _Speed ("Movement speed", Range(0, 2)) = 0.55
        _Opacity ("Opacity", Range(0, 1)) = 0.86
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-10" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
            half4 _Shallow, _Deep, _Foam;
            float _CellSize, _Speed;
            half _Opacity;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half4 color : COLOR; float fog : TEXCOORD1; };

            float2 Hash(float2 p)
            {
                p = float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)));
                return frac(sin(p) * 43758.5453);
            }

            // Drifting Voronoi: x distance to the nearest edge, y a random value per cell.
            float2 Cells(float2 p, float t)
            {
                float2 cell = floor(p), f = frac(p);
                float near = 8, second = 8, id = 0;
                for (int j = -1; j <= 1; j++)
                    for (int i = -1; i <= 1; i++)
                    {
                        float2 g = float2(i, j), h = Hash(cell + g);
                        float2 r = g + 0.5 + 0.42 * sin(t + 6.2831 * h) - f;
                        float d = dot(r, r);
                        if (d < near) { second = near; near = d; id = h.x; }
                        else if (d < second) second = d;
                    }
                return float2(sqrt(second) - sqrt(near), id);
            }

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionWS.y += sin(o.positionWS.x * 2.1 + _Time.y * 1.7) * cos(o.positionWS.z * 1.8 - _Time.y * 1.3) * 0.008;
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.color = v.color;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float t = _Time.y * _Speed;
                float2 p = i.positionWS.xz * _CellSize;
                float2 a = Cells(p + float2(t * 0.35, -t * 0.22), t * 2.2);
                float2 b = Cells(p * 2.3 + 7.3 - t * 0.3, t * 2.9);
                float fine = saturate(1 - fwidth(p.x) * 1.6); // calm down far away
                half3 colour = lerp(_Shallow.rgb, _Deep.rgb, saturate(i.color.g));
                colour *= 1 + (a.y - 0.5) * 0.16 * fine;                                    // facets
                colour += (1 - smoothstep(0.0, 0.055, a.x)) * 0.13 * fine;                   // bright ripple lines
                float edge = i.color.r + (b.y - 0.5) * 0.45 + sin(_Time.y * 1.9 + a.y * 9) * 0.05;
                half foam = smoothstep(0.46, 0.54, edge) * step(0.04, i.color.r);
                Light light = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half3 view = SafeNormalize(GetCameraPositionWS() - i.positionWS);
                half3 normal = normalize(half3((a.y - 0.5) * 0.28, 1, (b.y - 0.5) * 0.28));
                half glint = pow(saturate(dot(normal, normalize(light.direction + view))), 90) * 0.75 * fine;
                half fresnel = pow(1 - saturate(view.y), 4);
                colour = lerp(colour, half3(0.62, 0.84, 0.95), fresnel * 0.45);
                colour = lerp(colour, _Foam.rgb, foam);
                half lit = lerp(0.62, 1.04, light.shadowAttenuation);
                colour = colour * lit * (0.82 + 0.18 * light.color) + glint * light.shadowAttenuation;
                half alpha = saturate(max(_Opacity, foam) + fresnel * 0.2);
                return half4(MixFog(colour, i.fog), alpha);
            }
            ENDHLSL
        }
    }
}
