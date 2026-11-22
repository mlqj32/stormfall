using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;
using Stormfall;
using VRM;

[InitializeOnLoad]
public static class LuoWeiCharacterCheck
{
    const string Output="Validation/LuoWeiImport";
    const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
    static LuoWeiCharacterCheck()
    {
        EditorApplication.playModeStateChanged+=state=>{
            if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool("LuoWei.IsolatedCheck",false))EditorApplication.delayCall+=Run;
        };
    }
    public static void Run()
    {
        Directory.CreateDirectory(Output);
        if(!EditorApplication.isPlaying)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            SessionState.SetBool("LuoWei.IsolatedCheck",true);EditorApplication.EnterPlaymode();return;
        }
        SessionState.SetBool("LuoWei.IsolatedCheck",false);
        try
        {
            MainAnimationGuard.Validate();
            var host=new GameObject("Inactive isolated game context");host.SetActive(false);
            var game=host.AddComponent<StormGame>();game.enabled=false;StormGame.I=game;
            var world=host.AddComponent<IslandWorld>();world.enabled=false;IslandWorld.I=world;game.world=world;
            var metal=new Material(Shader.Find("Standard")){color=new Color(.16f,.18f,.21f)};
            world.metal=world.dark=world.wood=world.gold=world.cyan=world.white=world.red=world.concrete=world.leaves=world.rock=metal;
            var actor=new GameObject("LuoWei isolated gameplay check").AddComponent<PlayerAgent>();actor.enabled=false;
            actor.modelIndexOverride=15;actor.deployment=DeploymentStage.Landed;actor.handsSelected=true;
            actor.motor=actor.gameObject.AddComponent<CharacterController>();actor.motor.height=1.8f;actor.motor.center=Vector3.up*.9f;actor.motor.enabled=false;
            actor.BuildSoldier();actor.isPlayer=true;game.player=actor;
            if(actor.FemaleModelIndex!=15||!actor.UsesFemaleModel||!actor.CharacterRig.UsesAuthoredLocomotion)throw new Exception("LuoWei player spawn path failed");
            var animator=actor.visual.GetComponent<Animator>();
            var full=actor.visual.GetComponentInChildren<SkinnedMeshRenderer>();
            var original=Resources.Load<GameObject>(CharacterRoster.Paths[15]).GetComponentInChildren<SkinnedMeshRenderer>().sharedMesh;
            foreach(var weight in original.boneWeights)
                if(Mathf.Abs(weight.weight0+weight.weight1+weight.weight2+weight.weight3-1)>.002f)throw new Exception("Unnormalized skin weight");
            var details=CharacterMeshBatch.DetailMeshes(full.sharedMesh);
            if(details.Any(m=>!m)||details[0].triangles.Length>=full.sharedMesh.triangles.Length||details[1].triangles.Length>=details[0].triangles.Length)throw new Exception("LuoWei runtime LOD resolution failed");
            var cam=new GameObject("Character QA camera").AddComponent<Camera>();game.cam=cam;cam.orthographic=true;cam.orthographicSize=1.13f;
            cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.17f,.20f,.26f);cam.nearClipPlane=.01f;cam.farClipPlane=20;
            cam.transform.position=new Vector3(0,1.0f,4);cam.transform.LookAt(new Vector3(0,1.0f,0));
            RenderSettings.fog=false;RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.7f,.7f,.7f);
            var light=new GameObject("Key").AddComponent<Light>();light.type=LightType.Directional;light.intensity=1;light.transform.rotation=Quaternion.Euler(35,-150,0);light.shadows=LightShadows.None;
            int samples=0;var rows=new List<string>();var rig=actor.CharacterRig;var skirt=actor.visual.GetComponent<LuoWeiSkirtMotion>();
            // BuildSoldier finishes by lowering the arms. Restore the actual
            // bind pose before checking its neutral palm frame.
            typeof(FemaleCharacterRig).GetMethod("Reset",Flags).Invoke(rig,null);
            ValidateRestHands(animator,rows);
            ValidateSkirtSides(skirt,rows);
            var thigh=animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);Quaternion first=thigh.localRotation;float swing=0;
            var springs=actor.visual.GetComponents<VRMSpringBone>();
            var poses=new[]{"idle","walk","run","armed","aim-up","aim-down","reload","crouch","crouch-unarmed","prone","prone-unarmed","aboard","freefall","parachute","drive","heal","grenade","punch-left","punch-right","swim","death"};
            foreach(string pose in poses)
            {
                actor.crouching=pose.StartsWith("crouch");typeof(PlayerAgent).GetProperty("prone").SetValue(actor,pose.StartsWith("prone"));
                actor.motor.height=pose.StartsWith("prone")?.72f:actor.crouching?1.15f:1.8f;
                actor.velocity=Vector3.forward*(pose=="walk"?4:pose=="run"?8.6f:0);
                actor.owned[0]=pose=="armed"||pose=="crouch"||pose=="prone"||pose.StartsWith("aim-")||pose=="reload";actor.handsSelected=!actor.owned[0];actor.gun.gameObject.SetActive(actor.owned[0]);
                actor.pitch=pose=="aim-up"?-45:pose=="aim-down"?45:8;actor.reloadRemaining=0;
                foreach(var spring in springs)spring.Setup();
                for(int frame=0;frame<48;frame++)
                {
                    if(pose=="reload")actor.reloadRemaining=actor.Current.reload*(1-frame/60f);
                    if(pose=="aboard")rig.Airborne(DeploymentStage.Aboard);
                    else if(pose=="freefall")rig.Airborne(DeploymentStage.Freefall);
                    else if(pose=="parachute")rig.Airborne(DeploymentStage.Parachute);
                    else if(pose=="drive")rig.DrivingPose();
                    else if(pose=="swim")rig.Swim(frame/60f);
                    else if(pose=="death")rig.DeathPose(frame/47f,Vector3.back);
                    else {rig.Ground(actor.velocity.magnitude,1f/60);if(pose=="heal"||pose=="grenade")rig.EquipmentPose(pose=="heal"?0:2,frame/47f);if(pose.StartsWith("punch-"))rig.Punch(pose=="punch-left",Mathf.Sin(frame/94f*Mathf.PI));}
                    skirt.Evaluate();foreach(var spring in springs)spring.ManualUpdate(1f/60);
                    foreach(var bone in actor.visual.GetComponentsInChildren<Transform>())
                    {
                        var p=bone.position;var q=bone.rotation;
                        if(!float.IsFinite(p.x+p.y+p.z+q.x+q.y+q.z+q.w))throw new Exception("Nonfinite "+pose+" bone "+bone.name);
                    }
                    if(pose=="run")swing=Mathf.Max(swing,Quaternion.Angle(first,thigh.localRotation));samples++;
                }
                var baked=new Mesh();full.BakeMesh(baked);baked.RecalculateBounds();
                if(baked.bounds.size.magnitude>5)throw new Exception("Exploded skin in "+pose+": "+baked.bounds);
                var vertices=baked.vertices;var triangles=baked.triangles;float longest=0;
                for(int i=0;i<triangles.Length;i+=3)for(int k=0;k<3;k++)longest=Mathf.Max(longest,Vector3.Distance(vertices[triangles[i+k]],vertices[triangles[i+(k+1)%3]]));
                if(longest>.85f)throw new Exception("Skin stretched beyond a limb in "+pose+": "+longest);
                rows.Add("PASS "+pose+" bones finite; maxTriangleEdge="+longest.ToString("F4")+" bounds="+baked.bounds.size);
                var bodyCenter=full.transform.TransformPoint(baked.bounds.center);
                var handCenters=new Dictionary<string,Vector3>();
                foreach(var side in new[]{"Left","Right"})
                {
                    var wrist=animator.GetBoneTransform((HumanBodyBones)Enum.Parse(typeof(HumanBodyBones),side+"Hand"));
                    var skinWeights=full.sharedMesh.boneWeights;Vector3 sum=Vector3.zero;int count=0;
                    for(int index=0;index<vertices.Length;index++)
                    {
                        var weight=skinWeights[index];var bone=full.bones[weight.boneIndex0];
                        if(weight.weight0<.6f||bone!=wrist&&!bone.IsChildOf(wrist))continue;
                        sum+=full.transform.TransformPoint(vertices[index]);count++;
                    }
                    if(count==0)throw new Exception(side+" hand has no weighted skin");
                    var center=sum/count;float offset=Vector3.Distance(center,wrist.position);
                    if(offset>.18f)throw new Exception(side+" hand skin is displaced from wrist in "+pose+": "+offset);
                    handCenters.Add(side,center);
                }
                UnityEngine.Object.DestroyImmediate(baked);
                cam.transform.position=new Vector3(0,.95f,4);cam.transform.LookAt(new Vector3(0,.95f,0));
                if(pose.StartsWith("prone")||pose=="death"){cam.transform.position=bodyCenter+new Vector3(2,1.8f,3);cam.transform.LookAt(bodyCenter);}
                Capture(cam,Output+"/unity-"+pose+".png");
                if(pose=="armed"||pose=="idle") {cam.transform.position=new Vector3(2,1.05f,-3);cam.transform.LookAt(new Vector3(0,1.0f,0));Capture(cam,Output+"/unity-"+pose+"-back.png");}
                if(new[]{"idle","armed","drive","grenade","parachute","reload"}.Contains(pose))
                {
                    cam.orthographicSize=.24f;
                    foreach(var side in new[]{"Left","Right"})
                    {
                        var wrist=animator.GetBoneTransform((HumanBodyBones)Enum.Parse(typeof(HumanBodyBones),side+"Hand"));
                        var middle=animator.GetBoneTransform((HumanBodyBones)Enum.Parse(typeof(HumanBodyBones),side+"MiddleProximal"));
                        var center=handCenters[side];
                        cam.transform.position=center+new Vector3(side=="Left"?-1:1,.35f,1.7f);cam.transform.LookAt(center);
                        Capture(cam,Output+"/unity-"+pose+"-"+side+"-hand.png");
                    }
                    cam.orthographicSize=1.13f;
                }
            }
            if(swing<8)throw new Exception("Original run clip did not animate LuoWei");
            if(Environment.GetCommandLineArgs().Contains("-luoweiClothCycle"))CaptureClothCycle(actor,animator,full,cam,skirt,springs);
            if(Environment.GetCommandLineArgs().Contains("-luoweiAnimationAudit"))LuoWeiAnimationAudit.Run(actor,cam);
            rows.Add("PASS actual Combatant.BuildSoldier path, player slot 15, original main animation library, finger chains, hair simulation, skirt panels, LODs");
            rows.Add("PASS samples="+samples+" runSwing="+swing.ToString("F2")+" triangles="+full.sharedMesh.triangles.Length/3+"/"+details[0].triangles.Length/3+"/"+details[1].triangles.Length/3);
            File.WriteAllLines(Output+"/unity-checks.txt",rows);
            if(File.Exists(Output+"/unity-error.txt"))File.Delete(Output+"/unity-error.txt");
            Debug.Log("LUOWEI_GAMEPLAY_CHECK_PASS samples="+samples+" poses="+poses.Length+" actualSpawn=true runSwing="+swing);
            // The entire check uses this one actor; no map or match is created.
            typeof(AuthoredLocomotion).GetMethod("OnDestroy",Flags).Invoke(actor.visual.GetComponent<AuthoredLocomotion>(),null);
            var batch=host.GetComponent<CharacterSpringBatch>();if(batch)typeof(CharacterSpringBatch).GetMethod("OnDestroy",Flags).Invoke(batch,null);
            UnityEngine.Object.DestroyImmediate(actor.gameObject);
            if(batch)UnityEngine.Object.DestroyImmediate(batch);
            if(Environment.GetCommandLineArgs().Contains("-rosterAnimationAudit"))LuoWeiAnimationAudit.RunRoster(cam);
            StormGame.I=null;IslandWorld.I=null;UnityEngine.Object.DestroyImmediate(host);
            SessionState.SetBool("LuoWei.IsolatedCheck",false);
            EditorApplication.Exit(0);
        }
        catch(Exception e){File.WriteAllText(Output+"/unity-error.txt",e.ToString());Debug.LogException(e);EditorApplication.Exit(1);}
    }
    static void ValidateSkirtSides(LuoWeiSkirtMotion skirt,List<string> rows)
    {
        var leftRest=skirt.leftThigh.rotation;var rightRest=skirt.rightThigh.rotation;
        foreach(bool raiseLeft in new[]{true,false})
        {
            skirt.leftThigh.rotation=leftRest;skirt.rightThigh.rotation=rightRest;
            var leg=raiseLeft?skirt.leftThigh:skirt.rightThigh;var knee=raiseLeft?skirt.leftKnee:skirt.rightKnee;
            leg.rotation=Quaternion.FromToRotation(knee.position-leg.position,skirt.hips.TransformDirection(new Vector3(0,-.5f,.866f)))*leg.rotation;
            skirt.Evaluate();
            float targetX=skirt.hips.InverseTransformPoint(leg.position).x;float same=0,opposite=0;
            for(int i=0;i<skirt.panels.Length;i++)
            {
                var p=skirt.panels[i];if(p.localPosition.z<.04f||Mathf.Abs(p.localPosition.x)<.04f)continue;
                float angle=Mathf.Abs(Mathf.DeltaAngle(0,(Quaternion.Inverse(skirt.rest[i])*p.localRotation).eulerAngles.x));
                if(Mathf.Sign(p.localPosition.x)==Mathf.Sign(targetX))same=Mathf.Max(same,angle);else opposite=Mathf.Max(opposite,angle);
            }
            if(same<25||same<opposite+20)throw new Exception("Skirt follows wrong thigh: left="+raiseLeft+" same="+same+" opposite="+opposite);
            rows.Add("PASS skirt raised "+(raiseLeft?"left":"right")+" thigh: same-side lift="+same.ToString("F1")+" opposite-side lift="+opposite.ToString("F1"));
        }
        skirt.leftThigh.rotation=leftRest;skirt.rightThigh.rotation=rightRest;skirt.Evaluate();
    }
    static void CaptureClothCycle(PlayerAgent actor,Animator animator,SkinnedMeshRenderer full,Camera cam,LuoWeiSkirtMotion skirt,VRMSpringBone[] springs)
    {
        string folder=Output+"/ClothMotion";Directory.CreateDirectory(folder);
        var motion=actor.visual.GetComponent<AuthoredLocomotion>();
        actor.crouching=false;typeof(PlayerAgent).GetProperty("prone").SetValue(actor,false);
        actor.motor.height=1.8f;actor.owned[0]=false;actor.handsSelected=true;actor.gun.gameObject.SetActive(false);actor.reloadRemaining=0;
        actor.velocity=Vector3.forward*8.6f;
        var originalMaterials=full.sharedMaterials;
        var diagnosticMaterials=originalMaterials.Select(m=>new Material(m)).ToArray();
        foreach(var m in diagnosticMaterials)if(m.name.Contains("InnerSleeve")){m.SetColor("_Color",Color.green);m.SetColor("_ShadeColor",Color.green*.8f);}
        bool diagnostic=Environment.GetCommandLineArgs().Contains("-luoweiClothDiagnostic");
        for(int step=0;step<8;step++)
        {
            typeof(AuthoredLocomotion).GetField("phase",Flags).SetValue(motion,step/8f);
            actor.CharacterRig.Ground(8.6f,0);skirt.Evaluate();foreach(var spring in springs)spring.Setup();
            // Seeking to a pose resets hair particles into their bind offsets.
            // Settle them before taking the image; otherwise the diagnostic
            // itself leaves un-simulated hair tips embedded in the skirt.
            for(int tick=0;tick<24;tick++)foreach(var spring in springs)spring.ManualUpdate(1f/60);
            cam.orthographicSize=.95f;
            foreach(string view in new[]{"front","side"})
            {
                cam.transform.position=view=="front"?new Vector3(0,1.05f,4):new Vector3(3,1.05f,1.5f);cam.transform.LookAt(new Vector3(0,1.05f,0));
                full.sharedMaterials=originalMaterials;Capture(cam,folder+"/cycle-"+step+"-"+view+".png");
                if(diagnostic){full.sharedMaterials=diagnosticMaterials;Capture(cam,folder+"/diagnostic-"+step+"-"+view+".png");}
                if(diagnostic&&step==0&&view=="front")
                {
                    full.sharedMaterials=originalMaterials;
                    CaptureWithoutBones(full,cam,folder+"/without-hair.png",name=>name.StartsWith("Hair")||name=="Head");
                    CaptureWithoutBones(full,cam,folder+"/without-legs.png",name=>name.Contains("Leg")||name.Contains("Foot")||name.Contains("Toes")||name=="Hips");
                }
            }
        }
        full.sharedMaterials=originalMaterials;foreach(var mat in diagnosticMaterials)UnityEngine.Object.DestroyImmediate(mat);
        cam.orthographicSize=1.13f;
    }
    static void CaptureWithoutBones(SkinnedMeshRenderer skin,Camera cam,string path,Func<string,bool> exclude)
    {
        var source=skin.sharedMesh;var copy=UnityEngine.Object.Instantiate(source);var weights=source.boneWeights;
        for(int sub=0;sub<source.subMeshCount;sub++)
        {
            var triangles=source.GetTriangles(sub);var kept=new List<int>();
            for(int i=0;i<triangles.Length;i+=3)
            {
                bool remove=false;
                for(int j=0;j<3;j++)if(exclude(skin.bones[weights[triangles[i+j]].boneIndex0].name)){remove=true;break;}
                if(!remove){kept.Add(triangles[i]);kept.Add(triangles[i+1]);kept.Add(triangles[i+2]);}
            }
            copy.SetTriangles(kept,sub);
        }
        skin.sharedMesh=copy;Capture(cam,path);skin.sharedMesh=source;UnityEngine.Object.DestroyImmediate(copy);
    }
    static void ValidateRestHands(Animator animator,List<string> rows)
    {
        foreach(string side in new[]{"Left","Right"})
        {
            Transform Bone(string part)=>animator.GetBoneTransform((HumanBodyBones)Enum.Parse(typeof(HumanBodyBones),side+part));
            var wrist=Bone("Hand");var middle=Bone("MiddleProximal");
            var along=(wrist.position-Bone("LowerArm").position).normalized;
            float angle=Vector3.Angle(along,middle.position-wrist.position);
            if(angle>20)throw new Exception(side+" palm is bent in bind pose: "+angle);
            var across=(Bone("IndexProximal").position-Bone("LittleProximal").position).normalized;
            float vertical=Mathf.Abs(Vector3.Dot(Vector3.Cross(along,across).normalized,animator.transform.up));
            if(vertical<.85f)throw new Exception(side+" palm roll is not neutral: "+vertical);
            foreach(var finger in new[]{"Index","Middle","Ring","Little"})
                if(Vector3.Angle(along,Bone(finger+"Distal").position-Bone(finger+"Proximal").position)>15)
                    throw new Exception(side+finger+" is not straight in bind pose");
            rows.Add("PASS "+side+" neutral hand: wrist/palm angle="+angle.ToString("F2")+" palm normal vertical="+vertical.ToString("F3")+" four fingers aligned with forearm");
        }
    }
    internal static void Capture(Camera cam,string path)
    {
        // Manual pose samples occur within one editor tick. Render freshly baked
        // geometry so Unity cannot reuse an earlier GPU skinning buffer.
        var skins=UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None).Where(r=>r.enabled&&r.gameObject.activeInHierarchy).ToArray();
        var snapshots=new List<GameObject>();var meshes=new List<Mesh>();
        foreach(var skin in skins)
        {
            var mesh=new Mesh();skin.BakeMesh(mesh);meshes.Add(mesh);
            var go=new GameObject("Captured pose");go.transform.SetPositionAndRotation(skin.transform.position,skin.transform.rotation);go.transform.localScale=skin.transform.lossyScale;
            go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterials=skin.sharedMaterials;skin.enabled=false;snapshots.Add(go);
        }
        var rt=RenderTexture.GetTemporary(600,800,24,RenderTextureFormat.ARGB32);rt.antiAliasing=2;cam.targetTexture=rt;cam.Render();
        var old=RenderTexture.active;RenderTexture.active=rt;var tex=new Texture2D(600,800,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,600,800),0,0);tex.Apply();File.WriteAllBytes(path,tex.EncodeToPNG());
        RenderTexture.active=old;cam.targetTexture=null;UnityEngine.Object.DestroyImmediate(tex);RenderTexture.ReleaseTemporary(rt);
        foreach(var go in snapshots)UnityEngine.Object.DestroyImmediate(go);foreach(var mesh in meshes)UnityEngine.Object.DestroyImmediate(mesh);foreach(var skin in skins)skin.enabled=true;
    }
    public static void Build()
    {
        try
        {
            if(!File.Exists(Output+"/unity-checks.txt"))throw new Exception("Run the isolated character check before building");
            MainAnimationGuard.Validate();FemaleRosterGuard.Validate();
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path).ToArray(),target=BuildTarget.StandaloneWindows64,locationPathName="D:/Game/Stormfall/Stormfall.exe",options=BuildOptions.None});
            string result="LUOWEI_BUILD_"+report.summary.result+" errors="+report.summary.totalErrors+" warnings="+report.summary.totalWarnings+" bytes="+report.summary.totalSize;
            File.WriteAllText(Output+"/build.txt",result);Debug.Log(result);EditorApplication.Exit(report.summary.result==BuildResult.Succeeded?0:1);
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
}
