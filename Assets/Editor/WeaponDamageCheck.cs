using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Stormfall;

[InitializeOnLoad]
public static class WeaponDamageCheck
{
    const string Pending="storm.weapon.damage",Folder="Validation/WeaponDamage";
    const BindingFlags Flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    static readonly List<string> results=new List<string>();
    static GameObject root;static StormGame game;static StormFX fx;static PlayerAgent shooter;static Combatant victim;
    static WeaponDamageCheck(){EditorApplication.playModeStateChanged+=OnPlay;}
    public static void Run(){EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);SessionState.SetBool(Pending,true);EditorApplication.EnterPlaymode();}
    static void OnPlay(PlayModeStateChange state){if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(Pending,false)){SessionState.SetBool(Pending,false);EditorApplication.delayCall+=Checks;}}
    static void Check(bool ok,string text){results.Add((ok?"PASS ":"FAIL ")+text);if(!ok)throw new Exception(text);}
    static void Set(object o,string field,object value)=>o.GetType().GetField(field,Flags).SetValue(o,value);
    static object Get(object o,string field)=>o.GetType().GetField(field,Flags).GetValue(o);
    static GameObject New(string name,Vector3 p){var o=new GameObject(name);o.transform.SetParent(root.transform);o.transform.position=p;return o;}
    static T Actor<T>(Vector3 p) where T:Combatant
    {
        var o=New(typeof(T).Name,p);o.SetActive(false);var a=o.AddComponent<T>();a.enabled=false;a.callsign=typeof(T).Name;a.armor=0;a.deployment=DeploymentStage.Landed;
        a.motor=o.AddComponent<CharacterController>();a.motor.height=1.8f;a.motor.radius=.34f;a.motor.center=Vector3.up*.9f;
        a.water=o.AddComponent<WaterMotion>();a.water.enabled=false;
        var head=New("Precise head",p+Vector3.up*1.68f);head.transform.SetParent(o.transform,true);a.headHitbox=head.AddComponent<SphereCollider>();a.headHitbox.isTrigger=true;a.headHitbox.radius=.235f;
        o.SetActive(true);return a;
    }
    static string N(float value)=>value.ToString("0.###",CultureInfo.InvariantCulture);
    static void ResetTarget(int level=0,float shield=0)
    {
        victim.health=1000;victim.dead=false;victim.armor=shield;victim.helmetLevel=victim.vestLevel=level;
        victim.helmetDurability=EquipmentRules.MaxDurability(true,level);victim.vestDurability=EquipmentRules.MaxDurability(false,level);victim.protectedUntil=0;
    }
    static void Checks()
    {
        Directory.CreateDirectory(Folder);int exit=1;
        try
        {
            root=new GameObject("Two controller weapon fixture");var host=New("Inactive game",Vector3.zero);host.SetActive(false);game=host.AddComponent<StormGame>();StormGame.I=game;game.state=MatchState.Playing;game.automated=true;game.matchRoot=root.transform;
            game.cam=New("Small fixture camera",new Vector3(0,101,0)).AddComponent<Camera>();game.cam.enabled=false;
            fx=New("Bounded effect pools",Vector3.zero).AddComponent<StormFX>();fx.Init();fx.enabled=false;
            shooter=Actor<PlayerAgent>(new Vector3(0,100,0));game.player=shooter;victim=Actor<Combatant>(new Vector3(0,100,25));
            ProfilesAndMatrix();Anchors();DifficultyParity();ActualShots();ProtectionFeedback();Effects();
            string summary="WEAPON_DAMAGE_PASS checks="+results.Count+" matrixRows=5120 weapons=40 fullMatches=0 stressTests=0";
            File.WriteAllText(Folder+"/summary.txt",summary+"\n");Debug.Log(summary);exit=0;
        }
        catch(Exception e){Debug.LogException(e);results.Add("FAIL "+e);File.WriteAllText(Folder+"/summary.txt","FAIL "+e);}
        finally{File.WriteAllLines(Folder+"/results.txt",results);if(root)UnityEngine.Object.DestroyImmediate(root);StormGame.I=null;StormFX.I=null;EditorApplication.Exit(exit);}
    }
    static void ProfilesAndMatrix()
    {
        var rows=new List<string>{"weapon,category,distance_m,helmet_or_vest_level,initial_energy_shield,hit_area,pellets,health_damage,shield_damage,helmet_wear,vest_wear,total_applied_damage"};
        var profiles=new List<string>{"weapon,category,base_per_pellet,head_multiplier,pellets,full_damage_until_m,falloff_end_m,min_fraction,max_bullet_range_m,ai_engagement_range_m,body_damage_300m_L2,head_damage_300m_L2"};
        foreach(var w in Weapon.All)
        {
            float expectedHead=w.ammunition==AmmoType.Shell12?1.5f:w.category==WeaponClass.Sniper?2.5f:w.category==WeaponClass.DMR?2.35f:w.category==WeaponClass.Assault||w.category==WeaponClass.LMG?2.3f:2f;
            Check(w.HeadshotMultiplier==expectedHead,"head multiplier belongs to weapon role "+w.name);
            Check(w.botRange<w.range&&w.botRange<=140,"AI engagement radius remains bounded "+w.name);
            float prior=w.damage;
            for(int distance=0;distance<=w.range;distance++)
            {
                float damage=w.DamageAtDistance(distance);
                if(float.IsNaN(damage)||damage<=0||damage>prior+.001f)throw new Exception("Non-monotonic or zero damage within range "+w.name+" at "+distance);prior=damage;
            }
            Check(w.DamageAtDistance(-10)==w.damage&&w.DamageAtDistance(w.range+1)==0&&w.DamageAtDistance(float.NaN)==0,"distance bounds / invalid distance cannot create damage "+w.name);
            foreach(int distance in new[]{0,50,100,200,300,500,750,1000})foreach(int level in new[]{0,1,2,3})foreach(float shield in new[]{0f,100f})foreach(bool head in new[]{false,true})
            {
                ResetTarget(level,shield);float helmet=victim.helmetDurability,vest=victim.vestDurability,expectedHealth=1000,expectedShield=shield;
                float durability=head?helmet:vest,total=0;
                for(int pellet=0;pellet<w.pellets;pellet++)
                {
                    float raw=w.HitDamage(distance,head),reduction=level==1?.3f:level==2?.4f:level==3?.55f:0;
                    float covered=Mathf.Min(raw,durability);durability=Mathf.Max(0,durability-raw);float protectedDamage=raw-covered*reduction;
                    float absorbed=Mathf.Min(expectedShield,protectedDamage*.72f);expectedShield-=absorbed;expectedHealth-=protectedDamage-absorbed;
                    bool applied=CombatShot.ApplyHit(shooter,victim,w,distance,head,1,out float dealt,out bool hitShield);total+=dealt;
                    if(applied!=(raw>0)||hitShield!=(absorbed>0))throw new Exception("Applied/absorbed mismatch "+w.name);
                }
                Check(Mathf.Abs(victim.health-expectedHealth)<.005f&&Mathf.Abs(victim.armor-expectedShield)<.005f,"real damage matrix "+w.name+" d="+distance+" armor="+level+" shield="+shield+" head="+head);
                Check(Mathf.Abs(total-(1000-victim.health+shield-victim.armor))<.005f&&(head?victim.vestDurability==vest:victim.helmetDurability==helmet),"actual damage stats and separate head/body protection "+w.name);
                rows.Add(w.name+","+w.category+","+distance+","+level+","+shield+","+(head?"head":"body")+","+w.pellets+","+N(1000-victim.health)+","+N(shield-victim.armor)+","+N(helmet-victim.helmetDurability)+","+N(vest-victim.vestDurability)+","+N(total));
            }
            profiles.Add(w.name+","+w.category+","+N(w.damage)+","+N(w.HeadshotMultiplier)+","+w.pellets+","+N(w.falloffStart)+","+N(w.falloffEnd)+","+N(w.minimumDamage)+","+N(w.range)+","+N(w.botRange)+","+N(FreshHealthDamage(w,300,false,2))+","+N(FreshHealthDamage(w,300,true,2)));
        }
        Check(rows.Count==5121,"all 40 weapons cover eight distances, four protection levels, two shield states and both hit areas");
        File.WriteAllLines(Folder+"/damage-matrix.csv",rows);File.WriteAllLines(Folder+"/weapon-profiles.csv",profiles);
        var hits=new List<string>{"weapon,distance_m,armor_level,initial_energy_shield,area,rounds_to_remove_100hp,ideal_seconds_excluding_reload"};
        foreach(var w in Weapon.All)foreach(int distance in new[]{25,100,300,500})foreach(int level in new[]{0,2,3})foreach(float shield in new[]{0f,100f})foreach(bool head in new[]{false,true})
        {
            ResetTarget(level,shield);int count=0;
            if(w.DamageAtDistance(distance)>0)while(victim.health>900.001f&&count<500)
            {count++;for(int pellet=0;pellet<w.pellets&&victim.health>900.001f;pellet++)CombatShot.ApplyHit(shooter,victim,w,distance,head,1,out _,out _);}
            float time=count>0?(count-1)*w.interval:0;if(w.burstCount>1)time+=(Mathf.Max(0,count-1)/w.burstCount)*Mathf.Max(0,w.burstPause-w.interval);
            hits.Add(w.name+","+distance+","+level+","+shield+","+(head?"head":"body")+","+count+","+N(time));
        }
        File.WriteAllLines(Folder+"/shots-to-kill.csv",hits);
    }
    static Weapon Gun(LootKind kind)=>Weapon.All[Weapon.FromLoot(kind)];
    static float FreshHealthDamage(Weapon weapon,float distance,bool head,int level)
    {
        ResetTarget(level);
        for(int pellet=0;pellet<weapon.pellets;pellet++)CombatShot.ApplyHit(shooter,victim,weapon,distance,head,1,out _,out _);
        return 1000-victim.health;
    }
    static void Anchors()
    {
        Check(Mathf.Abs(Gun(LootKind.M416).DamageAtDistance(300)*.6f-19.789f)<.01f,"M416 at 300m versus L2 vest removes about 19.79 HP, no energy shield");
        Check(Mathf.Abs(Gun(LootKind.Rifle).DamageAtDistance(300)*.6f-22.56f)<.01f,"AKM at 300m versus L2 vest removes 22.56 HP, no energy shield");
        Check(FreshHealthDamage(Gun(LootKind.Kar98k),25,true,2)>100&&FreshHealthDamage(Gun(LootKind.Kar98k),25,true,3)<100,"98K can defeat L2 helmet in one near headshot but intact L3 survives");
        Check(FreshHealthDamage(Gun(LootKind.M24),25,true,2)>100&&FreshHealthDamage(Gun(LootKind.M24),25,true,3)<100,"M24 headshot role respects L2/L3 helmet separation");
        Check(FreshHealthDamage(Gun(LootKind.AWM),25,true,3)>100&&FreshHealthDamage(Gun(LootKind.AWM),25,false,3)>=50,"AWM can defeat L3 helmet and two near body shots defeat L3 vest without shield");
        Check(Gun(LootKind.SMG).DamageAtDistance(25)>Gun(LootKind.SMG).DamageAtDistance(150)&&Gun(LootKind.SMG).DamageAtDistance(300)==0,"SMG is strong close and cannot substitute for a distant rifle");
        Check(Gun(LootKind.S686).damage*Gun(LootKind.S686).pellets*.45f>100&&Gun(LootKind.S686).DamageAtDistance(60)*Gun(LootKind.S686).pellets<30,"shotgun rewards close full-pellet hits but not long-range pellets");
    }
    static void DifficultyParity()
    {
        foreach(var w in Weapon.All)
        {
            foreach(int distance in new[]{0,100,300,500})foreach(int level in new[]{0,1,2,3})foreach(float shield in new[]{0f,100f})foreach(bool head in new[]{false,true})
            {
                var damage=new float[3];
                for(int difficulty=0;difficulty<3;difficulty++)
                {
                    ResetTarget(level,shield);
                    for(int pellet=0;pellet<w.pellets;pellet++)CombatShot.ApplyHit(shooter,victim,w,distance,head,BotAgent.DamageScale(difficulty),out _,out _);
                    damage[difficulty]=1000-victim.health;
                }
                ResetTarget(level,shield);
                for(int pellet=0;pellet<w.pellets;pellet++)CombatShot.ApplyHit(shooter,victim,w,distance,head,1,out _,out _);
                float player=1000-victim.health;
                if(Mathf.Abs(player-damage[1])>.001f||damage[0]>player+.001f||damage[2]<player-.001f)
                    throw new Exception("Difficulty parity failure "+w.name+" distance="+distance+" protection="+level+" shield="+shield+" head="+head);
            }
            Check(true,"standard damage equals player; easy <= player <= hard across protection/distance matrix "+w.name);
        }
        var gun=Gun(LootKind.M416);float originalSpread=gun.spread;gun.spread=0;
        try
        {
            shooter.aiming=true;shooter.thirdPerson=false;shooter.weaponIndex=Weapon.FromLoot(LootKind.M416);shooter.owned[shooter.weaponIndex]=true;
            victim.transform.position=new Vector3(0,100,25);victim.headHitbox.transform.position=victim.transform.position+Vector3.up*1.68f;
            foreach(int difficulty in new[]{0,1,2})foreach(int upgrade in new[]{0,3})foreach(bool head in new[]{false,true})
            {
                game.difficulty=difficulty;shooter.upgrade=upgrade;ResetTarget(2);
                game.cam.transform.position=new Vector3(0,head?101.68f:100.9f,0);game.cam.transform.rotation=Quaternion.identity;Physics.SyncTransforms();
                shooter.magazines[shooter.weaponIndex]=30;Set(shooter,"fireTime",Time.time-1);Set(shooter,"burstRemaining",0);
                int effective=difficulty==0?upgrade:0;float durability=head?150:220;
                float expected=EquipmentRules.Protect(gun.HitDamage(25,head)*(1+effective*.12f),2,ref durability);
                Check(shooter.TryFire()&&Mathf.Abs(1000-victim.health-expected)<.005f&&shooter.EffectiveUpgrade==effective,
                    "actual player ray respects difficulty and cached upgrades difficulty="+difficulty+" upgrade="+upgrade+" head="+head);
            }
            Check(BotAgent.DamageScale(0)==.75f&&BotAgent.DamageScale(1)==1&&BotAgent.DamageScale(2)==1.25f,"difficulty damage scales: easy 75%, standard 100%, hard 125%");
        }
        finally{gun.spread=originalSpread;shooter.upgrade=0;game.difficulty=1;}
    }
    static void ActualShots()
    {
        shooter.aiming=true;shooter.thirdPerson=false;
        foreach(var kind in new[]{LootKind.Rifle,LootKind.M416,LootKind.SMG,LootKind.Sniper,LootKind.Kar98k,LootKind.AWM,LootKind.M249,LootKind.P92,LootKind.Shotgun})
        {
            int index=Weapon.FromLoot(kind);var w=Weapon.All[index];float spread=w.spread;w.spread=0;
            try
            {
                foreach(int distance in new[]{25,300,500})foreach(bool head in new[]{false,true})
                {
                    ResetTarget(2);victim.transform.position=new Vector3(0,100,distance);victim.headHitbox.transform.position=victim.transform.position+Vector3.up*1.68f;
                    game.cam.transform.position=new Vector3(0,head?101.68f:100.9f,0);game.cam.transform.rotation=Quaternion.identity;Physics.SyncTransforms();
                    shooter.weaponIndex=index;shooter.owned[index]=true;shooter.magazines[index]=w.capacity;shooter.hitMarker=shooter.headMarker=shooter.damageDealt=0;Set(shooter,"fireTime",Time.time-1);Set(shooter,"burstRemaining",0);
                    int impacts=fx.CharacterImpacts;Check(shooter.TryFire(),"actual player fires "+w.name);
                    bool inRange=distance<w.range;
                    Check((victim.health<1000)==inRange&&(fx.CharacterImpacts>impacts)==inRange&&(shooter.hitMarker>0)==inRange,"real projectile, hit feedback and damage agree "+w.name+" d="+distance+" head="+head);
                    if(inRange)Check((shooter.headMarker>0)==head&&shooter.damageDealt>0,"real shot uses correct hit area and applied statistic "+w.name);
                }
            }
            finally{w.spread=spread;}
        }
        // Cover and spawn protection must not pretend that a target lost health.
        ResetTarget();victim.transform.position=new Vector3(0,100,25);victim.headHitbox.transform.position=victim.transform.position+Vector3.up*1.68f;game.cam.transform.position=new Vector3(0,100.9f,0);
        var wall=New("Opaque cover",new Vector3(0,101,10));wall.AddComponent<BoxCollider>().size=new Vector3(8,4,.3f);Physics.SyncTransforms();
        shooter.weaponIndex=Weapon.FromLoot(LootKind.M416);shooter.magazines[shooter.weaponIndex]=30;shooter.hitMarker=0;Set(shooter,"fireTime",Time.time-1);int before=fx.CharacterImpacts;
        shooter.TryFire();Check(victim.health==1000&&fx.CharacterImpacts==before&&shooter.hitMarker==0,"wall hit never creates character hit feedback or health damage");UnityEngine.Object.DestroyImmediate(wall);
        var bot=Actor<BotAgent>(new Vector3(20,100,0));bot.weaponType=Weapon.FromLoot(LootKind.M416);bot.target=victim;bot.transform.forward=(victim.transform.position-bot.transform.position).normalized;
        Set(bot,"aimTarget",victim);Set(bot,"aimReady",Time.time-1);Set(bot,"shot",Time.time-1);Set(bot,"ammo",30);Set(bot,"aimPoint",BotAgent.TorsoAimPoint(victim));game.difficulty=1;Physics.SyncTransforms();
        UnityEngine.Random.InitState(2901);ResetTarget();typeof(BotAgent).GetMethod("Shoot",Flags).Invoke(bot,null);
        Check(bot.MagazineAmmo==29&&victim.health<1000,"AI uses the shared weapon hit pipeline at normal difficulty");UnityEngine.Object.DestroyImmediate(bot.gameObject);
    }
    static void ProtectionFeedback()
    {
        var arena=New("Inactive arena rules only",Vector3.zero);arena.SetActive(false);game.arena=arena.AddComponent<TeamArena>();
        ResetTarget();victim.protectedUntil=Time.time+100;
        Check(!CombatShot.ApplyHit(shooter,victim,Gun(LootKind.M416),25,false,1,out float dealt,out _)&&dealt==0&&victim.health==1000,"spawn protection cannot produce false applied damage");
        victim.protectedUntil=0;shooter.team=victim.team=0;
        Check(!CombatShot.ApplyHit(shooter,victim,Gun(LootKind.M416),25,true,1,out dealt,out _)&&dealt==0,"friendly fire cannot produce a false hit");game.arena=null;
        shooter.team=victim.team=-1;ResetTarget(2,100);
        Check(CombatShot.ApplyHit(shooter,victim,Gun(LootKind.M416),300,false,1,out dealt,out bool shield)&&shield&&dealt>19&&dealt<20&&victim.armor<100&&victim.health<1000,"energy shield and health losses add to actual post-vest damage");
    }
    static void Effects()
    {
        var mist=(ParticleSystem)Get(fx,"hitMist");fx.ResetMatchEffects();
        fx.Impact(new Vector3(0,101,25),Vector3.back,true,false);Check(fx.CharacterImpacts==1&&mist.particleCount==11,"character hit emits a real pooled green mist at impact");
        mist.Simulate(.4f,false,false);Check(mist.particleCount==0,"character hit mist expires without a persistent marker");
        Check(StormFX.CharacterImpactSize(500,78,1440)>StormFX.CharacterImpactSize(25,78,1440)&&StormFX.CharacterImpactSize(500,78,1440)<=.72f,"distant hit puff size is legible and bounded");
        fx.Impact(Vector3.zero,Vector3.up,false,false);Check(fx.CharacterImpacts==1,"environment impact does not use character hit mist");
        if(SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null)CaptureEffects(mist);
        fx.ResetMatchEffects();Check(mist.particleCount==0&&fx.CharacterImpacts==0,"menu/restart clears the new effect pool");
    }
    static void CaptureEffects(ParticleSystem mist)
    {
        shooter.gameObject.SetActive(false);victim.motor.enabled=false;
        var body=GameObject.CreatePrimitive(PrimitiveType.Capsule);body.name="Single render mannequin";body.transform.SetParent(root.transform);body.transform.position=new Vector3(0,101,25);body.transform.localScale=new Vector3(.7f,.9f,.7f);body.GetComponent<Renderer>().sharedMaterial=new Material(Shader.Find("Unlit/Color")){color=new Color(.3f,.32f,.4f)};
        var cam=game.cam;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.07f,.08f,.1f);cam.fieldOfView=50;cam.nearClipPlane=.1f;cam.farClipPlane=1500;
        var target=new RenderTexture(640,360,24);target.Create();cam.targetTexture=target;cam.rect=new Rect(0,0,1,1);cam.aspect=640f/360;
        foreach(bool zoom in new[]{false,true})
        {
            cam.transform.position=new Vector3(0,101,zoom?-175:20);cam.transform.rotation=Quaternion.identity;cam.fieldOfView=zoom?EquipmentRules.FieldOfView(4):50;
            cam.ResetProjectionMatrix();
            var projected=cam.WorldToScreenPoint(new Vector3(0,101.9f,25))-cam.WorldToScreenPoint(new Vector3(0,100.1f,25));
            Check(cam.pixelHeight==360&&(!zoom||projected.y>10),"fixture uses full render viewport and effective scope projection height="+N(projected.y));
            fx.ResetMatchEffects();UnityEngine.Random.InitState(170);fx.Impact(new Vector3(0,101,24.62f),Vector3.back,true,false);mist.Simulate(.055f,false,false);
            int green=Capture(cam,zoom?"hit-200m-4x":"hit-close");Check(green>6,"hit puff is visible on target "+(zoom?"200m 4x":"close")+" greenPixels="+green);
            if(zoom)
            {
                var wall=GameObject.CreatePrimitive(PrimitiveType.Cube);wall.name="Render occluder";wall.transform.SetParent(root.transform);wall.transform.position=new Vector3(0,101,20);wall.transform.localScale=new Vector3(10,10,.2f);wall.GetComponent<Renderer>().sharedMaterial=new Material(Shader.Find("Unlit/Color")){color=Color.gray};
                Check(Capture(cam,"hit-occluded-control")==0,"green impact effect is hidden by opaque cover");UnityEngine.Object.DestroyImmediate(wall);
            }
        }
        cam.targetTexture=null;target.Release();UnityEngine.Object.DestroyImmediate(target);UnityEngine.Object.DestroyImmediate(body);
    }
    static int Capture(Camera cam,string name)
    {
        var previous=RenderTexture.active;cam.Render();RenderTexture.active=cam.targetTexture;
        var image=new Texture2D(640,360,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,640,360),0,0);image.Apply();File.WriteAllBytes(Folder+"/"+name+".png",image.EncodeToPNG());int count=0;
        foreach(var p in image.GetPixels32())if(p.g>p.r+12&&p.g>p.b+8&&p.g>35)count++;
        RenderTexture.active=previous;UnityEngine.Object.DestroyImmediate(image);return count;
    }
}
