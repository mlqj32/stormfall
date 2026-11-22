Shader "Stormfall/RoadOverlay"
{
    Properties
    {
        _Color("Color",Color)=(1,1,1,1)
        _MainTex("Albedo",2D)="white"{}
        _BumpMap("Normal",2D)="bump"{}
        _BumpScale("Normal scale",Float)=1
        _Metallic("Metallic",Range(0,1))=0
        _MetallicGlossMap("Metallic smoothness",2D)="white"{}
        _Glossiness("Smoothness",Range(0,1))=.3
        _GlossMapScale("Smoothness scale",Range(0,1))=1
        _OcclusionMap("Occlusion",2D)="white"{}
        _OcclusionStrength("Occlusion strength",Range(0,1))=1
        _DepthBias("Depth slope bias",Float)=-1
        _DepthUnits("Depth units",Float)=-2
    }
    SubShader
    {
        Tags {"RenderType"="Opaque" "Queue"="Geometry+1"}
        Offset [_DepthBias],[_DepthUnits]
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0
        #pragma multi_compile_local _ _METALLICGLOSSMAP
        #include "UnityStandardUtils.cginc"
        sampler2D _MainTex,_BumpMap,_MetallicGlossMap,_OcclusionMap;
        fixed4 _Color;half _BumpScale,_Metallic,_Glossiness,_GlossMapScale,_OcclusionStrength;
        struct Input {float2 uv_MainTex;float2 uv_BumpMap;};
        void surf(Input IN,inout SurfaceOutputStandard o)
        {
            fixed4 color=tex2D(_MainTex,IN.uv_MainTex)*_Color;o.Albedo=color.rgb;o.Alpha=1;
            o.Normal=UnpackScaleNormal(tex2D(_BumpMap,IN.uv_BumpMap),_BumpScale);
            #ifdef _METALLICGLOSSMAP
            half4 mask=tex2D(_MetallicGlossMap,IN.uv_MainTex);o.Metallic=mask.r;o.Smoothness=mask.a*_GlossMapScale;
            #else
            o.Metallic=_Metallic;o.Smoothness=_Glossiness;
            #endif
            o.Occlusion=lerp(1,tex2D(_OcclusionMap,IN.uv_MainTex).g,_OcclusionStrength);
        }
        ENDCG
    }
    Fallback "Standard"
}
