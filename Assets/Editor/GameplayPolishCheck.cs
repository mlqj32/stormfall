using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Stormfall;

[InitializeOnLoad]
public static class GameplayPolishCheck
{
    const string Pending="storm.gameplay.polish",LootOnly="storm.gameplay.lootOnly";
    static string Folder=>SessionState.GetBool(LootOnly,false)?"Validation/LootFocusColor":"Validation/GameplayPolish";
    const BindingFlags Flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    static readonly List<string> results=new List<string>();
    static GameObject root;static StormGame game;
    static GameplayPolishCheck(){EditorApplication.playModeStateChanged+=OnPlay;}
    public static void Run(){Begin(false);}
    public static void RunLoot(){Begin(true);}
    static void Begin(bool lootOnly){EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);SessionState.SetBool(LootOnly,lootOnly);SessionState.SetBool(Pending,true);EditorApplication.EnterPlaymode();}
    static void OnPlay(PlayModeStateChange state){if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(Pending,false)){SessionState.SetBool(Pending,false);EditorApplication.delayCall+=Checks;}}
    static void Check(bool ok,string text){results.Add((ok?"PASS ":"FAIL ")+text);if(!ok)throw new Exception(text);}
    static object Get(object o,string field)=>o.GetType().GetField(field,Flags).GetValue(o);
    static void Set(object o,string field,object value)=>o.GetType().GetField(field,Flags).SetValue(o,value);
    static object Call(object o,string method,params object[] args)=>o.GetType().GetMethod(method,Flags).Invoke(o,args);
    static GameObject New(string name,Vector3 position){var o=new GameObject(name);o.transform.SetParent(root.transform);o.transform.position=position;return o;}
    static void Checks()
    {
        Directory.CreateDirectory(Folder);var layout=IslandLayout.Capture();int exit=1;
        try
        {
            root=new GameObject("Bounded gameplay fixture");var host=New("Inactive game",Vector3.zero);host.SetActive(false);
            game=host.AddComponent<StormGame>();StormGame.I=game;game.state=MatchState.Playing;game.automated=true;game.matchRoot=root.transform;
            game.cam=New("One small fixture camera",Vector3.zero).AddComponent<Camera>();game.cam.enabled=false;
            var provider=New("Inactive world materials",Vector3.zero);provider.SetActive(false);game.world=provider.AddComponent<IslandWorld>();IslandWorld.I=game.world;
            var material=new Material(Shader.Find("Unlit/Color"));material.color=new Color(.25f,.29f,.3f);
            game.world.dark=game.world.metal=game.world.white=game.world.red=game.world.gold=game.world.cyan=game.world.wood=material;
            bool lootOnly=SessionState.GetBool(LootOnly,false);
            if(!lootOnly){Zones();Parachute();}Loot();
            Check(UnityEngine.Object.FindObjectsByType<BotAgent>(FindObjectsSortMode.None).Length==0,"no AI population or full match loaded");
            string summary=lootOnly?"LOOT_FOCUS_COLOR_PASS checks="+results.Count+" fullMaps=0 fullMatches=0 realCharacterModels=0":"GAMEPLAY_POLISH_PASS checks="+results.Count+" maps=4 zoneSeedsPerMap=256 fullMaps=0 fullMatches=0 realCharacterModels=0";
            File.WriteAllText(Folder+"/summary.txt",summary+"\n");Debug.Log(summary);exit=0;
        }
        catch(Exception e){Debug.LogException(e);results.Add("FAIL "+e);File.WriteAllText(Folder+"/summary.txt","FAIL "+e);}
        finally{File.WriteAllLines(Folder+"/results.txt",results);if(root)UnityEngine.Object.DestroyImmediate(root);IslandLayout.Restore(layout);StormGame.I=null;IslandWorld.I=null;StormFX.I=null;EditorApplication.Exit(exit);}
    }
    static void Zones()
    {
        var csv=new List<string>{"map,seed,first_x,first_z,final_x,final_z"};var spread=new List<string>();
        for(int map=0;map<4;map++)
        {
            IslandLayout.SelectVariant(map);var unique=new HashSet<Vector2>();var quadrants=new int[4];int outer=0;var first=new HashSet<Vector2>();
            for(int i=0;i<256;i++)
            {
                int seed=7919*i+map*104729+37;
                var plan=SafetyZonePlan.Build(seed,map,p=>IslandLayout.RawHeight(p.x,p.y)>8);
                var copy=SafetyZonePlan.Build(seed,map,p=>IslandLayout.RawHeight(p.x,p.y)>8);
                UnityEngine.Random.InitState(i+916);var expected=UnityEngine.Random.state;
                var independent=SafetyZonePlan.Build(seed,map,p=>IslandLayout.RawHeight(p.x,p.y)>8);
                Check(UnityEngine.Random.state.Equals(expected),"zone does not consume combat RNG map="+map+" seed="+seed);
                Check(plan.centers[0]==Vector2.zero&&IslandLayout.RawHeight(plan.FinalCenter.x,plan.FinalCenter.y)>8,"initial coverage and land final map="+map+" seed="+seed);
                for(int j=1;j<plan.centers.Length;j++)
                {
                    Check(plan.centers[j]==copy.centers[j]&&plan.centers[j]==independent.centers[j],"replay and external RNG independent phase="+j+" map="+map+" seed="+seed);
                    Check(Vector2.Distance(plan.centers[j],plan.centers[j-1])+Rules.Radii[j]<=Rules.Radii[j-1]+.02f,"nested safe circles phase="+j+" map="+map+" seed="+seed);
                    Check(Vector2.Distance(plan.centers[j],plan.FinalCenter)<=Rules.Radii[j]+.02f,"future destination retained phase="+j+" map="+map+" seed="+seed);
                }
                unique.Add(plan.FinalCenter);first.Add(plan.centers[1]);quadrants[(plan.FinalCenter.x>=0?1:0)+(plan.FinalCenter.y>=0?2:0)]++;
                if(plan.FinalCenter.magnitude>1800)outer++;
                csv.Add(string.Join(",",map,seed,plan.centers[1].x.ToString("F2",System.Globalization.CultureInfo.InvariantCulture),plan.centers[1].y.ToString("F2",System.Globalization.CultureInfo.InvariantCulture),plan.FinalCenter.x.ToString("F2",System.Globalization.CultureInfo.InvariantCulture),plan.FinalCenter.y.ToString("F2",System.Globalization.CultureInfo.InvariantCulture)));
            }
            Check(unique.Count==256&&first.Count==256,"all 256 sampled matches have distinct first and final centers map="+map);
            Check(Array.TrueForAll(quadrants,n=>n>=20)&&outer>=55,"finals cover all quadrants and peripheral land map="+map);
            spread.Add("map="+map+" uniqueFinals="+unique.Count+" uniqueFirst="+first.Count+" quadrants="+string.Join("/",quadrants)+" finalsBeyond1800m="+outer+"/256");
            // Exercise production preparation and every actual phase transition on
            // raw terrain, without generating roads, buildings or rendered maps.
            var staticFlags=BindingFlags.Static|BindingFlags.NonPublic;
            typeof(IslandLayout).GetField("preparing",staticFlags).SetValue(null,true);
            for(int run=0;run<3;run++)
            {
                game.mapIndex=map;int seed=map*4789+run*8191+193;Set(game,"<MatchSeed>k__BackingField",seed);
                Set(game,"safetyZonePlan",null);game.phase=0;game.zoneClock=0;game.zoneCenter=Vector2.zero;game.zoneRadius=Rules.Radii[0];Call(game,"PreparePhase");
                var actual=(SafetyZonePlan)Get(game,"safetyZonePlan");
                Check(actual.seed==seed&&actual.map==map&&game.nextCenter==actual.centers[1],"production plan uses current match seed/map map="+map+" run="+run);
                Check(IslandLayout.RawHeight(actual.FinalCenter.x,actual.FinalCenter.y)>8&&!game.world.Blocked(IslandWorld.Ground(actual.FinalCenter.x,actual.FinalCenter.y),3),"production destination land and unobstructed map="+map+" run="+run);
                for(int phase=0;phase<6;phase++)
                {
                    var start=actual.centers[phase];game.TickZone(Rules.Holds[phase]);
                    Check(game.zoneCenter==start&&Mathf.Abs(game.zoneRadius-Rules.Radii[phase])<.02f,"hold preserves circle phase="+phase+" map="+map);
                    game.TickZone(Rules.Moves[phase]*.5f);
                    Check(Vector2.Distance(game.zoneCenter,Vector2.Lerp(start,actual.centers[phase+1],.5f))<.05f,"closing interpolates center phase="+phase+" map="+map);
                    game.TickZone(Rules.Moves[phase]*.5f);
                    Check(game.phase==phase+1&&game.zoneCenter==actual.centers[phase+1]&&Mathf.Abs(game.zoneRadius-Rules.Radii[phase+1])<.02f,"transition reaches planned circle phase="+phase+" map="+map);
                }
                Check(game.zoneRadius==0,"final still closes completely map="+map+" run="+run);
            }
            Check(IslandLayout.Plots.Count==0&&IslandLayout.Roads.Count==0,"terrain-only test did not generate map map="+map);
        }
        File.WriteAllLines(Folder+"/zone-samples.csv",csv);File.WriteAllLines(Folder+"/zone-spread.txt",spread);
    }
    static PlayerAgent Actor(Vector3 position)
    {
        var o=New("One primitive player",position);o.SetActive(false);var p=o.AddComponent<PlayerAgent>();p.enabled=false;p.isPlayer=true;p.deployment=DeploymentStage.Landed;
        p.motor=o.AddComponent<CharacterController>();p.motor.height=1.8f;p.motor.radius=.34f;p.motor.center=Vector3.up*.9f;
        p.water=o.AddComponent<WaterMotion>();p.water.enabled=false;o.SetActive(true);game.player=p;return p;
    }
    static void Parachute()
    {
        game.mapIndex=3;IslandLayout.SelectVariant(3);
        typeof(IslandLayout).GetField("preparing",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,true);
        var p=Actor(new Vector3(0,900,0));p.motor.enabled=false;var flight=New("Isolated descent",Vector3.zero).AddComponent<AirborneDeployment>();flight.enabled=false;
        float floor=Mathf.Max(IslandWorld.Height(0,0),WaterMotion.SeaLevel-1.1f);
        foreach(float height in new[]{1000f,500f,220.1f})
        {p.deployment=DeploymentStage.Freefall;p.transform.position=new Vector3(0,floor+height,0);Check(!flight.OpenParachute(p)&&p.deployment==DeploymentStage.Freefall&&p.transform.childCount==0,"cannot manually deploy early height="+height);}
        Check(!AirborneDeployment.ShouldAutoOpen(DeploymentStage.Aboard,1)&&!AirborneDeployment.ShouldAutoOpen(DeploymentStage.Landed,1),"only freefall permits automatic deployment");
        foreach(int fps in new[]{30,60,120})
        {
            p.deployment=DeploymentStage.Freefall;p.transform.position=new Vector3(0,floor+221,0);int frames=0;
            while(p.deployment==DeploymentStage.Freefall&&frames++<fps)Call(flight,"Descend",p,1f/fps);
            float opened=p.transform.position.y-floor;
            Check(p.deployment==DeploymentStage.Parachute&&opened<=220&&opened>216,"automatic near-ground opening fps="+fps);
            Check(!flight.OpenParachute(p)&&p.transform.childCount==1,"no duplicate canopy fps="+fps);
            frames=0;while(p.deployment!=DeploymentStage.Landed&&frames++<fps*15)Call(flight,"Descend",p,1f/fps);
            Check(p.deployment==DeploymentStage.Landed&&p.motor.enabled&&Mathf.Abs(p.transform.position.y-floor-.2f)<.02f,"automatic canopy reaches ground fps="+fps);
            foreach(Transform child in p.transform)UnityEngine.Object.DestroyImmediate(child.gameObject);
            p.motor.enabled=false;
        }
        p.deployment=DeploymentStage.Freefall;p.transform.position=new Vector3(0,floor+220,0);
        Check(flight.OpenParachute(p),"220 m boundary permits auto deployment");
        UnityEngine.Object.DestroyImmediate(p.gameObject);UnityEngine.Object.DestroyImmediate(flight.gameObject);
    }
    static void Loot()
    {
        var fx=New("Bounded pickup effects",Vector3.zero).AddComponent<StormFX>();fx.Init();fx.enabled=false;
        var p=Actor(new Vector3(200,100,0));p.vestLevel=p.helmetLevel=3;p.vestDurability=p.helmetDurability=250;p.hasNightVision=true;
        game.cam.transform.position=p.Eye;game.cam.nearClipPlane=.05f;game.cam.farClipPlane=20;game.cam.fieldOfView=60;game.cam.depthTextureMode=DepthTextureMode.Depth;
        game.cam.clearFlags=CameraClearFlags.SolidColor;game.cam.backgroundColor=new Color(.1f,.14f,.17f);
        var loot=game.SpawnLoot(p.transform.position+new Vector3(.5f,0,2),LootKind.Vest1);loot.ShowVisual(true);Physics.SyncTransforms();
        var theme=new StormUITheme();
        foreach(var kind in new[]{LootKind.Vest1,LootKind.Helmet1,LootKind.NightVision})
        {
            loot.kind=kind;Aim(p,loot);
            Check(p.nearby==loot&&loot.CanCollect(p)&&!loot.CanAccept(p),"unavailable item stays focusable "+kind);
            Check(!p.CollectFocusedLoot()&&!loot.taken&&loot.gameObject.activeSelf&&game.toast==loot.AcceptanceFailure(p),"E explains refusal without losing item "+kind);
            Check(theme.TextWidth(loot.AcceptanceFailure(p).Replace("无法拾取：",""),10)<=220,"unavailable reason fits HUD panel "+kind);
        }
        var outline=game.cam.gameObject.AddComponent<LootFocusOutline>();RenderFocus(outline,loot,false);
        loot.kind=LootKind.Medkit;Aim(p,loot);int before=p.medkits;
        Check(p.nearby==loot&&loot.CanAccept(p),"ordinary medical supplies remain accepted at full health");RenderFocus(outline,loot,true);
        Check(p.CollectFocusedLoot()&&p.medkits==before+1&&loot.taken,"accepted focused item collects exactly once");
        Check(!p.CollectFocusedLoot()&&p.medkits==before+1,"spent pickup cannot duplicate");
        var other=game.SpawnLoot(p.transform.position+new Vector3(-.5f,0,2),LootKind.Helmet1);other.ShowVisual(true);Physics.SyncTransforms();Aim(p,other);Check(p.nearby==other,"crosshair switches to next model after collection");
        var wall=New("One occluding wall",p.transform.position+new Vector3(-.25f,.8f,1));wall.AddComponent<BoxCollider>().size=new Vector3(2,2,.15f);Physics.SyncTransforms();p.RefreshLootFocus();Check(!p.nearby,"wall blocks even rejected-item focus");
        wall.SetActive(false);game.paused=true;p.RefreshLootFocus();Check(!p.nearby,"pause removes loot focus");game.paused=false;
        theme.Dispose();UnityEngine.Object.DestroyImmediate(p.gameObject);
    }
    static void Aim(PlayerAgent player,LootPickup item){game.cam.transform.LookAt(item.FocusRenderers[0].bounds.center);player.RefreshLootFocus();}
    static Texture2D Read(RenderTexture rt){var old=RenderTexture.active;RenderTexture.active=rt;var t=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);t.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);t.Apply();RenderTexture.active=old;return t;}
    static void RenderFocus(LootFocusOutline outline,LootPickup item,bool accepted)
    {
        var previous=RenderTexture.active;var source=new RenderTexture(384,240,24);var target=new RenderTexture(384,240,0);game.cam.targetTexture=source;game.cam.Render();outline.Composite(source,target);
        Check(outline.Highlighted==item&&outline.DrawnRenderers>0,"outline renders actual focused item accepted="+accepted);
        Color expected=accepted?new Color(1,.77f,.19f):StormUITheme.Red;var mat=(Material)Get(outline,"material");
        Check(mat.GetColor("_OutlineColor")==expected,"outline uses gold/red acceptance color accepted="+accepted);
        var baseline=Read(source);var rendered=Read(target);var a=baseline.GetPixels32();var b=rendered.GetPixels32();int changed=0;
        for(int i=0;i<a.Length;i++)if(Math.Abs(a[i].r-b[i].r)+Math.Abs(a[i].g-b[i].g)+Math.Abs(a[i].b-b[i].b)>25)changed++;
        Check(changed>5&&changed<a.Length/8,"outline changes edge pixels without white screen mask accepted="+accepted+" pixels="+changed);
        File.WriteAllBytes(Folder+(accepted?"/available-outline.png":"/unavailable-outline.png"),rendered.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(baseline);UnityEngine.Object.DestroyImmediate(rendered);game.cam.targetTexture=null;RenderTexture.active=previous;source.Release();target.Release();UnityEngine.Object.DestroyImmediate(source);UnityEngine.Object.DestroyImmediate(target);
    }
}
