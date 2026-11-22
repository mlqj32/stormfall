using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.Profiling;
using Stopwatch=System.Diagnostics.Stopwatch;

namespace Stormfall
{
    public sealed class MenuMapSwitchValidation : MonoBehaviour
    {
        StormGame g;string folder;int checks,failures,errors;bool legacy;
        readonly List<string> lines=new List<string>();readonly List<string> frames=new List<string>{"map,cached,frame_ms"};
        readonly Dictionary<int,IslandWorld> worlds=new Dictionary<int,IslandWorld>();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach(){if(Array.Exists(Environment.GetCommandLineArgs(),s=>s=="-storm-menu-map-test"))StormGame.I.gameObject.AddComponent<MenuMapSwitchValidation>();}
        void Note(string line){lines.Add(line);Debug.Log(line);}
        void Check(bool ok,string line){checks++;if(!ok)failures++;Note((ok?"PASS ":"FAIL ")+line);}
        void Error(string message,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception){errors++;lines.Add(message+stack);}}
        IEnumerator Start()
        {
            g=StormGame.I;g.automated=true;var args=Environment.GetCommandLineArgs();legacy=Array.Exists(args,s=>s=="-storm-menu-map-legacy");
            folder=Path.GetFullPath("Validation/MenuMapSwitch/"+(legacy?"Synchronous":"Candidate"));
            for(int i=0;i<args.Length-1;i++)if(args[i]=="-storm-menu-output")folder=Path.GetFullPath(args[i+1]);
            Directory.CreateDirectory(folder);Application.logMessageReceived+=Error;
            var stack=new Stack<IEnumerator>();stack.Push(Run());
            while(stack.Count>0){object value;try{var run=stack.Peek();if(!run.MoveNext()){stack.Pop();continue;}value=run.Current;}catch(Exception e){Debug.LogException(e);break;}if(value is IEnumerator nested){stack.Push(nested);continue;}yield return value;}
            Note("MENU_MAP_SWITCH_"+(failures+errors==0?"PASS":"FAIL")+" checks="+checks+" failures="+failures+" errors="+errors+" legacy="+legacy);
            File.WriteAllLines(Path.Combine(folder,"results.txt"),lines);File.WriteAllLines(Path.Combine(folder,"frames.csv"),frames);
            Application.logMessageReceived-=Error;Application.Quit(failures+errors==0?0:1);
        }
        IEnumerator Switch(int index,bool cached)
        {
            int displayed=g.mapIndex;Vector3 eye=g.cam.transform.position;float height=IslandLayout.Height(100,100);
            var watch=Stopwatch.StartNew();long previous=Stopwatch.GetTimestamp();double max=0;var samples=new List<double>();int rendered=0;
            if(legacy){g.mapIndex=index;typeof(StormGame).GetMethod("EnsureWorldVariant",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(g,null);}
            else g.SelectBattleMap(index);
            double call=watch.Elapsed.TotalMilliseconds;
            if(!legacy)Check(call<10,"map request returns without synchronous generation ms="+call.ToString("F2"));
            do
            {
                yield return null;long now=Stopwatch.GetTimestamp();double ms=(now-previous)*1000.0/Stopwatch.Frequency;previous=now;
                samples.Add(ms);max=Math.Max(max,ms);frames.Add(index+","+cached+","+ms.ToString("F3",System.Globalization.CultureInfo.InvariantCulture));rendered++;
                if(!legacy&&g.MenuMaps.Loading&&g.mapIndex!=displayed)Check(false,"selection changes only when the new map is ready");
                if(!legacy&&g.MenuMaps.Loading&&Mathf.Abs(IslandLayout.Height(100,100)-height)>.01f)Check(false,"displayed terrain remains isolated from map preparation");
            }while(!legacy&&g.MenuMaps.Loading&&watch.Elapsed.TotalSeconds<45);
            // Include activation, rendering and the next frame's deferred engine work.
            for(int i=0;i<5;i++){yield return null;long now=Stopwatch.GetTimestamp();double ms=(now-previous)*1000.0/Stopwatch.Frequency;previous=now;samples.Add(ms);max=Math.Max(max,ms);frames.Add(index+","+cached+","+ms.ToString("F3",System.Globalization.CultureInfo.InvariantCulture));}
            samples.Sort();double p99=samples[Math.Min(samples.Count-1,(int)(samples.Count*.99))];
            Note("MENU_SWITCH map="+index+" cached="+cached+" requestMs="+call.ToString("F2")+" readySeconds="+(legacy?watch.Elapsed.TotalSeconds:g.MenuMaps.LastSwitchSeconds).ToString("F3")+" maxFrameMs="+max.ToString("F2")+" p99Ms="+p99.ToString("F2")+" frames="+rendered+" allocatedMB="+(Profiler.GetTotalAllocatedMemoryLong()/1048576));
            Check(g.world.MapVariant==index&&g.mapIndex==index&&IslandLayout.MapVariant==index,"map, layout, lighting and world commit together map="+index);
            Check(g.world.BuildingCount==IslandLayout.Plots.Count&&g.world.TerrainTileCount==256,"complete world geometry retained map="+index);
            if(!legacy)
            {
                Check(!g.MenuMaps.Loading,"map preparation finishes");
                Check(max<150,"no multi-second frozen frame; maxMs="+max.ToString("F2"));
                Check(cached?g.MenuMaps.LastSwitchSeconds<.25f:rendered>5&&Vector3.Distance(eye,g.cam.transform.position)>.1f,"cached switch is immediate or cold preparation keeps flyover advancing");
                if(cached)Check(worlds[index]==g.world,"cached world instance reused");else worlds[index]=g.world;
            }
            yield return null;
        }
        IEnumerator Run()
        {
            yield return null;QualitySettings.vSyncCount=0;Application.targetFrameRate=-1;
            while(!UnityEngine.Rendering.SplashScreen.isFinished)yield return null;
            yield return new WaitForSecondsRealtime(2);worlds[g.mapIndex]=g.world;
            Note("DEVICE "+SystemInfo.graphicsDeviceName+" native="+Screen.width+"x"+Screen.height);
            if(Array.Exists(Environment.GetCommandLineArgs(),s=>s=="-storm-menu-prewarm-test"))
            {
                g.MenuMaps.PrewarmEnabled=true;int initial=g.mapIndex;float start=Time.realtimeSinceStartup;
                while(g.MenuMaps.ReadyWorlds<4&&Time.realtimeSinceStartup-start<90)
                {
                    if(g.MenuMaps.Loading||g.mapIndex!=initial)Check(false,"background preparation does not block deployment or switch the view");
                    yield return null;
                }
                Check(g.MenuMaps.ReadyWorlds==4,"menu idle prewarms all four maps seconds="+(Time.realtimeSinceStartup-start).ToString("F2"));
                foreach(var world in UnityEngine.Object.FindObjectsByType<IslandWorld>(FindObjectsInactive.Include,FindObjectsSortMode.None))worlds[world.MapVariant]=world;
                for(int i=1;i<4;i++)yield return Switch(i,true);
            }
            else
            {
                // Interrupt a cold build, cancel to the displayed map, then resume it.
                g.SelectBattleMap(3);yield return null;yield return null;
                g.SelectBattleMap(0);yield return null;
                Check(!g.MenuMaps.Loading&&g.world==worlds[0],"canceling an unfinished map keeps current view deployable");
                yield return Switch(1,false);yield return Switch(2,false);yield return Switch(3,false);
            }
            if(legacy)yield break;
            // A quick A->B->A request must not commit the obsolete B selection.
            g.SelectBattleMap(1);g.SelectBattleMap(0);yield return null;yield return null;
            Check(!g.MenuMaps.Loading&&g.world==worlds[0],"rapid selections commit only the latest requested map");
            int builds=g.MenuMaps.BuiltWorlds;g.SelectBattleMap(0);yield return null;
            Check(!g.MenuMaps.Loading&&g.MenuMaps.BuiltWorlds==builds,"clicking selected map is a no-op");
            g.MenuMaps.PrewarmEnabled=false;GC.Collect();long before=Profiler.GetTotalAllocatedMemoryLong();
            for(int round=0;round<3;round++)for(int index=0;index<4;index++)if(index!=g.mapIndex)yield return Switch(index,true);
            GC.Collect();long after=Profiler.GetTotalAllocatedMemoryLong();
            Check(g.MenuMaps.BuiltWorlds==4&&UnityEngine.Object.FindObjectsByType<IslandWorld>(FindObjectsInactive.Include,FindObjectsSortMode.None).Length==4,"cache is bounded at four worlds after repeated switches");
            Check(after-before<32L*1048576,"repeated cached switches do not accumulate world assets growthMB="+((after-before)/1048576));
            int active=0;foreach(var world in worlds.Values)if(world.gameObject.activeInHierarchy)active++;Check(active==1,"only one world renders and contributes physics");
            g.selectedMode=GameMode.BattleRoyale;g.StartMatch(false,87213);yield return null;
            Check(g.world.MapVariant==3&&g.actors.Count==100&&g.flight&&g.world.GetComponent<RuralSupplies>(),"cached map starts actual 100-player BR with rural supplies");
            g.ReturnToMenu();yield return null;Check(g.state==MatchState.Menu&&!g.MenuMaps.Loading,"return to menu restores flyover");
            int built=g.MenuMaps.BuiltWorlds;yield return Switch(0,true);Check(g.MenuMaps.BuiltWorlds==built,"returning from a match preserves every cached map");
            g.selectedMode=GameMode.TeamArena;g.StartMatch(false,88213);yield return null;Check(g.IsArena&&g.actors.Count==10,"arena still starts after map switching");
            g.ReturnToMenu();yield return null;Check(!g.IsArena&&g.world.gameObject.activeInHierarchy,"arena exit restores selected world");
        }
    }
}
