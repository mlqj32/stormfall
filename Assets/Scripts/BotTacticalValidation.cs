using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;

namespace Stormfall
{
    public sealed class BotTacticalValidation : MonoBehaviour
    {
        StormGame g;BotAgent bot,enemy;PlayerAgent player;string folder;int checks,failures,errors;
        readonly List<string> rows=new List<string>();static readonly BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach(){if(Array.Exists(Environment.GetCommandLineArgs(),s=>s=="-storm-tactics-test")){var g=StormGame.I;g.world.enabled=false;g.world.GetComponent<NearGroundCover>().enabled=false;g.gameObject.AddComponent<BotTacticalValidation>();}}
        void Check(bool ok,string text){checks++;if(!ok)failures++;string line=(ok?"PASS ":"FAIL ")+text;rows.Add(line);Debug.Log(line);}
        void Log(string text,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception){errors++;rows.Add(text+stack);}}
        static void Set(object value,string field,object data)=>value.GetType().GetField(field,Private).SetValue(value,data);
        static void Decide(BotAgent b)=>typeof(BotAgent).GetMethod("Decide",Private).Invoke(b,null);
        static GameObject Box(string name,Vector3 p,Vector3 size){var o=GameObject.CreatePrimitive(PrimitiveType.Cube);o.name=name;o.transform.position=p;o.transform.localScale=size;return o;}
        static float Distance(Vector3 a,Vector3 b){a.y=b.y;return Vector3.Distance(a,b);}
        IEnumerator Start()
        {
            g=StormGame.I;folder=Path.GetFullPath("Validation/TacticalAI/Map"+g.mapIndex);Directory.CreateDirectory(folder);Application.logMessageReceived+=Log;
            var run=Run();while(true){object value;try{if(!run.MoveNext())break;value=run.Current;}catch(Exception e){Debug.LogException(e);break;}yield return value;}
            string result="BOT_TACTICS_"+(failures+errors==0?"PASS":"FAIL")+" checks="+checks+" failures="+failures+" errors="+errors;rows.Add(result);Debug.Log(result);File.WriteAllLines(Path.Combine(folder,"results.txt"),rows);Time.captureDeltaTime=0;Application.logMessageReceived-=Log;Application.Quit(failures+errors==0?0:1);
        }
        void Reset(BotAgent b,Vector3 position)
        {
            // These fixtures exercise established combat/ambush behavior. Opening
            // development preferences are covered by DeploymentBalanceValidation.
            b.SetLandingPreference(LandingStyle.Balanced,position);
            b.enabled=false;Set(b,"crouchedRecovery",false);b.motor.height=1.8f;b.motor.center=Vector3.up*.9f;b.gameObject.SetActive(true);b.CancelItemAction();b.Teleport(position);b.deployment=DeploymentStage.Landed;b.health=100;b.armor=0;b.target=null;b.lastAttacker=null;b.lastHitTime=-100;b.medkits=b.cells=b.grenades=0;
            b.vestLevel=b.helmetLevel=0;b.vestDurability=b.helmetDurability=0;
            Set(b,"think",99999f);Set(b,"initialized",false);Set(b,"lastSeenTime",-100f);Set(b,"nextTreatment",0f);Set(b,"nextGrenade",0f);Set(b,"nextGrenadeAttempt",0f);Set(b,"nextAmbush",0f);Set(b,"reloadUntil",0f);Set(b,"shot",Time.time+10000);Set(b,"<Intent>k__BackingField",BotIntent.Patrol);Set(b,"lootTarget",null);Set(b,"reachedInterior",false);Set(b,"entered",false);Set(b,"tacticalUntil",0f);Set(b,"ambushPreference",1f);
            typeof(BotAgent).GetMethod("ClearPath",Private).Invoke(b,null);b.AcquireWeapon(4);Set(b,"ammo",30);b.reserve=90;Physics.SyncTransforms();
        }
        LootPickup Item(LootKind kind,Combatant a){var item=g.SpawnLoot(a.transform.position+a.transform.right*.7f+Vector3.up*.2f,kind);Physics.SyncTransforms();return item;}
        void ClearGrenades(){foreach(var grenade in new List<Grenade>(Grenade.Active)){grenade.gameObject.SetActive(false);Destroy(grenade.gameObject);}}
        IEnumerator Run()
        {
            yield return null;g.StartMatch(false,61203);g.enabled=false;g.flight.enabled=false;g.flight.aircraft.gameObject.SetActive(false);g.state=MatchState.Playing;g.zoneRadius=g.nextRadius=10000;g.zoneCenter=g.nextCenter=Vector2.zero;g.elapsed=30;
            Time.captureDeltaTime=.025f;Application.targetFrameRate=-1;player=g.player;player.enabled=false;
            foreach(var a in g.actors){a.enabled=false;a.Teleport(new Vector3(500+g.actors.IndexOf(a)*3,700,500));foreach(var behaviour in a.visual.GetComponentsInChildren<Behaviour>())if(behaviour.GetType().Name=="VRMSpringBone")behaviour.enabled=false;}
            bot=(BotAgent)g.actors[1];enemy=(BotAgent)g.actors[2];
            var histogram=new List<string>{"seed,total_guns,pistols,districts_with_pistols"};
            for(int seed=1;seed<=24;seed++)
            {
                var plan=LootDistribution.Build(g.world.lootAnchors,seed);var perDistrict=new int[25];int guns=0,pistols=0;
                for(int i=0;i<plan.Length;i++){int w=Weapon.FromLoot(plan[i]);if(w<0)continue;guns++;if(Weapon.All[w].category==WeaponClass.Pistol){pistols++;perDistrict[LootDistribution.District(g.world.lootAnchors[i])]++;}}
                int covered=0;foreach(int count in perDistrict)if(count>0)covered++;
                Check(covered==25&&Mathf.Abs(pistols-guns*.08f)<7,"pistol quota and all districts seed="+seed+" pistols="+pistols+" guns="+guns+" districts="+covered);histogram.Add(seed+","+guns+","+pistols+","+covered);
            }
            File.WriteAllLines(Path.Combine(folder,"pistol-distribution.csv"),histogram);foreach(var item in g.loot)item.available=false;
            Box("Tactics fixture floor",new Vector3(0,599.8f,0),new Vector3(150,.4f,150));Vector3 origin=new Vector3(0,600.1f,0);Reset(bot,origin);enemy.gameObject.SetActive(false);
            var landingWall=Box("Parachute wall",origin+new Vector3(0,2,5),new Vector3(12,4,.3f));bot.motor.enabled=false;bot.transform.position=origin+new Vector3(0,3,3);Physics.SyncTransforms();
            Vector3 landing=AirborneDeployment.SweepDescent(bot,new Vector3(0,-1,4),out bool landed);Check(landing.z<4.6f&&!landed,"lateral parachute movement slides along wall instead of entering it");
            bot.transform.position=landing;landing=AirborneDeployment.SweepDescent(bot,Vector3.down*5,out landed);Check(landed&&landing.z<4.6f&&landing.y>600,"full airborne capsule lands on floor outside wall");
            landingWall.SetActive(false);Destroy(landingWall);Reset(bot,origin);
            bot.AcquireWeapon(13,7,12);int dropCount=g.loot.Count;bot.AcquireWeapon(4,20,40);var discarded=g.loot[g.loot.Count-1];Check(g.loot.Count==dropCount+1&&discarded.kind==LootKind.P92&&discarded.rounds==7&&discarded.reserveRounds==12,"AI upgrading from pistol leaves usable old gun and exact ammo on the ground");
            var empty=Item(LootKind.Rifle,bot);empty.rounds=empty.reserveRounds=0;Set(bot,"ammo",0);bot.reserve=0;Check(!empty.CanAccept(bot)&&!empty.Collect(bot),"ammo-starved AI does not cycle empty discarded weapons");Set(bot,"ammo",30);bot.reserve=90;empty.available=false;
            Set(bot,"ammo",2);bot.reserve=0;Check(!discarded.CanAccept(bot),"low-ammo primary cannot oscillate with its more loaded discarded pistol");Set(bot,"ammo",0);Check(discarded.CanAccept(bot),"exhausted primary may fall back to a loaded pistol");Set(bot,"ammo",30);bot.reserve=90;
            bot.health=20;var med=Item(LootKind.Medkit,bot);Check(med.Collect(bot)&&bot.medkits==1&&bot.health==20,"AI stores real medical pickup without instant healing");
            Check(bot.BeginTreatment(false),"AI begins 3.2 second treatment");bot.TickItemAction(1);Check(bot.health==20&&bot.medkits==1&&bot.ItemBusy,"no early heal or consumption");
            float progress=bot.ItemProgress;g.SetPaused(true);bot.TickItemAction(10);Check(bot.ItemProgress==progress&&bot.medkits==1,"pause freezes AI treatment");g.SetPaused(false);
            bot.TickItemAction(2.21f);Check(bot.health==95&&bot.medkits==0&&!bot.ItemBusy,"finished AI treatment consumes one and heals 75");bot.TickItemAction(10);Check(bot.health==95&&bot.medkits==0,"treatment cannot complete twice");
            bot.health=20;bot.medkits=1;Set(bot,"nextTreatment",0f);Check(bot.BeginTreatment(false),"second treatment begins");bot.Damage(1,null);Check(!bot.ItemBusy&&bot.medkits==1&&bot.health==19,"damage interrupts treatment without spending item");bot.TickItemAction(10);Check(bot.health==19,"interrupted treatment never grants healing");
            Reset(bot,origin);bot.armor=10;var cell=Item(LootKind.Shield,bot);Check(cell.Collect(bot)&&bot.cells==1&&bot.armor==10,"AI stores shield cell");Check(bot.BeginTreatment(true),"AI begins shield channel");bot.TickItemAction(2.21f);Check(bot.armor==85&&bot.cells==0,"AI shield completion consumes real inventory");
            Reset(bot,origin);bot.health=40;for(int i=0;i<12;i++)Decide(bot);Check(bot.health==40&&!bot.BeginTreatment(false),"no passive healing and no treatment without inventory");
            bot.health=100;bot.medkits=3;bot.cells=3;bot.grenades=4;Check(!Item(LootKind.Medkit,bot).Collect(bot)&&!Item(LootKind.Grenade,bot).Collect(bot),"finite AI carrying capacity rejects extra consumables");
            foreach(var item in g.loot)item.available=false;Reset(bot,origin);bot.enabled=true;
            var vest=g.SpawnLoot(origin+new Vector3(6,.15f,0),LootKind.Vest2);var helmet=g.SpawnLoot(origin+new Vector3(7,.15f,1),LootKind.Helmet2);var medicine=g.SpawnLoot(origin+new Vector3(8,.15f,2),LootKind.Medkit);var bombs=g.SpawnLoot(origin+new Vector3(9,.15f,3),LootKind.Grenade);
            Set(bot,"think",0f);float until=Time.time+16;while(Time.time<until&&!(vest.taken&&helmet.taken&&medicine.taken&&bombs.taken))yield return null;
            Check(vest.taken&&helmet.taken&&medicine.taken&&bombs.taken&&bot.medkits==1&&bot.grenades==2&&bot.vestLevel==2&&bot.helmetLevel==2,"autonomous bot walks to and collects armor, helmet, medicine and grenades");
            bot.health=25;bot.lastHitTime=-100;Set(bot,"think",0f);until=Time.time+6;while(Time.time<until&&bot.medkits>0)yield return null;Check(bot.health==100&&bot.medkits==0&&bot.TreatmentsCompleted>=3,"autonomous bot actually channels its collected medkit");
            foreach(var item in g.loot)item.available=false;Reset(bot,origin);Reset(enemy,origin+Vector3.forward*25);enemy.health=500;bot.grenades=2;bot.transform.rotation=Quaternion.identity;Set(bot,"lastSeen",enemy.transform.position);Set(bot,"lastSeenTime",Time.time);
            Check(bot.PlanThrow(enemy.transform.position+Vector3.up*.35f,out _,out _),"safe ballistic solution exists at 25 metres");
            var wall=Box("Blocked grenade arc",origin+new Vector3(0,3,6),new Vector3(12,6,.5f));Physics.SyncTransforms();Check(!bot.PlanThrow(enemy.transform.position+Vector3.up*.35f,out _,out _),"throw solver rejects an actual blocking wall");wall.SetActive(false);Destroy(wall);
            var ceiling=Box("Blocked grenade ceiling",origin+new Vector3(0,2.8f,10),new Vector3(20,.3f,30));Physics.SyncTransforms();Check(!bot.PlanThrow(enemy.transform.position+Vector3.up*.35f,out _,out _),"throw solver rejects a low ceiling");ceiling.SetActive(false);Destroy(ceiling);Physics.SyncTransforms();
            Set(bot,"lastSeenTime",Time.time-4);Check(!bot.BeginGrenade(enemy.transform.position+Vector3.up*.35f),"cannot throw at stale observations");Set(bot,"lastSeenTime",Time.time);
            Check(!bot.PlanThrow(origin+Vector3.forward*6,out _,out _)&&!bot.PlanThrow(origin+Vector3.forward*80,out _,out _),"rejects self-danger and excessive grenade range");
            Check(bot.BeginGrenade(enemy.transform.position+Vector3.up*.35f),"grenade windup starts without consumption");Check(bot.grenades==2,"windup keeps inventory until release");bot.Damage(1,null);Check(bot.ItemKind==2&&bot.grenades==2,"minor hit does not cancel an already committed grenade windup");bot.health=100;bot.lastHitTime=-100;bot.CancelItemAction();Check(bot.grenades==2&&Grenade.Active.Count==0,"cancelled windup creates no grenade");
            bot.health=30;Check(bot.BeginGrenade(enemy.transform.position+Vector3.up*.35f),"low-health test starts a checked windup");bot.Damage(10,null);Check(!bot.ItemBusy&&bot.grenades==2,"critical injury still cancels windup without consuming grenade");bot.health=100;bot.lastHitTime=-100;
            Set(bot,"reloadUntil",Time.time+5);Decide(bot);Check(bot.ItemKind==2,"AI can choose a checked grenade while firearm reloads");bot.CancelItemAction();Set(bot,"reloadUntil",0f);
            Set(bot,"think",0f);Set(bot,"initialized",true);bot.enabled=true;int throws=bot.GrenadesThrown;
            for(int i=0;i<30&&!bot.ItemBusy;i++){Set(bot,"nextGrenadeAttempt",0f);Decide(bot);}Check(bot.ItemKind==2,"autonomous combat decision selects grenade");Set(bot,"think",99999f);
            yield return new WaitForSeconds(.5f);Check(bot.GrenadesThrown==throws+1&&bot.grenades==1&&Grenade.Active.Count==1,"real windup releases exactly one physical grenade");
            var live=Grenade.Active.Count>0?Grenade.Active[0]:null;Vector3 released=live?live.transform.position:Vector3.zero;yield return new WaitForSeconds(.25f);Check(live&&Distance(released,live.transform.position)>2,"AI grenade visibly travels with rigidbody physics");
            yield return new WaitForSeconds(2.1f);Check(!live&&enemy.health<500,"real ballistic grenade detonates and damages target without teleporting");Check(!bot.BeginGrenade(enemy.transform.position),"grenade cooldown prevents immediate spam");ClearGrenades();
            Reset(bot,origin);enemy.gameObject.SetActive(false);var incoming=Grenade.Spawn(player,origin+new Vector3(0,.25f,4),Vector3.zero);incoming.GetComponent<Rigidbody>().isKinematic=true;int evades=bot.GrenadeEvades;bot.enabled=true;Set(bot,"think",0f);yield return new WaitForSeconds(.9f);
            Check(bot.GrenadeEvades>evades&&Distance(bot.transform.position,origin)>3,"bot notices nearby visible live grenade and moves away");ClearGrenades();
            Reset(bot,origin);Reset(enemy,origin+Vector3.forward*25);enemy.AcquireWeapon(0);bot.enabled=true;bot.Damage(3,enemy);Vector3 start=bot.transform.position;yield return new WaitForSeconds(1.2f);
            Check(Distance(start,bot.transform.position)>2&&bot.Intent==BotIntent.Engage,"armed bot moves under fire instead of standing to shoot");
            Reset(bot,origin);enemy.gameObject.SetActive(false);bot.EquipProtection(LootKind.Vest2);Set(bot,"ambushPreference",0f);bot.transform.rotation=Quaternion.identity;
            var cover=Box("Airdrop observation cover",origin+new Vector3(4,.7f,6),new Vector3(2,1.4f,2));var crate=new GameObject("Visible test airdrop");crate.transform.position=origin+new Vector3(0,1,40);crate.AddComponent<AirdropSmoke>();
            wall=Box("Airdrop occlusion",origin+new Vector3(0,25,20),new Vector3(30,50,.5f));Physics.SyncTransforms();Decide(bot);Check(bot.Intent!=BotIntent.Ambush,"AI does not camp an unseen airdrop through walls");wall.SetActive(false);Destroy(wall);Set(bot,"nextAmbush",0f);Physics.SyncTransforms();Decide(bot);
            Check(bot.Intent==BotIntent.Ambush&&bot.AmbushesStarted>0,"observed nearby airdrop and reachable cover create an ambush");bot.enabled=true;Set(bot,"initialized",true);Set(bot,"think",0f);yield return new WaitForSeconds(4);
            Check(bot.Intent==BotIntent.Ambush&&!bot.WantsMovement,"arrived ambusher waits deliberately instead of being flagged as stuck");
            Set(bot,"ambushUntil",Time.time-1);Decide(bot);Check(bot.Intent!=BotIntent.Ambush,"ambush ends after its bounded waiting period");
            Reset(bot,origin);bot.EquipProtection(LootKind.Vest2);Set(bot,"ambushPreference",0f);Decide(bot);g.zoneRadius=3;g.zoneCenter=new Vector2(50,0);g.nextCenter=new Vector2(80,0);g.nextRadius=20;Decide(bot);Check(bot.Intent==BotIntent.Rotate&&!bot.ItemBusy,"zone rotation overrides ambush and item use");g.zoneRadius=g.nextRadius=10000;g.zoneCenter=g.nextCenter=Vector2.zero;
            Reset(bot,origin);bot.transform.rotation=Quaternion.identity;var smoke=crate.GetComponent<AirdropSmoke>();
            crate.transform.position=origin+Vector3.forward*400;Physics.SyncTransforms();
            Func<bool> observes=()=> (bool)typeof(BotAgent).GetMethod("CanObserveDrop",Private).Invoke(bot,new object[]{smoke});
            Check(observes(),"visible red smoke can be observed at 400 metres");
            Set(smoke,"age",AirdropSmoke.Duration+1);Check(!observes(),"expired distant smoke gives no invisible airdrop knowledge");Set(smoke,"age",0f);
            crate.transform.position=origin+Vector3.back*400;Physics.SyncTransforms();Check(!observes(),"distant airdrop behind the AI is not observed");
            crate.transform.position=origin+Vector3.forward*900;Physics.SyncTransforms();Check(!observes(),"smoke observation has a bounded 800 metre range");
            crate.SetActive(false);Destroy(crate);cover.SetActive(false);Destroy(cover);
            Reset(bot,origin);bot.medkits=2;bot.cells=1;bot.grenades=3;int first=g.loot.Count;bot.DropEquipment();int kits=0,cells=0,frags=0;for(int i=first;i<g.loot.Count;i++){var item=g.loot[i];if(item.kind==LootKind.Medkit)kits++;if(item.kind==LootKind.Shield)cells++;if(item.kind==LootKind.Grenade)frags+=item.quantity;}
            Check(kits==2&&cells==1&&frags==3&&bot.medkits==0&&bot.cells==0&&bot.grenades==0,"AI drops exact remaining consumables without free refills");
            player.deployment=DeploymentStage.Landed;player.Teleport(origin);var firstGun=Item(LootKind.Rifle,player);Check(firstGun.Collect(player),"first scoped primary pickup");player.AcquireOptic(Optic.X4);var secondGun=Item(LootKind.M416,player);Check(secondGun.Collect(player)&&player.weaponSlots[0].optic==Optic.X4&&player.weaponSlots[1].optic==Optic.None,"second primary preserves first gun scope without copying it");
            player.SelectWeaponSlot(0);int before=g.loot.Count;var third=Item(LootKind.SCARL,player);Check(third.Collect(player),"full-slot primary replacement works");var old=g.loot[g.loot.Count-1];Check(g.loot.Count==before+2&&old.kind==LootKind.Rifle&&old.attachedOptic==Optic.X4&&player.CurrentOptic==Optic.None,"replaced gun retains its scope on the ground, no silent transfer");
            yield return StairRecovery();
            yield return RealTerrainTactics();
            if(SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null)
            {
                foreach(var item in g.loot)if(item)item.gameObject.SetActive(false);
                Reset(bot,origin);bot.health=30;bot.medkits=1;bot.enabled=true;Set(bot,"initialized",true);Set(bot,"think",99999f);bot.BeginTreatment(false);
                player.HideHeldWeapons();player.gameObject.SetActive(false);g.cam.transform.position=origin+new Vector3(1.5f,1.5f,2.3f);g.cam.transform.LookAt(origin+Vector3.up*1.15f);g.cam.fieldOfView=45;yield return new WaitForSeconds(.7f);Shot("ai-treatment");
                bot.CancelItemAction();bot.grenades=1;Set(bot,"lastSeen",origin+Vector3.forward*25);Set(bot,"lastSeenTime",Time.time);Set(bot,"nextGrenade",0f);bot.BeginGrenade(origin+new Vector3(0,.35f,25));yield return new WaitForSeconds(.25f);Shot("ai-grenade-windup");
            }
        }
        IEnumerator StairRecovery()
        {
            Vector3[] starts={new Vector3(-96.68f,55.20f,-357.02f),new Vector3(440.43f,36.56f,1116.25f),new Vector3(152.88f,96.49f,810.87f)};
            Vector3[] goals={new Vector3(-98.93f,53.61f,-366.77f),new Vector3(438.18f,35.21f,1106.50f),new Vector3(145.75f,94.88f,817.99f)};
            Vector3 start=starts[g.mapIndex],goal=goals[g.mapIndex];
            if(g.mapIndex>0){start=g.mapIndex==1?new Vector3(-3.39f,15.71f,1933.15f):new Vector3(284.87f,68.62f,832.04f);float closest=float.MaxValue;foreach(var anchor in g.world.lootAnchors)if(anchor.groundFloor){float distance=(anchor.entry-start).sqrMagnitude;if(distance<closest){closest=distance;goal=anchor.entry;}}}
            enemy.gameObject.SetActive(false);player.gameObject.SetActive(false);foreach(var item in g.loot)if(item)item.available=false;
            g.world.UpdateSectors(start,true);Reset(bot,start);Set(bot,"initialized",true);Set(bot,"previous",start);Set(bot,"gravity",0f);Set(bot,"destination",goal);Set(bot,"think",99999f);bot.enabled=true;
            float until=Time.time+10;while(Time.time<until&&Distance(start,bot.transform.position)<5)yield return null;
            Check(Distance(start,bot.transform.position)>4,"known stair corner permits physical movement out instead of a persistent stall");
            if(Distance(start,bot.transform.position)<=4)
            {
                var path=(List<Vector3>)typeof(BotAgent).GetField("path",Private).GetValue(bot);int index=(int)typeof(BotAgent).GetField("pathIndex",Private).GetValue(bot);
                Debug.Log("STAIR_STALL pos="+bot.transform.position+" grounded="+bot.motor.isGrounded+" gravity="+typeof(BotAgent).GetField("gravity",Private).GetValue(bot)+" index="+index+" path="+string.Join(";",path));
                if(index<path.Count){Vector3 delta=path[index]-bot.transform.position;delta.y=0;delta=delta.normalized*.16f;Debug.Log("STAIR_CLEAR "+Navigator.Clear(bot.transform.position,bot.transform.position+delta));
                    foreach(var hit in Physics.CapsuleCastAll(bot.transform.position+Vector3.up*.5f,bot.transform.position+Vector3.up*1.43f,.38f,delta.normalized,.16f,~0,QueryTriggerInteraction.Ignore))if(!hit.collider.GetComponentInParent<Combatant>())Debug.Log("STAIR_HIT distance="+hit.distance+" normal="+hit.normal+" bounds="+hit.collider.bounds);
                }
            }
            bot.enabled=false;
        }
        IEnumerator RealTerrainTactics()
        {
            // Same perception, locomotion and item rules against real map geometry.
            // Seed a local encounter, not a whole-match frequency claim.
            foreach(var item in g.loot)if(item)item.available=false;
            enemy.gameObject.SetActive(false);player.gameObject.SetActive(false);
            bool upperFound=false;LootAnchor upstairs=default;
            foreach(var anchor in g.world.lootAnchors)
                if(!anchor.groundFloor&&anchor.position.y-anchor.entry.y>2.8f&&anchor.position.y-anchor.entry.y<3.5f){upstairs=anchor;upperFound=true;break;}
            Check(upperFound,"real map contains an upstairs floor supply anchor");
            if(upperFound)
            {
                g.world.UpdateSectors(upstairs.entry,true);Reset(bot,upstairs.entry);bot.enabled=true;Set(bot,"think",0f);
                var supplies=g.SpawnLoot(upstairs.position,LootKind.Grenade);supplies.environmental=true;supplies.anchor=upstairs;
                float until=Time.time+35,highest=bot.transform.position.y;while(Time.time<until&&!supplies.taken){highest=Mathf.Max(highest,bot.transform.position.y);yield return null;}
                Check(supplies.taken&&bot.grenades==2&&highest>upstairs.entry.y+1.5f,"armed AI autonomously climbs real stairs and collects upstairs grenades");
                Debug.Log("UPSTAIRS_LOOT pos="+bot.transform.position+" item="+upstairs.position+" state="+bot.Intent+" goal="+bot.NavigationGoal+" taken="+supplies.taken);
                supplies.available=false;
                foreach(var anchor in g.world.lootAnchors)
                    if(anchor.entry==upstairs.entry&&anchor.position.y-upstairs.entry.y>3.6f&&anchor.position.y-upstairs.entry.y<4.1f)
                    {
                        var table=g.SpawnLoot(anchor.position,LootKind.Grenade);table.environmental=true;table.anchor=anchor;Set(bot,"think",0f);until=Time.time+15;
                        while(Time.time<until&&!table.taken)yield return null;
                        Check(table.taken&&bot.grenades==4,"upstairs tabletop loot does not send AI up another flight");table.available=false;break;
                    }
                bot.enabled=false;
            }
            var crate=new GameObject("Real-terrain validation airdrop");crate.AddComponent<AirdropSmoke>();
            bool ambush=false;int attempts=0;
            foreach(var anchor in g.world.lootAnchors)
            {
                if(!anchor.groundFloor||attempts++>180)continue;
                Vector3 start=anchor.entry+anchor.rotation*new Vector3(0,0,2);
                if(!Navigator.TryStand(start,anchor.entry.y,out start))continue;
                for(int side=0;side<8&&!ambush;side++)
                {
                    Vector3 probe=start+Quaternion.Euler(0,side*45,0)*Vector3.forward*38;
                    if(!Navigator.TryStand(probe,IslandWorld.Height(probe.x,probe.z)+.1f,out var drop))continue;
                    Reset(bot,start);bot.EquipProtection(LootKind.Vest2);bot.transform.LookAt(new Vector3(drop.x,start.y,drop.z));
                    crate.transform.position=drop+Vector3.up;Set(bot,"ambushPreference",0f);Set(bot,"nextAmbush",0f);Physics.SyncTransforms();Decide(bot);ambush=bot.Intent==BotIntent.Ambush;
                }
                if(ambush)break;
            }
            Check(ambush,"airdrop observation selects existing cover on actual map, without adding a cover fixture");
            if(ambush)
            {
                bot.enabled=true;Set(bot,"initialized",true);Set(bot,"think",0f);
                float until=Time.time+12;while(Time.time<until&&(bot.WantsMovement||Time.time+11>until))yield return null;
                Check(bot.Intent==BotIntent.Ambush&&!bot.WantsMovement,"ambusher reaches and holds real-map cover");
            }
            bot.enabled=false;crate.SetActive(false);Destroy(crate);
            bool solution=false;Vector3 shooter=Vector3.zero,victim=Vector3.zero;
            foreach(var road in IslandLayout.Roads)
            {
                for(int i=0;i<road.points.Count&&!solution;i+=4)
                {
                    Vector3 start=road.points[i]+Vector3.up*.1f;
                    if(!Navigator.TryStand(start,start.y,out start))continue;
                    for(int j=i+1;j<road.points.Count;j++)
                    {
                        float range=Distance(start,road.points[j]);if(range<20)continue;if(range>30)break;
                        if(!Navigator.TryStand(road.points[j],road.points[j].y,out var end)||Mathf.Abs(end.y-start.y)>3)continue;
                        Reset(bot,start);bot.transform.LookAt(new Vector3(end.x,start.y,end.z));Physics.SyncTransforms();
                        if(!Navigator.Sight(bot.Eye,end+Vector3.up*1.5f)||!bot.PlanThrow(end+Vector3.up*.35f,out _,out _))continue;
                        shooter=start;victim=end;solution=true;break;
                    }
                }
                if(solution)break;
            }
            Check(solution,"real terrain admits a safe observed-target ballistic solution");
            if(solution)
            {
                Reset(bot,shooter);Reset(enemy,victim);enemy.health=500;bot.grenades=2;bot.transform.LookAt(new Vector3(victim.x,shooter.y,victim.z));
                Set(bot,"think",0f);bot.enabled=true;int before=bot.GrenadesThrown;float until=Time.time+18;
                Debug.Log("TERRAIN_THROW_START shooter="+shooter+" victim="+victim+" visible="+bot.Visible(enemy)+" plan="+bot.PlanThrow(victim+Vector3.up*.35f,out _,out _));
                while(Time.time<until&&bot.GrenadesThrown==before)yield return null;
                Debug.Log("TERRAIN_THROW_END shooter="+bot.transform.position+" state="+bot.Intent+" range="+Distance(bot.transform.position,victim)+" visible="+bot.Visible(enemy)+" plan="+bot.PlanThrow(victim+Vector3.up*.35f,out _,out _)+" item="+bot.ItemKind+" frags="+bot.grenades);
                Check(bot.GrenadesThrown>before,"AI independently chooses and releases a grenade in an actual-map encounter");
                yield return new WaitForSeconds(2.5f);Check(enemy.health<500,"real-map grenade flight and terrain bounce deal actual explosion damage");
            }
            ClearGrenades();bot.enabled=false;enemy.gameObject.SetActive(false);
        }
        void Shot(string name)
        {
            // Coroutines resume before LateUpdate; synchronize the pose and prop before manual rendering.
            typeof(BotItemPresentation).GetMethod("LateUpdate",Private).Invoke(bot.GetComponent<BotItemPresentation>(),null);
            g.cam.Render();var old=RenderTexture.active;var rt=RenderTexture.GetTemporary(1280,720,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);bool srgb=GL.sRGBWrite;GL.sRGBWrite=true;Graphics.Blit(g.cam.targetTexture,rt);GL.sRGBWrite=srgb;RenderTexture.active=rt;
            var texture=new Texture2D(1280,720,TextureFormat.RGB24,false);texture.ReadPixels(new Rect(0,0,1280,720),0,0);texture.Apply();File.WriteAllBytes(Path.Combine(folder,name+".png"),texture.EncodeToPNG());Destroy(texture);RenderTexture.active=old;RenderTexture.ReleaseTemporary(rt);
        }
    }
}
