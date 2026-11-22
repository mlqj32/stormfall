using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Stormfall;
using VRM;
using UniGLTF.SpringBoneJobs;

// One prefab, real gameplay pose writer and real batched spring solver.
// No map, AI, match, render loop or simultaneous roster instances.
public static class LuoWeiHairCheck
{
    const string Output="Validation/LuoWeiImport/HairMotion";
    public static void Run()
    {
        try
        {
            Directory.CreateDirectory(Output);EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            MainAnimationGuard.Validate();
            bool visual=Environment.GetCommandLineArgs().Contains("-hairVisual");Camera cam=null;
            if(visual)
            {
                cam=new GameObject("Single hair validation camera").AddComponent<Camera>();cam.orthographic=true;cam.orthographicSize=1.2f;cam.nearClipPlane=.01f;cam.farClipPlane=20;
                cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.17f,.20f,.26f);
                RenderSettings.fog=false;RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.7f,.7f,.7f);
                var light=new GameObject("Hair validation light").AddComponent<Light>();light.type=LightType.Directional;light.intensity=1;light.transform.rotation=Quaternion.Euler(35,-150,0);light.shadows=LightShadows.None;
            }
            var rows=new List<string>();var trace=new List<string>{"scenario,fps,frame,local_tip_x,local_tip_y,local_tip_z,angle_delta"};
            foreach(int fps in visual?new[]{60}:new[]{30,60,120})
                foreach(string scenario in visual?new[]{"run-stop","turn","airborne","crouch-prone"}:new[]{"idle","walk","run-stop","turn","jump","airborne","teleport","crouch-prone"})
                    Check(scenario,fps,rows,trace,cam);
            File.WriteAllLines(Output+(visual?"/visual-checks.txt":"/checks.txt"),rows);File.WriteAllLines(Output+(visual?"/visual-motion.csv":"/motion.csv"),trace);
            Debug.Log("LUOWEI_HAIR_CHECK_PASS cases="+rows.Count+" output="+Output);EditorApplication.Exit(0);
        }
        catch(Exception e){File.WriteAllText(Output+"/error.txt",e.ToString());Debug.LogException(e);EditorApplication.Exit(1);}
    }
    static void Check(string scenario,int fps,List<string> rows,List<string> trace,Camera cam)
    {
        var host=new GameObject("Isolated LuoWei hair actor");var actor=host.AddComponent<PlayerAgent>();actor.enabled=false;
        actor.isPlayer=true;actor.handsSelected=true;actor.deployment=DeploymentStage.Landed;
        var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);floor.name="Hair test floor";floor.transform.position=Vector3.down*.05f;floor.transform.localScale=new Vector3(100,.1f,100);
        var floorMaterial=new Material(Shader.Find("Standard")){color=new Color(.22f,.25f,.3f)};floor.GetComponent<Renderer>().sharedMaterial=floorMaterial;
        actor.visual=UnityEngine.Object.Instantiate(Resources.Load<GameObject>(CharacterRoster.Paths[15]),host.transform).transform;
        var animator=actor.visual.GetComponent<Animator>();var rig=new FemaleCharacterRig(actor,animator);
        CharacterSpringBatch.AnchorToActor(actor);var motion=actor.GetComponent<LuoWeiHairMotion>();
        if(!motion)throw new Exception("LuoWei hair motion frame missing");
        var springs=actor.visual.GetComponentsInChildren<VRMSpringBone>();
        foreach(var spring in springs){spring.Setup(true);spring.m_updateType=VRMSpringBone.SpringBoneUpdateType.Manual;}
        using(var buffer=SpringBuffers.Create(actor.visual.gameObject,out var accelerated))
        {
            if(buffer==null||accelerated.Length!=springs.Length)throw new Exception("Hair batch conversion failed");
            var combiner=new FastSpringBoneBufferCombiner();
            using(var scheduler=new FastSpringBoneScheduler(combiner))
            {
                combiner.Register(buffer,null);
                var hair=actor.visual.GetComponentsInChildren<Transform>().Where(t=>t.name.StartsWith("Hair")).ToArray();
                if(hair.Length!=9)throw new Exception("Expected three three-bone hair chains: "+hair.Length);
                var lengths=hair.Select(t=>t.localPosition.magnitude).ToArray();float dt=1f/fps;
                Physics.SyncTransforms();
                for(int i=0;i<fps*2;i++){rig.Ground(0,dt);motion.Step(dt);scheduler.Schedule(dt).Complete();}
                var previous=hair.Select(t=>t.localRotation).ToArray();var baseline=hair.Select(t=>host.transform.InverseTransformPoint(t.position)).ToArray();
                float maxAngle=0,maxLengthError=0,maxDisplacement=0,settledAngle=0;float proneHairFloor=100;int frames=6*fps;
                for(int frame=0;frame<frames;frame++)
                {
                    float t=frame*dt;float speed=scenario=="walk"?4:scenario=="run-stop"&&t<3?8.6f:0;
                    actor.velocity=Vector3.forward*speed;host.transform.position+=actor.velocity*dt;
                    if(scenario=="turn")host.transform.rotation=Quaternion.Euler(0,t<1?0:t<2?(t-1)*180:180,0);
                    if(scenario=="jump"){float jump=Mathf.Clamp01((t-1)/1.2f);host.transform.position=Vector3.up*Mathf.Sin(jump*Mathf.PI);actor.velocity=Vector3.up*(t>1&&t<2.2f?Mathf.Cos(jump*Mathf.PI)*3:0);}
                    if(scenario=="teleport"&&frame==fps*2)host.transform.position+=new Vector3(1200,200,-900);
                    actor.crouching=scenario=="crouch-prone"&&t>1&&t<2;
                    typeof(PlayerAgent).GetProperty("prone").SetValue(actor,scenario=="crouch-prone"&&t>=2&&t<4);
                    if(scenario=="airborne"&&t<4)rig.Airborne(t<1?DeploymentStage.Aboard:t<2.5f?DeploymentStage.Freefall:DeploymentStage.Parachute,dt);
                    else rig.Ground(speed,dt);
                    Physics.SyncTransforms();motion.Step(dt);scheduler.Schedule(dt).Complete();
                    actor.visual.GetComponent<LuoWeiSkirtMotion>()?.Evaluate();
                    for(int i=0;i<hair.Length;i++)
                    {
                        var bone=hair[i];float angle=Quaternion.Angle(previous[i],bone.localRotation);maxAngle=Mathf.Max(maxAngle,angle);if(t>5)settledAngle=Mathf.Max(settledAngle,angle);
                        maxLengthError=Mathf.Max(maxLengthError,Mathf.Abs(bone.localPosition.magnitude-lengths[i]));
                        var local=host.transform.InverseTransformPoint(bone.position);maxDisplacement=Mathf.Max(maxDisplacement,Vector3.Distance(baseline[i],local));
                        if(!float.IsFinite(local.sqrMagnitude)||!float.IsFinite(angle))throw new Exception(scenario+" nonfinite hair");
                        previous[i]=bone.localRotation;
                        if(i==hair.Length-1)trace.Add(scenario+","+fps+","+frame+","+local.x+","+local.y+","+local.z+","+angle);
                    }
                    if(cam&&frame%fps==fps/2)
                    {
                        var center=actor.transform.position+Vector3.up*.95f;
                        cam.transform.position=center+actor.transform.rotation*new Vector3(2,.35f,-3);cam.transform.LookAt(center);
                        LuoWeiCharacterCheck.Capture(cam,Output+"/"+scenario+"-"+frame.ToString("D3")+".png");
                    }
                    if(scenario=="crouch-prone"&&frame==fps*3+fps/2)
                    {
                        var diagnostic=new List<string>();
                        foreach(var bone in hair)diagnostic.Add(bone.name+" position="+bone.position.ToString("F4"));
                        foreach(var group in actor.GetComponentsInChildren<VRMSpringBoneColliderGroup>())diagnostic.Add(group.name+" collider="+group.transform.position.ToString("F4"));
                        foreach(var skin in actor.visual.GetComponentsInChildren<SkinnedMeshRenderer>())
                        {
                            var mesh=new Mesh();skin.BakeMesh(mesh);var vertices=mesh.vertices;var weights=skin.sharedMesh.boneWeights;
                            for(int i=0;i<vertices.Length;i++)
                                if(weights[i].weight0>.5f&&skin.bones[weights[i].boneIndex0].name.StartsWith("Hair"))
                                {var v=skin.transform.TransformPoint(vertices[i]);if(v.y<proneHairFloor){proneHairFloor=v.y;diagnostic.Add("lowest="+v.ToString("F4")+" bone="+skin.bones[weights[i].boneIndex0].name+" weight="+weights[i].weight0);}}
                            UnityEngine.Object.DestroyImmediate(mesh);
                        }
                        File.WriteAllLines(Output+"/prone-floor-"+fps+".txt",diagnostic);
                    }
                }
                if(maxLengthError>.0001f)throw new Exception(scenario+" hair bone stretched "+maxLengthError);
                if(proneHairFloor<-.01f)throw new Exception("Prone skinned hair penetrates floor: "+proneHairFloor);
                rows.Add("PASS "+scenario+" fps="+fps+" frames="+frames+" maxFrameAngle="+maxAngle.ToString("F3")+" maxLocalDisplacement="+maxDisplacement.ToString("F4")+" lengthError="+maxLengthError.ToString("F6")+" finalSecondFrameAngle="+settledAngle.ToString("F3")+(proneHairFloor<100?" proneHairSkinFloor="+proneHairFloor.ToString("F4"):""));
            }
        }
        typeof(AuthoredLocomotion).GetMethod("OnDestroy",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(actor.visual.GetComponent<AuthoredLocomotion>(),null);
        UnityEngine.Object.DestroyImmediate(host);UnityEngine.Object.DestroyImmediate(floor);UnityEngine.Object.DestroyImmediate(floorMaterial);
    }
}
