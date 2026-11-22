Shader "Stormfall/Storm" {
Properties { _Color("Color",Color)=(.12,.55,1,1) }
SubShader { Tags { "Queue"="Transparent" "RenderType"="Transparent" } Blend SrcAlpha One Cull Off ZWrite Off
Pass { CGPROGRAM
#pragma vertex vert
#pragma fragment frag
#include "UnityCG.cginc"
struct a{float4 v:POSITION;float2 uv:TEXCOORD0;};struct b{float4 p:SV_POSITION;float2 uv:TEXCOORD0;float3 w:TEXCOORD1;};float4 _Color;
b vert(a i){b o;o.p=UnityObjectToClipPos(i.v);o.uv=i.uv;o.w=mul(unity_ObjectToWorld,i.v).xyz;return o;}
float4 frag(b i):SV_Target{float bands=pow(saturate(sin(i.w.y*.9-_Time.y*4)),18)*(1-smoothstep(.35,1.5,fwidth(i.w.y*.9)));float cells=pow(saturate(sin(i.uv.x*920+sin(i.w.y*.23+_Time.y)*2)),16)*(1-smoothstep(.35,1.5,fwidth(i.uv.x*920)));float pulse=sin(i.w.y*.25+i.uv.x*130-_Time.y*2)*.5+.5;float fade=(1-smoothstep(.5,1,i.uv.y))*saturate(1-distance(_WorldSpaceCameraPos.xyz,i.w)/1400);return float4(_Color.rgb*(.65+bands*1.9+cells*2),(.12+pulse*.1+bands*.45+cells*.3)*fade);}
ENDCG } } }
