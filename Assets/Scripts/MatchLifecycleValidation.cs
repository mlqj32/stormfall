using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace Stormfall
{
    // Opt-in regression using the real vehicle, camera, match transitions and audio backend.
    public sealed class MatchLifecycleValidation : MonoBehaviour
    {
        const BindingFlags Private=BindingFlags.NonPublic|BindingFlags.Instance;
        readonly List<string> rows=new List<string>();
        StormGame g;AudioSource[] voices;int checks,failures,errors;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach()
        {
            if(Array.Exists(Environment.GetCommandLineArgs(),s=>s=="-storm-lifecycle-test"))
                StormGame.I.gameObject.AddComponent<MatchLifecycleValidation>();
        }
        void Check(bool ok,string label){checks++;if(!ok)failures++;string line=(ok?"PASS ":"FAIL ")+label;rows.Add(line);Debug.Log(line);}
        void Log(string message,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception){errors++;rows.Add(message+" "+stack);}}
        IEnumerator Start()
        {
            Application.logMessageReceived+=Log;var run=Run();
            while(true){object item;try{if(!run.MoveNext())break;item=run.Current;}catch(Exception e){Debug.LogException(e);break;}yield return item;}
            string result="MATCH_LIFECYCLE_"+(failures+errors==0?"PASS":"FAIL")+" checks="+checks+" failures="+failures+" errors="+errors;
            rows.Add(result);Debug.Log(result);Directory.CreateDirectory("Validation/VehicleAudioFix");File.WriteAllLines("Validation/VehicleAudioFix/results.txt",rows);
            Application.logMessageReceived-=Log;Application.Quit(failures+errors==0?0:1);
        }
        void FreezeMatch()
        {
            g.enabled=false;if(g.flight){g.flight.enabled=false;g.flight.aircraft.gameObject.SetActive(false);}
            foreach(var actor in g.actors){actor.enabled=false;if(actor!=g.player)actor.gameObject.SetActive(false);}
            g.player.deployment=DeploymentStage.Landed;g.player.health=10000;g.state=MatchState.Playing;
        }
        void CameraFrame(PlayerAgent player)=>typeof(PlayerAgent).GetMethod("LateUpdate",Private).Invoke(player,null);
        GameObject Box(string label,Vector3 position,Vector3 size)
        {
            var box=new GameObject(label);box.transform.SetParent(g.matchRoot);box.transform.position=position;box.AddComponent<BoxCollider>().size=size;return box;
        }
        void PrimeCombat(string label)
        {
            StormFX.I.ResetMatchEffects();
            for(int i=0;i<16;i++)StormFX.I.Gun(i,g.player.Eye,true);
            for(int i=0;i<24;i++)StormFX.I.Explosion(g.player.Eye,.1f);
            int guns=0,explosions=0;
            for(int i=0;i<voices.Length;i++)if(voices[i].isPlaying){if(i<16)guns++;else explosions++;}
            Check(guns==16&&explosions==24,label+" real audio playing before transition guns="+guns+" explosions="+explosions);
        }
        void CheckStopped(string label,bool newLoadout=false)
        {
            bool stopped=true;foreach(var voice in voices)stopped&=(!voice.isPlaying&&voice.clip==null)||(newLoadout&&voice.clip&&(voice.clip.name=="Magazine"||voice.clip.name=="Pickup"));
            Check(stopped,label+" all 40 old battle voices removed");
            bool effects=true;foreach(var line in StormFX.I.GetComponentsInChildren<LineRenderer>())effects&=!line.enabled;
            foreach(var light in StormFX.I.GetComponentsInChildren<Light>())effects&=!light.enabled;
            foreach(var particles in StormFX.I.GetComponentsInChildren<ParticleSystem>())effects&=particles.particleCount==0;
            Check(effects&&StormFX.I.shake==0,label+" old particles, tracers, lights and camera shake cleared");
            Check(StormFX.I.ambience.isPlaying,label+" ambience still plays");
        }
        IEnumerator Run()
        {
            g=StormGame.I;g.world.enabled=false;g.world.GetComponent<NearGroundCover>().enabled=false;
            voices=(AudioSource[])typeof(StormFX).GetField("audioPool",Private).GetValue(StormFX.I);
            yield return null;g.StartMatch(false,61203);FreezeMatch();
            var p=g.player;p.Teleport(new Vector3(0,1000.25f,0));
            Box("Vehicle regression platform",new Vector3(0,999.5f,0),new Vector3(40,1,40));
            var car=RoverVehicle.Spawn(new Vector3(0,1000.1f,0),g.matchRoot);car.enabled=false;
            for(int cycle=0;cycle<4;cycle++)
            {
                bool third=cycle%2==1;p.SetPerspective(third);p.Teleport(car.transform.position+Vector3.right*2.4f);Physics.SyncTransforms();
                Check(car.Enter(p)&&p.vehicle==car&&!p.motor.enabled,"cycle "+cycle+" boards vehicle");
                Check(p.thirdPerson==third,"cycle "+cycle+" boarding preserves on-foot view");
                CameraFrame(p);Check(Vector3.Distance(g.cam.transform.position,car.transform.position)>3,"cycle "+cycle+" driving still uses external vehicle camera");
                Check(car.Exit()&&!p.vehicle&&p.motor.enabled,"cycle "+cycle+" safe exit");CameraFrame(p);
                Vector3 eye=p.transform.position+Vector3.up*(p.motor.height-.14f);
                Check(p.thirdPerson==third&&(third?Vector3.Distance(g.cam.transform.position,eye)>1:Vector3.Distance(g.cam.transform.position,eye)<.01f),"cycle "+cycle+" actual camera restored to "+(third?"third":"first")+" person");
            }
            p.SetPerspective(false);p.Teleport(car.transform.position+Vector3.right*2.4f);Check(car.Enter(p),"blocked-exit setup boards");
            var left=Box("Left exit blocker",car.transform.position+new Vector3(-2.4f,1,0),new Vector3(1,4,5));
            var right=Box("Right exit blocker",car.transform.position+new Vector3(2.4f,1,0),new Vector3(1,4,5));Physics.SyncTransforms();
            Check(!car.Exit()&&p.vehicle==car&&!p.motor.enabled&&!p.thirdPerson,"blocked exit preserves occupancy and first person preference");
            car.Damage(1000);StormFX.I.ResetMatchEffects();CameraFrame(p);
            Check(car.wrecked&&!car.driver&&!p.vehicle&&p.motor.enabled&&!p.thirdPerson&&!p.dead,"wreck emergency exit restores first person even with both doors blocked");
            Check(Vector3.Distance(g.cam.transform.position,p.transform.position+Vector3.up*(p.motor.height-.14f))<.01f,"wreck emergency exit restores actual eye camera");
            left.SetActive(false);right.SetActive(false);Physics.SyncTransforms();
            var second=RoverVehicle.Spawn(new Vector3(10,1000.1f,0),g.matchRoot);second.enabled=false;
            p.Teleport(second.transform.position+Vector3.right*2.4f);p.SetPerspective(true);Check(second.Enter(p),"third person wreck setup boards");second.Damage(1000);
            Check(!p.vehicle&&p.motor.enabled&&p.thirdPerson,"unblocked wreck exit preserves third person");
            StormFX.I.ResetMatchEffects();

            PrimeCombat("BR paused restart");g.SetPaused(true);var oldRoot=g.matchRoot;var oldSources=oldRoot.GetComponentsInChildren<AudioSource>(true);
            g.StartMatch(false,61204);FreezeMatch();CheckStopped("BR paused restart");
            Check(!oldRoot.gameObject.activeSelf&&!g.paused&&Time.timeScale==1,"restart disables old actors and restores time");
            bool stopped=true;foreach(var source in oldSources)if(source)stopped&=!source.isPlaying;Check(stopped,"restart stops actor-owned audio");
            yield return null;CheckStopped("BR restart next frame");PrimeCombat("BR return to menu");g.SetPaused(true);g.ReturnToMenu();CheckStopped("BR return to menu");
            StormFX.I.Gun(0,Vector3.zero,true);StormFX.I.Reload();StormFX.I.BombWarning();
            yield return new WaitForSecondsRealtime(.25f);CheckStopped("menu rejects late combat sound requests");
            Check(g.state==MatchState.Menu&&!g.player&&g.actors.Count==0,"menu has no active combatants");

            g.selectedMode=GameMode.TeamArena;g.StartMatch(false,61205);FreezeMatch();PrimeCombat("team paused restart");g.SetPaused(true);
            g.StartMatch(false,61206);FreezeMatch();CheckStopped("team paused restart",true);yield return null;CheckStopped("team restart next frame",true);
            PrimeCombat("team return to menu");g.ReturnToMenu();CheckStopped("team return to menu");yield return null;CheckStopped("team menu next frame");
            g.selectedMode=GameMode.BattleRoyale;g.StartMatch(false,61207);FreezeMatch();PrimeCombat("fresh BR audio after all transitions");g.ReturnToMenu();CheckStopped("final menu cleanup");
        }
    }
}
