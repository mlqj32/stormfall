Shader "Stormfall/Atmosphere" {
Properties { _Top("Zenith",Color)=(.10,.28,.52,1) _Horizon("Horizon",Color)=(.52,.67,.77,1) }
SubShader { Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" } Cull Off ZWrite Off
Pass { CGPROGRAM
#pragma vertex vert
#pragma fragment frag
#include "UnityCG.cginc"
struct v2f { float4 pos:SV_POSITION; float3 dir:TEXCOORD0; };
float4 _Top,_Horizon;
v2f vert(float4 v:POSITION){v2f o;o.pos=UnityObjectToClipPos(v);o.dir=v.xyz;return o;}
float hash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
float noise(float2 p){float2 a=floor(p),f=frac(p);f=f*f*(3-2*f);return lerp(lerp(hash(a),hash(a+float2(1,0)),f.x),lerp(hash(a+float2(0,1)),hash(a+1),f.x),f.y);}
fixed4 frag(v2f i):SV_Target {
float3 d=normalize(i.dir);float h=saturate(d.y);float3 col=lerp(_Horizon.rgb,_Top.rgb,pow(h,.42));
float3 sun=normalize(float3(.48,.63,-.61));float dotS=dot(d,sun);
col+=float3(1,.43,.15)*pow(saturate(dotS),12)*.4;
col+=float3(6,3.4,1.2)*smoothstep(.9990,.9996,dotS);
float2 p=d.xz/(max(.15,d.y)+.18)*3.2;
float cloud=noise(p)*.55+noise(p*2.1)*.27+noise(p*4.3)*.13+noise(p*9.1)*.05;
float mask=smoothstep(.50,.68,cloud)*smoothstep(.18,.32,h);
col=lerp(col,float3(.87,.90,.91),mask*.78);
return float4(col,1);}
ENDCG } } }
