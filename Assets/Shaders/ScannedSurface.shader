Shader "Stormfall/ScannedSurface" {
Properties { _Color("Tint",Color)=(1,1,1,1) _MainTex("Scanned albedo",2D)="white"{} _BumpMap("Normal",2D)="bump"{} _MaskMap("Metal AO height smoothness",2D)="white"{} _WorldScale("Repeats per metre",Float)=.33 _BumpScale("Normal strength",Float)=.8 _Weather("Weathering",Range(0,1))=.25 }
SubShader { Tags {"RenderType"="Opaque"} LOD 300
CGPROGRAM
#include "UnityStandardUtils.cginc"
#pragma surface surf Standard fullforwardshadows
#pragma target 3.0
#pragma multi_compile_instancing
sampler2D _MainTex,_BumpMap,_MaskMap;float4 _Color;float _WorldScale,_BumpScale,_Weather;
struct Input {float3 worldPos;float3 worldNormal;INTERNAL_DATA};
void surf(Input IN,inout SurfaceOutputStandard o) {
 float3 n=normalize(WorldNormalVector(IN,float3(0,0,1)));float3 w=pow(abs(n),6);w/=max(dot(w,1),.001);float3 p=IN.worldPos*_WorldScale;
 float2 ux=p.zy*float2(sign(n.x),1),uy=p.xz*float2(1,sign(n.y)),uz=p.xy*float2(-sign(n.z),1);
 #if defined(SHADER_API_GLES3)
 float4 c=0,mask=0;float3 nx=0,ny=0,nz=0;
 // Axis-aligned walls/floors have exact zero projection weights. Their
 // unused texture planes contribute nothing, so omit those samples.
 UNITY_BRANCH if(w.x>0){c+=tex2D(_MainTex,ux)*w.x;mask+=tex2D(_MaskMap,ux)*w.x;nx=UnpackScaleNormal(tex2D(_BumpMap,ux),_BumpScale);}
 UNITY_BRANCH if(w.y>0){c+=tex2D(_MainTex,uy)*w.y;mask+=tex2D(_MaskMap,uy)*w.y;ny=UnpackScaleNormal(tex2D(_BumpMap,uy),_BumpScale);}
 UNITY_BRANCH if(w.z>0){c+=tex2D(_MainTex,uz)*w.z;mask+=tex2D(_MaskMap,uz)*w.z;nz=UnpackScaleNormal(tex2D(_BumpMap,uz),_BumpScale);}
 #else
 float4 c=tex2D(_MainTex,ux)*w.x+tex2D(_MainTex,uy)*w.y+tex2D(_MainTex,uz)*w.z;
 float4 mask=tex2D(_MaskMap,ux)*w.x+tex2D(_MaskMap,uy)*w.y+tex2D(_MaskMap,uz)*w.z;
 float3 nx=UnpackScaleNormal(tex2D(_BumpMap,ux),_BumpScale),ny=UnpackScaleNormal(tex2D(_BumpMap,uy),_BumpScale),nz=UnpackScaleNormal(tex2D(_BumpMap,uz),_BumpScale);
 #endif
 float3 world=normalize(float3(nx.z*sign(n.x),nx.y,nx.x*sign(n.x))*w.x+float3(ny.x,ny.z*sign(n.y),ny.y*sign(n.y))*w.y+float3(-nz.x*sign(n.z),nz.y,nz.z*sign(n.z))*w.z);
 o.Normal=float3(dot(world,WorldNormalVector(IN,float3(1,0,0))),dot(world,WorldNormalVector(IN,float3(0,1,0))),dot(world,WorldNormalVector(IN,float3(0,0,1))));
 float macro=.5+.25*sin(IN.worldPos.x*.17+sin(IN.worldPos.z*.13))+.25*sin(IN.worldPos.y*.21+IN.worldPos.z*.19);
 o.Albedo=c.rgb*_Color.rgb*lerp(1,.83+macro*.23,_Weather);o.Metallic=mask.r;o.Occlusion=lerp(1,mask.g,.8);o.Smoothness=mask.a;
}
ENDCG
}Fallback "Standard"
}
