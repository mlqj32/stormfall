Shader "Stormfall/ScannedFoliage" {
Properties { _Color("Tint",Color)=(1,1,1,1) _MainTex("Albedo opacity",2D)="white"{} _BumpMap("Normal",2D)="bump"{} _MaskMap("Metal AO height smoothness",2D)="white"{} _Cutoff("Cutout",Range(0,1))=.35 _BumpScale("Normal strength",Float)=.8 _Wind("Wind",Float)=.025 _Transmission("Leaf transmission",Float)=.12 }
SubShader {Tags {"RenderType"="TransparentCutout" "Queue"="AlphaTest"} Cull Off
CGPROGRAM
#include "UnityStandardUtils.cginc"
#pragma surface surf Standard alphatest:_Cutoff vertex:vert addshadow fullforwardshadows
#pragma target 3.0
#pragma multi_compile_instancing
sampler2D _MainTex,_BumpMap,_MaskMap;float4 _Color;float _BumpScale,_Wind,_Transmission;
struct Input {float2 uv_MainTex;float facing:VFACE;float3 worldPos;};
void vert(inout appdata_full v){float3 p=mul(unity_ObjectToWorld,v.vertex).xyz;v.vertex.x+=sin(p.x*.19+p.z*.14+_Time.y*1.25)*_Wind*saturate(v.vertex.y*.3);}
void surf(Input IN,inout SurfaceOutputStandard o){float4 c=tex2D(_MainTex,IN.uv_MainTex)*_Color;float4 m=tex2D(_MaskMap,IN.uv_MainTex);o.Albedo=c.rgb;o.Alpha=c.a;o.Normal=UnpackScaleNormal(tex2D(_BumpMap,IN.uv_MainTex),_BumpScale)*(IN.facing>=0?1:-1);o.Occlusion=lerp(1,m.g,.65);o.Smoothness=min(m.a,.55);o.Metallic=m.r;o.Emission=c.rgb*_Transmission*.18;}
ENDCG
}Fallback "Transparent/Cutout/Diffuse"
}
