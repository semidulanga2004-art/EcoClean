Shader "EcoClean/Enhanced/Stylized Sand"
{
    // Beach terrain in one pass: soft sand patches with wind ripples, dune grass from the terrain's own paint,
    // wet sand and a foaming wash that follows the waves, and a sea bed with moving light.
    Properties
    {
        _Sand ("Dry sand", Color) = (0.95, 0.82, 0.58, 1)
        _SandDark ("Sand shade", Color) = (0.83, 0.65, 0.39, 1)
        _Wet ("Wet sand", Color) = (0.66, 0.50, 0.30, 1)
        _Grass ("Dune grass", Color) = (0.49, 0.65, 0.24, 1)
        _GrassDark ("Dune grass shade", Color) = (0.36, 0.55, 0.18, 1)
        _Bed ("Sea bed", Color) = (0.62, 0.62, 0.46, 1)
        _BedDeep ("Deep sea bed", Color) = (0.20, 0.38, 0.42, 1)
        [HideInInspector] _Control ("Control", 2D) = "red" {}
        [HideInInspector] _BaseMap ("", 2D) = "white" {}
        [HideInInspector] _BaseColor ("", Color) = (1, 1, 1, 1)
        [HideInInspector] _Cutoff ("", Float) = 0.5
        [HideInInspector] _SpecColor ("", Color) = (0, 0, 0, 0)
        [HideInInspector] _EmissionColor ("", Color) = (0, 0, 0, 0)
        [HideInInspector] _Surface ("", Float) = 0
        [HideInInspector] _Cull ("", Float) = 2
        [HideInInspector] _AlphaToMask ("", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+50" "TerrainCompatible"="True" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "StylizedShore.hlsl"

            CBUFFER_START(UnityPerMaterial)
            half4 _Sand, _SandDark, _Wet, _Grass, _GrassDark, _Bed, _BedDeep;
            CBUFFER_END
            TEXTURE2D(_Control); SAMPLER(sampler_Control);

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; half3 normal : TEXCOORD2; float fog : TEXCOORD3; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normal = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 w = i.positionWS;
                float2 p = w.xz;
                float t = _Time.y;
                float pixel = fwidth(p.x) + fwidth(p.y);
                half3 normal = normalize(i.normal);
                half3 colour;
                half film = 0;

                if (w.y > -0.35)
                {
                    // Three flat tones with soft edges, like painted dunes.
                    float broad = Noise(p * 0.16) * 0.62 + Noise(p * 0.55 + 9) * 0.38;
                    float tone = smoothstep(0.40, 0.46, broad) * 0.5 + smoothstep(0.58, 0.64, broad) * 0.5;
                    colour = lerp(_SandDark.rgb, _Sand.rgb, 0.35 + 0.65 * tone);
                    // Wind ripples, only where the camera is close enough to see them.
                    float ripple = sin(p.x * 7.5 + p.y * 2.6 + 3.2 * Noise(p * 0.8) + 2 * Noise(p * 0.23));
                    colour *= 1 + 0.07 * smoothstep(0.25, 0.75, ripple) * saturate(1 - pixel * 9) * tone;
                    float2 grain = Hash2(floor(p * 9));
                    float2 at = frac(p * 9) - 0.3 - 0.4 * Hash2(floor(p * 9) + 7);
                    colour = lerp(colour, grain.y > 0.5 ? half3(1, 0.93, 0.78) : half3(0.62, 0.46, 0.28), step(0.965, grain.x) * step(dot(at, at), 0.012) * saturate(1 - pixel * 14));

                    float green = SAMPLE_TEXTURE2D(_Control, sampler_Control, i.uv).b;
                    float edge = green + (Noise(p * 0.9) - 0.5) * 0.50 + (Noise(p * 3.1) - 0.5) * 0.28;
                    float2 turf = Cells(p * 0.7, 0);
                    half3 grass = lerp(_GrassDark.rgb, _Grass.rgb, saturate(0.25 + 0.55 * turf.y + 0.35 * tone));
                    colour = lerp(colour, lerp(_SandDark.rgb, _Grass.rgb, 0.45), smoothstep(0.34, 0.38, edge));
                    colour = lerp(colour, grass, smoothstep(0.50, 0.55, edge));

                    // The beach face: wet sand, then the sheet of water the last wave pushed up.
                    if (p.x > 6.5 && p.x < 14)
                    {
                        float wetline = 8.35 + 0.7 * (Noise(float2(p.y * 0.35, 3)) - 0.5) + 0.25 * (Noise(p * 1.7) - 0.5);
                        colour = lerp(colour, _Wet.rgb, smoothstep(wetline - 0.12, wetline + 0.12, p.x) * 0.55 + smoothstep(wetline + 0.5, wetline + 1.3, p.x) * 0.35);
                        float wash = p.x - WashEdge(p.y, t) + 0.10 * (Noise(p * 4) - 0.5);
                        film = smoothstep(0, 0.04, wash);
                        half3 water = lerp(half3(0.62, 0.86, 0.80), half3(0.38, 0.84, 0.82), saturate(wash * 0.5));
                        colour = lerp(colour, water, film * 0.62);
                        float2 lace = Cells(p * 2.1 + float2(t * 0.35, 0), t * 1.2);
                        float foam = film * max(1 - smoothstep(0.10, 0.30, wash), (1 - smoothstep(0.04, 0.12, lace.x)) * (1 - smoothstep(0.6, 2.6, wash)));
                        colour = lerp(colour, half3(0.97, 0.99, 0.98), foam);
                    }
                }
                else
                {
                    float deep = saturate(-w.y / 15);
                    float broad = Noise(p * 0.13) * 0.6 + Noise(p * 0.5) * 0.4;
                    colour = lerp(_Bed.rgb, _BedDeep.rgb, smoothstep(0.02, 0.9, deep)) * (0.86 + 0.24 * smoothstep(0.40, 0.60, broad));
                    float ridge = sin(p.x * 3.1 + 2.6 * Noise(p * 0.6) + p.y * 0.9);
                    colour *= 1 + 0.07 * smoothstep(0.3, 0.8, ridge) * saturate(1 - pixel * 5);
                    float2 light1 = Cells(p * 0.85 + 0.8 * float2(Noise(p * 0.7 + t * 0.12), Noise(p * 0.7 + 30 - t * 0.1)), t * 0.9);
                    colour += (1 - smoothstep(0.0, 0.09, light1.x)) * 0.10 * (1 - deep) * saturate(1.2 - pixel * 2);        // sunlight through the waves
                }

                AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.positionCS));
                half3 lit = SampleSH(normal) * ao.indirectAmbientOcclusion;
                half sun = saturate(dot(normal, _MainLightPosition.xyz));
                lit += _MainLightColor.rgb * sun * MainLightRealtimeShadow(TransformWorldToShadowCoord(w)) * ao.directAmbientOcclusion;
                return half4(MixFog(colour * lit, i.fog), 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Simple Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Simple Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Simple Lit/DepthNormals"
    }
}
