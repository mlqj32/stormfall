using System.Collections.Generic;
using UnityEngine;

namespace Stormfall
{
    public class StormFX : MonoBehaviour
    {
        public static StormFX I;
        public Material additive,smokeMaterial;
        ParticleSystem sparks,smoke,hitMist;
        public int CharacterImpacts{get;private set;}
        class Ray {public LineRenderer line;public float life,max;public Color color;public bool moving;public Vector3 start,end;}
        class Ring {public LineRenderer line;public float age,duration,size;public Vector3 p;public Color color;}
        readonly List<Ray> rays=new List<Ray>();readonly List<Ring> rings=new List<Ring>();
        readonly List<Light> lights=new List<Light>();readonly List<float> lightTimes=new List<float>();
        int cursor;
        public float shake;
        AudioSource[] audioPool;int soundCursor,gunCursor;
        AudioClip[] guns,steps;AudioClip boom,pickup,hit,reload,bombWarning;
        AudioClip dressing,charging,medicalDone,shieldDone,pin,throwSound;
        public AudioClip TreatmentLoop(bool shield)=>shield?charging:dressing;
        public void ItemCue(int cue){Play(cue==0?medicalDone:cue==1?shieldDone:cue==2?pin:throwSound,Vector3.zero,.26f,0,1);}
        public void ItemCueAt(int cue,Vector3 position){Play(cue==0?medicalDone:cue==1?shieldDone:cue==2?pin:throwSound,position,.2f,1,1);}
        public AudioSource ambience;

