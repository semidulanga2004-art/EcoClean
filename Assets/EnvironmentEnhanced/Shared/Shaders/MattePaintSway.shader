Shader "EcoClean/Enhanced/Matte Paint Sway"
{
    // Matte Paint for plants: leaves move in the wind, and in the current below the sea surface (world height 0).
    // Vertex colour R says how far a point follows. The movement is worked out here, so no plant needs a script.
    Properties
    {
        [MainTexture] _BaseMap ("Texture", 2D) = "white" {}
        _Wind ("Wind distance (m)", Range(0, 0.5)) = 0.13
        _Current ("Current distance (m)", Range(0, 1)) = 0.34
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST;
        half _Wind, _Current;
        CBUFFER_END
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float2 uv : TEXCOORD0;
            half4 color : COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        float3 Swayed(Attributes v)
        {
            float3 p = TransformObjectToWorld(v.positionOS.xyz);
            float t = _Time.y, phase = p.x * 0.31 + p.z * 0.23;
            float3 wind = float3(sin(t * 1.3 + phase), 0.35 * sin(t * 2.3 + phase * 2.1), 0.7 * sin(t * 1.05 + phase * 1.4)) * _Wind;
            float3 sea = float3(sin(t * 0.62 + phase * 0.8 - p.y * 0.35), 0, 0.7 * cos(t * 0.5 + phase - p.y * 0.3)) * _Current;
            return p + (p.y < -0.4 ? sea : wind) * v.color.r;
        }
        ENDHLSL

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
                o.positionWS = Swayed(v);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                half3 normal = TransformObjectToWorldNormal(v.normalOS);
                o.sun = _MainLightColor.rgb * saturate(dot(normal, _MainLightPosition.xyz));
                o.skyAndFog = half4(SampleSH(normal), ComputeFogFactor(o.positionCS.z));
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half3 colour = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
                AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.positionCS));
                half3 light = i.skyAndFog.rgb * ao.indirectAmbientOcclusion;
                UNITY_BRANCH
                if (max(i.sun.r, i.sun.g) > 0.002)
                    light += i.sun * MainLightRealtimeShadow(TransformWorldToShadowCoord(i.positionWS)) * ao.directAmbientOcclusion;
                return half4(MixFog(colour * light, i.skyAndFog.a), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;

            float4 Vert(Attributes v) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(v);
                float4 p = TransformWorldToHClip(ApplyShadowBias(Swayed(v), TransformObjectToWorldNormal(v.normalOS), _LightDirection));
                return ApplyShadowClamping(p);
            }

            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            float4 Vert(Attributes v) : SV_POSITION { UNITY_SETUP_INSTANCE_ID(v); return TransformWorldToHClip(Swayed(v)); }
            half Frag(float4 p : SV_POSITION) : SV_Target { return p.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            struct Varyings { float4 positionCS : SV_POSITION; half3 normal : TEXCOORD0; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionCS = TransformWorldToHClip(Swayed(v));
                o.normal = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                #if defined(_GBUFFER_NORMALS_OCT)
                float2 oct = saturate(PackNormalOctQuadEncode(normalize(i.normal)) * 0.5 + 0.5);
                return half4(PackFloat2To888(oct), 0);
                #else
                return half4(normalize(i.normal), 0);
                #endif
            }
            ENDHLSL
        }
    }
}
