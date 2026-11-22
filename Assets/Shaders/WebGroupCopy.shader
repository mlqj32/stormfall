Shader "Hidden/Stormfall/WebGroupCopy" { Properties {_MainTex("Source",2D)="white"{}} SubShader {Pass {ZTest Always Cull Off ZWrite Off
 CGPROGRAM
 #pragma vertex vert_img
 #pragma fragment frag
 #pragma target 3.5
 #include "UnityCG.cginc"
 sampler2D _MainTex;float4 _SourceSize,_TargetSize;
 float4 frag(v2f_img i):SV_Target{return tex2Dlod(_MainTex,float4((i.uv*_TargetSize.xy-1)/_SourceSize.xy,0,0));}
 ENDCG
 } } Fallback Off }
