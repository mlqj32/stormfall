Shader "Stormfall/WebCharacterGrouped"
{
    Properties
    {
        [HideInInspector] _GroupMainStep("Main texel border", Vector)=(0,0,0,0)
        [HideInInspector] _GroupBumpStep("Normal texel border", Vector)=(0,0,0,0)
        [HideInInspector] _GroupSphereStep("MatCap texel border", Vector)=(0,0,0,0)
        [HideInInspector] _GroupMain ("Grouped main", 2DArray) = "" {}
        [HideInInspector] _GroupShade ("Grouped shade", 2DArray) = "" {}
        [HideInInspector] _GroupBump ("Grouped normals", 2DArray) = "" {}
        [HideInInspector] _GroupSphere ("Grouped MatCap", 2DArray) = "" {}
        [HideInInspector] _BonePalette ("Bone matrices", 2D) = "white" {}
        [HideInInspector] _BonePaletteOffset ("Bone palette offset", Float) = 0
        _Cutoff ("Alpha Cutoff", Range(0, 1)) = 0.5
        _Color ("Lit Color + Alpha", Color) = (1,1,1,1)
        _ShadeColor ("Shade Color", Color) = (0.97, 0.81, 0.86, 1)
        [NoScaleOffset] _MainTex ("Lit Texture + Alpha", 2D) = "white" {}
        [NoScaleOffset] _ShadeTexture ("Shade Texture", 2D) = "white" {}
        _BumpScale ("Normal Scale", Float) = 1.0
        [Normal] _BumpMap ("Normal Texture", 2D) = "bump" {}
        _ReceiveShadowRate ("Receive Shadow", Range(0, 1)) = 1
        [NoScaleOffset] _ReceiveShadowTexture ("Receive Shadow Texture", 2D) = "white" {}
        _ShadingGradeRate ("Shading Grade", Range(0, 1)) = 1
        [NoScaleOffset] _ShadingGradeTexture ("Shading Grade Texture", 2D) = "white" {}
        _ShadeShift ("Shade Shift", Range(-1, 1)) = 0
        _ShadeToony ("Shade Toony", Range(0, 1)) = 0.9
        _LightColorAttenuation ("Light Color Attenuation", Range(0, 1)) = 0
        _IndirectLightIntensity ("Indirect Light Intensity", Range(0, 1)) = 0.1
        [HDR] _RimColor ("Rim Color", Color) = (0,0,0)
        [NoScaleOffset] _RimTexture ("Rim Texture", 2D) = "white" {}
        _RimLightingMix ("Rim Lighting Mix", Range(0, 1)) = 0
        [PowerSlider(4.0)] _RimFresnelPower ("Rim Fresnel Power", Range(0, 100)) = 1
        _RimLift ("Rim Lift", Range(0, 1)) = 0
        [NoScaleOffset] _SphereAdd ("Sphere Texture(Add)", 2D) = "black" {}
        [HDR] _EmissionColor ("Color", Color) = (0,0,0)
        [NoScaleOffset] _EmissionMap ("Emission", 2D) = "white" {}
        [NoScaleOffset] _OutlineWidthTexture ("Outline Width Tex", 2D) = "white" {}
        _OutlineWidth ("Outline Width", Range(0.01, 1)) = 0.5
        _OutlineScaledMaxDistance ("Outline Scaled Max Distance", Range(1, 10)) = 1
        _OutlineColor ("Outline Color", Color) = (0,0,0,1)
        _OutlineLightingMix ("Outline Lighting Mix", Range(0, 1)) = 1
        [NoScaleOffset] _UvAnimMaskTexture ("UV Animation Mask", 2D) = "white" {}
        _UvAnimScrollX ("UV Animation Scroll X", Float) = 0
        _UvAnimScrollY ("UV Animation Scroll Y", Float) = 0
        _UvAnimRotation ("UV Animation Rotation", Float) = 0

        [HideInInspector] _MToonVersion ("_MToonVersion", Float) = 39
        [HideInInspector] _DebugMode ("_DebugMode", Float) = 0.0
        [HideInInspector] _BlendMode ("_BlendMode", Float) = 0.0
        [HideInInspector] _OutlineWidthMode ("_OutlineWidthMode", Float) = 0.0
        [HideInInspector] _OutlineColorMode ("_OutlineColorMode", Float) = 0.0
        [HideInInspector] _CullMode ("_CullMode", Float) = 2.0
        [HideInInspector] _OutlineCullMode ("_OutlineCullMode", Float) = 1.0
        [HideInInspector] _SrcBlend ("_SrcBlend", Float) = 1.0
        [HideInInspector] _DstBlend ("_DstBlend", Float) = 0.0
        [HideInInspector] _ZWrite ("_ZWrite", Float) = 1.0
        [HideInInspector] _AlphaToMask ("_AlphaToMask", Float) = 0.0
    }


 SubShader { Tags { "RenderType"="Opaque" "Queue"="Geometry" }
 Pass {
  Name "FORWARD_BASE" Tags {"LightMode"="ForwardBase"}
  Cull [_CullMode] Blend [_SrcBlend] [_DstBlend] ZWrite [_ZWrite] ZTest LEqual
  CGPROGRAM
  #pragma target 3.5
  #pragma multi_compile_instancing
  #pragma vertex WebVertex
  #pragma fragment frag_forward
  #pragma multi_compile_fwdbase
  #pragma multi_compile_fog
  #pragma multi_compile _ _ALPHATEST_ON _ALPHABLEND_ON
  #pragma multi_compile _ _NORMALMAP
  #include "WebGroupedCore.cginc"
  #include "WebSkin.cginc"
  #include "WebGroupedInput.cginc"
  v2f WebVertex(GroupInput input){appdata_full v=GroupSkin(input);v2f o=InitializeV2F(v,UnityObjectToClipPos(v.vertex),0);o.uv0=input.uv;o.color=input.lit;o.groupShade=input.shade;o.groupLayers=float2(fmod(floor(input.shade.w*16),16),fmod(floor(input.shade.w*256),16));o.groupShade.w=floor(input.shade.w);o.groupParams=input.parameters;o.groupEmission=input.emission;o.groupSizes=input.sizes;return o;}
  ENDCG
 }
 Pass {
  Name "ShadowCaster" Tags {"LightMode"="ShadowCaster"}
  Cull [_CullMode] ZWrite On ZTest LEqual
  CGPROGRAM
  #pragma target 3.5
  #pragma multi_compile_instancing
  #pragma vertex WebShadow
  #pragma fragment ShadowFragment
  #pragma multi_compile_shadowcaster
  #pragma multi_compile _ _ALPHATEST_ON _ALPHABLEND_ON
  #include "UnityCG.cginc"
  #include "WebSkin.cginc"
  #include "WebGroupedInput.cginc"
  UNITY_DECLARE_TEX2DARRAY(_GroupMain);float4 _GroupMainStep,_MainTex_ST;
  struct ShadowOutput {V2F_SHADOW_CASTER;float4 uv:TEXCOORD1;float3 parameters:TEXCOORD2;};
  ShadowOutput WebShadow(GroupInput input){appdata_full v=GroupSkin(input);ShadowOutput o;o.uv=float4(TRANSFORM_TEX(input.uv,_MainTex),input.uv.zw);o.parameters=float3(floor(input.shade.w),input.lit.a,input.parameters.z);TRANSFER_SHADOW_CASTER_NORMALOFFSET(o) return o;}
  float4 ShadowFragment(ShadowOutput i):SV_Target{
  #if defined(_ALPHATEST_ON) || defined(_ALPHABLEND_ON)
   clip(UNITY_SAMPLE_TEX2DARRAY(_GroupMain,float3(frac(i.uv.xy)*i.uv.zw+_GroupMainStep.xy,i.parameters.x)).a*i.parameters.y-i.parameters.z);
  #endif
  SHADOW_CASTER_FRAGMENT(i)
  }
  ENDCG
 }
 }
 Fallback Off
}
