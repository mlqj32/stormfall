using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Unity.Profiling;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEngine;

namespace Stormfall
{
    // Offscreen-safe scene benchmark: one explicit render and live AI. Unity batch
    // mode does not invoke IMGUI; these timings do not include the interactive HUD.
    public sealed class PerformanceValidation : MonoBehaviour
    {
        StormGame g;string folder;int errors,missedTargets;bool live,acceptance;float sampleDuration=8;RenderFrameProbe probe;
        bool moving;Vector3 movementOrigin,movementLook;float movementStart;
        readonly List<string> rows=new List<string>();
        readonly List<ProfilerRecorder> recorders=new List<ProfilerRecorder>();
        readonly List<string> names=new List<string>();
        struct FrameSample {public double main,gpu,nav,bots,world,hud,springs;public int collections;}
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach(){if(Array.Exists(Environment.GetCommandLineArgs(),s=>s=="-storm-performance-test"))StormGame.I.gameObject.AddComponent<PerformanceValidation>();}
        void Note(string s){rows.Add(s);Debug.Log(s);}
        void Log(string message,string stack,LogType type){if(type==LogType.Exception||type==LogType.Error){errors++;rows.Add(message+" "+stack);}}
        IEnumerator Start()
        {
            var args=Environment.GetCommandLineArgs();live=Array.Exists(args,a=>a=="-storm-perf-live");folder=Path.GetFullPath("Validation/Performance");for(int i=0;i<args.Length-1;i++)if(args[i]=="-storm-perf-output")folder=Path.GetFullPath(args[i+1]);Directory.CreateDirectory(folder);Application.logMessageReceived+=Log;
            acceptance=Array.Exists(args,a=>a=="-storm-perf-acceptance");
            for(int i=0;i<args.Length-1;i++)if(args[i]=="-storm-perf-seconds"&&float.TryParse(args[i+1],out float seconds))sampleDuration=Mathf.Max(8,seconds);
            // Flatten nested coroutines here so an assertion in Measure/Shot cannot
            // strand a failed test process without results or an exit code.
            var stack=new Stack<IEnumerator>();stack.Push(Run());
            while(stack.Count>0){object item=null;try{var run=stack.Peek();if(!run.MoveNext()){stack.Pop();continue;}item=run.Current;}catch(Exception e){Debug.LogException(e);break;}if(item is IEnumerator nested){stack.Push(nested);continue;}yield return item;}
            foreach(var recorder in recorders)recorder.Dispose();
            Note("PERFORMANCE_"+(errors==0?"PASS":"FAIL")+" errors="+errors);
            if(acceptance)Note("NATIVE60_ACCEPTANCE_"+(errors==0&&missedTargets==0?"PASS":"FAIL")+" missedTargets="+missedTargets+" requirements=liveHUD,native1440p,average>=60,low1>=60");
            File.WriteAllLines(Path.Combine(folder,"results.txt"),rows);Application.logMessageReceived-=Log;Application.Quit(errors==0&&(!acceptance||missedTargets==0)?0:1);
        }
        void SetupRecorders()
        {
            var handles=new List<ProfilerRecorderHandle>();ProfilerRecorderHandle.GetAvailable(handles);
            var available=new List<string>();
            string[] wanted={"FrameTime.GPU","GPU Frame Time","CPU Main Thread Frame Time","CPU Render Thread Frame Time","Shadow Casters Count","Visible Skinned Meshes Count","Main Thread","Render Thread","Batches Count","SetPass Calls Count","Draw Calls Count","Triangles Count","Vertices Count","GC Allocated In Frame","BehaviourUpdate","Physics.Simulate","Camera.Render","RenderLoop.Draw","Update.ScriptRunBehaviourUpdate","Update.ScriptRunBehaviourLateUpdate"};
            foreach(var handle in handles){var d=ProfilerRecorderHandle.GetDescription(handle);available.Add(d.Category.Name+"/"+d.Name+"/"+d.UnitType);if(Array.IndexOf(wanted,d.Name)>=0){var r=ProfilerRecorder.StartNew(d.Category,d.Name,1);if(r.Valid){recorders.Add(r);names.Add(d.Name);}}}
            File.WriteAllLines(Path.Combine(folder,"available-markers.txt"),available);
        }
        void Place(Vector3 eye,Vector3 look,float fov)
        {
            // The offset from a building entrance can cross a hillside. Use the
            // terrain at the actual camera position, never the entrance altitude.
            if(!g.IsArena)eye.y=Mathf.Max(eye.y,IslandWorld.Height(eye.x,eye.z)+2);
            g.player.Teleport(eye);g.cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(look-eye));g.cam.fieldOfView=fov;g.world.UpdateSectors(eye,true);
            Note("CAMERA eye="+eye+" terrainClearance="+(eye.y-IslandWorld.Height(eye.x,eye.z)).ToString("F2"));
        }
        IEnumerator Measure(string name,float duration=0)
        {
            if(duration<=0)duration=sampleDuration;
            if(g.cam.transform.position.y<IslandWorld.Height(g.cam.transform.position.x,g.cam.transform.position.z)+1)throw new InvalidOperationException("Benchmark camera must remain above the terrain.");
            Inventory(name);float warm=Time.realtimeSinceStartup;while(Time.realtimeSinceStartup-warm<3){Render();yield return null;}
            float start=Time.realtimeSinceStartup;double cpu=0,gpu=0,main=0,render=0;int samples=0,rejectedTimings=0;var timing=new FrameTiming[1];var frames=new List<float>(8192);var frameDetails=new List<FrameSample>(8192);var sums=new double[recorders.Count];
            int rendered=probe.frames;int searches=Navigator.SearchCount;double navigation=Navigator.SearchMilliseconds;
            FrameCosts.Enabled=true;double bots=FrameCosts.Bots,world=FrameCosts.World,hud=FrameCosts.Hud,submit=FrameCosts.Render,springs=FrameCosts.Springs;
            while(Time.realtimeSinceStartup-start<duration)
            {
                double navBefore=Navigator.SearchMilliseconds,botsBefore=FrameCosts.Bots,worldBefore=FrameCosts.World,hudBefore=FrameCosts.Hud,springsBefore=FrameCosts.Springs;int gcBefore=GC.CollectionCount(0);
                Render();FrameTimingManager.CaptureFrameTimings();yield return null;frames.Add(Time.unscaledDeltaTime*1000);
                if(FrameTimingManager.GetLatestTimings(1,timing)>0)
                {
                    if(timing[0].gpuFrameTime>0&&timing[0].gpuFrameTime<1000&&timing[0].cpuFrameTime>0&&timing[0].cpuFrameTime<1000){cpu+=timing[0].cpuFrameTime;gpu+=timing[0].gpuFrameTime;main+=timing[0].cpuMainThreadFrameTime;render+=timing[0].cpuRenderThreadFrameTime;samples++;}
                    else rejectedTimings++;
                }
                frameDetails.Add(new FrameSample{main=timing[0].cpuMainThreadFrameTime,gpu=timing[0].gpuFrameTime,nav=Navigator.SearchMilliseconds-navBefore,bots=FrameCosts.Bots-botsBefore,world=FrameCosts.World-worldBefore,hud=FrameCosts.Hud-hudBefore,springs=FrameCosts.Springs-springsBefore,collections=GC.CollectionCount(0)-gcBefore});
                for(int i=0;i<recorders.Count;i++)sums[i]+=recorders[i].LastValue;
            }
            if(probe.frames-rendered<frames.Count*.8f||live&&FrameCosts.Hud-hud<=0)throw new InvalidOperationException("Benchmark did not render enough actual frames or live HUD; reject FPS measurement.");
            var csv=new List<string>{"frame,wall_ms,main_ms,gpu_ms,nav_ms,bots_ms,world_ms,hud_ms,springs_ms,gc"};for(int i=0;i<frames.Count;i++){var d=frameDetails[i];csv.Add(FormattableString.Invariant($"{i},{frames[i]:F4},{d.main:F4},{d.gpu:F4},{d.nav:F4},{d.bots:F4},{d.world:F4},{d.hud:F4},{d.springs:F4},{d.collections}"));}File.WriteAllLines(Path.Combine(folder,name+"-frames.csv"),csv);
            frames.Sort();float average=0;foreach(float ms in frames)average+=ms;average/=frames.Count;
            float slow=0;int slowCount=Mathf.Max(1,Mathf.CeilToInt(frames.Count*.01f));for(int i=frames.Count-slowCount;i<frames.Count;i++)slow+=frames[i];
            var size=g.cam.GetComponent<UltraRender>().RenderSize;
            if(Screen.width!=2560||Screen.height!=1440||size.x!=2560||size.y!=1440)throw new InvalidOperationException("Native 2560x1440 output and internal rendering are required.");
            if(acceptance&&(!live||1000/average<60||1000/(slow/slowCount)<60))missedTargets++;
            if(samples==0)Note("GPU_TIMING_UNAVAILABLE "+name+"; wall-clock FPS and real draw counters reported separately");
            if(rejectedTimings>0)Note("INVALID_FRAME_TIMINGS "+name+" rejected="+rejectedTimings+"; all wall-clock frames retained; raw asynchronous timing values remain in CSV");
            Note("PERF "+name+" fps="+(1000/average).ToString("F1")+" low1="+(1000/(slow/slowCount)).ToString("F1")+" p95ms="+frames[(int)(frames.Count*.95f)].ToString("F2")+" cpuMs="+(cpu/Math.Max(1,samples)).ToString("F2")+" gpuMs="+(gpu/Math.Max(1,samples)).ToString("F2")+" mainMs="+(main/Math.Max(1,samples)).ToString("F2")+" renderMs="+(render/Math.Max(1,samples)).ToString("F2")+" internal="+g.cam.GetComponent<UltraRender>().RenderSize+" actors="+g.actors.Count+" alive="+g.Alive+" queued="+Navigator.PendingPaths+" maxNavSliceMs="+Navigator.LargestSliceMilliseconds.ToString("F2")+" searches="+(Navigator.SearchCount-searches)+" navMsPerFrame="+((Navigator.SearchMilliseconds-navigation)/frames.Count).ToString("F2"));
            for(int i=0;i<names.Count;i++)Note("COUNTER "+name+" "+names[i]+"="+(sums[i]/frames.Count).ToString("F0"));
            Note("CPU_SECTIONS "+name+" bots="+((FrameCosts.Bots-bots)/frames.Count).ToString("F2")+" world="+((FrameCosts.World-world)/frames.Count).ToString("F2")+" hud="+((FrameCosts.Hud-hud)/frames.Count).ToString("F2")+" renderSubmission="+((FrameCosts.Render-submit)/frames.Count).ToString("F2"));
            Note("NAVIGATION "+name+" completed="+Navigator.CompletedPaths+" direct="+Navigator.DirectPathCount+" longestWaitSeconds="+Navigator.LongestPathWait.ToString("F3"));
            Note("SPRING_JOBS "+name+" msPerFrame="+((FrameCosts.Springs-springs)/frames.Count).ToString("F3"));
        }
        void Inventory(string phase)
        {
            var planes=GeometryUtility.CalculateFrustumPlanes(g.cam);var groups=new Dictionary<string,long[]>();
            foreach(var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None)){
                if(!r.enabled||r.forceRenderingOff||!GeometryUtility.TestPlanesAABB(planes,r.bounds))continue;
                string group=r.GetComponentInParent<Combatant>()?"actors":r.GetComponentInParent<RoverVehicle>()?"vehicles":r.GetComponentInParent<LootPickup>()?"loot":r.GetComponentInParent<IslandWorld>()?"world":"other";
                if(!groups.TryGetValue(group,out var stats))groups[group]=stats=new long[3];stats[0]++;stats[1]+=r.sharedMaterials.Length;
                Mesh mesh=r is SkinnedMeshRenderer skinned?skinned.sharedMesh:r.GetComponent<MeshFilter>()?.sharedMesh;
                if(mesh)for(int sub=0;sub<mesh.subMeshCount;sub++)stats[2]+=(long)mesh.GetIndexCount(sub)/3;
            }
            foreach(var pair in groups)Note("INVENTORY "+phase+" "+pair.Key+" renderers="+pair.Value[0]+" materials="+pair.Value[1]+" triangles="+pair.Value[2]);
        }
        void Render()
        {
            if(moving){float t=Time.realtimeSinceStartup-movementStart;Vector3 eye=movementOrigin+new Vector3(Mathf.Sin(t*.09f)*95,Mathf.Sin(t*.13f)*18,Mathf.Sin(t*.07f)*65);eye.y=Mathf.Max(eye.y,IslandWorld.Height(eye.x,eye.z)+2);g.player.Teleport(eye);g.cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(movementLook+Vector3.right*Mathf.Sin(t*.15f)*90-eye));g.cam.fieldOfView=53+25*Mathf.Cos(t*.18f);}
            if(live){if(!g.enabled)g.TrackFrameRate();return;}long start=FrameCosts.Begin();var cover=g.world.GetComponent<NearGroundCover>();if(cover&&cover.enabled)cover.Submit();g.cam.Render();FrameCosts.End(start,ref FrameCosts.Render);
        }
        IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();if(live){ScreenCapture.CaptureScreenshot(Path.Combine(folder,name+".png"));yield return null;yield break;}var source=g.cam.targetTexture;var old=RenderTexture.active;bool srgb=GL.sRGBWrite;
            var output=RenderTexture.GetTemporary(Screen.width,Screen.height,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);GL.sRGBWrite=true;Graphics.Blit(source,output);GL.sRGBWrite=srgb;RenderTexture.active=output;
            var texture=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);texture.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0);texture.Apply();File.WriteAllBytes(Path.Combine(folder,name+".png"),texture.EncodeToPNG());Destroy(texture);RenderTexture.active=old;RenderTexture.ReleaseTemporary(output);
        }
        IEnumerator Run()
        {
            yield return null;g=StormGame.I;g.cam.enabled=live;probe=g.cam.gameObject.AddComponent<RenderFrameProbe>();QualitySettings.vSyncCount=0;Application.targetFrameRate=-1;Screen.SetResolution(2560,1440,false);yield return null;if(live)while(!UnityEngine.Rendering.SplashScreen.isFinished)yield return null;
            g.StartMatch(false,81730);g.enabled=false;g.flight.enabled=false;g.flight.staging=false;g.flight.clock=91;g.flight.aircraft.gameObject.SetActive(false);g.state=MatchState.Playing;g.bannerTime=g.toastTime=0;
            var p=g.player;p.enabled=false;p.deployment=DeploymentStage.Landed;p.health=100000;p.SetPerspective(false);p.HideHeldWeapons();
            Note(live?"BENCHMARK_SCOPE normal window camera + native HUD; fixed camera; 100 live actors; real wall-clock frame times.":"BENCHMARK_SCOPE explicit scene rendering; player input disabled; batch mode omits IMGUI. Diagnostic stages are sequential live AI samples, not isolated A/B timings.");
            int index=0;foreach(var actor in g.actors)if(actor is BotAgent bot){var spawn=g.world.lootAnchors[(index++*7)%g.world.lootAnchors.Count];bot.deployment=DeploymentStage.Landed;bot.Teleport(spawn.entry);bot.health=100000;}
            Note("DEVICE gpu="+SystemInfo.graphicsDeviceName+" cpu="+SystemInfo.processorType+" vramMB="+SystemInfo.graphicsMemorySize+" output="+Screen.width+"x"+Screen.height+" UTC="+DateTime.UtcNow.ToString("O"));SetupRecorders();
            var anchor=g.world.lootAnchors.Find(a=>a.groundFloor);Vector3 town=g.world.buildingPositions[0];
            Place(anchor.entry+new Vector3(18,2,-25),anchor.inside+Vector3.up*2,78);yield return Measure("street");yield return Shot("street");
            if(Array.Exists(Environment.GetCommandLineArgs(),s=>s=="-storm-perf-diagnostics"))
            {
                var hud=g.GetComponent<StormHUD>();hud.enabled=false;yield return Measure("diag-no-hud",5);hud.enabled=true;
                foreach(var actor in g.actors)if(actor is BotAgent)actor.enabled=false;yield return Measure("diag-no-ai",5);
                g.world.enabled=false;var cover=g.world.GetComponent<NearGroundCover>();cover.enabled=false;yield return Measure("diag-no-ai-no-vegetation",5);g.world.enabled=true;cover.enabled=true;
                foreach(var actor in g.actors)if(actor is BotAgent)actor.enabled=true;
                var shadows=QualitySettings.shadows;QualitySettings.shadows=ShadowQuality.Disable;yield return Measure("diag-no-shadows",5);QualitySettings.shadows=shadows;
                var post=g.cam.GetComponent<VisualPipeline>().Layer;post.enabled=false;yield return Measure("diag-no-post",5);post.enabled=true;
            }
            Vector3 panorama=town+new Vector3(-380,0,-520);panorama.y=IslandWorld.Height(panorama.x,panorama.z)+85;
            Place(panorama,town+Vector3.up*8,78);yield return Measure("distance");yield return Shot("distance");
            if(Array.Exists(Environment.GetCommandLineArgs(),s=>s=="-storm-perf-render-diagnostics")){
                var actorRenderers=new List<Renderer>();var vehicleRenderers=new List<Renderer>();
                foreach(var a in g.actors)actorRenderers.AddRange(a.GetComponentsInChildren<Renderer>(true));foreach(var v in RoverVehicle.All)vehicleRenderers.AddRange(v.GetComponentsInChildren<Renderer>(true));
                var actorStates=actorRenderers.ConvertAll(r=>r.forceRenderingOff);var vehicleStates=vehicleRenderers.ConvertAll(r=>r.forceRenderingOff);
                foreach(var r in actorRenderers)if(r)r.forceRenderingOff=true;yield return Measure("distance-no-actors",5);for(int i=0;i<actorRenderers.Count;i++)if(actorRenderers[i])actorRenderers[i].forceRenderingOff=actorStates[i];
                var vehicleBatch=g.world.GetComponent<VehicleInstances>();bool batched=vehicleBatch&&vehicleBatch.enabled;if(batched)vehicleBatch.enabled=false;
                foreach(var r in vehicleRenderers)if(r)r.forceRenderingOff=true;yield return Measure("distance-no-vehicles",5);
                for(int i=0;i<vehicleRenderers.Count;i++)if(vehicleRenderers[i])vehicleRenderers[i].forceRenderingOff=vehicleStates[i];if(batched)vehicleBatch.enabled=true;
                foreach(var a in g.actors)if(a is BotAgent)a.enabled=false;yield return Measure("distance-no-ai",5);foreach(var a in g.actors)if(a is BotAgent)a.enabled=true;
            }
            Place(panorama,town+Vector3.up*8,28);yield return Measure("scope-distance");yield return Shot("scope-distance");
            bool stress=Array.Exists(Environment.GetCommandLineArgs(),s=>s=="-storm-perf-stress");
            if(stress){movementOrigin=panorama;movementLook=town+Vector3.up*8;movementStart=Time.realtimeSinceStartup;moving=true;yield return Measure("moving-town-and-zoom",45);moving=false;yield return Shot("moving-town-and-zoom");}
            g.selectedMode=GameMode.TeamArena;g.StartMatch(false,81730);g.enabled=false;g.player.enabled=false;g.player.health=100000;g.player.HideHeldWeapons();foreach(var actor in g.actors)actor.health=100000;
            Place(new Vector3(-58,TeamArena.Floor+1.65f,-20),new Vector3(10,TeamArena.Floor+1.7f,0),78);yield return Measure("arena");yield return Shot("arena");
            if(stress)
            {
                g.enabled=true;foreach(var actor in g.actors)if(!actor.isPlayer)actor.health=100;
                yield return Measure("arena-live-combat",60);yield return Shot("arena-live-combat");
                Note("COMBAT_LIFECYCLE respawns="+g.arena.Respawns+" deathDrops="+g.arena.DeathDropCount+" score="+g.arena.scores[0]+":"+g.arena.scores[1]);
                if(g.arena.Respawns==0)throw new InvalidOperationException("Combat stress did not exercise any actual respawns.");
            }
        }
    }
    public sealed class RenderFrameProbe : MonoBehaviour {public int frames;void OnPostRender(){frames++;}}
}
