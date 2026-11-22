using System;
using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;

namespace Stormfall
{
    // Explicit localhost/QA opt-in; bounded measurements of actual rendered frames.
    public sealed class WebFrameTelemetry : MonoBehaviour
    {
        [Serializable] sealed class Report
        {
            public string renderProbe,state,deployment,map;public int frames,population,width,height,draws,triangles,skinned,activeSprings;
            public float fps,p95ms,low1,botsMs,worldMs,hudMs,springsMs,motionMs,skinMs;
        }
        readonly List<float> samples=new List<float>(1024);float start;
        double bots,world,hud,springs,motion,skin;
        ProfilerRecorder draws,triangles,skinned,activeSprings;
#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void StormToyPerformance(string json);
#endif
        void OnEnable()
        {
            FrameCosts.Enabled=true;draws=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Draw Calls Count",1);triangles=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Triangles Count",1);skinned=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Visible Skinned Meshes Count",1);ResetWindow();
        }
        void ResetWindow(){samples.Clear();start=Time.realtimeSinceStartup;bots=FrameCosts.Bots;world=FrameCosts.World;hud=FrameCosts.Hud;springs=FrameCosts.Springs;motion=FrameCosts.Motion;skin=FrameCosts.Skin;}
        void Update()
        {
            var g=StormGame.I;if(!g||!g.BootReady||g.paused){ResetWindow();return;}
            samples.Add(Time.unscaledDeltaTime*1000);if(Time.realtimeSinceStartup-start<5)return;
            samples.Sort();float total=0,slow=0;foreach(float ms in samples)total+=ms;
            int n=samples.Count,count=Mathf.Max(1,Mathf.CeilToInt(n*.01f));for(int i=n-count;i<n;i++)slow+=samples[i];
            var r=new Report{renderProbe=RenderProbe,state=g.state.ToString(),deployment=g.player?g.player.deployment.ToString():"Menu",map=g.MapName,frames=n,population=g.actors.Count,width=Screen.width,height=Screen.height,fps=1000*n/total,p95ms=samples[Mathf.Min(n-1,(int)(n*.95f))],low1=1000*count/slow,botsMs=(float)(FrameCosts.Bots-bots)/n,worldMs=(float)(FrameCosts.World-world)/n,hudMs=(float)(FrameCosts.Hud-hud)/n,springsMs=(float)(FrameCosts.Springs-springs)/n,motionMs=(float)(FrameCosts.Motion-motion)/n,skinMs=(float)(FrameCosts.Skin-skin)/n,activeSprings=g.GetComponent<CharacterSpringBatch>()?g.GetComponent<CharacterSpringBatch>().ActiveModels:0,draws=draws.Valid?(int)draws.LastValue:-1,triangles=triangles.Valid?(int)triangles.LastValue:-1,skinned=skinned.Valid?(int)skinned.LastValue:-1};
#if UNITY_WEBGL && !UNITY_EDITOR
            StormToyPerformance(JsonUtility.ToJson(r));
#else
            Debug.Log("TOY_PERFORMANCE "+JsonUtility.ToJson(r));
#endif
            ResetWindow();
        }
        public static string RenderProbe="normal";
        public static bool SkipFoliage=>RenderProbe=="foliage";
        public static bool SkipVehicles=>RenderProbe=="vehicles";
        readonly Dictionary<Transform,int> actorLayers=new Dictionary<Transform,int>();
        readonly Dictionary<Renderer,bool> terrainVisibility=new Dictionary<Renderer,bool>();
        int cameraMask;bool hasCameraMask;
        // Explicit verify=1 only. Diagnostic omissions are labelled in every
        // sample and may never be used as normal-play acceptance measurements.
        public void ToyRenderProbe(string mode)
        {
            if(!Application.absoluteURL.Contains("verify=1")&&!RenderComparison.Requested)return;
            var g=StormGame.I;if(!g||!g.BootReady)return;
            if(mode!="legacy-material-groups"&&mode!="normal"&&mode!="shadows"&&mode!="foliage"&&mode!="vehicles"&&mode!="hud"&&mode!="post"&&mode!="terrain"&&mode!="actors"&&mode!="legacy-building-shadows"&&mode!="legacy-actor-submission"&&mode!="legacy-skin-updates"&&mode!="legacy-hair-visibility"&&mode!="legacy-hair"&&mode!="legacy-occlusion")return;
            if(!hasCameraMask){cameraMask=g.cam.cullingMask;hasCameraMask=true;}
            foreach(var entry in actorLayers)if(entry.Key)entry.Key.gameObject.layer=entry.Value;actorLayers.Clear();g.cam.cullingMask=cameraMask;
            foreach(var entry in terrainVisibility)if(entry.Key)entry.Key.forceRenderingOff=entry.Value;terrainVisibility.Clear();
            QualitySettings.shadows=mode=="shadows"?ShadowQuality.Disable:ShadowQuality.All;
            g.GetComponent<StormHUD>().enabled=mode!="hud";
            var layer=g.cam.GetComponent<UnityEngine.Rendering.PostProcessing.PostProcessLayer>();if(layer)layer.enabled=mode!="post";
            if(mode=="actors"){
                foreach(var a in g.actors)if(a)foreach(var t in a.GetComponentsInChildren<Transform>(true)){actorLayers[t]=t.gameObject.layer;t.gameObject.layer=31;}
                g.cam.cullingMask=cameraMask&~(1<<31);
            }
            if(mode=="terrain")foreach(var r in g.world.GetComponentsInChildren<MeshRenderer>(true))if(r.name.StartsWith("Terrain sector")){terrainVisibility[r]=r.forceRenderingOff;r.forceRenderingOff=true;}
            BuildingInstances.MergeShadows=mode!="legacy-building-shadows";
            WebCharacterSkinning.GroupMaterials=mode!="legacy-material-groups";
            WebCharacterSkinning.BatchOpaque=mode!="legacy-actor-submission";
            WebCharacterSkinning.OptimizeUpdates=mode!="legacy-skin-updates";
            CharacterMeshBatch.HairLodEnabled=mode!="legacy-hair-visibility"&&mode!="legacy-hair";
            BuildingOcclusion.Enabled=mode!="legacy-hair-visibility"&&mode!="legacy-occlusion";
            RenderProbe=mode;ResetWindow();Debug.Log("TOY_RENDER_PROBE "+mode+" diagnosticOnly=true");
        }
        void OnDisable(){draws.Dispose();triangles.Dispose();skinned.Dispose();FrameCosts.Enabled=false;}
    }
}
