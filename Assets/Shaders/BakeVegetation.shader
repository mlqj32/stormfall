Shader "Hidden/Stormfall/BakeVegetation" {
Properties {_MainTex("Color",2D)="white"{} _Cutoff("Cutout",Float)=.35 _NormalPass("Normal pass",Float)=0}
SubShader {Tags {"RenderType"="Opaque"} Cull Off
Pass {CGPROGRAM
#pragma vertex vert
#pragma fragment frag
#include "UnityCG.cginc"
sampler2D _MainTex;float _Cutoff,_NormalPass;
struct appdata{float4 vertex:POSITION;float2 uv:TEXCOORD0;float3 normal:NORMAL;};
struct v2f{float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float3 normal:TEXCOORD1;};
v2f vert(appdata v){v2f o;o.pos=UnityObjectToClipPos(v.vertex);o.uv=v.uv;o.normal=v.normal;return o;}
float4 frag(v2f i,float facing:VFACE):SV_Target{float4 c=tex2D(_MainTex,i.uv);clip(c.a-_Cutoff);float3 n=normalize(i.normal)*(facing>=0?1:-1);return float4(lerp(c.rgb,n*.5+.5,_NormalPass),1);}
ENDCG}
}}
