using UnityEngine;

namespace Stormfall
{
    // Conservative classic-mode pacing. These are project tuning values, not published Tencent timings.
    public sealed class RedZone : MonoBehaviour
    {
        public const float WarningSeconds=20, BombingSeconds=40, FallSeconds=3.2f, BlastRadius=12;
        public const float MinGap=180,MaxGap=240;
        public bool Active {get;private set;}
        public bool Bombing=>Active&&Age>=WarningSeconds;
        public Vector2 Center {get;private set;}
        public float Radius {get;private set;}=250;
        public float Age {get;private set;}
        public float Remaining=>Mathf.Max(0,(Bombing?WarningSeconds+BombingSeconds+FallSeconds:WarningSeconds)-Age);
        public float NextAt {get;private set;}
        public int Waves {get;private set;}
        System.Random random;float nextBomb;int serial;
        StormGame game;
        public void Initialize(StormGame g,int seed)
        {game=g;random=new System.Random(seed^0x5A31);NextAt=AirborneDeployment.SpawnIslandTime+AirborneDeployment.FlightDuration+120+(float)random.NextDouble()*60;}
        public bool Contains(Vector3 p)=>Active&&Vector2.Distance(new Vector2(p.x,p.z),Center)<=Radius;
        public void Tick(float dt)
        {
            if(!game.InMatch||game.paused||dt<=0)return;
            if(Active)
            {
                Age+=dt;
                // Never catch up a stalled frame with a cluster of instantaneous explosions.
                if(Age>=WarningSeconds&&Age<WarningSeconds+BombingSeconds&&Age>=nextBomb)
                {
                    nextBomb=Age+1.05f;
                    float angle=(float)random.NextDouble()*Mathf.PI*2;
                    float radius=Mathf.Sqrt((float)random.NextDouble())*(Radius-BlastRadius-2);
                    Vector2 point=Center+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*radius;
                    SpawnBomb(StormGame.BombSurface(IslandWorld.Ground(point.x,point.y)));
                }
                if(Age>=WarningSeconds+BombingSeconds+FallSeconds){Active=false;NextAt=game.elapsed+MinGap+(float)random.NextDouble()*(MaxGap-MinGap);}
                return;
            }
            if(game.phase>=4||game.zoneRadius<700||game.elapsed<NextAt||game.flight&&game.flight.staging)return;
            for(int i=0;i<60;i++)
            {
                float angle=(float)random.NextDouble()*Mathf.PI*2;
                float radius=Mathf.Sqrt((float)random.NextDouble())*Mathf.Max(0,game.zoneRadius-300);
                Vector2 point=game.zoneCenter+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*radius;
                if(IslandWorld.Height(point.x,point.y)<6)continue;
                Begin(point);return;
            }
            NextAt=game.elapsed+60;
        }
        internal void Begin(Vector2 point)
        {
            if(Active)return;Center=point;Age=0;nextBomb=WarningSeconds;Active=true;Waves++;
            game.Announce("轰炸区出现","地图红圈内 20 秒后开始轰炸 · 离开红圈或进入完整屋顶下");
            StormFX.I.BombWarning();
        }
        internal FallingBomb SpawnBomb(Vector3 target)
        {
            var go=new GameObject("Falling red-zone bomb "+(++serial));go.transform.SetParent(transform,false);
            var bomb=go.AddComponent<FallingBomb>();bomb.Initialize(target);return bomb;
        }
    }

    public sealed class FallingBomb : MonoBehaviour
    {
        public Vector3 Target {get;private set;}
        public float Age {get;private set;}
        public bool Impacted {get;private set;}
        Vector3 start;TrailRenderer trail;AudioSource whistle;static AudioClip whistleClip;
        public void Initialize(Vector3 target)
        {
            Target=target;start=target+new Vector3(15,160,-8);transform.position=start;
            transform.rotation=Quaternion.LookRotation((target-start).normalized);
            var w=IslandWorld.I;
            var shell=Combatant.MeshPart("Bomb casing",PrimitiveType.Capsule,Vector3.zero,new Vector3(.28f,.7f,.28f),w.dark,transform);shell.localRotation=Quaternion.Euler(90,0,0);
            Combatant.MeshPart("Tail fins",PrimitiveType.Cube,new Vector3(0,0,-.55f),new Vector3(.7f,.06f,.45f),w.metal,transform);
            Combatant.MeshPart("Tail fins vertical",PrimitiveType.Cube,new Vector3(0,0,-.55f),new Vector3(.06f,.7f,.45f),w.metal,transform);
            trail=gameObject.AddComponent<TrailRenderer>();trail.sharedMaterial=StormFX.I.smokeMaterial;trail.time=.65f;trail.startWidth=.48f;trail.endWidth=1.5f;trail.startColor=new Color(.65f,.61f,.52f,.6f);trail.endColor=new Color(.65f,.61f,.52f,0);trail.minVertexDistance=.35f;
            if(!whistleClip){const int rate=22050;var data=new float[rate*3];for(int i=0;i<data.Length;i++){float t=i/(float)rate;data[i]=Mathf.Sin(2*Mathf.PI*(1100*t-100*t*t))*.12f*Mathf.Min(1,t*4);}whistleClip=AudioClip.Create("Falling bomb whistle",data.Length,1,rate,false);whistleClip.SetData(data,0);}
            whistle=gameObject.AddComponent<AudioSource>();whistle.clip=whistleClip;whistle.spatialBlend=1;whistle.rolloffMode=AudioRolloffMode.Linear;whistle.minDistance=12;whistle.maxDistance=200;whistle.volume=.65f;whistle.Play();
        }
        void Update(){Tick(Time.deltaTime);}
        public void Tick(float dt)
        {
            var g=StormGame.I;if(Impacted)return;if(!g.InMatch){Destroy(gameObject);return;}
            if(g.paused){if(whistle.isPlaying)whistle.Pause();return;}whistle.UnPause();
            Age+=dt;float t=Mathf.Clamp01(Age/RedZone.FallSeconds);transform.position=Vector3.Lerp(start,Target,.25f*t+.75f*t*t);
            if(t<1)return;
            Impacted=true;whistle.Stop();
            // Re-evaluate the vertical impact surface after nearby building sectors become active.
            Target=StormGame.BombSurface(Target);transform.position=Target;
            g.Blast(Target,RedZone.BlastRadius,180,null,"轰炸区",true);Destroy(gameObject);
        }
    }
}
