using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Stopwatch=System.Diagnostics.Stopwatch;

namespace Stormfall
{
    public partial class StormGame
    {
        public bool BootReady{get;private set;}
        public bool BootFailed{get;private set;}
        public string BootStatus{get;private set;}="正在启动";
        public float BootProgress{get;private set;}
        public int BootSlices{get;private set;}
        public double LongestBootSliceMs{get;private set;}
        public int BootGuiFrames{get;private set;}
        public void RecordBootGui(){if(BootGuiFrames++==0)Debug.Log("MENU_BOOT_FIRST_GUI seconds="+Time.realtimeSinceStartup.ToString("F3"));}
        IEnumerator InitializeMenuGuarded()
        {
            // Two frames let Start/OnGUI and the window message pump display the shell.
            yield return null;yield return null;
            if(Array.Exists(Environment.GetCommandLineArgs(),a=>a=="-storm-startup-shell-test"))
            {yield return StartupShellValidation.Run(this);yield break;}
            var previousPriority=Application.backgroundLoadingPriority;
            Application.backgroundLoadingPriority=ThreadPriority.Low;
            var work=InitializeMenuSteps();
            try
            {
                while(true)
                {
                    object next;bool more;
                    try{more=work.MoveNext();next=more?work.Current:null;}
                    catch(Exception e){BootFailed=true;BootStatus="启动失败，请查看游戏日志";Debug.LogException(e);break;}
                    if(!more)break;yield return next;
                }
            }
            finally{(work as IDisposable)?.Dispose();Application.backgroundLoadingPriority=previousPriority;}
        }
        IEnumerator InitializeMenuSteps()
        {
            BootStatus="加载画面资源";BootProgress=.01f;
            yield return Resources.LoadAsync<VisualLibrary>("VisualOverhaul/Library");
            InitializePresentation();yield return null;
            IslandLayout.SelectVariant(mapIndex);
            var root=new GameObject("STORMFALL / initial selected map "+mapIndex);root.SetActive(false);
            world=root.AddComponent<IslandWorld>();
            foreach(var frame in BootFrames(world.GenerateSteps(),null))yield return frame;
            foreach(var frame in BootFrames(GetComponent<StormHUD>().PrepareMapSteps(world),"准备地图总览"))yield return frame;
            foreach(var frame in BootFrames(world.PrepareMenuPhysics(),"准备漫游"))yield return frame;
            world.gameObject.AddComponent<NearGroundCover>();
            PositionMenuCamera();world.UpdateSectors(cam.transform.position,true);
            world.ApplyLighting();world.gameObject.SetActive(true);yield return null;
            // Navigation is only needed by a match; StartMatch/StartArena build it.
            GetComponent<StormHUD>().RefreshMap();MenuMaps=gameObject.AddComponent<MenuMapLoader>();
            foreach(var step in MenuMaps.PreloadAll())
            {BootProgress=Mathf.Max(BootProgress,.25f+.62f*MenuMaps.PreloadProgress);BootStatus=MenuMaps.PreloadStatus;yield return null;}
            foreach(var step in PreloadArenaMaps())
            {BootProgress=Mathf.Max(BootProgress,.87f+.12f*PreparedArenaMaps/4f);BootStatus="预载竞技地图 "+Mathf.Min(4,PreparedArenaMaps+1)+" / 4";yield return null;}
            BootReady=true;BootProgress=1;BootStatus="";
            Debug.Log("MENU_BOOT_READY map="+mapIndex+" cachedWorlds="+MenuMaps.ReadyWorlds+" cachedArenas="+PreparedArenaMaps+" slices="+BootSlices+" longestSliceMs="+LongestBootSliceMs.ToString("F2"));
        }
        IEnumerable<object> BootFrames(IEnumerable<int> steps,string label)
        {
            using(var work=steps.GetEnumerator())
            {
                bool more=true;
                while(more)
                {
                    var slice=Stopwatch.StartNew();
                    do{more=work.MoveNext();}while(more&&slice.Elapsed.TotalMilliseconds<4);
                    LongestBootSliceMs=Math.Max(LongestBootSliceMs,slice.Elapsed.TotalMilliseconds);BootSlices++;
                    BootStatus="预载吃鸡地图 1 / 4 · "+(label??MenuMapLoader.StageLabel(world));
                    BootProgress=Mathf.Max(BootProgress,.02f+.22f*MenuMapLoader.StageProgress(world));yield return null;
                }
            }
        }
        void InitializePresentation()
        {
            cam.gameObject.AddComponent<UltraRender>();cam.gameObject.AddComponent<VisualPipeline>().Initialize();
            cam.gameObject.AddComponent<ScopePresentation>();cam.gameObject.AddComponent<LootFocusOutline>();
            cam.clearFlags=CameraClearFlags.Skybox;
            new GameObject("Combat VFX and audio pools").AddComponent<StormFX>().Init();CreateStorm();stormWall.gameObject.SetActive(false);safeRing.enabled=false;
        }
        void InitializeLegacyMenu()
        {
            IslandLayout.SelectVariant(mapIndex);
            world=new GameObject("STORMFALL / automated world").AddComponent<IslandWorld>();world.Generate();
            world.gameObject.AddComponent<NearGroundCover>();Navigator.Build(world);InitializePresentation();
            MenuMaps=gameObject.AddComponent<MenuMapLoader>();BootReady=true;
        }
    }
}
