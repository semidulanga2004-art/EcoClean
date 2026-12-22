Shader "EcoClean/Enhanced/Matte Paint"
{
    // The look of Unity's Simple Lit without shine: sun, shadows, sky light, ambient occlusion and fog.
    // Lighting is worked out per corner, which is exact for faceted models, and lamps are left out because these levels
    // play in daylight. That makes the ground and leaves, most of the screen, much cheaper to draw.
    // Properties match Simple Lit, whose shadow and depth passes are reused.
    Properties
    {
        [MainTexture] _BaseMap ("Texture", 2D) = "white" {}
        [MainColor] _BaseColor ("Colour", Color) = (1, 1, 1, 1)
        [HideInInspector] _Cutoff ("", Float) = 0.5
        [HideInInspector] _SpecColor ("", Color) = (0, 0, 0, 0)
        [HideInInspector] _EmissionColor ("", Color) = (0, 0, 0, 0)
        [HideInInspector] _Surface ("", Float) = 0
        [HideInInspector] _Cull ("", Float) = 2
        [HideInInspector] _AlphaToMask ("", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" "UniversalMaterialType"="SimpleLit" }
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
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/SimpleLitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 sun : TEXCOORD2;
                half4 skyAndFog : TEXCOORD3;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                half3 normal = TransformObjectToWorldNormal(v.normalOS);
                o.sun = _MainLightColor.rgb * saturate(dot(normal, _MainLightPosition.xyz));
                o.skyAndFog = half4(SampleSH(normal), ComputeFogFactor(o.positionCS.z));
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half3 colour = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;
                AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.positionCS));
                half3 light = i.skyAndFog.rgb * ao.indirectAmbientOcclusion;
                UNITY_BRANCH
                if (max(i.sun.r, i.sun.g) > 0.002) // faces turned away from the sun need no shadow lookup
                {
                    #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 shadowCoord = ComputeScreenPos(TransformWorldToHClip(i.positionWS));
                    #else
                    float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                    #endif
                    half shadow = MainLightShadow(shadowCoord, i.positionWS, half4(1, 1, 1, 1), _MainLightOcclusionProbes);
                    light += i.sun * shadow * ao.directAmbientOcclusion;
                }
                return half4(MixFog(colour * light, i.skyAndFog.a), 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Simple Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Simple Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Simple Lit/DepthNormals"
    }
}
