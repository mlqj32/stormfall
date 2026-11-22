using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Stormfall;

[InitializeOnLoad]
public static class CeilingGrenadeCheck
{
    const string Pending="storm.ceiling.grenade.check",Folder="Validation/CeilingGrenade";
    const BindingFlags Flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    static GameObject fixture;static StormGame game;static readonly List<string> results=new List<string>();
    static bool baseline;
    static CeilingGrenadeCheck(){EditorApplication.playModeStateChanged+=OnPlay;}
    public static void Run(){Start(false);}
    public static void Baseline(){Start(true);}
    static void Start(bool audit){EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);SessionState.SetBool(Pending,true);SessionState.SetBool(Pending+".baseline",audit);EditorApplication.EnterPlaymode();}
    static void OnPlay(PlayModeStateChange state){if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(Pending,false)){SessionState.SetBool(Pending,false);baseline=SessionState.GetBool(Pending+".baseline",false);EditorApplication.delayCall+=Checks;}}
    static void Check(bool ok,string text){results.Add((ok?"PASS ":"FAIL ")+text);if(!ok)throw new Exception(text);}
    static void Set(object o,string field,object value)=>o.GetType().GetField(field,Flags).SetValue(o,value);
    static object Call(object o,string method,params object[] args)=>o.GetType().GetMethod(method,Flags).Invoke(o,args);
    static GameObject New(string name,Vector3 p){var o=new GameObject(name);o.transform.SetParent(fixture.transform);o.transform.position=p;return o;}
    static GameObject Box(string name,Vector3 p,Vector3 size){var o=New(name,p);var c=o.AddComponent<BoxCollider>();c.size=size;return o;}
    static PlayerAgent Player(Vector3 p)
    {
        var o=New("Controller-only player",p);o.SetActive(false);var a=o.AddComponent<PlayerAgent>();a.enabled=false;a.deployment=DeploymentStage.Landed;
        a.motor=o.AddComponent<CharacterController>();a.motor.height=1.8f;a.motor.radius=.34f;a.motor.center=Vector3.up*.9f;a.motor.skinWidth=.04f;a.motor.stepOffset=.35f;
        a.water=o.AddComponent<WaterMotion>();a.water.enabled=false;o.SetActive(true);return a;
    }
    static void Checks()
    {
        Directory.CreateDirectory(Folder);int exit=1;
        try
        {
            fixture=new GameObject("Isolated low-ceiling and grenade fixture");var director=New("Inactive game",Vector3.zero);director.SetActive(false);
            game=director.AddComponent<StormGame>();StormGame.I=game;game.state=MatchState.Playing;game.automated=true;game.matchRoot=fixture.transform;
            game.cam=New("Fixture camera",new Vector3(0,102,-6)).AddComponent<Camera>();game.cam.enabled=false;
            var p=Player(new Vector3(0,100.04f,0));Box("Floor",new Vector3(0,99.9f,0),new Vector3(50,.2f,50));
            var roof=Box("Thin upstairs slab",new Vector3(0,103.25f,0),new Vector3(30,.18f,30));Physics.SyncTransforms();
            if(baseline)BaselineJump(p,roof);else{MaterialsAndEffects();PrepareCameraPlayer(p);CeilingChecks(p,roof);GrenadeChecks();}
            if(!baseline)File.WriteAllText(Folder+"/summary.txt","CEILING_GRENADE_PASS checks="+results.Count+" failed=0\nOne room and one character. No map, match or load test.\n");
            Debug.Log((baseline?"CEILING_BASELINE":"CEILING_GRENADE_PASS")+" checks="+results.Count);exit=0;
        }
        catch(Exception e){Debug.LogException(e);results.Add("FAIL "+e);if(!baseline)File.WriteAllText(Folder+"/summary.txt","FAIL "+e);}
        finally{File.WriteAllLines(Folder+(baseline?"/baseline.txt":"/results.txt"),results);if(fixture)UnityEngine.Object.DestroyImmediate(fixture);StormGame.I=null;IslandWorld.I=null;StormFX.I=null;EditorApplication.Exit(exit);}
    }
    static void BaselineJump(PlayerAgent p,GameObject roof)
    {
        float maxCamera=-100,maxBody=-100;int crossed=0;var offset=Quaternion.Euler(8,0,0)*new Vector3(.75f,.25f,-3.5f);
        for(int n=0;n<3;n++)p.motor.Move(Vector3.down*.04f);
        Set(p,"gravity",8f);
        for(int frame=0;frame<90;frame++)
        {
            float vertical=frame==0?8:(float)typeof(PlayerAgent).GetField("gravity",Flags).GetValue(p)-24f/60;Set(p,"gravity",vertical);
            p.MoveGrounded(Vector3.zero,vertical,1f/60);Physics.SyncTransforms();
            Vector3 eye=p.transform.position+Vector3.up*1.66f;Vector3 camera=eye+offset.normalized*p.ThirdPersonDistance(eye,offset);
            maxBody=Mathf.Max(maxBody,p.transform.position.y+1.8f);maxCamera=Mathf.Max(maxCamera,camera.y);
            if(camera.y>roof.GetComponent<Collider>().bounds.min.y)crossed++;
        }
        results.Add("Baseline camera frames above ceiling="+crossed+" maxCamera="+maxCamera+" maxBodyTop="+maxBody+" ceilingBottom="+roof.GetComponent<Collider>().bounds.min.y);
    }
    static void MaterialsAndEffects()
    {
        var provider=New("Inactive material provider",Vector3.zero);provider.SetActive(false);game.world=provider.AddComponent<IslandWorld>();IslandWorld.I=game.world;
        var w=game.world;w.dark=new Material(Shader.Find("Standard")){color=new Color(.07f,.08f,.1f)};w.metal=new Material(Shader.Find("Standard")){color=new Color(.35f,.45f,.4f)};w.gold=w.metal;w.white=w.metal;w.red=w.metal;w.cyan=w.metal;
        var fx=New("Bounded effects",Vector3.zero).AddComponent<StormFX>();fx.Init();fx.enabled=false;
    }
    static void PrepareCameraPlayer(PlayerAgent p)
    {
        p.gun=New("Hidden gun",Vector3.zero).transform;
        var view=New("Dummy view weapon",Vector3.zero).transform;view.SetParent(game.cam.transform,false);Set(p,"viewmodel",view);
        var weapon=New("Dummy weapon",Vector3.zero).transform;weapon.SetParent(view,false);Set(p,"weaponModel",weapon);
        var fists=New("Dummy fists",Vector3.zero).transform;fists.SetParent(game.cam.transform,false);Set(p,"fists",fists);
        Set(p,"leftFist",New("Dummy left fist",Vector3.zero).transform);Set(p,"rightFist",New("Dummy right fist",Vector3.zero).transform);
        p.melee=p.gameObject.AddComponent<MeleeCombat>();p.melee.owner=p;p.melee.enabled=false;p.yaw=0;game.player=p;
    }
    static bool CameraClear(Vector3 p)
    {
        foreach(var c in Physics.OverlapSphere(p,.17f,~0,QueryTriggerInteraction.Ignore))if(!c.GetComponentInParent<Combatant>())return false;return true;
    }
    static void Place(PlayerAgent p)
    {
        p.motor.enabled=false;p.transform.position=new Vector3(0,100.04f,0);p.motor.enabled=true;
        for(int i=0;i<4;i++)p.motor.Move(Vector3.down*.04f);Set(p,"cameraStanceHeight",-1f);Set(p,"cameraDistance",-1f);Physics.SyncTransforms();
    }
    static void CeilingChecks(PlayerAgent p,GameObject roof)
    {
        foreach(float bottom in new[]{103.16f,102.05f})foreach(bool third in new[]{false,true})foreach(int fps in new[]{30,60,120})
        {
            roof.transform.position=new Vector3(0,bottom+.09f,0);p.ResetStance();Place(p);p.thirdPerson=third;p.pitch=8;
            float maxCamera=0,maxBody=0;int penetrations=0;bool bonked=false;Set(p,"gravity",8f);
            for(int i=0;i<fps*2;i++)
            {
                float vertical=i==0?8:p.motor.isGrounded?-2:(float)typeof(PlayerAgent).GetField("gravity",Flags).GetValue(p)-24f/fps;Set(p,"gravity",vertical);
                p.MoveGrounded(Vector3.right*.6f,vertical,1f/fps);Physics.SyncTransforms();
                if(vertical>0&&(float)typeof(PlayerAgent).GetField("gravity",Flags).GetValue(p)==0)bonked=true;
                Call(p,"LateUpdate");Vector3 camera=game.cam.transform.position;
                maxCamera=Mathf.Max(maxCamera,camera.y);maxBody=Mathf.Max(maxBody,p.transform.position.y+p.motor.height);
                if(!CameraClear(camera))penetrations++;
            }
            Check(penetrations==0&&maxCamera<bottom-.16f,"camera stays below slab throughout jump ceiling="+bottom+" third="+third+" fps="+fps+" max="+maxCamera);
            Check(maxBody<=bottom+.06f&&p.motor.isGrounded,"body cannot cross slab and returns to floor ceiling="+bottom+" third="+third+" fps="+fps);
            if(bottom<103)Check(bonked,"ceiling impact immediately cancels upward velocity third="+third+" fps="+fps);
        }
        roof.transform.position=new Vector3(0,103.25f,0);p.ResetStance();Place(p);Set(p,"cameraStanceHeight",1.66f);
        Check(p.TrySetStance(PlayerStance.Crouching),"crouch starts before entering low corridor");roof.transform.position=new Vector3(0,101.44f,0);Physics.SyncTransforms();
        foreach(bool third in new[]{false,true})
        {
            p.thirdPerson=third;Set(p,"cameraStanceHeight",1.66f);Call(p,"LateUpdate");
            Check(CameraClear(game.cam.transform.position)&&game.cam.transform.position.y<101.19f,"old standing eye cannot cross low ceiling during crouch transition third="+third);
        }
        roof.transform.position=new Vector3(0,102.14f,0);p.ResetStance();Place(p);p.thirdPerson=true;StormFX.I.shake=.6f;
        p.transform.position+=Vector3.up*.18f;Physics.SyncTransforms();int bad=0;for(int i=0;i<50;i++){Call(p,"LateUpdate");if(!CameraClear(game.cam.transform.position))bad++;}
        Check(bad==0,"explosion camera shake stays inside low room");StormFX.I.shake=0;
        Place(p);p.deployment=DeploymentStage.SpawnIsland;
        bool spawnedBonk=false;for(int i=0;i<90;i++){p.StepSpawnIsland(Vector2.zero,false,i==0,1f/60);if((float)typeof(PlayerAgent).GetField("gravity",Flags).GetValue(p)==0)spawnedBonk=true;Physics.SyncTransforms();}
        Check(spawnedBonk&&p.motor.isGrounded,"spawn island uses same ceiling impact handling");p.deployment=DeploymentStage.Landed;
        roof.SetActive(false);Place(p);var delta=Quaternion.Euler(8,0,0)*new Vector3(.75f,.25f,-3.5f);
        Check(Mathf.Abs(p.ThirdPersonDistance(p.transform.position+Vector3.up*1.66f,delta)-delta.magnitude)<.001f,"outdoor camera retains full follow distance");
        var wall=Box("Behind-camera wall",new Vector3(0,101.5f,-1),new Vector3(8,4,.2f));Physics.SyncTransforms();p.thirdPerson=true;Call(p,"LateUpdate");
        Check(CameraClear(game.cam.transform.position)&&game.cam.transform.position.z>-.75f,"camera retracts in front of a wall");UnityEngine.Object.DestroyImmediate(wall);
        game.player=null;p.gameObject.SetActive(false);
    }
    static void Frame(BotAgent bot,BotItemPresentation presentation)
    {bot.CharacterRig.Ground(0,0);Call(presentation,"LateUpdate");}
    static void ClearGrenades(){foreach(var grenade in new List<Grenade>(Grenade.Active))UnityEngine.Object.DestroyImmediate(grenade.gameObject);}
    static void GrenadeChecks()
    {
        var o=New("One actual AI grenade model",new Vector3(60,100.04f,0));o.SetActive(false);var bot=o.AddComponent<BotAgent>();bot.deployment=DeploymentStage.Landed;bot.grenades=2;bot.weaponType=Weapon.FromLoot(LootKind.M416);
        bot.motor=o.AddComponent<CharacterController>();bot.motor.height=1.8f;bot.motor.center=Vector3.up*.9f;bot.motor.radius=.34f;
        bot.water=o.AddComponent<WaterMotion>();bot.water.owner=bot;bot.water.enabled=false;
        var model=UnityEngine.Object.Instantiate(Resources.Load<GameObject>("Stormfall/Characters/AnimeFemale_B"),o.transform);bot.visual=model.transform;
        foreach(var behaviour in model.GetComponentsInChildren<Behaviour>())behaviour.enabled=false;
        var animator=model.GetComponent<Animator>();float height=model.transform.InverseTransformPoint(animator.GetBoneTransform(HumanBodyBones.Head).position).y;model.transform.localScale=Vector3.one*(1.58f/height);
        typeof(Combatant).GetProperty("CharacterRig").SetValue(bot,new FemaleCharacterRig(bot,animator));
        bot.gun=New("AI dummy gun",o.transform.position).transform;bot.gun.SetParent(o.transform);
        var presentation=o.AddComponent<BotItemPresentation>();presentation.owner=bot;o.SetActive(true);
        Box("Small throw arc floor",new Vector3(60,99.9f,10),new Vector3(24,.2f,60));
        game.cam.transform.position=o.transform.position+new Vector3(2.6f,1.5f,4);game.cam.transform.LookAt(o.transform.position+Vector3.up*1.05f);game.cam.fieldOfView=38;
        Vector3 point=o.transform.position+Vector3.forward*22;Set(bot,"lastSeen",point);Set(bot,"lastSeenTime",Time.time);bot.transform.forward=Vector3.back;Physics.SyncTransforms();
        Check(bot.BeginGrenade(point),"AI begins real grenade wind-up with checked arc");Frame(bot,presentation);
        var held=((Transform[])typeof(BotItemPresentation).GetField("props",Flags).GetValue(presentation))[2];var pin=(Transform)typeof(BotItemPresentation).GetField("grenadePin",Flags).GetValue(presentation);
        Check(held&&held.gameObject.activeSelf&&pin.gameObject.activeSelf&&!bot.gun.gameObject.activeSelf,"AI holds grenade and ring while hiding firearm at wind-up start");
        Check(Grenade.Active.Count==0&&bot.grenades==2,"no projectile or inventory consumption before wind-up");
        bot.TickItemAction(.1f);Frame(bot,presentation);Vector3 early=bot.CharacterRig.RightHand.position;Capture("ai-windup",bot);
        bot.TickItemAction(.12f);Frame(bot,presentation);
        Check((pin.position-bot.CharacterRig.LeftHand.position).magnitude<.07f,"AI safety ring follows gripping left hand after pull");
        Check((bot.CharacterRig.RightHand.position-early).magnitude>.025f,"AI wind-up changes actual arm and hand pose");
        float progress=bot.ItemProgress;game.paused=true;bot.TickItemAction(2);Frame(bot,presentation);Check(bot.ItemProgress==progress&&Grenade.Active.Count==0,"pause freezes preparation without releasing grenade");game.paused=false;
        bot.TickItemAction(.1f);Frame(bot,presentation);Check(!pin.gameObject.activeSelf&&held.gameObject.activeSelf,"pulled ring disappears while grenade remains held");Capture("ai-throw",bot);
        bot.TickItemAction(.09f);Frame(bot,presentation);Check(Grenade.Active.Count==0&&bot.grenades==2,"AI still holds grenade at 0.41 seconds");
        Check(Vector3.Angle(bot.transform.forward,Vector3.forward)<12,"AI faces observed throw direction during wind-up");
        bot.TickItemAction(.02f);Frame(bot,presentation);Check(Grenade.Active.Count==1&&bot.grenades==1&&bot.ThrowReleased&&!held.gameObject.activeSelf,"AI releases after shared 0.42-second player delay and spends one grenade");
        bot.TickItemAction(.15f);Frame(bot,presentation);Check(Grenade.Active.Count==1&&bot.grenades==1&&bot.ItemBusy,"follow-through does not duplicate projectile or spend inventory twice");
        bot.TickItemAction(.21f);Frame(bot,presentation);Check(!bot.ItemBusy&&bot.gun.gameObject.activeSelf,"AI finishes shared 0.78-second animation and restores gun");ClearGrenades();
        Set(bot,"nextGrenade",0f);Check(bot.BeginGrenade(point),"second throw starts after cooldown reset in fixture");Frame(bot,presentation);Check(pin.gameObject.activeSelf,"second wind-up restores safety ring");
        bot.TickItemAction(.1f);Frame(bot,presentation);
        var nearCamera=game.cam.transform.position;var nearRotation=game.cam.transform.rotation;
        game.cam.transform.position=o.transform.position+Vector3.back*180+Vector3.up*1.6f;game.cam.transform.LookAt(bot.Eye);game.cam.fieldOfView=8;Frame(bot,presentation);
        Check(held.gameObject.activeSelf,"scoped distant AI still shows visible wind-up and grenade prop");
        game.cam.transform.position=nearCamera;game.cam.transform.rotation=nearRotation;game.cam.fieldOfView=38;
        int inventory=bot.grenades;bot.CancelItemAction();Frame(bot,presentation);Check(!held.gameObject.activeSelf&&bot.grenades==inventory&&Grenade.Active.Count==0,"cancelled wind-up hides prop without spending or spawning");
        Set(bot,"nextGrenade",0f);Check(bot.BeginGrenade(point),"obstruction test begins with clear throw arc");bot.TickItemAction(.15f);
        var block=Box("New obstruction during wind-up",bot.Eye+Vector3.forward*.7f,Vector3.one*.45f);Physics.SyncTransforms();bot.TickItemAction(.3f);Frame(bot,presentation);
        Check(!bot.ItemBusy&&bot.grenades==inventory&&Grenade.Active.Count==0&&!held.gameObject.activeSelf,"new obstruction cancels release without grenade teleporting through wall");UnityEngine.Object.DestroyImmediate(block);Physics.SyncTransforms();
        Set(bot,"nextGrenade",0f);Check(bot.BeginGrenade(point),"death cancellation test begins");bot.dead=true;bot.TickItemAction(.5f);Frame(bot,presentation);
        Check(!bot.ItemBusy&&bot.grenades==inventory&&Grenade.Active.Count==0&&!held.gameObject.activeSelf,"death cancels AI wind-up before spawning grenade");bot.dead=false;
        Set(bot,"nextGrenade",0f);Check(bot.BeginGrenade(point),"water cancellation test begins");bot.water.swimming=true;bot.TickItemAction(.5f);Frame(bot,presentation);
        Check(!bot.ItemBusy&&bot.grenades==inventory&&Grenade.Active.Count==0&&!held.gameObject.activeSelf,"water cancels AI wind-up before spawning grenade");bot.water.swimming=false;
        UnityEngine.Object.DestroyImmediate(o);
    }
    static void Capture(string name,BotAgent bot)
    {
        if(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)return;
        RenderSettings.fog=false;RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.7f,.7f,.72f);
        var lamp=New("Small capture light",Vector3.zero).AddComponent<Light>();lamp.type=LightType.Directional;lamp.intensity=.8f;lamp.transform.rotation=Quaternion.Euler(40,-30,0);
        game.cam.backgroundColor=new Color(.12f,.14f,.18f);game.cam.clearFlags=CameraClearFlags.SolidColor;
        var rt=RenderTexture.GetTemporary(640,400,24);var old=RenderTexture.active;var tex=new Texture2D(640,400,TextureFormat.RGB24,false);
        try{game.cam.targetTexture=rt;game.cam.aspect=1.6f;game.cam.Render();RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,640,400),0,0);tex.Apply();File.WriteAllBytes(Folder+"/"+name+".png",tex.EncodeToPNG());}
        finally{game.cam.targetTexture=null;RenderTexture.active=old;RenderTexture.ReleaseTemporary(rt);UnityEngine.Object.DestroyImmediate(tex);UnityEngine.Object.DestroyImmediate(lamp.gameObject);}
    }
}
