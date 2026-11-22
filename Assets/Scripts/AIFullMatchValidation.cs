using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Stormfall
{
    // Full natural deployment and shrinking-zone simulation, with only the observer protected.
    public sealed class AIFullMatchValidation : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach()
        {
            if(!Array.Exists(Environment.GetCommandLineArgs(),s=>s=="-storm-ai-match-test"))return;
            var g=StormGame.I;g.automated=true;g.world.enabled=false;g.world.GetComponent<NearGroundCover>().enabled=false;g.gameObject.AddComponent<AIFullMatchValidation>();
        }
        sealed class Sample {public string name;public Vector3 previous,anchor;public bool landed;public float idle,local,maxIdle,maxLocal,travel;public int pickups,kills,recoveries,treatments,grenades,ambushes;}
        readonly Dictionary<BotAgent,Sample> samples=new Dictionary<BotAgent,Sample>();
        readonly List<string> lines=new List<string>();int failures,errors;
        void Log(string text){lines.Add(text);Debug.Log(text);}
        void Check(bool ok,string text){Log((ok?"PASS ":"FAIL ")+text);if(!ok)failures++;}
        void OnLog(string message,string stack,LogType type){if(type==LogType.Exception||type==LogType.Error){errors++;lines.Add(message+stack);}}
        static float Flat(Vector3 a,Vector3 b){a.y=b.y;return Vector3.Distance(a,b);}
        IEnumerator Start()
        {
            Application.logMessageReceived+=OnLog;yield return null;var g=StormGame.I;
            int seed=87211+g.mapIndex;var args=Environment.GetCommandLineArgs();for(int i=0;i<args.Length-1;i++)if(args[i]=="-storm-match-seed")int.TryParse(args[i+1],out seed);
            g.StartMatch(false,seed);g.player.enabled=false;
            foreach(var a in g.actors)
            {
                // Cosmetic hair physics has no role in this no-rendering simulation.
                foreach(var motion in a.visual.GetComponentsInChildren<Behaviour>())if(motion.GetType().Name=="VRMSpringBone")motion.enabled=false;
                if(a is BotAgent b)samples[b]=new Sample{name=b.callsign};
            }
            QualitySettings.vSyncCount=0;Application.targetFrameRate=-1;Time.timeScale=1;Time.captureDeltaTime=.025f;Time.maximumDeltaTime=.05f;
            float start=Time.time,nextSample=Time.time+1,nextReport=Time.time+120;bool observerRemoved=false;int landed=0;
            while(g.InMatch&&Time.time-start<1500)
            {
                g.player.health=100000;
                if(!observerRemoved&&g.flight.landings==100)
                {observerRemoved=true;g.flight.enabled=false;g.player.deployment=DeploymentStage.Aboard;g.player.Teleport(new Vector3(0,1000,0));g.player.motor.enabled=false;}
                if(Time.time>=nextSample)
                {
                    nextSample=Time.time+1;g.world.UpdateSectors(new Vector3(g.zoneCenter.x,600,g.zoneCenter.y),true);
                    foreach(var pair in samples)
                    {
                        var b=pair.Key;var s=pair.Value;if(!b||b.dead||b.deployment!=DeploymentStage.Landed)continue;
                        if(!s.landed){s.landed=true;landed++;s.previous=s.anchor=b.transform.position;}
                        float moved=Flat(b.transform.position,s.previous);s.previous=b.transform.position;s.travel+=moved;
                        s.idle=b.WantsMovement&&!b.water.swimming&&moved<.25f?s.idle+1:0;
                        if(b.WantsMovement&&!b.water.swimming&&Flat(b.transform.position,s.anchor)<6)s.local+=1;else{s.local=0;s.anchor=b.transform.position;}
                        s.maxIdle=Mathf.Max(s.maxIdle,s.idle);s.maxLocal=Mathf.Max(s.maxLocal,s.local);
                        s.pickups=b.pickups;s.kills=b.kills;s.recoveries=b.Recoveries;
                        s.treatments=b.TreatmentsCompleted;s.grenades=b.GrenadesThrown;s.ambushes=b.AmbushesStarted;
                        if(s.idle==8||s.local==35)
                        {
                            var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;var route=(List<Vector3>)typeof(BotAgent).GetField("path",flags).GetValue(b);
                            string diagnostic="MATCH_STALL actor="+s.name+" pos="+b.transform.position+" goal="+b.NavigationGoal+" state="+b.Intent+" idle="+s.idle+" local="+s.local+" pending="+Navigator.IsPathPending(b)+" blocked="+b.MotionBlockedSeconds+" pathIndex="+typeof(BotAgent).GetField("pathIndex",flags).GetValue(b)+" path="+string.Join(";",route);
                            foreach(var c in Physics.OverlapSphere(b.transform.position+Vector3.up,1.2f,~0,QueryTriggerInteraction.Ignore))if(!c.GetComponentInParent<Combatant>())diagnostic+=" collider="+c.name+" bounds="+c.bounds;
                            Log(diagnostic);
                        }
                    }
                }
                if(Time.time>=nextReport)
                {
                    nextReport=Time.time+120;int progressThrows=0,progressHeld=0,progressLoot=0;
                    foreach(var pair in samples){progressThrows+=pair.Key.GrenadesThrown;progressHeld+=pair.Key.AmbushesHeld;progressLoot+=pair.Key.GrenadesLooted;}
                    Log("MATCH_PROGRESS t="+(Time.time-start).ToString("F0")+" phase="+g.phase+" alive="+g.Alive+" landings="+g.flight.landings+" grenades="+progressThrows+" held="+progressHeld+" looted="+progressLoot);
                }
                yield return null;
            }
            int pickups=0,kills=0,recoveries=0,treatments=0,grenades=0,ambushes=0,looted=0,plans=0,observed=0,held=0;float worstIdle=0,worstLocal=0;
            foreach(var pair in samples)
            {
                var s=pair.Value;pickups+=s.pickups;kills+=s.kills;recoveries+=s.recoveries;worstIdle=Mathf.Max(worstIdle,s.maxIdle);worstLocal=Mathf.Max(worstLocal,s.maxLocal);
                var b=pair.Key;treatments+=b.TreatmentsCompleted;grenades+=b.GrenadesThrown;ambushes+=b.AmbushesStarted;
                looted+=b.GrenadesLooted;plans+=b.GrenadePlans;observed+=b.AirdropsObserved;held+=b.AmbushesHeld;
                Check(s.landed&&s.maxIdle<20&&s.maxLocal<35,"actor="+s.name+" travel="+s.travel.ToString("F1")+" idle="+s.maxIdle+" local="+s.maxLocal+" pickups="+s.pickups+" recoveries="+s.recoveries);
            }
            Check(g.state==MatchState.Finished,"natural match reaches completion elapsed="+(Time.time-start).ToString("F1")+" phase="+g.phase+" alive="+g.Alive);
            Check(g.flight.landings==100&&landed==99,"all 100 deploy and 99 bots observed on ground");
            Check(pickups>30&&kills>5,"finite pickups and actual combat pickups="+pickups+" kills="+kills);
            int trips=0;float driven=0;foreach(var pair in samples){trips+=pair.Key.VehicleTrips;driven+=pair.Key.DrivenMetres;}Log("AI_VEHICLES_MATCH trips="+trips+" metres="+driven.ToString("F1"));
            Log("AI_TACTICS_MATCH treatments="+treatments+" grenades="+grenades+" ambushes="+ambushes+" held="+held+" grenadesLooted="+looted+" throwPlans="+plans+" dropSightings="+observed+" seed="+seed);
            Log("AI_FULL_MATCH_"+(failures==0&&errors==0?"PASS":"FAIL")+" map="+g.mapIndex+" failures="+failures+" errors="+errors+" maxIdle="+worstIdle+" maxLocal="+worstLocal+" recoveries="+recoveries);
            string folder=Path.GetFullPath("Validation/AIBehavior/Match"+g.mapIndex);Directory.CreateDirectory(folder);File.WriteAllLines(Path.Combine(folder,"results.txt"),lines);
            Application.logMessageReceived-=OnLog;Time.captureDeltaTime=0;Time.timeScale=1;Application.Quit(failures==0&&errors==0?0:1);
        }
    }
}
