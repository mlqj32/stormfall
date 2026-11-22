using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
namespace Stormfall
{
    public sealed class WorldArenaValidation : MonoBehaviour
    {
        StormGame g;int checks,failures,errors;string folder;readonly List<string> rows=new List<string>();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach(){if(Array.Exists(Environment.GetCommandLineArgs(),x=>x=="-storm-world-arena-test")){StormGame.I.world.enabled=false;StormGame.I.world.GetComponent<NearGroundCover>().enabled=false;StormGame.I.gameObject.AddComponent<WorldArenaValidation>();}}
        void Check(bool ok,string text){checks++;if(!ok)failures++;string row=(ok?"PASS ":"FAIL ")+text;rows.Add(row);Debug.Log(row);}
        void OnLog(string text,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception){errors++;rows.Add(text+stack);}}
        IEnumerator Start()
        {
            g=StormGame.I;folder=Path.GetFullPath("Validation/WorldArena/Map"+g.mapIndex);Directory.CreateDirectory(folder);Application.logMessageReceived+=OnLog;Time.captureDeltaTime=.025f;
            var run=Run();while(true){object value;try{if(!run.MoveNext())break;value=run.Current;}catch(Exception e){Debug.LogException(e);break;}yield return value;}
            string result="WORLD_ARENA_"+(failures+errors==0?"PASS":"FAIL")+" checks="+checks+" failures="+failures+" errors="+errors;Debug.Log(result);rows.Add(result);File.WriteAllLines(Path.Combine(folder,"results.txt"),rows);Application.logMessageReceived-=OnLog;Time.captureDeltaTime=0;Application.Quit(failures+errors==0?0:1);
        }
        float Flat(Vector3 a,Vector3 b){a.y=b.y;return Vector3.Distance(a,b);}
        void Capture(string name,Vector3 position,Vector3 look)
        {
            if(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)return;
            g.cam.transform.position=position;g.cam.transform.LookAt(look);g.cam.fieldOfView=65;g.world.UpdateSectors(look,true);Physics.SyncTransforms();
            if(g.player)g.player.HideHeldWeapons();
            if(!g.IsArena){g.world.SendMessage("Update");g.world.GetComponent<NearGroundCover>().Submit();}
            var rt=new RenderTexture(1280,720,24);rt.Create();var previous=g.cam.targetTexture;var active=RenderTexture.active;g.cam.targetTexture=rt;g.cam.Render();RenderTexture.active=rt;var image=new Texture2D(1280,720,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1280,720),0,0);image.Apply();File.WriteAllBytes(Path.Combine(folder,name+".png"),image.EncodeToPNG());RenderTexture.active=active;g.cam.targetTexture=previous;Destroy(image);rt.Release();Destroy(rt);
        }
        IEnumerator Run()
        {
            yield return null;g.enabled=false;g.world.enabled=false;g.world.GetComponent<NearGroundCover>().enabled=false;
            Check(g.world.BuildingCount>=300,"map populated buildings="+g.world.BuildingCount+" trees="+g.world.TreeCount+" roadsKm="+IslandLayout.RoadKilometres);
            int wet=0;foreach(var road in IslandLayout.Roads)foreach(var p in road.points)if(IslandWorld.Height(p.x,p.z)<1)wet++;Check(wet==0,"roads above water wet="+wet);
            for(int d=0;d<25;d++){Check(IslandLayout.Plots.FindAll(p=>p.district==d).Count>=12,"district "+d+" supply buildings");rows.Add("CENTER "+d+" "+IslandLayout.Centers[d]);}
            for(int style=0;style<6;style++){var model=Architecture.Build(style,g.mapIndex);Check(model.windows.Length>0&&model.loot.Length>=2&&model.collision.Length>20,"biome architecture openings/collision style="+style);}
            var plot=IslandLayout.Plots.Find(p=>p.district==0);Capture("biome-street",plot.position+plot.Rotation*new Vector3(30,18,-35),plot.position+Vector3.up*4);
            var landmark=IslandLayout.Landmarks[0];Capture("biome-landmark",landmark+new Vector3(40,30,-45),landmark+Vector3.up*9);
            g.StartMatch(false,71337);g.flight.enabled=false;g.flight.aircraft.gameObject.SetActive(false);g.state=MatchState.Playing;g.zoneRadius=g.nextRadius=10000;g.zoneCenter=g.nextCenter=Vector2.zero;
            foreach(var a in g.actors){a.enabled=false;a.motor.enabled=false;a.gameObject.SetActive(false);}
            g.phase=0;g.zoneClock=Rules.Holds[0]-1;g.TickNaturalAirdrops();Check(g.NaturalAirdrops==0,"no natural drop during first hold");g.zoneClock=Rules.Holds[0]+1;g.TickNaturalAirdrops();g.TickNaturalAirdrops();Check(g.NaturalAirdrops==1,"one drop per closing phase");g.phase=1;g.zoneClock=Rules.Holds[1]+1;g.TickNaturalAirdrops();Check(g.NaturalAirdrops==2,"next closing phase produces next wave");g.phase=5;g.zoneClock=Rules.Holds[5]+1;g.TickNaturalAirdrops();Check(g.NaturalAirdrops==2,"final phase has no repeated drops");g.phase=0;g.zoneClock=0;
            var roadChoice=IslandLayout.Roads.Find(r=>r.from>=0&&r.points.Count>90);Check(roadChoice!=null,"regional driving corridor exists");
            if(roadChoice!=null){
                int start=15,end=Mathf.Min(roadChoice.points.Count-15,start+60);Vector3 p=roadChoice.points[start]+Vector3.up*.2f;var car=RoverVehicle.Spawn(p,g.matchRoot);Vector3 heading=roadChoice.points[start+2]-p;heading.y=0;car.transform.rotation=Quaternion.LookRotation(heading);
                var bot=(BotAgent)g.actors[1];bot.gameObject.SetActive(true);bot.deployment=DeploymentStage.Landed;bot.health=100;bot.Teleport(p-car.transform.right*3);Physics.SyncTransforms();g.world.UpdateSectors(p,true);
                Vector3 goal=roadChoice.points[end];Check(bot.BeginVehicleTrip(car,goal),"AI enters actual vehicle");bot.enabled=true;float begin=Time.time;while(bot.vehicle&&Time.time-begin<100){if((Time.frameCount%40)==0)g.world.UpdateSectors(bot.transform.position,true);yield return null;}
                Check(bot.DrivenMetres>100,"AI physically drives over 100m travelled="+bot.DrivenMetres.ToString("F1"));Check(!bot.vehicle&&car.botDriver==null,"AI exits instead of looping forever");Check(Flat(bot.transform.position,goal)<60,"AI arrives near requested destination remaining="+Flat(bot.transform.position,goal).ToString("F1"));Check(car.fuel<100,"AI uses actual fuel="+car.fuel.ToString("F2"));Check(!bot.dead&&bot.motor.enabled,"driver alive and controller restored");
                bot.enabled=false;if(bot.vehicle)car.ExitBot(true);
                // Real obstacle recovery at the same road; no teleport during the driving observation.
                var cc=car.GetComponent<CharacterController>();cc.enabled=false;car.transform.SetPositionAndRotation(p,Quaternion.LookRotation(heading));cc.enabled=true;car.health=450;car.wrecked=false;car.speed=0;bot.Teleport(p-car.transform.right*3);
                var block=GameObject.CreatePrimitive(PrimitiveType.Cube);block.name="Driving recovery fixture wall";block.transform.position=p+car.transform.forward*7+Vector3.up*2;block.transform.rotation=car.transform.rotation;block.transform.localScale=new Vector3(18,4,1);Physics.SyncTransforms();
                int previousRecovery=bot.VehicleRecoveries;Check(bot.BeginVehicleTrip(car,goal),"AI enters obstructed route");bot.enabled=true;begin=Time.time;while(bot.vehicle&&Time.time-begin<38)yield return null;
                Check(!bot.vehicle||Flat(bot.transform.position,p)>25,"blocked car reverses/abandons with bounded recovery");Debug.Log("VEHICLE_RECOVERY attempts="+(bot.VehicleRecoveries-previousRecovery));bot.enabled=false;if(bot.vehicle)car.ExitBot(true);Destroy(block);
                bot.Teleport(car.transform.position-car.transform.right*3);Physics.SyncTransforms();bool entered=car.EnterBot(bot);Check(entered,"vehicle can be reused after AI exit");if(entered){car.Damage(1000);Check(!bot.vehicle&&car.botDriver==null&&car.wrecked,"wreck releases AI and does actual damage");}
            }
            g.killfeed.Add("Previous match fixture");g.ReturnToMenu();yield return null;g.selectedMode=GameMode.TeamArena;g.arenaLoadout=0;g.StartMatch(false,51203);yield return null;g.enabled=false;
            Check(g.killfeed.Count==0,"arena clears previous match killfeed");
            Check(g.IsArena&&g.actors.Count==10,"arena starts with 5v5 participants");Check(!g.flight&&!g.redZone&&RoverVehicle.All.Count==0,"arena has no BR flight/red-zone/vehicles");Check(g.player.HasWeapon&&g.player.Current.name.Contains("M416"),"selected M416 loadout is real");
            for(int i=0;i<4;i++)Check(Weapon.All[TeamArena.WeaponFor(i)].name.Contains(new[]{"M416","UMP45","M24","S12K"}[i]),"loadout mapping "+i);
            var player=g.player;var friend=g.actors.Find(a=>a!=player&&a.team==0);var enemy=g.actors.Find(a=>a.team==1);foreach(var a in g.actors)a.enabled=false;g.killfeed.Add("Expiry fixture");g.enabled=true;yield return new WaitForSeconds(7.2f);g.enabled=false;Check(g.killfeed.Count==0,"arena killfeed expires during live match");player.protectedUntil=0;float health=player.health;player.Damage(25,friend);Check(player.health==health,"friendly fire blocked");player.protectedUntil=Time.time+2;player.Damage(25,enemy);Check(player.health==health,"spawn protection blocks enemy damage");player.protectedUntil=0;
            int score=g.arena.scores[1];player.Damage(10000,enemy);g.arena.Eliminated(player,enemy,false);Check(player.dead&&g.arena.scores[1]==score+1&&g.InMatch,"death scores once and match continues");g.arenaLoadout=1;float deathTime=Time.time;while(Time.time-deathTime<3.1f){g.arena.Tick();yield return null;}
            Check(g.player!=player&&!g.player.dead&&g.actors.Count==10,"player respawn replaces actor without leaks");Check(g.player.Current.name.Contains("UMP45"),"loadout change applied on respawn");
            Capture("arena-overview",new Vector3(-80,TeamArena.Floor+90,-82),Vector3.up*TeamArena.Floor);
            Capture("arena-player-view",g.player.Eye+Vector3.up*.15f,g.player.Eye+Vector3.right*45);
            if(SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null)yield break;
            // Natural arena combat, genuine damage and finite ammunition.
            g.player.enabled=false;g.player.Teleport(new Vector3(-67,TeamArena.Floor+.15f,40));foreach(var a in g.actors)if(!a.isPlayer)a.enabled=true;
            g.enabled=true;float matchStart=Time.time;float nextReport=Time.time+60;while(g.InMatch&&Time.time-matchStart<610){if(Time.time>=nextReport){nextReport=Time.time+60;Debug.Log("ARENA_PROGRESS elapsed="+g.elapsed.ToString("F0")+" score="+g.arena.scores[0]+":"+g.arena.scores[1]+" respawns="+g.arena.Respawns);}yield return null;}
            Check(g.state==MatchState.Finished,"natural arena reaches score/time result");Check(g.arena.scores[0]+g.arena.scores[1]>=15,"natural team combat produces kills score="+g.arena.scores[0]+":"+g.arena.scores[1]);Check(g.arena.Respawns>=10,"natural respawns="+g.arena.Respawns);Check(g.actors.Count==10,"arena actor population stays bounded");
            g.ReturnToMenu();g.StartArena(51337);g.enabled=false;foreach(var a in g.actors)a.enabled=false;var loser=g.actors.Find(a=>a.team==1);loser.protectedUntil=0;g.arena.scores[0]=39;loser.Damage(10000,g.player);Check(g.state==MatchState.Finished&&g.won&&g.arena.scores[0]==40,"score limit ends match at exactly 40");
            g.ReturnToMenu();g.StartArena(51338);g.enabled=false;g.elapsed=600;g.arena.Tick();Check(g.state==MatchState.Finished&&g.arena.Draw,"time limit supports draw");
            g.ReturnToMenu();Check(!g.IsArena&&!g.InMatch&&g.actors.Count==0,"return menu cleans arena");g.selectedMode=GameMode.BattleRoyale;g.StartMatch(false,55221);Check(!g.IsArena&&g.flight&&g.actors.Count==100,"return to BR restores hundred-player deployment");g.ReturnToMenu();yield return null;
        }
    }
}
