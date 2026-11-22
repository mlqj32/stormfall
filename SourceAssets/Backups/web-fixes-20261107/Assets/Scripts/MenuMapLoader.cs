using System;
using System.Collections.Generic;
using UnityEngine;
using Stopwatch=System.Diagnostics.Stopwatch;

namespace Stormfall
{
    // Menu-only work scheduler. No tasks touch Unity objects off the main thread.
    // Four bounded map slots. Inactive maps warm up during menu idle time only.
    public sealed class MenuMapLoader : MonoBehaviour
    {
        sealed class Entry
        {
            public IslandWorld world;public IslandLayout.Snapshot layout;public IEnumerator<int> steps;
            public UnityEngine.Random.State random;public bool ready;public int slices,lastUse;
        }
        readonly Dictionary<int,Entry> entries=new Dictionary<int,Entry>();StormGame game;
        int requested;bool pending;float started,prewarmAt;
        readonly HashSet<int> failed=new HashSet<int>();
        public bool PrewarmEnabled{get;set;}
        public bool IsReady(int index)=>entries.TryGetValue(index,out var entry)&&entry.ready;
        public int ReadyWorlds{get{int count=0;foreach(var entry in entries.Values)if(entry.ready)count++;return count;}}
        public bool Loading=>pending;
        public int RequestedMap=>requested;
        public int CompletedSwitches{get;private set;}
        public int BuiltWorlds{get;private set;}=1;
        public int RetainedWorlds=>entries.Count;
        public double LargestBuildSliceMs{get;private set;}
        public float LastSwitchSeconds{get;private set;}
        public string Status
        {
            get
            {
                if(!entries.TryGetValue(requested,out var entry))return "首次载入 · 漫游保持运行";
                return "切换准备 · "+StageLabel(entry.world);
            }
        }
        public static string StageLabel(IslandWorld world)
        {
            string stage=world.GenerationStage;
            return stage=="layout"?"地形规划":stage=="terrain"?"地表 "+world.TerrainTileCount+" / 256":stage=="towns"?"建筑 "+world.BuildingCount:stage=="wilderness"?"植被":stage=="static batching"?"场景整理":stage=="map preview"?"地图缩略图":stage=="menu physics"?"场景收尾":"场景资源";
        }
        void Awake()
        {
            game=GetComponent<StormGame>();requested=game.mapIndex;PrewarmEnabled=!game.automated;prewarmAt=Time.realtimeSinceStartup+2;
            game.world.SetMenuPhysics(true);
            entries[game.world.MapVariant]=new Entry{world=game.world,layout=IslandLayout.Capture(),ready=true};
        }
        public void Request(int index)
        {
            if(game.state!=MatchState.Menu)return;index=Mathf.Clamp(index,0,3);
            if(pending&&requested==index||!pending&&game.world.MapVariant==index)return;
            requested=index;pending=index!=game.world.MapVariant;started=Time.realtimeSinceStartup;failed.Remove(index);
            if(pending&&entries.TryGetValue(index,out var cached)&&cached.ready)Activate(index,cached);
            // Keep current map metadata/thumbnail matched to the still-moving view.
            // Persist only a completed selection, rather than saving on every click.
        }
        void Update()
        {
            if(game.state!=MatchState.Menu||game.MenuShowsArena)return;
            int index=requested;
            if(!pending)
            {
                if(!PrewarmEnabled||Time.realtimeSinceStartup<prewarmAt)return;
                index=-1;
                // Resume partial work before starting another world.
                foreach(var pair in entries)if(!pair.Value.ready&&!failed.Contains(pair.Key)){index=pair.Key;break;}
                if(index<0)for(int map=0;map<4;map++)if(!entries.ContainsKey(map)&&!failed.Contains(map)){index=map;break;}
                if(index<0)return;
            }
            bool foreground=pending;var displayedWorld=game.world;var displayed=IslandLayout.Capture();var random=UnityEngine.Random.state;
            Entry entry=null;var timer=Stopwatch.StartNew();
            try
            {
                if(!entries.TryGetValue(index,out entry))
                {

                    IslandLayout.SelectVariant(index);
                    var root=new GameObject("STORMFALL / prepared map "+index);root.SetActive(false);
                    var world=root.AddComponent<IslandWorld>();
                    entry=new Entry{world=world,layout=IslandLayout.Capture(),random=random,steps=Prepare(world).GetEnumerator()};
                    entries.Add(index,entry);BuiltWorlds++;
                }
                if(!entry.ready)
                {
                    IslandLayout.Restore(entry.layout);UnityEngine.Random.state=entry.random;
                    do
                    {
                        if(!entry.steps.MoveNext()){entry.steps.Dispose();entry.steps=null;entry.ready=true;Debug.Log("MENU_MAP_CACHED map="+index+" worlds="+entries.Count);break;}
                    }while(timer.Elapsed.TotalMilliseconds<(foreground?4:2));
                    entry.slices++;entry.layout=IslandLayout.Capture();entry.random=UnityEngine.Random.state;
                }
            }
            catch(Exception e)
            {
                if(foreground)pending=false;failed.Add(index);Debug.LogException(e);if(entry!=null){entry.steps?.Dispose();Destroy(entry.world.gameObject);entries.Remove(index);}
                if(foreground){game.toast="地图准备失败，请重新选择";game.toastTime=5;}
            }
            finally
            {
                IslandLayout.Restore(displayed);IslandWorld.I=displayedWorld;UnityEngine.Random.state=random;
                LargestBuildSliceMs=Math.Max(LargestBuildSliceMs,timer.Elapsed.TotalMilliseconds);
                if(timer.Elapsed.TotalMilliseconds>20)Debug.Log("MENU_MAP_SLICE map="+index+" stage="+(entry?.world?entry.world.GenerationStage:"setup")+" ms="+timer.Elapsed.TotalMilliseconds.ToString("F2"));
            }
            if(pending&&index==requested&&entry!=null&&entry.ready)Activate(index,entry);
        }
        IEnumerable<int> Prepare(IslandWorld world)
        {
            foreach(var step in world.GenerateSteps())yield return 0;
            world.GenerationStage="menu physics";
            foreach(var step in world.PrepareMenuPhysics())yield return 0;
            world.GenerationStage="map preview";
            foreach(var step in game.GetComponent<StormHUD>().PrepareMapSteps(world))yield return 0;
        }
        void Activate(int index,Entry entry)
        {
            game.world.gameObject.SetActive(false);IslandLayout.Restore(entry.layout);
            game.world=entry.world;game.mapIndex=index;IslandWorld.I=entry.world;
            if(!entry.world.GetComponent<NearGroundCover>())entry.world.gameObject.AddComponent<NearGroundCover>();
            game.PositionMenuCamera();entry.world.UpdateSectors(game.cam.transform.position,true);
            entry.world.gameObject.SetActive(true);entry.world.ApplyLighting();
            game.GetComponent<StormHUD>().RefreshMap();
            game.cam.GetComponent<VisualPipeline>().ResetTemporal("menu map switch");
            PlayerPrefs.SetInt("storm.map",index);
            entry.lastUse=Time.frameCount;pending=false;CompletedSwitches++;LastSwitchSeconds=Time.realtimeSinceStartup-started;
            Debug.Log("MENU_MAP_READY map="+index+" seconds="+LastSwitchSeconds.ToString("F3")+" slices="+entry.slices+" worlds="+entries.Count);
        }
        void OnApplicationQuit(){PlayerPrefs.Save();}
        void OnDestroy(){foreach(var entry in entries.Values)entry.steps?.Dispose();}
    }
}
