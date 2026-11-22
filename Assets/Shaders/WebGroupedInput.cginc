// TEXCOORD2/3 retain the original bone palette indices and weights.
struct GroupInput {
 float4 vertex:POSITION;float3 normal:NORMAL;float4 tangent:TANGENT;
 float4 uv:TEXCOORD0;float4 sizes:TEXCOORD1;float4 bones:TEXCOORD2;float4 weights:TEXCOORD3;
 float4 lit:TEXCOORD4;float4 shade:TEXCOORD5;float4 parameters:TEXCOORD6;float4 emission:TEXCOORD7;
 UNITY_VERTEX_INPUT_INSTANCE_ID
};
appdata_full GroupSkin(GroupInput input){
 appdata_full v;UNITY_INITIALIZE_OUTPUT(appdata_full,v);UNITY_TRANSFER_INSTANCE_ID(input,v);
 v.vertex=input.vertex;v.normal=input.normal;v.tangent=input.tangent;v.texcoord=input.uv;v.texcoord2=input.bones;v.texcoord3=input.weights;
 SkinVertex(v);return v;
}
