using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Stormfall;

// At most three real rovers on a small flat/slope fixture, without maps or matches.
[InitializeOnLoad]
public static class VehicleContactCheck
{
    const BindingFlags Flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    const string Pending="storm.vehicle.contacts",Folder="Validation/VehicleContacts";
    static readonly List<string> results=new List<string>();static GameObject fixture;static StormGame game;static readonly List<RoverVehicle> cars=new List<RoverVehicle>();
    static VehicleContactCheck(){EditorApplication.playModeStateChanged+=OnPlay;}
    public static void Run(){EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);SessionState.SetBool(Pending,true);EditorApplication.EnterPlaymode();}
    static void OnPlay(PlayModeStateChange state){if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(Pending,false)){SessionState.SetBool(Pending,false);EditorApplication.delayCall+=Checks;}}
    static void Check(bool ok,string label){results.Add((ok?"PASS ":"FAIL ")+label);if(!ok)throw new Exception(label);}
    static void Set(object o,string name,object value)=>o.GetType().GetField(name,Flags).SetValue(o,value);
    static object Call(object o,string name,params object[] args)=>o.GetType().GetMethod(name,Flags).Invoke(o,args);
    static Vector3 At(float x,float z,float y=0)=>new Vector3(x,100+y,z);
    static RoverVehicle Car(Vector3 p,float yaw=0)
    {var c=RoverVehicle.Spawn(p,fixture.transform);Set(c,"dust",1000000f);c.health=100000;c.transform.rotation=Quaternion.Euler(0,yaw,0);cars.Add(c);return c;}
    static void ClearCars(){foreach(var c in cars)if(c)UnityEngine.Object.DestroyImmediate(c.gameObject);cars.Clear();Physics.SyncTransforms();}
    static bool Overlap(RoverVehicle a,RoverVehicle b,float allowance=.04f)
    {
        if(Mathf.Abs(a.transform.position.y-b.transform.position.y)>2.28f)return false;
        Vector3 delta=a.transform.position-b.transform.position;
        foreach(var axis in new[]{a.transform.right,a.transform.forward,b.transform.right,b.transform.forward})
        {
            float Radius(RoverVehicle c)=>Mathf.Abs(Vector3.Dot(c.transform.right,axis))*1.2f+Mathf.Abs(Vector3.Dot(c.transform.forward,axis))*2.15f;
            if(Mathf.Abs(Vector3.Dot(delta,axis))>=Radius(a)+Radius(b)-allowance)return false;
        }
        return true;
    }
    static void Frame(RoverVehicle c,float throttle,float steering,float dt){c.Drive(throttle,steering,true,dt);Physics.SyncTransforms();}
    static void Setup()
    {
        fixture=new GameObject("Tiny vehicle-pair fixture");var director=new GameObject("Inactive director");director.transform.SetParent(fixture.transform);director.SetActive(false);
        game=director.AddComponent<StormGame>();StormGame.I=game;game.state=MatchState.Playing;game.automated=true;game.matchRoot=fixture.transform;
        var provider=new GameObject("Inactive material provider");provider.transform.SetParent(fixture.transform);provider.SetActive(false);var w=provider.AddComponent<IslandWorld>();game.world=IslandWorld.I=w;
        w.dark=w.metal=w.gold=new Material(Shader.Find("Standard"));
        var floor=new GameObject("Flat fixture floor");floor.transform.SetParent(fixture.transform);floor.transform.position=new Vector3(0,99.5f,0);floor.AddComponent<BoxCollider>().size=new Vector3(300,1,300);
        var heights=new float[IslandLayout.Resolution*IslandLayout.Resolution];for(int i=0;i<heights.Length;i++)heights[i]=100;
        typeof(IslandLayout).GetField("heights",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,heights);typeof(IslandLayout).GetField("ready",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,true);
    }
    static void Checks()
    {
        Directory.CreateDirectory(Folder);int exit=1;var layout=IslandLayout.Capture();
        try
        {
            Setup();foreach(int fps in new[]{30,60,144}){Stationary(fps,false);Stationary(fps,true);HeadOn(fps);Crossing(fps);}
            Rotation();Landing(false);Landing(true);ExistingOverlap();Pileup();VerticalSeparation();WorldCollision();Impacts();
            Check(RoverVehicle.All.Count==0,"all fixture vehicles removed");
            File.WriteAllText(Folder+"/summary.txt","VEHICLE_CONTACT_PASS checks="+results.Count+" failed=0\nAt most three real rovers; no map, full match, character models or load test.\n");Debug.Log("VEHICLE_CONTACT_PASS checks="+results.Count);exit=0;
        }
        catch(Exception e){Debug.LogException(e);results.Add("FAIL "+e);File.WriteAllText(Folder+"/summary.txt","FAIL "+e);}
        finally{File.WriteAllLines(Folder+"/results.txt",results);ClearCars();if(fixture)UnityEngine.Object.DestroyImmediate(fixture);IslandLayout.Restore(layout);StormGame.I=null;IslandWorld.I=null;EditorApplication.Exit(exit);}
    }
    static void Stationary(int fps,bool reverse)
    {
        var a=Car(At(0,-12));var b=Car(At(0,0),reverse?180:0);if(reverse)a.transform.rotation=Quaternion.Euler(0,180,0);
        float maxY=0;int penetrations=0;float minDistance=100;
        for(int i=0;i<fps*4;i++){Frame(a,reverse?-1:1,0,1f/fps);maxY=Mathf.Max(maxY,a.transform.position.y-100);if(Overlap(a,b))penetrations++;minDistance=Mathf.Min(minDistance,Vector3.Distance(a.transform.position,b.transform.position));}
        Check(penetrations==0,"full chassis blocks parked car fps="+fps+" reverse="+reverse+" gap="+minDistance.ToString("F2"));
        Check(maxY<.2f&&Mathf.Abs(b.transform.position.y-100)<.1f,"no climbing under sustained throttle fps="+fps+" reverse="+reverse+" rise="+maxY.ToString("F3"));
        Check(Mathf.Abs(a.speed)<1&&a.transform.position.z< -4.25f,"blocked vehicle sheds speed without passing through fps="+fps+" reverse="+reverse);
        Check(!a.ClearAhead(Vector3.forward,6),"AI obstacle query still sees other controller fps="+fps+" reverse="+reverse);ClearCars();
    }
    static void HeadOn(int fps)
    {
        var a=Car(At(0,-15));var b=Car(At(0,15),180);int bad=0;float maxY=0;
        for(int i=0;i<fps*3;i++){Frame(a,1,0,1f/fps);Frame(b,1,0,1f/fps);if(Overlap(a,b))bad++;maxY=Mathf.Max(maxY,Mathf.Max(a.transform.position.y,b.transform.position.y)-100);}
        Check(bad==0&&a.transform.position.z<b.transform.position.z,"head-on driven pair remains separated fps="+fps);
        Check(maxY<.2f,"head-on pair never stacks fps="+fps+" rise="+maxY.ToString("F3"));ClearCars();
    }
    static void Crossing(int fps)
    {
        var a=Car(At(0,-14));var b=Car(At(-14,0),90);int bad=0;float maxY=0;
        for(int i=0;i<fps*3;i++){Frame(a,1,i>fps?.3f:0,1f/fps);Frame(b,1,0,1f/fps);if(Overlap(a,b))bad++;maxY=Mathf.Max(maxY,Mathf.Max(a.transform.position.y,b.transform.position.y)-100);}
        Check(bad==0&&maxY<.2f,"crossing/side swipe respects both rotated chassis fps="+fps);ClearCars();
    }
    static void Rotation()
    {
        var a=Car(At(0,0));var b=Car(At(2.5f,0));int bad=0;
        for(int i=0;i<120;i++){a.speed=8;Frame(a,.2f,1,1f/60);if(Overlap(a,b))bad++;}
        Check(bad==0,"steering beside parked car cannot swing chassis through it");ClearCars();
        a=Car(At(0,-12));b=Car(At(0,0));a.speed=40;Frame(a,1,0,.5f);
        Check(!Overlap(a,b)&&a.transform.position.z< -4.25f&&a.transform.position.y<100.2f,"long frame/high speed cannot tunnel or climb");ClearCars();
    }
    static void Landing(bool wreck)
    {
        var lower=Car(At(0,0));var upper=Car(At(0,0,5));upper.wrecked=wreck;float maxY=upper.transform.position.y;
        for(int i=0;i<240;i++){Call(upper,"SettleUndrivenVehicle",1f/60);Physics.SyncTransforms();}
        Check(!Overlap(upper,lower)&&upper.transform.position.y<100.2f,"falling car is displaced sideways and reaches terrain wreck="+wreck);
        Check(lower.transform.position.y<100.1f&&upper.transform.position.y<=maxY,"landing never raises supporting car wreck="+wreck);ClearCars();
    }
    static void ExistingOverlap()
    {
        var a=Car(At(0,0));var b=Car(At(0,0));Frame(a,0,0,.02f);
        Check(!Overlap(a,b)&&Mathf.Abs(a.transform.position.y-b.transform.position.y)<.2f,"existing same-height overlap resolves horizontally a="+a.transform.position+" b="+b.transform.position);ClearCars();
        a=Car(At(0,0));b=Car(At(0,0,1.85f));for(int i=0;i<180;i++){Call(b,"SettleUndrivenVehicle",1f/60);Physics.SyncTransforms();}
        Check(!Overlap(a,b)&&b.transform.position.y<100.2f,"existing roof-perched car cannot remain stacked");ClearCars();
    }
    static void Pileup()
    {
        var a=Car(At(0,-16));var b=Car(At(0,-5));var c=Car(At(0,2));int bad=0;
        for(int i=0;i<240;i++){Frame(a,1,0,1f/60);Frame(b,1,0,1f/60);if(Overlap(a,b)||Overlap(b,c)||Overlap(a,c))bad++;}
        Check(bad==0&&a.transform.position.y<100.2f&&b.transform.position.y<100.2f,"three-car pileup cannot merge or stack");ClearCars();
    }
    static void VerticalSeparation()
    {
        var a=Car(At(0,-8));var b=Car(At(0,0,8));for(int i=0;i<150;i++)Frame(a,1,0,1f/60);
        Check(a.transform.position.z>4&&Mathf.Abs(b.transform.position.x)<.01f,"vehicle under high bridge is not blocked by car above it");ClearCars();
    }
    static void WorldCollision()
    {
        var wall=new GameObject("Scenery wall");wall.transform.SetParent(fixture.transform);wall.transform.position=At(0,0,2);wall.AddComponent<BoxCollider>().size=new Vector3(10,4,.3f);
        var a=Car(At(0,-10));for(int i=0;i<180;i++)Frame(a,1,0,1f/60);
        Check(a.transform.position.z< -1&&a.transform.position.y<100.2f,"scenery wall collision remains active");ClearCars();UnityEngine.Object.DestroyImmediate(wall);
    }
    static T Actor<T>(Vector3 p) where T:Combatant
    {
        var o=new GameObject("Primitive driver");o.transform.SetParent(fixture.transform);o.transform.position=p;o.SetActive(false);var actor=o.AddComponent<T>();actor.enabled=false;actor.deployment=DeploymentStage.Landed;
        actor.motor=o.AddComponent<CharacterController>();actor.motor.height=1.8f;actor.motor.radius=.34f;actor.motor.center=Vector3.up*.9f;
        actor.water=o.AddComponent<WaterMotion>();actor.water.owner=actor;actor.water.enabled=false;o.SetActive(true);game.actors.Add(actor);return actor;
    }
    static void Impacts()
    {
        var a=Car(At(0,-10));var b=Car(At(0,0));var pilot=Actor<PlayerAgent>(At(2,-10));var bot=Actor<BotAgent>(At(2,0));
        Check(a.Enter(pilot)&&b.EnterBot(bot),"player and AI board real fixture cars");a.speed=30;float first=a.health,second=b.health;Frame(a,1,0,.25f);
        Check(a.health<first&&b.health<second&&bot.VehicleAttacksObserved>0,"swept chassis impact damages both cars and alerts AI driver");
        first=a.health;second=b.health;for(int i=0;i<20;i++)Frame(a,1,0,1f/60);
        Check(a.health==first&&b.health==second,"resting throttle does not repeatedly apply full-speed crash damage");
        Check(!Overlap(a,b)&&a.transform.position.y<100.2f,"occupied pair remains on terrain after impact");
        game.actors.Clear();UnityEngine.Object.DestroyImmediate(pilot.gameObject);UnityEngine.Object.DestroyImmediate(bot.gameObject);ClearCars();
        a=Car(At(0,-12));b=Car(At(0,0));b.wrecked=true;for(int i=0;i<120;i++)Frame(a,1,0,1f/60);
        Check(!Overlap(a,b)&&a.transform.position.z< -4.25f,"wreck remains solid to live vehicles");ClearCars();
    }
}
