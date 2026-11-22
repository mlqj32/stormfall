using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Stormfall;

// Individual production landmarks, never a generated map or full match.
[InitializeOnLoad]
public static class SceneryCollisionCheck
{
    const BindingFlags Flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    const string Pending="storm.scenery.collision",Folder="Validation/SceneryCollision";
    static readonly List<string> results=new List<string>();
    static GameObject fixture;static IslandWorld world;static object sector;
    static SceneryCollisionCheck(){EditorApplication.playModeStateChanged+=OnPlay;}
    public static void Run(){EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);SessionState.SetBool(Pending,true);EditorApplication.EnterPlaymode();}
    static void OnPlay(PlayModeStateChange state){if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(Pending,false)){SessionState.SetBool(Pending,false);EditorApplication.delayCall+=Checks;}}
    static void Check(bool ok,string text){results.Add((ok?"PASS ":"FAIL ")+text);if(!ok)throw new Exception(text);}
    static void Set(object o,string name,object value)=>o.GetType().GetField(name,Flags).SetValue(o,value);
    static object Call(object o,string name,params object[] args)=>o.GetType().GetMethod(name,Flags).Invoke(o,args);
    static void Create(int biome,int district)
    {
        fixture=new GameObject("One scenery fixture");world=fixture.AddComponent<IslandWorld>();world.enabled=false;
        Set(world,"<MapVariant>k__BackingField",biome);
        var type=typeof(IslandWorld).GetNestedType("Sector",BindingFlags.NonPublic);sector=Activator.CreateInstance(type,true);Set(sector,"root",fixture);
        var sectors=(IList)typeof(IslandWorld).GetField("sectors",Flags).GetValue(world);for(int i=0;i<256;i++)sectors.Add(sector);
        IslandLayout.Landmarks[district]=new Vector3(0,100,0);Call(world,"BuildLandmark",district);Physics.SyncTransforms();Navigator.Build(world);
    }
    static void Clear(){if(fixture)UnityEngine.Object.DestroyImmediate(fixture);fixture=null;world=null;}
    static Vector3 P(float x,float y,float z)=>new Vector3(x,100+y,z);
    static void Controller(Vector3 from,Vector3 to,bool blocked,string name)
    {
        var o=new GameObject("Controller probe");o.transform.position=from;var motor=o.AddComponent<CharacterController>();motor.height=1.8f;motor.radius=.34f;motor.center=Vector3.up*.9f;motor.skinWidth=.03f;motor.stepOffset=.3f;
        Physics.SyncTransforms();Vector3 step=(to-from)/120;for(int i=0;i<120;i++)motor.Move(step);
        float remaining=Vector3.Distance(o.transform.position,to);Check(blocked?remaining>1:remaining<.08f,name+" controller remaining="+remaining.ToString("F2"));UnityEngine.Object.DestroyImmediate(o);
    }
    static void Solid(Vector3 from,Vector3 to,string name)
    {
        Check(Physics.Linecast(from,to,out var hit,~0,QueryTriggerInteraction.Ignore)&&hit.collider is MeshCollider,name+" projectile hits visible surface");
        Check(!Navigator.Sight(from,to),name+" blocks AI sight");
        Check(Physics.SphereCast(from,.12f,(to-from).normalized,out _,Vector3.Distance(from,to),~0,QueryTriggerInteraction.Ignore),name+" grenade sweep hits surface");
        Controller(from-Vector3.up*.8f,to-Vector3.up*.8f,true,name);
    }
    static void Checks()
    {
        Directory.CreateDirectory(Folder);int exit=1;var saved=IslandLayout.Capture();
        try
        {
            StormGame.I=null;IslandLayout.Landmarks=new Vector3[25];
            var starts=new[]{P(5,1,-12),P(-10,8,0),P(0,18,-10),P(14,13,-8),P(-8,1,0)};
            var ends=new[]{P(5,1,8),P(27,8,0),P(0,18,10),P(14,13,8),P(-3,1,0)};
            for(int d=0;d<5;d++){Create(0,d);Solid(starts[d],ends[d],"island landmark "+d);if(d==3){Controller(P(0,.05f,-8),P(0,.05f,8),false,"gantry central passage");Check(!world.Blocked(P(0,0,0)),"gantry has no invisible foundation footprint");}Clear();}
            for(int d=0;d<3;d++)
            {
                Create(1,d);
                Solid(d==0?P(-10,9,0):d==1?P(0,8,-10):P(0,3,-15),d==0?P(10,9,0):d==1?P(0,8,10):P(0,3,15),"desert landmark "+d);
                if(d==1){Check(Physics.Raycast(P(-14,30,0),Vector3.down,out var cap,40)&&Mathf.Abs(cap.point.y-113.7f)<.02f,"pillar cap supports landings");}
                Clear();
            }
            for(int d=0;d<3;d++)
            {
                Create(2,d);Solid(d==0?P(-15,.7f,0):d==1?P(4,5,-8):P(6,6,-8),d==0?P(-8,.7f,0):d==1?P(4,5,8):P(6,6,8),"rainforest landmark "+d);
                if(d==0)
                {
                    for(int tier=0;tier<6;tier++){float x=9.5f-tier*1.25f;Check(Physics.Raycast(P(x,25,0),Vector3.down,out var hit,30)&&Mathf.Abs(hit.point.y-(100+(tier+1)*1.4f))<.02f,"shrine tier "+tier+" supports actual rendered top");}
                    Solid(P(-12,4.9f,0),P(-4,4.9f,0),"shrine upper side");
                    Check(!Navigator.Clear(P(-15,.05f,0),P(-8,.05f,0)),"AI path cannot enter shrine outer tiers");
                }
                if(d==1)Check(Physics.Raycast(P(0,25,0),Vector3.down,out var hit,30)&&hit.point.y>114,"canopy platform or roof supports landing");
                if(d==2){Controller(P(0,.05f,-8),P(0,.05f,8),false,"ruined gateway central passage");Check(!world.Blocked(P(0,0,0)),"gateway has no invisible foundation footprint");}
                Clear();
            }
            for(int d=0;d<3;d++){Create(3,d);float y=d==0?40:d==1?25:15;Solid(P(0,y,-12),P(0,y,12),"urban landmark "+d);Clear();}
            PropChecks();
            File.WriteAllText(Folder+"/summary.txt","SCENERY_COLLISION_PASS checks="+results.Count+" failed=0\n14 individual landmark variants plus small props; no generated map, match or load test.\n");Debug.Log("SCENERY_COLLISION_PASS checks="+results.Count);exit=0;
        }
        catch(Exception e){Debug.LogException(e);results.Add("FAIL "+e);File.WriteAllText(Folder+"/summary.txt","FAIL "+e);}
        finally{File.WriteAllLines(Folder+"/results.txt",results);Clear();IslandLayout.Restore(saved);IslandWorld.I=null;EditorApplication.Exit(exit);}
    }
    static void PropChecks()
    {
        Create(2,2);foreach(var c in fixture.GetComponentsInChildren<Collider>())c.enabled=false;
        var model=new MeshDraft();model.Box(new Vector3(.3f,.7f,-.2f),new Vector3(1.4f,1.4f,1.2f));Mesh mesh=model.Finish("offset crate fixture");
        var visual=new VisualModel{lods=new[]{new VisualLod{parts=new[]{new VisualMeshPart{mesh=mesh}}}}};Set(world,"scannedCrate",visual);
        Quaternion rotation=Quaternion.Euler(0,37,0);Call(world,"AddYardCrate",sector,P(30,0,0),rotation);Physics.SyncTransforms();
        Vector3 center=P(30,0,0)+rotation*mesh.bounds.center,dir=rotation*Vector3.forward;
        Check(Physics.Linecast(center-dir*3,center+dir*3),"rotated instanced crate blocks bullets");Controller(center-dir*3-Vector3.up*.6f,center+dir*3-Vector3.up*.6f,true,"rotated crate");
        var draft=new MeshDraft(true);draft.Beam(P(50,0,0),P(50,6.5f,0),.075f,10);draft.Beam(P(50,6.5f,0),P(48.4f,6.5f,0),.06f,8);
        Call(world,"MeshObject","Production lamp geometry probe",draft.Finish("lamp fixture"),null,fixture.transform,Vector3.zero,true);Physics.SyncTransforms();
        Check(Physics.Linecast(P(49,1,0),P(51,1,0)),"lamp post blocks bullets");Controller(P(49,0,0),P(51,0,0),true,"lamp post");
        Check(Physics.Raycast(P(50,8,0),Vector3.down,out var cap,10)&&cap.point.y>106.4f,"closed beam end supports collision");
        foreach(var step in world.PrepareMenuPhysics()){}Check(fixture.GetComponentsInChildren<Collider>().Length>0&&!Physics.Linecast(center-dir*3,center+dir*3),"menu disables new prop colliders");
        world.SetMenuPhysics(false);Physics.SyncTransforms();Check(Physics.Linecast(center-dir*3,center+dir*3),"game restores new prop colliders");
        UnityEngine.Object.DestroyImmediate(mesh);Clear();
    }
}
