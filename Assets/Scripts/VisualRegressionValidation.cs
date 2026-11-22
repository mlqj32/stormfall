using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace Stormfall
{
    // Opt-in rendered regression: assets, camera cuts, history resets and reference image sequences.
    public sealed class VisualRegressionValidation : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach(){if(Array.Exists(Environment.GetCommandLineArgs(),s=>s=="-storm-visual-test"))StormGame.I.gameObject.AddComponent<VisualRegressionValidation>();}
        StormGame g;VisualPipeline pipeline;string folder;int failures,errors,checks;readonly List<string> lines=new List<string>();
        void Log(string text,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception){errors++;lines.Add(text+" "+stack);}}
        void Check(bool condition,string name){checks++;if(!condition)failures++;string text="VISUAL_CHECK_"+(condition?"PASS ":"FAIL ")+name;lines.Add(text);Debug.Log(text);}
        void Render(){g.player.hurt=0;var cover=g.world.GetComponent<NearGroundCover>();if(cover&&cover.enabled)cover.Submit();if(!g.cam.GetComponent<UltraRender>().enabled)pipeline.PrepareFrame(g.cam.targetTexture.width,g.cam.targetTexture.height);g.cam.Render();}
        void Shot(string name,int width=1280,int height=720)
        {
            var prior=RenderTexture.active;bool srgb=GL.sRGBWrite;var output=RenderTexture.GetTemporary(width,height,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            GL.sRGBWrite=true;Graphics.Blit(g.cam.targetTexture,output);GL.sRGBWrite=srgb;RenderTexture.active=output;
            var texture=new Texture2D(width,height,TextureFormat.RGB24,false);texture.ReadPixels(new Rect(0,0,width,height),0,0);texture.Apply();File.WriteAllBytes(Path.Combine(folder,name+".png"),texture.EncodeToPNG());Destroy(texture);RenderTexture.active=prior;RenderTexture.ReleaseTemporary(output);
        }
        IEnumerator Frames(int count){for(int i=0;i<count;i++){Render();yield return null;}}
        IEnumerator View(string name,Vector3 position,Vector3 target,float fov=65)
        {g.player.Teleport(position);g.cam.transform.SetPositionAndRotation(position,Quaternion.LookRotation(target-position));g.cam.fieldOfView=fov;g.world.UpdateSectors(position,true);yield return Frames(14);Shot(name,1920,1080);}
        GameObject Cube(string name,Transform parent,Vector3 position,Vector3 scale,Color color)
        {
            var obj=GameObject.CreatePrimitive(PrimitiveType.Cube);obj.name=name;obj.layer=30;obj.transform.SetParent(parent,false);obj.transform.position=position;obj.transform.localScale=scale;Destroy(obj.GetComponent<Collider>());
            var renderer=obj.GetComponent<MeshRenderer>();renderer.sharedMaterial=new Material(Shader.Find("Unlit/Color")){color=color};renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.motionVectorGenerationMode=MotionVectorGenerationMode.Object;return obj;
        }
        RenderTexture Target(int width,int height,int samples=1)
        {var texture=new RenderTexture(width,height,24,RenderTextureFormat.ARGBHalf){antiAliasing=samples,filterMode=FilterMode.Bilinear};texture.Create();g.cam.targetTexture=texture;g.cam.allowMSAA=samples>1;return texture;}
        void Release(RenderTexture texture){g.cam.targetTexture=null;texture.Release();Destroy(texture);}
        IEnumerator TemporalFixture()
        {
            g.world.enabled=false;g.world.GetComponent<NearGroundCover>().enabled=false;g.cam.GetComponent<UltraRender>().enabled=false;
            pipeline.Layer.volumeLayer=0;g.cam.cullingMask=1<<30;g.cam.clearFlags=CameraClearFlags.SolidColor;g.cam.backgroundColor=Color.black;g.cam.fieldOfView=55;
            var fixture=new GameObject("Temporal validation fixture");var grid=new GameObject("Subpixel diagonals");grid.transform.SetParent(fixture.transform);
            for(int i=0;i<95;i++)
            {var line=Cube("Thin feature",grid.transform,new Vector3(-6+i*.128f,1000,8),new Vector3(.0045f+(i%4)*.002f,9,.015f),Color.white);line.transform.rotation=Quaternion.Euler(0,0,i%3==0?21:-13);}
            var sampleIndices=new HashSet<int>();
            foreach(string mode in new[]{"none","none-clear","none-extreme","taa-native","taa-clear","taa-extreme","reference"})
            {
                float factor=mode=="reference"?2:mode.EndsWith("extreme")?1.5f:mode.EndsWith("clear")?4f/3:1;var texture=Target(Mathf.RoundToInt(1280*factor),Mathf.RoundToInt(720*factor),mode=="reference"?4:1);pipeline.SetTemporal(mode.StartsWith("taa"));
                for(int frame=-16;frame<16;frame++)
                {
                    g.cam.transform.SetPositionAndRotation(new Vector3(frame*.0035f,1000,0),Quaternion.identity);Render();
                    if(mode.StartsWith("taa"))sampleIndices.Add(pipeline.Layer.temporalAntialiasing.sampleIndex);
                    if(frame>=0)Shot(mode+"-"+frame.ToString("D2"));yield return null;
                }
                Release(texture);
            }
            Check(sampleIndices.Count>=7,"official TAA executes a changing sample sequence");
            grid.SetActive(false);var target=Target(1280,720);g.cam.transform.SetPositionAndRotation(new Vector3(0,1000,0),Quaternion.identity);pipeline.SetTemporal(true);
            var moving=Cube("Moving occluder",fixture.transform,new Vector3(-1.2f,1000,6),new Vector3(.65f,1.8f,.2f),Color.white);
            yield return Frames(16);Shot("ghost-before");moving.transform.position=new Vector3(1.2f,1000,6);Render();Shot("ghost-after");yield return null;
            pipeline.SetTemporal(false);Render();Shot("ghost-reference");yield return null;
            pipeline.SetTemporal(true);yield return Frames(12);int resets=pipeline.HistoryResets;g.cam.transform.rotation=Quaternion.Euler(0,120,0);Render();Shot("camera-cut");
            Check(pipeline.HistoryResets>resets&&pipeline.LastReset=="camera cut","abrupt turn invalidates old image history");yield return null;
            resets=pipeline.HistoryResets;g.cam.fieldOfView=28;Render();Check(pipeline.HistoryResets>resets&&pipeline.LastReset=="field of view","zoom invalidates old image history");yield return null;
            resets=pipeline.HistoryResets;g.player.SetPerspective(true);Render();Check(pipeline.HistoryResets>resets,"first/third person switch invalidates history");yield return null;
            g.player.owned[2]=true;g.player.SwitchWeapon(2);g.player.aiming=true;resets=pipeline.HistoryResets;Render();Check(g.player.IsScoped&&pipeline.HistoryResets>resets,"scope activation invalidates history");g.player.HideHeldWeapons();yield return null;
            resets=pipeline.HistoryResets;Release(target);target=Target(1600,900);Render();Check(pipeline.HistoryResets>resets&&pipeline.LastReset=="resize","render target resize invalidates history");yield return null;
            resets=pipeline.HistoryResets;g.cam.transform.position+=Vector3.right*100;Render();Check(pipeline.HistoryResets>resets&&pipeline.LastReset=="teleport","teleport invalidates history");
            Release(target);Destroy(fixture);
        }
        IEnumerator Start()
        {
            folder=Path.GetFullPath("Validation/VisualOverhaul");Directory.CreateDirectory(folder);Application.logMessageReceived+=Log;yield return null;
            g=StormGame.I;g.StartMatch(false,81730);g.enabled=false;g.flight.enabled=false;g.flight.staging=false;g.flight.clock=91;g.flight.aircraft.gameObject.SetActive(false);g.state=MatchState.Playing;g.cam.enabled=false;pipeline=g.cam.GetComponent<VisualPipeline>();
            var p=g.player;p.enabled=false;p.deployment=DeploymentStage.Landed;p.health=100000;p.SetPerspective(false);p.HideHeldWeapons();foreach(var actor in g.actors)if(actor!=p)actor.gameObject.SetActive(false);
            Screen.SetResolution(1920,1080,false);QualitySettings.vSyncCount=0;Application.targetFrameRate=-1;yield return null;
            var library=VisualLibrary.I;Check(library&&library.surfaces.Length==12&&library.models.Length==7,"twelve scanned PBR surfaces and seven authored model sets");
            foreach(var s in library.surfaces)Check(s.color&&s.normal&&s.mask&&s.color.width>=2048,s.id+" has full albedo / normal / packed material maps");
            foreach(var m in library.models){Check(m.lods.Length==3&&m.lods[0].parts.Length>0,m.id+" has three geometry LODs");if(m.id.Contains("tree"))Check(m.impostor!=null&&m.impostor.material.mainTexture,m.id+" has baked multi-view canopy");}
            Check(pipeline.TemporalEnabled&&pipeline.Layer.temporalAntialiasing.IsSupported(),"official temporal AA enabled and supported");Check((g.cam.depthTextureMode&DepthTextureMode.MotionVectors)!=0,"camera supplies motion vectors");
            Check(RenderSettings.ambientMode==AmbientMode.Custom&&RenderSettings.customReflectionTexture,"authored diffuse daylight and HDR filtered reflections");
            var anchor=g.world.lootAnchors.Find(a=>a.groundFloor);Vector3 town=g.world.buildingPositions[0];
            yield return View("01-street",anchor.entry+new Vector3(12,1.7f,-18),anchor.inside+Vector3.up*2);
            yield return View("02-ground",anchor.entry+new Vector3(18,1.2f,-19),anchor.entry+new Vector3(21,0,-22),70);
            Vector3 tree=Vector3.zero;float nearest=float.MaxValue;foreach(var collider in FindObjectsByType<CapsuleCollider>(FindObjectsSortMode.None))if(collider.name=="Tree trunk collision"){float distance=(collider.transform.position-anchor.entry).sqrMagnitude;if(distance<nearest){tree=collider.transform.position;nearest=distance;}}
            if(nearest<float.MaxValue)yield return View("03-tree",tree+new Vector3(12,3,-13),tree+Vector3.up*5,58);
            Vector3 panorama=town+new Vector3(-380,0,-520);panorama.y=IslandWorld.Height(panorama.x,panorama.z)+85;
            yield return View("04-distance",panorama,town+Vector3.up*8,78);yield return View("05-scope-distance",panorama,town+Vector3.up*8,28);
            yield return TemporalFixture();
            string result="VISUAL_REGRESSION_"+(failures+errors==0?"PASS":"FAIL")+" checks="+checks+" failures="+failures+" errors="+errors;Debug.Log(result);lines.Add(result);File.WriteAllLines(Path.Combine(folder,"regression.txt"),lines);Application.logMessageReceived-=Log;Application.Quit(failures+errors==0?0:1);
        }
    }
}
