using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace Stormfall
{
    // Opt-in executable tests: actual BotAgent.Update, controller physics and decision logic.
    public sealed class AIBehaviorValidation : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach()
        {
            if(!Array.Exists(Environment.GetCommandLineArgs(),s=>s=="-storm-ai-test"))return;
            var g=StormGame.I;g.world.enabled=false;g.world.GetComponent<NearGroundCover>().enabled=false;
            g.gameObject.AddComponent<AIBehaviorValidation>();
        }
        int failures,errors,checks;string folder;readonly List<string> results=new List<string>();
        readonly List<BotAgent> bots=new List<BotAgent>();
        static void Set(object obj,string field,object value){obj.GetType().GetField(field,BindingFlags.NonPublic|BindingFlags.Instance).SetValue(obj,value);}
        static object Get(object obj,string field)=>obj.GetType().GetField(field,BindingFlags.NonPublic|BindingFlags.Instance).GetValue(obj);
        void Check(bool ok,string text){checks++;string line=(ok?"PASS ":"FAIL ")+text;results.Add(line);Debug.Log(line);if(!ok)failures++;}
        void Log(string m,string stack,LogType t){if(t==LogType.Error||t==LogType.Exception){errors++;results.Add(m+" "+stack);}}
        static float Distance(Vector3 a,Vector3 b){a.y=b.y;return Vector3.Distance(a,b);}
        static void Box(Transform root,Vector3 pos,Vector3 size){var o=new GameObject("AI test collision");o.transform.SetParent(root,false);o.transform.localPosition=pos;o.AddComponent<BoxCollider>().size=size;}
        void Position(BotAgent bot,Vector3 start,Vector3 goal,bool autonomous=false)
        {
            bot.enabled=false;Set(bot,"crouchedRecovery",false);bot.motor.height=1.8f;bot.motor.center=Vector3.up*.9f;bot.Teleport(start);bot.deployment=DeploymentStage.Landed;bot.health=10000;bot.target=null;bot.lastAttacker=null;
            Set(bot,"initialized",true);Set(bot,"localAnchor",start);Set(bot,"localSeconds",0f);Set(bot,"previous",start);Set(bot,"destination",goal);Set(bot,"think",autonomous?0f:99999f);Set(bot,"nextPath",0f);
            Set(bot,"pathGoal",Vector3.zero);((List<Vector3>)Get(bot,"path")).Clear();Set(bot,"pathIndex",0);Set(bot,"lootTarget",null);Set(bot,"gravity",0f);
            Set(bot,"<Intent>k__BackingField",BotIntent.Patrol);Set(bot,"lastSeenTime",-100f);Set(bot,"recoveryPending",false);Set(bot,"recoveryAttempts",0);
            ((Queue<Vector3>)Get(bot,"history")).Clear();Set(bot,"<MotionBlockedSeconds>k__BackingField",0f);
            typeof(BotAgent).GetMethod("ResetProgress",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(bot,null);
            bot.enabled=true;Physics.SyncTransforms();
        }
        IEnumerator Fixture(int kind,float angle)
        {
            var root=new GameObject("Live controller fixture");root.transform.SetPositionAndRotation(new Vector3(0,600,0),Quaternion.Euler(0,angle,0));
            Box(root.transform,new Vector3(0,-.1f,0),new Vector3(80,.2f,80));Vector3 start,goal;
            if(kind==0){Box(root.transform,new Vector3(0,1.5f,0),new Vector3(.2f,3,12));start=new Vector3(-5,.1f,-4);goal=new Vector3(5,.1f,4);}
            else if(kind==1){Box(root.transform,new Vector3(0,1.5f,0),new Vector3(.25f,3,10));Box(root.transform,new Vector3(3,1.5f,5),new Vector3(6,3,.25f));start=new Vector3(-3,.1f,0);goal=new Vector3(4,.1f,3);}
            else if(kind==2){Box(root.transform,new Vector3(-3.6625f,1.5f,0),new Vector3(8.675f,3,.3f));Box(root.transform,new Vector3(5.1625f,1.5f,0),new Vector3(5.675f,3,.3f));start=new Vector3(0,.1f,-5);goal=new Vector3(0,.1f,5);}
            else if(kind==3){Box(root.transform,new Vector3(-4,1.5f,-1),new Vector3(.25f,3,10));Box(root.transform,new Vector3(4,1.5f,-1),new Vector3(.25f,3,10));Box(root.transform,new Vector3(0,1.5f,4),new Vector3(8,3,.25f));start=new Vector3(0,.1f,0);goal=new Vector3(0,.1f,9);}
            else if(kind==4)
            {
                var rock=new GameObject("Boulder margin regression");rock.transform.SetParent(root.transform,false);rock.transform.localPosition=new Vector3(0,2.2f,0);rock.AddComponent<SphereCollider>().radius=5.44f;
                start=new Vector3(-5.77f,.04f,0);goal=new Vector3(-12,.04f,4);
                Physics.SyncTransforms();
                Check(Navigator.Clear(root.transform.TransformPoint(start),root.transform.TransformPoint(goal)),"overlapping safety margin permits outward retreat rotation="+angle);
                Check(!Navigator.Clear(root.transform.TransformPoint(start),root.transform.TransformPoint(new Vector3(10,.04f,0))),"overlapping safety margin still blocks inward traversal rotation="+angle);
            }
            else if(kind==5){Box(root.transform,new Vector3(0,.55f,0),new Vector3(.25f,1.1f,14));start=new Vector3(0,1.14f,0);goal=new Vector3(6,.04f,0);}
            else if(kind==6){Box(root.transform,new Vector3(0,1.625f,0),new Vector3(10,3.25f,10));start=new Vector3(0,3.29f,0);goal=new Vector3(8,.04f,0);}
            else if(kind==7){Box(root.transform,new Vector3(4,.3f,0),new Vector3(6,.6f,8));start=new Vector3(0,.04f,0);goal=new Vector3(10,.04f,0);}
            else if(kind==8){Box(root.transform,new Vector3(0,3.25f,0),new Vector3(10,6.5f,10));start=new Vector3(0,6.54f,0);goal=new Vector3(8,.04f,0);}
            else{Box(root.transform,new Vector3(0,.1f,0),new Vector3(30,.2f,30));Box(root.transform,new Vector3(0,.8f,0),new Vector3(2.6f,.12f,1.3f));start=new Vector3(1.7f,.24f,.9f);goal=new Vector3(-3,.24f,1);}
            var bot=bots[0];start=root.transform.TransformPoint(start);goal=root.transform.TransformPoint(goal);Position(bot,start,goal);
            float deadline=Time.time+22;while(Time.time<deadline&&(Distance(bot.transform.position,goal)>.9f||Mathf.Abs(bot.transform.position.y-goal.y)>.4f))yield return null;
            Check(Distance(bot.transform.position,goal)<.9f&&Mathf.Abs(bot.transform.position.y-goal.y)<.4f,"actual Update reaches fixture="+kind+" rotation="+angle+" remaining="+Distance(bot.transform.position,goal).ToString("F2")+" heightError="+Mathf.Abs(bot.transform.position.y-goal.y).ToString("F2")+" state="+bot.Intent);
            bot.enabled=false;bot.Teleport(new Vector3(100,700,100));root.SetActive(false);Destroy(root);yield return null;
        }
        IEnumerator Crowd()
        {
            var root=new GameObject("Contested door");root.transform.position=new Vector3(0,600,0);Box(root.transform,new Vector3(0,-.1f,0),new Vector3(80,.2f,80));
            Box(root.transform,new Vector3(-5.4125f,1.5f,0),new Vector3(9.175f,3,.3f));Box(root.transform,new Vector3(5.4125f,1.5f,0),new Vector3(9.175f,3,.3f));
            var goals=new Vector3[8];var reached=new bool[8];
            for(int i=0;i<8;i++){float side=i%2==0?1:-1;var start=new Vector3((i/2-1.5f)*1.2f,600.1f,side*(4+i/2));goals[i]=new Vector3(start.x,600.1f,-side*7);Position(bots[i],start,goals[i]);bots[i].AcquireWeapon(0);}
            float end=Time.time+35;
            while(Time.time<end){int n=0;for(int i=0;i<8;i++){Set(bots[i],"think",99999f);if(Distance(bots[i].transform.position,goals[i])<1){reached[i]=true;bots[i].enabled=false;bots[i].Teleport(new Vector3(100+i*3,700,100));}if(reached[i])n++;}if(n==8)break;yield return null;}
            for(int i=0;i<8;i++){Check(reached[i],"opposing traffic clears door actor="+i+" state="+bots[i].Intent+" pos="+bots[i].transform.position);bots[i].enabled=false;bots[i].Teleport(new Vector3(100+i*3,700,100));}
            root.SetActive(false);Destroy(root);yield return null;
        }
        IEnumerator LowFrameRate()
        {
            Time.timeScale=1;Time.captureDeltaTime=1f/15;
            yield return Fixture(2,37);
            Time.captureDeltaTime=0;Time.timeScale=2;
        }
        IEnumerator DistantHeight()
        {
            var root=new GameObject("Distant hill and local roof regression");root.transform.position=new Vector3(0,600,0);
            Box(root.transform,new Vector3(0,-.1f,0),new Vector3(100,.2f,100));Box(root.transform,new Vector3(21,3.25f,0),new Vector3(12,.2f,12));Physics.SyncTransforms();
            var route=new List<Vector3>();Navigator.Find(new Vector3(0,600.04f,0),new Vector3(80,612,0),route);
            Check(route.Count>0&&route[route.Count-1].x>18&&route[route.Count-1].y<601,"distant hill altitude does not select inaccessible local rooftop");
            root.SetActive(false);Destroy(root);yield return null;
        }
        IEnumerator Priorities()
        {
            var g=StormGame.I;var root=new GameObject("Decision fixture");root.transform.position=new Vector3(0,600,0);Box(root.transform,new Vector3(0,-.1f,0),new Vector3(100,.2f,100));
            var bot=bots[0];var attacker=bots[1];Position(attacker,new Vector3(0,600.1f,-15),Vector3.zero);attacker.enabled=false;attacker.AcquireWeapon(0);
            var loot=g.SpawnLoot(new Vector3(8,600.1f,0),LootKind.Rifle);
            Position(bot,new Vector3(0,600.1f,0),Vector3.zero,true);bot.weaponType=-1;Set(bot,"ammo",0);bot.reserve=0;
            yield return new WaitForSeconds(.6f);Check(bot.Intent==BotIntent.Evade||bot.Intent==BotIntent.Scavenge,"unarmed makes survival decision");
            bot.Damage(1,attacker);Vector3 before=bot.transform.position;yield return new WaitForSeconds(1.5f);
            Check(bot.Intent==BotIntent.Evade&&Distance(before,bot.transform.position)>2,"attacked looter reacts and moves instead of ignoring damage");
            g.zoneRadius=3;g.nextCenter=new Vector2(100,0);g.nextRadius=20;Set(bot,"think",0f);yield return new WaitForSeconds(.6f);
            Check(bot.Intent==BotIntent.Rotate,"storm priority beats loot and duel");g.zoneRadius=g.nextRadius=10000;g.zoneCenter=g.nextCenter=Vector2.zero;
            bot.enabled=false;bot.Teleport(new Vector3(100,700,100));attacker.Teleport(new Vector3(110,700,100));loot.gameObject.SetActive(false);loot.available=false;
            root.SetActive(false);Destroy(root);yield return null;
        }
        IEnumerator InaccessibleLoot()
        {
            var g=StormGame.I;var root=new GameObject("Unreachable loot fixture");root.transform.position=new Vector3(0,600,0);
            Box(root.transform,new Vector3(0,-.1f,0),new Vector3(100,.2f,100));Box(root.transform,new Vector3(5,1.5f,0),new Vector3(3,3,3));
            var blocked=g.SpawnLoot(new Vector3(5,600.1f,0),LootKind.Rifle);var reachable=g.SpawnLoot(new Vector3(-14,600.1f,0),LootKind.Rifle);
            var bot=bots[0];Position(bot,new Vector3(0,600.1f,0),Vector3.zero,true);bot.weaponType=-1;Set(bot,"ammo",0);bot.reserve=0;bot.lastHitTime=-100;
            yield return new WaitForSeconds(.5f);Check((LootPickup)Get(bot,"lootTarget")==blocked,"looter initially selects nearest sealed supply");
            float deadline=Time.time+32;while(Time.time<deadline&&!reachable.taken)yield return null;
            Check(reachable.taken&&!blocked.taken&&bot.HasWeapon,"unreachable supply is abandoned; reachable real pickup collected");
            bot.enabled=false;bot.Teleport(new Vector3(100,700,100));blocked.available=false;reachable.available=false;root.SetActive(false);Destroy(root);yield return null;
        }
        IEnumerator FairQueue()
        {
            Navigator.Build(StormGame.I.world);var served=new HashSet<BotAgent>();int frames=0;
            while(served.Count<bots.Count&&frames<110)
            {foreach(var bot in bots)if(!served.Contains(bot)&&Navigator.TryReserveSearch(bot))served.Add(bot);frames++;yield return null;}
            Check(served.Count==99,"FIFO search budget serves all 99 requesters without starvation frames="+frames);
            Navigator.Build(StormGame.I.world);
        }
        IEnumerator DoorLoot()
        {
            var g=StormGame.I;var root=new GameObject("Doorway loot staging regression");root.transform.position=new Vector3(0,600,0);
            Box(root.transform,new Vector3(0,-.1f,0),new Vector3(80,.2f,80));
            Box(root.transform,new Vector3(-5.4125f,1.5f,0),new Vector3(9.175f,3,.3f));Box(root.transform,new Vector3(5.4125f,1.5f,0),new Vector3(9.175f,3,.3f));
            Vector3 entry=new Vector3(0,600.1f,-3),inside=new Vector3(0,600.1f,1.5f);
            var loot=g.SpawnLoot(new Vector3(0,600.1f,4.8f),LootKind.Rifle);loot.environmental=true;loot.anchor=new LootAnchor{entry=entry,inside=inside,position=loot.transform.position,rotation=Quaternion.identity,groundFloor=true};
            var bot=bots[0];Position(bot,entry,entry,true);bot.weaponType=-1;Set(bot,"ammo",0);bot.reserve=0;bot.lastHitTime=-100;
            float until=Time.time+8;while(Time.time<until&&!loot.taken)yield return null;
            Check(loot.taken&&bot.HasWeapon,"looter advances past inside staging point and collects beyond pickup radius");
            bot.enabled=false;bot.Teleport(new Vector3(100,700,100));loot.available=false;root.SetActive(false);Destroy(root);yield return null;
        }
        IEnumerator ObservedStallLocation()
        {
            var g=StormGame.I;
            if(g.mapIndex==2){yield return ObservedProbe(new Vector3(472.16f,16.89f,2113.66f),new Vector3(462.41f,16.27f,2115.91f),true);yield break;}
            if(g.mapIndex==1){
                yield return ObservedProbe(new Vector3(784.79f,21.37f,-2323.36f),new Vector3(825.09f,18.71f,-2349.99f));
                foreach(var start in new[]{new Vector3(277.43f,33.85f,-1216.86f),new Vector3(-3.39f,15.71f,1933.15f)}){
                    float nearest=float.PositiveInfinity;Vector3 exit=start;
                    foreach(var anchor in g.world.lootAnchors)if(anchor.groundFloor){float d=(anchor.entry-start).sqrMagnitude;if(d<nearest){nearest=d;exit=anchor.entry;}}
                    yield return ObservedProbe(start,exit);
                }yield break;
            }
            yield return ObservedProbe(new Vector3(-239.75f,44.22f,-206.25f),new Vector3(-237.50f,42.86f,-216.00f));
            yield return ObservedProbe(new Vector3(71.23f,59.54f,135.79f),new Vector3(54.46f,57.48f,115.82f));
            foreach(var start in new[]{new Vector3(1444.84f,47.95f,551.82f),new Vector3(-62.67f,49.54f,-59.99f),new Vector3(105.05f,52.45f,4.28f),new Vector3(-2096.34f,30.58f,-959.87f),new Vector3(825.35f,49.75f,64.59f),new Vector3(1245.44f,52.91f,805.74f),new Vector3(-1836.48f,35.98f,-794.64f),new Vector3(-2100.08f,35.34f,-958.43f),new Vector3(794.42f,53.75f,2177.50f)})
            {
                float best=float.PositiveInfinity;Vector3 exit=start;
                foreach(var anchor in g.world.lootAnchors)if(anchor.groundFloor){float d=(anchor.entry-start).sqrMagnitude;if(d<best){best=d;exit=anchor.entry;}}
                yield return ObservedProbe(start,exit);
            }
            Vector3 coast=new Vector3(-2483.73f,.09f,-580.36f),shore=coast;bool found=false;
            for(int r=5;r<=200&&!found;r+=5)for(int i=0;i<24;i++)
            {float a=i*Mathf.PI/12;Vector3 p=IslandWorld.Ground(coast.x+Mathf.Cos(a)*r,coast.z+Mathf.Sin(a)*r,.1f);if(p.y>1.5f&&!g.world.Blocked(p,.5f)){shore=p;found=true;break;}}
            Check(found,"dry shore available for stranded shallow-water actor");if(found)yield return ObservedProbe(coast,shore);
        }
        IEnumerator ObservedProbe(Vector3 start,Vector3 goal,bool recovery=false)
        {
            var g=StormGame.I;foreach(var b in bots){b.enabled=false;b.Teleport(new Vector3(200+bots.IndexOf(b)*3,700,200));}
            var bot=bots[0];
            Position(bot,start,goal);bot.AcquireWeapon(0);g.world.UpdateSectors(start,true);Physics.SyncTransforms();
            if(recovery)typeof(BotAgent).GetMethod("BeginRecovery",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(bot,null);
            var route=new List<Vector3>();Navigator.Find(start,goal,route);Debug.Log("PROBE_INITIAL from="+start+" to="+goal+" path="+string.Join(";",route));
            float report=Time.time+3,until=Time.time+35;while(Time.time<until&&(Distance(bot.transform.position,goal)>1.2f||Mathf.Abs(bot.transform.position.y-goal.y)>.5f))
            {
                Set(bot,"think",99999f);
                if(Time.time>=report){report=Time.time+3;Debug.Log("PROBE_STEP pos="+bot.transform.position+" state="+bot.Intent+" index="+Get(bot,"pathIndex")+" goal="+bot.NavigationGoal+" path="+string.Join(";",(List<Vector3>)Get(bot,"path")));}
                yield return null;
            }
            bool arrived=Distance(bot.transform.position,goal)<1.5f&&Mathf.Abs(bot.transform.position.y-goal.y)<.5f;
            Check(arrived,"previous stall location reaches outdoor goal with vegetation collision active map="+g.mapIndex+" pos="+bot.transform.position+" remaining="+Distance(bot.transform.position,goal).ToString("F1"));
            if(!arrived)
            {
                Debug.Log("DESERT_PATH "+string.Join(";",(List<Vector3>)Get(bot,"path")));
                foreach(var c in Physics.OverlapSphere(bot.transform.position+Vector3.up,1.4f,~0,QueryTriggerInteraction.Ignore))Debug.Log("DESERT_COLLIDER "+c.name+" "+c.bounds);
            }
            bot.enabled=false;
        }
        sealed class Sample {public Vector3 anchor;public float stationary,maxStationary,localTime,maxLocal,travel,nextDiagnostic;public int recoveries;}
        IEnumerator Soak()
        {
            var g=StormGame.I;g.StartMatch(false,92317+g.mapIndex);g.enabled=false;g.flight.enabled=false;g.flight.staging=false;g.flight.clock=91;g.state=MatchState.Playing;
            g.player.enabled=false;g.player.deployment=DeploymentStage.Aboard;g.player.Teleport(new Vector3(0,1000,0));g.zoneRadius=g.nextRadius=10000;g.zoneCenter=g.nextCenter=Vector2.zero;
            Time.timeScale=2;bots.Clear();foreach(var a in g.actors)if(a is BotAgent b)bots.Add(b);
            var samples=new Dictionary<BotAgent,Sample>();int index=0;
            foreach(var b in bots)
            {
                var anchor=g.world.lootAnchors[(index++*23)%g.world.lootAnchors.Count];
                Position(b,anchor.entry,anchor.entry,true);Set(b,"initialized",false);
                samples[b]=new Sample{anchor=b.transform.position};
            }
            g.world.UpdateSectors(g.player.transform.position,true);Physics.SyncTransforms();
            float duration=180,started=Time.time,previous=Time.time,nextSample=Time.time+1;
            while(Time.time-started<duration)
            {
                g.elapsed+=Time.deltaTime;
                if(Time.time>=nextSample)
                {
                    float dt=Time.time-previous;previous=Time.time;nextSample=Time.time+1;
                    g.world.UpdateSectors(g.player.transform.position,true);
                    foreach(var b in bots)if(b&&!b.dead)
                    {
                        var s=samples[b];float travelled=b.Travelled-s.travel;
                        s.stationary=b.WantsMovement&&travelled<.4f?s.stationary+dt:0;s.maxStationary=Mathf.Max(s.maxStationary,s.stationary);
                        if(b.WantsMovement&&Distance(b.transform.position,s.anchor)<6)s.localTime+=dt;else{s.localTime=0;s.anchor=b.transform.position;}
                        s.maxLocal=Mathf.Max(s.maxLocal,s.localTime);s.travel=b.Travelled;s.recoveries=b.Recoveries;
                        if(s.stationary>5&&Time.time>s.nextDiagnostic)
                        {
                            s.nextDiagnostic=Time.time+5;
                            string diag="AI_BLOCKED actor="+b.callsign+" pos="+b.transform.position+" goal="+b.NavigationGoal+" state="+b.Intent+" pathIndex="+Get(b,"pathIndex")+" path="+string.Join(";",(List<Vector3>)Get(b,"path"));
                            foreach(var c in Physics.OverlapSphere(b.transform.position+Vector3.up,1.2f,~0,QueryTriggerInteraction.Ignore))if(!c.GetComponentInParent<Combatant>())diag+=" collider="+c.name+" bounds="+c.bounds;
                            results.Add(diag);Debug.Log(diag);
                        }
                    }
                }
                yield return null;
            }
            int armed=0,pickups=0,recovered=0,searches=0;float worstIdle=0,worstLocal=0;
            foreach(var pair in samples)
            {
                var b=pair.Key;var s=pair.Value;
                string details="actor="+(b?b.callsign:"eliminated")+" travel="+s.travel.ToString("F1")+" blocked="+s.maxStationary.ToString("F1")+" local="+s.maxLocal.ToString("F1")+" recoveries="+s.recoveries+(b?" state="+b.Intent+" pos="+b.transform.position+" goal="+b.NavigationGoal:"");
                Check(s.maxStationary<20&&s.maxLocal<35,details);
                worstIdle=Mathf.Max(worstIdle,s.maxStationary);worstLocal=Mathf.Max(worstLocal,s.maxLocal);recovered+=s.recoveries;
                if(b){if(b.HasWeapon)armed++;pickups+=b.pickups;searches+=b.Searches;}
            }
            Check(armed>20&&pickups>20,"live finite loot acquired armed="+armed+" pickups="+pickups);
            Check(samples.Count==99,"all 99 bots monitored over 180 simulated seconds");
            string summary="AI_SOAK map="+g.mapIndex+" actors="+samples.Count+" worstStationary="+worstIdle.ToString("F1")+" worstLocal="+worstLocal.ToString("F1")+" recoveries="+recovered+" searches="+searches+" navMs="+Navigator.SearchMilliseconds.ToString("F1");results.Add(summary);Debug.Log(summary);
        }
        IEnumerator Start()
        {
            var g=StormGame.I;folder=Path.GetFullPath("Validation/AIBehavior/Map"+g.mapIndex);Directory.CreateDirectory(folder);Application.logMessageReceived+=Log;
            yield return null;g.StartMatch(false,92317);g.enabled=false;g.flight.enabled=false;g.flight.staging=false;g.flight.clock=91;g.state=MatchState.Playing;g.elapsed=20;
            g.world.enabled=false;g.world.GetComponent<NearGroundCover>().enabled=false;
            g.player.enabled=false;g.player.Teleport(new Vector3(200,700,200));g.zoneRadius=g.nextRadius=10000;g.zoneCenter=g.nextCenter=Vector2.zero;
            foreach(var a in g.actors)
            {
                foreach(var motion in a.visual.GetComponentsInChildren<Behaviour>())if(motion.GetType().Name=="VRMSpringBone")motion.enabled=false;
                if(a is BotAgent b){bots.Add(b);b.enabled=false;b.Teleport(new Vector3(100+bots.Count*3,700,100));}
            }
            QualitySettings.vSyncCount=0;Application.targetFrameRate=120;Time.timeScale=2;Time.maximumDeltaTime=.05f;
            bool probes=Array.Exists(Environment.GetCommandLineArgs(),s=>s=="-storm-ai-probes-only");
            bool fixtures=Array.Exists(Environment.GetCommandLineArgs(),s=>s=="-storm-ai-fixtures-only");
            if(g.mapIndex==0&&!probes){for(int type=0;type<10;type++){yield return Fixture(type,0);yield return Fixture(type,37);}yield return LowFrameRate();yield return DistantHeight();yield return Crowd();yield return Priorities();yield return InaccessibleLoot();yield return DoorLoot();yield return FairQueue();}
            if(!probes&&!fixtures)yield return Soak();yield return ObservedStallLocation();Time.timeScale=1;
            string end="AI_BEHAVIOR_"+(failures==0&&errors==0?"PASS":"FAIL")+" map="+g.mapIndex+" checks="+checks+" failures="+failures+" errors="+errors;Debug.Log(end);results.Add(end);File.WriteAllLines(Path.Combine(folder,"results.txt"),results);Application.logMessageReceived-=Log;Application.Quit(failures==0&&errors==0?0:1);
        }
    }
}
