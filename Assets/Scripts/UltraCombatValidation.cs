using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace Stormfall
{
    public sealed class UltraCombatValidation : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach(){if(Array.Exists(Environment.GetCommandLineArgs(),s=>s=="-storm-ultra-test"))StormGame.I.gameObject.AddComponent<UltraCombatValidation>();}
        readonly List<string> results=new List<string>();int failures,errors;string folder;
        void Check(bool ok,string message){results.Add((ok?"PASS ":"FAIL ")+message);Debug.Log(results[results.Count-1]);if(!ok)failures++;}
        void Log(string message,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception){errors++;results.Add(message+" "+stack);}}
        IEnumerator Shot(string name){yield return new WaitForEndOfFrame();ScreenCapture.CaptureScreenshot(Path.Combine(folder,name+".png"));yield return null;}
        void Box(Transform parent,Vector3 center,Vector3 size){var box=new GameObject("Navigation wall");box.transform.SetParent(parent,false);box.transform.localPosition=center;box.AddComponent<BoxCollider>().size=size;}
        IEnumerator NavigationCase(BotAgent bot,int type,float angle)
        {
            var root=new GameObject("Navigation regression "+type);root.transform.SetPositionAndRotation(new Vector3(0,600,0),Quaternion.Euler(0,angle,0));Box(root.transform,new Vector3(0,-.1f,0),new Vector3(70,.2f,70));
            Vector3 start,goal;
            if(type==0){Box(root.transform,new Vector3(0,1.5f,0),new Vector3(.2f,3,12));start=new Vector3(-5,.1f,-4);goal=new Vector3(5,.1f,4);}
            else if(type==1){Box(root.transform,new Vector3(0,1.5f,0),new Vector3(.25f,3,10));Box(root.transform,new Vector3(3,1.5f,5),new Vector3(6,3,.25f));start=new Vector3(-3,.1f,0);goal=new Vector3(4,.1f,3);}
            else if(type==2){Box(root.transform,new Vector3(-3.6625f,1.5f,0),new Vector3(8.675f,3,.3f));Box(root.transform,new Vector3(5.1625f,1.5f,0),new Vector3(5.675f,3,.3f));start=new Vector3(0,.1f,-5);goal=new Vector3(0,.1f,5);}
            else{Box(root.transform,new Vector3(-4,1.5f,-1),new Vector3(.25f,3,10));Box(root.transform,new Vector3(4,1.5f,-1),new Vector3(.25f,3,10));Box(root.transform,new Vector3(0,1.5f,4),new Vector3(8,3,.25f));start=new Vector3(0,.1f,0);goal=new Vector3(0,.1f,9);}
            start=root.transform.TransformPoint(start);goal=root.transform.TransformPoint(goal);bot.Teleport(start);Physics.SyncTransforms();for(int i=0;i<5;i++)bot.motor.Move(Vector3.down*.05f);
            var route=new List<Vector3>();Navigator.Find(bot.transform.position,goal,route);Check(route.Count>0,"route exists type="+type+" rotation="+angle);
            bool edgesClear=true;Vector3 previous=bot.transform.position;foreach(var point in route){edgesClear&=Navigator.Clear(previous,point);previous=point;}Check(edgesClear,"capsule-safe route edges type="+type+" rotation="+angle);
            var replan=typeof(BotAgent).GetField("nextPath",BindingFlags.NonPublic|BindingFlags.Instance);replan.SetValue(bot,0f);
            // Each teleport starts a new fixture; committed paths from the previous fixture are invalid here.
            ((List<Vector3>)typeof(BotAgent).GetField("path",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(bot)).Clear();
            typeof(BotAgent).GetField("pathIndex",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(bot,0);
            int immobile=0;float traveled=0;
            for(int i=0;i<1600;i++)
            {
                Vector3 delta=goal-bot.transform.position;delta.y=0;if(delta.magnitude<.85f)break;
                Vector3 direction=bot.MoveTo(goal),old=bot.transform.position;
                if(direction.sqrMagnitude>.01f&&!Navigator.Clear(old,old+direction*.12f)){direction=Vector3.zero;replan.SetValue(bot,0f);}
                bot.motor.Move(direction*.08f+Vector3.down*.04f);Physics.SyncTransforms();float step=Vector3.Distance(old,bot.transform.position);traveled+=step;
                if(step<.005f)immobile++;else immobile=0;if(immobile>30){replan.SetValue(bot,0f);immobile=0;}
                if(i%60==0)yield return null;
            }
            Vector3 remaining=goal-bot.transform.position;remaining.y=0;Check(remaining.magnitude<.9f,"controller reaches goal type="+type+" rotation="+angle+" remaining="+remaining.magnitude.ToString("F2")+" walked="+traveled.ToString("F1"));
            root.SetActive(false);Destroy(root);yield return null;
        }
        IEnumerator Start()
        {
            folder=Path.GetFullPath("Validation/UltraCombat");Directory.CreateDirectory(folder);Application.logMessageReceived+=Log;
            yield return null;while(!UnityEngine.Rendering.SplashScreen.isFinished)yield return null;
            var g=StormGame.I;g.StartMatch(false,81730);g.enabled=false;g.flight.enabled=false;g.flight.staging=false;g.flight.clock=91;g.flight.aircraft.gameObject.SetActive(false);
            foreach(var a in g.actors)if(a is BotAgent b)b.enabled=false;
            var p=g.player;var anchor=g.world.lootAnchors.Find(a=>a.groundFloor);p.deployment=DeploymentStage.Landed;g.state=MatchState.Playing;g.bannerTime=0;p.Teleport(anchor.entry-((anchor.inside-anchor.entry).normalized*24));p.yaw=Quaternion.LookRotation(anchor.inside-p.transform.position).eulerAngles.y;p.pitch=3;p.SetPerspective(true);g.world.UpdateSectors(p.transform.position,true);
            Screen.SetResolution(1920,1080,false);yield return new WaitForSeconds(1);
            p.owned[2]=true;p.magazines[2]=10;p.SwitchWeapon(2);p.AcquireOptic(Optic.X4);yield return new WaitForSeconds(.3f);yield return Shot("01-ultra-third-person");
            p.aimPreview=true;yield return new WaitForSeconds(.6f);
            Check(p.IsScoped&&p.thirdPerson,"scope active without overwriting third-person preference");
            Check(Vector3.Distance(g.cam.transform.position,p.transform.position+Vector3.up*(p.motor.height-.14f))<.05f,"scope uses eye camera instead of shoulder camera");
            int visible=0;foreach(var r in p.visual.GetComponentsInChildren<Renderer>())if(r.enabled&&r.gameObject.activeInHierarchy&&r.shadowCastingMode!=UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly)visible++;
            Check(visible==0,"scope excludes entire own body and third-person gun surfaces while retaining shadows");Check(g.cam.fieldOfView<29,"scope reaches 28-degree optical FOV");yield return Shot("02-ultra-scope");
            p.aimPreview=false;yield return new WaitForSeconds(.4f);Check(p.thirdPerson&&!p.IsScoped&&Vector3.Distance(g.cam.transform.position,p.transform.position)>2,"release restores third person");
            p.SetPerspective(false);p.aimPreview=true;yield return new WaitForSeconds(.3f);Check(p.IsScoped,"scope also works from first person");p.aimPreview=false;yield return new WaitForSeconds(.2f);Check(!p.thirdPerson,"release preserves first-person preference");p.SetPerspective(true);
            var ultra=g.cam.GetComponent<UltraRender>();Check(ultra.RenderSize.x>=1920&&ultra.RenderSize.y>=1080&&ultra.RenderSize.x<=2880&&ultra.RenderSize.y<=1620,"1080p output keeps native clarity up to optional supersampling cap 2880x1620, got "+ultra.RenderSize);Check(g.cam.targetTexture&&g.cam.targetTexture.antiAliasing==1,"non-MSAA temporal target (TAA handles smoothing)");Check(QualitySettings.globalTextureMipmapLimit==0&&QualitySettings.anisotropicFiltering==AnisotropicFiltering.ForceEnable,"full textures and anisotropic filtering");
            p.enabled=false;p.owned[2]=false;p.gun.gameObject.SetActive(false);p.velocity=Vector3.zero;p.CharacterRig.Ground(0,0);
            Quaternion idle=p.leftLeg.localRotation;p.velocity=p.transform.forward*5.5f;for(int i=0;i<30;i++)p.CharacterRig.Ground(5.5f,1f/60);Check(Quaternion.Angle(idle,p.leftLeg.localRotation)>5,"walking animates legs");
            Quaternion running=p.leftLeg.localRotation;p.velocity=Vector3.zero;p.CharacterRig.Ground(0,1f/60);Check(Quaternion.Angle(running,p.leftLeg.localRotation)<15,"stopping blends instead of snapping to bind pose");
            var animator=p.visual.GetComponentInChildren<Animator>();var hips=animator.GetBoneTransform(HumanBodyBones.Hips);p.CharacterRig.Ground(0,0);float before=hips.localPosition.y;p.crouching=true;p.CharacterRig.Ground(0,1f/60);Check(before-hips.localPosition.y>0&&before-hips.localPosition.y<.1f,"crouch transitions gradually");p.crouching=false;
            p.velocity=p.transform.right*5.5f;for(int i=0;i<30;i++)p.CharacterRig.Ground(5.5f,1f/60);Check(Mathf.Abs(Mathf.DeltaAngle(0,p.leftLeg.localEulerAngles.z))>3,"strafe uses lateral leg motion");
            p.Teleport(new Vector3(100,600,100));var bot=(BotAgent)g.actors[1];bot.deployment=DeploymentStage.Landed;bot.motor.enabled=true;
            for(int type=0;type<4;type++){yield return NavigationCase(bot,type,0);yield return NavigationCase(bot,type,37);}
            p.Teleport(anchor.entry);p.yaw=Quaternion.LookRotation(anchor.inside-anchor.entry).eulerAngles.y;p.pitch=8;p.enabled=true;p.owned[2]=true;p.SwitchWeapon(2);p.AcquireOptic(Optic.X4);g.world.UpdateSectors(p.transform.position,true);
            int index=0;foreach(var a in g.actors)if(a is BotAgent actor){var spawn=g.world.lootAnchors[(index++*7)%g.world.lootAnchors.Count];actor.deployment=DeploymentStage.Landed;actor.Teleport(spawn.entry);actor.enabled=true;}
            yield return new WaitForSeconds(2);Debug.Log("ULTRA_BENCHMARK_BEGIN gpu="+SystemInfo.graphicsDeviceName+" internal="+ultra.RenderSize);
            float began=Time.realtimeSinceStartup;int frames=0,searches=Navigator.SearchCount;double navMs=Navigator.SearchMilliseconds,cpuMs=0,gpuMs=0;var timings=new FrameTiming[1];int samples=0;
            while(Time.realtimeSinceStartup-began<20){frames++;FrameTimingManager.CaptureFrameTimings();if(FrameTimingManager.GetLatestTimings(1,timings)>0){cpuMs+=timings[0].cpuFrameTime;gpuMs+=timings[0].gpuFrameTime;samples++;}yield return null;}
            string perf="ULTRA_BENCHMARK fps="+(frames/(Time.realtimeSinceStartup-began)).ToString("F1")+" actors="+g.actors.Count+" output="+Screen.width+"x"+Screen.height+" internal="+ultra.RenderSize+" navMsPerFrame="+((Navigator.SearchMilliseconds-navMs)/frames).ToString("F2")+" searches="+(Navigator.SearchCount-searches)+" cpuMs="+(cpuMs/Math.Max(1,samples)).ToString("F2")+" gpuMs="+(gpuMs/Math.Max(1,samples)).ToString("F2");results.Add(perf);Debug.Log(perf);
            yield return Shot("03-ultra-live-battle");
            string summary="ULTRA_TEST_"+(failures==0&&errors==0?"PASS":"FAIL")+" checks="+results.Count+" failures="+failures+" errors="+errors;results.Add(summary);File.WriteAllLines(Path.Combine(folder,"results.txt"),results);Debug.Log(summary);Application.logMessageReceived-=Log;Application.Quit(failures==0&&errors==0?0:1);
        }
    }
}
