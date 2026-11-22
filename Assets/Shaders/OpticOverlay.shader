Shader "Hidden/Stormfall/OpticOverlay"
{
    Properties { _MainTex("Scene",2D)="white"{} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;float _Mode,_Aspect,_Pixel;
            float reticleLine(float distance,float halfWidth){return 1-smoothstep(halfWidth-_Pixel*.5,halfWidth+_Pixel*.5,distance);}
            fixed4 frag(v2f_img i):SV_Target
            {
                fixed4 color=tex2D(_MainTex,i.uv);float2 p=(i.uv-.5)*float2(_Aspect,1);float radius=length(p);
                if(_Mode>2.5)
                {
                    float edge=smoothstep(.401,.405,radius);color.rgb=lerp(color.rgb,float3(.008,.01,.012),edge);
                    float ring=(1-smoothstep(.397,.400,radius))*smoothstep(.394,.397,radius);
                    color.rgb=lerp(color.rgb,float3(.15,.16,.17),ring*.8);
                    float cross=max(reticleLine(abs(p.x),.00065),reticleLine(abs(p.y),.00065));
                    cross*=step(.009,radius)*(1-smoothstep(.385,.39,radius));
                    color.rgb=lerp(color.rgb,float3(.025,.027,.028),cross*.92);
                    // Reference marks are visual spacing aids, not a fabricated ballistic calibration.
                    for(int tick=1;tick<=4;tick++)
                    {float mark=reticleLine(abs(p.y+tick*.04),.00065)*step(abs(p.x),.006);color.rgb=lerp(color.rgb,float3(.025,.027,.028),mark*.9);}
                }
                float dot=reticleLine(radius,.0016);
                if(_Mode>1.5&&_Mode<2.5)dot=max(dot,reticleLine(abs(radius-.013),.0009));
                color.rgb=lerp(color.rgb,float3(1,.035,.012),dot);return color;
            }
            ENDCG
        }
    }
    Fallback Off
}
