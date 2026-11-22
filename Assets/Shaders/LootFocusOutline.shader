Shader "Hidden/Stormfall/LootFocusOutline"
{
    // Graphics.Blit binds the scene through a material property. Without this,
    // the composite samples Unity's default gray texture instead of the scene.
    Properties
    {
        _MainTex ("Scene", 2D) = "white" {}
        _FocusMask ("Selected silhouette", 2D) = "black" {}
        _OutlineColor ("Outline color", Color) = (1,.77,.19,1)
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            struct v2f {float4 pos:SV_POSITION;float4 screen:TEXCOORD0;float eye:TEXCOORD1;};
            v2f vert(appdata_base v)
            {
                v2f o;o.pos=UnityObjectToClipPos(v.vertex);o.screen=ComputeScreenPos(o.pos);
                o.eye=-UnityObjectToViewPos(v.vertex).z;return o;
            }
            fixed4 frag(v2f i):SV_Target
            {
                float depth=LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture,UNITY_PROJ_COORD(i.screen)));
                clip(depth+.025-i.eye);return 1;
            }
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex,_FocusMask;float4 _FocusMask_TexelSize;fixed4 _OutlineColor;
            fixed4 frag(v2f_img i):SV_Target
            {
                float2 maskUV=i.uv;
                float2 pixel=_FocusMask_TexelSize.xy*2;
                float centre=tex2D(_FocusMask,maskUV).r;float edge=0;
                [unroll] for(int x=-1;x<=1;x++) [unroll] for(int y=-1;y<=1;y++)
                    edge=max(edge,tex2D(_FocusMask,maskUV+float2(x,y)*pixel).r);
                fixed4 scene=tex2D(_MainTex,i.uv);
                scene.rgb=lerp(scene.rgb,_OutlineColor.rgb,saturate(edge-centre));return scene;
            }
            ENDCG
        }
    }
}
