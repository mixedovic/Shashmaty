Shader "Shashmaty/Lit"
{
    Properties
    {
        _Color ("Цвет", Color) = (1,1,1,1)
        _MainTex ("Текстура", 2D) = "white" {}
        _Metallic ("Металличность", Range(0,1)) = 0
        _Glossiness ("Гладкость", Range(0,1)) = 0.5
        _EmissionColor ("Свечение", Color) = (0,0,0,1)
        _RimColor ("Контровой свет", Color) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 200
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows addshadow
        #pragma target 3.0

        sampler2D _MainTex;
        fixed4 _Color;
        half _Metallic;
        half _Glossiness;
        fixed4 _EmissionColor;
        fixed4 _RimColor;

        struct Input
        {
            float2 uv_MainTex;
            float3 viewDir;
            float3 worldNormal;
        };

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            o.Albedo = c.rgb;
            o.Metallic = _Metallic;
            o.Smoothness = _Glossiness;
            half rim = 1.0 - saturate(dot(normalize(IN.viewDir), normalize(IN.worldNormal)));
            o.Emission = _EmissionColor.rgb + _RimColor.rgb * pow(rim, 3.0);
            o.Alpha = c.a;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
