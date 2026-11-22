using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Stormfall
{
    // Opt-in player executable integration test. Never attached during normal play.
    public class AirborneValidation : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach()
        {if(Array.Exists(Environment.GetCommandLineArgs(),s=>s=="-storm-airborne-test")&&StormGame.I&&!StormGame.I.GetComponent<AirborneValidation>())StormGame.I.gameObject.AddComponent<AirborneValidation>();}
        string output;int checks,failures,errors;readonly List<string> lines=new List<string>();
        readonly HashSet<int> observedLandings=new HashSet<int>();
        readonly Dictionary<int,DeploymentStage> previous=new Dictionary<int,DeploymentStage>();
        void Check(bool value,string name){checks++;if(!value){failures++;Debug.LogError("AIRBORNE_CHECK_FAIL "+name);}lines.Add((value?"PASS ":"FAIL ")+name);}
        void Log(string text){lines.Add(text);Debug.Log(text);}
        void OnEnable(){Application.logMessageReceived+=OnLog;}
        void OnDisable(){Application.logMessageReceived-=OnLog;}
        void OnLog(string m,string stack,LogType t){if(t==LogType.Exception||t==LogType.Error&&!m.StartsWith("AIRBORNE_CHECK_FAIL")){errors++;lines.Add("RUNTIME_ERROR "+m+" "+stack);}}
        IEnumerator Screenshot(string name)
        {yield return new WaitForEndOfFrame();ScreenCapture.CaptureScreenshot(Path.Combine(output,name+".png"));yield return null;}
        IEnumerator Start()
        {
            output=Path.GetFullPath(Path.Combine(Application.dataPath,"../../../Validation/Airborne100/Player"));
            var args=Environment.GetCommandLineArgs();for(int i=0;i<args.Length-1;i++)if(args[i]=="-storm-airborne-output"&&!string.IsNullOrWhiteSpace(args[i+1]))output=Path.GetFullPath(args[i+1]);
            Directory.CreateDirectory(output);
            Debug.Log("AIRBORNE_TEST_STARTED");yield return null;var g=StormGame.I;g.StartMatch(false,71209);var p=g.player;var flight=g.flight;
            Check(g.actors.Count==100&&g.Alive==100,"100 actual participants");Check(flight.staging&&flight.Aboard==0&&flight.jumps==0&&flight.landings==0,"all start on birth island");
            foreach(var a in g.actors){Check(a.UsesFemaleModel,"female VRM model "+a.callsign);Check(a.deployment==DeploymentStage.SpawnIsland&&a.motor.enabled,"actor birth island "+a.callsign);Check(a.armor==0&&(!a.isPlayer?!((BotAgent)a).HasWeapon:!p.HasWeapon),"empty loadout "+a.callsign);previous[a.GetInstanceID()]=a.deployment;}
            yield return Screenshot("00-spawn-island");yield return new WaitForSeconds(AirborneDeployment.SpawnIslandTime+.25f);
            Check(!flight.staging&&flight.Aboard==100&&flight.jumps==0,"all board after birth island countdown");
            foreach(var a in g.actors)Check(a.deployment==DeploymentStage.Aboard&&!a.motor.enabled,"actor aboard "+a.callsign);
            Check(!p.TryFire()&&!p.BeginReload()&&!p.ThrowGrenade(),"no actions with empty inventory aboard");
            Check(!flight.Jump(p),"jump blocked during boarding");
            foreach(var l in g.loot){Check(l.environmental&&Enum.IsDefined(typeof(LootKind),l.kind),"valid indoor initial loot");Check((l.transform.position-l.anchor.position).sqrMagnitude<.001f,"loot uses architectural surface");}
            yield return new WaitForSeconds(1);yield return Screenshot("01-cabin-first-person");
            p.SetPerspective(true);yield return null;yield return Screenshot("02-cabin-third-person");p.SetPerspective(false);
            g.SetPaused(true);float before=flight.clock;yield return new WaitForSecondsRealtime(.3f);Check(flight.clock==before,"pause freezes aircraft");g.SetPaused(false);
            Time.timeScale=3;
            // The faster ram-air canopy reaches terrain sooner than the original prototype.
            // Verify the cabin separation window before the first descent can complete.
            while(flight.clock<16)yield return null;
            Check(flight.jumps>0&&flight.Aboard<100&&flight.landings==0,"AI leave aircraft before anyone reaches ground");
            Check(flight.Jump(p),"player jumps from aircraft");Check(p.deployment==DeploymentStage.Freefall,"freefall transition");
            Check((p.transform.position-flight.aircraft.position).magnitude<40,"player exits physical aircraft");
            p.thirdPerson=true;p.pitch=25;yield return new WaitForSeconds(1);Time.timeScale=1;yield return Screenshot("03-freefall");
            Check(!flight.OpenParachute(p),"high-altitude manual parachute is rejected");
            while(p.deployment==DeploymentStage.Freefall)yield return null;
            Check(p.deployment==DeploymentStage.Parachute,"automatic near-ground parachute");p.pitch=0;yield return null;yield return Screenshot("04-parachute");
            p.thirdPerson=false;Time.timeScale=3;
            float deadline=Time.time+230;
            while(Time.time<deadline&&flight.landings<100&&g.InMatch)
            {
                foreach(var a in g.actors)if(a){int id=a.GetInstanceID();if(a.deployment==DeploymentStage.Landed)observedLandings.Add(id);previous[id]=a.deployment;}
                // Keep the unattended observer alive while autonomous opponents fight.
                if(p.deployment==DeploymentStage.Landed)p.health=10000;
                yield return null;
            }
            Check(flight.jumps==100&&flight.Aboard==0,"all 100 jump");Check(flight.landings==100,"all 100 physically land");
            Check(p.deployment==DeploymentStage.Landed&&!p.HasWeapon,"player lands empty handed");Check(!p.TryFire(),"unarmed ground fire rejected");
            Time.timeScale=1;p.health=100;yield return Screenshot("05-ground-first-person-unarmed");
            p.thirdPerson=true;p.yaw=180;p.pitch=8;yield return new WaitForSeconds(.35f);yield return Screenshot("05b-ground-third-person-pose");p.thirdPerson=false;
            int armed=0,pickups=0;foreach(var a in g.actors)if(a is BotAgent b){if(b.HasWeapon)armed++;pickups+=b.pickups;}
            Log("AIRBORNE_COUNTS jumps="+flight.jumps+" landings="+flight.landings+" armedLivingBots="+armed+" observedPickups="+pickups+" alive="+g.Alive);
            Check(armed>5&&pickups>5,"AI obtain finite real pickups");
            LootPickup weapon=null;foreach(var l in g.loot)if(l&&!l.taken&&l.IsWeapon&&l.anchor.groundFloor){bool clear=true;foreach(var a in g.actors)if(a&&!a.dead&&a!=p&&(a.transform.position-l.transform.position).sqrMagnitude<80*80)clear=false;if(clear){weapon=l;break;}}
            Check(weapon!=null,"weapon remains available for player");
            if(weapon)
            {
                Check(!weapon.Collect(p),"remote pickup rejected");
                p.Teleport(weapon.anchor.inside);g.world.UpdateSectors(p.transform.position,true);yield return null;Physics.SyncTransforms();
                // A test positioning step, not gameplay movement: stand next to the actual indoor anchor.
                Vector3 stand=weapon.transform.position+weapon.anchor.rotation*new Vector3(0,.1f,-1.2f);p.Teleport(stand);yield return null;Physics.SyncTransforms();
                Vector3 look=weapon.transform.position+Vector3.up*.1f-p.Eye;p.yaw=Quaternion.LookRotation(look).eulerAngles.y;p.pitch=55;
                yield return new WaitForSeconds(.6f);yield return Screenshot("06-indoor-loot");
                bool blocked=Physics.Linecast(p.Eye,weapon.transform.position+Vector3.up*.25f,out var obstruction,~0,QueryTriggerInteraction.Ignore);
                Log("PICKUP_DIAGNOSTIC kind="+weapon.kind+" taken="+weapon.taken+" distance="+Vector3.Distance(p.transform.position,weapon.transform.position)+" eye="+p.Eye+" item="+weapon.transform.position+" blocked="+blocked+" collider="+(blocked?obstruction.collider.name:"none"));
                Check(weapon.Collect(p),"nearby visible indoor weapon collected");Check(!weapon.Collect(p),"same item cannot be claimed twice");Check(p.HasWeapon&&p.magazines[p.weaponIndex]>0,"pickup arms player");
                p.pitch=0;yield return null;yield return Screenshot("07-first-person-weapon");Check(p.TryFire(),"collected weapon fires");
            }
            p.health=1;p.Damage(1000,null,false,true);Check(g.state==MatchState.Finished&&!g.won,"death finishes match");
            g.StartMatch(false,71210);Check(g.Alive==100&&g.flight.staging&&!g.player.HasWeapon,"restart resets birth island and inventory");g.ReturnToMenu();Check(g.actors.Count==0&&!g.player,"return to menu cleans up actors");
            yield return null;Check(errors==0,"no runtime errors");string result="STORM_AIRBORNE_"+(failures==0&&errors==0?"PASS":"FAIL")+" checks="+checks+" failed="+failures+" errors="+errors;
            Log(result);File.WriteAllLines(Path.Combine(output,"results.txt"),lines);Application.Quit(failures==0&&errors==0?0:1);
        }
    }
}
