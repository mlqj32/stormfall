using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Stormfall;

// One character, a camera and a light; never creates a world or a match.
public static class KeqingGarmentCheck
{
    const string Folder="Validation/KeqingGarment";
    static readonly List<string> results=new List<string>();
    static GameObject fixture;
    static bool fixedRun;
    static void Check(bool ok,string label){results.Add((ok?"PASS ":"FAIL ")+label);if(!ok)throw new Exception(label);}
    public static void Run(){fixedRun=true;Audit();}
    public static void Audit()
    {
        Directory.CreateDirectory(Folder);int exit=1;
        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            fixture=new GameObject("One Keqing only");
            var actor=fixture.AddComponent<PlayerAgent>();actor.enabled=false;actor.handsSelected=true;actor.deployment=DeploymentStage.Landed;
            actor.motor=fixture.AddComponent<CharacterController>();actor.motor.height=1.8f;actor.motor.center=Vector3.up*.9f;actor.motor.enabled=false;
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Stormfall/Characters/AnimeFemale_H.prefab");
            var model=UnityEngine.Object.Instantiate(prefab,fixture.transform);actor.visual=model.transform;
            foreach(var b in model.GetComponentsInChildren<Behaviour>())b.enabled=false;
            var animator=model.GetComponentInChildren<Animator>();
            model.transform.localScale=Vector3.one*(1.58f/model.transform.InverseTransformPoint(animator.GetBoneTransform(HumanBodyBones.Head).position).y);
            var rig=new FemaleCharacterRig(actor,animator);rig.Ground(0,0);var cloth=model.GetComponent<KeqingGarmentMotion>();
            if(cloth)cloth.enabled=false;
            if(fixedRun)
            {
                Check(cloth&&cloth.SegmentCount==14,"production rig attaches both seven-segment sleeve chains");
                Check(KeqingGarmentMotion.Attach(actor)==cloth&&model.GetComponents<KeqingGarmentMotion>().Length==1,"repeat attachment reuses the existing component");
            }
            RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.65f,.65f,.65f);RenderSettings.fog=false;
            var sun=new GameObject("One light").AddComponent<Light>();sun.type=LightType.Directional;sun.transform.rotation=Quaternion.Euler(40,30,0);sun.intensity=1;sun.shadows=LightShadows.None;
            var camera=new GameObject("One camera").AddComponent<Camera>();camera.enabled=false;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.2f,.24f,.28f);camera.fieldOfView=35;camera.nearClipPlane=.1f;camera.farClipPlane=20;
            if(fixedRun)
            {
                camera.transform.position=new Vector3(1.6f,1.8f,-3);camera.transform.LookAt(new Vector3(0,.9f,0));Save(camera,"before-rear");
                camera.transform.position=new Vector3(3.2f,1.3f,0);camera.transform.LookAt(new Vector3(0,.9f,0));Save(camera,"before-side");
                cloth.Apply(0);
            }
            camera.transform.position=new Vector3(1.6f,1.8f,-3);camera.transform.LookAt(new Vector3(0,.9f,0));Save(camera,fixedRun?"fixed-rear":"before-rear");
            camera.transform.position=new Vector3(3.2f,1.3f,0);camera.transform.LookAt(new Vector3(0,.9f,0));Save(camera,fixedRun?"fixed-side":"before-side");
            foreach(var bone in model.GetComponentsInChildren<Transform>())
                if(bone.name.Contains("带")||bone.name.Contains("袖"))results.Add(bone.name+" position="+bone.position.ToString("F4"));
            if(fixedRun)PoseChecks(actor,rig,cloth,camera,animator);
            File.WriteAllLines(Folder+(fixedRun?"/results.txt":"/audit.txt"),results);
            string summary="KEQING_GARMENT_"+(fixedRun?"CHECK":"AUDIT")+"_PASS checks="+results.FindAll(s=>s.StartsWith("PASS ")).Count+" oneModel=true fullMaps=0 fullMatches=0";
            File.WriteAllText(Folder+(fixedRun?"/summary.txt":"/audit-summary.txt"),summary+"\n");Debug.Log(summary);exit=0;
        }
        catch(Exception e){Debug.LogException(e);File.WriteAllText(Folder+"/error.txt",e.ToString());File.WriteAllLines(Folder+"/results.txt",results);}
        finally
        {
            if(fixture)
            {
                foreach(var authored in fixture.GetComponentsInChildren<AuthoredLocomotion>())typeof(AuthoredLocomotion).GetMethod("OnDestroy",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(authored,null);
                UnityEngine.Object.DestroyImmediate(fixture);
            }
            EditorApplication.Exit(exit);
        }
    }
    static Transform Find(Combatant actor,string suffix)
    {foreach(var b in actor.visual.GetComponentsInChildren<Transform>())if(b.name.EndsWith(suffix))return b;throw new Exception(suffix);}
    static void PoseChecks(PlayerAgent actor,FemaleCharacterRig rig,KeqingGarmentMotion cloth,Camera camera,Animator animator)
    {
        var roots=new[]{Find(actor,"右袖_0_1"),Find(actor,"左袖_0_1")};
        var ends=new[]{Find(actor,"右袖_7_1"),Find(actor,"左袖_7_1")};
        var positions=new Dictionary<Transform,Vector3>();
        foreach(var root in roots)foreach(var b in root.GetComponentsInChildren<Transform>())positions[b]=b.localPosition;
        var protectedBones=new[]{animator.GetBoneTransform(HumanBodyBones.Head),animator.GetBoneTransform(HumanBodyBones.LeftUpperArm),animator.GetBoneTransform(HumanBodyBones.RightUpperArm),animator.GetBoneTransform(HumanBodyBones.LeftHand),animator.GetBoneTransform(HumanBodyBones.RightHand)};
        foreach(string pose in new[]{"standing","walking","running","turning","crouched","prone","freefall","parachute","driving","swimming"})
        {
            actor.crouching=pose=="crouched";typeof(PlayerAgent).GetProperty("prone").SetValue(actor,pose=="prone");actor.motor.height=actor.prone?.72f:actor.crouching?1.15f:1.8f;
            actor.velocity=pose=="walking"?Vector3.forward*4:pose=="running"?Vector3.forward*9:Vector3.zero;
            for(int i=0;i<120;i++)
            {
                if(pose=="turning")actor.transform.rotation=Quaternion.Euler(0,i*3,0);
                if(pose=="freefall")rig.Airborne(DeploymentStage.Freefall);
                else if(pose=="parachute")rig.Airborne(DeploymentStage.Parachute);
                else if(pose=="driving")rig.DrivingPose();
                else if(pose=="swimming")rig.Swim(i/60f);
                else rig.Ground(actor.velocity.magnitude,1/60f);
                var before=new Quaternion[protectedBones.Length];for(int j=0;j<before.Length;j++)before[j]=protectedBones[j].rotation;
                Vector3 right=roots[0].position,left=roots[1].position;cloth.Apply(1/60f);
                if(Vector3.Distance(right,roots[0].position)>.00001f||Vector3.Distance(left,roots[1].position)>.00001f)throw new Exception("Sleeve attachment moved "+pose);
                for(int j=0;j<before.Length;j++)if(Quaternion.Angle(before[j],protectedBones[j].rotation)>.01f)throw new Exception("Humanoid pose overwritten "+pose);
            }
            bool bounded=true,attached=true;
            foreach(var entry in positions)
            {
                var b=entry.Key;attached&=Vector3.Distance(b.localPosition,entry.Value)<.00001f;
                bounded&=float.IsFinite(b.position.x)&&float.IsFinite(b.position.y)&&float.IsFinite(b.position.z)&&Vector3.Distance(b.position,actor.transform.position)<2.2f;
            }
            Check(attached&&bounded,"cloth keeps bind lengths, fixed attachment and finite bounds in "+pose);
            Check(true,"cloth leaves head, arms and hand action poses unchanged in "+pose);
            if(pose=="standing")for(int j=0;j<2;j++)Check(roots[j].position.y-ends[j].position.y>.5f,"stationary sleeve hangs at least 50 cm below its attachment side="+j);
            camera.transform.position=actor.transform.TransformPoint(new Vector3(1.6f,1.8f,-3));camera.transform.LookAt(actor.transform.position+Vector3.up*.9f);Save(camera,"fixed-"+pose);
        }
        actor.transform.position=new Vector3(2000,0,2000);actor.velocity=new Vector3(0,0,180);actor.transform.rotation=Quaternion.Euler(0,180,0);rig.Airborne(DeploymentStage.Parachute);cloth.Apply(0);
        foreach(var entry in positions)Check(Vector3.Distance(entry.Key.position,actor.transform.position)<2.2f,"aircraft travel and 2 km teleport cannot stretch cloth "+entry.Key.name);
        var dummy=new GameObject("Unrelated character marker");var other=dummy.AddComponent<Combatant>();other.visual=dummy.transform;
        Check(!KeqingGarmentMotion.Attach(other),"Keqing cloth profile does not attach to unrelated characters");UnityEngine.Object.DestroyImmediate(dummy);
    }
    static void Save(Camera camera,string name)
    {
        // Editor-only captures render many poses in the same frame. Bake this one
        // mannequin to avoid reusing GPU skinning buffers from the first pose.
        var captures=new List<(SkinnedMeshRenderer source,GameObject copy,Mesh mesh)>();
        foreach(var source in fixture.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if(!source.enabled)continue;
            var mesh=new Mesh();source.BakeMesh(mesh);var copy=new GameObject("One-frame pose snapshot");copy.transform.SetPositionAndRotation(source.transform.position,source.transform.rotation);copy.transform.localScale=source.transform.lossyScale;
            copy.AddComponent<MeshFilter>().sharedMesh=mesh;copy.AddComponent<MeshRenderer>().sharedMaterials=source.sharedMaterials;
            source.enabled=false;captures.Add((source,copy,mesh));
        }
        var target=new RenderTexture(640,640,24);target.Create();var previous=RenderTexture.active;camera.targetTexture=target;camera.rect=new Rect(0,0,1,1);camera.aspect=1;camera.ResetProjectionMatrix();camera.Render();RenderTexture.active=target;
        var image=new Texture2D(640,640,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,640,640),0,0);image.Apply();File.WriteAllBytes(Folder+"/"+name+".png",image.EncodeToPNG());camera.targetTexture=null;RenderTexture.active=previous;
        UnityEngine.Object.DestroyImmediate(image);target.Release();UnityEngine.Object.DestroyImmediate(target);
        foreach(var capture in captures){capture.source.enabled=true;UnityEngine.Object.DestroyImmediate(capture.copy);UnityEngine.Object.DestroyImmediate(capture.mesh);}
    }
}
