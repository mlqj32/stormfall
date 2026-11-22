using UnityEngine;

namespace Stormfall
{
    public partial class BotAgent
    {
        public int medkits,bandages,cells,grenades;
        bool treatingBandage;
        public int TreatmentsCompleted {get;private set;}
        public int GrenadesThrown {get;private set;}
        public int GrenadesLooted {get;private set;}
        public int GrenadePlans {get;private set;}
        public int AirdropsObserved {get;private set;}
        public int AmbushesHeld {get;private set;}
        public void CollectGrenades(int count){grenades+=count;GrenadesLooted+=count;}
        public int AmbushesStarted {get;private set;}
        public int GrenadeEvades {get;private set;}
        public int ItemKind {get;private set;}=-1;
        public bool ItemBusy=>ItemKind>=0;
        public float ItemProgress=>ItemBusy?Mathf.Clamp01(itemElapsed/itemDuration):0;
        public bool ThrowReleased=>ItemKind==2&&throwReleased;
        float itemElapsed,itemDuration,nextTreatment,nextGrenade,nextGrenadeAttempt,nextDodge,nextFlank,ambushPreference,nextAmbush,ambushUntil;
        bool throwReleased,ambushHolding;Vector3 treatmentOrigin,throwAt;
        AirdropSmoke observedDrop;
        bool NeedsSupplies=>StormGame.I.DayNightEnabled&&!hasNightVision||!HasWeapon||ammo+reserve<10||vestLevel<2||helmetLevel<2||vestDurability<80||helmetDurability<40||
            optic==Optic.None&&EquipmentRules.Compatible(Weapon.All[weaponType],Optic.RedDot)||medkits<2||cells<1||grenades<2||Weapon.All[weaponType].category==WeaponClass.Pistol;
        static float WeaponUtility(Weapon w)=>w.category==WeaponClass.Pistol?1:w.category==WeaponClass.Shotgun?2:w.category==WeaponClass.SMG?3:4;
        public bool WantsLoot(LootPickup item)
        {
            if(item.kind==LootKind.NightVision)return StormGame.I.DayNightEnabled&&!hasNightVision;
            if(item.IsWeapon)
            {
                var candidate=Weapon.All[item.WeaponIndex];int supplied=(item.rounds<0?candidate.capacity:item.rounds)+(item.reserveRounds<0?candidate.StartingReserve:item.reserveRounds);
                if(supplied<=0)return false;if(!HasWeapon)return true;
                float improvement=WeaponUtility(candidate)-WeaponUtility(Weapon.All[weaponType]);
                // Empty combat drops are not ammunition. Never trade two exhausted guns
                // back and forth, or replace a better stocked gun with a worse one.
                if(improvement<0)return ammo+reserve==0;
                return improvement>0||ammo+reserve<10&&(item.WeaponIndex==weaponType||supplied>ammo+reserve);
            }
            if(EquipmentRules.IsProtection(item.kind))return CanEquipProtection(item.kind,item.durability);
            if(EquipmentRules.IsOptic(item.kind))return CanEquipOptic(EquipmentRules.Scope(item.kind));
            if(item.kind==LootKind.Medkit)return medkits<3;
            if(item.kind==LootKind.Bandage)return bandages<5;
            if(item.kind==LootKind.Shield)return cells<3;
            if(item.kind==LootKind.Grenade)return grenades+Mathf.Max(1,item.quantity)<=4;
            return HasWeapon&&item.IsAmmoFor(weaponType)&&reserve<Weapon.All[weaponType].capacity*4;
        }
        bool ActionAllowed=>!vehicle&&StormGame.I&&StormGame.I.InMatch&&!StormGame.I.paused&&!dead&&deployment==DeploymentStage.Landed&&!water.swimming;
        bool SafeForTreatment()
        {
            if(!ActionAllowed||MustRotate()||Time.time-lastHitTime<2||target&&Visible(target))return false;
            return Time.time-lastHitTime>8||!lastAttacker||!Navigator.Sight(lastAttackerPosition+Vector3.up*1.5f,Eye);
        }
        public bool BeginTreatment(bool shield)
        {
            if(ItemBusy||Time.time<nextTreatment||!SafeForTreatment())return false;
            if(shield?(cells<=0||armor>=40):(medkits+bandages<=0||health>=65))return false;
            treatingBandage=!shield&&bandages>0&&(medkits==0||health>=50);
            ItemKind=shield?1:0;itemElapsed=0;itemDuration=shield?2.2f:treatingBandage?2:3.2f;treatmentOrigin=transform.position;burstLeft=0;
            SetIntent(BotIntent.Treat,transform.position);return true;
        }
        public void CancelItemAction()
        {
            if(!ItemBusy)return;ItemKind=-1;itemElapsed=0;nextTreatment=Time.time+1;
            if(Intent==BotIntent.Treat)SetIntent(BotIntent.Patrol,transform.position);think=0;
        }
        public void TickItemAction(float dt)
        {
            if(!ItemBusy||StormGame.I.paused)return;
            if(!ActionAllowed||ItemKind<2&&(!SafeForTreatment()||FlatDistance(transform.position,treatmentOrigin)>.5f)){CancelItemAction();return;}
            itemElapsed+=dt;
            if(ItemKind==2&&!throwReleased)
            {
                Vector3 facing=throwAt-transform.position;facing.y=0;
                if(facing.sqrMagnitude>.01f)transform.rotation=Quaternion.Slerp(transform.rotation,Quaternion.LookRotation(facing),1-Mathf.Exp(-12*dt));
            }
            if(ItemKind==2&&!throwReleased&&itemElapsed>=PlayerAgent.GrenadeReleaseTime)
            {
                if(grenades<=0||Time.time-lastSeenTime>3||!PlanThrow(throwAt,out var origin,out var velocity)){CancelItemAction();return;}
                protectedUntil=0;Grenade.Spawn(this,origin,velocity);grenades--;GrenadesThrown++;throwReleased=true;nextGrenade=Time.time+Random.Range(9,15);StormFX.I.ItemCueAt(3,origin);
            }
            if(itemElapsed<itemDuration)return;
            if(ItemKind==0&&treatingBandage&&bandages>0){bandages--;health=Mathf.Min(100,health+25);TreatmentsCompleted++;StormFX.I.ItemCueAt(0,Eye);}
            if(ItemKind==0&&!treatingBandage&&medkits>0){medkits--;health=Mathf.Min(100,health+75);TreatmentsCompleted++;StormFX.I.ItemCueAt(0,Eye);}
            if(ItemKind==1&&cells>0){cells--;armor=Mathf.Min(100,armor+75);TreatmentsCompleted++;StormFX.I.ItemCueAt(1,Eye);}
            CancelItemAction();
        }
        // Only observed positions are passed here; no through-wall target prediction.
        public bool PlanThrow(Vector3 point,out Vector3 spawn,out Vector3 launch)
        {
            spawn=Eye;launch=Vector3.zero;Vector3 toward=point-Eye;float distance=FlatDistance(transform.position,point);
            if(StormGame.I.IsArena)foreach(var ally in StormGame.I.actors)if(ally&&!ally.dead&&StormGame.I.Friendly(this,ally)&&(ally.transform.position-point).sqrMagnitude<121)return false;
            float max=StormGame.I.difficulty==0?32:StormGame.I.difficulty==1?38:42;
            if(distance<12||distance>max||Mathf.Abs(point.y-transform.position.y)>5)return false;
            spawn=Eye+toward.normalized*.7f;
            foreach(var collider in Physics.OverlapSphere(spawn,.13f,~0,QueryTriggerInteraction.Ignore))if(collider.GetComponentInParent<Combatant>()!=this)return false;
            foreach(var hit in Physics.SphereCastAll(Eye,.13f,(spawn-Eye).normalized,.7f,~0,QueryTriggerInteraction.Ignore))if(hit.collider.GetComponentInParent<Combatant>()!=this)return false;
            // Arrive shortly before the shared 2.2s fuse, not a second early with enough
            // residual rolling speed to sail straight past the observed target.
            float flight=Mathf.Lerp(1.75f,2.05f,Mathf.InverseLerp(12,42,distance));launch=(point-spawn-Physics.gravity*(.5f*flight*flight))/flight;
            if(launch.magnitude>29)return false;
            Vector3 previous=spawn;
            for(int i=1;i<=24;i++)
            {
                float t=flight*i/24;Vector3 next=spawn+launch*t+Physics.gravity*(.5f*t*t),step=next-previous;
                foreach(var hit in Physics.SphereCastAll(previous,.12f,step.normalized,step.magnitude,~0,QueryTriggerInteraction.Ignore))
                    if(hit.collider.GetComponentInParent<Combatant>()!=this&&!(i>=23&&(hit.point-point).sqrMagnitude<1))return false;
                previous=next;
            }
            return true;
        }
        bool TryTacticalGrenade()
        {
            if(!ActionAllowed||ItemBusy||grenades<=0||health<40||Time.time<nextGrenade||Time.time<nextGrenadeAttempt||Time.time-lastSeenTime>2.2f)return false;
            nextGrenadeAttempt=Time.time+.65f;
            // Walking opponents and a reload are useful throw opportunities. Keep
            // sprint rejection, real inventory, a checked arc and bounded cooldown.
            if(target&&target.velocity.magnitude>6.2f||Random.value>(target&&target.velocity.magnitude>2?.8f:1f))return false;
            var car=RoverVehicle.RiddenBy(target);
            if(car&&Mathf.Abs(car.speed)>5)return false;
            Vector2 miss=Random.insideUnitCircle*(car?.65f:StormGame.I.difficulty==0?2.5f:1.5f);
            // Against a stopped/slow car, land beside its observed position, outside the chassis.
            Vector3 nearSide=lastSeen-transform.position;nearSide.y=0;
            return BeginGrenade(lastSeen+new Vector3(miss.x,.35f,miss.y)-(car?nearSide.normalized*1.8f:Vector3.zero));
        }
        public bool BeginGrenade(Vector3 observedPoint)
        {
            if(!ActionAllowed||ItemBusy||grenades<=0||Time.time<nextGrenade||Time.time-lastSeenTime>3||FlatDistance(observedPoint,lastSeen)>4||!PlanThrow(observedPoint,out _,out _))return false;
            ItemKind=2;itemElapsed=0;itemDuration=PlayerAgent.GrenadeActionDuration;throwAt=observedPoint;throwReleased=false;burstLeft=0;GrenadePlans++;
            StormFX.I.ItemCueAt(2,Eye);return true;
        }
        bool AvoidVisibleGrenade()
        {
            foreach(var grenade in Grenade.Active)
            {
                if(!grenade||grenade.Remaining>2||(grenade.transform.position-Eye).sqrMagnitude>22*22||!Navigator.Sight(Eye,grenade.transform.position+(Eye-grenade.transform.position).normalized*.16f))continue;
                float t=Mathf.Min(.6f,grenade.Remaining);var rb=grenade.GetComponent<Rigidbody>();Vector3 danger=grenade.transform.position+(rb?rb.linearVelocity:Vector3.zero)*t+Physics.gravity*(.5f*t*t);
                if(FlatDistance(transform.position,danger)>13&&FlatDistance(transform.position,grenade.transform.position)>8)continue;
                CancelItemAction();if(Intent==BotIntent.Recover)return true;
                if(Intent!=BotIntent.Evade||Time.time>=tacticalUntil){SetIntent(BotIntent.Evade,TacticalPoint(danger,true));tacticalUntil=Time.time+1.1f;GrenadeEvades++;}
                return true;
            }
            return false;
        }
        bool NearbyCover(Vector3 point)
        {
            for(int i=0;i<8;i++)foreach(var hit in Physics.RaycastAll(point+Vector3.up*.9f,Quaternion.Euler(0,i*45,0)*Vector3.forward,3,~0,QueryTriggerInteraction.Ignore))
                if(!hit.collider.GetComponentInParent<Combatant>()&&!hit.collider.GetComponent<Grenade>())return true;
            return false;
        }
        bool CanObserveDrop(AirdropSmoke drop)
        {
            Vector3 delta=drop.transform.position-Eye;
            if(Vector3.Dot(transform.forward,delta.normalized)<.15f)return false;
            // Visible red smoke carries information farther than the crate itself.
            // After emission ends only the nearby crate can be observed.
            return delta.sqrMagnitude<=260*260&&Navigator.Sight(Eye,drop.transform.position+Vector3.up*3)||
                drop.Emitting&&delta.sqrMagnitude<=800*800&&Navigator.Sight(Eye,drop.transform.position+Vector3.up*18);
        }
        bool ConsiderAmbush()
        {
            if(Intent==BotIntent.Ambush)
            {
                if(observedDrop&&Time.time<ambushUntil&&health>=55&&Time.time-lastHitTime>4)
                {
                    if(!ambushHolding&&FlatDistance(transform.position,destination)<1.5f&&Mathf.Abs(transform.position.y-destination.y)<1.4f)
                    {ambushHolding=true;AmbushesHeld++;ambushUntil=Time.time+Random.Range(24,40);}
                    return true;
                }
                observedDrop=null;nextAmbush=Time.time+45;SetIntent(BotIntent.Patrol,transform.position);return false;
            }
            if(ambushPreference>.8f||Time.time<nextAmbush||!HasWeapon||Weapon.All[weaponType].category==WeaponClass.Pistol||ammo<5||health<55||Time.time-lastHitTime<5)return false;
            nextAmbush=Time.time+Random.Range(3,5);
            foreach(var drop in AirdropSmoke.Active)
            {
                if(!drop||!CanObserveDrop(drop))continue;AirdropsObserved++;
                Vector3 crate=drop.transform.position;
                int claims=0;foreach(var a in StormGame.I.actors)if(a is BotAgent b&&b!=this&&!b.dead&&b.Intent==BotIntent.Ambush&&b.observedDrop==drop)claims++;
                if(claims>=2)continue;
                Vector3 best=Vector3.zero;float bestScore=float.PositiveInfinity;
                // Search around the whole crate, not just a 10m patch that often has no cover.
                // Order sectors toward the observer to favour nearby, reachable approaches.
                float heading=Mathf.Atan2(transform.position.x-crate.x,transform.position.z-crate.z)*Mathf.Rad2Deg;
                for(int i=0;i<96;i++)
                {
                    float radius=i<16?(i%2==0?5:10):25+((i-16)/16)*15,angle=heading+(i%16)*22.5f;
                    Vector3 probe=(i<16?transform.position:crate)+Quaternion.Euler(0,angle,0)*Vector3.forward*radius;
                    float crateDistance=FlatDistance(probe,crate);if(crateDistance<20||crateDistance>90)continue;
                    float travel=FlatDistance(transform.position,probe);
                    float level=travel>18?IslandWorld.Height(probe.x,probe.z)+.1f:transform.position.y;
                    if(!Navigator.TryStand(probe,level,out var point)||travel<=18&&!Navigator.ClearSurface(transform.position,point)||!NearbyCover(point))continue;
                    if(!Navigator.Sight(point+Vector3.up*1.5f,crate+Vector3.up))continue;
                    float score=travel+radius*.2f;if(score>=bestScore)continue;best=point;bestScore=score;
                }
                if(float.IsPositiveInfinity(bestScore))continue;
                observedDrop=drop;ambushHolding=false;ambushUntil=Time.time+Mathf.Clamp(FlatDistance(transform.position,best)/5.3f+15,20,150);
                SetIntent(BotIntent.Ambush,best);AmbushesStarted++;return true;
            }
            return false;
        }
        void DropConsumables()
        {
            for(int i=0;i<medkits;i++)StormGame.I.SpawnLoot(transform.position+Vector3.up*.15f,LootKind.Medkit);
            for(int i=0;i<bandages;i++)StormGame.I.SpawnLoot(transform.position+Vector3.up*.15f,LootKind.Bandage);
            for(int i=0;i<cells;i++)StormGame.I.SpawnLoot(transform.position+Vector3.up*.15f,LootKind.Shield);
            if(grenades>0){var drop=StormGame.I.SpawnLoot(transform.position+Vector3.up*.15f,LootKind.Grenade);drop.quantity=grenades;}
            medkits=bandages=cells=grenades=0;
        }
    }
}
