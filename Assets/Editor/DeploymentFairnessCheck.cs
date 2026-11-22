using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Stormfall;

[InitializeOnLoad]
public static class DeploymentFairnessCheck
{
    const string Pending="storm.deployment.fairness",Folder="Validation/DeploymentFairness";
    const BindingFlags Flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    static GameObject root;static StormGame game;static readonly List<string> results=new List<string>();
    static DeploymentFairnessCheck(){EditorApplication.playModeStateChanged+=OnPlay;}
    public static void Run(){EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);SessionState.SetBool(Pending,true);EditorApplication.EnterPlaymode();}
    static void OnPlay(PlayModeStateChange state){if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(Pending,false)){SessionState.SetBool(Pending,false);EditorApplication.delayCall+=Checks;}}
    static void Check(bool ok,string text){results.Add((ok?"PASS ":"FAIL ")+text);if(!ok)throw new Exception(text);}
    static object Get(object o,string field)=>o.GetType().GetField(field,Flags).GetValue(o);
    static void Set(object o,string field,object value)=>o.GetType().GetField(field,Flags).SetValue(o,value);
    static object Call(object o,string method,params object[] args)=>o.GetType().GetMethod(method,Flags).Invoke(o,args);
    static GameObject New(string name,Vector3 position){var o=new GameObject(name);o.transform.SetParent(root.transform);o.transform.position=position;return o;}
    static T Actor<T>(Vector3 position) where T:Combatant
    {
        var o=New(typeof(T).Name,position);o.SetActive(false);var a=o.AddComponent<T>();a.enabled=false;a.deployment=DeploymentStage.Landed;a.armor=0;
        a.motor=o.AddComponent<CharacterController>();a.motor.height=1.8f;a.motor.radius=.34f;a.motor.center=Vector3.up*.9f;
        a.water=o.AddComponent<WaterMotion>();a.water.enabled=false;
        var head=New("Precise head",position+Vector3.up*1.68f);head.transform.SetParent(o.transform,true);a.headHitbox=head.AddComponent<SphereCollider>();a.headHitbox.isTrigger=true;a.headHitbox.radius=.235f;
        o.SetActive(true);return a;
    }
    static GameObject Box(string name,Vector3 center,Vector3 size){var o=New(name,center);o.AddComponent<BoxCollider>().size=size;return o;}
    static void Checks()
    {
        Directory.CreateDirectory(Folder);int exit=1;
        try
        {
            root=new GameObject("Bounded deployment fairness fixture");var host=New("Inactive game",Vector3.zero);host.SetActive(false);game=host.AddComponent<StormGame>();StormGame.I=game;game.state=MatchState.Playing;game.automated=true;game.matchRoot=root.transform;game.difficulty=1;
            game.cam=New("Fixture camera",Vector3.zero).AddComponent<Camera>();game.cam.enabled=false;
            Headshots();NightFairness();TreatmentAndLoot();Landing();
            File.WriteAllText(Folder+"/summary.txt","DEPLOYMENT_FAIRNESS_PASS checks="+results.Count+" failed=0\nIsolated actors, one room, no full map or match.\n");Debug.Log("DEPLOYMENT_FAIRNESS_PASS checks="+results.Count);exit=0;
        }
        catch(Exception e){Debug.LogException(e);results.Add("FAIL "+e);File.WriteAllText(Folder+"/summary.txt","FAIL "+e);}
        finally{File.WriteAllLines(Folder+"/results.txt",results);if(root)UnityEngine.Object.DestroyImmediate(root);StormGame.I=null;IslandWorld.I=null;StormFX.I=null;EditorApplication.Exit(exit);}
    }
    static void Headshots()
    {
        var actor=Actor<Combatant>(new Vector3(0,100,10));
        foreach(float height in new[]{1.8f,1.15f})
        {
            actor.motor.height=height;actor.motor.center=Vector3.up*(height*.5f);actor.headHitbox.transform.position=actor.transform.position+Vector3.up*(height-.12f);Physics.SyncTransforms();
            foreach(Vector3 offset in new[]{Vector3.back*8,Vector3.right*8,Vector3.forward*8,new Vector3(5,3,-7)})
            {
                Vector3 target=actor.headHitbox.transform.position,origin=target+offset;
                Check(CombatShot.Contact(null,origin,(target-origin).normalized,20,out var hit)&&hit.collider==actor.headHitbox,"precise head ray height="+height+" view="+offset);
                Vector3 body=actor.transform.position+Vector3.up*height*.5f;origin=body+offset;
                Check(CombatShot.Contact(null,origin,(body-origin).normalized,20,out hit)&&hit.collider==actor.motor,"chest ray remains body height="+height+" view="+offset);
            }
        }
        actor.motor.height=1.8f;actor.motor.center=Vector3.up*.9f;actor.headHitbox.transform.position=actor.transform.position+Vector3.up*1.68f;Physics.SyncTransforms();
        Check(!CombatShot.Contact(null,new Vector3(.65f,101.68f,0),Vector3.forward,20,out _),"ray outside head/shoulder misses rather than auto headshot");
        var wall=Box("Wall in front of head",new Vector3(0,101.68f,5),new Vector3(2,2,.2f));Physics.SyncTransforms();
        Check(CombatShot.Contact(null,new Vector3(0,101.68f,0),Vector3.forward,20,out var blocked)&&blocked.collider==wall.GetComponent<Collider>(),"wall still blocks headshot");UnityEngine.Object.DestroyImmediate(wall);
        foreach(int level in new[]{0,1,2,3})
        {
            actor.health=100;actor.armor=0;actor.helmetLevel=actor.vestLevel=level;actor.helmetDurability=actor.vestDurability=250;
            actor.Damage(30,null,false);float body=100-actor.health;float vest=actor.vestDurability;
            Check(actor.helmetDurability==250,"body does not consume helmet level="+level);
            actor.health=100;actor.Damage(30*Weapon.All[0].HeadshotMultiplier,null,true);float head=100-actor.health;
            Check(Mathf.Abs(head/body-2.3f)<.001f&&actor.vestDurability==vest,"rifle head/body damage ratio 2.3 with independent protection level="+level);
        }
        UnityEngine.Object.DestroyImmediate(actor.gameObject);
    }
    static void NightFairness()
    {
        var bot=Actor<BotAgent>(new Vector3(100,100,0));var victim=Actor<Combatant>(new Vector3(100,100,25));bot.weaponType=0;bot.transform.forward=Vector3.forward;
        game.nightBattle=true;
        foreach(float clock in new[]{0,285,360,525})
        {
            Set(game,"<DayNightClock>k__BackingField",clock);float unaided=bot.EngagementRange,interval=bot.AimObservationInterval;
            bot.hasNightVision=true;Check(bot.EngagementRange>=unaided&&bot.AimObservationInterval<=interval,"night goggles affect real AI sight and sampling clock="+clock);bot.hasNightVision=false;
        }
        Set(game,"<DayNightClock>k__BackingField",360f);
        Check(bot.Visible(victim),"night unaided AI sees nearby visible opponent at 25 m");victim.transform.position=new Vector3(100,100,60);Physics.SyncTransforms();
        Check(!bot.Visible(victim),"night unaided AI cannot see/track 60 m opponent");bot.hasNightVision=true;Check(bot.Visible(victim),"night goggles permit 60 m sight");bot.hasNightVision=false;
        victim.transform.position=new Vector3(100,100,25);var wall=Box("Occluding wall",new Vector3(100,101,12),new Vector3(10,4,.3f));Physics.SyncTransforms();
        Check(!bot.Visible(victim),"night wall blocks sight even inside detection radius");UnityEngine.Object.DestroyImmediate(wall);
        foreach(float height in new[]{1.8f,1.15f,.72f}){victim.motor.height=height;victim.motor.center=Vector3.up*height*.5f;Vector3 aim=BotAgent.TorsoAimPoint(victim);Check(aim.y-victim.transform.position.y<height*.65f,"AI aims below head for standing/crouched/prone height="+height);}
        victim.motor.height=1.8f;bot.target=victim;Call(bot,"TrackAim",true,1/60f);float ready=(float)Get(bot,"aimReady");Vector3 observed=(Vector3)Get(bot,"observedAim");
        Check(ready-Time.time>.7f,"unaided night acquisition has a reaction delay");victim.transform.position+=Vector3.right*5;Call(bot,"TrackAim",true,1/60f);
        Check((Vector3)Get(bot,"observedAim")==observed,"AI does not instantly follow target movement between observations");
        Set(bot,"nextAimSample",Time.time-1);Call(bot,"TrackAim",true,1/60f);Check((Vector3)Get(bot,"observedAim")!=observed,"AI refreshes aim at next sample");
        Call(bot,"TrackAim",false,1/60f);Check(Get(bot,"aimTarget")==null,"losing sight clears shooting lock");
        Set(bot,"ammo",12);bot.target=victim;Set(bot,"aimTarget",victim);Set(bot,"aimReady",Time.time-1);Set(bot,"shot",Time.time-1);
        victim.transform.position=new Vector3(100,100,70);Set(bot,"aimPoint",BotAgent.TorsoAimPoint(victim));Call(bot,"Shoot");Check(bot.MagazineAmmo==12,"AI with an existing aim lock still refuses out-of-night-sight shots");
        game.nightBattle=false;UnityEngine.Object.DestroyImmediate(bot.gameObject);UnityEngine.Object.DestroyImmediate(victim.gameObject);
    }
    static void TreatmentAndLoot()
    {
        var provider=New("Inactive materials",Vector3.zero);provider.SetActive(false);var w=provider.AddComponent<IslandWorld>();IslandWorld.I=w;game.world=w;
        w.dark=w.metal=w.white=w.red=w.gold=w.cyan=new Material(Shader.Find("Standard"));var fx=New("Bounded effects",Vector3.zero).AddComponent<StormFX>();fx.Init();fx.enabled=false;
        var p=Actor<PlayerAgent>(new Vector3(200,100,0));game.player=p;
        var presentation=p.gameObject.AddComponent<ItemUsePresentation>();presentation.enabled=false;presentation.Initialize(p);Set(p,"<ItemPresentation>k__BackingField",presentation);
        p.health=20;p.medkits=2;p.bandages=3;p.cells=2;
        Check(p.RequestTreatment(0),"medkit begins");p.TickActions(1);Check(p.CancelTreatment()&&p.useRemaining==0&&!presentation.ChannelPlaying&&!presentation.ViewVisible&&!presentation.WorldVisible,"manual cancel immediately hides effects and channel");p.TickActions(10);
        Check(p.health==20&&p.medkits==2,"cancelled medkit never heals or consumes item later");
        Check(p.RequestTreatment(1),"bandage begins");p.TickActions(.5f);Check(!p.RequestTreatment(1)&&p.useRemaining==0&&p.bandages==3,"repeat bandage key cancels without consumption");
        p.RequestTreatment(0);p.TickActions(.4f);Check(p.RequestTreatment(1)&&p.UsingBandage&&p.medkits==2,"switching medkit to bandage safely restarts timer");p.TickActions(2.1f);
        Check(p.health==45&&p.bandages==2&&presentation.SuccessfulUses==1,"completed bandage heals and consumes exactly once");p.TickActions(10);Check(p.bandages==2,"completed timer cannot double-spend");
        p.RequestTreatment(0);p.TickActions(3.3f);Check(p.health==100&&p.medkits==1&&presentation.SuccessfulUses==2,"medkit completion still works");
        p.health=50;p.medkits=0;Check(p.RequestTreatment(0)&&p.UsingBandage,"medkit key falls back to available bandage");p.CancelTreatment(false);
        p.sprinting=true;Check(!p.RequestTreatment(0)&&p.useRemaining==0,"sprinting cannot begin healing");p.sprinting=false;
        var loot=New("Lower-tier vest",p.transform.position+Vector3.right).AddComponent<LootPickup>();loot.kind=LootKind.Vest1;p.vestLevel=3;p.vestDurability=250;Physics.SyncTransforms();
        Check(!loot.Collect(p)&&game.toast.Contains("更好的防弹衣"),"rejected armor pickup explains better equipped armor");
        loot.kind=LootKind.Helmet1;p.helmetLevel=3;p.helmetDurability=230;Check(!loot.Collect(p)&&game.toast.Contains("更好的头盔"),"rejected helmet pickup explains restriction");
        loot.kind=LootKind.NightVision;p.hasNightVision=true;Check(!loot.Collect(p)&&game.toast.Contains("已携带夜视仪"),"duplicate night vision pickup explains restriction");
        loot.transform.position+=Vector3.right*10;Check(!loot.Collect(p)&&game.toast.Contains("距离太远"),"out-of-range pickup explains distance");
        Check(!p.CollectFocusedLoot()&&game.toast.Contains("未对准"),"E with no focused loot reports how to pick up");
        UnityEngine.Object.DestroyImmediate(p.gameObject);UnityEngine.Object.DestroyImmediate(loot.gameObject);
    }
    static void Landing()
    {
        Check(Mathf.Abs(90/AirborneDeployment.FlightDuration-1.08f)<.001f&&Mathf.Abs(AirborneDeployment.ParachuteDescentSpeed/18-1.08f)<.001f,"aircraft and open parachute sped up only 8 percent");
        var actor=Actor<Combatant>(new Vector3(300,140,0));actor.motor.enabled=false;var floor=Box("One landing slab",new Vector3(300,100,0),new Vector3(10,.18f,10));
        foreach(int fps in new[]{30,60,120})
        {
            actor.transform.position=new Vector3(300,140,0);bool touched=false;Physics.SyncTransforms();int frames=0;
            while(!touched&&frames++<fps*4)actor.transform.position=AirborneDeployment.SweepDescent(actor,Vector3.down*AirborneDeployment.ParachuteDescentSpeed/fps,out touched);
            Check(touched&&actor.transform.position.y>100.08f&&actor.transform.position.y<100.25f,"faster chute still sweeps onto thin slab fps="+fps);
        }
        UnityEngine.Object.DestroyImmediate(actor.gameObject);UnityEngine.Object.DestroyImmediate(floor);
        // Pure landing allocation against a flat height array. No generated world or bots.
        var layout=IslandLayout.Capture();
        try
        {
            var flags=BindingFlags.Static|BindingFlags.NonPublic;var heights=new float[1025*1025];Array.Fill(heights,100f);
            typeof(IslandLayout).GetField("heights",flags).SetValue(null,heights);typeof(IslandLayout).GetField("ready",flags).SetValue(null,true);
            Vector3 start=new Vector3(300,800,-800),end=new Vector3(300,800,800);var anchors=new List<LootAnchor>();
            for(int i=0;i<24;i++)anchors.Add(new LootAnchor{entry=new Vector3(300+(i%3-1)*280,100,-650+(i/3)*180),groundFloor=true});
            var landings=BotLandingPlan.Build(anchors,start,end,12,3921);
            Check(landings.Count==12,"AI landing allocator still fills roster after flight speed adjustment");
            foreach(var landing in landings)
            {
                Vector3 departure=Vector3.Lerp(start,end,landing.jumpTime/AirborneDeployment.FlightDuration);departure.y=landing.point.y;
                float reach=Mathf.Min(850,42*Mathf.Max(0,start.y-landing.point.y-220)/58+30*220/AirborneDeployment.ParachuteDescentSpeed-180);
                Check(landing.jumpTime>=AirborneDeployment.BoardingTime&&landing.jumpTime<AirborneDeployment.FlightDuration&&Vector3.Distance(departure,landing.point)<=reach+.01f,"AI landing remains reachable within updated canopy/flight time");
            }
        }
        finally{IslandLayout.Restore(layout);}
    }
}
