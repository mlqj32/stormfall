using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Stormfall
{
    public sealed class ConsumableValidation : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach(){if(Array.Exists(Environment.GetCommandLineArgs(),s=>s=="-storm-items-test")){
            if(SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null){StormGame.I.world.enabled=false;StormGame.I.world.GetComponent<NearGroundCover>().enabled=false;}
            StormGame.I.gameObject.AddComponent<ConsumableValidation>();}}
        readonly List<string> results=new List<string>();int failures,errors;StormGame g;PlayerAgent p;BotAgent enemy;Vector3 origin=new Vector3(0,600,0);string folder;
        void Check(bool ok,string message){string line=(ok?"PASS ":"FAIL ")+message;results.Add(line);Debug.Log(line);if(!ok)failures++;}
        void Log(string message,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception){errors++;results.Add(message+" "+stack);}}
        LootPickup Pick(LootKind kind)
        {var loot=g.SpawnLoot(p.transform.position+Vector3.forward*.7f+Vector3.up*.7f,kind);Check(loot.Collect(p),"real pickup "+kind);Check(loot.taken&&!loot.gameObject.activeSelf&&!loot.Collect(p),"pickup consumed once "+kind);return loot;}
        void Place(Combatant actor,Vector3 position){actor.deployment=DeploymentStage.Landed;actor.Teleport(position+Vector3.up*.04f);actor.transform.rotation=Quaternion.identity;actor.CharacterRig.Ground(0,0);Physics.SyncTransforms();}
        void Aim(Vector3 target){g.cam.transform.position=p.transform.position+Vector3.up*1.5f;g.cam.transform.rotation=Quaternion.LookRotation(target-g.cam.transform.position);}
        GameObject Box(string name,Vector3 pos,Vector3 scale){var box=GameObject.CreatePrimitive(PrimitiveType.Cube);box.name=name;box.transform.position=pos;box.transform.localScale=scale;Physics.SyncTransforms();return box;}
        void ClearGrenades(){p.CancelGrenade();foreach(var grenade in FindObjectsByType<Grenade>(FindObjectsSortMode.None)){grenade.gameObject.SetActive(false);Destroy(grenade.gameObject);}}
        void RejectActions(string state)
        {p.useRemaining=p.reloadRemaining=0;int kits=p.medkits,shields=p.cells,bombs=p.grenades;Check(!p.BeginUse(false)&&!p.BeginUse(true)&&!p.ThrowGrenade()&&!p.BeginReload()&&!p.TryFire(),state+" blocks equipment");Check(p.medkits==kits&&p.cells==shields&&p.grenades==bombs,state+" preserves inventory");}
        IEnumerator Start()
        {
            folder=Path.GetFullPath("Validation/Consumables");Directory.CreateDirectory(folder);Application.logMessageReceived+=Log;yield return null;
            g=StormGame.I;g.difficulty=0;g.StartMatch(false,81730);g.enabled=false;g.flight.enabled=false;g.flight.staging=false;g.flight.clock=91;g.flight.aircraft.gameObject.SetActive(false);g.state=MatchState.Playing;
            p=g.player;p.enabled=false;foreach(var actor in g.actors)if(actor!=p)actor.gameObject.SetActive(false);
            enemy=(BotAgent)g.actors[1];enemy.gameObject.SetActive(true);enemy.enabled=false;
            Box("Equipment test floor",origin-Vector3.up*.1f,new Vector3(100,.2f,100));Place(p,origin);Place(enemy,origin+Vector3.right*35);p.armor=0;p.health=20;
            foreach(var kind in new[]{LootKind.Medkit,LootKind.Shield,LootKind.Grenade,LootKind.Ammo,LootKind.Upgrade})Check(g.loot.Exists(item=>item.kind==kind&&item.available),"natural map contains "+kind);
            foreach(LootKind kind in Enum.GetValues(typeof(LootKind)))if(kind!=LootKind.RetiredStrike)Pick(kind);
            // Provision all models for isolated weapon/consumable regression; slot behavior has a dedicated suite.
            foreach(var slot in p.weaponSlots)slot.index=-1;for(int i=0;i<p.owned.Length;i++)p.owned[i]=true;
            // The remainder verifies consumables in isolation; protection has its own damage suite.
            p.vestLevel=p.helmetLevel=0;p.vestDurability=p.helmetDurability=0;
            Check(p.medkits==1&&p.cells==1&&p.grenades==2&&p.upgrade==1,"all extra pickups add real inventory");
            Check(p.reserves[0]>=90&&p.reserves[2]>=18&&p.reserves[3]>=12,"ammo pickup supplies actual weapon reserves");
            Check(p.BeginUse(false),"medkit starts at low health");p.TickActions(1);Check(p.health==20&&p.medkits==1&&p.useRemaining>0,"medkit has 3.2 second channel, no early healing or spend");
            float remaining=p.useRemaining;g.SetPaused(true);p.TickActions(10);Check(p.useRemaining==remaining&&p.health==20&&p.medkits==1,"pause freezes treatment");g.SetPaused(false);
            p.TickActions(2.21f);Check(p.health==95&&p.medkits==0&&p.useRemaining==0,"medkit heals 75 and consumes one on completion");p.TickActions(10);Check(p.health==95&&p.medkits==0,"completed medkit cannot apply twice");
            Pick(LootKind.Medkit);p.BeginUse(false);p.TickActions(3.3f);Check(p.health==100&&p.medkits==0,"medkit caps at 100");p.medkits=1;Check(!p.BeginUse(false)&&p.medkits==1,"full health rejects without spending");
            p.health=20;Check(p.BeginUse(true),"shield battery begins");p.TickActions(2);Check(p.armor==0&&p.cells==1,"shield waits 2.2 seconds");p.TickActions(.21f);Check(p.armor==75&&p.cells==0,"shield restores 75 and consumes one");
            p.cells=1;p.BeginUse(true);p.TickActions(2.3f);Check(p.armor==100&&p.cells==0,"shield caps at 100");p.cells=1;Check(!p.BeginUse(true)&&p.cells==1,"full shield rejects without spending");
            p.sprinting=true;Check(!p.BeginUse(false),"cannot begin treatment while sprinting");p.sprinting=false;p.BeginUse(false);p.sprinting=true;p.TickActions(.1f);p.sprinting=false;p.TickActions(4);Check(p.health==20&&p.medkits==1&&p.useRemaining==0,"sprint interrupts without item loss");
            p.SwitchWeapon(0);p.magazines[0]=3;Aim(origin+Vector3.up*20);p.BeginUse(false);Check(p.TryFire(),"firing during treatment still shoots");p.TickActions(4);Check(p.health==20&&p.medkits==1&&p.magazines[0]==2,"shot cancels treatment and spends only ammunition");
            p.BeginUse(false);p.SwitchWeapon(1);p.TickActions(4);Check(p.useRemaining==0&&p.medkits==1&&p.health==20,"switching weapon cancels treatment");
            p.magazines[1]=0;p.BeginUse(false);Check(p.BeginReload(),"reload cancels treatment");int ammo=p.reserves[1];p.TickActions(2);Check(p.medkits==1&&p.health==20&&p.magazines[1]==Weapon.All[1].capacity&&p.reserves[1]==ammo-Weapon.All[1].capacity,"pickup ammo reloads magazine, medicine not spent");
            p.BeginUse(false);p.water.swimming=true;p.TickActions(4);p.water.swimming=false;Check(p.useRemaining==0&&p.medkits==1&&p.health==20,"swimming cancels treatment");
            p.BeginUse(false);p.medkits=0;p.TickActions(4);Check(p.health==20&&p.medkits==0,"missing inventory cannot heal or become negative");p.medkits=1;p.BeginUse(false);p.health=100;p.TickActions(4);Check(p.medkits==1,"no waste if health becomes full before completion");
            p.health=20;p.armor=0;p.cells=p.medkits=p.grenades=2;p.magazines[p.weaponIndex]=1;
            g.SetPaused(true);RejectActions("paused");g.SetPaused(false);p.dead=true;RejectActions("dead");p.dead=false;p.water.swimming=true;RejectActions("swimming");p.water.swimming=false;p.deployment=DeploymentStage.Aboard;RejectActions("aircraft");p.deployment=DeploymentStage.Landed;
            var rover=RoverVehicle.Spawn(origin+Vector3.left*3,g.matchRoot);Check(rover.Enter(p),"enter real vehicle");RejectActions("driving");Check(rover.Exit(),"exit vehicle");rover.gameObject.SetActive(false);Destroy(rover.gameObject);Place(p,origin);
            g.state=MatchState.Finished;RejectActions("finished match");g.state=MatchState.Playing;
            p.medkits=p.bandages=p.cells=p.grenades=0;Check(!p.BeginUse(false)&&!p.BeginUse(true)&&!p.ThrowGrenade(),"empty inventory rejects all consumables");
            // A real thrown rigidbody must stay on this side of a close wall.
            p.health=100;p.armor=100;p.grenades=2;Aim(origin+Vector3.forward*30+Vector3.up*1.5f);
            var wall=Box("Close throwing wall",origin+new Vector3(0,1.5f,.55f),new Vector3(10,3,.2f));
            Check(p.ThrowGrenade(),"near-wall throw begins on near side");yield return new WaitForSeconds(.46f);var grenade=FindFirstObjectByType<Grenade>();Check(grenade&&grenade.transform.position.z<origin.z+.45f,"grenade spawn never tunnels beyond wall");
            yield return new WaitForSeconds(.3f);Check(grenade&&grenade.transform.position.z<origin.z+.45f,"physical grenade collides with wall");ClearGrenades();wall.SetActive(false);Destroy(wall);yield return null;
            var blocker=Box("Blocked release point",origin+Vector3.up*1.45f,new Vector3(.35f,.35f,.35f));int count=p.grenades;Check(!p.ThrowGrenade()&&p.grenades==count,"fully blocked release does not spend grenade");blocker.SetActive(false);Destroy(blocker);yield return null;
            // Open throw uses actual Update fuse and rigidbody, without manually triggering Blast.
            Aim(origin+Vector3.forward*40+Vector3.up*1.5f);p.grenades=1;p.health=100;p.armor=0;
            Check(p.ThrowGrenade()&&p.grenades==1,"throw windup reserves no inventory before release");yield return new WaitForSeconds(.46f);Check(p.grenades==0,"release consumes exactly one grenade");grenade=FindFirstObjectByType<Grenade>();Vector3 released=grenade.transform.position;yield return new WaitForSeconds(.25f);Check(grenade&&(grenade.transform.position-released).magnitude>2,"grenade physically travels");
            // Catch the live grenade beside the target to make the damage assertion deterministic.
            grenade.GetComponent<Rigidbody>().isKinematic=true;grenade.transform.position=origin+new Vector3(0,.3f,15);Place(enemy,origin+new Vector3(1,0,15));enemy.health=500;enemy.armor=0;float hp=enemy.health;
            g.SetPaused(true);yield return new WaitForSecondsRealtime(.15f);Check(grenade&&enemy.health==hp,"pause freezes live grenade fuse");g.SetPaused(false);yield return new WaitForSeconds(2.15f);
            Check(!grenade&&enemy.health<hp&&p.damageDealt>0,"live fuse explodes, damages enemy and records damage");hp=enemy.health;yield return new WaitForSeconds(.15f);Check(enemy.health==hp,"grenade detonates only once");
            // Explosion distance, armor, cover and self damage use production damage code.
            Vector3 blast=origin+new Vector3(0,.25f,15);Place(enemy,origin+new Vector3(2,0,15));enemy.health=500;enemy.armor=0;g.Blast(blast,11,140,p);float nearDamage=500-enemy.health;
            Place(enemy,origin+new Vector3(8,0,15));enemy.health=500;g.Blast(blast,11,140,p);Check(nearDamage>500-enemy.health&&enemy.health<500,"blast damage falls with distance");
            Place(enemy,origin+new Vector3(15,0,15));enemy.health=500;g.Blast(blast,11,140,p);Check(enemy.health==500,"outside blast radius receives no damage");
            Place(enemy,origin+new Vector3(2,0,15));enemy.health=500;enemy.armor=100;g.Blast(blast,11,140,p);Check(enemy.armor<100&&500-enemy.health<nearDamage,"shield absorbs real explosion damage");
            wall=Box("Explosion cover",origin+new Vector3(1,1.5f,15),new Vector3(.2f,3,5));enemy.health=500;enemy.armor=0;g.Blast(blast,11,140,p);Check(500-enemy.health<nearDamage*.3f&&enemy.health<500,"solid wall attenuates blast to configured cover damage");wall.SetActive(false);Destroy(wall);
            Place(p,origin+new Vector3(2,0,15));p.health=500;p.armor=0;Place(enemy,origin+Vector3.right*35);
            // Compare the same actor and pose: different VRM head heights change blast distance.
            g.Blast(blast,11,140,enemy);float playerBaseDamage=500-p.health;p.health=500;g.Blast(blast,11,140,p);
            Check(p.health<500&&Mathf.Abs((500-p.health)-playerBaseDamage*.65f)<.1f,"grenades damage their owner at configured self multiplier; full="+playerBaseDamage.ToString("F2")+" self="+(500-p.health).ToString("F2"));
            Place(p,origin);p.health=500;var blastCar=RoverVehicle.Spawn(origin+new Vector3(2,0,15),g.matchRoot);g.Blast(blast,11,140,p);Check(blastCar.health<450,"explosions damage vehicles");blastCar.gameObject.SetActive(false);Destroy(blastCar.gameObject);
            // Easy mode alone retains the player-only passive upgrade.
            Place(p,origin);Place(enemy,origin+Vector3.forward*10);enemy.health=500;enemy.armor=0;p.SwitchWeapon(0);p.magazines[0]=30;p.upgrade=0;Aim(enemy.transform.position+Vector3.up*.9f);Physics.SyncTransforms();yield return new WaitForSeconds(.2f);hp=enemy.health;Check(p.TryFire(),"baseline test shot fired");float baseDamage=hp-enemy.health;
            Pick(LootKind.Upgrade);yield return new WaitForSeconds(.2f);hp=enemy.health;p.TryFire();float upgradedDamage=hp-enemy.health;Check(baseDamage>0&&Mathf.Abs(upgradedDamage/baseDamage-1.12f)<.01f,"upgrade increases actual bullet damage by 12 percent");p.upgrade=3;count=p.cells;Pick(LootKind.Upgrade);Check(p.upgrade==3&&p.cells==count+1,"max-tier upgrade converts to usable shield battery");
            // Real supply drop, with its landing delay and collectable payload.
            int priorLoot=g.loot.Count;g.DropSupplies();Check(g.drops.Count>0&&g.loot.Count==priorLoot,"airdrop starts above ground without instant payload");yield return new WaitForSeconds(9.2f);
            Check(g.loot.Count==priorLoot+5,"landed airdrop spawns gun, matching ammo and three supplies");Check(g.loot[priorLoot].IsWeapon&&g.loot[priorLoot+1].kind==Weapon.AmmoLoot(Weapon.All[g.loot[priorLoot].WeaponIndex].ammunition),"airdrop ammo matches its actual weapon");bool payload=true;for(int i=priorLoot;i<priorLoot+5;i++){var item=g.loot[i];Place(p,item.transform.position-Vector3.up*.7f);payload&=item.Collect(p);}Check(payload,"all airdrop payload can actually be collected");
            // Self-elimination must never grant a kill or a third-kill strike reward.
            Place(p,origin);p.health=1;p.armor=0;p.kills=2;int oldKills=g.totalKills;g.Blast(p.transform.position+Vector3.up,11,140,p);Check(p.dead&&p.kills==2&&g.totalKills==oldKills,"self explosion cannot award kills");
            string summary="CONSUMABLE_TEST_"+(failures==0&&errors==0?"PASS":"FAIL")+" checks="+results.Count+" failures="+failures+" errors="+errors;results.Add(summary);File.WriteAllLines(Path.Combine(folder,"results.txt"),results);Debug.Log(summary);Application.logMessageReceived-=Log;Application.Quit(failures==0&&errors==0?0:1);
        }
    }
}
