using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Stormfall
{
    // Opt-in visual and geometric regression checks, isolated from ordinary play.
    public sealed class FemaleCharacterValidation : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach()
        {if(Array.Exists(Environment.GetCommandLineArgs(),s=>s=="-storm-female-test"))StormGame.I.gameObject.AddComponent<FemaleCharacterValidation>();}
        readonly List<string> log=new List<string>();int checks,failed,errors;
        string output;Camera validationCamera;readonly List<PlayerAgent> actors=new List<PlayerAgent>();
        void Check(bool ok,string label){checks++;log.Add((ok?"PASS ":"FAIL ")+label);if(!ok){failed++;Debug.LogWarning("FEMALE_CHECK_FAIL "+label);}}
        void OnEnable(){Application.logMessageReceived+=OnLog;}
        void OnDisable(){Application.logMessageReceived-=OnLog;}
        void OnLog(string m,string stack,LogType t){if(t==LogType.Error||t==LogType.Exception){errors++;log.Add(m+" "+stack);}}
        IEnumerator Start()
        {
            output=Path.GetFullPath("Validation/FemaleCharacters");Directory.CreateDirectory(output);
            var g=StormGame.I;g.automated=true;g.paused=true;g.enabled=false;g.GetComponent<StormHUD>().enabled=false;g.world.gameObject.SetActive(false);g.cam.gameObject.SetActive(false);
            RenderSettings.fog=false;RenderSettings.ambientLight=new Color(.65f,.65f,.65f);
            var light=new GameObject("Character validation key").AddComponent<Light>();light.type=LightType.Directional;light.intensity=.8f;light.transform.rotation=Quaternion.Euler(35,-25,0);
            validationCamera=new GameObject("Character validation camera").AddComponent<Camera>();validationCamera.clearFlags=CameraClearFlags.SolidColor;validationCamera.backgroundColor=new Color(.18f,.23f,.29f);validationCamera.orthographic=true;validationCamera.orthographicSize=1.45f;validationCamera.nearClipPlane=.1f;validationCamera.farClipPlane=30;
            validationCamera.transform.position=new Vector3(0,1201.05f,8);validationCamera.transform.rotation=Quaternion.Euler(0,180,0);
            for(int i=0;i<7;i++)
            {
                var a=new GameObject("Female validation "+i).AddComponent<PlayerAgent>();a.enabled=false;a.transform.position=new Vector3((i-3)*1.55f,1200,0);a.transform.rotation=Quaternion.Euler(0,-30,0);
                a.modelIndexOverride=i;a.BuildSoldier();a.deployment=DeploymentStage.Landed;g.actors.Add(a);actors.Add(a);a.gun.gameObject.SetActive(false);
                Check(a.FemaleModelIndex==i,"distinct roster slot "+i);
                Check(a.UsesFemaleModel&&a.CharacterRig!=null,"bound female rig "+i);
                float h=a.head.position.y-a.transform.position.y;Check(h>1.3f&&h<1.9f,"height at elevated spawn "+i+" "+h);
            }
            yield return null;
            foreach(var a in actors)
            {
                a.CharacterRig.Ground(0,0);Check(HandBelowShoulder(a,true)&&HandBelowShoulder(a,false),"idle leaves T pose "+a.FemaleModelIndex);
                var before=a.leftLeg.rotation;for(int j=0;j<12;j++)a.CharacterRig.Ground(5.5f,1f/60);
                Check(Quaternion.Angle(before,a.leftLeg.rotation)>10,"walk changes leg rotation "+a.FemaleModelIndex);
            }
            yield return Save("01-walk");
            foreach(var a in actors){a.CharacterRig.Ground(0,0);CheckFinite(a);}yield return Save("02-idle");
            foreach(var a in actors){a.CharacterRig.Airborne(DeploymentStage.Aboard);var knee=Bone(a,HumanBodyBones.LeftLowerLeg);Check(a.transform.InverseTransformDirection(knee.position-a.leftLeg.position).z>.15f,"seated thighs forward "+a.FemaleModelIndex);CheckFinite(a);}yield return Save("03-seated");
            foreach(var a in actors){a.CharacterRig.Airborne(DeploymentStage.Freefall);CheckFinite(a);}yield return Save("04-freefall");
            foreach(var a in actors){a.CharacterRig.Airborne(DeploymentStage.Parachute);Check(Bone(a,HumanBodyBones.LeftHand).position.y>a.head.position.y,"parachute hand overhead "+a.FemaleModelIndex);}yield return Save("05-parachute");
            foreach(var a in actors){a.CharacterRig.Ground(0,0);Check(Quaternion.Angle(a.visual.localRotation,Quaternion.identity)<.1f,"landing restores root "+a.FemaleModelIndex);Check(Bone(a,HumanBodyBones.LeftFoot).position.y<a.leftLeg.position.y-.5f,"landing restores legs "+a.FemaleModelIndex);a.crouching=true;a.CharacterRig.Ground(0,0);}yield return Save("06-crouch");
            foreach(var a in actors)
            {
                a.crouching=false;a.owned[0]=true;a.gun.gameObject.SetActive(true);a.CharacterRig.Ground(0,0);
                CheckGrip(a);Check(Vector3.Dot(a.gun.forward,a.transform.forward)>.99f,"muzzle points forward "+a.FemaleModelIndex);CheckFinite(a);
            }
            yield return Save("07-armed");
            foreach(var a in actors){a.reloadRemaining=a.Current.reload*.5f;a.CharacterRig.Ground(0,0);}yield return Save("08-reload");
            foreach(var a in actors){a.reloadRemaining=0;a.pitch=35;a.CharacterRig.Ground(0,0);CheckGrip(a);}yield return Save("09-aim-down");
            foreach(var a in actors){a.pitch=-35;a.CharacterRig.Ground(0,0);CheckGrip(a);}yield return Save("10-aim-up");
            foreach(var a in actors){a.owned[0]=false;a.gun.gameObject.SetActive(false);a.CharacterRig.Swim(.3f);CheckFinite(a);}yield return Save("11-swim");
            foreach(var a in actors){a.CharacterRig.Ground(0,0);a.CharacterRig.Punch(true,1);CheckFinite(a);}yield return Save("12-punch");
            foreach(var a in actors)
            {
                a.CharacterRig.Ground(0,0);Quaternion original=a.leftArm.rotation;
                for(int j=0;j<100;j++){a.CharacterRig.Airborne(DeploymentStage.Aboard);a.CharacterRig.Swim(j*.1f);a.CharacterRig.Ground(0,0);}
                Check(Quaternion.Angle(original,a.leftArm.rotation)<.1f,"no accumulated rotation after 100 state cycles "+a.FemaleModelIndex);
            }
            yield return Save("13-restored");
            yield return CheckSpringJobs();
            yield return CheckRenderDetail();
            yield return null;Check(errors==0,"no runtime errors");string summary="STORM_FEMALE_POSE_"+(failed==0&&errors==0?"PASS":"FAIL")+" models=7 checks="+checks+" failed="+failed+" errors="+errors;
            log.Add(summary);File.WriteAllLines(Path.Combine(output,"results.txt"),log);Debug.Log(summary);Application.Quit(failed==0&&errors==0?0:1);
        }
        static Transform Bone(PlayerAgent a,HumanBodyBones id)=>a.visual.GetComponentInChildren<Animator>().GetBoneTransform(id);
        IEnumerator CheckSpringJobs()
        {
            var manager=StormGame.I.GetComponent<CharacterSpringBatch>();
            Check(manager&&manager.isActiveAndEnabled,"spring jobs actually run in isolated character scene");
            var joints=new List<Transform>();var rotations=new List<Quaternion>();var changed=new bool[actors.Count];
            for(int i=0;i<actors.Count;i++){var spring=actors[i].visual.GetComponentInChildren<VRM.VRMSpringBone>();joints.Add(spring.RootBones[0]);rotations.Add(joints[i].localRotation);}
            for(int frame=0;frame<45;frame++)
            {
                for(int i=0;i<actors.Count;i++)actors[i].transform.rotation=Quaternion.Euler(0,-30+Mathf.Sin(frame*.22f)*35,0);
                yield return null;
                for(int i=0;i<actors.Count;i++)changed[i]|=Quaternion.Angle(rotations[i],joints[i].localRotation)>.2f;
            }
            for(int i=0;i<actors.Count;i++){Check(changed[i],"parallel spring responds to moving character "+i);CheckFinite(actors[i]);}
            Check(manager.ActiveModels==7,"all seven spring models registered");
            foreach(var a in actors){foreach(var spring in a.visual.GetComponentsInChildren<VRM.VRMSpringBone>())spring.enabled=false;a.transform.position+=Vector3.forward*400;}
            yield return null;yield return null;Check(manager.ActiveModels==0,"distant spring buffers unregistered");
            foreach(var a in actors){a.transform.position-=Vector3.forward*400;a.transform.rotation=Quaternion.Euler(0,-30,0);foreach(var spring in a.visual.GetComponentsInChildren<VRM.VRMSpringBone>())spring.enabled=true;}
            yield return null;yield return null;Check(manager.ActiveModels==7,"spring reactivation after teleport");foreach(var a in actors)CheckFinite(a);
            var temporary=new GameObject("spring disposal probe").AddComponent<PlayerAgent>();temporary.enabled=false;temporary.transform.position=new Vector3(0,1200,10);temporary.BuildSoldier();
            yield return null;yield return null;Check(manager.ActiveModels==8,"temporary model registered");Destroy(temporary.gameObject);
            yield return null;yield return null;Check(manager.ActiveModels==7,"destroyed model removed without stale native buffers");
        }
        IEnumerator CheckRenderDetail()
        {
            var camera=new GameObject("LOD selection probe").AddComponent<Camera>();camera.enabled=false;
            var target=new RenderTexture(2560,1440,0);camera.targetTexture=target;
            foreach(var a in actors)
            {
                var detail=a.GetComponent<CharacterRenderDetail>();var renderers=a.visual.GetComponentsInChildren<SkinnedMeshRenderer>();
                var full=new Mesh[renderers.Length];var queues=new int[renderers.Length][];
                for(int i=0;i<renderers.Length;i++){full[i]=renderers[i].sharedMesh;var mats=renderers[i].sharedMaterials;queues[i]=Array.ConvertAll(mats,m=>m.renderQueue);}
                camera.fieldOfView=78;camera.transform.position=a.transform.position+Vector3.forward*500;detail.Apply(camera);
                Check(detail.Level==2,"distant operator selects far mesh "+a.FemaleModelIndex);
                for(int i=0;i<renderers.Length;i++)
                {
                    var r=renderers[i];var mesh=r.sharedMesh;var mats=r.sharedMaterials;
                    bool hair=full[i].name.IndexOf("Hair",StringComparison.OrdinalIgnoreCase)>=0;
                    Check((hair?mesh==full[i]:mesh.vertexCount<full[i].vertexCount)&&mesh.bindposes.Length==full[i].bindposes.Length&&mesh.subMeshCount==mats.Length,"LOD keeps cutout hair coverage and reduces other skin vertices with original rig and compatible slots "+a.FemaleModelIndex+" "+mesh.name);
                    bool same=mats.Length==queues[i].Length;for(int m=0;m<mats.Length;m++)same&=mats[m].renderQueue==queues[i][m];
                    Check(same,"LOD preserves alpha rendering queues "+a.FemaleModelIndex);
                }
                camera.transform.position=a.transform.position+Vector3.forward*14;detail.Apply(camera);Check(detail.Level==1,"medium operator mesh "+a.FemaleModelIndex);
                camera.fieldOfView=8;detail.Apply(camera);Check(detail.Level==0,"scope restores full detail "+a.FemaleModelIndex);
                for(int i=0;i<renderers.Length;i++)Check(renderers[i].sharedMesh==full[i],"scope restores exact mesh and morphs "+a.FemaleModelIndex);
                camera.fieldOfView=78;camera.transform.position=a.transform.position+Vector3.forward*500;detail.Apply(camera);
            }
            yield return Save("14-far-lod-close-inspection");
            foreach(var a in actors){camera.transform.position=a.transform.position+Vector3.forward*2;a.GetComponent<CharacterRenderDetail>().Apply(camera);}
            yield return Save("15-near-restored");
            camera.targetTexture=null;Destroy(target);Destroy(camera.gameObject);
        }
        static bool HandBelowShoulder(PlayerAgent a,bool left)=>Bone(a,left?HumanBodyBones.LeftHand:HumanBodyBones.RightHand).position.y<(left?a.leftArm:a.rightArm).position.y-.3f;
        void CheckGrip(PlayerAgent a)
        {
            float r=Vector3.Distance(Bone(a,HumanBodyBones.RightHand).position,a.gun.TransformPoint(new Vector3(0,-.17f,-.11f)));
            float l=Vector3.Distance(Bone(a,HumanBodyBones.LeftHand).position,a.gun.TransformPoint(new Vector3(0,-.09f,.34f)));
            Check(r<.08f&&l<.08f,"grip distance "+a.FemaleModelIndex+" right="+r+" left="+l);
        }
        void CheckFinite(PlayerAgent a)
        {
            bool ok=true;foreach(var t in a.visual.GetComponentsInChildren<Transform>()){var q=t.rotation;ok&=!float.IsNaN(q.x)&&!float.IsInfinity(q.x)&&(t.position-a.transform.position).sqrMagnitude<16;}
            Check(ok,"finite bounded skeleton "+a.FemaleModelIndex);
            foreach(var renderer in a.visual.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var optimized=renderer.sharedMesh;var source=CharacterMeshBatch.Source(optimized);
                if(source==optimized)continue;
                Check(source.vertexCount==optimized.vertexCount&&source.triangles.Length==optimized.triangles.Length&&source.bindposes.Length==optimized.bindposes.Length&&source.blendShapeCount==optimized.blendShapeCount,"full character geometry and morphs preserved "+a.FemaleModelIndex+" "+source.name);
                var before=new Mesh();var after=new Mesh();
                renderer.sharedMesh=source;renderer.BakeMesh(before);renderer.sharedMesh=optimized;renderer.BakeMesh(after);
                var left=before.vertices;var right=after.vertices;bool identical=left.Length==right.Length;
                float maximum=0;for(int i=0;i<Mathf.Min(left.Length,right.Length);i++)maximum=Mathf.Max(maximum,(left[i]-right[i]).magnitude);
                identical&=maximum<.0001f;
                Check(identical,"skinned pose matches original vertex positions "+a.FemaleModelIndex+" "+source.name+" maxError="+maximum.ToString("G6"));
                Destroy(before);Destroy(after);
            }
        }
        IEnumerator Save(string name)
        {
            yield return null;yield return new WaitForEndOfFrame();
            var rt=new RenderTexture(2240,640,24);validationCamera.targetTexture=rt;validationCamera.Render();var old=RenderTexture.active;RenderTexture.active=rt;
            var tex=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);tex.Apply();File.WriteAllBytes(Path.Combine(output,name+".png"),tex.EncodeToPNG());
            RenderTexture.active=old;validationCamera.targetTexture=null;rt.Release();Destroy(rt);Destroy(tex);
        }
    }
}
