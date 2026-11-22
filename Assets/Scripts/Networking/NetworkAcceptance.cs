using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Stormfall
{
    // Opt-in native integration harness: separate process and ephemeral identity per peer.
    public sealed class NetworkAcceptance : MonoBehaviour
    {
        public static bool Steering;
        public static int ModelIndex=>new[]{0,5,9,14}[int.Parse(Arg("-network-index","0"))];
        static string Arg(string key,string fallback){var args=Environment.GetCommandLineArgs();int i=Array.IndexOf(args,key);return i>=0&&i+1<args.Length?args[i+1]:fallback;}
        int index,failures;string folder,rule;NetworkSession session;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach(){if(NetworkSession.IsNetworkTest)StormGame.I.gameObject.AddComponent<NetworkAcceptance>();}
        void Check(bool pass,string message){Debug.Log((pass?"NET_PASS ":"NET_FAIL ")+message);if(!pass)failures++;}
        IEnumerator Start()
        {
            index=int.Parse(Arg("-network-index","0"));folder=Arg("-network-folder","Validation/NetworkRun");rule=Arg("-network-rule","doubles");Directory.CreateDirectory(folder);
            var run=Run();Exception failure=null;
            while(true){object next;try{if(!run.MoveNext())break;next=run.Current;}catch(Exception e){failure=e;break;}yield return next;}
            if(failure!=null){failures++;Debug.LogException(failure);}
            Steering=false;string result="STORM_NATIVE_NETWORK_"+(failures==0?"PASS":"FAIL")+" index="+index+" rule="+rule+" failures="+failures;
            File.WriteAllText(Path.Combine(folder,"peer-"+index+".txt"),result);Debug.Log(result);Application.Quit(failures==0?0:1);
        }
        IEnumerator Run()
        {
            var game=StormGame.I;
            float deadline=Time.realtimeSinceStartup+240;
            while(!game.BootReady&&Time.realtimeSinceStartup<deadline)yield return null;
            if(!game.BootReady)throw new Exception("startup timeout");
            game.MenuMaps.PrewarmEnabled=false;game.automated=true;Application.runInBackground=true;
            session=NetworkSession.I;if(!session)throw new Exception("network session absent");session.Connect();
            deadline=Time.realtimeSinceStartup+30;
            while(string.IsNullOrEmpty(session.UserId)&&Time.realtimeSinceStartup<deadline)yield return null;
            if(string.IsNullOrEmpty(session.UserId))throw new Exception("identity timeout: "+session.Status);
            Check(true,"independent socket identity established");
            if(index==0)session.Send("create",rule:rule);
            else
            {
                deadline=Time.realtimeSinceStartup+180;
                string code=Path.Combine(folder,"room.txt");while(!File.Exists(code)&&Time.realtimeSinceStartup<deadline)yield return null;
                if(!File.Exists(code))throw new Exception("room timeout");
                if(index>1){while(!File.Exists(Path.Combine(folder,"joined-"+(index-1)))&&Time.realtimeSinceStartup<deadline)yield return null;}
                session.Send("join",code:File.ReadAllText(code));
            }
            deadline=Time.realtimeSinceStartup+60;while(session.Room==null&&Time.realtimeSinceStartup<deadline)yield return null;
            if(session.Room==null)throw new Exception("join timeout: "+session.Status);
            if(index==0){File.WriteAllText(Path.Combine(folder,"room.tmp"),session.Room.code);File.Move(Path.Combine(folder,"room.tmp"),Path.Combine(folder,"room.txt"));}
            else File.WriteAllText(Path.Combine(folder,"joined-"+index),"joined");
            session.Send("ready",ready:true);
            if(index==0)
            {
                deadline=Time.realtimeSinceStartup+180;
                while((session.Room.members.Length!=4||session.Room.members.Any(m=>!m.ready))&&Time.realtimeSinceStartup<deadline)yield return null;
                Check(session.Room.members.Length==4,"four real native processes in room");session.Send("start");
            }
            deadline=Time.realtimeSinceStartup+180;
            while(!session.Running&&Time.realtimeSinceStartup<deadline)yield return null;
            if(!session.Running)throw new Exception("load barrier timeout: "+session.Status);
            yield return new WaitForSecondsRealtime(1);
            Check(game.actors.Count==(rule=="doubles"?4:100),"original population or four-human arena");
            Check(game.player.GetComponent<NetworkIdentity>().id==index,"local camera and player use correct slot");
            Check(game.actors.Count(a=>a is PlayerAgent)==4,"four human PlayerAgents instantiated");
            foreach(var member in session.Room.members){var selected=game.actors.First(a=>a.GetComponent<NetworkIdentity>().id==member.slot);Check(selected.FemaleModelIndex==member.model,"human model selection replicated slot="+member.slot+" model="+member.model);}
            var actor=game.player;var initial=actor.transform.position;
            Steering=index!=0;yield return new WaitForSecondsRealtime(3);Steering=false;
            yield return new WaitForSecondsRealtime(1);
            if(!actor||!session.MatchActive)throw new Exception("Match ended during movement: "+session.Status);
            if(index!=0)Check(Vector2.Distance(new Vector2(initial.x,initial.z),new Vector2(actor.transform.position.x,actor.transform.position.z))>.5f,"remote input moves authoritative player and returns snapshot");
            if(index!=0&&rule=="doubles")Check(actor.magazines[actor.weaponIndex]<actor.Current.capacity,"remote fire input consumes authority magazine");
            if(rule=="doubles")
            {
                if(index==0)
                {
                    var victim=game.actors.OfType<PlayerAgent>().First(a=>a.GetComponent<NetworkIdentity>().id==1);
                    victim.protectedUntil=0;victim.Damage(1000,game.actors.First(a=>a.team!=victim.team),false,true);
                    Check(victim.dead,"authority applies elimination");
                }
                deadline=Time.realtimeSinceStartup+4;bool deathSeen=false;
                while(Time.realtimeSinceStartup<deadline){if(game.actors.Any(a=>a.GetComponent<NetworkIdentity>().id==1&&a.dead))deathSeen=true;yield return null;}
                Check(deathSeen,"remote death replicated");
                yield return new WaitForSecondsRealtime(1);
                Check(game.actors.All(a=>!a.dead),"arena respawn replicated");
                if(index==1){NetworkSession.QueueAction(game.player,"drop",0);}
                yield return new WaitForSecondsRealtime(1);
                var remote=game.actors.OfType<PlayerAgent>().First(a=>a.GetComponent<NetworkIdentity>().id==1);
                Check(remote.weaponSlots[0].Empty,"client inventory drop is authoritative and replicated");
                Capture(game.cam,Path.Combine(folder,"peer-"+index+".png"));
                if(index==0){game.arena.scores[0]=TeamArena.ScoreLimit;game.arena.Tick();}
                deadline=Time.realtimeSinceStartup+10;while(game.state!=MatchState.Finished&&Time.realtimeSinceStartup<deadline)yield return null;
                Check(game.state==MatchState.Finished&&game.won==(index<2),"team result agrees on each process");
            }
            else
            {
                deadline=Time.realtimeSinceStartup+20;while(game.flight.staging&&Time.realtimeSinceStartup<deadline)yield return null;
                Check(!game.flight.staging,"all peers transition from birth island to aircraft");
                Check(game.actors.All(a=>a.deployment==DeploymentStage.Aboard),"100 occupied aircraft seats preserved");
                Capture(game.cam,Path.Combine(folder,"peer-"+index+".png"));
            }
            File.WriteAllText(Path.Combine(folder,"done-"+index),"done");
            deadline=Time.realtimeSinceStartup+15;while(Enumerable.Range(0,4).Any(i=>!File.Exists(Path.Combine(folder,"done-"+i)))&&Time.realtimeSinceStartup<deadline)yield return null;
            yield return new WaitForSecondsRealtime(.5f);
        }
        static void Capture(Camera camera,string path)
        {
            var target=RenderTexture.GetTemporary(960,600,24);var previous=camera.targetTexture;var active=RenderTexture.active;
            try{camera.targetTexture=target;camera.Render();RenderTexture.active=target;var texture=new Texture2D(960,600,TextureFormat.RGB24,false);texture.ReadPixels(new Rect(0,0,960,600),0,0);texture.Apply();File.WriteAllBytes(path,texture.EncodeToPNG());Destroy(texture);}
            finally{camera.targetTexture=previous;RenderTexture.active=active;RenderTexture.ReleaseTemporary(target);}
        }
    }
}
