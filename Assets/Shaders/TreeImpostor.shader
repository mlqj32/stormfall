Shader "Stormfall/TreeImpostor" {
Properties { _MainTex("Nine view canopy",2D)="white"{} _WorldNormal("Object normals",2D)="gray"{} _Pivot("Pivot",Vector)=(0,4,0,0) _Cutoff("Cutout",Float)=.35 }
SubShader {Tags {"RenderType"="TransparentCutout" "Queue"="AlphaTest"} Cull Off
CGPROGRAM
#pragma surface surf Standard alphatest:_Cutoff vertex:vert addshadow fullforwardshadows
#pragma target 3.0
#pragma multi_compile_instancing
sampler2D _MainTex,_WorldNormal;float4 _Pivot;
struct Input {float2 atlasUV;float3 worldNormal;INTERNAL_DATA};
void vert(inout appdata_full v,out Input o){UNITY_INITIALIZE_OUTPUT(Input,o);
 float3 pivot=mul(unity_ObjectToWorld,float4(_Pivot.xyz,1)).xyz;float3 look=normalize(_WorldSpaceCameraPos-pivot);float3 local=normalize(mul((float3x3)unity_WorldToObject,look));
 float index=floor(frac(atan2(local.x,local.z)/6.2831853+1.0625)*8);if(local.y>.75)index=8;
 o.atlasUV=(v.texcoord.xy+float2(fmod(index,4),floor(index/4)))/float2(4,3);
 float3 right=normalize(cross(abs(look.y)>.98?float3(0,0,1):float3(0,1,0),look));float3 up=cross(look,right);float scale=length(mul((float3x3)unity_ObjectToWorld,float3(1,0,0)));
 float3 world=pivot+(right*v.vertex.x+up*v.vertex.y)*scale;v.vertex=mul(unity_WorldToObject,float4(world,1));v.normal=mul((float3x3)unity_WorldToObject,look);v.tangent=float4(mul((float3x3)unity_WorldToObject,right),1);
}
void surf(Input IN,inout SurfaceOutputStandard o){float4 c=tex2D(_MainTex,IN.atlasUV);float3 normal=normalize(tex2D(_WorldNormal,IN.atlasUV).rgb*2-1);float3 world=UnityObjectToWorldNormal(normal);o.Albedo=c.rgb;o.Alpha=c.a;o.Normal=float3(dot(world,WorldNormalVector(IN,float3(1,0,0))),dot(world,WorldNormalVector(IN,float3(0,1,0))),dot(world,WorldNormalVector(IN,float3(0,0,1))));o.Smoothness=.2;o.Emission=c.rgb*.012;}
ENDCG
}Fallback "Transparent/Cutout/Diffuse"
}
