using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Stormfall
{
    public sealed class FarClarityValidation : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach(){if(Array.Exists(Environment.GetCommandLineArgs(),s=>s=="-storm-clarity-test"))StormGame.I.gameObject.AddComponent<FarClarityValidation>();}
        readonly List<string> lines=new List<string>();string folder;int errors;StormGame g;
        void Log(string m,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception){errors++;lines.Add(m+" "+stack);}}
        void Note(string value){lines.Add(value);Debug.Log(value);}
        void Check(bool condition,string message){if(!condition)errors++;Note("CLARITY_CHECK_"+(condition?"PASS ":"FAIL ")+message);}
        IEnumerator CheckQualitySwitch()
        {
            bool originalAdaptive=UltraRender.Adaptive;bool original=UltraRender.Extreme;
            UltraRender.SetAdaptive(false,false); // deterministic sizes for the tier-cap assertions
            foreach(bool extreme in new[]{false,true,false,original})
            {
                UltraRender.SetExtreme(extreme,false);yield return null;Render();
                Vector2Int size=g.cam.GetComponent<UltraRender>().RenderSize;
                Check(size==(extreme?new Vector2Int(3840,2160):new Vector2Int(2560,1440)),"quality switch internal size "+size);
                Check(g.cam.targetTexture.IsCreated()&&g.cam.targetTexture.antiAliasing==1,"valid non-MSAA temporal render target");
                Check(RenderSettings.sun.shadowCustomResolution==4096,"sun shadow map resolution 4096 on "+UltraRender.QualityName);
                Check(Mathf.Approximately(QualitySettings.lodBias,extreme?1.6f:1.25f),"live sun quality switch bias "+QualitySettings.lodBias);
            }
            UltraRender.SetAdaptive(originalAdaptive,false);
            for(int variant=0;variant<6;variant++)
            {
                var model=Architecture.Build(variant);Bounds near=model.near[4].bounds,far=model.far[4].bounds;
                Check(Vector3.Distance(near.min,far.min)<.35f&&Vector3.Distance(near.max,far.max)<.35f,"roof silhouette variant "+variant);
                Check(model.far[2].vertexCount>0&&model.far[0].vertexCount>0,"distant chimney and open facade variant "+variant);
                var meshes=new HashSet<Mesh>();foreach(var mesh in model.near)if(mesh)meshes.Add(mesh);foreach(var mesh in model.medium)if(mesh)meshes.Add(mesh);foreach(var mesh in model.far)if(mesh)meshes.Add(mesh);foreach(var mesh in meshes)Destroy(mesh);
            }
            Check(QualitySettings.globalTextureMipmapLimit==0&&QualitySettings.anisotropicFiltering==AnisotropicFiltering.ForceEnable,"full texture resolution and anisotropic filtering");
        }
        void Render(){g.player.hurt=0;var cover=g.world.GetComponent<NearGroundCover>();if(cover&&cover.enabled)cover.Submit();g.cam.Render();}
        void Shot(string name)
        {
            Render();var old=RenderTexture.active;bool oldSrgb=GL.sRGBWrite;
            var output=RenderTexture.GetTemporary(Screen.width,Screen.height,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            // Match the native display resolve and encode linear scene colour for a PNG viewer.
            GL.sRGBWrite=true;Graphics.Blit(g.cam.targetTexture,output);GL.sRGBWrite=oldSrgb;RenderTexture.active=output;
            var tex=new Texture2D(output.width,output.height,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,tex.width,tex.height),0,0);tex.Apply();File.WriteAllBytes(Path.Combine(folder,name+".png"),tex.EncodeToPNG());Destroy(tex);RenderTexture.active=old;RenderTexture.ReleaseTemporary(output);
        }
        IEnumerator Benchmark(string name,Vector3 position,Vector3 look,float fov)
        {
            g.cam.transform.SetPositionAndRotation(position,Quaternion.LookRotation(look-position));g.cam.fieldOfView=fov;g.world.UpdateSectors(position,true);
            float warm=Time.realtimeSinceStartup;while(Time.realtimeSinceStartup-warm<2){Render();yield return null;}
            Note("CLARITY_BENCH_BEGIN "+name+" time="+DateTime.Now.ToString("O")+" gpu="+SystemInfo.graphicsDeviceName+" memoryMB="+SystemInfo.graphicsMemorySize+" output="+Screen.width+"x"+Screen.height+" internal="+g.cam.GetComponent<UltraRender>().RenderSize+" actors="+g.actors.Count);
            float start=Time.realtimeSinceStartup;int frames=0;double cpu=0,gpu=0;int samples=0;var timing=new FrameTiming[1];
            while(Time.realtimeSinceStartup-start<10){Render();frames++;FrameTimingManager.CaptureFrameTimings();if(FrameTimingManager.GetLatestTimings(1,timing)>0&&timing[0].gpuFrameTime>0){cpu+=timing[0].cpuFrameTime;gpu+=timing[0].gpuFrameTime;samples++;}yield return null;}
            Note("CLARITY_BENCH_END "+name+" time="+DateTime.Now.ToString("O")+" fps="+(frames/(Time.realtimeSinceStartup-start)).ToString("F1")+" cpuMs="+(cpu/Math.Max(1,samples)).ToString("F2")+" gpuMs="+(gpu/Math.Max(1,samples)).ToString("F2")+" timingSamples="+samples);
            Shot(name);
        }
        IEnumerator Start()
        {
            folder=Path.GetFullPath("Validation/FarClarity");Directory.CreateDirectory(folder);Application.logMessageReceived+=Log;yield return null;
            g=StormGame.I;g.StartMatch(false,81730);g.enabled=false;g.flight.enabled=false;g.flight.staging=false;g.flight.clock=91;g.flight.aircraft.gameObject.SetActive(false);g.state=MatchState.Playing;
            // The benchmark submits exactly one scene render per measured frame.
            g.cam.enabled=false;
            var p=g.player;p.enabled=false;p.deployment=DeploymentStage.Landed;p.health=100000;p.armor=0;p.SetPerspective(false);p.HideHeldWeapons();
            int index=0;foreach(var actor in g.actors)if(actor is BotAgent bot){var spawn=g.world.lootAnchors[(index++*7)%g.world.lootAnchors.Count];bot.deployment=DeploymentStage.Landed;bot.Teleport(spawn.entry);bot.health=100000;}
            Screen.SetResolution(2560,1440,false);QualitySettings.vSyncCount=0;Application.targetFrameRate=-1;yield return null;
            var anchor=g.world.lootAnchors.Find(a=>a.groundFloor);p.Teleport(anchor.entry);Vector3 town=g.world.buildingPositions[0];
            yield return Benchmark("01-street",anchor.entry+new Vector3(18,2,-25),anchor.inside+Vector3.up*2,78);
            Vector3 panorama=town+new Vector3(-380,0,-520);panorama.y=IslandWorld.Height(panorama.x,panorama.z)+85;p.Teleport(panorama);yield return Benchmark("02-distance",panorama,town+Vector3.up*8,78);
            yield return Benchmark("03-scope-distance",panorama,town+Vector3.up*8,28);
            yield return CheckQualitySwitch();
            Note("CLARITY_TEST_"+(errors==0?"PASS":"FAIL")+" errors="+errors);File.WriteAllLines(Path.Combine(folder,"results.txt"),lines);Application.logMessageReceived-=Log;Application.Quit(errors==0?0:1);
        }
    }
}
