using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using Stormfall;
using VRM;

// One actor on a small floor. No map, opponents, AI or match simulation.
public static class LuoWeiAnimationAudit
{
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    public static void Run(PlayerAgent actor,Camera cam,string output=null,bool compact=false)
    {
        string folder=output??("Validation/LuoWeiImport/AnimationAudit/"+(Environment.GetCommandLineArgs().Contains("-auditBefore")?"Before":"After"));Directory.CreateDirectory(folder);
        var animator=actor.visual.GetComponent<Animator>();var rig=actor.CharacterRig;
        var cloth=actor.visual.GetComponent<LuoWeiSkirtMotion>();var springs=actor.visual.GetComponents<VRMSpringBone>();
        foreach(var spring in springs)spring.m_updateType=VRMSpringBone.SpringBoneUpdateType.Manual;
        var garment=actor.visual.GetComponent<CharacterGarmentMotion>();var keqing=actor.visual.GetComponent<KeqingGarmentMotion>();var kokomi=actor.visual.GetComponent<KokomiGarmentMotion>();
        var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);floor.name="Isolated audit floor";floor.transform.position=new Vector3(0,-.05f,0);floor.transform.localScale=new Vector3(12,.1f,12);
        var floorMaterial=new Material(Shader.Find("Standard")){color=new Color(.19f,.22f,.27f)};floor.GetComponent<Renderer>().sharedMaterial=floorMaterial;
        var rows=new List<string>();
        var modes=new[]{"locomotion","strafe-back","equip-switch","aim-reload","crouch-prone","heal-grenade","drive-exit","airborne","swim","death","shield-cancel","punch","jump-land","armed-stance"};
        Transform Bone(HumanBodyBones id)=>animator.GetBoneTransform(id);
        var wrists=new[]{Bone(HumanBodyBones.LeftHand),Bone(HumanBodyBones.RightHand)};
        var elbows=new[]{Bone(HumanBodyBones.LeftLowerArm),Bone(HumanBodyBones.RightLowerArm)};
        var allBones=actor.visual.GetComponentsInChildren<Transform>();
        foreach(string mode in modes)
        {
            actor.motor.enabled=false;actor.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
            actor.crouching=false;typeof(PlayerAgent).GetProperty("prone").SetValue(actor,false);actor.pitch=0;actor.reloadRemaining=0;actor.owned[0]=false;actor.handsSelected=true;actor.velocity=Vector3.zero;
            foreach(string name in new[]{"phase","smoothSpeed","crouchWeight","proneWeight","airWeight","armedWeight","turnLean","lastYaw","landingDip","lastVertical"})typeof(FemaleCharacterRig).GetField(name,Private).SetValue(rig,0f);
            typeof(FemaleCharacterRig).GetMethod("Reset",Private).Invoke(rig,null);
            typeof(FemaleCharacterRig).GetField("forwardWeight",Private).SetValue(rig,1f);
            typeof(AuthoredLocomotion).GetField("phase",Private).SetValue(actor.visual.GetComponent<AuthoredLocomotion>(),0f);
            actor.motor.height=1.8f;actor.motor.center=Vector3.up*.9f;actor.motor.enabled=true;Physics.SyncTransforms();actor.motor.Move(Vector3.down*.03f);
            for(int i=0;i<30;i++)rig.Ground(0,1f/60);
            // Preserve the imported rest pose. force=true would capture the
            // previous sequence's deformed hairstyle as the next bind pose.
            foreach(var spring in springs)spring.Setup();
            Quaternion[] previous=wrists.Select(t=>t.localRotation).ToArray();Vector3[] lastPosition=wrists.Select(t=>t.position).ToArray();
            float maxWristAngle=0,maxWristTravel=0,minFoot=100;int worstAngleFrame=0,grounded=0;
            for(int frame=0;frame<120;frame++)
            {
                float t=frame/119f;actor.velocity=Vector3.zero;actor.owned[0]=false;actor.crouching=false;bool prone=false;
                if(mode=="locomotion")actor.velocity=Vector3.forward*(frame<20?0:frame<50?4:frame<90?8.6f:0);
                if(mode=="strafe-back")actor.velocity=(frame<40?Vector3.right:frame<80?Vector3.left:Vector3.back)*4;
                if(mode=="equip-switch")actor.owned[0]=frame>=25&&frame<80;
                if(mode=="aim-reload") {actor.owned[0]=true;actor.pitch=frame<60?Mathf.Sin(frame/60f*Mathf.PI*2)*45:0;actor.reloadRemaining=frame>=60?actor.Current.reload*(1-(frame-60)/59f):0;}
                if(mode=="crouch-prone") {actor.crouching=frame>=20&&frame<50;prone=frame>=50&&frame<90;}
                if(mode=="armed-stance") {actor.owned[0]=true;actor.crouching=frame>=20&&frame<50;prone=frame>=50&&frame<90;}
                if(mode=="shield-cancel")actor.owned[0]=true;
                if(mode=="jump-land")
                {
                    float jump=Mathf.Clamp01((frame-20)/60f);actor.motor.enabled=false;
                    actor.transform.position=Vector3.up*(Mathf.Sin(jump*Mathf.PI)*.8f);actor.motor.enabled=true;
                    actor.velocity=new Vector3(0,frame>20&&frame<80?Mathf.Cos(jump*Mathf.PI)*2.5f:0,0);
                }
                actor.handsSelected=!actor.owned[0];actor.gun.gameObject.SetActive(actor.owned[0]);typeof(PlayerAgent).GetProperty("prone").SetValue(actor,prone);
                actor.motor.height=prone?.72f:actor.crouching?1.15f:1.8f;actor.motor.center=Vector3.up*(actor.motor.height*.5f);Physics.SyncTransforms();actor.motor.Move(Vector3.down*.005f);
                if(actor.motor.isGrounded)grounded++;
                if(mode=="drive-exit"&&frame<70)rig.DrivingPose(1f/60);
                else if(mode=="airborne"&&frame<100)rig.Airborne(frame<25?DeploymentStage.Aboard:frame<60?DeploymentStage.Freefall:DeploymentStage.Parachute,1f/60);
                else if(mode=="swim"&&frame<90)rig.Swim(frame/60f,1f/60);
                else if(mode=="death")rig.DeathPose(t,Vector3.back);
                else
                {
                    rig.Ground(actor.velocity.magnitude,1f/60);
                    if(mode=="heal-grenade"&&frame>=15&&frame<55)rig.EquipmentPose(0,(frame-15)/39f);
                    if(mode=="heal-grenade"&&frame>=65&&frame<105)rig.EquipmentPose(2,(frame-65)/39f);
                    if(mode=="shield-cancel"&&frame>=20&&frame<65)rig.EquipmentPose(1,(frame-20)/(2.2f*60));
                    if(mode=="punch")rig.Punch(frame<60,Mathf.Sin((frame%60)/59f*Mathf.PI));
                }
                actor.GetComponent<LuoWeiHairMotion>()?.Step(1f/60);
                cloth?.Evaluate();foreach(var spring in springs)spring.ManualUpdate(1f/60);
                garment?.Apply(1f/60);keqing?.Apply(1f/60);kokomi?.Apply(1f/60);
                foreach(var bone in allBones)
                    if(!float.IsFinite(bone.position.sqrMagnitude)||!float.IsFinite(bone.localRotation.x+bone.localRotation.y+bone.localRotation.z+bone.localRotation.w))throw new Exception(mode+" nonfinite bone "+bone.name);
                for(int side=0;side<2;side++)
                {
                    float angle=Quaternion.Angle(previous[side],wrists[side].localRotation);
                    if(frame>0&&angle>maxWristAngle){maxWristAngle=angle;worstAngleFrame=frame;}
                    if(frame>0)maxWristTravel=Mathf.Max(maxWristTravel,Vector3.Distance(lastPosition[side],wrists[side].position));
                    previous[side]=wrists[side].localRotation;lastPosition[side]=wrists[side].position;
                    if(!float.IsFinite(wrists[side].position.sqrMagnitude+elbows[side].position.sqrMagnitude))throw new Exception(mode+" nonfinite hand");
                }
                minFoot=Mathf.Min(minFoot,Bone(HumanBodyBones.LeftFoot).position.y,Bone(HumanBodyBones.RightFoot).position.y);
                int interval=mode=="equip-switch"||mode=="heal-grenade"?4:15;
                if(compact?(frame==48||frame==84):frame%interval==0||frame==119)
                {
                    cam.orthographicSize=1.18f;Vector3 center=new Vector3(0,.92f,0);
                    if(mode=="death")center=actor.visual.GetComponentInChildren<SkinnedMeshRenderer>().bounds.center;
                    cam.transform.position=center+new Vector3(2.2f,.3f,4);cam.transform.LookAt(center);
                    LuoWeiCharacterCheck.Capture(cam,folder+"/"+mode+"-"+frame.ToString("D3")+".png");
                    ValidateSkin(actor,mode,rows,frame);
                }
            }
            rows.Add(mode+" frames=120 maxWristAngle="+maxWristAngle.ToString("F2")+" worstFrame="+worstAngleFrame+" maxWristTravel="+maxWristTravel.ToString("F4")+" minimumFootY="+minFoot.ToString("F4")+" groundedFrames="+grounded);
            if(mode=="equip-switch"&&maxWristAngle>30)throw new Exception("Equip wrist discontinuity: "+maxWristAngle);
            if(mode=="drive-exit"&&maxWristTravel>.25f)throw new Exception("Driving transition discontinuity: "+maxWristTravel);
            if(mode=="airborne"&&maxWristTravel>.5f)throw new Exception("Airborne transition discontinuity: "+maxWristTravel);
        }
        File.WriteAllLines(folder+"/metrics.txt",rows);Debug.Log("LUOWEI_ANIMATION_AUDIT modes="+modes.Length+" frames="+modes.Length*120+" output="+folder);
        actor.motor.enabled=false;UnityEngine.Object.DestroyImmediate(floor);UnityEngine.Object.DestroyImmediate(floorMaterial);
    }
    static void ValidateSkin(PlayerAgent actor,string mode,List<string> rows,int frame)
    {
        float sole=100;
        foreach(var skin in actor.visual.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if(!skin.enabled)continue;
            var baked=new Mesh();skin.BakeMesh(baked);baked.RecalculateBounds();
            if(!float.IsFinite(baked.bounds.size.sqrMagnitude)||baked.bounds.size.magnitude>6)throw new Exception(mode+" invalid skin bounds "+skin.name);
            if(mode=="locomotion"&&frame==119)
            {
                var vertices=baked.vertices;var weights=skin.sharedMesh.boneWeights;var animator=actor.visual.GetComponent<Animator>();
                var lf=animator.GetBoneTransform(HumanBodyBones.LeftFoot);var rf=animator.GetBoneTransform(HumanBodyBones.RightFoot);
                for(int i=0;i<vertices.Length&&i<weights.Length;i++)
                {var w=weights[i];var bone=skin.bones[w.boneIndex0];if(w.weight0>.5f&&(bone==lf||bone==rf||bone.IsChildOf(lf)||bone.IsChildOf(rf)))sole=Mathf.Min(sole,skin.transform.TransformPoint(vertices[i]).y);}
            }
            UnityEngine.Object.DestroyImmediate(baked);
        }
        if(sole<100)rows.Add("settledIdle minimumSoleY="+sole.ToString("F4")+" (mesh, not ankle bone)");
    }
    public static void RunRoster(Camera cam)
    {
        var game=StormGame.I;
        var args=Environment.GetCommandLineArgs();int first=0,last=CharacterRoster.Names.Length-2;
        for(int i=0;i<args.Length-1;i++){if(args[i]=="-rosterFirst")first=int.Parse(args[i+1]);if(args[i]=="-rosterLast")last=int.Parse(args[i+1]);}
        for(int index=first;index<=last;index++)
        {
            var actor=new GameObject("Sequential animation audit "+CharacterRoster.Names[index]).AddComponent<PlayerAgent>();actor.enabled=false;
            actor.modelIndexOverride=index;actor.deployment=DeploymentStage.Landed;actor.handsSelected=true;
            actor.motor=actor.gameObject.AddComponent<CharacterController>();actor.motor.height=1.8f;actor.motor.center=Vector3.up*.9f;actor.motor.enabled=false;
            actor.BuildSoldier();actor.isPlayer=true;game.player=actor;
            if(actor.FemaleModelIndex!=index||!actor.CharacterRig.UsesAuthoredLocomotion)throw new Exception("Wrong roster spawn "+index);
            Run(actor,cam,"Validation/LuoWeiImport/AnimationAudit/Roster/"+index.ToString("D2")+"-"+CharacterRoster.Sources[index],true);
            typeof(AuthoredLocomotion).GetMethod("OnDestroy",Private).Invoke(actor.visual.GetComponent<AuthoredLocomotion>(),null);
            var batch=game.GetComponent<CharacterSpringBatch>();if(batch){typeof(CharacterSpringBatch).GetMethod("OnDestroy",Private).Invoke(batch,null);UnityEngine.Object.DestroyImmediate(batch);}
            UnityEngine.Object.DestroyImmediate(actor.gameObject);
            Debug.Log("ROSTER_ANIMATION_PASS index="+index+" name="+CharacterRoster.Names[index]);
        }
    }
}
