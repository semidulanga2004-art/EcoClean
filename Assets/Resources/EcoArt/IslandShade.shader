Shader "EcoClean/IslandShade"
{
    Properties
    {
        [PerRendererData] _MainTex ("Island", 2D) = "white" {}
        _BeachLocked ("Beach lock", Float) = 0
        _CityLocked ("City lock", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Vertex { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };
            Vertex vert(appdata_base v)
            {
                Vertex o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                return o;
            }
            sampler2D _MainTex;
            float _BeachLocked, _CityLocked;
            // The illustrated coastline and skyline stay visible beneath the lock badges.
            half4 frag(Vertex i) : SV_Target
            {
                float2 uv = i.uv;
                half3 rgb = tex2D(_MainTex, uv).rgb;
                float beach = length((uv - float2(.493,.366)) / float2(.21,.234));
                float city = length((uv - float2(.776,.662)) / float2(.23,.34));
                float shade = max(_BeachLocked * (1-smoothstep(.67,1.09,beach)),
                                  _CityLocked * (1-smoothstep(.72,1.08,city)));
                half light = dot(rgb, half3(.213,.715,.072));
                return half4(lerp(rgb, light * half3(.42,.53,.60), .79 * shade),1);
            }
            ENDCG
        }
    }
}
