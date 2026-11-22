#ifndef STORM_WEB_SKIN
#define STORM_WEB_SKIN
sampler2D _BonePalette;float4 _BonePalette_TexelSize;
UNITY_INSTANCING_BUFFER_START(WebSkinProps)
 UNITY_DEFINE_INSTANCED_PROP(float, _BonePaletteOffset)
UNITY_INSTANCING_BUFFER_END(WebSkinProps)
float4x4 BoneMatrix(float bone)
{
 float y=(UNITY_ACCESS_INSTANCED_PROP(WebSkinProps,_BonePaletteOffset)+bone+.5)*_BonePalette_TexelSize.y;
 return float4x4(tex2Dlod(_BonePalette,float4(.125,y,0,0)),tex2Dlod(_BonePalette,float4(.375,y,0,0)),tex2Dlod(_BonePalette,float4(.625,y,0,0)),tex2Dlod(_BonePalette,float4(.875,y,0,0)));
}
void SkinVertex(inout appdata_full v)
{
 UNITY_SETUP_INSTANCE_ID(v);
 float4 w=v.texcoord3;float4 b=v.texcoord2;
 float4x4 m=BoneMatrix(b.x)*w.x+BoneMatrix(b.y)*w.y+BoneMatrix(b.z)*w.z+BoneMatrix(b.w)*w.w;
 v.vertex=mul(m,v.vertex);v.normal=normalize(mul((float3x3)m,v.normal));v.tangent.xyz=normalize(mul((float3x3)m,v.tangent.xyz));
}
#endif
