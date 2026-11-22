using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace Stormfall
{
    // Opt-in natural opening: real flight, finite loot, damage, grenades and zone.
    public sealed class DeploymentBalanceValidation : MonoBehaviour
    {
        const BindingFlags Private=BindingFlags.NonPublic|BindingFlags.Instance;
        readonly List<string> lines=new List<string>(),timeline=new List<string>{"seconds,alive,landings,armed,developing,pickups,kills,phase,zoneRadius"};
        int failures,errors;bool baseline;string folder;StormGame g;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach()
        {
            if(!Array.Exists(Environment.GetCommandLineArgs(),s=>s=="-storm-deployment-balance-test"))return;
            var game=StormGame.I;game.automated=true;game.world.enabled=false;game.world.GetComponent<NearGroundCover>().enabled=false;
            game.gameObject.AddComponent<DeploymentBalanceValidation>();
        }
        void Note(string text){lines.Add(text);Debug.Log(text);}
        void Check(bool ok,string text){if(!ok)failures++;Note((ok?"PASS ":"FAIL ")+text);}
        void Error(string text,string stack,LogType type){if(type==LogType.Exception||type==LogType.Error){errors++;lines.Add(text+stack);}}
        static float Flat(Vector3 a,Vector3 b){a.y=b.y;return Vector3.Distance(a,b);}
        void CheckPlans()
        {
            var fields=new HashSet<Vector3>();foreach(var anchor in g.world.lootAnchors)if(anchor.outdoor)fields.Add(anchor.entry);
            int anchorsBefore=g.world.lootAnchors.Count;RuralSupplies.Ensure(g.world);
            Check(g.world.GetComponent<RuralSupplies>().Count>=120&&g.world.lootAnchors.Count==anchorsBefore,"substantial finite field supplies; repeated initialization does not duplicate loot");
            for(int seed=1;seed<=24;seed++)
            {
                AirborneDeployment.GenerateRoute(seed,out var start,out var end);
                var plan=BotLandingPlan.Build(g.world.lootAnchors,start,end,99,seed);
                var again=BotLandingPlan.Build(g.world.lootAnchors,start,end,99,seed);
                var unique=new HashSet<Vector3>();int rural=0,quiet=0,hot=0,largest=0,field=0;float ruralDensity=0,hotDensity=0;bool valid=true,same=true;
                foreach(var p in plan)
                {
                    unique.Add(p.point);if(fields.Contains(p.point))field++;int neighbors=0;
                    foreach(var q in plan)if(Flat(p.point,q.point)<150)neighbors++;
                    largest=Mathf.Max(largest,neighbors);
                    if(p.style==LandingStyle.Outskirts){rural++;ruralDensity+=p.nearbyBuildings;if(neighbors==1)quiet++;}
                    if(p.style==LandingStyle.HotDrop){hot++;hotDensity+=p.nearbyBuildings;}
                    valid&=IslandWorld.Height(p.point.x,p.point.z)>=3&&p.jumpTime>=11&&p.jumpTime<=84&&Flat(p.point,Vector3.Lerp(start,end,p.jumpTime/90))<=851;
                }
                for(int i=0;i<plan.Count;i++)same&=plan[i].point==again[i].point&&plan[i].jumpTime==again[i].jumpTime&&plan[i].style==again[i].style;
                Note("PLAN seed="+seed+" sites="+unique.Count+" rural="+rural+" outdoor="+field+" ruralSolo150="+quiet+" maxCluster150="+largest+" densityRural="+(ruralDensity/rural).ToString("F1")+" densityHot="+(hotDensity/hot).ToString("F1"));
                Check(valid&&same&&plan.Count==99,"seed "+seed+" deterministic dry reachable plans");
                Check(unique.Count>=90&&rural>=55&&quiet>=35&&largest<=8&&ruralDensity/rural<hotDensity/hot,"seed "+seed+" meaningful dispersal and quieter outskirts");
            }
        }
        void LegacyPlan(int seed)
        {
            // Reproduce the former exit-first nearest-anchor policy for a paired diagnostic.
            // Only this opt-in harness can replace production landing assignments.
            var times=(Dictionary<Combatant,float>)typeof(AirborneDeployment).GetField("jumpTimes",Private).GetValue(g.flight);
            var targets=(Dictionary<Combatant,Vector3>)typeof(AirborneDeployment).GetField("destinations",Private).GetValue(g.flight);
            UnityEngine.Random.InitState(seed);
            for(int i=0;i<g.actors.Count;i++)
            {
                var a=g.actors[i];float time=11+(i*37%99)/98f*74;times[a]=time;
                var exit=Vector3.Lerp(g.flight.routeStart,g.flight.routeEnd,time/90);float best=float.PositiveInfinity;Vector3 point=IslandLayout.Deployments[g.dropSite];
                foreach(var anchor in g.world.lootAnchors)if(anchor.groundFloor){float score=(anchor.entry-exit).sqrMagnitude+UnityEngine.Random.Range(0,160000);if(score<best){best=score;point=anchor.entry;}}
                targets[a]=point;if(a is BotAgent bot)bot.SetLandingPreference(LandingStyle.Balanced,point);
            }
        }
        void CheckDefence()
        {
            BotAgent bot=null;foreach(var a in g.actors)if(a is BotAgent b&&!b.dead){bot=b;break;}
            if(!bot){Check(false,"surviving operator available for defensive behavior test");return;}
            foreach(var a in g.actors)if(a&&a!=bot&&a!=g.player)a.gameObject.SetActive(false);
            g.enabled=false;g.flight.enabled=false;bot.enabled=false;g.player.enabled=false;
            bot.Teleport(new Vector3(0,600,0));g.player.Teleport(new Vector3(0,600,75));g.player.deployment=DeploymentStage.Landed;bot.deployment=DeploymentStage.Landed;
            bot.transform.rotation=Quaternion.identity;bot.health=100;bot.AcquireWeapon(0);bot.target=null;bot.lastAttacker=null;bot.lastHitTime=-100;
            g.zoneCenter=g.nextCenter=Vector2.zero;g.zoneRadius=g.nextRadius=10000;
            bot.SetLandingPreference(LandingStyle.Outskirts,bot.transform.position);
            typeof(BotAgent).GetField("landedAt",Private).SetValue(bot,Time.time);Physics.SyncTransforms();
            var decide=typeof(BotAgent).GetMethod("Decide",Private);
            Check(bot.Visible(g.player),"distant opponent is truly visible before development decision");
            decide.Invoke(bot,null);Check(!bot.target,"developing bot does not initiate a visible distant gunfight");
            bot.Damage(1,g.player);decide.Invoke(bot,null);Check(bot.target==g.player,"developing bot responds to actual incoming damage");
            bot.lastAttacker=null;bot.lastHitTime=-100;bot.target=null;g.player.Teleport(new Vector3(0,600,20));Physics.SyncTransforms();
            decide.Invoke(bot,null);Check(bot.target==g.player,"developing bot still acquires close threats");
            bot.target=null;g.player.Teleport(new Vector3(0,600,75));typeof(BotAgent).GetField("landedAt",Private).SetValue(bot,Time.time-181);Physics.SyncTransforms();
            decide.Invoke(bot,null);Check(bot.target==g.player,"development window expires and normal acquisition resumes");
            // The natural survivor can retain recovery, treatment or grenade state.
            // Arrival is a no-threat fixture; exercise rotation independently of those
            // higher-priority actions, which the tactical and full-match suites cover.
            Note("FINAL_CIRCLE_SETUP previousIntent="+bot.Intent+" itemBusy="+bot.ItemBusy);
            bot.CancelItemAction();bot.health=bot.armor=100;bot.medkits=bot.cells=bot.grenades=0;
            typeof(BotAgent).GetField("lastSeenTime",Private).SetValue(bot,-100f);
            typeof(BotAgent).GetMethod("SetIntent",Private).Invoke(bot,new object[]{BotIntent.Patrol,bot.transform.position});
            bot.target=null;g.player.deployment=DeploymentStage.Aboard;g.nextRadius=0;g.zoneRadius=110;g.zoneClock=0;g.phase=5;
            decide.Invoke(bot,null);
            Check(bot.Intent==BotIntent.Patrol&&Flat((Vector3)typeof(BotAgent).GetField("destination",Private).GetValue(bot),bot.transform.position)<.01f,"arrived final-circle bot holds position instead of repeatedly chasing a zero-radius point; intent="+bot.Intent);
            bot.Teleport(new Vector3(20,600,0));decide.Invoke(bot,null);Check(bot.Intent==BotIntent.Rotate,"final-circle arrival tolerance does not prevent necessary rotation; intent="+bot.Intent);
        }
        IEnumerator Start()
        {
            Application.logMessageReceived+=Error;yield return null;g=StormGame.I;var args=Environment.GetCommandLineArgs();
            int seed=87211+g.mapIndex;for(int i=0;i<args.Length-1;i++)if(args[i]=="-storm-match-seed")int.TryParse(args[i+1],out seed);
            baseline=Array.Exists(args,s=>s=="-storm-drop-legacy");folder=Path.GetFullPath("Validation/DeploymentBalance");
            for(int i=0;i<args.Length-1;i++)if(args[i]=="-storm-drop-output")folder=Path.GetFullPath(args[i+1]);Directory.CreateDirectory(folder);
            var work=Run(seed);while(true){object item;try{if(!work.MoveNext())break;item=work.Current;}catch(Exception e){Debug.LogException(e);break;}yield return item;}
            Note("DEPLOYMENT_BALANCE_"+(failures+errors==0?"PASS":"FAIL")+" map="+g.mapIndex+" seed="+seed+" baseline="+baseline+" failures="+failures+" errors="+errors);
            File.WriteAllLines(Path.Combine(folder,"results.txt"),lines);File.WriteAllLines(Path.Combine(folder,"timeline.csv"),timeline);
            Application.logMessageReceived-=Error;Time.captureDeltaTime=0;Time.timeScale=1;Application.Quit(failures+errors==0?0:1);
        }
        IEnumerator Run(int seed)
        {
            g.StartMatch(false,seed);g.player.enabled=false;g.player.health=100000;
            if(!baseline)CheckPlans();else LegacyPlan(seed);
            // Match RNG is controlled after the allocation comparison in both runs.
            UnityEngine.Random.InitState(seed^0x42B917);
            QualitySettings.vSyncCount=0;Application.targetFrameRate=-1;Time.timeScale=1;Time.captureDeltaTime=.025f;Time.maximumDeltaTime=.05f;
            float start=Time.time,nextSample=start,nextStreaming=start;int alive270=0,alive450=0;var landings=new Dictionary<BotAgent,Vector3>();
            var statistics=new Dictionary<BotAgent,int[]>();foreach(var a in g.actors)if(a is BotAgent b)statistics[b]=new int[2];
            while(g.InMatch&&Time.time-start<480)
            {
                g.player.health=100000;
                foreach(var a in g.actors)if(a&&a is BotAgent b){statistics[b][0]=b.pickups;statistics[b][1]=b.kills;if(!landings.ContainsKey(b)&&b.deployment==DeploymentStage.Landed)landings.Add(b,b.transform.position);}
                if(landings.Count==99&&g.flight.clock>=90){g.flight.enabled=false;g.player.deployment=DeploymentStage.Aboard;g.player.Teleport(new Vector3(0,1000,0));g.player.motor.enabled=false;}
                if(Time.time>=nextStreaming){nextStreaming=Time.time+1;g.world.UpdateSectors(new Vector3(g.zoneCenter.x,600,g.zoneCenter.y),true);}
                if(Time.time>=nextSample)
                {
                    nextSample+=30;int armed=0,developing=0,pickups=0,kills=0;
                    foreach(var s in statistics.Values){pickups+=s[0];kills+=s[1];}
                    foreach(var a in g.actors)if(a&&a is BotAgent b&&!b.dead){if(b.HasWeapon)armed++;if(b.Developing)developing++;}
                    int seconds=Mathf.RoundToInt(Time.time-start);timeline.Add(seconds+","+g.Alive+","+landings.Count+","+armed+","+developing+","+pickups+","+kills+","+g.phase+","+g.zoneRadius.ToString("F0"));
                    Note("OPENING t="+seconds+" alive="+g.Alive+" landed="+landings.Count+" armed="+armed+" developing="+developing+" pickups="+pickups+" kills="+kills+" phase="+g.phase);
                    if(seconds>=270&&alive270==0)alive270=g.Alive;if(seconds>=450&&alive450==0)alive450=g.Alive;
                }
                yield return null;
            }
            int accurate=0;foreach(var pair in landings)if(Flat(pair.Value,pair.Key.PlannedLanding)<100)accurate++;
            Check(landings.Count==99,"all 99 bots physically land; planned-near100m="+accurate);
            if(!baseline){Check(accurate>=90,"physical parachute steering reaches dispersed resource sites");Check(alive270>=35&&alive450>=25,"opening population alive270="+alive270+" alive450="+alive450);CheckDefence();}
        }
    }
}
