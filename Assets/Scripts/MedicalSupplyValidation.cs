using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Stormfall
{
    // Exercise the actual match spawn path, physical access, and consumable lifecycle.
    public sealed class MedicalSupplyValidation : MonoBehaviour
    {
        StormGame g;int checks,failed,errors;readonly List<string> rows=new List<string>();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach()
        {
            if(!Array.Exists(Environment.GetCommandLineArgs(),s=>s=="-storm-medical-test"))return;
            StormGame.I.world.enabled=false;StormGame.I.world.GetComponent<NearGroundCover>().enabled=false;
            StormGame.I.gameObject.AddComponent<MedicalSupplyValidation>();
        }
        void Check(bool ok,string message){checks++;if(!ok)failed++;var line=(ok?"PASS ":"FAIL ")+message;rows.Add(line);Debug.Log(line);}
        void Log(string message,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception){errors++;rows.Add(message+" "+stack);}}
        IEnumerator Start()
        {
            yield return null;g=StormGame.I;Application.logMessageReceived+=Log;
            try{Run();}catch(Exception e){Debug.LogException(e);}
            var folder="Validation/MedicalModels/Map"+g.mapIndex;Directory.CreateDirectory(folder);
            var summary="MEDICAL_SUPPLY_"+(failed+errors==0?"PASS":"FAIL")+" checks="+checks+" failures="+failed+" errors="+errors;
            rows.Add(summary);File.WriteAllLines(folder+"/results.txt",rows);Debug.Log(summary);Application.logMessageReceived-=Log;Application.Quit(failed+errors==0?0:1);
        }
        void Run()
        {
            g.nightBattle=false;g.StartMatch(false,81730);g.enabled=false;g.flight.enabled=false;g.flight.staging=false;g.flight.aircraft.gameObject.SetActive(false);g.state=MatchState.Playing;
            foreach(var actor in g.actors){actor.enabled=false;actor.gameObject.SetActive(false);}
            var p=g.player;p.gameObject.SetActive(true);p.deployment=DeploymentStage.Landed;p.medkits=0;
            foreach(Transform child in g.world.transform)if(child.name.StartsWith("Streamed sector"))child.gameObject.SetActive(true);
            var original=LootDistribution.Build(g.world.lootAnchors,g.MatchSeed);var optics=LootDistribution.AdditionalOptics(g.world.lootAnchors,g.MatchSeed);
            var extras=LootDistribution.AdditionalMedical(g.world.lootAnchors,g.MatchSeed);int medkitCount=extras.Count;extras.AddRange(LootDistribution.AdditionalMedical(g.world.lootAnchors,g.MatchSeed,true));int start=original.Length+optics.Count;
            Check(g.loot.Count==start+extras.Count,"all medical extras spawn exactly once without airdrops");
            bool preserved=true;for(int i=0;i<original.Length;i++)preserved&=g.loot[i].kind==original[i];Check(preserved,"baseline gun, ammo, medicine and equipment allocations unchanged");
            var districtCounts=new int[25];int indoor=0,outdoor=0;
            for(int i=0;i<extras.Count;i++)
            {
                var anchor=extras[i];var item=g.loot[start+i];districtCounts[LootDistribution.District(anchor)]++;
                if(anchor.outdoor)outdoor++;else indoor++;
                Check(item.kind==(i<medkitCount?LootKind.Medkit:LootKind.Bandage)&&item.environmental&&anchor.groundFloor&&item.transform.position==anchor.position,"physical medical ground pickup "+i);
                p.Teleport(anchor.position-anchor.rotation*Vector3.forward*.65f);Physics.SyncTransforms();
                Check(item.CanCollect(p),"same-room line of sight and reach "+i+" at "+anchor.position);
                bool clear=true;foreach(var hit in Physics.OverlapSphere(anchor.position+Vector3.up*.18f,.12f,~0,QueryTriggerInteraction.Ignore))
                    if(!hit.GetComponentInParent<Combatant>()&&!hit.GetComponentInParent<LootPickup>())clear=false;
                Check(clear,"medicine not embedded in wall or furniture "+i);
            }
            Check(extras.Count-medkitCount>medkitCount,"bandages more common than extra medkits");
            rows.Add("SUPPLY_COUNTS map="+g.mapIndex+" medkits="+(Array.FindAll(original,k=>k==LootKind.Medkit).Length+medkitCount)+" bandages="+(Array.FindAll(original,k=>k==LootKind.Bandage).Length+extras.Count-medkitCount));
            Check(indoor>0&&outdoor>0,"extra medical supplies cover interiors and rural sites: "+indoor+" / "+outdoor);
            for(int d=0;d<25;d++)Check(districtCounts[d]>0,"ground medicine covers district "+d);
            var sample=g.loot[start];p.Teleport(sample.transform.position-sample.anchor.rotation*Vector3.forward*.65f);Physics.SyncTransforms();p.health=20;p.sprinting=false;
            Check(sample.Collect(p)&&p.medkits==1&&p.health==20,"naturally spawned medkit adds inventory without instant healing");
            Check(!sample.Collect(p)&&p.medkits==1,"pickup cannot duplicate");
            Check(p.BeginUse(false),"collected medkit starts treatment");p.TickActions(1);
            Check(p.health==20&&p.medkits==1,"treatment channels without early healing");p.TickActions(2.21f);
            Check(p.health==95&&p.medkits==0,"completed treatment consumes one and heals 75");p.TickActions(10);
            Check(p.health==95&&p.medkits==0,"treatment cannot complete twice");
            var bandage=g.loot[start+medkitCount];p.Teleport(bandage.transform.position-bandage.anchor.rotation*Vector3.forward*.65f);Physics.SyncTransforms();
            Check(bandage.Collect(p)&&p.bandages==1&&!bandage.Collect(p),"bandage picked once into inventory");
            p.health=20;Check(p.BeginUse(false)&&p.UsingBandage,"H falls back to bandage when medkits exhausted");p.TickActions(1);
            Check(p.health==20&&p.bandages==1,"bandage cannot heal before two-second channel completes");
            p.TickActions(1.01f);Check(p.health==45&&p.bandages==0,"bandage consumes exactly one and heals 25");
            p.bandages=2;p.health=90;Check(p.BeginBandage(),"T begins bandage with inventory");p.TickActions(2.01f);
            Check(p.health==100&&p.bandages==1&&!p.BeginBandage(),"bandage capped at 100 and cannot be used at full health");
            p.health=50;Check(p.BeginBandage(),"bandage can begin again after damage");p.sprinting=true;p.TickActions(.1f);p.sprinting=false;
            Check(p.bandages==1&&p.health==50&&p.useRemaining==0,"interrupted bandage consumes and heals nothing");
            p.medkits=1;Check(p.BeginUse(false)&&!p.UsingBandage,"H prefers medkit when both are carried");p.useRemaining=0;
            int beforeDrops=g.loot.Count;p.DropEquipment();Check(p.bandages==0&&g.loot.Count>beforeDrops,"bandages leave inventory on death drop");
            Check(g.loot.FindAll(item=>item.kind==LootKind.Bandage&&!item.environmental&&!item.taken).Count==1,"death emits carried bandage exactly once");
            var bot=(BotAgent)g.actors[1];bot.gameObject.SetActive(true);bot.deployment=DeploymentStage.Landed;bot.Teleport(p.transform.position+Vector3.right*2);bot.health=20;bot.medkits=0;bot.bandages=0;g.zoneRadius=g.nextRadius=10000;Physics.SyncTransforms();
            var dressing=g.SpawnLoot(bot.transform.position+Vector3.up*.15f,LootKind.Bandage);
            Check(dressing.Collect(bot)&&bot.bandages==1,"AI picks real bandage into inventory");
            Check(bot.BeginTreatment(false),"AI starts treatment with bandage when no medkits carried");bot.TickItemAction(1);
            Check(bot.health==20&&bot.bandages==1,"AI bandage has no early healing");bot.TickItemAction(1.01f);
            Check(bot.health==45&&bot.bandages==0,"AI consumes one bandage and restores 25");
        }
    }
}
