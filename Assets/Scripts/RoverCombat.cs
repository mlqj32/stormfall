using UnityEngine;

namespace Stormfall
{
    public sealed partial class RoverVehicle
    {
        public const float ExplosiveDamageMultiplier=4;
        Combatant lastDamageSource;float lastDamageTime=-100;
        static readonly RaycastHit[] sightHits=new RaycastHit[64];
        public static RoverVehicle RiddenBy(Combatant actor)=>actor is PlayerAgent player?player.vehicle:actor is BotAgent bot?bot.vehicle:null;
        void BuildCombatHitboxes()
        {
            Panel("Chassis",new Vector3(0,.5f,0),new Vector3(1.65f,.18f,3.7f));
            Panel("Engine",new Vector3(0,.88f,1.15f),new Vector3(1.6f,.48f,1.1f));
            Panel("Rear",new Vector3(0,1.12f,-1.15f),new Vector3(1.65f,.68f,.9f));
            for(int side=-1;side<=1;side+=2)Panel("Side",new Vector3(side*.81f,.85f,0),new Vector3(.15f,.6f,1.4f));
            Panel("Dashboard",new Vector3(0,1.22f,.7f),new Vector3(1.5f,.28f,.22f));
        }
        void Panel(string name,Vector3 center,Vector3 size)
        {
            var go=new GameObject("Ballistic "+name);go.transform.SetParent(body,false);
            var box=go.AddComponent<BoxCollider>();box.center=center;box.size=size;box.isTrigger=true;
        }
        void AttachPassengerHitbox(Combatant actor)
        {
            passengerHitbox=actor.gameObject.AddComponent<CapsuleCollider>();
            passengerHitbox.radius=.29f;passengerHitbox.height=1.1f;passengerHitbox.center=Vector3.up*.9f;passengerHitbox.isTrigger=true;
        }
        void FitPassengerHitbox(Combatant actor)
        {
            if(!passengerHitbox||Operator!=actor)return;
            float top=actor.transform.InverseTransformPoint(actor.Eye).y-.19f,bottom=.3f;
            passengerHitbox.height=Mathf.Max(.58f,top-bottom);
            passengerHitbox.center=Vector3.up*(top-passengerHitbox.height*.5f);
        }
        // Called before death presentation: no later vehicle update can reseat a corpse.
        public void DetachOccupant(Combatant actor)
        {
            if(!actor||Operator!=actor)return;
            if(passengerHitbox){passengerHitbox.enabled=false;Destroy(passengerHitbox);passengerHitbox=null;}
            if(actor is PlayerAgent player){player.vehicle=null;driver=null;}
            else if(actor is BotAgent bot){bot.vehicle=null;botDriver=null;}
        }
        void Explode(Combatant source)
        {
            wrecked=true;health=0;speed=0;claim=null;
            var occupant=Operator;
            // Emit before a player death can finish the match.
            if(StormGame.I)StormGame.I.Blast(transform.position+Vector3.up*.6f,7,160,source,"载具爆炸");
            if(occupant&&!occupant.dead)
            {
                occupant.Damage(100000,source,false,false,"载具爆炸");
                if(!occupant.dead){if(driver){if(!Exit()){var p=driver;DetachOccupant(p);p.Teleport(transform.position+Vector3.up*3);p.SetPerspective(p.thirdPerson);}}else ExitBot(true);}
            }
        }
        public static bool ClearSight(Vector3 from,Vector3 to,RoverVehicle ignoreA=null,RoverVehicle ignoreB=null)
        {
            Vector3 delta=to-from;if(delta.sqrMagnitude<.0001f)return true;
            int count=Physics.RaycastNonAlloc(from,delta.normalized,sightHits,delta.magnitude,~0,QueryTriggerInteraction.Ignore);
            if(count==sightHits.Length)return false;
            for(int i=0;i<count;i++)
            {
                var c=sightHits[i].collider;if(c.GetComponentInParent<Combatant>())continue;
                var car=c.GetComponentInParent<RoverVehicle>();if(car&&(car==ignoreA||car==ignoreB))continue;
                if(c.GetComponentInParent<LootPickup>())continue;return false;
            }
            return true;
        }
        public bool VisibleFrom(Vector3 eye,RoverVehicle observer=null)=>ClearSight(eye,transform.position+Vector3.up*1.4f,this,observer);
        // Relative closest approach includes the pedestrian's current movement and reverse driving.
        public bool Approaching(Vector3 point,Vector3 pointVelocity,out float seconds)
        {
            Vector3 delta=point-transform.position;delta.y=0;
            Vector3 relative=transform.forward*speed-pointVelocity;relative.y=0;
            seconds=relative.sqrMagnitude>.01f?Vector3.Dot(delta,relative)/relative.sqrMagnitude:-1;
            return Mathf.Abs(speed)>=RoadkillSpeed&&Mathf.Abs(point.y-transform.position.y)<2.8f&&seconds>=0&&seconds<2.2f&&(delta-relative*seconds).sqrMagnitude<3.2f*3.2f;
        }
        void OnControllerColliderHit(ControllerColliderHit hit)
        {
            RegisterVehicleImpact(hit.collider.GetComponentInParent<RoverVehicle>(),hit.normal);
        }
        void RegisterVehicleImpact(RoverVehicle other,Vector3 normal)
        {
            if(!other||other==this||wrecked||other.wrecked||!Operator)return;
            normal.y=0;if(normal.sqrMagnitude<.001f)return;normal.Normalize();
            float relative=Mathf.Max(0,-Vector3.Dot(transform.forward*speed-other.transform.forward*other.speed,normal));
            if(relative<4)return;
            if(botDriver)botDriver.ObserveVehicleAttack(other.Operator);
            if(other.botDriver)other.botDriver.ObserveVehicleAttack(Operator);
            if(damageClock>0)return;damageClock=other.damageClock=.7f;
            var source=Operator;var otherSource=other.Operator;
            other.Damage(relative*2.2f,source);Damage(relative*1.2f,otherSource);
        }
    }
}
