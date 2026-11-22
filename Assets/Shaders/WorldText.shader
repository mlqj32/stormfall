Shader "Stormfall/WorldText" {
Properties { _MainTex("Font",2D)="white"{} _Color("Tint",Color)=(1,1,1,1) }
SubShader { Tags {"Queue"="Transparent" "RenderType"="Transparent"} Blend SrcAlpha OneMinusSrcAlpha Cull Off ZWrite Off ZTest LEqual
Pass { CGPROGRAM
#pragma vertex vert
#pragma fragment frag
#include "UnityCG.cginc"
struct a {float4 vertex:POSITION;float2 uv:TEXCOORD0;float4 color:COLOR;};struct b{float4 vertex:SV_POSITION;float2 uv:TEXCOORD0;float4 color:COLOR;float distance:TEXCOORD1;};sampler2D _MainTex;float4 _Color;
b vert(a i){b o;o.vertex=UnityObjectToClipPos(i.vertex);o.uv=i.uv;o.color=i.color*_Color;o.distance=distance(_WorldSpaceCameraPos,mul(unity_ObjectToWorld,i.vertex).xyz);return o;}
float4 frag(b i):SV_Target{return float4(i.color.rgb,i.color.a*tex2D(_MainTex,i.uv).a*(1-smoothstep(80,140,i.distance)));}
ENDCG } } }
