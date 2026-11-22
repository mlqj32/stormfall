using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Stormfall;

// Small isolated physics fixtures only: no world, match simulation or bot updates.
[InitializeOnLoad]
public static class CombatPresentationCheck
{
    const string Pending="storm.combat.presentation.check";
    const string Folder="Validation/CombatPresentation";
    const BindingFlags Flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    static int checks;static StormGame game;static GameObject fixture;
    static CombatPresentationCheck(){EditorApplication.playModeStateChanged+=OnPlay;}
    public static void Run()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        SessionState.SetBool(Pending,true);EditorApplication.EnterPlaymode();
    }
    static void OnPlay(PlayModeStateChange state)
    {if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(Pending,false)){SessionState.SetBool(Pending,false);EditorApplication.delayCall+=Checks;}}
    static void Check(bool ok,string label){checks++;if(!ok)throw new Exception("COMBAT_CHECK_FAIL "+label);Debug.Log("COMBAT_CHECK_PASS "+label);}
    static void Set(object target,string field,object value)=>target.GetType().GetField(field,Flags).SetValue(target,value);
    static object Call(object target,string method,params object[] args)=>target.GetType().GetMethod(method,Flags).Invoke(target,args);
    static GameObject New(string name,Vector3 at)
    {var go=new GameObject(name);go.transform.SetParent(fixture.transform);go.transform.position=at;return go;}
    static Combatant Actor(string name,Vector3 at)
    {
        var a=New(name,at).AddComponent<Combatant>();a.callsign=name;a.armor=0;a.deployment=DeploymentStage.Landed;
        a.motor=a.gameObject.AddComponent<CharacterController>();a.motor.height=1.8f;a.motor.radius=.34f;a.motor.center=Vector3.up*.9f;
        return a;
    }
    static RoverVehicle Rover(Vector3 at)
    {
        var r=New("Controller-only rover",at).AddComponent<RoverVehicle>();
        var motor=r.gameObject.AddComponent<CharacterController>();motor.height=1.8f;motor.radius=.93f;motor.center=Vector3.up*.9f;motor.stepOffset=.45f;
        Set(r,"motor",motor);Set(r,"body",New("Chassis",at).transform);Set(r,"dust",10000f);return r;
    }
    static GameObject Wall(Vector3 at,Vector3 size)
    {var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.transform.SetParent(fixture.transform);go.transform.position=at;go.transform.localScale=size;return go;}
    static void Checks()
    {
        Directory.CreateDirectory(Folder);bool had=PlayerPrefs.HasKey(PlayerProfile.Key);string previous=PlayerPrefs.GetString(PlayerProfile.Key,"");int exit=1;
        try
        {
            fixture=new GameObject("Small combat presentation fixtures");
            var root=New("Inactive director",Vector3.zero);root.SetActive(false);game=root.AddComponent<StormGame>();StormGame.I=game;game.state=MatchState.Playing;game.automated=true;
            Check(PlayerProfile.Clean("  <风暴>\n先锋  ")=="风暴先锋","nickname control and markup cleanup");
            Check(PlayerProfile.Clean(" \t")=="先锋"&&PlayerProfile.Clean(new string('甲',30)).Length==16,"nickname defaults and length limit");
            PlayerProfile.Save("星河旅人");Check(PlayerProfile.Name=="星河旅人","nickname survives preference reload");
            var names=new HashSet<string>();for(int i=0;i<100;i++)names.Add(PlayerProfile.BotName(i,82117));Check(names.Count==100,"100 unique stable AI nicknames");
            foreach(var w in Weapon.All){Check(CrosshairStyle.For(w)!=CrosshairStyle.Shape.Unarmed,"weapon crosshair "+w.name);Check(CrosshairStyle.Gap(w,8,false,.2f)>CrosshairStyle.Gap(w,0,true,0),"movement recoil and aim gap "+w.name);}
            var pilot=New("Inactive pilot",new Vector3(0,20,-20));pilot.SetActive(false);var driver=pilot.AddComponent<PlayerAgent>();driver.callsign="驾驶员";driver.deployment=DeploymentStage.Landed;
            var r=Rover(new Vector3(0,20,0));var victim=Actor("测试目标",new Vector3(0,20,2));r.speed=20;
            Physics.SyncTransforms();Check(r.SweepRoadkill(Vector3.forward*2)==0&&!victim.dead,"unoccupied moving vehicle cannot kill");
            r.driver=driver;r.speed=3;Check(r.SweepRoadkill(Vector3.forward*2)==0&&!victim.dead,"low speed bump cannot kill");
            r.speed=20;victim.vestLevel=3;victim.vestDurability=0;victim.armor=200; // Armor must not prevent an occupied high speed kill.
            // Shield FX is intentionally absent in this fixture; use intact vest without legacy energy shield.
            victim.armor=0;victim.vestDurability=250;
            Check(r.SweepRoadkill(Vector3.forward*2)==1&&victim.dead&&!victim.motor.enabled,"driven vehicle kills through level 3 armor and clears controller");
            Check(game.killfeed[game.killfeed.Count-1].Contains("载具碾压"),"roadkill attribution");
            var rear=Actor("倒车目标",new Vector3(0,20,-2));r.speed=-9;Physics.SyncTransforms();Check(r.SweepRoadkill(Vector3.back*2)==1&&rear.dead,"reverse runover");
            var behind=Actor("墙后目标",new Vector3(0,20,4));var wall=Wall(new Vector3(0,21,1.5f),new Vector3(5,4,.3f));r.speed=20;Physics.SyncTransforms();Check(r.SweepRoadkill(Vector3.forward*5)==0&&!behind.dead,"wall prevents runover through cover");UnityEngine.Object.DestroyImmediate(wall);
            var arena=New("Score fixture",Vector3.zero).AddComponent<TeamArena>();game.arena=arena;driver.team=0;behind.team=0;
            Check(!r.CanRunOver(behind),"friendly team cannot be run over");behind.team=1;behind.protectedUntil=Time.time+100;Physics.SyncTransforms();Check(r.SweepRoadkill(Vector3.forward*5)==0&&!behind.dead,"arena spawn protection survives runover");
            Set(arena,"game",game);CheckScores(arena,driver,behind);game.arena=null;
            var wet=Rover(new Vector3(3000,-2,3000));wet.driver=driver;var bed=Wall(new Vector3(3000,-9,3000),new Vector3(100,1,100));Physics.SyncTransforms();float oldY=wet.transform.position.y;
            for(int i=0;i<40;i++)wet.Drive(1,0,false,.05f);
            Check(wet.transform.position.y<oldY-.8f&&wet.transform.position.z>3001,"submerged vehicle sinks and drives along real colliders");
            Check(wet.speed>0&&wet.speed<5&&wet.health==450,"water crawl speed and no artificial shoreline damage");
            var shooter=Actor("弹道测试",new Vector3(100,20,0));var target=Actor("弹道目标",new Vector3(100,20,15));
            var head=New("Head trigger",target.transform.position+Vector3.up*1.52f);head.transform.SetParent(target.transform);target.headHitbox=head.AddComponent<SphereCollider>();target.headHitbox.radius=.23f;target.headHitbox.isTrigger=true;
            Physics.SyncTransforms();Vector3 muzzle=shooter.Eye+Vector3.forward*.6f;
            Check(CombatShot.Resolve(shooter,shooter.Eye,Vector3.forward,muzzle,100,out var hit,out _,out _)&&hit.collider.GetComponentInParent<Combatant>()==target,"shots ignore own controller and preserve head hitbox");
            var cover=Wall(new Vector3(100,21.15f,.35f),new Vector3(1,2,.12f));Physics.SyncTransforms();var safe=CombatShot.SafeMuzzle(shooter,muzzle);
            Check(safe.z<.3f,"muzzle cannot be placed through nearby wall");
            Check(CombatShot.Resolve(shooter,new Vector3(101.5f,22,-3),(target.Eye-new Vector3(101.5f,22,-3)).normalized,safe,100,out hit,out _,out _)&&hit.collider==cover.GetComponent<Collider>(),"third person camera visibility cannot shoot through muzzle cover");
            UnityEngine.Object.DestroyImmediate(cover);
            Check(!CombatShot.Resolve(shooter,shooter.Eye,Vector3.forward,muzzle,5,out _,out var end,out _)&&Vector3.Distance(muzzle,end)<=5.01f,"range cap remains enforced");
            StormFX.TracerSegment(Vector3.zero,Vector3.forward*400,.2f,800,out var tail,out var tip);Check(Mathf.Abs(tip.z-160)<.001f&&Mathf.Abs(tip.z-tail.z-5)<.001f,"tracer advances with short segment rather than full beam");
            StormFX.TracerSegment(Vector3.zero,Vector3.forward*3,1,800,out tail,out tip);Check(tip.z==3&&tail.z==0,"short tracer never overshoots impact");
            CheckFeed(driver,target);CheckDeath();
            game.player=driver;game.arena=arena;game.Finish(true);Check(game.state==MatchState.Finished&&game.ResultAge<.1f&&game.GetComponent<ResultCamera>(),"results transition starts on final score");
            var camera=New("Result camera",new Vector3(0,23,-5)).AddComponent<Camera>();camera.enabled=false;game.cam=camera;game.state=MatchState.Menu;Vector3 before=camera.transform.position;Call(game.GetComponent<ResultCamera>(),"LateUpdate");Check(camera.transform.position==before,"result camera stops outside result state");
            File.WriteAllText(Folder+"/checks.txt","COMBAT_PRESENTATION_PASS checks="+checks+" failed=0\nSmall isolated play mode fixtures; no full map, match or performance load.\n");Debug.Log("COMBAT_PRESENTATION_PASS checks="+checks);exit=0;
        }
        catch(Exception e){Debug.LogException(e);File.WriteAllText(Folder+"/checks.txt","FAIL "+e);}
        finally{if(had)PlayerPrefs.SetString(PlayerProfile.Key,previous);else PlayerPrefs.DeleteKey(PlayerProfile.Key);PlayerPrefs.Save();EditorApplication.Exit(exit);}
    }
    static void CheckScores(TeamArena arena,Combatant driver,Combatant victim)
    {
        var type=typeof(TeamArena).GetNestedType("Slot",BindingFlags.NonPublic);var slots=(IList)typeof(TeamArena).GetField("slots",Flags).GetValue(arena);
        for(int i=0;i<10;i++){var slot=Activator.CreateInstance(type,true);Set(slot,"team",i/5);Set(slot,"index",i%5);Set(slot,"name",i==0?"驾驶员":PlayerProfile.BotName(i,5));Set(slot,"kills",i);Set(slot,"deaths",i%3);Set(slot,"player",i==0);slots.Add(slot);}
        Check(arena.ScoreEntries(0).Count==5&&arena.ScoreEntries(1).Count==5,"both teams keep all 10 scoreboard entries");
        Check(arena.ScoreEntries(1)[0].kills==9&&arena.ScoreEntries(1)[4].kills==5,"scoreboard sorts by kills");
        var first=slots[0];Set(first,"actor",driver);driver.kills=6;Check(arena.ScoreEntries(0)[0].kills==6&&arena.ScoreEntries(0)[0].player,"live player scores highlighted and current");
        Set(first,"kills",6);Set(first,"deaths",2);Set(first,"actor",null);Check(arena.ScoreEntries(0)[0].kills==6&&arena.ScoreEntries(0)[0].deaths==2&&arena.ScoreEntries(0)[0].name=="驾驶员","scores and nickname retained while awaiting respawn");
    }
    static void CheckFeed(Combatant source,Combatant victim)
    {
        game.killfeed.Clear();game.ResetMatchPresentation();
        Check(StormGame.EliminationText(victim,source,false,"破片手雷").Contains("驾驶员 使用 破片手雷 淘汰 弹道目标"),"grenade cause overrides equipped weapon");
        for(int i=0;i<6;i++)game.RecordElimination(victim,source,false,"M416");Check(game.killfeed.Count==4&&game.killfeedTimes.Count==4,"feed is capped at four compact entries");
        game.killfeedTimes[0]=Time.unscaledTime-7;game.TickKillfeed();Check(game.killfeed.Count==3&&game.killfeedTimes.Count==3,"feed expires oldest entry independently");
        game.arena=null;Check(StormGame.EliminationText(victim,null,false,"电磁风暴").Contains("电磁风暴"),"environmental death retains cause");
    }
    static void CheckDeath()
    {
        var actor=Actor("Single character death rig",new Vector3(200,0,200));
        var prefab=Resources.Load<GameObject>("Stormfall/Characters/AnimeFemale_A");Check(prefab,"single existing character resource available");
        var model=UnityEngine.Object.Instantiate(prefab,actor.transform);model.transform.localPosition=Vector3.zero;actor.visual=model.transform;
        var animator=model.GetComponentInChildren<Animator>();float headHeight=model.transform.InverseTransformPoint(animator.GetBoneTransform(HumanBodyBones.Head).position).y;model.transform.localScale=Vector3.one*(1.58f/headHeight);
        foreach(var behaviour in model.GetComponentsInChildren<MonoBehaviour>())behaviour.enabled=false;
        var rig=new FemaleCharacterRig(actor,animator);typeof(Combatant).GetProperty("CharacterRig").SetValue(actor,rig);
        var death=actor.gameObject.AddComponent<DeathMotion>();Quaternion initial=model.transform.localRotation;death.Begin(actor,null);death.Sample(0);Check(Quaternion.Angle(initial,model.transform.localRotation)<.01f,"death starts from exact live pose");
        float previousAngle=0;for(int i=1;i<=21;i++){death.Sample(i*.05f);float angle=Quaternion.Angle(initial,model.transform.localRotation);Check(angle>=previousAngle-.01f&&angle-previousAngle<10,"smooth monotonic collapse "+i);previousAngle=angle;foreach(var joint in model.GetComponentsInChildren<Transform>())if(float.IsNaN(joint.position.x)||float.IsInfinity(joint.position.y))throw new Exception("nonfinite death bone");}
        Check(previousAngle>80,"death ends lying down");
        bool grounded=true;foreach(var direction in new[]{Vector3.back,Vector3.forward,Vector3.left,Vector3.right})
        {
            rig.DeathPose(1,direction);float min=float.PositiveInfinity,max=float.NegativeInfinity;
            foreach(var renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>()){var mesh=new Mesh();renderer.BakeMesh(mesh);foreach(var v in mesh.vertices){float y=renderer.transform.TransformPoint(v).y;min=Mathf.Min(min,y);max=Mathf.Max(max,y);}UnityEngine.Object.DestroyImmediate(mesh);}
            Debug.Log("COMBAT_DEATH_BOUNDS direction="+direction+" min="+min+" max="+max);grounded&=min>-.12f&&max<1.15f;
        }
        Check(grounded,"normalized fallen model stays near ground in all four fall directions");
        UnityEngine.Object.DestroyImmediate(actor.gameObject);
    }
}
