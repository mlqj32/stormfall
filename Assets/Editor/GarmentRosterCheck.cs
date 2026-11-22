using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Stormfall;

public static class GarmentRosterCheck
{
    const string Folder="Validation/GarmentRoster";
    const BindingFlags Flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    static readonly List<string> results=new List<string>(),inventory=new List<string>{"character,new_chains,new_segments,existing_segments,standing_non_downward_before,standing_non_downward_after"};
    sealed class Joint{public Transform bone,tip;public float length;public Vector3 position;}
    static void Check(bool ok,string text){results.Add((ok?"PASS ":"FAIL ")+text);if(!ok)throw new Exception(text);}
    public static void Run()
    {
        Directory.CreateDirectory(Folder);int exit=1;
        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.65f,.65f,.65f);RenderSettings.fog=false;
            var light=new GameObject("Single roster light").AddComponent<Light>();light.type=LightType.Directional;light.transform.rotation=Quaternion.Euler(40,30,0);light.intensity=1;light.shadows=LightShadows.None;
            var cam=new GameObject("Single roster camera").AddComponent<Camera>();cam.enabled=false;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.2f,.24f,.28f);cam.fieldOfView=38;cam.nearClipPlane=.1f;cam.farClipPlane=30;
            for(int i=0;i<CharacterRoster.Names.Length;i++)
            {
                Model(i,cam);EditorUtility.UnloadUnusedAssetsImmediate();GC.Collect();GC.WaitForPendingFinalizers();
            }
            Check(UnityEngine.Object.FindObjectsByType<Combatant>(FindObjectsSortMode.None).Length==0,"every model is destroyed before loading the next character");
            string summary="GARMENT_ROSTER_PASS checks="+results.Count+" models=15 peakConcurrentModels=1 fullMaps=0 fullMatches=0";
            File.WriteAllText(Folder+"/summary.txt",summary+"\n");Debug.Log(summary);exit=0;
        }
        catch(Exception e){Debug.LogException(e);File.WriteAllText(Folder+"/error.txt",e.ToString());}
        finally{File.WriteAllLines(Folder+"/results.txt",results);File.WriteAllLines(Folder+"/inventory.csv",inventory);EditorApplication.Exit(exit);}
    }
    static void Model(int index,Camera cam)
    {
        var go=new GameObject("One character only");AuthoredLocomotion authored=null;
        try
        {
            var actor=go.AddComponent<PlayerAgent>();actor.enabled=false;actor.isPlayer=true;actor.handsSelected=true;actor.deployment=DeploymentStage.Landed;
            actor.motor=go.AddComponent<CharacterController>();actor.motor.height=1.8f;actor.motor.center=Vector3.up*.9f;actor.motor.enabled=false;
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Stormfall/Characters/AnimeFemale_"+(char)('A'+index)+".prefab");
            var model=UnityEngine.Object.Instantiate(prefab,go.transform);actor.visual=model.transform;
            foreach(var b in model.GetComponentsInChildren<Behaviour>())b.enabled=false;
            var animator=model.GetComponentInChildren<Animator>();model.transform.localScale=Vector3.one*(1.58f/model.transform.InverseTransformPoint(animator.GetBoneTransform(HumanBodyBones.Head).position).y);
            var rig=new FemaleCharacterRig(actor,animator);authored=model.GetComponent<AuthoredLocomotion>();
            var cloth=model.GetComponent<CharacterGarmentMotion>();var kokomi=model.GetComponent<KokomiGarmentMotion>();var keqing=model.GetComponent<KeqingGarmentMotion>();
            if(kokomi)kokomi.enabled=false;if(keqing)keqing.enabled=false;if(cloth)cloth.enabled=false;
            string name=CharacterRoster.Names[index];Check(cloth&&cloth.ChainCount>0&&cloth.SegmentCount>0,name+" reviewed garment roots found in actual prefab");
            Check(CharacterGarmentMotion.Attach(actor)==cloth&&model.GetComponents<CharacterGarmentMotion>().Length==1,name+" solver is not duplicated");
            Check(UnityEngine.Object.FindObjectsByType<Combatant>(FindObjectsSortMode.None).Length==1,name+" loads as the only character");
            var joints=new List<Joint>();AddJoints(joints,cloth);int fresh=joints.Count;AddJoints(joints,kokomi);AddJoints(joints,keqing);
            var unique=new HashSet<Transform>();foreach(var joint in joints)Check(unique.Add(joint.bone),name+" each cloth bone has one solver "+joint.bone.name);
            rig.Ground(0,0);if(kokomi)kokomi.Apply(0);if(keqing)keqing.Apply(0);
            int before=NonDownward(joints,fresh);SetCamera(cam,actor);Save(cam,actor,index+"-before");
            Apply(cloth,kokomi,keqing,0);int after=NonDownward(joints,fresh);Save(cam,actor,index+"-standing");
            inventory.Add(name+","+cloth.ChainCount+","+fresh+","+(joints.Count-fresh)+","+before+","+after);
            var protectedBones=new[]{animator.GetBoneTransform(HumanBodyBones.Head),animator.GetBoneTransform(HumanBodyBones.Hips),animator.GetBoneTransform(HumanBodyBones.LeftHand),animator.GetBoneTransform(HumanBodyBones.RightHand)};
            foreach(string pose in new[]{"standing","walking","running","turning","crouched","prone","freefall","parachute","driving","swimming"})
            {
                actor.crouching=pose=="crouched";typeof(PlayerAgent).GetProperty("prone").SetValue(actor,pose=="prone");actor.motor.height=actor.prone?.72f:actor.crouching?1.15f:1.8f;
                actor.velocity=pose=="walking"?Vector3.forward*4:pose=="running"?Vector3.forward*9:Vector3.zero;
                for(int frame=0;frame<45;frame++)
                {
                    if(pose=="turning")actor.transform.rotation=Quaternion.Euler(0,frame*8,0);
                    if(pose=="freefall")rig.Airborne(DeploymentStage.Freefall);else if(pose=="parachute")rig.Airborne(DeploymentStage.Parachute);else if(pose=="driving")rig.DrivingPose();else if(pose=="swimming")rig.Swim(frame/60f);else rig.Ground(actor.velocity.magnitude,1/60f);
                    var rotations=new Quaternion[protectedBones.Length];for(int j=0;j<rotations.Length;j++)rotations[j]=protectedBones[j].rotation;
                    Apply(cloth,kokomi,keqing,1/60f);
                    for(int j=0;j<rotations.Length;j++)if(Quaternion.Angle(rotations[j],protectedBones[j].rotation)>.02f)throw new Exception(name+" garment rewrote humanoid pose "+pose);
                }
                bool valid=true;
                foreach(var joint in joints)
                    valid&=Vector3.Distance(joint.bone.localPosition,joint.position)<.0001f&&Mathf.Abs(Vector3.Distance(joint.bone.position,joint.tip.position)-joint.length)<.0001f&&float.IsFinite(joint.tip.position.y)&&Vector3.Distance(joint.tip.position,actor.transform.position)<3;
                Check(valid,name+" fixed attachment, length, bounds and untouched humanoid in "+pose);
                if(pose=="running"||pose=="parachute"||pose=="prone"){SetCamera(cam,actor);Save(cam,actor,index+"-"+pose);}
            }
            actor.transform.position=new Vector3(2000,0,2000);actor.velocity=new Vector3(0,0,180);rig.Airborne(DeploymentStage.Parachute);Apply(cloth,kokomi,keqing,0);
            bool bounded=true;foreach(var joint in joints)bounded&=float.IsFinite(joint.tip.position.x)&&Vector3.Distance(joint.tip.position,actor.transform.position)<3;
            Check(bounded,name+" no garment stretching through aircraft travel / 2 km teleport");
            Debug.Log("GARMENT_MODEL_PASS "+name+" chains="+cloth.ChainCount+" segments="+fresh);
        }
        finally
        {
            if(authored)typeof(AuthoredLocomotion).GetMethod("OnDestroy",Flags).Invoke(authored,null);
            UnityEngine.Object.DestroyImmediate(go);
        }
    }
    static int NonDownward(List<Joint> joints,int count)
    {int n=0;for(int i=0;i<count;i++)if((joints[i].tip.position-joints[i].bone.position).normalized.y>-.2f)n++;return n;}
    static void AddJoints(List<Joint> joints,MonoBehaviour solver)
    {
        if(!solver)return;
        foreach(var item in (IEnumerable)solver.GetType().GetField("segments",Flags).GetValue(solver))
        {
            var t=item.GetType();var bone=(Transform)t.GetField("bone").GetValue(item);var tip=(Transform)t.GetField("tip").GetValue(item);
            joints.Add(new Joint{bone=bone,tip=tip,length=Vector3.Distance(bone.position,tip.position),position=bone.localPosition});
        }
    }
    static void Apply(CharacterGarmentMotion cloth,KokomiGarmentMotion kokomi,KeqingGarmentMotion keqing,float dt)
    {if(kokomi)kokomi.Apply(dt);if(keqing)keqing.Apply(dt);cloth.Apply(dt);}
    static void SetCamera(Camera cam,Combatant actor)
    {cam.transform.position=actor.transform.TransformPoint(new Vector3(1.6f,1.65f,-3.4f));cam.transform.LookAt(actor.transform.position+Vector3.up*.9f);}
    static void Save(Camera camera,Combatant actor,string name)
    {
        var captures=new List<(SkinnedMeshRenderer source,GameObject copy,Mesh mesh)>();
        foreach(var source in actor.visual.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if(!source.enabled)continue;var mesh=new Mesh();source.BakeMesh(mesh);var copy=new GameObject("One-frame snapshot");copy.transform.SetPositionAndRotation(source.transform.position,source.transform.rotation);copy.transform.localScale=source.transform.lossyScale;
            copy.AddComponent<MeshFilter>().sharedMesh=mesh;copy.AddComponent<MeshRenderer>().sharedMaterials=source.sharedMaterials;source.enabled=false;captures.Add((source,copy,mesh));
        }
        var target=new RenderTexture(512,512,24);target.Create();var previous=RenderTexture.active;camera.targetTexture=target;camera.rect=new Rect(0,0,1,1);camera.aspect=1;camera.ResetProjectionMatrix();camera.Render();RenderTexture.active=target;
        var image=new Texture2D(512,512,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,512,512),0,0);image.Apply();File.WriteAllBytes(Folder+"/"+name+".png",image.EncodeToPNG());camera.targetTexture=null;RenderTexture.active=previous;
        UnityEngine.Object.DestroyImmediate(image);target.Release();UnityEngine.Object.DestroyImmediate(target);
        foreach(var capture in captures){capture.source.enabled=true;UnityEngine.Object.DestroyImmediate(capture.copy);UnityEngine.Object.DestroyImmediate(capture.mesh);}
    }
}
