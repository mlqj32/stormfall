using System.Collections.Generic;
using UnityEngine;

namespace Stormfall
{
    // Resolution-independent presentation primitives; all controls retain native GUI hit testing.
    public sealed class StormUITheme
    {
        public static readonly Color Paper=new Color(.94f,.95f,.92f),Muted=new Color(.65f,.70f,.70f),Gold=new Color(.91f,.74f,.40f),Ink=new Color(.035f,.047f,.055f,.94f),Line=new Color(.65f,.73f,.75f,.18f),Blue=new Color(.45f,.76f,.83f),Red=new Color(.95f,.36f,.28f);
        public static readonly Color UnavailableName=new Color(.69f,.72f,.73f),UnavailableReason=new Color(1,.56f,.48f);
        readonly Font body,numbers;readonly Texture2D rounded,gradient,vertical;
        readonly Dictionary<int,GUIStyle> styles=new Dictionary<int,GUIStyle>();
        readonly Dictionary<int,Texture2D> rings=new Dictionary<int,Texture2D>();
        readonly Dictionary<string,float> hover=new Dictionary<string,float>();
        public StormUITheme()
        {
            body=Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei UI","Microsoft YaHei","Arial"},24);
            numbers=Font.CreateDynamicFontFromOSFont(new[]{"Bahnschrift","Segoe UI","Arial"},32);
            const int n=64;rounded=new Texture2D(n,n,TextureFormat.RGBA32,false);var pixels=new Color[n*n];
            for(int y=0;y<n;y++)for(int x=0;x<n;x++){float dx=Mathf.Max(8-x,x-55),dy=Mathf.Max(8-y,y-55);float d=new Vector2(Mathf.Max(0,dx),Mathf.Max(0,dy)).magnitude;pixels[y*n+x]=new Color(1,1,1,Mathf.Clamp01(8.5f-d));}rounded.SetPixels(pixels);rounded.Apply();
            gradient=new Texture2D(256,1,TextureFormat.RGBA32,false);vertical=new Texture2D(1,256,TextureFormat.RGBA32,false);
            for(int i=0;i<256;i++){float t=i/255f;gradient.SetPixel(i,0,new Color(1,1,1,Mathf.Pow(1-t,1.3f)));vertical.SetPixel(0,i,new Color(1,1,1,Mathf.Pow(1-t,1.3f)));}gradient.Apply();vertical.Apply();
        }
        // A minimap circle used to issue 48 separately transformed GUI draws.
        // Cache a smooth ring with <5% width quantization; one quad preserves the
        // center/radius, including high-DPI scaling and the full tactical map.
        public void Ring(Vector2 center,float radius,Color color,float thickness)
        {
            if(Event.current.type!=EventType.Repaint||radius<=0||thickness<=0)return;
            int key=Mathf.Clamp(Mathf.RoundToInt(Mathf.Log(thickness/radius,2)*8),-72,0);
            float ratio=Mathf.Pow(2,key/8f),texRadius=255/(1+ratio*.5f);
            if(!rings.TryGetValue(key,out var texture))
            {
                const int n=512;var pixels=new Color32[n*n];float halfWidth=texRadius*ratio*.5f;
                for(int y=0;y<n;y++)for(int x=0;x<n;x++)
                {
                    float dx=x+.5f-n*.5f,dy=y+.5f-n*.5f;
                    byte alpha=(byte)Mathf.RoundToInt(255*Mathf.Clamp01(halfWidth+.6f-Mathf.Abs(Mathf.Sqrt(dx*dx+dy*dy)-texRadius)));
                    pixels[y*n+x]=new Color32(255,255,255,alpha);
                }
                texture=new Texture2D(n,n,TextureFormat.RGBA32,false){name="HUD ring "+key,wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
                texture.SetPixels32(pixels);texture.Apply(false,true);rings.Add(key,texture);
            }
            float extent=radius*256/texRadius;GUI.color=color;GUI.DrawTexture(new Rect(center.x-extent,center.y-extent,extent*2,extent*2),texture);GUI.color=Color.white;
        }
        public void Fill(Rect r,Color c){GUI.color=c;GUI.DrawTexture(r,Texture2D.whiteTexture);GUI.color=Color.white;}
        public void Panel(Rect r,Color c){GUI.color=Color.white;GUI.DrawTexture(r,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,c,0,7);}
        public void Rule(float x,float y,float w){Fill(new Rect(x,y,w,1),Line);}
        public void Notice(Rect r,string text,int size,Color color,bool bold=false)
        {
            Panel(r,new Color(.018f,.028f,.038f,.86f));
            Label(new Rect(r.x+12,r.y+3,r.width-24,r.height-6),text,size,color,bold,TextAnchor.MiddleCenter,false,true,true);
        }
        public void Fade(Rect r,Color c,bool up=false,bool flip=false){GUI.color=c;if(flip)GUI.DrawTextureWithTexCoords(r,vertical,new Rect(0,1,1,-1));else GUI.DrawTexture(r,up?vertical:gradient);GUI.color=Color.white;}
        GUIStyle TextStyle(int size,bool bold,TextAnchor align,bool numeric,bool wrap)
        {
            int key=(size<<7)|(wrap?64:0)|((int)align<<2)|(bold?2:0)|(numeric?1:0);
            if(!styles.TryGetValue(key,out var style)){style=new GUIStyle{font=numeric?numbers:body,fontSize=size,fontStyle=bold?FontStyle.Bold:FontStyle.Normal,alignment=align,richText=false,wordWrap=wrap,padding=new RectOffset(0,0,0,0)};styles[key]=style;}
            return style;
        }
        public float TextWidth(string text,int size,bool bold=false)=>TextStyle(size,bold,TextAnchor.MiddleLeft,false,false).CalcSize(new GUIContent(text)).x;
        public void Label(Rect r,string text,int size,Color color,bool bold=false,TextAnchor align=TextAnchor.UpperLeft,bool numeric=false,bool shadow=false,bool wrap=false)
        {
            var style=TextStyle(size,bold,align,numeric,wrap);
            if(shadow){style.normal.textColor=new Color(0,0,0,.75f);GUI.Label(new Rect(r.x+1,r.y+2,r.width,r.height),text,style);}
            style.normal.textColor=color;GUI.Label(r,text,style);
        }
        public bool Button(Rect r,string title,string id,bool primary=false,bool selected=false)
        {
            bool over=r.Contains(Event.current.mousePosition);hover.TryGetValue(id,out float value);
            if(Event.current.type==EventType.Repaint){value=Mathf.MoveTowards(value,over?1:0,Time.unscaledDeltaTime*9);hover[id]=value;}
            Color background=primary?Color.Lerp(Gold,new Color(1,.86f,.57f),value):Color.Lerp(selected?new Color(.22f,.23f,.20f,.98f):new Color(.10f,.13f,.14f,.85f),new Color(.22f,.26f,.27f,.98f),value);
            Panel(r,background);if(selected&&!primary)Fill(new Rect(r.x,r.y+8,3,r.height-16),Gold);
            Label(r,title,primary?22:15,primary?Ink:Paper,primary,TextAnchor.MiddleCenter);
            if(GUI.Button(r,GUIContent.none,GUIStyle.none)){if(StormFX.I)StormFX.I.Reload();return true;}return false;
        }
        public void Key(float x,float y,string text,float w=27,bool enabled=true)
        {Panel(new Rect(x,y,w,24),new Color(.10f,.13f,.14f,.85f));Label(new Rect(x,y,w,23),text,12,enabled?Paper:Muted,true,TextAnchor.MiddleCenter,true);}
        public void Icon(Rect r,string kind,Color c)
        {
            // Small, purpose-built silhouettes avoid missing Unicode glyphs and mixed icon styles.
            Vector2 o=r.position;float s=r.width/24;
            System.Action<float,float,float,float> box=(x,y,w,h)=>Fill(new Rect(o.x+x*s,o.y+y*s,w*s,h*s),c);
            if(kind=="health"){box(9,3,6,18);box(3,9,18,6);}
            else if(kind=="shield"){box(4,3,16,3);box(4,6,3,11);box(17,6,3,11);box(7,16,10,3);box(10,19,4,3);}
            else if(kind=="grenade"){Panel(new Rect(o.x+5*s,o.y+8*s,14*s,14*s),c);box(9,3,6,5);box(13,4,7,2);}
            else if(kind=="vest"){box(5,2,5,6);box(14,2,5,6);box(3,8,18,14);box(10,7,4,15);}
            else if(kind=="helmet"){box(7,3,10,3);box(3,6,18,10);box(2,16,20,3);box(17,18,4,4);}
            else if(kind=="crate"){box(2,5,20,17);box(0,3,24,4);box(10,3,4,19);}
            else if(kind=="fist"){Panel(new Rect(o.x+4*s,o.y+5*s,16*s,12*s),c);box(7,16,10,7);box(2,10,4,7);for(int i=0;i<4;i++)box(4+i*4,2,3,5);}
            else if(kind=="gun"){box(2,7,15,5);box(17,8,7,2);box(1,8,4,8);box(10,12,4,7);box(8,5,6,2);}
            else if(kind=="air"){box(10,2,4,20);box(2,9,20,4);box(6,18,12,3);}
            else if(kind=="swim"){box(10,3,5,5);box(4,10,15,3);box(6,8,3,6);for(int i=0;i<3;i++)box(i*8,18+(i%2)*2,7,2);}
            else{box(3,3,18,2);box(3,19,18,2);box(3,3,2,18);box(19,3,2,18);}
        }
        public float Slider(Rect r,float value,float min,float max)
        {
            Fill(new Rect(r.x,r.center.y-2,r.width,4),Line);float t=Mathf.InverseLerp(min,max,value);Fill(new Rect(r.x,r.center.y-2,r.width*t,4),Gold);Panel(new Rect(r.x+r.width*t-6,r.center.y-8,12,16),Paper);
            int id=GUIUtility.GetControlID(FocusType.Passive,r);var e=Event.current;
            if(e.type==EventType.MouseDown&&r.Contains(e.mousePosition)){GUIUtility.hotControl=id;e.Use();}
            if(GUIUtility.hotControl==id&&(e.type==EventType.MouseDrag||e.type==EventType.MouseDown||e.type==EventType.Used))value=Mathf.Lerp(min,max,Mathf.Clamp01((e.mousePosition.x-r.x)/r.width));
            if(e.type==EventType.MouseUp&&GUIUtility.hotControl==id){GUIUtility.hotControl=0;e.Use();}return value;
        }
        public void Dispose(){Object.Destroy(rounded);Object.Destroy(gradient);Object.Destroy(vertical);Object.Destroy(body);Object.Destroy(numbers);foreach(var ring in rings.Values)if(ring)Object.Destroy(ring);rings.Clear();}
    }
}
