using System.Collections;
using UnityEngine;

namespace Stormfall
{
    public sealed class MeleeCombat : MonoBehaviour
    {
        public const float Reach=2.15f, Cadence=.52f, Damage=28;
        public Combatant owner;public float started=-100;public bool leftHand;
        public int landedHits;public float Animation=>Mathf.Clamp01((Time.time-started)/Cadence);
        public bool Active=>Time.time-started<Cadence;
        public bool TryStart(Vector3 direction)
        {
            var g=StormGame.I;var p=owner as PlayerAgent;
            if(!g.InMatch||g.paused||owner.dead||owner.deployment!=DeploymentStage.Landed||owner.water.swimming||Active||p&&(p.HasWeapon||p.vehicle||p.stamina<8))return false;
            if(p){p.CancelGrenade();p.stamina-=8;p.useRemaining=p.reloadRemaining=0;}
            owner.protectedUntil=0;started=Time.time;leftHand=!leftHand;StartCoroutine(Strike(direction.normalized));return true;
        }
        IEnumerator Strike(Vector3 direction)
        {
            yield return new WaitForSeconds(.14f);
            if(owner.dead||!StormGame.I.InMatch||owner.water.swimming||owner.deployment!=DeploymentStage.Landed)yield break;
            Vector3 origin=owner.transform.position+Vector3.up*1.35f;Combatant target=null;float nearest=Reach;
            foreach(var a in StormGame.I.actors)
            {
                if(!a||a==owner||StormGame.I.Friendly(owner,a)||a.dead||a.deployment!=DeploymentStage.Landed)continue;
                Vector3 center=a.transform.position+Vector3.up*1.25f,to=center-origin;float d=to.magnitude;
                if(d>nearest||Vector3.Dot(direction,to.normalized)<.58f)continue;
                bool blocked=false;foreach(var hit in Physics.RaycastAll(origin,to.normalized,d,~0,QueryTriggerInteraction.Ignore))
                {var actor=hit.collider.GetComponentInParent<Combatant>();if(actor!=owner&&actor!=a){blocked=true;break;}}
                if(blocked)continue;target=a;nearest=d;
            }
            if(target)
            {
                Vector3 point=target.transform.position+Vector3.up*1.3f;target.Damage(Damage,owner);landedHits++;
                StormFX.I.Impact(point,-direction,true,false);StormFX.I.Hit(false);
                if(owner is PlayerAgent p){p.damageDealt+=Damage;p.hitMarker=1;StormFX.I.shake=Mathf.Max(StormFX.I.shake,.035f);}
            }
            else StormFX.I.Step(origin);
        }
        void LateUpdate()
        {
            if(!Active||owner.dead||owner.water.swimming||StormGame.I.paused)return;
            owner.CharacterRig?.Punch(leftHand,Mathf.Sin(Animation*Mathf.PI));
        }
    }

