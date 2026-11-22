Shader "Stormfall/Foliage" {
Properties { _MainTex("Leaf clusters",2D)="white" {} _Cutoff("Coverage cutoff",Range(0,1))=.45 [HideInInspector] _AlphaClip("Empty pixel cutoff",Range(0,1))=.01 }
SubShader { Tags {"RenderType"="TransparentCutout" "Queue"="AlphaTest"} Cull Off AlphaToMask On
CGPROGRAM
#pragma surface surf Standard alphatest:_AlphaClip vertex:vert addshadow
#pragma target 3.0
#pragma multi_compile_instancing
sampler2D _MainTex;half _Cutoff;
struct Input {float2 uv_MainTex;float3 worldPos;};
void vert(inout appdata_full v){float3 world=mul(unity_ObjectToWorld,v.vertex).xyz;v.vertex.x+=sin(world.x*.16+world.z*.11+_Time.y*1.5)*.07*max(0,v.vertex.y-3);}
void surf(Input IN,inout SurfaceOutputStandard o){float4 c=tex2D(_MainTex,IN.uv_MainTex);o.Albedo=c.rgb;o.Alpha=saturate((c.a-_Cutoff)/max(fwidth(c.a),.025)+.5);o.Smoothness=.12;o.Emission=c.rgb*.1;}
ENDCG
} Fallback "Transparent/Cutout/Diffuse"
}
