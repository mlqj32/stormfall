using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Stormfall;

// Edit-mode only: no match, world generation, bots or menu prewarming.
public static class MapCycleCharacterCheck
{
    static string Folder="Validation/MapCycle/Lightweight";
    static readonly List<string> results=new List<string>();
    static void Check(bool ok,string label)
    {results.Add((ok?"PASS ":"FAIL ")+label);if(!ok)throw new Exception(label);}
    public static void Run()
    {
        try
        {
            bool fullRoster=Array.Exists(Environment.GetCommandLineArgs(),a=>a=="-storm-full-roster");
            bool expansion=Array.Exists(Environment.GetCommandLineArgs(),a=>a=="-storm-roster-expansion");
            bool femaleReplacement=Array.Exists(Environment.GetCommandLineArgs(),a=>a=="-storm-female-replacements");
            bool youthfulReplacement=Array.Exists(Environment.GetCommandLineArgs(),a=>a=="-storm-youthful-replacements");
            bool genshinReplacement=Array.Exists(Environment.GetCommandLineArgs(),a=>a=="-storm-genshin-replacements");
            if(fullRoster)Folder="Validation/TitleRoster/Lightweight";
            if(expansion)Folder="Validation/WaterRoster/Characters";
            if(femaleReplacement)Folder="Validation/FemaleOnly/Characters";
            if(youthfulReplacement)Folder="Validation/YouthfulRoster/Characters";
            if(genshinReplacement)Folder="Validation/GenshinRoster/Characters";
            Directory.CreateDirectory(Folder);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            FemaleRosterGuard.Validate();
            var catalog=Resources.Load<CharacterLodCatalog>("Stormfall/CharacterLods/Catalog");
            Check(CharacterRoster.Names.Length==15,"fifteen selectable characters");
            var models=new HashSet<int>();for(int i=0;i<15;i++)models.Add(CharacterRoster.BotIndex(i,81731));
            Check(models.Count==15,"all models participate in AI distribution");
            Check(CharacterRoster.BotIndex(4,81731)==CharacterRoster.BotIndex(4,81731)&&CharacterRoster.BotIndex(4,81731)!=CharacterRoster.BotIndex(4,81732),"AI model selection is stable per slot and varies between seeds");
            for(int slot=0;slot<CharacterRoster.Names.Length;slot++)
            {
                var prefab=Resources.Load<GameObject>("Stormfall/Characters/AnimeFemale_"+(char)('A'+slot));
                foreach(var r in prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    var entry=catalog.entries.Find(e=>e.source==r.sharedMesh);
                    Check(entry!=null&&entry.medium&&entry.far,"LOD catalog slot="+slot+" mesh="+r.name);
                    Check(r.sharedMaterials.All(m=>m&&m.mainTexture),"textures slot="+slot+" mesh="+r.name);
                }
            }
            RenderSettings.fog=false;RenderSettings.ambientMode=AmbientMode.Flat;
            RenderSettings.ambientLight=new Color(.62f,.62f,.65f);
            var sun=new GameObject("Single model key light").AddComponent<Light>();
            sun.type=LightType.Directional;sun.intensity=.85f;sun.transform.rotation=Quaternion.Euler(35,-25,0);
            var camera=new GameObject("Single model camera").AddComponent<Camera>();camera.enabled=false;
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.12f,.15f,.20f);
            camera.nearClipPlane=.05f;camera.farClipPlane=20;camera.fieldOfView=30;
            camera.transform.position=new Vector3(.18f,1.1f,4.2f);
            camera.transform.LookAt(new Vector3(0,.95f,0));
            foreach(char slot in fullRoster?"ABCDEFGHIJKLMNO":genshinReplacement?"IJ":youthfulReplacement?"BO":femaleReplacement?"NO":expansion?"KLMNO":"HIJ")ValidateModel(slot,camera);
            UnityEngine.Object.DestroyImmediate(camera.gameObject);UnityEngine.Object.DestroyImmediate(sun.gameObject);
            ValidateClockAndSelection();
            if(fullRoster)TitleMenuCheck.Validate();
            File.WriteAllLines(Folder+"/results.txt",results);Debug.Log("LIGHTWEIGHT_CHARACTER_CYCLE_PASS checks="+results.Count);
            EditorApplication.Exit(0);
        }
        catch(Exception e){File.WriteAllLines(Folder+"/results.txt",results);Debug.LogException(e);EditorApplication.Exit(1);}
    }
    static void ValidateModel(char slot,Camera camera)
    {
        var root=UnityEngine.Object.Instantiate(Resources.Load<GameObject>("Stormfall/Characters/AnimeFemale_"+slot));
        var copies=new List<Material>();
        try
        {
            foreach(var r in root.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                r.updateWhenOffscreen=true;
                r.sharedMaterials=r.sharedMaterials.Select(m=>{var c=new Material(m);if(c.shader.name=="VRM/MToon")c.shader=Shader.Find("Stormfall/CharacterSurface");copies.Add(c);return c;}).ToArray();
            }
            var animator=root.GetComponent<Animator>();var sampler=root.AddComponent<AuthoredLocomotion>();sampler.Initialize(animator);
            Check(sampler.Ready,"authored locomotion ready "+slot);
            var phaseField=typeof(AuthoredLocomotion).GetField("phase",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
            phaseField.SetValue(sampler,0f);sampler.ResetPose();sampler.Blend(5.5f,5.5f,1,.2f);
            var movingBones=new[]{HumanBodyBones.LeftUpperLeg,HumanBodyBones.RightLowerLeg,HumanBodyBones.LeftLowerArm};
            var slow=movingBones.Select(id=>animator.GetBoneTransform(id).localRotation).ToArray();
            phaseField.SetValue(sampler,0f);sampler.ResetPose();sampler.Blend(8.6f,8.6f,1,.2f*5.5f/8.6f);
            Check(movingBones.Select((id,i)=>Quaternion.Angle(slow[i],animator.GetBoneTransform(id).localRotation)).All(a=>a<.05f),"walk and run share the same pose at equal phase "+slot);
            sampler.ResetPose();
            Check(Mathf.Abs(animator.GetBoneTransform(HumanBodyBones.Head).position.y-1.58f)<.02f,"standing scale "+slot);
            SaveShot(camera,root,slot+"-bind");
            foreach(float speed in new[]{0f,5.5f,8.6f})
            {
                var thigh=animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);var knee=animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
                sampler.ResetPose();var initialThigh=thigh.localRotation;var initialKnee=knee.localRotation;float thighMotion=0,kneeMotion=0;
                for(int sample=0;sample<30;sample++)
                {
                    sampler.ResetPose();sampler.Blend(speed,speed,1,1f/30);
                    thighMotion=Mathf.Max(thighMotion,Quaternion.Angle(initialThigh,thigh.localRotation));
                    kneeMotion=Mathf.Max(kneeMotion,Quaternion.Angle(initialKnee,knee.localRotation));
                    foreach(var r in root.GetComponentsInChildren<SkinnedMeshRenderer>())
                    {
                        var baked=new Mesh();r.BakeMesh(baked);var size=baked.bounds.size;
                        bool finite=baked.vertices.All(v=>float.IsFinite(v.x)&&float.IsFinite(v.y)&&float.IsFinite(v.z));
                        if(!finite||size.magnitude>6)throw new Exception("Invalid deformed mesh "+slot+" / "+r.name);
                        UnityEngine.Object.DestroyImmediate(baked);
                    }
                }
                Check(speed==0||thighMotion>8&&kneeMotion>12,"gait "+slot+" speed="+speed+" thigh="+thighMotion+" knee="+kneeMotion);
                Check(root.transform.position.sqrMagnitude<.00001f,"root motion stays with controller "+slot+" speed="+speed);
                foreach(var joint in new[]{HumanBodyBones.LeftUpperArm,HumanBodyBones.LeftLowerArm,HumanBodyBones.LeftHand,HumanBodyBones.RightHand})
                    Debug.Log("POSE_JOINT "+slot+" speed="+speed+" "+joint+" "+animator.GetBoneTransform(joint).position.ToString("F3"));
                var points=new List<Vector3>();
                foreach(var skin in root.GetComponentsInChildren<SkinnedMeshRenderer>())
                {var baked=new Mesh();skin.BakeMesh(baked);points.AddRange(baked.vertices.Select(v=>skin.transform.TransformPoint(v)));UnityEngine.Object.DestroyImmediate(baked);}
                foreach(var id in new[]{HumanBodyBones.LeftHand,HumanBodyBones.RightHand,HumanBodyBones.LeftLowerArm,HumanBodyBones.RightLowerArm})
                {
                    Vector3 joint=animator.GetBoneTransform(id).position;float gap=Mathf.Sqrt(points.Min(p=>(p-joint).sqrMagnitude));
                    Check(gap<.10f,"skin follows "+id+" "+slot+" speed="+speed+" gap="+gap);
                }
                SaveShot(camera,root,slot+"-"+(speed==0?"idle":speed<6?"walk":"run"));
            }
        }
        finally{var sampler=root.GetComponent<AuthoredLocomotion>();if(sampler)sampler.SendMessage("OnDestroy");UnityEngine.Object.DestroyImmediate(root);foreach(var material in copies)UnityEngine.Object.DestroyImmediate(material);}
        EditorUtility.UnloadUnusedAssetsImmediate();GC.Collect();
    }
    static void SaveShot(Camera camera,GameObject root,string name)
    {
        var rt=RenderTexture.GetTemporary(512,640,24);var old=RenderTexture.active;var tex=new Texture2D(512,640,TextureFormat.RGB24,false);
        var bakedObjects=new List<GameObject>();var meshes=new List<Mesh>();
        var skins=root.GetComponentsInChildren<SkinnedMeshRenderer>();
        try
        {
            // No player loop in edit-mode executeMethod: bake the sampled pose explicitly
            // so screenshots cannot silently show stale GPU skinning buffers.
            foreach(var skin in skins)
            {
                var mesh=new Mesh();skin.BakeMesh(mesh);meshes.Add(mesh);
                var obj=new GameObject("Baked sampled pose");bakedObjects.Add(obj);obj.transform.SetPositionAndRotation(skin.transform.position,skin.transform.rotation);obj.transform.localScale=skin.transform.lossyScale;
                obj.AddComponent<MeshFilter>().sharedMesh=mesh;obj.AddComponent<MeshRenderer>().sharedMaterials=skin.sharedMaterials;skin.enabled=false;
            }
            camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,512,640),0,0);tex.Apply();File.WriteAllBytes(Folder+"/"+name+".png",tex.EncodeToPNG());
        }
        finally
        {
            foreach(var obj in bakedObjects)UnityEngine.Object.DestroyImmediate(obj);foreach(var mesh in meshes)UnityEngine.Object.DestroyImmediate(mesh);foreach(var skin in skins)skin.enabled=true;
            camera.targetTexture=null;RenderTexture.active=old;RenderTexture.ReleaseTemporary(rt);UnityEngine.Object.DestroyImmediate(tex);
        }
    }
    static void ValidateClockAndSelection()
    {
        Check(StormGame.DarknessAt(0)==0&&StormGame.DarknessAt(330)==1&&StormGame.DarknessAt(570)==0,"day dusk night dawn anchors");
        for(int second=0;second<=1440;second++)
        {
            float darkness=StormGame.DarknessAt(second);
            if(darkness<0||darkness>1||Mathf.Abs(darkness-StormGame.DarknessAt(second+.01f))>.001f)throw new Exception("Discontinuous cycle at "+second);
        }
        Check(true,"two continuous twelve-minute cycles");
        // MonoBehaviour Awake is not run in edit mode; never enter PlayMode here.
        var root=new GameObject("Clock logic only");root.SetActive(false);var game=root.AddComponent<StormGame>();
        bool had=PlayerPrefs.HasKey("storm.character");int saved=PlayerPrefs.GetInt("storm.character");
        try
        {
            game.nightBattle=true;game.state=MatchState.Playing;game.TickDayNight(330);
            Check(game.NightActive,"night reached by match clock");game.paused=true;game.TickDayNight(90);
            Check(game.DayNightClock==330,"pause freezes clock");game.paused=false;game.TickDayNight(240);
            Check(!game.NightActive&&game.DayNightClock==570,"dawn returns to daylight");
            typeof(StormGame).GetMethod("ResetDayNight",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(game,null);
            Check(game.DayNightClock==0,"restart resets cycle");
            game.state=MatchState.Menu;PlayerPrefs.SetInt("storm.character",0);
            for(int i=0;i<CharacterRoster.Names.Length;i++){Check(game.PlayerCharacterIndex==i,"menu character selection "+i);game.NextPlayerCharacter();}
            Check(game.PlayerCharacterIndex==0,"selection wraps");
            game.TickDayNight(400);Check(game.DayNightClock==0,"menu does not advance clock");
        }
        finally{if(had)PlayerPrefs.SetInt("storm.character",saved);else PlayerPrefs.DeleteKey("storm.character");UnityEngine.Object.DestroyImmediate(root);}
    }
}
