Shader "Stormfall/WebCharacterSkin"
{
    Properties
    {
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
  #pragma target 3.0
  #pragma multi_compile_instancing
  #pragma vertex WebVertex
  #pragma fragment frag_forward
  #pragma multi_compile_fwdbase
  #pragma multi_compile_fog
  #pragma multi_compile _ _ALPHATEST_ON _ALPHABLEND_ON
  #pragma multi_compile _ _NORMALMAP
  #include "Packages/com.vrmc.univrm/MToon/Shaders/MToonSM3.cginc"
  #include "WebSkin.cginc"
  v2f WebVertex(appdata_full v){SkinVertex(v);return vert_forward_base(v);}
  ENDCG
 }
 Pass {
  Name "ShadowCaster" Tags {"LightMode"="ShadowCaster"}
  Cull [_CullMode] ZWrite On ZTest LEqual
  CGPROGRAM
  #pragma target 3.0
  #pragma multi_compile_instancing
  #pragma vertex WebShadow
  #pragma fragment ShadowFragment
  #pragma multi_compile_shadowcaster
  #pragma multi_compile _ _ALPHATEST_ON _ALPHABLEND_ON
  #include "UnityCG.cginc"
  #include "WebSkin.cginc"
  sampler2D _MainTex;float4 _MainTex_ST,_Color;float _Cutoff;
  struct ShadowOutput {V2F_SHADOW_CASTER;float2 uv:TEXCOORD1;};
  ShadowOutput WebShadow(appdata_full v){SkinVertex(v);ShadowOutput o;o.uv=TRANSFORM_TEX(v.texcoord,_MainTex);TRANSFER_SHADOW_CASTER_NORMALOFFSET(o) return o;}
  float4 ShadowFragment(ShadowOutput i):SV_Target{
  #if defined(_ALPHATEST_ON) || defined(_ALPHABLEND_ON)
   clip(tex2D(_MainTex,i.uv).a*_Color.a-_Cutoff);
  #endif
  SHADOW_CASTER_FRAGMENT(i)
  }
  ENDCG
 }
 }
 Fallback Off
}
