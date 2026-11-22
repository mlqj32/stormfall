Shader "Hidden/Stormfall/Cinematic" {
Properties { _MainTex("Source",2D)="white"{} _Bloom("Bloom",2D)="black"{} }
SubShader { Cull Off ZWrite Off ZTest Always
CGINCLUDE
#include "UnityCG.cginc"
sampler2D _MainTex,_Bloom;float4 _MainTex_TexelSize;float _Damage,_Storm,_Intensity;
float4 threshold(v2f_img i):SV_Target{float3 c=tex2D(_MainTex,i.uv).rgb;return float4(max(c-.9,0),1);}
float4 blur(v2f_img i):SV_Target{float2 p=_MainTex_TexelSize.xy*1.7;float3 c=tex2D(_MainTex,i.uv).rgb*.2;c+=tex2D(_MainTex,i.uv+p).rgb*.2;c+=tex2D(_MainTex,i.uv-p).rgb*.2;c+=tex2D(_MainTex,i.uv+float2(p.x,-p.y)).rgb*.2;c+=tex2D(_MainTex,i.uv+float2(-p.x,p.y)).rgb*.2;return float4(c,1);}
float4 composite(v2f_img i):SV_Target{float2 uv=i.uv;float3 c=tex2D(_MainTex,uv).rgb+tex2D(_Bloom,uv).rgb*_Intensity;c=(c*(2.51*c+.03))/(c*(2.43*c+.59)+.14);float edge=smoothstep(.25,.76,length(uv-.5));c*=1-edge*.32;c=lerp(c,c*float3(.4,.7,1.3),_Storm*.35);c=lerp(c,float3(.65,.035,.025),edge*_Damage*.58);return float4(c,1);}
ENDCG
Pass { CGPROGRAM
#pragma vertex vert_img
#pragma fragment threshold
ENDCG }
Pass { CGPROGRAM
#pragma vertex vert_img
#pragma fragment blur
ENDCG }
Pass { CGPROGRAM
#pragma vertex vert_img
#pragma fragment composite
ENDCG }
} }
