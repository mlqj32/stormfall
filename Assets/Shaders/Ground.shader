Shader "Stormfall/Ground" {
Properties {
 _MapVariant("Region",Float)=0
 _Color0("Primary albedo",2D)="white"{} _Normal0("Primary normal",2D)="bump"{} _Mask0("Primary mask",2D)="white"{} _Scale0("Primary scale",Float)=.33
 _Color1("Soil albedo",2D)="white"{} _Normal1("Soil normal",2D)="bump"{} _Mask1("Soil mask",2D)="white"{} _Scale1("Soil scale",Float)=.33
 _Color2("Rock albedo",2D)="white"{} _Normal2("Rock normal",2D)="bump"{} _Mask2("Rock mask",2D)="white"{} _Scale2("Rock scale",Float)=.33
 _Color3("Shore albedo",2D)="white"{} _Normal3("Shore normal",2D)="bump"{} _Mask3("Shore mask",2D)="white"{} _Scale3("Shore scale",Float)=.25
}
SubShader {Tags {"RenderType"="Opaque"}
CGPROGRAM
#pragma surface surf Standard fullforwardshadows
#pragma target 3.0
sampler2D _Color0,_Color1,_Color2,_Color3,_Normal0,_Normal1,_Normal2,_Normal3,_Mask0,_Mask1,_Mask2,_Mask3;
float _Scale0,_Scale1,_Scale2,_Scale3,_MapVariant;
struct Input {float3 worldPos;float3 worldNormal;INTERNAL_DATA};
float hash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
float noise(float2 p){float2 i=floor(p),f=frac(p);f=f*f*(3-2*f);return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);}
void layer(sampler2D color,sampler2D normal,sampler2D mask,float2 uv,float macro,out float3 c,out float3 n,out float4 m){
 // Offset two samples at the same physical scale; never enlarge a tiny texture
 // into metre-wide pixels in the distance. Trilinear mips handle minification.
 #if defined(SHADER_API_GLES3)
 c=tex2D(color,uv).rgb;m=tex2D(mask,uv);n=UnpackNormal(tex2D(normal,uv));
 // Keep both de-tiling samples near the viewer. In the distance mipmaps
 // already integrate these offsets; fade the second triplet out smoothly.
 UNITY_BRANCH if(macro>0){float blend=smoothstep(.2,.8,noise(uv*.19))*macro;float2 second=uv+float2(.371,.619);c=lerp(c,tex2D(color,second).rgb,blend);m=lerp(m,tex2D(mask,second),blend);n=normalize(lerp(n,UnpackNormal(tex2D(normal,second)),blend));}
 #else
 float blend=smoothstep(.2,.8,noise(uv*.19));float2 second=uv+float2(.371,.619);
 c=lerp(tex2D(color,uv).rgb,tex2D(color,second).rgb,blend);m=lerp(tex2D(mask,uv),tex2D(mask,second),blend);
 n=normalize(lerp(UnpackNormal(tex2D(normal,uv)),UnpackNormal(tex2D(normal,second)),blend));
 #endif
}
void surf(Input IN,inout SurfaceOutputStandard o){
 float3 baseNormal=normalize(WorldNormalVector(IN,float3(0,0,1)));float2 p=IN.worldPos.xz;float distance=length(_WorldSpaceCameraPos-IN.worldPos);float macro=smoothstep(55,420,distance)*.65;
 #if defined(SHADER_API_GLES3)
 macro=1-smoothstep(20,45,distance);
 #endif
 float3 c0,c1,c2,c3,n0,n1,n2,n3;float4 m0,m1,m2,m3;
 float rock=smoothstep(.09,.29,1-baseNormal.y);float shore=1-smoothstep(2.5,9,IN.worldPos.y);
 layer(_Color0,_Normal0,_Mask0,p*_Scale0,macro,c0,n0,m0);layer(_Color1,_Normal1,_Mask1,p*_Scale1,macro,c1,n1,m1);
 if(_MapVariant<.5)c0*=float3(.48,.75,.42);else if((_MapVariant>1.5&&_MapVariant<2.5))c0*=float3(.32,.68,.35);
 float2 rockUV=abs(baseNormal.x)>abs(baseNormal.z)?IN.worldPos.zy:IN.worldPos.xy;if(baseNormal.y>.84)rockUV=p;
 #if defined(SHADER_API_GLES3)
 // Flat inland fragments have exactly zero rock/shore weight. Skip samples
 // that the original shader would multiply by zero, preserving the materials.
 c2=c0;n2=n0;m2=m0;c3=c0;n3=n0;m3=m0;
 UNITY_BRANCH if(rock>0) {layer(_Color2,_Normal2,_Mask2,rockUV*_Scale2,macro,c2,n2,m2);}
 UNITY_BRANCH if(shore>0) {layer(_Color3,_Normal3,_Mask3,p*_Scale3,macro,c3,n3,m3);}
#else
 layer(_Color2,_Normal2,_Mask2,rockUV*_Scale2,macro,c2,n2,m2);layer(_Color3,_Normal3,_Mask3,p*_Scale3,macro,c3,n3,m3);
#endif
 float patch=noise(p*.035)*.65+noise(p*.008)*.35;float soil=smoothstep((_MapVariant>1.5&&_MapVariant<2.5)?.30:.55,.82,patch+(m1.b-m0.b)*.12);
 if(_MapVariant>2.5){float2 block=p-clamp(round(p/900),-2,2)*900;soil=smoothstep(345,375,max(abs(block.x),abs(block.y)));c1*=float3(.48,.75,.42);}

 float3 color=lerp(lerp(lerp(c0,c1,soil),c2,rock),c3,shore);float4 mask=lerp(lerp(lerp(m0,m1,soil),m2,rock),m3,shore);
 float3 normal=normalize(lerp(lerp(lerp(n0,n1,soil),n2,rock),n3,shore));normal.xy*=lerp(.7,.35,smoothstep(100,700,distance));
 float3 perturbed=normalize(baseNormal+float3(normal.x,0,normal.y)*.6);o.Normal=float3(dot(perturbed,WorldNormalVector(IN,float3(1,0,0))),dot(perturbed,WorldNormalVector(IN,float3(0,1,0))),dot(perturbed,WorldNormalVector(IN,float3(0,0,1))));
 float weather=.91+noise(p*.004)*.16;o.Albedo=color*weather;o.Occlusion=lerp(1,mask.g,.75);o.Smoothness=clamp(mask.a+((_MapVariant>1.5&&_MapVariant<2.5)?.10:0),.03,.6);o.Metallic=0;
}
ENDCG
}Fallback "Standard"
}
