Shader "Stormfall/Grass" {
SubShader { Tags {"RenderType"="Opaque"} Cull Off
CGPROGRAM
#pragma surface surf Standard vertex:vert
#pragma target 3.0
#pragma multi_compile_instancing
struct Input {float3 worldPos;};
void vert(inout appdata_full v){float3 w=mul(unity_ObjectToWorld,v.vertex).xyz;v.vertex.x+=sin(w.x*.9+w.z*.8+_Time.y*2)*v.vertex.y*.22;}
void surf(Input IN,inout SurfaceOutputStandard o){float phase=IN.worldPos.x*7+IN.worldPos.z*9;float variation=.5+sin(phase)*.5*(1-smoothstep(.7,3.14,fwidth(phase)));o.Albedo=lerp(float3(.065,.12,.025),float3(.15,.21,.055),variation);o.Smoothness=.08;o.Emission=o.Albedo*.45;}
ENDCG
}Fallback "Diffuse"
}
