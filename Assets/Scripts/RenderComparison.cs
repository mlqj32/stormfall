using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Profiling;
using UnityEngine;

namespace Stormfall
{
    // Opt-in QA only. Render snapshots and live simulations are deliberately separate.
    [DefaultExecutionOrder(20000)]
    public sealed class RenderComparison : MonoBehaviour
    {
        public static bool Requested => Application.absoluteURL.Contains("compare=1") || Array.IndexOf(Environment.GetCommandLineArgs(),"-storm-compare-test")>=0;
        [Serializable] public sealed class Result
        {
            public string platform,device,api,view,scope,probe,initialLayout,finalLayout,quality;
            public bool materialGrouping;public int groupedPartCount,savedMaterialSlots;public long groupTextureBytes;
            public int seed,map,population,aliveStart,aliveEnd,width,height,internalWidth,internalHeight,frames,gpuSamples,nativeTimingSamples,missingRenderFrames;
            public float elapsedStart,elapsedEnd,fps,low1,p95ms,draws,triangles,setPass,cpuMainMs,cpuRenderMs,gpuMs,botsMs,worldMs,hudMs,motionMs,skinMs,springsMs,navMs,actorBatches,actorInstances,occlusionMs,occludedParts,occludedBuildings,occlusionVolumes;
            public Vector3 cameraPosition,cameraEuler;public float fov;
        }
        [Serializable] sealed class MaterialInfo {public string name,shader;public int queue;public string[] textures;}
        [Serializable] sealed class MeshInfo {public string name;public int vertices,submeshes;public long indices;public MaterialInfo[] materials;}
        [Serializable] sealed class ActorInfo {public int index;public string path,source;public MeshInfo[] meshes;}
        [Serializable] sealed class Manifest {public string platform,quality;public ActorInfo[] actors;public int seed,map,tiles,roads;public Vector3 cameraPosition,cameraEuler;public float fov;}
        [Serializable] sealed class Results {public List<Result> results=new List<Result>();}
        StormGame g;Results output=new Results();string folder;bool busy;public bool Finished{get;private set;}
        readonly FrameTiming[] timings=new FrameTiming[1];
        ProfilerRecorder drawCounter,triCounter,passCounter;
#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void StormCompareReport(string json);
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void StormCompareManifest(string json);
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void StormCompareGPU(int action);
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern double StormCompareGPURead();
#endif
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] static void Attach()
        {if(Requested)new GameObject("Stormfall Render Comparison").AddComponent<RenderComparison>();}
        IEnumerator Start()
        {
            g=StormGame.I;while(!g.BootReady){if(g.BootFailed)yield break;yield return null;}
            folder=Path.GetFullPath("Validation/RenderComparison");
#if !UNITY_WEBGL || UNITY_EDITOR
            Directory.CreateDirectory(folder);Screen.SetResolution(1920,1080,false);
#endif
            QualitySettings.vSyncCount=0;Application.targetFrameRate=-1;UltraRender.SetExtreme(false,false);UltraRender.SetAdaptive(false,false);
            g.automated=true;g.mapIndex=0;g.MenuMaps.Request(0);while(g.MenuMaps.Loading)yield return null;
            drawCounter=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Draw Calls Count",1);
            triCounter=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Triangles Count",1);
            passCounter=ProfilerRecorder.StartNew(ProfilerCategory.Render,"SetPass Calls Count",1);
            Camera.onPreCull+=BeforeCamera;Camera.onPostRender+=AfterCamera;FrameCosts.Enabled=true;
            // A manual run allows repeatable diagnostic passes in the same binary.
            if(Application.absoluteURL.Contains("manual=1"))yield break;
            foreach(string view in new[]{"field","canopy"})foreach(string scope in new[]{"render","live"})
            {yield return Guarded(view+":"+scope+":"+(Array.IndexOf(Environment.GetCommandLineArgs(),"-storm-compare-legacy")>=0?"legacy-building-shadows":"normal"));if(Finished)yield break;}
            Finished=true;Debug.Log("RENDER_COMPARISON_COMPLETE results="+output.results.Count);
#if UNITY_WEBGL && !UNITY_EDITOR
            StormCompareReport("{\"complete\":true}");
#else
            File.WriteAllText(Path.Combine(folder,"native-results.json"),JsonUtility.ToJson(output,true));
            // Destroy match render resources while the graphics device is still running.
            CloseRecorders();var telemetry=FindFirstObjectByType<WebFrameTelemetry>();if(telemetry)telemetry.enabled=false;
            g.cam.enabled=false;g.ReturnToMenu();
            foreach(var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())if(root!=gameObject)Destroy(root);
            yield return null;yield return null;yield return Resources.UnloadUnusedAssets();GC.Collect();Application.Quit(0);
#endif
        }
        public void CompareRun(string spec){if(!Requested||busy||!g||!g.BootReady)return;StartCoroutine(Guarded(spec));}
        IEnumerator Guarded(string spec)
        {
            var run=Run(spec);bool failed=false;
            while(true){object item=null;bool more=false;try{more=run.MoveNext();if(more)item=run.Current;}catch(Exception e){Debug.LogException(e);failed=true;}if(failed||!more)break;yield return item;}
            if(failed){busy=false;Finished=true;
#if UNITY_WEBGL && !UNITY_EDITOR
                StormCompareReport("{\"error\":true}");
#else
                Application.Quit(1);
#endif
            }
        }
        IEnumerator Run(string spec)
        {
            busy=true;var args=spec.Split(':');string view=args[0],scope=args.Length>1?args[1]:"render",probe=args.Length>2?args[2]:"normal";
            if((view!="field"&&view!="canopy"&&view!="street")||(scope!="render"&&scope!="live")){busy=false;yield break;}
            // A fresh seeded match for EVERY sample; no accumulated AI deaths/time.
            g.enabled=true;g.selectedMode=GameMode.BattleRoyale;g.StartMatch(false,81730);
            g.flight.enabled=false;g.flight.staging=false;g.flight.clock=91;g.flight.aircraft.gameObject.SetActive(false);
            g.state=MatchState.Playing;g.bannerTime=g.toastTime=0;g.elapsed=120;g.zoneClock=0;
            int index=0;foreach(var actor in g.actors)
            {
                actor.enabled=false;actor.deployment=DeploymentStage.Landed;actor.dead=false;actor.SetFemaleAirbornePose(DeploymentStage.Landed);
                var anchor=g.world.lootAnchors[(index++*7)%g.world.lootAnchors.Count];actor.Teleport(anchor.entry);actor.transform.rotation=Quaternion.identity;actor.velocity=Vector3.zero;
            }
            var p=g.player;p.SetPerspective(true);p.HideHeldWeapons();p.yaw=view=="field"?235:0;p.pitch=view=="field"?15:-8;
            p.Teleport(IslandWorld.Ground(view=="field"?1104.3f:415.52f,view=="field"?-785.86f:-463.53f,.3f));p.transform.rotation=Quaternion.Euler(0,p.yaw,0);
            Quaternion rotation=Quaternion.Euler(p.pitch,p.yaw,0);g.cam.transform.SetPositionAndRotation(p.transform.position+Vector3.up*1.65f+rotation*new Vector3(.75f,.25f,-3.5f),rotation);g.cam.fieldOfView=78;
            if(view=="street")
            {
                // Fixed real facade in the original seeded map, facing the town.
                var anchor=g.world.lootAnchors[0];p.Teleport(anchor.entry+new Vector3(0,0,-3));
                g.cam.transform.position=p.transform.position+Vector3.up*1.65f;
                g.cam.transform.LookAt(anchor.entry+Vector3.up*1.65f);p.yaw=g.cam.transform.eulerAngles.y;p.pitch=0;
            }
            g.world.UpdateSectors(p.transform.position,true);g.enabled=false;
            var telemetry=FindFirstObjectByType<WebFrameTelemetry>();if(!telemetry)telemetry=gameObject.AddComponent<WebFrameTelemetry>();telemetry.ToyRenderProbe(probe);
            // Stabilize destruction, renderer/LOD initialization and shader uploads.
            int warmFrame=Time.frameCount;float warm=Time.realtimeSinceStartup;while(Time.realtimeSinceStartup-warm<4||Time.frameCount-warmFrame<60)yield return null;
            string initial=Layout();EmitManifest(view,scope);yield return null;
            if(scope=="live"){g.enabled=true;foreach(var actor in g.actors)if(actor is BotAgent)actor.enabled=true;}
            var size=g.cam.GetComponent<UltraRender>().RenderSize;
            var r=new Result{platform=Application.platform.ToString(),device=SystemInfo.graphicsDeviceName,api=SystemInfo.graphicsDeviceType.ToString(),quality=QualityLabel,view=view,scope=scope,probe=probe,seed=g.MatchSeed,map=g.world.MapVariant,population=g.actors.Count,aliveStart=g.Alive,elapsedStart=g.elapsed,width=Screen.width,height=Screen.height,internalWidth=size.x,internalHeight=size.y,initialLayout=initial,cameraPosition=g.cam.transform.position,cameraEuler=g.cam.transform.eulerAngles,fov=g.cam.fieldOfView};
            WebCharacterSkinning.MaterialGroupStats(out r.groupedPartCount,out r.savedMaterialSlots,out r.groupTextureBytes);r.materialGrouping=WebCharacterSkinning.GroupMaterials;
            var buildings=g.world.GetComponent<BuildingInstances>();
            var frames=new List<float>();double draws=0,tris=0,passes=0,gpu=0,main=0,render=0,actorBatches=0,actorInstances=0,occludedParts=0,occludedBuildings=0,occlusionVolumes=0;double occlusion=FrameCosts.Occlusion;double navigation=Navigator.SearchMilliseconds;double bots=FrameCosts.Bots,world=FrameCosts.World,hud=FrameCosts.Hud,motion=FrameCosts.Motion,skin=FrameCosts.Skin,springs=FrameCosts.Springs;
            double start=Time.realtimeSinceStartupAsDouble,previous=start;
            while(Time.realtimeSinceStartupAsDouble-start<12)
            {
                FrameTimingManager.CaptureFrameTimings();yield return null;double now=Time.realtimeSinceStartupAsDouble;frames.Add((float)((now-previous)*1000));previous=now;
                if(!drawCounter.Valid||drawCounter.LastValue<=0)r.missingRenderFrames++;draws+=drawCounter.Valid?drawCounter.LastValue:-1;tris+=triCounter.Valid?triCounter.LastValue:-1;passes+=passCounter.Valid?passCounter.LastValue:-1;
                actorBatches+=WebCharacterSkinning.OpaqueBatches;actorInstances+=WebCharacterSkinning.OpaqueInstances;
                occludedParts+=WebCharacterSkinning.OccludedParts;occludedBuildings+=buildings?buildings.OccludedBuildings:0;occlusionVolumes+=buildings&&buildings.Occlusion!=null?buildings.Occlusion.VolumeCount:0;
#if UNITY_WEBGL && !UNITY_EDITOR
                double ms=StormCompareGPURead();if(ms>0&&ms<1000){gpu+=ms;r.gpuSamples++;}
#else
                if(FrameTimingManager.GetLatestTimings(1,timings)>0&&timings[0].gpuFrameTime>0&&timings[0].gpuFrameTime<1000){gpu+=timings[0].gpuFrameTime;r.gpuSamples++;main+=timings[0].cpuMainThreadFrameTime;render+=timings[0].cpuRenderThreadFrameTime;r.nativeTimingSamples++;}
#endif
            }
            int n=frames.Count;frames.Sort();int slow=Math.Max(1,(int)Math.Ceiling(n*.01));
            r.frames=n;r.fps=1000*n/frames.Sum();r.low1=1000*slow/frames.Skip(n-slow).Sum();r.p95ms=frames[Math.Min(n-1,(int)(n*.95))];r.draws=(float)(draws/n);r.triangles=(float)(tris/n);r.setPass=(float)(passes/n);r.gpuMs=r.gpuSamples>0?(float)(gpu/r.gpuSamples):-1;r.cpuMainMs=r.nativeTimingSamples>0?(float)(main/r.nativeTimingSamples):-1;r.cpuRenderMs=r.nativeTimingSamples>0?(float)(render/r.nativeTimingSamples):-1;
            r.navMs=(float)(Navigator.SearchMilliseconds-navigation)/n;r.botsMs=(float)(FrameCosts.Bots-bots)/n;r.worldMs=(float)(FrameCosts.World-world)/n;r.hudMs=(float)(FrameCosts.Hud-hud)/n;r.motionMs=(float)(FrameCosts.Motion-motion)/n;r.skinMs=(float)(FrameCosts.Skin-skin)/n;r.springsMs=(float)(FrameCosts.Springs-springs)/n;
            r.actorBatches=(float)(actorBatches/n);r.actorInstances=(float)(actorInstances/n);
            r.occlusionMs=(float)(FrameCosts.Occlusion-occlusion)/n;r.occludedParts=(float)(occludedParts/n);r.occludedBuildings=(float)(occludedBuildings/n);r.occlusionVolumes=(float)(occlusionVolumes/n);
            if(r.missingRenderFrames>0||FrameCosts.Hud-hud<=0)throw new InvalidOperationException("Rejected sample: scene or HUD did not render every frame.");
            r.aliveEnd=g.Alive;r.elapsedEnd=g.elapsed;r.finalLayout=Layout();output.results.Add(r);string json=JsonUtility.ToJson(r);Debug.Log("RENDER_COMPARISON "+json);
#if UNITY_WEBGL && !UNITY_EDITOR
            StormCompareReport(json);
#else
            File.WriteAllText(Path.Combine(folder,"native-results.json"),JsonUtility.ToJson(output,true));
            yield return new WaitForEndOfFrame();ScreenCapture.CaptureScreenshot(Path.Combine(folder,"native-"+view+"-"+scope+".png"));yield return null;
#endif
            g.enabled=false;foreach(var actor in g.actors)if(actor)actor.enabled=false;busy=false;
        }
        public static string QualityLabel {
            get {
#if STORM_COMPARE_WEB
                return "native-web-parity";
#elif UNITY_WEBGL && !UNITY_EDITOR
                return "web-shipping";
#else
                return "native-shipping";
#endif
            }
        }
        string Layout()
        {
            uint hash=2166136261;foreach(var a in g.actors){if(!a){unchecked{hash=(hash^uint.MaxValue)*16777619;}continue;}var p=a.transform.position;foreach(int v in new[]{a.FemaleModelIndex,Mathf.RoundToInt(p.x*100),Mathf.RoundToInt(p.y*100),Mathf.RoundToInt(p.z*100),a.dead?1:0})unchecked{hash=(hash^(uint)v)*16777619;}}return hash.ToString("x8");
        }
        void EmitManifest(string view,string scope)
        {
            var actors=new List<ActorInfo>();foreach(var a in g.actors.GroupBy(a=>a.FemaleModelIndex).Select(x=>x.First()))
            {
                var meshes=new List<MeshInfo>();foreach(var r in a.visual.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    var mesh=CharacterMeshBatch.Source(r.sharedMesh);long indices=0;for(int s=0;s<mesh.subMeshCount;s++)indices+=mesh.GetIndexCount(s);
                    var mats=new List<MaterialInfo>();foreach(var m in r.sharedMaterials){var tex=new List<string>();foreach(var key in m.GetTexturePropertyNames()){var t=m.GetTexture(key);if(t)tex.Add(key+"="+t.name+":"+t.width+"x"+t.height);}mats.Add(new MaterialInfo{name=m.name,shader=m.shader.name,queue=m.renderQueue,textures=tex.ToArray()});}
                    meshes.Add(new MeshInfo{name=mesh.name,vertices=mesh.vertexCount,submeshes=mesh.subMeshCount,indices=indices,materials=mats.ToArray()});
                }
                actors.Add(new ActorInfo{index=a.FemaleModelIndex,path=CharacterRoster.Paths[a.FemaleModelIndex],source=CharacterRoster.Sources[a.FemaleModelIndex],meshes=meshes.ToArray()});
            }
            string json=JsonUtility.ToJson(new Manifest{platform=Application.platform.ToString(),quality=QualityLabel,actors=actors.ToArray(),seed=g.MatchSeed,map=g.world.MapVariant,tiles=g.world.TerrainTileCount,roads=g.world.RoadTerrainTiles,cameraPosition=g.cam.transform.position,cameraEuler=g.cam.transform.eulerAngles,fov=g.cam.fieldOfView},true);
#if UNITY_WEBGL && !UNITY_EDITOR
            StormCompareManifest(json);
#else
            File.WriteAllText(Path.Combine(folder,"manifest-"+view+"-"+scope+".json"),json);
#endif
        }
        void BeforeCamera(Camera c){if(!g||c!=g.cam)return;
#if UNITY_WEBGL && !UNITY_EDITOR
            StormCompareGPU(0);
#endif
        }
        void AfterCamera(Camera c){if(!g||c!=g.cam)return;
#if UNITY_WEBGL && !UNITY_EDITOR
            StormCompareGPU(1);
#endif
        }
        bool recordersClosed;void CloseRecorders(){if(recordersClosed)return;recordersClosed=true;Camera.onPreCull-=BeforeCamera;Camera.onPostRender-=AfterCamera;drawCounter.Dispose();triCounter.Dispose();passCounter.Dispose();}
        void OnDestroy(){CloseRecorders();}
    }
}
