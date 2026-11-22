using System.Collections.Generic;
using UnityEngine;

namespace Stormfall
{
    public enum BotIntent { Patrol, Scavenge, Engage, Investigate, Evade, Rotate, Recover, Treat, Ambush }

    public partial class BotAgent : Combatant
    {
        public Combatant target;
        public int weaponType=-1,reserve,pickups;
        public Optic optic;
        public bool CanEquipOptic(Optic value)=>HasWeapon&&value!=Optic.None&&EquipmentRules.Compatible(Weapon.All[weaponType],value)&&(optic==Optic.None||EquipmentRules.Zoom(value)>EquipmentRules.Zoom(optic));
        public bool EquipOptic(Optic value)
        {
            if(!CanEquipOptic(value))return false;
            if(optic!=Optic.None)StormGame.I.SpawnLoot(transform.position+Vector3.up*.2f+transform.forward*.65f,EquipmentRules.ScopeLoot(optic));
            optic=value;ConfigureOptic(gun,Weapon.All[weaponType],optic);return true;
        }
        public override void DropEquipment()
        {
            DropConsumables();CancelItemAction();
            base.DropEquipment();
            if(optic!=Optic.None)StormGame.I.SpawnLoot(transform.position+Vector3.up*.2f+transform.forward*.65f,EquipmentRules.ScopeLoot(optic));
            optic=Optic.None;
        }
        public bool HasWeapon=>weaponType>=0;
        public int MagazineAmmo=>ammo;
        public BotIntent Intent {get;private set;}
        public Vector3 NavigationGoal {get;private set;}
        public int Recoveries {get;private set;}
        public int Searches {get;private set;}
        public float MotionBlockedSeconds {get;private set;}
        public float Travelled {get;private set;}
        public bool WantsMovement {get;private set;}
        LootPickup lootTarget;bool entered,reachedInterior,initialized,recoveryPending,crouchedRecovery;float crouchUntil;Vector3 localAnchor;float localSeconds;
        int ammo,pathIndex,regionalIndex,burstLeft;
        Combatant aimTarget;
        Vector3 aimPoint,observedAim;
        float aimReady,nextAimSample;
        public float EngagementRange=>StormGame.I.NightDetectionRange((HasWeapon?Weapon.All[weaponType].botRange:90)*(StormGame.I.difficulty==0?.8f:1),hasNightVision);
        public static float DamageScale(int difficulty)=>difficulty==0?.75f:difficulty==1?1:1.25f;
        public static float ReactionSeconds(int difficulty)=>difficulty==0?.95f:difficulty==1?.65f:.4f;
        float think,shot,reloadUntil,gravity,stepTimer,nextPath,nextRegionalPath;
        float tacticalUntil,recoveryUntil,lastSeenTime=-100,progressClock,bestDistance,noProgress,lootSince;
        float avoidanceUntil;Vector3 avoidance;
        Vector3 destination,previous,pathGoal,regionalGoal,lastSeen,progressGoal,resumeGoal;
        BotIntent resumeIntent;int recoveryAttempts;bool recoveryLocalExit;
        readonly List<Vector3> path=new List<Vector3>();
        readonly List<Vector2> regionalPath=new List<Vector2>();
        readonly Dictionary<LootPickup,float> failedLoot=new Dictionary<LootPickup,float>();
        readonly Queue<Vector3> history=new Queue<Vector3>();
        readonly List<LootPickup> lootCandidates=new List<LootPickup>();readonly Dictionary<LootPickup,int> lootClaims=new Dictionary<LootPickup,int>();
        float deferredDelta,simulationDelta,corridorUntil;Vector3 corridorEnd,corridorGoal;bool corridorClear;
        float simulationPhase,nextSimulationAt;bool wasDeferred;
        static readonly Collider[] neighbors=new Collider[40];

