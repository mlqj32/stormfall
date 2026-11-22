using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace Stormfall
{
    public sealed class NightCityValidation : MonoBehaviour
    {
        StormGame g;int checks,failures,errors;string folder;readonly List<string> rows=new List<string>();
        bool GraphicsReady=>SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach()
        {
            if(!Array.Exists(Environment.GetCommandLineArgs(),s=>s=="-storm-night-city-test"))return;
            var g=StormGame.I;g.world.enabled=false;g.world.GetComponent<NearGroundCover>().enabled=false;g.gameObject.AddComponent<NightCityValidation>();
        }
        void Check(bool ok,string text){checks++;if(!ok)failures++;string row=(ok?"PASS ":"FAIL ")+text;rows.Add(row);Debug.Log(row);}
        void Log(string text,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception){errors++;rows.Add(text);}}
        IEnumerator Start()
        {
            g=StormGame.I;folder=Path.GetFullPath("Validation/NightCity/Map"+g.mapIndex);Directory.CreateDirectory(folder);Application.logMessageReceived+=Log;
            var run=Run();while(true){object next;try{if(!run.MoveNext())break;next=run.Current;}catch(Exception e){Debug.LogException(e);break;}yield return next;}
            string result="NIGHT_CITY_"+(failures+errors==0?"PASS":"FAIL")+" checks="+checks+" failures="+failures+" errors="+errors;
            rows.Add(result);Debug.Log(result);File.WriteAllLines(Path.Combine(folder,"results.txt"),rows);Application.logMessageReceived-=Log;Application.Quit(failures+errors==0?0:1);
        }
        void Freeze()
        {
            g.enabled=false;g.flight.enabled=false;g.flight.staging=false;g.flight.clock=91;g.flight.aircraft.gameObject.SetActive(false);g.state=MatchState.Playing;
            foreach(var a in g.actors){a.Teleport(new Vector3(1000+g.actors.IndexOf(a)*3,700,1000));a.deployment=DeploymentStage.Landed;if(a is BotAgent bot)bot.enabled=false;}
            g.player.enabled=false;g.player.Teleport(new Vector3(0,600,0));Physics.SyncTransforms();
        }
        IEnumerator Run()
        {
            Check(!g.NightActive&&!g.NightVisionActive,"menu starts with daylight and no goggles overlay");
            if(g.mapIndex==3)
            {
                Check(g.world.MapVariant==3&&g.MapName=="霓港都市","fourth map selected without clamping to rainforest");
                Check(IslandLayout.RoadLinks==40,"city has a connected 5 by 5 arterial network");
                Check(g.world.BuildingCount>=700,"substantial urban blocks buildings="+g.world.BuildingCount);
                Check(IslandLayout.VariedHeadingBins<=2,"urban facades follow regular streets instead of village random headings");
                var names=new HashSet<string>(g.world.districtNames);bool distinct=names.Count==25;
                for(int v=0;v<3;v++)foreach(var n in IslandWorld.DistrictNamesFor(v))distinct&=!names.Contains(n);
                Check(distinct,"all 25 city district names unique and distinct from the other maps");
                int[] buildings=new int[25];foreach(var plot in IslandLayout.Plots)buildings[plot.district]++;
                for(int i=0;i<25;i++)Check(buildings[i]>=12&&IslandLayout.Deployments[i].y>5,"district has buildings and dry deployment "+i+" count="+buildings[i]);
                bool dry=true;float grade=0;foreach(var road in IslandLayout.Roads)for(int i=0;i<road.points.Count;i++){var q=road.points[i];dry&=IslandWorld.Height(q.x,q.z)>1;if(i>0){var d=q-road.points[i-1];grade=Mathf.Max(grade,Mathf.Abs(d.y)/Mathf.Max(.01f,new Vector2(d.x,d.z).magnitude));}}
                Check(dry&&grade<.3f,"roads remain dry and drivable maxGrade="+grade);
            }
            g.nightBattle=true;g.StartMatch(false,98731);Freeze();g.TickDayNight(330);var p=g.player;var bot=(BotAgent)g.actors[1];
            Check(g.NightActive&&!g.NightVisionActive&&RenderSettings.sun.intensity<.2f,"night match switches actual world lighting without granting goggles");
            var baseline=LootDistribution.Build(g.world.lootAnchors,g.MatchSeed);bool preserved=true;for(int i=0;i<baseline.Length;i++)preserved&=baseline[i]==g.loot[i].kind;
            Check(preserved,"night items preserve existing gun, ammo, medical and equipment allocation");
            int count=0,rural=0;bool[] supplied=new bool[25];foreach(var item in g.loot)if(item.kind==LootKind.NightVision)
            {count++;float nearest=float.PositiveInfinity;int district=0;for(int i=0;i<25;i++){float d=Vector2.Distance(g.world.districts[i],new Vector2(item.transform.position.x,item.transform.position.z));if(d<nearest){nearest=d;district=i;}}if(nearest>450)rural++;else supplied[district]=true;}
            Check(count>=100&&rural>0,"physical night goggles refresh in urban and rural sites total="+count+" rural="+rural);
            for(int i=0;i<25;i++)Check(supplied[i],"night goggles available in district "+i);
            Check(g.world.vehicleSpawns.Count>=50,"city retains dispersed vehicles count="+g.world.vehicleSpawns.Count);
            g.SetNightVision(true);Check(!g.NightVisionActive,"cannot activate goggles without owning an item");
            var item1=g.SpawnLoot(p.transform.position+Vector3.right*.8f,LootKind.NightVision);Physics.SyncTransforms();
            Check(item1.Collect(p)&&p.hasNightVision&&g.NightVisionActive,"real pickup enables actual night vision");
            Check(!item1.Collect(p),"night vision pickup cannot be collected twice");
            var duplicate=g.SpawnLoot(p.transform.position,LootKind.NightVision);Check(!duplicate.CanAccept(p)&&!duplicate.Collect(p),"duplicate goggles remain on ground");
            g.ToggleNightVision();Check(!g.NightVisionActive&&p.hasNightVision,"toggle off keeps equipment");g.ToggleNightVision();Check(g.NightVisionActive,"toggle on restores enhancement");
            float unaided=bot.EngagementRange;bot.AcquireWeapon(Weapon.FromLoot(LootKind.AWM));
            Check(bot.EngagementRange<=65,"unaided AI cannot detect distant targets in darkness");
            bot.Teleport(new Vector3(0,600,130));Physics.SyncTransforms();Check(!bot.Visible(p),"night AI cannot see player 130 metres away without goggles");
            var botItem=g.SpawnLoot(bot.transform.position+Vector3.right*.8f,LootKind.NightVision);Physics.SyncTransforms();
            Check(bot.WantsLoot(botItem)&&botItem.Collect(bot)&&bot.hasNightVision,"AI collects physical night goggles");
            Check(bot.EngagementRange>65&&bot.EngagementRange<=170&&bot.Visible(p),"equipped AI gains bounded night vision");
            var wall=GameObject.CreatePrimitive(PrimitiveType.Cube);wall.transform.position=new Vector3(0,601,65);wall.transform.localScale=new Vector3(20,6,1);Physics.SyncTransforms();
            Check(!bot.Visible(p),"night goggles never reveal actors through walls");wall.SetActive(false);Destroy(wall);
            int drops=g.loot.Count;bot.DropEquipment();Check(!bot.hasNightVision&&g.loot.GetRange(drops,g.loot.Count-drops).Exists(l=>l.kind==LootKind.NightVision),"eliminated AI drops its goggles");
            p.stamina=100;p.aiming=false;p.ReadSprintInput(false,false,true,0);
            p.ReadSprintInput(true,true,false,1);Check(!p.SprintRequested,"single W tap walks");p.ReadSprintInput(false,false,false,1.1f);p.ReadSprintInput(true,true,false,1.2f);Check(p.SprintRequested,"double W tap starts running");
            p.TickSprint(Vector2.up,p.SprintRequested,.1f);Check(p.sprinting,"held second press sustains sprint");p.ReadSprintInput(false,false,false,2);Check(!p.SprintRequested&&!p.sprinting,"release forward stops sprint");
            p.ReadSprintInput(true,true,false,3);p.ReadSprintInput(true,true,false,3.5f);Check(!p.SprintRequested,"widely separated taps do not trigger sprint");
            p.ReadSprintInput(false,false,true,4);p.ReadSprintInput(true,true,false,4.1f);Check(!p.SprintRequested,"inventory/focus reset does not leak a previous tap");
            p.ReadSprintInput(true,true,false,4.2f);p.aiming=true;p.TickSprint(Vector2.up,p.SprintRequested,.1f);Check(!p.SprintRequested,"ADS cancels sprint");p.aiming=false;
            p.ReadSprintInput(false,false,true,5);p.stamina=26;p.ReadSprintInput(true,true,false,6);p.ReadSprintInput(true,true,false,6.1f);
            float min=100,max=0;int changes=0;bool was=false;for(int i=0;i<1200;i++){p.TickSprint(Vector2.up,p.SprintRequested,1f/60);if(p.sprinting!=was)changes++;was=p.sprinting;min=Mathf.Min(min,p.TargetFieldOfView);max=Mathf.Max(max,p.TargetFieldOfView);}
            Check(changes==2&&max-min<.001f&&!p.SprintRequested,"held forward exhausts once, never pumps FOV or restarts automatically");
            if(GraphicsReady)
            {
                p.SetPerspective(true);foreach(var a in g.actors)a.gameObject.SetActive(false);foreach(var line in FindObjectsByType<LineRenderer>(FindObjectsSortMode.None))line.enabled=false;GameObject.Find("Electromagnetic storm wall").SetActive(false);g.cam.enabled=true;
                Vector2 center=g.world.districts[12];g.cam.transform.position=IslandWorld.Ground(center.x+165,center.y-170,24);g.cam.transform.LookAt(IslandWorld.Ground(center.x,center.y,5));g.cam.fieldOfView=70;g.world.UpdateSectors(g.cam.transform.position,true);g.world.enabled=true;
                g.SetNightVision(false);yield return Frames();float dark=Capture("night");g.SetNightVision(true);yield return Frames();float enhanced=Capture("night-vision");Check(enhanced>dark*1.4f,"rendered goggles brighten scene dark="+dark+" enhanced="+enhanced);
                g.nightBattle=false;g.world.ApplyLighting();yield return Frames();Capture("city-day");g.nightBattle=true;g.world.ApplyLighting();

            }
            g.ReturnToMenu();Check(!g.NightActive&&!g.NightVisionActive&&RenderSettings.sun.intensity>1,"return to menu restores daylight and clears night enhancement");
            g.nightBattle=false;g.StartMatch(false,98732);Freeze();Check(!g.NightActive&&!g.player.hasNightVision&&!g.loot.Exists(l=>l.kind==LootKind.NightVision),"daytime rematch resets ownership and excludes night-only loot");
            if(Array.Exists(Environment.GetCommandLineArgs(),s=>s=="-storm-city-menu-test"))
            {
                g.ReturnToMenu();
                foreach(int map in new[]{0,1,2,3,3})
                {
                    g.SelectBattleMap(map);float start=Time.realtimeSinceStartup;
                    while(g.MenuMaps.Loading&&Time.realtimeSinceStartup-start<120)yield return null;
                    Check(!g.MenuMaps.Loading&&g.mapIndex==map&&g.world.MapVariant==map&&IslandLayout.MapVariant==map,"menu selection commits world and layout together map="+map);
                    Check(g.MenuMaps.RetainedWorlds<=4&&!g.NightActive&&RenderSettings.sun.intensity>1,"four-map cache remains bounded and restores daylight map="+map);
                }
            }
        }
        IEnumerator Frames(){g.cam.GetComponent<VisualPipeline>().ResetTemporal("night validation");for(int i=0;i<10;i++)yield return null;}
        float Capture(string name)
        {
            g.cam.Render();var old=RenderTexture.active;var rt=RenderTexture.GetTemporary(1600,900,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);bool srgb=GL.sRGBWrite;GL.sRGBWrite=true;Graphics.Blit(g.cam.targetTexture,rt);GL.sRGBWrite=srgb;RenderTexture.active=rt;
            var image=new Texture2D(1600,900,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1600,900),0,0);image.Apply();File.WriteAllBytes(Path.Combine(folder,name+".png"),image.EncodeToPNG());float luminance=0;var pixels=image.GetPixels();foreach(var c in pixels)luminance+=c.grayscale;luminance/=pixels.Length;Destroy(image);RenderTexture.active=old;RenderTexture.ReleaseTemporary(rt);return luminance;
        }
    }
}