    public sealed class WaterMotion : MonoBehaviour
    {
        public const float SeaLevel=.2f, BreathSeconds=28;
        public Combatant owner;public bool swimming,submerged;public float oxygen=BreathSeconds,depth;
        float rippleTime,drownClock;Vector3 shore;
        Color originalFog;float originalDensity;bool fogChanged;
        public static bool DeepWater(Vector3 p)=>IslandWorld.Height(p.x,p.z)<SeaLevel-1.05f;
        public bool Step(Vector2 input,bool fast,bool dive,bool rise,float yaw,float pitch,float dt)
        {
            if(owner.dead||owner.deployment!=DeploymentStage.Landed)return false;
            Vector3 pos=owner.transform.position;
            bool wet=DeepWater(pos)&&pos.y<SeaLevel-.38f;
            if(!wet)
            {
                if(swimming){owner.visual.localRotation=Quaternion.identity;owner.visual.localPosition=Vector3.zero;}
                swimming=submerged=false;depth=0;oxygen=Mathf.Min(BreathSeconds,oxygen+dt*8);RestoreFog();return false;
            }
            if(!swimming)
            {
                StormFX.I.Burst(new Vector3(pos.x,SeaLevel,pos.z),new Color(.65f,.88f,1,.6f),32,3,.18f,.8f);FindShore(pos);
                if(owner is PlayerAgent player){player.reloadRemaining=player.useRemaining=0;}
            }
            swimming=true;owner.motor.height=1.8f;owner.motor.center=Vector3.up*.9f;
            input=Vector2.ClampMagnitude(input,1);float speed=fast?4.6f:2.8f;
            Vector3 direction=Quaternion.Euler(submerged?pitch:0,yaw,0)*new Vector3(input.x,0,input.y);
            float targetSurface=SeaLevel-1.25f;
            float vertical=dive?-2.2f:rise?3f:Mathf.Clamp((targetSurface-pos.y)*2,-2,1.8f);
            Vector3 motion=direction*speed+Vector3.up*vertical;
            if(pos.y<Mathf.Max(-13,IslandWorld.Height(pos.x,pos.z)+.12f)&&motion.y<0)motion.y=0;
            if(pos.y>targetSurface&&motion.y>0)motion.y=0;
            owner.motor.Move(motion*dt);owner.velocity=(owner.transform.position-pos)/Mathf.Max(.001f,dt);
            depth=Mathf.Max(0,SeaLevel-(owner.transform.position.y+1.66f));submerged=depth>.12f;
            oxygen=Mathf.Clamp(oxygen+(submerged?-dt:dt*7),0,BreathSeconds);
            if(submerged&&oxygen<=0){drownClock+=dt;if(drownClock>=1){drownClock-=1;owner.Damage(12,null,false,true);}}else drownClock=0;
            owner.CharacterRig?.Swim(Time.time);
            rippleTime-=dt;if(!submerged&&rippleTime<=0&&input.sqrMagnitude>.05f){rippleTime=.34f;Vector3 surface=new Vector3(pos.x,SeaLevel+.02f,pos.z);StormFX.I.RingAt(surface,1.3f,new Color(.35f,.65f,.72f,.4f),.9f);StormFX.I.Burst(surface,new Color(.6f,.8f,.9f,.4f),3,.8f,.1f,.5f);}
            if(owner.isPlayer)
            {
                if(submerged){if(!fogChanged){originalFog=RenderSettings.fogColor;originalDensity=RenderSettings.fogDensity;fogChanged=true;}RenderSettings.fogColor=new Color(.025f,.18f,.22f);RenderSettings.fogDensity=.035f;}
                else RestoreFog();
            }
            return true;
        }
        public bool StepBot(float dt)
        {
            if(!DeepWater(owner.transform.position)&&!swimming)return false;
            Vector3 to=shore-owner.transform.position;to.y=0;float yaw=to.sqrMagnitude>.1f?Quaternion.LookRotation(to).eulerAngles.y:owner.transform.eulerAngles.y;
            owner.transform.rotation=Quaternion.Euler(0,yaw,0);return Step(Vector2.up,false,false,true,yaw,0,dt);
        }
        void FindShore(Vector3 p)
        {
            shore=IslandLayout.Deployments[0];float nearest=float.MaxValue;
            for(int r=30;r<=1200;r+=30)for(int i=0;i<24;i++){float angle=i*Mathf.PI*2/24;Vector3 q=IslandWorld.Ground(p.x+Mathf.Sin(angle)*r,p.z+Mathf.Cos(angle)*r,.2f);if(q.y>SeaLevel+.5f&&(q-p).sqrMagnitude<nearest){nearest=(q-p).sqrMagnitude;shore=q;}}
        }
        void RestoreFog(){if(!fogChanged)return;RenderSettings.fogColor=originalFog;RenderSettings.fogDensity=originalDensity;fogChanged=false;}
        void OnDisable(){RestoreFog();}
    }
}
