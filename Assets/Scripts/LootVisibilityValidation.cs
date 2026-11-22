using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Stormfall
{
    public sealed class LootVisibilityValidation : MonoBehaviour
    {
        int checks,failures,errors;readonly List<string> lines=new List<string>();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach(){if(Array.Exists(Environment.GetCommandLineArgs(),s=>s=="-storm-loot-visual-test"))StormGame.I.gameObject.AddComponent<LootVisibilityValidation>();}
        void Check(bool ok,string message){checks++;if(!ok)failures++;string line=(ok?"PASS ":"FAIL ")+message;lines.Add(line);Debug.Log(line);}
        void Log(string text,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception){errors++;lines.Add(text+" "+stack);}}
        IEnumerator Start()
        {
            var g=StormGame.I;g.world.enabled=false;g.world.GetComponent<NearGroundCover>().enabled=false;g.cam.enabled=false;
            Application.logMessageReceived+=Log;yield return null;
            g.automated=true;g.StartMatch(false,81730);g.enabled=false;g.flight.enabled=false;g.flight.staging=false;g.flight.clock=91;g.state=MatchState.Playing;
            foreach(var actor in g.actors)if(actor is BotAgent)actor.enabled=false;
            var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);floor.transform.position=new Vector3(0,599.9f,0);floor.transform.localScale=new Vector3(40,.2f,40);Physics.SyncTransforms();
            var p=g.player;p.deployment=DeploymentStage.Landed;p.Teleport(new Vector3(0,600.1f,0));p.health=100;p.armor=0;
            var item=g.SpawnLoot(new Vector3(0,600.1f,1),LootKind.Ammo556);
            yield return new WaitForSeconds(.4f);
            Check(item.model&&item.model.gameObject.activeInHierarchy,"nearby supply becomes visible");
            g.cam.transform.position=p.Eye;g.cam.transform.LookAt(item.model.GetComponent<Renderer>().bounds.center);p.RefreshLootFocus();
            Check(p.nearby==item,"actual focus query finds pointed supply using spatial index");
            p.enabled=false;p.Teleport(new Vector3(200,600.1f,0));yield return new WaitForSeconds(.35f);
            Check(item.model&&!item.model.gameObject.activeInHierarchy&&!item.taken,"distant visual hides without removing gameplay loot");
            p.Teleport(new Vector3(0,600.1f,0));yield return new WaitForSeconds(.35f);
            Check(item.model&&item.model.gameObject.activeInHierarchy,"returning restores the same supply");
            item.available=false;yield return new WaitForSeconds(.35f);Check(!item.model.gameObject.activeInHierarchy,"unavailable supply hides");
            item.available=true;yield return new WaitForSeconds(.35f);Check(item.model.gameObject.activeInHierarchy,"availability change restores supply without changing list count");
            int ammo=p.reserves[2];Check(item.Collect(p)&&p.reserves[2]==ammo+60,"visible supply transfers actual ammunition");
            Check(!item.Collect(p)&&!item.gameObject.activeSelf,"collected supply cannot be collected twice");
            var drop=g.SpawnLoot(new Vector3(1,600.1f,0),LootKind.Medkit);yield return new WaitForSeconds(.35f);
            Check(drop.model&&drop.model.gameObject.activeInHierarchy,"newly dropped supply enters spatial index and appears");
            var nearby=new List<LootPickup>();g.lootIndex.Query(g.loot,p.transform.position,3.2f,nearby);
            Check(nearby.Contains(drop)&&!nearby.Contains(item),"index excludes consumed supplies and includes new drops");
            g.ReturnToMenu();yield return null;yield return null;Check(!drop,"return to menu removes previous supplies");
            yield return ArenaDrops(g);
            string summary="LOOT_VISIBILITY_"+(failures==0&&errors==0?"PASS":"FAIL")+" checks="+checks+" failures="+failures+" errors="+errors;lines.Add(summary);Debug.Log(summary);
            Directory.CreateDirectory("Validation/LootVisibility");File.WriteAllLines("Validation/LootVisibility/results.txt",lines);Application.logMessageReceived-=Log;Application.Quit(failures==0&&errors==0?0:1);
        }
        IEnumerator ArenaDrops(StormGame g)
        {
            g.StartArena(81239);g.enabled=false;foreach(var actor in g.actors)actor.enabled=false;
            var player=g.player;int weapon=TeamArena.WeaponFor(0);var enemy=(BotAgent)g.actors.Find(a=>a.team==1&&a is BotAgent b&&b.weaponType!=weapon);
            enemy.AcquireWeapon(weapon,7,23);enemy.EquipOptic(Optic.RedDot);enemy.protectedUntil=0;
            enemy.Teleport(new Vector3(0,TeamArena.Floor+.1f,32));player.Teleport(new Vector3(0,TeamArena.Floor+.1f,30));Physics.SyncTransforms();
            int first=g.loot.Count,score=g.arena.scores[0];enemy.Damage(10000,player);int count=g.loot.Count;
            g.arena.Eliminated(enemy,player,false);
            Check(g.arena.scores[0]==score+1&&g.loot.Count==count,"arena death scores and drops only once");
            LootPickup gun=null,ammo=null;
            for(int i=first;i<g.loot.Count;i++){var item=g.loot[i];if(item.IsWeapon)gun=item;else if(Weapon.IsAmmo(item.kind))ammo=item;}
            Check(gun&&gun.WeaponIndex==weapon&&gun.rounds==7&&gun.reserveRounds==0&&gun.attachedOptic==Optic.RedDot,"enemy drops exact gun magazine and attached sight");
            Check(ammo&&ammo.ammoCount==23,"enemy reserve ammunition drops separately with exact quantity");
            yield return new WaitForSeconds(3.1f);g.arena.Tick();foreach(var actor in g.actors)actor.enabled=false;yield return null;
            Check(gun&&ammo&&gun.gameObject.activeInHierarchy&&g.actors.Count==10,"corpse respawn preserves ground equipment and bounded actor count");
            Check(gun&&gun.model&&gun.model.gameObject.activeInHierarchy,"dropped arena weapon has a visible pickup model");
            int before=player.reserves[(int)Weapon.All[weapon].ammunition];
            Check(gun&&gun.Collect(player)&&player.Current.name.Contains("M416")&&player.magazines[player.weaponIndex]==7,"player collects defeated enemy weapon with its remaining magazine");
            Check(player.reserves[(int)Weapon.All[weapon].ammunition]==before,"weapon pickup does not fabricate reserve ammunition");
            Check(ammo&&ammo.Collect(player)&&player.reserves[(int)Weapon.All[weapon].ammunition]==before+23,"player can independently collect all enemy reserve rounds");
            g.arena.CleanupDrops();Check(!g.loot.Contains(gun)&&!g.loot.Contains(ammo),"collected death drops leave the search index");
            Time.timeScale=10;yield return new WaitForSeconds(TeamArena.DropLifetime+.1f);g.arena.CleanupDrops();Time.timeScale=1;
            Check(g.arena.DeathDropCount==0,"uncollected equipment expires after 45 seconds instead of accumulating");
            var supply=g.loot.Find(l=>l&&l.kind==LootKind.Ammo&&!l.taken);player.Teleport(supply.transform.position-Vector3.forward);Physics.SyncTransforms();
            var results=new List<LootPickup>();g.lootIndex.Query(g.loot,player.transform.position,3.2f,results);Check(results.Contains(supply)&&supply.Collect(player),"arena refill source is initially indexed and collectible");
            int oldCount=g.loot.Count;g.arena.Tick();Time.timeScale=10;yield return new WaitForSeconds(15.1f);Time.timeScale=1;g.arena.Tick();
            g.lootIndex.Query(g.loot,player.transform.position,3.2f,results);
            Check(g.loot.Count==oldCount&&results.Exists(l=>l!=supply&&l.kind==LootKind.Ammo),"same-count supply replacement invalidates spatial index");
            g.ReturnToMenu();yield return null;Check(g.loot.Count==0,"arena teardown clears all surviving equipment");
        }
    }
}