        public void Init()
        {
            I=this;var tex=new Texture2D(32,32,TextureFormat.RGBA32,false);var pixels=new Color[1024];
            for(int y=0;y<32;y++)for(int x=0;x<32;x++){float d=Vector2.Distance(new Vector2(x,y),new Vector2(15.5f,15.5f))/16;pixels[y*32+x]=new Color(1,1,1,Mathf.Pow(Mathf.Clamp01(1-d),2));}tex.SetPixels(pixels);tex.Apply();
            additive=new Material(Shader.Find("Legacy Shaders/Particles/Additive"));additive.mainTexture=tex;
            smokeMaterial=new Material(Shader.Find("Legacy Shaders/Particles/Alpha Blended"));smokeMaterial.mainTexture=tex;
            sparks=Particles("Pooled HDR sparks",additive,6500,false);smoke=Particles("Pooled volumetric dust",smokeMaterial,1600,true);
            hitMist=Particles("Pooled character hit mist",smokeMaterial,512,true);
            var hitMain=hitMist.main;hitMain.gravityModifier=0;
            var hitSize=hitMist.sizeOverLifetime;hitSize.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,.9f,1,1.5f));
            for(int i=0;i<120;i++){var go=new GameObject("Pooled tracer");go.transform.SetParent(transform);var l=go.AddComponent<LineRenderer>();l.sharedMaterial=additive;l.positionCount=2;l.enabled=false;l.widthMultiplier=.035f;rays.Add(new Ray{line=l});}
            for(int i=0;i<18;i++){var l=new GameObject("Shockwave ring").AddComponent<LineRenderer>();l.transform.SetParent(transform);l.sharedMaterial=additive;l.positionCount=65;l.enabled=false;l.widthMultiplier=.12f;rings.Add(new Ring{line=l});}
            for(int i=0;i<8;i++){var l=new GameObject("Pooled combat light").AddComponent<Light>();l.transform.SetParent(transform);l.type=LightType.Point;l.enabled=false;lights.Add(l);lightTimes.Add(0);}
            audioPool=new AudioSource[40];for(int i=0;i<audioPool.Length;i++){var sound=new GameObject("Pooled spatial audio");sound.transform.SetParent(transform);audioPool[i]=sound.AddComponent<AudioSource>();audioPool[i].rolloffMode=AudioRolloffMode.Linear;audioPool[i].minDistance=3;audioPool[i].maxDistance=150;}
            guns=new AudioClip[Weapon.All.Length];for(int i=0;i<guns.Length;i++){var w=Weapon.All[i];guns[i]=MakeSound("Weapon / "+w.name,w.Scoped?.34f:w.pellets>1?.3f:.22f,Mathf.Max(40,110-w.damage*.5f),7,i+4);}
            boom=MakeSound("Explosion",1.6f,45,2,48);pickup=MakeSound("Pickup",.25f,680,15,5);hit=MakeSound("Hit confirmation",.07f,1400,35,3);reload=MakeSound("Magazine",.2f,360,18,7);
            dressing=TreatmentSound(false);charging=TreatmentSound(true);medicalDone=MakeSound("Dressing secured",.32f,820,8,77);shieldDone=MakeSound("Shield charged",.5f,1250,5,78);pin=MakeSound("Grenade pin click",.18f,1800,24,79);throwSound=MakeSound("Grenade release",.18f,160,17,80);
            steps=new AudioClip[]{MakeSound("Footstep heel",.105f,78,26,11),MakeSound("Footstep grit",.095f,96,30,29),MakeSound("Footstep soft",.125f,64,22,47)};
            ambience=gameObject.AddComponent<AudioSource>();ambience.clip=Ambient();ambience.loop=true;ambience.volume=.14f;ambience.Play();
        }
        // This pool outlives matchRoot. Explicitly end every old battle voice and effect.
        // Ambience belongs to the menu as well, so it must not be stopped here.
        public void ResetMatchEffects()
        {
            if(audioPool!=null)foreach(var source in audioPool)if(source){source.Stop();source.clip=null;}
            soundCursor=gunCursor=cursor=CharacterImpacts=0;shake=0;
            if(sparks)sparks.Clear(true);if(smoke)smoke.Clear(true);if(hitMist)hitMist.Clear(true);
            foreach(var ray in rays){ray.life=0;ray.line.enabled=false;}
            foreach(var ring in rings){ring.age=0;ring.line.enabled=false;}
            for(int i=0;i<lights.Count;i++){lightTimes[i]=0;lights[i].enabled=false;}
        }
        ParticleSystem Particles(string n,Material mat,int count,bool dust)
        {
            var ps=new GameObject(n).AddComponent<ParticleSystem>();ps.transform.SetParent(transform);var m=ps.main;m.loop=true;m.playOnAwake=false;m.simulationSpace=ParticleSystemSimulationSpace.World;m.maxParticles=count;m.startLifetime=1;m.startSpeed=1;m.startSize=.2f;m.gravityModifier=dust?-.08f:.7f;
            var e=ps.emission;e.enabled=false;var shape=ps.shape;shape.enabled=false;var color=ps.colorOverLifetime;color.enabled=true;var grad=new Gradient();grad.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(1,0),new GradientAlphaKey(.8f,.25f),new GradientAlphaKey(0,1)});color.color=grad;
            var size=ps.sizeOverLifetime;size.enabled=true;size.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,dust?.4f:1,1,dust?1.4f:0));
            var r=ps.GetComponent<ParticleSystemRenderer>();r.sharedMaterial=mat;r.renderMode=ParticleSystemRenderMode.Billboard;r.sortMode=ParticleSystemSortMode.Distance;
            ps.Play();return ps;
        }
        public void Burst(Vector3 p,Color c,int count,float speed,float size,float duration=.7f,bool dust=false)
        {
            for(int i=0;i<count;i++){var ep=new ParticleSystem.EmitParams{position=p+Random.insideUnitSphere*.12f,velocity=Random.insideUnitSphere*speed+Vector3.up*speed*.23f,startColor=c,startSize=Random.Range(size*.5f,size),startLifetime=Random.Range(duration*.45f,duration)};(dust?smoke:sparks).Emit(ep,1);}
        }
        public void Trace(Vector3 a,Vector3 b,Color color,float width=.035f,float duration=.075f)
        {var r=rays[cursor++%rays.Count];r.moving=false;r.life=r.max=duration;r.color=color;r.line.enabled=true;r.line.SetPosition(0,a);r.line.SetPosition(1,b);r.line.widthMultiplier=width;r.line.startColor=color;r.line.endColor=color;}
        public static float VisualBulletSpeed(WeaponClass category)=>category==WeaponClass.Pistol?360:category==WeaponClass.SMG?420:category==WeaponClass.Shotgun?400:category==WeaponClass.Sniper?850:780;
        public static void TracerSegment(Vector3 start,Vector3 end,float elapsed,float speed,out Vector3 tail,out Vector3 tip)
        {Vector3 path=end-start;float distance=path.magnitude;Vector3 direction=distance>.001f?path/distance:Vector3.forward;float head=Mathf.Min(distance,Mathf.Max(0,elapsed)*speed);tip=start+direction*head;tail=start+direction*Mathf.Max(0,head-5);}
        public void BulletTrace(Vector3 start,Vector3 end,WeaponClass category)
        {
            float distance=Vector3.Distance(start,end);if(distance<.05f)return;
            var r=rays[cursor++%rays.Count];r.moving=true;r.start=start;r.end=end;r.life=r.max=distance/VisualBulletSpeed(category);
            r.color=new Color(1.5f,1.15f,.65f,.6f);r.line.enabled=true;r.line.widthMultiplier=.017f;
            TracerSegment(start,end,Mathf.Min(r.max,.008f),distance/r.max,out var tail,out var tip);
            r.line.SetPosition(0,tail);r.line.SetPosition(1,tip);r.line.startColor=r.color;r.line.endColor=r.color;
        }
        public void Flash(Vector3 p,Color color,float power=3,float range=7)
        {for(int i=0;i<lights.Count;i++)if(lightTimes[i]<=0){lightTimes[i]=.12f;lights[i].transform.position=p;lights[i].color=color;lights[i].intensity=power;lights[i].range=range;lights[i].enabled=true;break;}}
        public void Muzzle(Vector3 p,Vector3 dir,Color c,bool player)
        {Burst(p,c*2,10,2,.24f,.07f);Trace(p,p+dir*.65f,c*3,.16f,.045f);if(player){Flash(p,c,2.5f,5);shake=Mathf.Max(shake,.045f);}}
        public static float CharacterImpactSize(float distance,float fieldOfView,float pixelHeight)
        {return Mathf.Clamp(distance*2*Mathf.Tan(fieldOfView*Mathf.Deg2Rad*.5f)*7/Mathf.Max(1,pixelHeight),.26f,.72f);}
        public void Impact(Vector3 p,Vector3 normal,bool flesh,bool armor,bool head=false)
        {
            if(flesh)
            {
                CharacterImpacts++;var cam=StormGame.I?StormGame.I.cam:null;
                float size=cam?CharacterImpactSize(Vector3.Distance(cam.transform.position,p),cam.fieldOfView,cam.pixelHeight):.32f;
                Vector3 outward=normal.sqrMagnitude>.01f?normal.normalized:Vector3.up;
                Vector3 center=p+outward*.09f;
                // Actual impact only: world-space particles use normal depth testing,
                // expire quickly and never attach a tracker or reveal an occluded actor.
                for(int i=0;i<11;i++)
                {
                    var ep=new ParticleSystem.EmitParams{position=center+Random.insideUnitSphere*size*.12f,velocity=outward*Random.Range(.3f,.8f)+Random.insideUnitSphere*.6f,
                        startColor=head?new Color(.52f,1,.72f,.95f):new Color(.20f,.92f,.49f,.86f),startSize=size*Random.Range(.65f,1.1f),startLifetime=Random.Range(.18f,.28f)};
                    hitMist.Emit(ep,1);
                }
                if(armor)Burst(center,new Color(.15f,.65f,1.6f),6,1.6f,size*.35f,.18f);
                return;
            }
            Color c=armor?new Color(.1f,.8f,2):new Color(1,.65f,.2f);Burst(p+normal*.04f,c,armor?23:12,armor?4:2,.16f,.42f);
            if(!armor)Burst(p,new Color(.38f,.35f,.3f,.5f),6,1,.55f,.8f,true);
        }
        public void RingAt(Vector3 p,float size,Color c,float duration=.65f)
        {foreach(var r in rings)if(!r.line.enabled){r.p=p;r.size=size;r.color=c;r.duration=duration;r.age=0;r.line.enabled=true;break;}}
        public void Explosion(Vector3 p,float scale=1)
        {
            Burst(p,new Color(4,1.7f,.25f),110,13*scale,1.1f*scale,.9f);Burst(p,new Color(1.8f,.6f,.08f),70,8*scale,2.8f*scale,.55f);
            Burst(p,new Color(.16f,.19f,.2f,.75f),55,5*scale,6*scale,4,true);Burst(p,new Color(.6f,.52f,.4f,.5f),50,10*scale,2,2,true);
            RingAt(p+Vector3.up*.2f,18*scale,new Color(2,.65f,.12f),.7f);Flash(p+Vector3.up*2,new Color(1,.45f,.12f),12,25*scale);Play(boom,p,1,1);if(StormGame.I&&StormGame.I.player)shake=Mathf.Max(shake,Mathf.Clamp01(1-Vector3.Distance(p,StormGame.I.player.transform.position)/60)*.6f);
        }
        public void ShieldBreak(Vector3 p){Burst(p,new Color(.1f,1.7f,3),55,8,.27f,.85f);RingAt(p,3,Color.cyan,.4f);}
        public void Lightning(Vector3 a,Vector3 b)
        {Vector3 last=a;for(int i=1;i<=12;i++){Vector3 next=Vector3.Lerp(a,b,i/12f)+(i<12?Random.insideUnitSphere*2:Vector3.zero);Trace(last,next,new Color(.3f,1.1f,2.5f),.18f,.18f);last=next;}Flash(b,Color.cyan,6,18);}
        public void Gun(int type,Vector3 p,bool player){if(!player&&StormGame.I)StormGame.I.RegisterThreat(p,false);Play(guns[type],p,player?.65f:.42f,player?0:1,Random.Range(.93f,1.07f),true);}
        public void BombWarning()
        {
            if(!bombWarning){const int rate=22050;var data=new float[rate];for(int i=0;i<data.Length;i++){float t=i/(float)rate;float envelope=Mathf.Sin(Mathf.PI*Mathf.Repeat(t*3,1));data[i]=Mathf.Sin(t*2*Mathf.PI*660)*envelope*.25f;}bombWarning=AudioClip.Create("Red zone alert",rate,1,rate,false);bombWarning.SetData(data,0);}
            Play(bombWarning,Vector3.zero,.65f,0,1);
        }
        public void Pickup(Vector3 p){Play(pickup,p,.3f,0,1);}
        public void Hit(bool head){Play(hit,Vector3.zero,.25f,0,head?1.5f:1);}
        public void Reload(){Play(reload,Vector3.zero,.25f,0,1);}
        public void Step(Vector3 p){if(StormGame.I&&StormGame.I.player&&Vector3.Distance(p,StormGame.I.player.Eye)>2.5f)StormGame.I.RegisterThreat(p,true);Play(steps[Random.Range(0,steps.Length)],p,.12f,1,Random.Range(.92f,1.08f));}
        void Play(AudioClip clip,Vector3 p,float volume,float spatial,float pitch=1,bool gunshot=false)
        {
            if(!StormGame.I||!StormGame.I.InMatch)return;
            // Footsteps cannot steal gunshot voices. Ignore inaudible distant events before allocating.
            float range=gunshot?320:clip==boom?220:clip==steps[0]||clip==steps[1]||clip==steps[2]?42:150;
            if(spatial>0&&StormGame.I&&StormGame.I.player&&(p-StormGame.I.player.Eye).sqrMagnitude>range*range)return;
            int first=gunshot?0:16,count=gunshot?16:24,index=first+(gunshot?gunCursor++:soundCursor++)%count;
            for(int i=first;i<first+count;i++)if(!audioPool[i].isPlaying){index=i;break;}
            var s=audioPool[index];s.transform.position=p;s.clip=clip;s.volume=volume;s.spatialBlend=spatial;s.pitch=pitch;
            s.minDistance=gunshot?6:3;s.maxDistance=range;s.priority=gunshot?32:128;s.Play();
        }
        AudioClip MakeSound(string n,float length,float hz,float decay,int seed)
        {const int rate=22050;var data=new float[(int)(length*rate)];var rng=new System.Random(seed);float low=0;
         for(int i=0;i<data.Length;i++){float t=i/(float)rate;float noise=(float)rng.NextDouble()*2-1;low=Mathf.Lerp(low,noise,.16f);float env=Mathf.Exp(-t*decay);float tone=Mathf.Sin(2*Mathf.PI*(hz*t-hz*.35f*t*t));data[i]=Mathf.Clamp((low*1.6f+noise*.18f+tone*.3f)*env,-1,1)*.7f;}
         var c=AudioClip.Create(n,data.Length,1,rate,false);c.SetData(data,0);return c;}
        AudioClip TreatmentSound(bool shield)
        {
            const int rate=22050;var data=new float[rate];var random=new System.Random(shield?412:411);
            for(int i=0;i<data.Length;i++){float t=i/(float)rate,fade=Mathf.Min(1,Mathf.Min(t,1-t)*30);float wave=shield?Mathf.Sin(t*2*Mathf.PI*180)*.4f+Mathf.Sin(t*2*Mathf.PI*540)*.12f:((float)random.NextDouble()*2-1)*(.1f+.2f*Mathf.Pow(Mathf.Sin(t*Mathf.PI*4),4));data[i]=wave*fade*.4f;}
            var clip=AudioClip.Create(shield?"Battery charging loop":"Bandage wrapping loop",rate,1,rate,false);clip.SetData(data,0);return clip;
        }
        AudioClip Ambient()
        {int rate=22050;var data=new float[rate*12];var rng=new System.Random(81);float noise=0;for(int i=0;i<data.Length;i++){float t=i/(float)rate;noise=Mathf.Lerp(noise,(float)rng.NextDouble()*2-1,.03f);float chord=Mathf.Sin(t*Mathf.PI*2*55)*.12f+Mathf.Sin(t*Mathf.PI*2*82.5f)*.05f+Mathf.Sin(t*Mathf.PI*2*110)*.025f;data[i]=noise*.5f+chord*(.7f+.3f*Mathf.Sin(t*Mathf.PI/6));}var clip=AudioClip.Create("Ocean wind and cinematic drone",data.Length,1,rate,false);clip.SetData(data,0);return clip;}
        void Update()
        {
            float dt=Time.deltaTime;shake=Mathf.MoveTowards(shake,0,dt*.7f);
            foreach(var r in rays)if(r.life>0){r.life-=dt;if(r.life<=0)r.line.enabled=false;else{Color c=r.color;c.a*=Mathf.Min(1,r.life/.025f);r.line.startColor=c;r.line.endColor=c;if(r.moving){TracerSegment(r.start,r.end,r.max-r.life,Vector3.Distance(r.start,r.end)/r.max,out var tail,out var tip);r.line.SetPosition(0,tail);r.line.SetPosition(1,tip);}}}
            foreach(var r in rings)if(r.line.enabled){r.age+=dt;float f=r.age/r.duration;if(f>=1){r.line.enabled=false;continue;}float radius=Mathf.Lerp(.2f,r.size,1-Mathf.Pow(1-f,2));Color c=r.color;c.a=1-f;r.line.startColor=c;r.line.endColor=c;for(int i=0;i<=64;i++){float a=i/64f*Mathf.PI*2;r.line.SetPosition(i,r.p+new Vector3(Mathf.Cos(a)*radius,0,Mathf.Sin(a)*radius));}}
            for(int i=0;i<lights.Count;i++)if(lightTimes[i]>0){lightTimes[i]-=dt;if(lightTimes[i]<=0)lights[i].enabled=false;}
        }
    }

    [RequireComponent(typeof(Camera))]
    public class CinematicCamera : MonoBehaviour
    {
        Material mat;RenderTexture bloomA,bloomB;int bloomWidth,bloomHeight;
        void EnsureBloomTargets(int width,int height)
        {
            int w=Mathf.Max(1,width/4),h=Mathf.Max(1,height/4);if(bloomA&&bloomB&&bloomWidth==w&&bloomHeight==h)return;
            ReleaseBloomTargets();bloomWidth=w;bloomHeight=h;bloomA=new RenderTexture(w,h,0,RenderTextureFormat.ARGBHalf){name="Stormfall Bloom A",filterMode=FilterMode.Bilinear};bloomB=new RenderTexture(w,h,0,RenderTextureFormat.ARGBHalf){name="Stormfall Bloom B",filterMode=FilterMode.Bilinear};bloomA.Create();bloomB.Create();
        }
        void ReleaseBloomTargets(){if(bloomA){bloomA.Release();Destroy(bloomA);bloomA=null;}if(bloomB){bloomB.Release();Destroy(bloomB);bloomB=null;}}
        void OnRenderImage(RenderTexture src,RenderTexture dst)
        {
            if(!mat){Shader shader=Shader.Find("Hidden/Stormfall/Cinematic");if(!shader){Graphics.Blit(src,dst);return;}mat=new Material(shader);}
            EnsureBloomTargets(src.width,src.height);Graphics.Blit(src,bloomA,mat,0);for(int i=0;i<3;i++){Graphics.Blit(bloomA,bloomB,mat,1);Graphics.Blit(bloomB,bloomA,mat,1);}mat.SetTexture("_Bloom",bloomA);mat.SetFloat("_Intensity",.18f);
            var g=StormGame.I;mat.SetFloat("_Damage",g&&g.player?g.player.hurt:0);mat.SetFloat("_Storm",g&&g.player&&!Rules.Inside(g.player.transform.position,g.zoneCenter,g.zoneRadius)?1:0);Graphics.Blit(src,dst,mat,2);
        }
        void OnDestroy(){ReleaseBloomTargets();if(mat)Destroy(mat);}
    }
}
