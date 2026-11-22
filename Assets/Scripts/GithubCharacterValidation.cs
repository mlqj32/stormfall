using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace Stormfall
{
    public sealed class GithubCharacterValidation : MonoBehaviour
    {
        StormGame g;Camera camera;bool graphics;int failed,errors;readonly List<string> rows=new List<string>();Combatant[] subjects;
        const string Folder="Validation/GithubCharacters/Runtime";
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach(){if(Array.Exists(Environment.GetCommandLineArgs(),s=>s=="-storm-github-characters-test")){StormGame.I.world.enabled=false;StormGame.I.world.GetComponent<NearGroundCover>().enabled=false;StormGame.I.gameObject.AddComponent<GithubCharacterValidation>();}}
        void Check(bool ok,string label){var text=(ok?"PASS ":"FAIL ")+label;rows.Add(text);Debug.Log(text);if(!ok)failed++;}
        void Log(string text,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception){errors++;rows.Add(text+" "+stack);}}
        Transform Bone(Combatant a,HumanBodyBones id)=>a.visual.GetComponent<Animator>().GetBoneTransform(id);
        IEnumerator Start()
        {
            Directory.CreateDirectory(Folder);Application.logMessageReceived+=Log;yield return null;
            var test=Run();while(true){object next;try{if(!test.MoveNext())break;next=test.Current;}catch(Exception e){Debug.LogException(e);break;}yield return next;}
            string summary="GITHUB_CHARACTERS_"+(failed+errors==0?"PASS":"FAIL")+" checks="+rows.Count+" failures="+failed+" errors="+errors;rows.Add(summary);File.WriteAllLines(Folder+"/results.txt",rows);Debug.Log(summary);Application.logMessageReceived-=Log;Application.Quit(failed+errors==0?0:1);
        }
        IEnumerator Run()
        {
            graphics=SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null;if(graphics)Time.captureFramerate=60;
            g=StormGame.I;g.StartMatch(false,70431);g.enabled=false;g.flight.enabled=false;g.flight.aircraft.gameObject.SetActive(false);g.state=MatchState.Playing;g.player.SetPerspective(true);g.cam.enabled=false;g.world.gameObject.SetActive(false);g.GetComponent<StormHUD>().enabled=false;
            foreach(var a in g.actors){a.enabled=false;a.gameObject.SetActive(false);}subjects=new Combatant[7];
            var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);floor.transform.position=new Vector3(6,599.85f,0);floor.transform.localScale=new Vector3(30,.3f,12);floor.GetComponent<Renderer>().material=new Material(Shader.Find("Standard")){color=new Color(.24f,.26f,.29f)};
            for(int i=0;i<7;i++)
            {
                var a=subjects[i]=g.actors[i];a.gameObject.SetActive(true);a.deployment=DeploymentStage.Landed;a.Teleport(new Vector3(i*2.1f,600.03f,0));a.transform.rotation=Quaternion.identity;a.gun.gameObject.SetActive(false);Physics.SyncTransforms();a.motor.Move(Vector3.down*.06f);
                a.CharacterRig.Ground(0,.016f);Check(a.CharacterRig.UsesAuthoredLocomotion,"authored graph retargeted to roster slot "+i);
                float height=a.head.position.y-a.transform.position.y;Check(height>1.3f&&height<1.9f,"head height and hitbox scale "+i+" height="+height);
                bool valid=true;foreach(var r in a.visual.GetComponentsInChildren<SkinnedMeshRenderer>()){r.updateWhenOffscreen=true;valid&=r.sharedMesh&&r.sharedMesh.vertexCount>0;foreach(var m in r.sharedMaterials)valid&=m&&m.mainTexture;}
                Check(valid,"complete skinned geometry and textured materials "+i);
                var sampler=a.visual.GetComponent<AuthoredLocomotion>();sampler.ResetPose();var thigh=Bone(a,HumanBodyBones.LeftUpperLeg);var bind=thigh.localRotation;float authoredMotion=0;
                for(int sample=0;sample<30;sample++){sampler.ResetPose();sampler.Blend(5.5f,5.5f,1,1f/30);authoredMotion=Mathf.Max(authoredMotion,Quaternion.Angle(bind,thigh.localRotation));}
                Check(authoredMotion>8,"direct clip sampling moves thigh without procedural gait "+i+" degrees="+authoredMotion);a.CharacterRig.Ground(0,.016f);
            }
            Check(Bone(subjects[0],HumanBodyBones.Hips).name=="Hips","replacement player has imported HuTao skeleton");
            RenderSettings.fog=false;RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.62f,.62f,.65f);
            var sun=new GameObject("Character QA key").AddComponent<Light>();sun.type=LightType.Directional;sun.intensity=.85f;sun.transform.rotation=Quaternion.Euler(35,-25,0);
            camera=new GameObject("Character QA camera").AddComponent<Camera>();camera.enabled=false;camera.backgroundColor=new Color(.11f,.14f,.19f);camera.clearFlags=CameraClearFlags.SolidColor;camera.nearClipPlane=.05f;camera.farClipPlane=50;camera.fieldOfView=30;
            camera.transform.SetPositionAndRotation(new Vector3(1.05f,601.15f,5.9f),Quaternion.LookRotation(new Vector3(1.05f,600.9f,0)-new Vector3(1.05f,601.15f,5.9f)));
            g.cam.transform.SetPositionAndRotation(camera.transform.position,camera.transform.rotation);g.cam.fieldOfView=camera.fieldOfView;
            yield return null;yield return Shot("01-imported-models-idle");
            foreach(var a in subjects)
            {
                var original=a.transform.position;var knee=Bone(a,HumanBodyBones.LeftLowerLeg);var initial=knee.localRotation;float motion=0;
                for(int f=0;f<90;f++){a.velocity=Vector3.forward*8.6f;a.CharacterRig.Ground(8.6f,1f/60);motion=Mathf.Max(motion,Quaternion.Angle(initial,knee.localRotation));if(graphics)yield return null;}
                Check(motion>12,"run clip produces articulated knee motion "+a.FemaleModelIndex+" degrees="+motion);
                Check((original-a.transform.position).sqrMagnitude<.000001f,"retargeted root motion never moves controller "+a.FemaleModelIndex);
                Check(Vector3.Distance(Bone(a,HumanBodyBones.LeftUpperLeg).position,knee.position)>.2f,"leg remains connected "+a.FemaleModelIndex);
                for(int f=0;f<60;f++){a.velocity=Vector3.zero;a.CharacterRig.Ground(0,1f/60);if(graphics)yield return null;}
                Check(Mathf.Abs(a.head.position.y-original.y-1.6f)<.35f,"stopping restores standing stature "+a.FemaleModelIndex);
            }
            for(int f=0;f<35;f++){foreach(var a in subjects){a.velocity=Vector3.forward*5.5f;a.CharacterRig.Ground(5.5f,1f/60);}if(graphics)yield return null;}yield return Shot("02-imported-models-walk");
            for(int f=0;f<30;f++){foreach(var a in subjects){a.velocity=Vector3.forward*8.6f;a.CharacterRig.Ground(8.6f,1f/60);}if(graphics)yield return null;}yield return Shot("03-imported-models-run");
            var p=g.player;p.owned[0]=true;p.magazines[0]=30;p.SwitchWeapon(0);p.gun.gameObject.SetActive(true);p.velocity=Vector3.zero;
            for(int f=0;f<60;f++){p.CharacterRig.Ground(0,1f/60);if(graphics)yield return null;}
            float grip=Vector3.Distance(Bone(p,HumanBodyBones.RightHand).position,p.gun.TransformPoint(new Vector3(0,-.17f,-.11f)));Check(grip<.08f,"authored base pose retains right-hand weapon IK: "+grip);
            foreach(var a in subjects)if(a is BotAgent bot){bot.AcquireWeapon(0,30,90);bot.gun.gameObject.SetActive(true);bot.velocity=Vector3.zero;for(int f=0;f<60;f++){bot.CharacterRig.Ground(0,1f/60);if(graphics)yield return null;}float error=Vector3.Distance(Bone(bot,HumanBodyBones.RightHand).position,bot.gun.TransformPoint(new Vector3(0,-.17f,-.11f)));Check(error<.08f,"retargeted AI maintains right-hand weapon grip "+a.FemaleModelIndex+" error="+error);}
            yield return Shot("04-player-weapon-ik");
            p.TrySetStance(PlayerStance.Crouching);for(int f=0;f<60;f++){p.CharacterRig.Ground(0,1f/60);if(graphics)yield return null;}Check(p.head.position.y-p.transform.position.y<1.35f,"crouch overrides authored standing pose");yield return Shot("05-crouch");
            p.TrySetStance(PlayerStance.Prone);for(int f=0;f<60;f++){p.CharacterRig.Ground(0,1f/60);if(graphics)yield return null;}Check(p.head.position.y-p.transform.position.y<.8f,"prone overrides authored standing pose");yield return Shot("06-prone");
            var pronePosition=p.head.position;yield return null;yield return null;Check(Vector3.Distance(pronePosition,p.head.position)<.02f,"manual graph never overwrites action pose between frames");
            p.TrySetStance(PlayerStance.Standing);p.health=20;p.medkits=1;for(int f=0;f<60;f++){p.CharacterRig.Ground(0,1f/60);if(graphics)yield return null;}Check(p.BeginUse(false),"imported player can use medical item");p.TickActions(3.3f);Check(p.health==95&&p.medkits==0,"medical gameplay still completes");
            int live=FindObjectsByType<AuthoredLocomotion>(FindObjectsInactive.Include,FindObjectsSortMode.None).Length;Check(live==100,"one locomotion graph per match actor");
            g.ReturnToMenu();yield return null;yield return null;Check(FindObjectsByType<AuthoredLocomotion>(FindObjectsInactive.Include,FindObjectsSortMode.None).Length==0,"return to menu destroys graphs and imported actors");
        }
        IEnumerator Shot(string name)
        {
            if(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)yield break;
            // Let Unity update skinned vertex buffers before the explicit offscreen render.
            yield return null;yield return null;
            var target=RenderTexture.GetTemporary(1600,1000,24);camera.targetTexture=target;camera.Render();var previous=RenderTexture.active;RenderTexture.active=target;
            var texture=new Texture2D(1600,1000,TextureFormat.RGB24,false);texture.ReadPixels(new Rect(0,0,1600,1000),0,0);texture.Apply();File.WriteAllBytes(Folder+"/"+name+".png",texture.EncodeToPNG());Destroy(texture);RenderTexture.active=previous;camera.targetTexture=null;RenderTexture.ReleaseTemporary(target);
        }
    }
}
