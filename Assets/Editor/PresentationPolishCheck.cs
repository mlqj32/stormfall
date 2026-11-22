using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UniGLTF.SpringBoneJobs;
using UniGLTF.SpringBoneJobs.InputPorts;
using VRM;
using Stormfall;

// Isolated actors, one vehicle and one house at a time. No generated map/match.
public static class PresentationPolishCheck
{
    const string Folder="Validation/PresentationPolish";
    const BindingFlags Flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    static readonly List<string> results=new List<string>();
    static GameObject fixture;static StormGame game;static Camera camera;
    static void Set(object target,string name,object value)=>target.GetType().GetField(name,Flags).SetValue(target,value);
    static object Call(object target,string name,params object[] args)=>target.GetType().GetMethod(name,Flags).Invoke(target,args);
    static void Check(bool ok,string label){results.Add((ok?"PASS ":"FAIL ")+label);if(!ok)throw new Exception(label);}
    static GameObject New(string name){var go=new GameObject(name);go.transform.SetParent(fixture.transform,false);return go;}
    public static void Run()
    {
        Directory.CreateDirectory(Folder);
        bool hadName=PlayerPrefs.HasKey(PlayerProfile.Key),hadCharacter=PlayerPrefs.HasKey("storm.character");
        string oldName=PlayerPrefs.GetString(PlayerProfile.Key);int oldCharacter=PlayerPrefs.GetInt("storm.character");int exit=1;
        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            fixture=new GameObject("Small presentation fixtures");
            var director=New("Inactive director");director.SetActive(false);game=director.AddComponent<StormGame>();StormGame.I=game;
            var hud=director.AddComponent<StormHUD>();Set(hud,"g",game);
            game.state=MatchState.Menu;
            for(int i=0;i<CharacterRoster.Names.Length;i++)Check(game.SelectPlayerCharacter(i)&&game.PlayerCharacterIndex==i&&PlayerPrefs.GetInt("storm.character")==i,"direct character selection persists "+i);
            Check(!game.SelectPlayerCharacter(-1)&&!game.SelectPlayerCharacter(15)&&game.PlayerCharacterIndex==14,"invalid character selection cannot overwrite saved slot");
            game.state=MatchState.Playing;Check(!game.SelectPlayerCharacter(0)&&game.PlayerCharacterIndex==14,"character cannot change mid-match");game.state=MatchState.Menu;
            Set(hud,"nicknameDraft","  星薇star  ");Call(hud,"SaveNickname");
            Check(PlayerProfile.Name=="星薇star"&&(string)typeof(StormHUD).GetField("nicknameDraft",Flags).GetValue(hud)==PlayerProfile.Name,"nickname save persists cleaned name");
            Check((float)typeof(StormHUD).GetField("nicknameSavedUntil",Flags).GetValue(hud)>Time.unscaledTime+2.9f,"nickname save starts three-second confirmation");
            Check(Mathf.Abs(PlayerAgent.WalkSpeed/5.5f-1.05f)<.0001f&&Mathf.Abs(PlayerAgent.SpawnWalkSpeed/5.2f-1.05f)<.0001f,"ordinary and spawn-island walk translation increased five percent");
            var library=Resources.Load<LocomotionClipSet>("Stormfall/Locomotion");Check(library.walk==library.run,"walking and running still use one shared clip");
            RenderSettings.fog=false;RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.65f,.65f,.68f);
            var light=New("Small fixture light").AddComponent<Light>();light.type=LightType.Directional;light.intensity=.85f;light.transform.rotation=Quaternion.Euler(38,-24,0);
            camera=New("Fixture camera").AddComponent<Camera>();camera.enabled=false;camera.nearClipPlane=.05f;camera.farClipPlane=80;camera.fieldOfView=40;camera.backgroundColor=new Color(.12f,.15f,.2f);camera.clearFlags=CameraClearFlags.SolidColor;game.cam=camera;
            DriverCheck();SpringCheck('O');SpringCheck('B');HouseCheck();
            Check(Contrast(StormUITheme.Paper,new Color(.15f,.16f,.17f))>7,"notice and result captions retain high contrast over bright ground");
            Debug.Log("PRESENTATION_POLISH_PASS checks="+results.Count);exit=0;
        }
        catch(Exception e){Debug.LogException(e);results.Add("FAIL "+e.Message);}
        finally
        {
            File.WriteAllLines(Folder+"/results.txt",results);
            if(hadName)PlayerPrefs.SetString(PlayerProfile.Key,oldName);else PlayerPrefs.DeleteKey(PlayerProfile.Key);
            if(hadCharacter)PlayerPrefs.SetInt("storm.character",oldCharacter);else PlayerPrefs.DeleteKey("storm.character");PlayerPrefs.Save();
            if(fixture)UnityEngine.Object.DestroyImmediate(fixture);StormGame.I=null;IslandWorld.I=null;
        }
        EditorApplication.Exit(exit);
    }
    static PlayerAgent Actor(char slot)
    {
        var root=New("Single actor "+slot);root.SetActive(false);var actor=root.AddComponent<PlayerAgent>();actor.enabled=false;actor.isPlayer=true;actor.deployment=DeploymentStage.Landed;actor.water=root.AddComponent<WaterMotion>();actor.water.enabled=false;
        actor.motor=root.AddComponent<CharacterController>();actor.motor.height=1.8f;actor.motor.center=Vector3.up*.9f;actor.motor.enabled=false;
        var model=UnityEngine.Object.Instantiate(Resources.Load<GameObject>("Stormfall/Characters/AnimeFemale_"+slot),root.transform);
        actor.visual=model.transform;
        var rig=new FemaleCharacterRig(actor,model.GetComponent<Animator>());typeof(Combatant).GetProperty("CharacterRig").SetValue(actor,rig);
        foreach(var renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            renderer.updateWhenOffscreen=true;
            renderer.sharedMaterials=renderer.sharedMaterials.Select(m=>{var copy=new Material(m);copy.shader=Shader.Find("Stormfall/CharacterSurface");return copy;}).ToArray();
        }
        actor.gun=new GameObject("Hidden held weapon").transform;actor.gun.SetParent(model.transform,false);
        Set(actor,"bodyRenderers",model.GetComponentsInChildren<Renderer>(true));Set(actor,"worldWeaponRenderers",new Renderer[0]);
        Set(actor,"viewmodel",New("Hidden first person weapon").transform);Set(actor,"fists",New("Hidden first person fists").transform);
        return actor;
    }
    static void DestroyActor(PlayerAgent actor)
    {
        foreach(var renderer in actor.visual.GetComponentsInChildren<SkinnedMeshRenderer>())foreach(var material in renderer.sharedMaterials)UnityEngine.Object.DestroyImmediate(material);
        var sampler=actor.visual.GetComponent<AuthoredLocomotion>();if(sampler)Call(sampler,"OnDestroy");UnityEngine.Object.DestroyImmediate(actor.gameObject);
    }
    static void DriverCheck()
    {
        game.state=MatchState.Playing;game.automated=true;
        var worldRoot=New("Inactive material provider");worldRoot.SetActive(false);var world=worldRoot.AddComponent<IslandWorld>();IslandWorld.I=world;
        world.dark=new Material(Shader.Find("Standard")){color=new Color(.055f,.065f,.075f)};
        world.metal=new Material(Shader.Find("Standard")){color=new Color(.3f,.38f,.41f)};world.gold=new Material(Shader.Find("Standard")){color=new Color(.94f,.72f,.22f)};
        var actor=Actor('B');actor.gameObject.SetActive(true);game.player=actor;
        var rover=RoverVehicle.Spawn(Vector3.zero,fixture.transform);rover.enabled=false;
        Check(rover.Enter(actor),"player enters isolated real rover");
        foreach(bool third in new[]{false,true})
        {
            actor.SetPerspective(third);Call(actor,"LateUpdate");
            Check(actor.thirdPerson==third&&actor.visual.GetComponentsInChildren<SkinnedMeshRenderer>().All(r=>r.enabled&&r.shadowCastingMode==ShadowCastingMode.On),"driver visible from external vehicle camera without changing on-foot view "+third);
        }
        var animator=actor.visual.GetComponent<Animator>();var hips=animator.GetBoneTransform(HumanBodyBones.Hips);
        Check(hips.position.y>.7f&&hips.position.y<1.05f&&Mathf.Abs(hips.position.x+.4f)<.1f,"driver pelvis lies on left seat cushion");
        Check(actor.head.position.y>1.3f&&actor.head.position.y<2,"driver head remains above seat and below roll cage");
        Check(Vector3.Dot(actor.transform.forward,rover.transform.forward)>.999f,"driver follows vehicle heading");
        // The scene-level vehicle instancer is inactive in this tiny fixture.
        foreach(var r in rover.GetComponentsInChildren<Renderer>()){r.enabled=true;r.forceRenderingOff=false;r.shadowCastingMode=ShadowCastingMode.On;}
        camera.fieldOfView=40;camera.transform.position=new Vector3(3.4f,2.9f,4.8f);camera.transform.LookAt(new Vector3(0,1,0));Shot("driver-visible");
        rover.transform.rotation=Quaternion.Euler(0,87,0);rover.PoseOccupant(actor);
        Check(Vector3.Dot(actor.transform.forward,rover.transform.forward)>.999f,"driver turns with rover");
        Check(rover.Exit()&&actor.thirdPerson&&actor.motor.enabled,"exit restores last on-foot perspective and controller");
        actor.thirdPerson=false;actor.transform.position=rover.transform.position+Vector3.right*2;Check(rover.Enter(actor)&&rover.Exit()&&!actor.thirdPerson,"first person preference survives entering and exiting");
        DestroyActor(actor);game.player=null;UnityEngine.Object.DestroyImmediate(rover.gameObject);
        UnityEngine.Object.DestroyImmediate(world.dark);UnityEngine.Object.DestroyImmediate(world.metal);UnityEngine.Object.DestroyImmediate(world.gold);UnityEngine.Object.DestroyImmediate(worldRoot);IslandWorld.I=null;
    }
    static void SpringCheck(char slot)
    {
        var stationary=Actor(slot);var moving=Actor(slot);
        stationary.CharacterRig.Airborne(DeploymentStage.Aboard);moving.CharacterRig.Airborne(DeploymentStage.Aboard);
        CharacterSpringBatch.AnchorToActor(stationary);CharacterSpringBatch.AnchorToActor(moving);
        var a=stationary.visual.GetComponentsInChildren<VRMSpringBone>(true);var b=moving.visual.GetComponentsInChildren<VRMSpringBone>(true);
        Check(a.Length>0&&a.All(s=>s.m_center==stationary.transform)&&b.All(s=>s.m_center==moving.transform),"all hair springs use travelling actor frame "+slot);
        var ca=SpringBuffers.Create(stationary.visual.gameObject,out var fastA);var cb=SpringBuffers.Create(moving.visual.gameObject,out var fastB);
        var combiner=new FastSpringBoneBufferCombiner();var scheduler=new FastSpringBoneScheduler(combiner);
        try
        {
            if(ca!=null)combiner.Register(ca,null);if(cb!=null)combiner.Register(cb,null);
            foreach(var spring in a.Concat(b))spring.m_updateType=VRMSpringBone.SpringBoneUpdateType.Manual;
            for(int frame=0;frame<100;frame++)
            {
                moving.transform.position=new Vector3(frame*2.2f,1000,frame*.4f);stationary.transform.position=Vector3.up*1000;
                foreach(var s in a)if(!fastA.Contains(s))s.ManualUpdate(1f/60);
                foreach(var s in b)if(!fastB.Contains(s))s.ManualUpdate(1f/60);
                scheduler.Schedule(1f/60).Complete();
            }
            var ab=stationary.visual.GetComponentsInChildren<Transform>();var bb=moving.visual.GetComponentsInChildren<Transform>();
            float error=0;for(int i=0;i<ab.Length;i++)error=Mathf.Max(error,Vector3.Distance(stationary.transform.InverseTransformPoint(ab[i].position),moving.transform.InverseTransformPoint(bb[i].position)));
            Check(error<.035f,"hair stays with aircraft at 134 m/s; local pose deviation="+error+" model="+slot);
            moving.transform.position=Vector3.zero;moving.gameObject.SetActive(true);camera.transform.position=new Vector3(2,1.7f,-3);camera.transform.LookAt(new Vector3(0,1.2f,0));Shot("cabin-hair-"+slot);
        }
        finally{scheduler.Dispose();ca?.Dispose();cb?.Dispose();DestroyActor(stationary);DestroyActor(moving);}
    }
    static void HouseCheck()
    {
        for(int biome=0;biome<4;biome++)for(int variant=0;variant<6;variant++)
        {
            var model=Architecture.Build(variant,biome);
            try
            {
                Check(ArchitectureSurfaceAudit.WindowSillConflicts(model.near)==0&&ArchitectureSurfaceAudit.WindowSillConflicts(model.medium)==0&&ArchitectureSurfaceAudit.WindowSillConflicts(model.far)==0,"no coplanar sill/wall surfaces biome="+biome+" variant="+variant);
                if(biome==3&&variant==0)
                {
                    var house=New("One house close view");var materials=new List<Material>();
                    for(int i=0;i<8;i++){var p=new GameObject("Surface "+i);p.transform.SetParent(house.transform,false);p.AddComponent<MeshFilter>().sharedMesh=model.near[i];var mat=new Material(Shader.Find("Standard")){color=i==2||i==5?new Color(.22f,.38f,.42f):i==3?new Color(.3f,.21f,.13f):new Color(.62f,.57f,.47f)};materials.Add(mat);p.AddComponent<MeshRenderer>().sharedMaterial=mat;}
                    camera.transform.position=new Vector3(-5.2f,2,-9.5f);camera.transform.LookAt(new Vector3(-4.7f,1.3f,-6));Shot("window-sill-fixed");
                    UnityEngine.Object.DestroyImmediate(house);foreach(var m in materials)UnityEngine.Object.DestroyImmediate(m);
                }
            }
            finally{var meshes=new HashSet<Mesh>(model.near.Concat(model.medium).Concat(model.far));foreach(var mesh in meshes)UnityEngine.Object.DestroyImmediate(mesh);}
        }
    }
    static float Contrast(Color a,Color b)
    {float L(Color c){var l=c.linear;return .2126f*l.r+.7152f*l.g+.0722f*l.b;}return (L(a)+.05f)/(L(b)+.05f);}
    static void Shot(string name)
    {
        // Explicit baked meshes keep edit-mode captures independent of skinning refresh.
        var objects=new List<GameObject>();var meshes=new List<Mesh>();var skins=fixture.GetComponentsInChildren<SkinnedMeshRenderer>();
        foreach(var skin in skins)if(skin.enabled){var mesh=new Mesh();skin.BakeMesh(mesh);meshes.Add(mesh);var go=new GameObject("Baked capture pose");go.transform.SetPositionAndRotation(skin.transform.position,skin.transform.rotation);go.transform.localScale=skin.transform.lossyScale;go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterials=skin.sharedMaterials;objects.Add(go);skin.enabled=false;}
        var rt=RenderTexture.GetTemporary(640,400,24);var old=RenderTexture.active;var tex=new Texture2D(640,400,TextureFormat.RGB24,false);
        try{camera.targetTexture=rt;camera.aspect=1.6f;camera.Render();RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,640,400),0,0);tex.Apply();File.WriteAllBytes(Folder+"/"+name+".png",tex.EncodeToPNG());}
        finally{camera.targetTexture=null;RenderTexture.active=old;RenderTexture.ReleaseTemporary(rt);UnityEngine.Object.DestroyImmediate(tex);foreach(var go in objects)UnityEngine.Object.DestroyImmediate(go);foreach(var mesh in meshes)UnityEngine.Object.DestroyImmediate(mesh);foreach(var s in skins)s.enabled=true;}
    }
}
