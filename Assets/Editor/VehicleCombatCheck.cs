using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Stormfall;

// One flat physics fixture, primitive actors, one real character and production rover/damage/tactics.
// No map generation, match simulation or performance test.
[InitializeOnLoad]
public static class VehicleCombatCheck
{
    const string Pending="storm.vehicle.combat.check",Folder="Validation/VehicleCombat";
    const BindingFlags Flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    static readonly List<string> results=new List<string>();
    static GameObject fixture,floor;static StormGame game;static float ground;
    static VehicleCombatCheck(){EditorApplication.playModeStateChanged+=OnPlay;}
    public static void Run(){EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);SessionState.SetBool(Pending,true);EditorApplication.EnterPlaymode();}
    static void OnPlay(PlayModeStateChange state){if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(Pending,false)){SessionState.SetBool(Pending,false);EditorApplication.delayCall+=Checks;}}
    static void Check(bool ok,string label){results.Add((ok?"PASS ":"FAIL ")+label);if(!ok)throw new Exception(label);}
    static void Set(object o,string name,object value)=>o.GetType().GetField(name,Flags).SetValue(o,value);
    static object Call(object o,string name,params object[] args)=>o.GetType().GetMethod(name,Flags).Invoke(o,args);
    static GameObject New(string name,Vector3 p){var o=new GameObject(name);o.transform.SetParent(fixture.transform);o.transform.position=p;return o;}
    static Vector3 At(float x,float z,float y=0)=>new Vector3(x,ground+y,z);
    static T Actor<T>(string name,Vector3 p) where T:Combatant
    {
        var o=New(name,p);o.SetActive(false);var a=o.AddComponent<T>();
        if(a is Behaviour b)b.enabled=false;
        a.callsign=name;a.deployment=DeploymentStage.Landed;a.armor=0;
        a.motor=o.AddComponent<CharacterController>();a.motor.height=1.8f;a.motor.radius=.34f;a.motor.center=Vector3.up*.9f;
        a.water=o.AddComponent<WaterMotion>();a.water.owner=a;a.water.enabled=false;
        var h=New("Head",p+Vector3.up*1.52f);h.transform.SetParent(o.transform);a.headHitbox=h.AddComponent<SphereCollider>();a.headHitbox.radius=.235f;a.headHitbox.isTrigger=true;
        o.SetActive(true);game.actors.Add(a);return a;
    }
    static RoverVehicle Car(Vector3 p){var c=RoverVehicle.Spawn(p,fixture.transform);Set(c,"dust",10000f);return c;}
    static void Remove(Combatant a){game.actors.Remove(a);UnityEngine.Object.DestroyImmediate(a.gameObject);}
    static GameObject Wall(Vector3 p,Vector3 size){var o=New("Occluding wall",p);var box=o.AddComponent<BoxCollider>();box.size=size;return o;}
    static bool Ray(Combatant source,Vector3 from,Vector3 to,out RaycastHit hit)=>CombatShot.Contact(source,from,(to-from).normalized,Vector3.Distance(from,to)+.1f,out hit);
    static void Checks()
    {
        Directory.CreateDirectory(Folder);int exit=1;
        try
        {
            fixture=new GameObject("Small vehicle combat fixture");
            var director=New("Inactive director",Vector3.zero);director.SetActive(false);game=director.AddComponent<StormGame>();StormGame.I=game;
            game.state=MatchState.Playing;game.automated=true;game.matchRoot=fixture.transform;game.zoneRadius=game.nextRadius=3900;
            var provider=New("Inactive material provider",Vector3.zero);provider.SetActive(false);var w=provider.AddComponent<IslandWorld>();IslandWorld.I=game.world=w;
            w.dark=new Material(Shader.Find("Standard"));w.metal=new Material(Shader.Find("Standard"));w.gold=new Material(Shader.Find("Standard"));
            var fx=New("Bounded effects pool",Vector3.zero).AddComponent<StormFX>();fx.Init();fx.enabled=false;
            ground=IslandWorld.Height(0,0)+.25f;floor=Wall(At(0,0,-.75f),new Vector3(500,1,500));
            var source=Actor<Combatant>("Attack source",At(-25,-25));
            Ballistics(source);Explosives(source);Awareness(source);Driving(source);
            Check(game.InMatch,"fixture never generated a full match or opened results");
            File.WriteAllText(Folder+"/summary.txt","VEHICLE_COMBAT_PASS checks="+results.Count+" failed=0\nIsolated real rover physics and primitive actors; no map, match or load test.\n");
            Debug.Log("VEHICLE_COMBAT_PASS checks="+results.Count);exit=0;
        }
        catch(Exception e){Debug.LogException(e);File.WriteAllText(Folder+"/summary.txt","FAIL "+e);}
        finally{File.WriteAllLines(Folder+"/results.txt",results);if(fixture)UnityEngine.Object.DestroyImmediate(fixture);StormGame.I=null;IslandWorld.I=null;StormFX.I=null;EditorApplication.Exit(exit);}
    }
    static void Ballistics(Combatant source)
    {
        var car=Car(At(0,0));Physics.SyncTransforms();
        Check(Ray(source,At(0,8,.9f),At(0,0,.9f),out var engine)&&engine.collider.GetComponentInParent<RoverVehicle>()==car&&!(engine.collider is CharacterController),"bullets hit engine panel, not oversized movement capsule");
        Check(!Ray(source,At(-8,0,1.6f),At(1,0,1.6f),out _),"empty open cabin does not absorb bullets");
        var bot=Actor<BotAgent>("Bot driver",At(2,0));Check(car.EnterBot(bot),"AI boards real rover");Physics.SyncTransforms();
        Check(Ray(source,At(-8,0,1.55f),At(1,0,1.55f),out var body)&&body.collider.GetComponentInParent<Combatant>()==bot&&body.collider!=bot.headHitbox,"exposed seated AI torso can be shot");
        var hp=bot.headHitbox.transform.position;
        Check(Ray(source,hp+Vector3.left*8,hp+Vector3.right,out var head)&&head.collider==bot.headHitbox,"seated AI head remains hittable");
        Check(Ray(source,At(-8,0,1),At(1,0,1),out var panel)&&panel.collider.GetComponentInParent<RoverVehicle>()==car,"metal side panel shields lower seated body");
        var wall=Wall(At(-3,0,1.5f),new Vector3(.4f,3,5));Physics.SyncTransforms();
        Check(Ray(source,At(-8,0,1.55f),At(1,0,1.55f),out var blocked)&&blocked.collider.gameObject==wall,"world wall blocks shots at passengers");UnityEngine.Object.DestroyImmediate(wall);
        ActualSeatedModel(car,bot,source);
        float old=car.health;int kills=source.kills;bot.Damage(200,source);
        Check(bot.dead&&!car.Operator&&!bot.vehicle&&car.health==old,"shooting driver clears seat without exploding healthy car");
        Check(source.kills==kills+1,"passenger gun kill credited once");
        Physics.SyncTransforms();Check(!Ray(source,At(-8,0,1.55f),At(1,0,1.55f),out _),"dead passenger hitbox removed immediately");Remove(bot);
        var player=Actor<PlayerAgent>("Player driver",At(2,0));Check(car.Enter(player),"player boards same rover");Physics.SyncTransforms();
        Check(Ray(source,At(-8,0,1.55f),At(1,0,1.55f),out body)&&body.collider.GetComponentInParent<Combatant>()==player,"seated player has same exposed torso hitbox");
        player.health=1000;player.Damage(10,source);Check(player.health==990,"player passenger damage is real");
        Check(car.Exit()&&player.motor.enabled&&!player.vehicle,"exit restores on-foot controller and removes passenger hitbox");
        player.transform.position=At(2,0);Check(car.Enter(player),"player can reboard after removing old hitbox");player.health=1;player.Damage(20,source);
        Check(player.dead&&!car.Operator&&!player.vehicle&&!car.wrecked,"player-type passenger death also immediately clears driver seat");Remove(player);
        var doomed=Actor<BotAgent>("Vehicle explosion victim",At(2,0));Check(car.EnterBot(doomed),"replacement AI can use vacated seat");
        kills=source.kills;int shots=0;var weapon=Weapon.All[Weapon.FromLoot(LootKind.Rifle)];
        while(!car.wrecked&&shots++<30){Physics.SyncTransforms();Check(Ray(source,At(0,8,.9f),At(0,0,.9f),out engine)&&engine.collider.GetComponentInParent<RoverVehicle>()==car,"shot "+shots+" reaches vehicle panel");car.Damage(weapon.DamageAtDistance(8),source);}
        Check(car.wrecked&&car.health==0&&shots>1,"repeated real rifle damage explodes full-health rover");
        Check(doomed.dead&&!car.Operator&&!doomed.vehicle&&source.kills==kills+1,"vehicle blast eliminates rider and preserves shooter credit");
        car.Damage(999,source);Check(source.kills==kills+1&&!car.Available,"wreck cannot explode twice or be boarded");Remove(doomed);UnityEngine.Object.DestroyImmediate(car.gameObject);
    }
    static void ActualSeatedModel(RoverVehicle car,BotAgent actor,Combatant source)
    {
        var prefab=Resources.Load<GameObject>("Stormfall/Characters/AnimeFemale_B");
        var model=UnityEngine.Object.Instantiate(prefab,actor.transform);actor.visual=model.transform;actor.visual.localPosition=Vector3.zero;
        foreach(var b in model.GetComponentsInChildren<Behaviour>())b.enabled=false;
        var animator=model.GetComponent<Animator>();var bone=animator.GetBoneTransform(HumanBodyBones.Head);
        float height=model.transform.InverseTransformPoint(bone.position).y;model.transform.localScale=Vector3.one*(1.58f/height);
        typeof(Combatant).GetField("headAnchorOffset",Flags).SetValue(actor,.1f);
        typeof(Combatant).GetProperty("CharacterRig").SetValue(actor,new FemaleCharacterRig(actor,animator));car.PoseOccupant(actor);Physics.SyncTransforms();
        Vector3 head=actor.Eye;
        for(int i=0;i<8;i++)
        {
            Vector3 direction=Quaternion.Euler(0,45*i,0)*Vector3.forward;
            Check(Ray(source,head+direction*6,head,out var hit)&&hit.collider==actor.headHitbox,"actual normalized seated model headshot unobstructed by torso at angle "+i*45);
        }
        Vector3 chest=head-Vector3.up*.35f;
        Check(Ray(source,chest+Vector3.left*6,chest,out var body)&&body.collider.GetComponentInParent<Combatant>()==actor&&body.collider!=actor.headHitbox,"actual seated model chest has separate body damage");
    }
    static void Explosives(Combatant source)
    {
        var car=Car(At(40,0));var bot=Actor<BotAgent>("Grenade vehicle victim",At(42,0));car.EnterBot(bot);int kills=source.kills;
        var grenade=Grenade.Spawn(source,At(41.1f,0,.15f),Vector3.zero);Set(grenade,"fuse",-.1f);Physics.SyncTransforms();Call(grenade,"Update");
        Check(car.wrecked&&bot.dead&&source.kills==kills+1,"actual grenade fuse detonates full-health nearby rover and credits owner");Remove(bot);UnityEngine.Object.DestroyImmediate(grenade.gameObject);UnityEngine.Object.DestroyImmediate(car.gameObject);
        car=Car(At(65,0));var wall=Wall(At(62,0,1.5f),new Vector3(.5f,4,8));Physics.SyncTransforms();game.Blast(At(60,0,.2f),11,140,source);
        Check(!car.wrecked&&car.health>390&&car.health<450,"solid wall attenuates grenade damage to vehicle");UnityEngine.Object.DestroyImmediate(wall);UnityEngine.Object.DestroyImmediate(car.gameObject);
        car=Car(At(90,0));var next=Car(At(93,0));next.health=100;car.Damage(500,source);
        Check(car.wrecked&&next.wrecked,"vehicle explosion damages nearby rover and chains only once");UnityEngine.Object.DestroyImmediate(car.gameObject);UnityEngine.Object.DestroyImmediate(next.gameObject);
    }
    static void Awareness(Combatant source)
    {
        var bot=Actor<BotAgent>("Pedestrian",At(0,80));bot.transform.forward=Vector3.forward;
        var car=Car(At(0,60));var pilot=Actor<PlayerAgent>("Incoming player driver",At(2,60));car.Enter(pilot);car.speed=20;Physics.SyncTransforms();
        var decoy=Car(At(-5,80));var parked=Actor<BotAgent>("Nearer parked driver",At(-3,80));decoy.EnterBot(parked);Physics.SyncTransforms();
        Check(car.Approaching(bot.transform.position,Vector3.zero,out var t)&&t>.8f&&t<1.2f,"collision prediction identifies incoming vehicle");
        Check((bool)Call(bot,"EvadeApproachingVehicle")&&bot.Intent==BotIntent.Evade&&bot.VehicleEvades==1,"pedestrian prioritizes incoming player car over nearer stationary opponent");
        bot.velocity=Vector3.right*8.8f;Check((bool)Call(bot,"EvadeApproachingVehicle")&&bot.VehicleEvades==1,"side dodge stays committed when its own movement clears predicted collision");bot.velocity=Vector3.zero;
        Remove(parked);UnityEngine.Object.DestroyImmediate(decoy.gameObject);
        var goal=(Vector3)typeof(BotAgent).GetField("destination",Flags).GetValue(bot);Check(Mathf.Abs(goal.x)>3&&Mathf.Abs(goal.z-80)<1,"dodge exits lane instead of running along it");
        car.transform.position=At(8,60);Physics.SyncTransforms();Check(!car.Approaching(bot.transform.position,Vector3.zero,out _),"passing vehicle is not falsely predicted to collide");
        car.transform.position=At(0,60);car.transform.forward=Vector3.back;Physics.SyncTransforms();Check(!car.Approaching(bot.transform.position,Vector3.zero,out _),"departing vehicle is not a collision threat");
        car.transform.forward=Vector3.forward;var wall=Wall(At(0,70,1.5f),new Vector3(10,4,.5f));Set(bot,"vehicleScanAt",0f);Set(bot,"observedVehicle",null);Physics.SyncTransforms();
        Check(!(bool)Call(bot,"EvadeApproachingVehicle"),"AI does not see or evade a car through a building wall");UnityEngine.Object.DestroyImmediate(wall);
        car.Exit();car.speed=20;Set(bot,"vehicleScanAt",0f);Set(bot,"observedVehicle",null);Physics.SyncTransforms();Check(!(bool)Call(bot,"EvadeApproachingVehicle"),"unoccupied rolling vehicle does not create hostile-driver tactics");
        pilot.transform.position=At(2,60);car.Enter(pilot);car.speed=0;bot.transform.forward=Vector3.back;Set(bot,"vehicleScanAt",0f);Set(bot,"observedVehicle",null);Physics.SyncTransforms();
        object[] args={null};Check((bool)Call(bot,"AcquireVehicleOpponent",args)&&ReferenceEquals(args[0],pilot),"AI recognizes visible driver as opponent rather than empty car");
        bot.target=pilot;Set(bot,"lastSeen",pilot.transform.position);Set(bot,"lastSeenTime",Time.time);bot.grenades=2;Set(bot,"nextGrenade",0f);Set(bot,"nextGrenadeAttempt",0f);UnityEngine.Random.InitState(17);
        Check((bool)Call(bot,"TryTacticalGrenade")&&bot.ItemKind==2,"AI plans checked grenade arc beside stopped occupied vehicle");
        bot.TickItemAction(PlayerAgent.GrenadeReleaseTime+.02f);Check(bot.GrenadesThrown==1&&bot.grenades==1,"vehicle counter-grenade consumes actual inventory and spawns projectile");bot.CancelItemAction();
        foreach(var g in new List<Grenade>(Grenade.Active))UnityEngine.Object.DestroyImmediate(g.gameObject);
        bot.grenades=2;car.speed=22;Set(bot,"nextGrenade",0f);Set(bot,"nextGrenadeAttempt",0f);Check(!(bool)Call(bot,"TryTacticalGrenade"),"AI does not waste grenade on fast-passing car");bot.grenades=0;
        // The AI's real gun path must damage the occupant or metal, never the movement capsule.
        car.speed=0;bot.weaponType=Weapon.FromLoot(LootKind.M416);Set(bot,"ammo",30);Set(bot,"aimTarget",pilot);Set(bot,"aimReady",-1f);Set(bot,"shot",-1f);Set(bot,"reloadUntil",-1f);Set(bot,"aimPoint",pilot.transform.position+Vector3.up*1.15f);bot.transform.forward=(pilot.Eye-bot.Eye).normalized;
        float oldHealth=pilot.health,oldCar=car.health;UnityEngine.Random.InitState(1);for(int i=0;i<12&&pilot.health==oldHealth&&car.health==oldCar;i++){Set(bot,"shot",-1f);Call(bot,"Shoot");}Check(pilot.health<oldHealth||car.health<oldCar,"real AI firing damages visible seated opponent or obstructing vehicle panel");bot.weaponType=-1;
        var arena=New("Inactive friendly-team fixture",Vector3.zero);arena.SetActive(false);game.arena=arena.AddComponent<TeamArena>();bot.team=pilot.team=0;car.speed=20;Set(bot,"vehicleScanAt",0f);Set(bot,"observedVehicle",null);Set(bot,"vehicleDodgeUntil",0f);
        Check(!(bool)Call(bot,"EvadeApproachingVehicle"),"AI does not classify teammate driver as hostile");int attacks=bot.VehicleAttacksObserved;bot.ObserveVehicleAttack(pilot);Check(bot.VehicleAttacksObserved==attacks,"friendly contacts do not create hostile attack memory");game.arena=null;UnityEngine.Object.DestroyImmediate(arena);
        Remove(bot);Remove(pilot);UnityEngine.Object.DestroyImmediate(car.gameObject);
    }
    static void Driving(Combatant source)
    {
        ground=IslandWorld.Height(0,-80)+.25f;floor.transform.position=At(0,-80,-.75f);
        var car=Car(At(0,-80));var bot=Actor<BotAgent>("Driving AI",At(2,-80));car.EnterBot(bot);car.speed=18;
        var route=(List<Vector3>)typeof(BotAgent).GetField("drivePath",Flags).GetValue(bot);for(int i=1;i<=4;i++)route.Add(At(0,-80+i*60));
        Set(bot,"driveDestination",At(0,160));Set(bot,"drivePrevious",car.transform.position);Set(bot,"driveProgressAt",Time.time);Set(bot,"driveBest",float.PositiveInfinity);
        source.transform.position=At(12,-75);car.Damage(15,source);Check(bot.VehicleAttacksObserved==1,"car body gunfire informs AI driver of attack direction");
        Physics.SyncTransforms();float yaw=car.transform.eulerAngles.y;Call(bot,"TickDriving",.05f);Check(bot.DrivingEvasions>0&&Mathf.Abs(Mathf.DeltaAngle(yaw,car.transform.eulerAngles.y))>.1f,"under-fire AI driver actually steers evasively");
        car.health=120;car.speed=0;Call(bot,"TickDriving",.05f);Check(!bot.vehicle&&car.Available,"critically damaged AI car is abandoned before exploding");
        Remove(bot);UnityEngine.Object.DestroyImmediate(car.gameObject);
        car=Car(At(0,-120));var other=Car(At(0,-116));bot=Actor<BotAgent>("Rammed AI",At(2,-116));other.EnterBot(bot);
        var pilot=Actor<PlayerAgent>("Ramming player driver",At(2,-120));car.Enter(pilot);car.speed=20;Physics.SyncTransforms();
        car.Drive(1,0,false,.05f);
        Check(bot.VehicleAttacksObserved>0&&other.health<450,"production vehicle sweep damages AI car and informs its driver");
        Remove(bot);Remove(pilot);UnityEngine.Object.DestroyImmediate(car.gameObject);UnityEngine.Object.DestroyImmediate(other.gameObject);
    }
}

