using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
namespace Stormfall
{
    public sealed class ArenaExpansionValidation : MonoBehaviour
    {
        StormGame g;int checks,failures,errors;readonly List<string> rows=new List<string>();string folder="Validation/ArenaExpansion";
        static readonly BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach(){if(Array.Exists(Environment.GetCommandLineArgs(),s=>s=="-storm-arena-expansion-test"))StormGame.I.gameObject.AddComponent<ArenaExpansionValidation>();}
        void Check(bool ok,string message){checks++;if(!ok)failures++;string row=(ok?"PASS ":"FAIL ")+message;rows.Add(row);Debug.Log(row);}
        void Log(string text,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception){errors++;rows.Add(text+stack);}}
        IEnumerator Start()
        {
            g=StormGame.I;g.automated=true;g.world.enabled=false;g.world.GetComponent<NearGroundCover>().enabled=false;g.cam.enabled=false;Directory.CreateDirectory(folder);Application.logMessageReceived+=Log;Time.captureDeltaTime=.025f;
            yield return null;var run=Run();while(true){object value;try{if(!run.MoveNext())break;value=run.Current;}catch(Exception e){Debug.LogException(e);break;}yield return value;}
            string result="ARENA_EXPANSION_"+(failures+errors==0?"PASS":"FAIL")+" checks="+checks+" failures="+failures+" errors="+errors;rows.Add(result);Debug.Log(result);File.WriteAllLines(folder+"/"+(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null?"results":"gallery-results")+".txt",rows);Application.logMessageReceived-=Log;Time.captureDeltaTime=0;Application.Quit(failures+errors==0?0:1);
        }
        void Begin(int map,GameMode mode)
        {g.arenaMap=map;g.selectedMode=mode;g.StartMatch(false,90173+map);g.enabled=false;foreach(var a in g.actors)a.enabled=false;Physics.SyncTransforms();}
        void Move(Combatant a,Vector3 p){a.Teleport(p);Physics.SyncTransforms();}
        Vector3 World(Vector3 p)=>p+Vector3.up*TeamArena.Floor;
        void Capture(string name,Vector3 eye,Vector3 look)
        {
            if(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)return;
            g.player.HideHeldWeapons();g.cam.transform.position=eye;g.cam.transform.LookAt(look);g.cam.fieldOfView=65;Physics.SyncTransforms();
            var rt=new RenderTexture(1600,900,24);rt.Create();var old=g.cam.targetTexture;var active=RenderTexture.active;g.cam.targetTexture=rt;g.cam.Render();RenderTexture.active=rt;var image=new Texture2D(1600,900,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1600,900),0,0);image.Apply();File.WriteAllBytes(folder+"/"+name+".png",image.EncodeToPNG());RenderTexture.active=active;g.cam.targetTexture=old;Destroy(image);rt.Release();Destroy(rt);
        }
        IEnumerator Run()
        {
            bool gallery=SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null;
            var signatures=new HashSet<int>();
            for(int m=0;m<4;m++){
                Begin(m,GameMode.Domination);yield return null;
                Check(g.IsArena&&g.actors.Count==10,"map "+m+" starts 5v5");Check(g.arena.StaticBatches<25,"map "+m+" bounded static renderer batches="+g.arena.StaticBatches);
                signatures.Add(g.arena.Layout.blocks.Count);Check(g.arena.Layout.stairs.Count==2,"map "+m+" deck has two exits");
                foreach(var a in g.actors)Check(Navigator.TryStand(a.transform.position,a.transform.position.y,out var stand),"map "+m+" valid spawn "+a.callsign);
                foreach(var p in g.arena.Layout.objectives)Check(Navigator.TryStand(World(p),TeamArena.Floor+.06f,out var stand),"map "+m+" accessible objective "+p);
                if(gallery){Move(g.player,g.arena.objectives[0].position);Move(g.actors.Find(a=>a.team==1),g.arena.objectives[2].position);g.arena.TickObjectives(5.1f);}
                Capture("map-"+m+"-overview",World(new Vector3(-72,75,-85)),World(new Vector3(0,0,0)));
                Capture("map-"+m+"-street",World(new Vector3(-45,2.5f,-4)),World(new Vector3(5,2,4)));
                if(!gallery){
                    var bot=(BotAgent)g.actors.Find(a=>a is BotAgent);foreach(var a in g.actors)if(a!=bot)a.motor.enabled=false;
                    foreach(var stair in g.arena.Layout.stairs){
                        yield return Traverse(bot,World(stair.bottom),World(stair.top),"map "+m+" AI stairs up");
                        yield return Traverse(bot,World(stair.top),World(stair.bottom),"map "+m+" AI stairs down");
                        // Player controller must negotiate the same treads with ordinary walking, no jumping/teleporting along the route.
                        bot.motor.enabled=false;var player=g.player;player.motor.enabled=true;Move(player,World(stair.bottom));Vector3 goal=World(stair.top);float start=Time.time;
                        while(Time.time-start<7&&Vector3.Distance(player.transform.position,goal)>.6f){Vector3 d=goal-player.transform.position;d.y=0;player.motor.Move((d.normalized*4+Vector3.down*2)*Time.deltaTime);yield return null;}
                        Check(Vector3.Distance(player.transform.position,goal)<.7f,"map "+m+" player walks upstairs pos="+player.transform.position);player.motor.enabled=false;
                    }
                }
                g.ReturnToMenu();yield return null;
            }
            Check(signatures.Count==4,"all four layouts structurally distinct");if(gallery)yield break;
            // Every map/mode combination must use a fresh match, not inherit score/objectives.
            for(int m=0;m<4;m++)for(int mode=1;mode<=4;mode++){
                Begin(m,(GameMode)mode);yield return null;
                Check(g.arena.Mode==(GameMode)mode&&g.arena.MapIndex==m&&g.arena.scores[0]==0&&g.arena.tags.Count==0,"fresh mode/map "+mode+"/"+m);
                Check(!g.flight&&!g.redZone&&g.actors.Count==10,"arena isolated from BR mode/map "+mode+"/"+m);
                g.ReturnToMenu();yield return null;
            }
            Begin(0,GameMode.Domination);yield return null;
            var arena=g.arena;var player0=g.player;var enemy=g.actors.Find(a=>a.team==1);var point=arena.objectives[0];Move(player0,point.position);
            arena.TickObjectives(4);Check(point.owner<0&&arena.scores[0]==0,"capture requires full five seconds");arena.TickObjectives(1.01f);Check(point.owner==0&&arena.scores[0]>0,"capture establishes owner and scores");
            Move(enemy,point.position+Vector3.right*2);int score0=arena.scores[0];float capture=point.capture;arena.TickObjectives(3);Check(point.contested&&arena.scores[0]==score0&&point.capture==capture,"contested point freezes capture and scoring");
            Move(player0,new Vector3(-66,TeamArena.Floor+.06f,40));arena.TickObjectives(5.1f);Check(point.owner<0,"enemy must neutralize owned point");arena.TickObjectives(5.1f);Check(point.owner==1&&arena.scores[1]>0,"enemy recaptures after neutralization");
            g.paused=true;int score1=arena.scores[1];arena.TickObjectives(5);Check(arena.scores[1]==score1,"pause freezes objective rules");g.paused=false;arena.scores[1]=149;arena.TickObjectives(1.1f);Check(g.state==MatchState.Finished&&!g.won,"domination ends at target");g.ReturnToMenu();yield return null;
            Begin(1,GameMode.Hardpoint);yield return null;arena=g.arena;Move(g.player,arena.objectives[0].position);arena.TickObjectives(1.1f);Check(arena.scores[0]==1,"active hardpoint scores");
            enemy=g.actors.Find(a=>a.team==1);Move(enemy,arena.objectives[0].position+Vector3.right*2);arena.TickObjectives(2);Check(arena.scores[0]==1,"contested hardpoint awards no score");
            g.elapsed=60.01f;arena.TickObjectives(1);Check(arena.ActivePoint==1&&arena.scores[0]==1,"hotpoint rotates at 60 seconds and old zone stops scoring");Move(g.player,arena.objectives[1].position);arena.TickObjectives(1);Check(arena.scores[0]==2,"new hotpoint scores");arena.scores[0]=119;arena.TickObjectives(1);Check(g.state==MatchState.Finished&&g.won,"hardpoint score victory");g.ReturnToMenu();yield return null;
            Begin(0,GameMode.KillConfirmed);yield return null;arena=g.arena;enemy=g.actors.Find(a=>a.team==1);Vector3 tagAt=new Vector3(0,TeamArena.Floor+.06f,26);Move(enemy,tagAt);enemy.protectedUntil=0;enemy.Damage(10000,g.player);arena.Eliminated(enemy,g.player,false);
            Check(arena.tags.Count==1&&arena.scores[0]==0&&g.player.kills==1&&arena.DeathDropCount>0,"death creates one tag and equipment but no confirmation score");
            Move(g.player,tagAt+Vector3.right);arena.TickTags();arena.TickTags();Check(arena.scores[0]==1&&arena.ConfirmedTags==1&&arena.tags.Count==0,"enemy tag scores exactly once");
            var friendly=g.actors.Find(a=>a!=g.player&&a.team==0);Move(friendly,tagAt+Vector3.right*6);arena.SpawnTag(friendly);Move(g.player,friendly.transform.position+Vector3.forward);arena.TickTags();Check(arena.DeniedTags==1&&arena.scores[0]==1,"friendly recovery denies without score");
            Move(enemy,tagAt);arena.SpawnTag(enemy);Move(g.player,tagAt+Vector3.right*1.4f);var wall=GameObject.CreatePrimitive(PrimitiveType.Cube);wall.transform.position=tagAt+Vector3.right*.7f+Vector3.up;wall.transform.localScale=new Vector3(.15f,3,3);Physics.SyncTransforms();arena.TickTags();Check(arena.tags.Count==1,"cannot collect tag through wall");wall.SetActive(false);Destroy(wall);
            Move(g.player,tagAt+Vector3.up*3);arena.TickTags();Check(arena.tags.Count==1,"cannot collect tag from another floor");g.player.dead=true;Move(g.player,tagAt);arena.TickTags();Check(arena.tags.Count==1,"dead players cannot collect tags");g.player.dead=false;
            g.elapsed=26;arena.TickTags();Check(arena.tags.Count==0&&arena.ExpiredTags==1,"uncollected tags expire after 25 seconds");g.elapsed=30;arena.SpawnTag(enemy);arena.scores[0]=29;Move(g.player,tagAt);arena.TickTags();Check(g.state==MatchState.Finished&&g.won,"confirmation score victory");g.ReturnToMenu();yield return null;
            // Natural combat: ordinary AI decisions, damage, navigation and respawns.
            for(int m=0;m<4;m++){
                var mode=new[]{GameMode.Domination,GameMode.Hardpoint,GameMode.KillConfirmed,GameMode.TeamArena}[m];Begin(m,mode);yield return null;g.enabled=true;
                g.player.enabled=false;g.player.protectedUntil=Time.time+1000;Move(g.player,new Vector3(-67,TeamArena.Floor+.06f,44));foreach(var a in g.actors)if(!a.isPlayer)a.enabled=true;
                float begin=Time.time;while(Time.time-begin<(mode==GameMode.KillConfirmed?180:85)&&g.InMatch){yield return null;}
                g.enabled=false;float travel=0;int moving=0;foreach(var a in g.actors)if(a is BotAgent bot){travel+=bot.Travelled;if(bot.Travelled>5)moving++;bot.enabled=false;}
                Check(travel>100&&moving>=6,"natural "+mode+" map="+m+" bots move travel="+travel.ToString("F1")+" moving="+moving);
                Check(g.arena.scores[0]+g.arena.scores[1]>0,"natural "+mode+" earns real objective/kill score="+g.arena.scores[0]+":"+g.arena.scores[1]);
                Check(g.actors.Count==10,"natural "+mode+" bounded population");if(mode!=GameMode.TeamArena)Check(g.arena.ObjectiveOrders>10,"natural "+mode+" AI issues objective orders="+g.arena.ObjectiveOrders);
                if(mode==GameMode.KillConfirmed)Check(g.arena.ConfirmedTags+g.arena.DeniedTags>0,"AI physically retrieves dog tags");
                if(g.InMatch){g.elapsed=g.arena.TimeLimit;g.arena.Tick();Check(g.state==MatchState.Finished,"time limit ends "+mode);}
                g.ReturnToMenu();yield return null;
            }
            Check(!g.IsArena&&g.actors.Count==0&&g.loot.Count==0,"menu clears all arena actors and pickups");g.selectedMode=GameMode.BattleRoyale;g.StartMatch(false,98371);Check(!g.IsArena&&g.flight&&g.actors.Count==100,"classic battle royale still starts normally");g.ReturnToMenu();yield return null;
        }
        IEnumerator Traverse(BotAgent bot,Vector3 start,Vector3 goal,string label)
        {
            Move(bot,start);bot.enabled=true;yield return null;
            typeof(BotAgent).GetMethod("SetIntent",Private).Invoke(bot,new object[]{BotIntent.Patrol,goal});typeof(BotAgent).GetField("think",Private).SetValue(bot,1000f);
            float begin=Time.time;while(Time.time-begin<12&&Vector3.Distance(bot.transform.position,goal)>.7f)yield return null;
            bot.enabled=false;Check(Vector3.Distance(bot.transform.position,goal)<.8f,label+" distance="+Vector3.Distance(bot.transform.position,goal).ToString("F2")+" position="+bot.transform.position);
        }
    }
}
