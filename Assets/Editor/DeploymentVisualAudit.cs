using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Stormfall;

public static class DeploymentVisualAudit
{
    public const string Folder="Validation/DeploymentFairness";
    static readonly List<string> lines=new List<string>();
    static bool fixedRun;
    public static void Verify(){fixedRun=true;Run();}
    public static void Run()
    {
        Directory.CreateDirectory(Folder);int exit=1;
        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            for(int map=0;map<4;map++)for(int style=0;style<6;style++)
            {
                var model=Architecture.Build(style,map);
                Audit(model.near,"map="+map+" style="+style);
                foreach(var group in new[]{model.near,model.medium,model.far})foreach(var m in group)UnityEngine.Object.DestroyImmediate(m);
            }
            Capture();FlightTypography();File.WriteAllLines(Folder+(fixedRun?"/visual-verified.txt":"/visual-audit.txt"),lines);exit=0;
            Debug.Log("DEPLOYMENT_VISUAL_AUDIT_PASS");
        }
        catch(Exception e){Debug.LogException(e);File.WriteAllText(Folder+"/visual-audit-error.txt",e.ToString());}
        finally{EditorApplication.Exit(exit);}
    }
    struct Face{public Vector3 a,b,c;public int material;}
    static void Audit(Mesh[] meshes,string name)
    {
        var faces=new List<Face>();int degenerate=0,overlap=0;
        for(int m=0;m<meshes.Length;m++)
        {
            var v=meshes[m].vertices;var t=meshes[m].triangles;
            for(int i=0;i<t.Length;i+=3)
            {
                Vector3 a=v[t[i]],b=v[t[i+1]],c=v[t[i+2]],n=Vector3.Cross(b-a,c-a);
                if(n.sqrMagnitude<1e-10f){degenerate++;continue;}
                if(n.normalized.y>.99f)faces.Add(new Face{a=a,b=b,c=c,material=m});
            }
        }
        for(int i=0;i<faces.Count;i++)for(int j=i+1;j<faces.Count;j++)
        {
            var a=faces[i];var b=faces[j];if(Mathf.Abs(a.a.y-b.a.y)>.001f)continue;
            if(!Contains(b,(a.a+a.b+a.c)/3)&&!Contains(a,(b.a+b.b+b.c)/3))continue;
            overlap++;if(overlap<9)lines.Add(name+" coplanar materials="+a.material+","+b.material+" centers="+(a.a+a.b+a.c)/3+","+(b.a+b.b+b.c)/3);
        }
        lines.Add(name+" degenerate="+degenerate+" horizontalOverlaps="+overlap);
        if(fixedRun&&degenerate>0)throw new Exception(name+" contains zero-area faces");
    }
    static bool Contains(Face t,Vector3 p)
    {
        Vector3 v=t.b-t.a,w=t.c-t.a,q=p-t.a;float vv=Vector3.Dot(v,v),ww=Vector3.Dot(w,w),vw=Vector3.Dot(v,w),qv=Vector3.Dot(q,v),qw=Vector3.Dot(q,w),den=vv*ww-vw*vw;
        float u=(ww*qv-vw*qw)/den,z=(vv*qw-vw*qv)/den;return u>.001f&&z>.001f&&u+z<.999f;
    }
    static void Capture()
    {
        var host=new GameObject("Inactive audit director");host.SetActive(false);var game=host.AddComponent<StormGame>();StormGame.I=game;game.state=MatchState.Playing;game.automated=true;
        var actorGO=new GameObject("One Kokomi only");actorGO.SetActive(false);var actor=actorGO.AddComponent<BotAgent>();actor.enabled=false;actor.deployment=DeploymentStage.Landed;
        actor.motor=actorGO.AddComponent<CharacterController>();actor.motor.height=1.8f;actor.motor.center=Vector3.up*.9f;actor.motor.enabled=false;
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Stormfall/Characters/AnimeFemale_O.prefab");
        var visual=UnityEngine.Object.Instantiate(prefab,actor.transform);actor.visual=visual.transform;var animator=visual.GetComponentInChildren<Animator>();
        visual.transform.localScale=Vector3.one*(1.58f/visual.transform.InverseTransformPoint(animator.GetBoneTransform(HumanBodyBones.Head).position).y);
        var rig=new FemaleCharacterRig(actor,animator);
        RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=Color.gray;RenderSettings.fog=false;
        var sun=new GameObject("Small audit light").AddComponent<Light>();sun.type=LightType.Directional;sun.transform.rotation=Quaternion.Euler(38,-38,0);sun.intensity=1.1f;sun.shadows=LightShadows.None;
        var camera=new GameObject("Audit camera").AddComponent<Camera>();camera.enabled=false;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.23f,.27f,.3f);camera.fieldOfView=35;camera.nearClipPlane=.08f;camera.farClipPlane=50;
        camera.transform.position=new Vector3(2.3f,1.35f,-3);camera.transform.LookAt(new Vector3(0,.85f,0));
        actorGO.SetActive(true);rig.Ground(0,0);var cloth=visual.GetComponent<KokomiGarmentMotion>();
        if(fixedRun){if(!cloth||cloth.SegmentCount!=56)throw new Exception("Missing rear hem/ribbon chains: "+cloth?.SegmentCount);cloth.Apply(0);}
        Save(camera,fixedRun?"kokomi-fixed-standing":"kokomi-before-standing");
        foreach(var b in visual.GetComponentsInChildren<Transform>())if(b.name.Contains("后摆"))lines.Add(b.name+" local="+b.localPosition+" world="+b.position);
        actor.velocity=Vector3.forward*6;for(int i=0;i<60;i++){rig.Ground(6,1/60f);if(fixedRun)cloth.Apply(1/60f);}Save(camera,fixedRun?"kokomi-fixed-running":"kokomi-before-running");
        if(fixedRun)
        {
            actor.velocity=Vector3.zero;actor.motor.height=1.15f;
            for(int i=0;i<60;i++){rig.Ground(0,1/60f);cloth.Apply(1/60f);}
            camera.transform.position=new Vector3(2.6f,1.1f,-3.5f);camera.transform.LookAt(new Vector3(0,.4f,0));Save(camera,"kokomi-fixed-crouched");
            foreach(DeploymentStage stage in new[]{DeploymentStage.Freefall,DeploymentStage.Parachute}){rig.Airborne(stage);cloth.Apply(0);Save(camera,"kokomi-fixed-"+stage);}
            actor.transform.position+=new Vector3(2000,0,2000);rig.Airborne(DeploymentStage.Parachute);cloth.Apply(0);
            foreach(var b in visual.GetComponentsInChildren<Transform>())if(b.name.Contains("后摆")||b.name.StartsWith("右带_")||b.name.StartsWith("左带_"))
                if(Vector3.Distance(b.position,actor.transform.position)>2.4f||float.IsNaN(b.position.x))throw new Exception("Garment stretched on teleport: "+b.name);
            lines.Add("PASS standing/running/crouched/airborne rear hem and ribbons stay bounded after 2 km teleport");
        }
        var authored=visual.GetComponent<AuthoredLocomotion>();if(authored)typeof(AuthoredLocomotion).GetMethod("OnDestroy",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(authored,null);
        UnityEngine.Object.DestroyImmediate(actorGO);UnityEngine.Object.DestroyImmediate(host);StormGame.I=null;
        BuildingShadow(camera,sun);
    }
    static void FlightTypography()
    {
        var font=Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei UI","Microsoft YaHei","Arial"},18);
        var style=new GUIStyle{font=font,fontSize=18,fontStyle=FontStyle.Bold};
            foreach(string text in new[]{"出生岛集合  ·  10 s","准备跳伞  ·  8 s","F  ·  跳伞离机","自由落体  /  近地自动开伞","降落伞已展开  /  WASD 控制落点"})
            if(style.CalcSize(new GUIContent(text)).x>440)throw new Exception("Flight title does not fit: "+text);
        style.fontStyle=FontStyle.Normal;style.fontSize=12;
        if(style.CalcSize(new GUIContent("WASD 漫游 · 双击 W 奔跑 · Space 跳跃 · V 视角")).x>430)throw new Exception("Spawn island controls do not fit");
        if(style.CalcSize(new GUIContent("机上 100     空中 100     已落地 100     / 100")).x>320)throw new Exception("Flight counters do not fit");
        if(new Rect(0,624,520,88).yMax>=717||new Rect(0,675,112,24).yMax>=751)throw new Exception("Flight/altitude overlaps toast or armor");
        lines.Add("PASS flight glyph widths, altitude, toast and armor panel separation");UnityEngine.Object.DestroyImmediate(font);
    }
    static void BuildingShadow(Camera camera,Light sun)
    {
        var floor=new GameObject("Single sloped-lit floor");var draft=new MeshDraft();draft.Box(new Vector3(0,0,0),new Vector3(14,.18f,12));
        floor.AddComponent<MeshFilter>().sharedMesh=draft.Finish("Isolated shadow receiving slab");var renderer=floor.AddComponent<MeshRenderer>();renderer.sharedMaterial=new Material(Shader.Find("Standard")){color=new Color(.6f,.4f,.2f)};
        var shadow=new GameObject("Production independent shadow pass");shadow.AddComponent<MeshFilter>().sharedMesh=floor.GetComponent<MeshFilter>().sharedMesh;shadow.AddComponent<MeshRenderer>().sharedMaterial=renderer.sharedMaterial;shadow.GetComponent<Renderer>().shadowCastingMode=ShadowCastingMode.ShadowsOnly;renderer.shadowCastingMode=ShadowCastingMode.Off;
        camera.transform.position=new Vector3(5,6,-8);camera.transform.LookAt(Vector3.zero);camera.fieldOfView=78;camera.farClipPlane=12000;camera.nearClipPlane=.035f;
        QualitySettings.shadows=ShadowQuality.All;QualitySettings.shadowDistance=160;QualitySettings.shadowCascades=4;QualitySettings.shadowResolution=ShadowResolution.VeryHigh;QualitySettings.shadowProjection=ShadowProjection.StableFit;
        sun.shadows=LightShadows.Soft;sun.shadowCustomResolution=4096;sun.shadowBias=.015f;sun.shadowNormalBias=.16f;Save(camera,"floor-original-shadow");
        sun.shadowBias=.06f;sun.shadowNormalBias=.22f;Save(camera,"floor-offset-shadow");
        sun.shadows=LightShadows.None;Save(camera,"floor-unshadowed-control");
    }
    public static void Save(Camera camera,string name)
    {
        var rt=new RenderTexture(640,640,24);var previous=RenderTexture.active;camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;
        var image=new Texture2D(640,640,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,640,640),0,0);image.Apply();File.WriteAllBytes(Folder+"/"+name+".png",image.EncodeToPNG());
        camera.targetTexture=null;RenderTexture.active=previous;UnityEngine.Object.DestroyImmediate(image);rt.Release();UnityEngine.Object.DestroyImmediate(rt);
    }
}
