using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace Stormfall
{
    // Opt-in rendered regression: verify the actual shadow, not only renderer flags.
    public sealed class FirstPersonShadowValidation : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach(){if(Array.Exists(Environment.GetCommandLineArgs(),s=>s=="-storm-shadow-test"))StormGame.I.gameObject.AddComponent<FirstPersonShadowValidation>();}
        readonly List<string> results=new List<string>();int failures,errors;string folder;
        void Check(bool ok,string message){string line=(ok?"PASS ":"FAIL ")+message;results.Add(line);Debug.Log(line);if(!ok)failures++;}
        void Log(string message,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception){errors++;results.Add(message+" "+stack);}}
        IEnumerator Shot(string name)
        {
            yield return null;var cam=StormGame.I.cam;cam.Render();
            var previous=RenderTexture.active;RenderTexture.active=cam.targetTexture;
            var pixels=new Texture2D(cam.targetTexture.width,cam.targetTexture.height,TextureFormat.RGB24,false);
            pixels.ReadPixels(new Rect(0,0,pixels.width,pixels.height),0,0);pixels.Apply();File.WriteAllBytes(Path.Combine(folder,name+".png"),pixels.EncodeToPNG());Destroy(pixels);RenderTexture.active=previous;
        }
        bool WorldMode(PlayerAgent p,ShadowCastingMode mode)
        {int count=0;foreach(var r in p.visual.GetComponentsInChildren<Renderer>())if(r.gameObject.activeInHierarchy){count++;if(!r.enabled||r.shadowCastingMode!=mode)return false;}return count>0;}
        Color32[] ReadScene(Camera cam)
        {
            cam.Render();var small=RenderTexture.GetTemporary(512,288,0,RenderTextureFormat.ARGB32);Graphics.Blit(cam.targetTexture,small);
            var previous=RenderTexture.active;RenderTexture.active=small;var pixels=new Texture2D(512,288,TextureFormat.RGBA32,false);pixels.ReadPixels(new Rect(0,0,512,288),0,0);pixels.Apply();
            var data=pixels.GetPixels32();Destroy(pixels);RenderTexture.active=previous;RenderTexture.ReleaseTemporary(small);return data;
        }
        IEnumerator Start()
        {
            folder=Path.GetFullPath("Validation/FirstPersonShadow");Directory.CreateDirectory(folder);Application.logMessageReceived+=Log;
            yield return null;if(!Application.isBatchMode)while(!SplashScreen.isFinished)yield return null;
            var g=StormGame.I;g.StartMatch(false,81730);g.enabled=false;g.flight.enabled=false;g.flight.staging=false;g.flight.clock=91;g.flight.aircraft.gameObject.SetActive(false);
            foreach(var actor in g.actors)if(actor!=g.player)actor.gameObject.SetActive(false);
            foreach(var light in FindObjectsByType<Light>(FindObjectsSortMode.None))light.enabled=false;
            var sun=new GameObject("Shadow regression sun").AddComponent<Light>();sun.type=LightType.Directional;sun.intensity=1.35f;sun.shadows=LightShadows.Soft;sun.shadowStrength=1;sun.transform.rotation=Quaternion.Euler(48,-25,0);
            RenderSettings.sun=sun;RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.4f,.4f,.4f);RenderSettings.fog=false;
            var ground=GameObject.CreatePrimitive(PrimitiveType.Cube);ground.name="Shadow receiver";ground.transform.position=new Vector3(0,599.9f,0);ground.transform.localScale=new Vector3(60,.2f,60);
            var material=new Material(Shader.Find("Standard"));material.color=new Color(.65f,.65f,.65f);material.SetFloat("_Glossiness",0);ground.GetComponent<Renderer>().sharedMaterial=material;
            var p=g.player;p.deployment=DeploymentStage.Landed;g.state=MatchState.Playing;g.bannerTime=0;p.Teleport(new Vector3(0,600.05f,0));p.yaw=0;p.pitch=65;p.owned[0]=true;p.magazines[0]=30;p.SwitchWeapon(0);p.SetPerspective(false);
            Screen.SetResolution(1920,1080,false);yield return new WaitForSeconds(1);
            Check(WorldMode(p,ShadowCastingMode.ShadowsOnly),"first person keeps complete world actor shadow without visible body surfaces");
            Check(p.gun.gameObject.activeInHierarchy,"held world weapon remains in shadow");
            bool offscreen=true;foreach(var r in p.visual.GetComponentsInChildren<SkinnedMeshRenderer>())offscreen&=r.updateWhenOffscreen;Check(offscreen,"local skin continues updating outside camera view");
            yield return Shot("01-first-person-full-shadow");
            p.enabled=false;yield return null;var withBody=ReadScene(g.cam);
            var body=p.visual.GetComponentsInChildren<SkinnedMeshRenderer>();foreach(var r in body)r.enabled=false;
            yield return null;var withoutBody=ReadScene(g.cam);int shadowPixels=0;
            for(int i=0;i<withBody.Length;i++)if(withoutBody[i].r-withBody[i].r>12&&withoutBody[i].g-withBody[i].g>12&&withoutBody[i].b-withBody[i].b>12)shadowPixels++;
            Check(shadowPixels>300,"body adds a real ground shadow beyond gun-only silhouette; pixels="+shadowPixels);
            foreach(var r in body)r.enabled=true;p.enabled=true;
            for(int slot=0;slot<4;slot++)
            {
                p.owned[slot]=true;p.SwitchWeapon(slot);yield return null;
                Check(WorldMode(p,ShadowCastingMode.ShadowsOnly),"weapon switch retains full shadow, slot="+slot);
                bool noViewShadows=true;int viewParts=0;foreach(var r in g.cam.GetComponentsInChildren<Renderer>(true)){viewParts++;noViewShadows&=r.shadowCastingMode==ShadowCastingMode.Off;}
                Check(viewParts>0&&noViewShadows,"camera weapon and hands never cast duplicate shadows, slot="+slot);
            }
            p.SwitchWeapon(0);p.SetPerspective(true);yield return new WaitForSeconds(.3f);Check(WorldMode(p,ShadowCastingMode.On),"third person restores body and gun surfaces");yield return Shot("02-third-person-reference");
            p.SetPerspective(false);p.handsSelected=true;yield return new WaitForSeconds(.3f);Check(!p.gun.gameObject.activeSelf&&WorldMode(p,ShadowCastingMode.ShadowsOnly),"unarmed first person retains body shadow without gun");yield return Shot("03-unarmed-shadow");
            p.SwitchWeapon(2);p.AcquireOptic(Optic.X4);p.aimPreview=true;p.pitch=0;yield return new WaitForSeconds(.5f);Check(p.IsScoped&&WorldMode(p,ShadowCastingMode.ShadowsOnly),"scope retains shadows and excludes own body and weapon surfaces");Check(g.cam.fieldOfView<29,"scope optical field of view preserved");yield return Shot("04-scope");
            p.aimPreview=false;p.SwitchWeapon(0);p.pitch=65;yield return new WaitForSeconds(.3f);
            p.enabled=false;p.crouching=true;p.motor.height=1.15f;p.motor.center=Vector3.up*.575f;for(int i=0;i<30;i++)p.CharacterRig.Ground(0,1f/60);
            typeof(PlayerAgent).GetMethod("LateUpdate",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(p,null);
            Check(WorldMode(p,ShadowCastingMode.ShadowsOnly),"crouching retains animated world shadow");yield return Shot("05-crouched-shadow");
            p.crouching=false;p.motor.height=1.8f;p.motor.center=Vector3.up*.9f;p.enabled=true;
            for(int i=0;i<12;i++){p.SetPerspective(i%2==0);p.pitch=i%3==0?82:i%3==1?-82:0;yield return null;Check(WorldMode(p,p.thirdPerson?ShadowCastingMode.On:ShadowCastingMode.ShadowsOnly),"rapid perspective and pitch change="+i);}
            string summary="SHADOW_TEST_"+(failures==0&&errors==0?"PASS":"FAIL")+" checks="+results.Count+" failures="+failures+" errors="+errors;results.Add(summary);File.WriteAllLines(Path.Combine(folder,"results.txt"),results);Debug.Log(summary);Application.logMessageReceived-=Log;Application.Quit(failures==0&&errors==0?0:1);
        }
    }
}