        public override void Setup(bool p,string n)
        {
            base.Setup(false,n);weaponType=-1;ammo=reserve=0;armor=0;
            simulationPhase=((StormGame.I.actors.Count*37)%101)/101f*.05f;
            gun.gameObject.SetActive(false);think=Random.value;shot=Time.time+Random.Range(2,6);
            destination=previous=transform.position;
            ambushPreference=Random.value;nextGrenade=Time.time+Random.Range(8,15);gameObject.AddComponent<BotItemPresentation>().owner=this;
        }
        void OnDisable(){Navigator.CancelSearch(this);CancelItemAction();ReleaseBoarding();if(vehicle)vehicle.ExitBot(true);}
        public override void Damage(float amount,Combatant source,bool headshot=false,bool storm=false,string cause=null)
        {
            bool newThreat=source&&(lastAttacker!=source||Time.time-lastHitTime>3);float before=health+armor;
            base.Damage(amount,source,headshot,storm,cause);
            if(health+armor<before){if(ItemKind!=2||health<25||storm)CancelItemAction();if(Time.time>=nextDodge){nextDodge=Time.time+.85f;tacticalUntil=0;think=0;}}
            if(source&&!dead){think=0;if(newThreat)tacticalUntil=0;if(Visible(source)){lastSeen=source.transform.position;lastSeenTime=Time.time;}}
        }
        static float FlatDistance(Vector3 a,Vector3 b){a.y=b.y;return Vector3.Distance(a,b);}
        void Update()
        {if(NetworkSession.Waiting||NetworkSession.Replica)return;long start=FrameCosts.Begin();try{Simulate();}finally{FrameCosts.End(start,ref FrameCosts.Bots);}}
        void Simulate()
        {
            var g=StormGame.I;
            if(dead||deployment!=DeploymentStage.Landed||!g.InMatch||g.paused)return;
            float dt=Time.deltaTime;
            // Keep close combat at the display rate. Distant controllers still run at
            // 20 Hz with accumulated simulation time, like an ordinary 20 FPS frame.
            deferredDelta+=dt;
            bool defer=initialized&&!vehicle&&g.cam&&(transform.position-g.cam.transform.position).sqrMagnitude>350*350;
            if(defer)
            {
                // Keep each operator on a different 20 Hz phase. Accumulated dt
                // is conserved; no artificial time and no synchronized catch-up burst.
                float now=Time.time;
                if(!wasDeferred){nextSimulationAt=now+simulationPhase;wasDeferred=true;}
                if(now<nextSimulationAt)return;
                nextSimulationAt+=(Mathf.Floor((now-nextSimulationAt)/.05f)+1)*.05f;
            }
            else wasDeferred=false;
            dt=deferredDelta;deferredDelta=0;simulationDelta=dt;
            if(!initialized){initialized=true;landedAt=Time.time;localAnchor=transform.position;localSeconds=0;previous=destination=transform.position;think=0;history.Clear();MotionBlockedSeconds=0;ResetProgress();}
            if(TickDriving(dt))return;
            if(crouchedRecovery&&Time.time>=crouchUntil&&Navigator.CanStand(transform.position)){crouchedRecovery=false;motor.height=1.8f;motor.center=Vector3.up*.9f;ClearPath();}
            if(water.StepBot(dt)){CancelItemAction();previous=transform.position;return;}
            bool avoidingVehicle=EvadeApproachingVehicle();
            TickItemAction(dt);
            think-=dt;if(!avoidingVehicle&&think<=0){think=Random.Range(.3f,.5f);Decide();ConsiderVehicle();}
            bool visible=target&&!target.dead&&Visible(target);
            TrackAim(visible,dt);
            if(visible&&HasWeapon&&!ItemBusy)
            {
                Vector3 aim=aimPoint-Eye;aim.y=0;
                if(aim.sqrMagnitude>.01f)transform.rotation=Quaternion.Slerp(transform.rotation,Quaternion.LookRotation(aim),dt*Mathf.Lerp(8,4,LowLightPenalty));
                if(Time.time>shot&&Time.time>reloadUntil&&Time.time>=aimReady)Shoot();
            }
            if(!HasWeapon&&!ItemBusy)
                foreach(var a in g.actors)if(a&&a!=this&&!g.Friendly(this,a)&&!a.dead&&a.deployment==DeploymentStage.Landed&&(a.transform.position-transform.position).sqrMagnitude<2.1f*2.1f)
                    {melee.TryStart((a.Eye-Eye).normalized);break;}

            Vector3 move;
            if(ItemBusy){move=Vector3.zero;NavigationGoal=transform.position;}
            else if(boardingVehicle)move=BoardingMove();
            else if(Intent==BotIntent.Recover)move=RecoveryMove();
            else move=Intent==BotIntent.Scavenge&&lootTarget?LootMove():MoveTo(destination);
            if(vehicle)return;
            WantsMovement=!ItemBusy&&(FlatDistance(transform.position,NavigationGoal)>.8f||Mathf.Abs(transform.position.y-NavigationGoal.y)>1.4f||recoveryPending||Intent==BotIntent.Scavenge&&lootTarget);
            if(!visible&&Intent==BotIntent.Ambush&&observedDrop){Vector3 watch=observedDrop.transform.position-transform.position;watch.y=0;if(watch.sqrMagnitude>1)transform.rotation=Quaternion.Slerp(transform.rotation,Quaternion.LookRotation(watch),dt*3);}
            move=AvoidActors(move);
            float speed=Intent==BotIntent.Engage?3.6f:5.3f;
            if(Intent==BotIntent.Rotate||Intent==BotIntent.Evade)speed=8.8f;
            if(crouchedRecovery)speed=2.6f;
            // Descents need the actual downward controller step to clear floor edges.
            // Keep forward clearance on level/upward travel so we cannot creep into
            // the collision margin of furniture and ledges.
            gravity=motor.isGrounded?-2:gravity-22*dt;
            Vector3 step=(move*speed+Vector3.up*gravity)*dt;
            bool descending=pathIndex<path.Count&&path[pathIndex].y<transform.position.y-.08f;
            bool clear=move.sqrMagnitude<=.01f||(crouchedRecovery?Navigator.ClearCrouched(transform.position,transform.position+step):descending?Navigator.ClearSurface(transform.position,transform.position+step):Navigator.Clear(transform.position,transform.position+move.normalized*Mathf.Max(.12f,speed*dt+.04f)));
            // The next stair step can pass under a floor edge even when the current
            // position has standing headroom. Crouch for that actual blocked sweep,
            // keeping the same wall clearance and the physical controller collision.
            if(!clear&&descending&&!crouchedRecovery&&MotionBlockedSeconds>.5f&&Navigator.ClearCrouched(transform.position,transform.position+step))
            {crouchedRecovery=true;crouchUntil=Time.time+2;motor.height=1.1f;motor.center=Vector3.up*.55f;clear=true;}
            if(!clear)
                move=Vector3.zero;
            if(!visible&&move.sqrMagnitude>.01f&&Intent!=BotIntent.Ambush)transform.rotation=Quaternion.Slerp(transform.rotation,Quaternion.LookRotation(move),dt*6);
            Vector3 before=transform.position;
            motor.Move((move*speed+Vector3.up*gravity)*dt);
            float walked=FlatDistance(before,transform.position);Travelled+=walked;
            velocity=(transform.position-previous)/Mathf.Max(.001f,dt);previous=transform.position;
            Animate(new Vector2(velocity.x,velocity.z).magnitude,dt);
            stepTimer-=dt;if(motor.isGrounded&&walked>.005f&&stepTimer<=0){stepTimer=visible?.34f:.43f;StormFX.I.Step(transform.position);}
            MonitorProgress(walked,dt);
            if(transform.position.y<-35&&!water.swimming)Damage(1000,null,false,true);
        }
        bool MustRotate()
        {
            var g=StormGame.I;if(g.IsArena)return false;
            // The last destination radius is zero. Arrival needs a shrinking physical
            // tolerance; otherwise every bot keeps chasing a point under its feet and
            // rotation suppresses combat even after reaching the final safe position.
            float arrivalRadius=g.nextRadius>0?g.nextRadius:Mathf.Min(6,g.zoneRadius*.6f);
            float outside=Vector2.Distance(new Vector2(transform.position.x,transform.position.z),g.nextCenter)-arrivalRadius;
            return !Rules.Inside(transform.position,g.zoneCenter,g.zoneRadius-Mathf.Min(5,g.zoneRadius*.1f))||outside>0&&(g.Closing||g.ZoneTimeLeft<outside/7+45);
        }
        void Decide()
        {
            var g=StormGame.I;
            if(lootTarget&&(lootTarget.taken||!lootTarget.available||!lootTarget.CanAccept(this))){lootTarget=null;entered=reachedInterior=false;}
            // Keep a short, observed memory; never chase the player through walls by global position.
            Combatant choice=target&&!target.dead&&Visible(target)?target:null;
            float nearest=choice?(choice.transform.position-transform.position).sqrMagnitude*.75f:EngagementRange*EngagementRange;
            if(lastAttacker&&!lastAttacker.dead&&Time.time-lastHitTime<5&&Visible(lastAttacker))choice=lastAttacker;
            if(!choice&&AcquireVehicleOpponent(out var vehicleOpponent))choice=vehicleOpponent;
            if(!choice)foreach(var a in g.actors)
            {
                if(!a||a==this||g.Friendly(this,a)||a.dead||a.deployment!=DeploymentStage.Landed||(a.isPlayer&&!g.IsArena&&g.elapsed<12))continue;
                float d=(a.transform.position-transform.position).sqrMagnitude;
                if(d<nearest&&CanAcquire(a)&&WillInitiate(a)){nearest=d;choice=a;}
            }
            target=choice;
            if(target){lastSeen=target.transform.position;lastSeenTime=Time.time;}
            // Emergency rotation can interrupt treatment and an ambush, but preserve a live escape route.
            if(MustRotate())
            {
                CancelItemAction();if(Intent==BotIntent.Recover)return;
                if(Intent!=BotIntent.Rotate||!Rules.Inside(destination,g.nextCenter,Mathf.Max(3,g.nextRadius-8)))
                    SetIntent(BotIntent.Rotate,g.world.SafePoint(g.nextCenter,Mathf.Max(2,g.nextRadius*.55f)));
                return;
            }
            if(AvoidVisibleGrenade())return;
            if(ItemBusy)return;
            // Recovery is a committed, bounded route, not a destination overwritten every think.
            if(Intent==BotIntent.Recover)return;
            if(BeginTreatment(false)||BeginTreatment(true))return;
            // A checked throw can cover a reload or retreat; do not discard that option first.
            if(TryTacticalGrenade())return;
            bool hurt=lastAttacker&&Time.time-lastHitTime<5;
            bool vulnerable=!HasWeapon||ammo+reserve==0||health<(medkits+bandages>0?65:35)||Time.time<reloadUntil;
            bool armedThreat=target&&(target is BotAgent enemy?enemy.HasWeapon:target is PlayerAgent player&&player.HasWeapon);
            if(hurt&&!target||(hurt||armedThreat)&&vulnerable)
            {
                if(Intent!=BotIntent.Evade||Time.time>=tacticalUntil)
                {
                    Vector3 escape=TacticalPoint(hurt?lastAttackerPosition:lastSeen,true);
                    if(FlatDistance(escape,transform.position)<1){BeginRecovery();return;}
                    SetIntent(BotIntent.Evade,escape);tacticalUntil=Time.time+Random.Range(2.5f,4f);
                }
                return;
            }
            if(target&&HasWeapon)
            {
                // Confirm/deny nearby visible tags while covering the approach with fire.
                // Low health, grenade avoidance and treatment retain their higher priority.
                if(g.IsArena&&g.arena.TryCombatTagGoal(this,out var tagGoal)){SetIntent(BotIntent.Engage,tagGoal);return;}

                if(Intent!=BotIntent.Engage||Time.time>=tacticalUntil||FlatDistance(transform.position,destination)<.8f)
                {
                    float distance=FlatDistance(transform.position,lastSeen);
                    bool flank=Time.time>=nextFlank;if(flank)nextFlank=Time.time+Random.Range(10,16);
                    var enemyCar=RoverVehicle.RiddenBy(target);
                    // Hold an offset/cover position rather than chasing a fast-moving car down its lane.
                    Vector3 goal=enemyCar?TacticalPoint(lastSeen,distance<30||hurt,1.4f):distance>Weapon.All[weaponType].botRange*.7f&&!hurt?lastSeen:TacticalPoint(lastSeen,distance<15||hurt,flank?1.8f:1);
                    if(flank&&FlatDistance(goal,transform.position)<3)goal=TacticalPoint(lastSeen,distance<15||hurt);
                    if(hurt&&FlatDistance(goal,transform.position)<1){BeginRecovery();return;}
                    SetIntent(BotIntent.Engage,goal);tacticalUntil=Time.time+(flank?3.8f:Random.Range(2.3f,3.6f));
                }
                return;
            }
            if(!g.IsArena&&g.nextRadius<=0)
            {
                // Once inside the final arrival area, defend it. A normal 60m patrol
                // or distant loot target immediately reverses the rotation just completed.
                lootTarget=null;SetIntent(BotIntent.Patrol,transform.position);return;
            }
            if(!g.IsArena&&!Developing&&ConsiderAmbush())return;
            if(NeedsSupplies)
            {
                if(!lootTarget)SelectLoot();
                if(lootTarget){if(Intent!=BotIntent.Scavenge)SetIntent(BotIntent.Scavenge,lootTarget.anchor.entry);return;}
            }
            if(ArenaObjectiveIntent())return;
            if(!Developing&&HasWeapon&&Time.time-lastSeenTime<7&&FlatDistance(transform.position,lastSeen)>3)
                {if(Intent!=BotIntent.Investigate)SetIntent(BotIntent.Investigate,lastSeen);return;}
            if(Intent!=BotIntent.Patrol||FlatDistance(transform.position,destination)<3)
                SetIntent(BotIntent.Patrol,g.IsArena?ArenaPatrolGoal():g.world.SafePoint(new Vector2(transform.position.x,transform.position.z),60));
        }
        void SetIntent(BotIntent intent,Vector3 goal)
        {
            if(Intent==BotIntent.Ambush&&intent!=BotIntent.Ambush){nextAmbush=Time.time+45;observedDrop=null;}
            bool changed=Intent!=intent||FlatDistance(destination,goal)>4;
            Intent=intent;destination=goal;
            if(changed){ClearPath();ResetProgress();}
        }
        void SelectLoot()
        {
            float best=1200*1200;var g=StormGame.I;
            var claims=lootClaims;claims.Clear();
            foreach(var a in g.actors)if(a is BotAgent b&&b!=this&&!b.dead&&b.lootTarget){claims.TryGetValue(b.lootTarget,out int n);claims[b.lootTarget]=n+1;}
            bool needsGun=!HasWeapon||ammo+reserve<10;
            g.lootIndex.Query(g.loot,transform.position,needsGun?1200:Developing?420:160,lootCandidates);
            foreach(var l in lootCandidates)
            {
                if(!l||l.taken||!l.available||(l.environmental&&!l.anchor.groundFloor&&!HasWeapon)||failedLoot.TryGetValue(l,out float until)&&until>Time.time)continue;
                if(!l.CanAccept(this))continue;
                if(needsGun?(HasWeapon?!l.IsAmmoFor(weaponType)&&!l.IsWeapon:!l.IsWeapon):false)continue;
                float score=(l.transform.position-transform.position).sqrMagnitude;
                float supplyRange=Developing?420:l.kind==LootKind.Grenade&&grenades==0?160:90;
                if(!needsGun&&score>supplyRange*supplyRange)continue;
                // Ground-floor gun/ammo reservations leave consumables upstairs. Armed
                // bots must use the existing stair navigator to actually obtain them.
                if(l.environmental&&!l.anchor.groundFloor)score*=1.5f;
                if(Developing&&l.environmental&&l.anchor.outdoor)score*=.65f;
                if(l.kind==LootKind.Medkit&&health<65)score*=.35f;
                else if(l.kind==LootKind.NightVision&&g.DayNightEnabled)score*=.3f;
                else if(l.kind==LootKind.Grenade&&grenades==0)score*=.25f;
                else if(EquipmentRules.IsProtection(l.kind))score*=.65f;
                // Spread looters across available supplies, including fresh combat drops.
                if(claims.TryGetValue(l,out int claimed))score+=claimed*(Developing?16000:1600);
                if(score<best){best=score;lootTarget=l;}
            }
            entered=reachedInterior=false;lootSince=Time.time;
        }
        void AbandonLoot()
        {
            if(lootTarget)
            {
                Vector3 entry=lootTarget.anchor.entry;
                foreach(var l in StormGame.I.loot)if(l&&!l.taken&&(l==lootTarget||lootTarget.environmental&&l.environmental&&(l.anchor.entry-entry).sqrMagnitude<4))failedLoot[l]=Time.time+60;
            }
            lootTarget=null;entered=reachedInterior=false;
        }
        Vector3 TacticalPoint(Vector3 threat,bool retreat,float scale=1)
        {
            Vector3 away=transform.position-threat;away.y=0;if(away.sqrMagnitude<.1f)away=-transform.forward;away.Normalize();
            Vector3 best=transform.position;float scoreBest=float.NegativeInfinity;float offset=Random.Range(0,360);
            for(int i=0;i<12;i++)
            {
                Vector3 direction=Quaternion.Euler(0,offset+i*30,0)*Vector3.forward;
                if(!Navigator.TryStand(transform.position+direction*Random.Range(4,9)*scale,transform.position.y,out Vector3 candidate)||!Navigator.Clear(transform.position,candidate))continue;
                bool cover=!Navigator.Sight(threat+Vector3.up*1.5f,candidate+Vector3.up*1.3f);
                float score=Vector3.Dot(direction,away)*(retreat?6:1)+(cover?(retreat?10:2):0)+Random.value*2;
                if(score>scoreBest){scoreBest=score;best=candidate;}
            }
            return best;
        }
        Vector3 AvoidActors(Vector3 desired)
        {
            if(desired.sqrMagnitude<.01f)return desired;
            // Cache an empty neighborhood, never the old travel heading: retaining a
            // stale heading for 0.12s cuts stair corners even with no actor to avoid.
            if(Time.time<avoidanceUntil&&avoidance.sqrMagnitude<.0001f)return desired;
            avoidanceUntil=Time.time+.12f;avoidance=desired;
            int count=Physics.OverlapSphereNonAlloc(transform.position+Vector3.up*.9f,1.8f,neighbors,~0,QueryTriggerInteraction.Ignore);
            Vector3 force=Vector3.zero;bool yield=false;
            for(int i=0;i<count;i++)
            {
                var a=neighbors[i].GetComponentInParent<Combatant>();if(!a||a==this||a.dead)continue;
                Vector3 delta=transform.position-a.transform.position;delta.y=0;float distance=delta.magnitude;
                if(distance<.01f||distance>1.7f)continue;
                if(Vector3.Dot(desired,-delta.normalized)>.4f)
                {
                    // Consistent right-hand passing; the later actor yields in a single-file door.
                    force+=Vector3.Cross(Vector3.up,desired)*Mathf.Clamp01(1.8f-distance);
                    if(distance<1.1f&&GetInstanceID()>a.GetInstanceID())yield=true;
                }
                force+=delta.normalized*Mathf.Clamp01((1.05f-distance)*2);
            }
            if(force.sqrMagnitude<.0001f){avoidance=Vector3.zero;return desired;}
            Vector3 steered=(desired+force*1.8f).normalized;
            if(Navigator.Clear(transform.position,transform.position+steered*.4f))avoidance=steered*desired.magnitude;
            if(yield&&force.sqrMagnitude>.1f&&Navigator.Clear(transform.position,transform.position-desired*.55f))avoidance=(-desired+force).normalized*Mathf.Min(.6f,desired.magnitude);
            return avoidance;
        }
        // Changing tactical goals must not reset the independent physical stall / loop watch.
        void ResetProgress(){noProgress=0;bestDistance=float.PositiveInfinity;progressGoal=destination;}
        void MonitorProgress(float walked,float dt)
        {
            // Planning is not a physical collision. Let queued A* finish instead of
            // repeatedly cancelling it as a "stuck" recovery before it can publish.
            // WantsMovement stays true, so independent soak tests still measure waiting.
            if(pathIndex>=path.Count&&Navigator.IsPathPending(this))return;
            // Track local roaming independently of intent/goal changes. Repeatedly
            // selecting another nearby item must not reset the anti-loop watchdog.
            if(!WantsMovement||FlatDistance(transform.position,localAnchor)>=6){localAnchor=transform.position;localSeconds=0;}
            else localSeconds+=dt;
            if(localSeconds>16&&Intent!=BotIntent.Recover){localSeconds=0;BeginRecovery();return;}
            if(WantsMovement&&walked<dt*.25f)MotionBlockedSeconds+=dt;else MotionBlockedSeconds=Mathf.Max(0,MotionBlockedSeconds-dt*2);
            progressClock+=dt;if(progressClock<1)return;float sample=progressClock;progressClock=0;
            if(Intent==BotIntent.Recover)return;
            if(FlatDistance(progressGoal,NavigationGoal)>4){progressGoal=NavigationGoal;bestDistance=float.PositiveInfinity;noProgress=0;}
            float distance=FlatDistance(transform.position,NavigationGoal);
            if(distance<bestDistance-1){bestDistance=distance;noProgress=0;}else if(WantsMovement)noProgress+=sample;
            history.Enqueue(transform.position);if(history.Count>14)history.Dequeue();
            bool loop=false;if(history.Count==14&&WantsMovement){float radius=0;foreach(var point in history)radius=Mathf.Max(radius,FlatDistance(point,transform.position));loop=radius<5;}
            if(MotionBlockedSeconds>1.8f||noProgress>14||loop||Intent==BotIntent.Scavenge&&Time.time-lootSince>35&&distance<8)BeginRecovery();
        }
        void BeginRecovery()
        {
            if(FlatDistance(resumeGoal,destination)>5)recoveryAttempts=0;
            resumeGoal=destination;resumeIntent=Intent;recoveryAttempts++;
            AbandonLoot();Recoveries++;Intent=BotIntent.Recover;history.Clear();MotionBlockedSeconds=0;
            recoveryPending=true;recoveryLocalExit=false;recoveryUntil=Time.time+8;ClearPath();ResetProgress();
        }
        Vector3 RecoveryMove()
        {
            // A long path does not justify waiting at its first blocked segment.
            // Replan from the actual controller pose, using the same collision
            // sweeps and floor support with a short local exit on this retry.
            if(!recoveryPending&&MotionBlockedSeconds>2){ClearPath();recoveryPending=true;recoveryLocalExit=true;recoveryUntil=Time.time+8;MotionBlockedSeconds=0;}
            if(recoveryPending&&Navigator.IsPathPending(this))recoveryUntil+=simulationDelta;
            if(recoveryPending&&Time.time>=nextPath&&Navigator.TryPath(this,transform.position,destination,path,true,crouchedRecovery,recoveryLocalExit))
            {
                Searches++;pathIndex=0;recoveryPending=false;
                if(path.Count>0){destination=path[path.Count-1];recoveryUntil=Time.time+Mathf.Max(6,path.Count*.22f);}
                else {recoveryPending=true;nextPath=Time.time+1;}
            }
            NavigationGoal=destination;
            if(!recoveryPending&&FlatDistance(transform.position,destination)<.7f&&Mathf.Abs(transform.position.y-destination.y)<.8f||Time.time>=recoveryUntil)
            {
                Intent=resumeIntent;destination=resumeGoal;
                if(recoveryAttempts>=2||Intent==BotIntent.Scavenge){Intent=BotIntent.Patrol;destination=transform.position;}
                think=0;ClearPath();ResetProgress();return Vector3.zero;
            }
            return FollowPath();
        }
        void ClearPath(){corridorUntil=0;corridorClear=false;path.Clear();pathIndex=0;nextPath=0;regionalPath.Clear();nextRegionalPath=0;Navigator.CancelSearch(this);avoidanceUntil=0;}
        public void AcquireWeapon(int type,int loaded=-1,int spare=-1)
        {
            var w=Weapon.All[type];loaded=loaded<0?w.capacity:Mathf.Clamp(loaded,0,w.capacity);spare=spare<0?w.StartingReserve:Mathf.Max(0,spare);
            if(weaponType==type){reserve+=loaded+spare;return;}
            if(HasWeapon){var old=StormGame.I.SpawnLoot(transform.position+Vector3.up*.15f,Weapon.All[weaponType].loot);old.rounds=ammo;old.reserveRounds=reserve;}
            if(optic!=Optic.None&&!EquipmentRules.Compatible(w,optic)){StormGame.I.SpawnLoot(transform.position+Vector3.up*.2f,EquipmentRules.ScopeLoot(optic));optic=Optic.None;}
            weaponType=type;ammo=loaded;reserve=spare;burstLeft=0;aimTarget=null;EquipVisual(type);ConfigureOptic(gun,w,optic);
        }
        Vector3 LootMove()
        {
            if(lootTarget.CanCollect(this)&&lootTarget.Collect(this)){lootTarget=null;entered=reachedInterior=false;think=0;ClearPath();NavigationGoal=transform.position;return Vector3.zero;}
            if(!lootTarget.environmental)return MoveTo(lootTarget.transform.position);
            Vector3 goal=lootTarget.anchor.entry;
            if(FlatDistance(goal,transform.position)<1.3f)entered=true;
            if(entered)
            {
                goal=lootTarget.transform.position;var anchor=lootTarget.anchor;Vector3 inside=anchor.inside,outward=anchor.entry-inside;outward.y=0;
                if(!reachedInterior)
                {
                    reachedInterior=FlatDistance(transform.position,inside)<.9f||Vector3.Dot(transform.position-inside,outward)<=0;
                    if(!reachedInterior)return MoveTo(inside);
                }
                if(anchor.hasStairs)
                {
                    // Guide A* to the stair flight before the upstairs item. Searching
                    // directly toward loot can settle on the floor immediately below it.
                    float ground=anchor.stairEntry.y-.24f;
                    int floor=Mathf.Max(0,Mathf.FloorToInt((transform.position.y-ground+.05f)/3.25f));
                    int targetFloor=Mathf.Max(0,Mathf.FloorToInt((goal.y-ground)/3.25f));
                    if(targetFloor<=floor)return MoveTo(goal);
                    Vector3 foot=anchor.stairEntry+Vector3.up*(floor*3.25f),exit=anchor.stairExit+Vector3.up*(floor*3.25f);
                    Vector3 local=Quaternion.Inverse(anchor.rotation)*(transform.position-foot);
                    bool onFlight=Mathf.Abs(local.x)<.95f&&local.z>-.65f&&local.z<9&&transform.position.y>=foot.y-.35f;
                    goal=onFlight?exit:foot;
                }
            }
            return MoveTo(goal);
        }
        public bool Visible(Combatant a)
        {return a&&!StormGame.I.Friendly(this,a)&&a.gameObject.activeInHierarchy&&!a.dead&&a.deployment==DeploymentStage.Landed&&(a.Eye-Eye).sqrMagnitude<=EngagementRange*EngagementRange&&RoverVehicle.ClearSight(Eye,a.Eye,vehicle,RoverVehicle.RiddenBy(a));}
        bool CanAcquire(Combatant a)
        {
            if(!Visible(a))return false;
            Vector3 delta=a.Eye-Eye;delta.y=0;
            return delta.sqrMagnitude<10*10||Vector3.Dot(transform.forward,delta.normalized)>=.5f;
        }
        public float LowLightPenalty=>StormGame.I.NightAmount*(hasNightVision?.12f:1);
        public float AimObservationInterval=>.18f+LowLightPenalty*.32f;
        public static Vector3 TorsoAimPoint(Combatant actor)
        {
            var car=RoverVehicle.RiddenBy(actor);
            if(car)return actor.Eye-actor.transform.up*.45f+car.transform.forward*car.speed*.08f;
            float height=actor.motor?actor.motor.height:1.8f;
            return actor.transform.position+Vector3.up*Mathf.Clamp(height*.55f,.3f,1.05f);
        }
        Vector3 ObservedAimPoint()=>TorsoAimPoint(target);
        void TrackAim(bool visible,float dt)
        {
            if(!visible||!HasWeapon){aimTarget=null;burstLeft=0;return;}
            if(aimTarget!=target)
            {
                aimTarget=target;aimReady=Time.time+(ReactionSeconds(StormGame.I.difficulty)+LowLightPenalty*.35f)*Random.Range(.9f,1.2f);
                aimPoint=observedAim=ObservedAimPoint();nextAimSample=Time.time+AimObservationInterval;burstLeft=0;
            }
            // Observe in discrete intervals; aim follows the last observation, not perfect current coordinates.
            if(Time.time>=nextAimSample){observedAim=ObservedAimPoint();nextAimSample=Time.time+AimObservationInterval;}
            aimPoint=Vector3.Lerp(aimPoint,observedAim,1-Mathf.Exp(-dt*6));
        }
        public Vector3 MoveTo(Vector3 goal)
        {
            NavigationGoal=goal;Vector3 direct=goal-transform.position;direct.y=0;
            if(direct.sqrMagnitude<.3f&&Mathf.Abs(goal.y-transform.position.y)<1.4f){Navigator.CancelSearch(this);return Vector3.zero;}
            if(MotionBlockedSeconds<.4f&&direct.sqrMagnitude<20*20&&Mathf.Abs(goal.y-transform.position.y)<.3f&&Navigator.Clear(transform.position,goal)){Navigator.CancelSearch(this);return direct.normalized;}
            bool exhausted=pathIndex>=path.Count;
            if(exhausted&&MotionBlockedSeconds<.4f&&direct.sqrMagnitude>=20*20)
            {
                if(Time.time>=corridorUntil||(goal-corridorGoal).sqrMagnitude>4)
                {corridorUntil=Time.time+.2f;corridorGoal=goal;corridorClear=Navigator.GroundCorridor(transform.position,goal,out corridorEnd);}
                if(corridorClear&&(corridorEnd-transform.position).sqrMagnitude>1){Navigator.CancelSearch(this);var heading=corridorEnd-transform.position;heading.y=0;return heading.normalized;}
            }
            // Finish a useful route, even while it initially leads away from the goal.
            if(exhausted&&Time.time>=nextPath||MotionBlockedSeconds>.5f&&Time.time>=nextPath||(goal-pathGoal).sqrMagnitude>36)
            {
                Vector3 localGoal=goal;
                if(direct.sqrMagnitude>180*180)
                {
                    if(Time.time>nextRegionalPath||(goal-regionalGoal).sqrMagnitude>180*180||regionalIndex>=regionalPath.Count)
                    {nextRegionalPath=Time.time+35;regionalGoal=goal;regionalPath.Clear();regionalPath.AddRange(IslandLayout.Route(new Vector2(transform.position.x,transform.position.z),new Vector2(goal.x,goal.z)));regionalIndex=0;}
                    Vector2 here=new Vector2(transform.position.x,transform.position.z);
                    while(regionalIndex<regionalPath.Count-1&&Vector2.Distance(here,regionalPath[regionalIndex])<15)regionalIndex++;
                    if(regionalIndex<regionalPath.Count){var waypoint=regionalPath[regionalIndex];localGoal=IslandWorld.Ground(waypoint.x,waypoint.y);}
                }
                if(Navigator.TryPath(this,transform.position,localGoal,path,false,crouchedRecovery)){Searches++;nextPath=Time.time+1;pathGoal=goal;pathIndex=0;}
            }
            return FollowPath();
        }
        Vector3 FollowPath()
        {
            while(pathIndex<path.Count&&FlatDistance(path[pathIndex],transform.position)<.06f)pathIndex++;
            if(pathIndex>=path.Count)return Vector3.zero;
            // A clear airborne diagonal is not a walkable shortcut down stairs or across
            // a hillside. Keep the intermediate treads whenever the floor height changes.
            for(int i=Mathf.Min(pathIndex+5,path.Count-1);i>pathIndex;i--)
                if(Mathf.Abs(transform.position.y-path[i].y)<.3f&&Navigator.ClearSurface(transform.position,path[i])){pathIndex=i;break;}
            Vector3 direction=path[pathIndex]-transform.position;direction.y=0;
            // Prevent high-speed steps from overshooting a turn and bouncing between nodes.
            return direction.normalized*Mathf.Min(1,direction.magnitude/Mathf.Max(.12f,8.8f*Mathf.Max(Time.deltaTime,simulationDelta)));
        }
        void Shoot()
        {
            if(!HasWeapon||ItemBusy||deployment!=DeploymentStage.Landed||!target||target.dead||aimTarget!=target||Time.time<aimReady||Time.time<shot||Time.time<reloadUntil||!Visible(target))return;
            Vector3 facing=aimPoint-Eye;facing.y=0;
            if(Vector3.Angle(transform.forward,facing)>12)return;
            var w=Weapon.All[weaponType];var g=StormGame.I;
            Vector3 muzzle=CombatShot.SafeMuzzle(this,Eye+transform.forward*.7f-Vector3.up*.12f);
            if(!Navigator.Sight(Eye,muzzle))return;
            if(ammo<=0){if(reserve<=0)return;ammo=Mathf.Min(reserve,w.capacity);reserve-=ammo;reloadUntil=Time.time+w.reload;burstLeft=0;return;}
            if(burstLeft<=0)burstLeft=w.burstCount>1?w.burstCount:w.automaticOverride?Random.Range(2,5):w.category==WeaponClass.Assault?Random.Range(3,6):w.category==WeaponClass.SMG?Random.Range(4,8):w.category==WeaponClass.LMG?Random.Range(6,11):1;
            protectedUntil=0;ammo--;burstLeft--;shot=Time.time+w.interval*(w.burstCount>1?1:Random.Range(1.5f,2.5f));
            if(burstLeft==0)shot+=Random.Range(.45f,.85f)*(g.difficulty==0?1.4f:g.difficulty==1?1:.8f);
            float spread=g.difficulty==0?.055f:g.difficulty==1?.034f:.022f;
            spread*=1+LowLightPenalty*1.3f;
            if(optic!=Optic.None)spread*=.95f;
            spread*=1+Mathf.Clamp01(velocity.magnitude/7)*.35f+Mathf.Clamp01(target.velocity.magnitude/7)*.4f;
            Vector3 center=((aimPoint-Eye).normalized+Random.insideUnitSphere*spread).normalized;
            StormFX.I.Muzzle(muzzle,center,w.color,false);StormFX.I.Gun(weaponType,muzzle,false);
            Quaternion orientation=Quaternion.LookRotation(center);
            for(int pellet=0;pellet<w.pellets;pellet++)
            {
                Vector2 offset=Random.insideUnitCircle*Mathf.Tan(w.spread*Mathf.Deg2Rad);
                Vector3 dir=orientation*new Vector3(offset.x,offset.y,1).normalized;
                if(CombatShot.Resolve(this,Eye,dir,muzzle,w.range,out var hit,out var end,out float shotDistance))
                {
                    end=hit.point;var a=hit.collider.GetComponentInParent<Combatant>();bool head=a&&hit.collider==a.headHitbox;
                    float damage=w.DamageAtDistance(shotDistance)*DamageScale(g.difficulty);
                    if(a){if(CombatShot.ApplyHit(this,a,w,shotDistance,head,DamageScale(g.difficulty),out _,out bool shield))StormFX.I.Impact(hit.point,hit.normal,true,shield,head);}
                    else {var car=hit.collider.GetComponentInParent<RoverVehicle>();if(car)car.Damage(damage,this);StormFX.I.Impact(hit.point,hit.normal,false,false);}
                }
                StormFX.I.BulletTrace(muzzle,end,w.category);
            }
        }
    }
}
