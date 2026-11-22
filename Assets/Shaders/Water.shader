Shader "Stormfall/Water"
{
    Properties
    {
        _ShallowColor("WaterScenes refraction tint",Color)=(.6157535,.80695236,.7983804,1)
        _DeepColor("WaterScenes scattering tint",Color)=(.0072250944,.086332254,.2243641,1)
        _FoamTex("WaterScenes surface foam",2D)="gray"{}
        _WaveNormal("WaterScenes breaking wave normal",2D)="bump"{}
        _AbsorptionDistance("Absorption distance (metres)",Float)=3.6
        _FoamAmount("Foam amount",Range(0,1))=.934
        _FoamTiling("Foam world tiling",Float)=.2
    }
    SubShader
    {
        Tags {"Queue"="Transparent-30" "RenderType"="Transparent"}
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            Tags {"LightMode"="ForwardBase"}
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "AutoLight.cginc"
            sampler2D _FoamTex,_WaveNormal;
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            float4 _ShallowColor,_DeepColor;
            float _AbsorptionDistance,_FoamAmount,_FoamTiling;
            struct appdata {float4 vertex:POSITION;float3 normal:NORMAL;float2 texcoord1:TEXCOORD1;};
            struct v2f {float4 pos:SV_POSITION;float3 world:TEXCOORD0;float4 screen:TEXCOORD1;UNITY_FOG_COORDS(2) SHADOW_COORDS(3)};
            v2f vert(appdata v)
            {
                v2f o;float3 world=mul(unity_ObjectToWorld,v.vertex).xyz;float2 p=world.xz;
                float fade=1-smoothstep(80,175,distance(p,_WorldSpaceCameraPos.xz));
                float wave=sin(dot(p,float2(.15,.105))+_Time.y*1.25)*.13+sin(dot(p,float2(-.29,.21))-_Time.y*1.7)*.055;
                world.y+=wave*fade;v.vertex=mul(unity_WorldToObject,float4(world,1));
                o.world=world;o.pos=UnityWorldToClipPos(world);o.screen=ComputeScreenPos(o.pos);COMPUTE_EYEDEPTH(o.screen.z);
                UNITY_TRANSFER_FOG(o,o.pos);TRANSFER_SHADOW(o);return o;
            }
            fixed4 frag(v2f i):SV_Target
            {
                float2 p=i.world.xz;float time=_Time.y;
                float3 view=normalize(_WorldSpaceCameraPos-i.world);float distanceToCamera=distance(_WorldSpaceCameraPos,i.world);
                float scene=LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture,UNITY_PROJ_COORD(i.screen)));
                float depth=max(0,(scene-i.screen.z)*max(.15,abs(view.y)));
                float shallow=exp(-depth/max(.1,_AbsorptionDistance));
                float2 ripple=UnpackNormal(tex2D(_WaveNormal,p*.035+float2(time*.012,-time*.008))).xy;
                float2 detail=UnpackNormal(tex2D(_WaveNormal,float2(-p.y,p.x)*.09+float2(time*.021,time*.007))).xy;
                float2 slope=cos(dot(p,float2(.15,.105))+time*1.25)*float2(.0195,.01365)+cos(dot(p,float2(-.29,.21))-time*1.7)*float2(-.01595,.01155);
                float normalFade=lerp(1,.35,smoothstep(100,600,distanceToCamera));
                float3 normal=normalize(float3((-slope.x+ripple.x*.16+detail.x*.035)*normalFade,1,(-slope.y+ripple.y*.16+detail.y*.035)*normalFade));
                if(view.y<0)normal=-normal;
                float fresnel=.02+.98*pow(1-saturate(dot(normal,view)),5);
                float3 lightDir=normalize(_WorldSpaceLightPos0.xyz);float attenuation=SHADOW_ATTENUATION(i);
                float3 ambient=max(.018,ShadeSH9(float4(0,1,0,1)));
                float3 illumination=ambient*.65+_LightColor0.rgb*(.12+.32*saturate(dot(normal,lightDir))*attenuation);
                float3 water=lerp(_DeepColor.rgb,_ShallowColor.rgb*.42,shallow)*illumination;
                float3 reflected=reflect(-view,normal);
                float roughness=lerp(.18344,.47971,smoothstep(100,600,distanceToCamera));
                half4 encoded=UNITY_SAMPLE_TEXCUBE_LOD(unity_SpecCube0,reflected,roughness*6);
                float3 environment=DecodeHDR(encoded,unity_SpecCube0_HDR);
                water=lerp(water,environment,saturate(.08+fresnel*.8));
                float glint=pow(saturate(dot(normal,normalize(view+lightDir))),lerp(420,100,roughness));
                water+=_LightColor0.rgb*glint*attenuation*.85;
                float foamPattern=tex2D(_FoamTex,p*_FoamTiling+float2(time*.018,time*.009)).r;
                float crest=sin(depth*2.8-time*1.7+foamPattern*3)*.5+.5;
                float foam=(1-smoothstep(.12,2.4,depth))*smoothstep(.30,.78,foamPattern+crest*.24)*_FoamAmount;
                foam*=smoothstep(0,.12,depth);water=lerp(water,illumination*.96,foam);
                float alpha=saturate(.22+(1-shallow)*.72+fresnel*.22+foam*.65);
                fixed4 color=fixed4(water,alpha);UNITY_APPLY_FOG(i.fogCoord,color);return color;
            }
            ENDCG
        }
    }
    Fallback Off
}
