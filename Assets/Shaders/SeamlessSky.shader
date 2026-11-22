Shader "Stormfall/SeamlessSky"
{
    Properties
    {
        _Tint ("Tint", Color) = (.5,.5,.5,1)
        [Gamma] _Exposure ("Exposure", Range(0,8)) = 1
        _Rotation ("Rotation", Range(0,360)) = 0
        _Night ("Night environment", Float) = 0
        [NoScaleOffset] _MainTex ("HDR panorama", 2D) = "grey" {}
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            half4 _MainTex_HDR, _Tint;
            half _Exposure;
            float _Rotation, _Night;
            struct v2f { float4 position:SV_POSITION; float3 direction:TEXCOORD0; };
            v2f vert(appdata_base v)
            {
                v2f o;float angle=_Rotation*UNITY_PI/180;float sn,cs;sincos(angle,sn,cs);
                float2 rotated=mul(float2x2(cs,-sn,sn,cs),v.vertex.xz);
                o.position=UnityObjectToClipPos(float4(rotated.x,v.vertex.y,rotated.y,1));o.direction=v.vertex.xyz;return o;
            }
            half4 frag(v2f i):SV_Target
            {
                float3 direction=normalize(i.direction);
                float horizon=pow(1-saturate(direction.y),3);
                float3 night=lerp(float3(.0015,.003,.009),float3(.012,.019,.035),horizon);
                float moon=dot(direction,normalize(float3(.52,.53,-.67)));
                night+=float3(.65,.76,1)*smoothstep(.99965,.99985,moon)*1.5;
                // Stable spherical stars: no screen-space grain and no panorama seam.
                float3 cell=floor(direction*900);
                float star=frac(sin(dot(cell,float3(12.9898,78.233,39.425)))*43758.5453);
                night+=step(.9994,star)*smoothstep(.05,.25,direction.y)*.12;

                float2 uv=float2(.5-atan2(direction.z,direction.x)/(2*UNITY_PI),1-acos(clamp(direction.y,-1,1))/UNITY_PI);
                // atan2 jumps by 2*pi at the panorama seam. Implicit derivatives select
                // the coarsest HDR mip there (including the bright sun), drawing a dotted white line.
                float2 dx=ddx(uv),dy=ddy(uv);dx.x-=round(dx.x);dy.x-=round(dy.x);
                half3 color=DecodeHDR(tex2Dgrad(_MainTex,uv,dx,dy),_MainTex_HDR);
                return half4(lerp(color*_Tint.rgb*unity_ColorSpaceDouble.rgb*_Exposure,night,saturate(_Night)),1);
            }
            ENDCG
        }
    }
    Fallback Off
}
