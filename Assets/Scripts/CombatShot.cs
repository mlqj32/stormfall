using UnityEngine;

namespace Stormfall
{
    // Camera chooses the aim point; the muzzle must still have a clear path to it.
    public static class CombatShot
    {
        // Confirm applied damage, so spawn protection/friendlies never create a
        // false hit marker, hit puff or inflated damage statistic.
        public static bool ApplyHit(Combatant source,Combatant target,Weapon weapon,float distance,bool head,float scale,out float dealt,out bool shield)
        {
            dealt=0;shield=false;if(!target||target==source||target.dead)return false;
            float amount=weapon.HitDamage(distance,head)*Mathf.Max(0,scale);if(amount<=0)return false;
            float health=target.health,armor=target.armor;
            target.Damage(amount,source,head);
            shield=target.armor<armor;
            dealt=Mathf.Max(0,health-target.health)+Mathf.Max(0,armor-target.armor);
            return dealt>.0001f;
        }
        static readonly RaycastHit[] hits=new RaycastHit[96];
        public static bool Contact(Combatant owner,Vector3 origin,Vector3 direction,float range,out RaycastHit nearest)
        {
            nearest=default;if(range<=0)return false;
            int count=Physics.RaycastNonAlloc(origin,direction,hits,range,~0,QueryTriggerInteraction.Collide);
            var contacts=count==hits.Length?Physics.RaycastAll(origin,direction,range,~0,QueryTriggerInteraction.Collide):hits;
            if(contacts!=hits)count=contacts.Length;float closest=range+.001f;bool found=false;
            for(int i=0;i<count;i++)
            {
                var collider=contacts[i].collider;
                if(owner&&collider.GetComponentInParent<Combatant>()==owner)continue;
                // The broad movement capsule is not ballistic armour. Body panels and occupants have precise hitboxes.
                var car=collider.GetComponentInParent<RoverVehicle>();
                if(car&&collider is CharacterController)continue;
                // Gameplay triggers cannot absorb shots; heads, passengers and vehicle panels can.
                if(collider.isTrigger&&!car&&!collider.GetComponentInParent<Combatant>())continue;
                // The movement capsule's rounded top can protrude in front of the
                // actual head sphere. It must not turn a centred headshot into a body hit.
                var actor=collider.GetComponentInParent<Combatant>();
                if(actor&&collider==actor.motor&&actor.headHitbox&&actor.headHitbox.enabled)
                {
                    var head=actor.headHitbox;Vector3 center=head.transform.TransformPoint(head.center);
                    float radius=head.radius*Mathf.Max(head.transform.lossyScale.x,Mathf.Max(head.transform.lossyScale.y,head.transform.lossyScale.z));
                    if(Vector3.Distance(contacts[i].point,center)<=radius+.09f&&head.Raycast(new Ray(origin,direction),out var exact,range)&&exact.distance-contacts[i].distance<.16f)continue;
                }
                if(contacts[i].distance>=closest)continue;
                closest=contacts[i].distance;nearest=contacts[i];found=true;
            }
            return found;
        }
        public static Vector3 SafeMuzzle(Combatant owner,Vector3 desired)
        {
            Vector3 offset=desired-owner.Eye;float length=offset.magnitude;
            if(length>.001f&&Contact(owner,owner.Eye,offset/length,length,out var hit))return hit.point-offset/length*.025f;
            return desired;
        }
        public static bool Resolve(Combatant owner,Vector3 aimOrigin,Vector3 direction,Vector3 muzzle,float range,out RaycastHit hit,out Vector3 endpoint,out float distance)
        {
            Vector3 target=Contact(owner,aimOrigin,direction,range,out var aim)?aim.point:aimOrigin+direction*range;
            Vector3 offset=target-muzzle;float length=Mathf.Min(range,offset.magnitude);
            Vector3 flight=offset.sqrMagnitude>.000001f?offset.normalized:direction;
            bool found=Contact(owner,muzzle,flight,length+.002f,out hit);
            endpoint=found?hit.point:muzzle+flight*length;distance=Vector3.Distance(muzzle,endpoint);return found;
        }
    }
}
