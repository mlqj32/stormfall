using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Stormfall;

public static class StormBuild
{
    [MenuItem("STORMFALL/Build and validate Windows")]
    public static void Build()
    {
        try
        {
            string output="D:/Game/Stormfall";var arguments=Environment.GetCommandLineArgs();for(int i=0;i<arguments.Length-1;i++)if(arguments[i]=="-storm-build-output")output=arguments[i+1];
            Directory.CreateDirectory("Assets/Scenes");Directory.CreateDirectory(output);Directory.CreateDirectory("Validation");
            PlayerSettings.companyName="Dawnline Studio";PlayerSettings.productName="风暴边境 STORMFALL";PlayerSettings.bundleVersion="3.0.0";
            PlayerSettings.defaultScreenWidth=1600;PlayerSettings.defaultScreenHeight=900;PlayerSettings.fullScreenMode=FullScreenMode.FullScreenWindow;PlayerSettings.resizableWindow=true;PlayerSettings.runInBackground=true;
            PlayerSettings.colorSpace=ColorSpace.Linear;PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone,ScriptingImplementation.Mono2x);
            if(!File.Exists("Assets/Resources/VisualOverhaul/Library.asset")||Array.Exists(arguments,s=>s=="-storm-rebuild-visuals"))VisualAssetBuild.Prepare();
            PlayerSettings.SetApiCompatibilityLevel(UnityEditor.Build.NamedBuildTarget.Standalone,ApiCompatibilityLevel.NET_Standard);
            // Mono otherwise loads every unused managed engine/package assembly at
            // cold start. Low stripping retains conservative reflection handling.
            PlayerSettings.SetManagedStrippingLevel(UnityEditor.Build.NamedBuildTarget.Standalone,ManagedStrippingLevel.Low);
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64,false);PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64,new[]{GraphicsDeviceType.Direct3D11});
            PlayerSettings.stripEngineCode=false;PlayerSettings.enableFrameTimingStats=true;
            PlayerSettings.meshDeformation=MeshDeformation.GPUBatched;
            Debug.Log("STORM_RENDER_BUILD meshDeformation="+PlayerSettings.meshDeformation+" nativeResolutionFloor=1");
            var settings=new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);var input=settings.FindProperty("activeInputHandler");if(input!=null){input.intValue=0;settings.ApplyModifiedPropertiesWithoutUndo();}
            string[] shaderNames={"Unlit/Color","Standard","Stormfall/CharacterSurface","Stormfall/CharacterDistant","Skybox/Panoramic","Stormfall/SeamlessSky","Stormfall/ScannedSurface","Stormfall/ScannedFoliage","Stormfall/TreeImpostor","Stormfall/Atmosphere","Stormfall/Water","Stormfall/Storm","Stormfall/Ground","Stormfall/Foliage","Stormfall/Grass","Stormfall/WorldText","Hidden/Stormfall/Cinematic","Hidden/Stormfall/OpticOverlay","Hidden/Stormfall/LootFocusOutline","Legacy Shaders/Particles/Additive","Legacy Shaders/Particles/Alpha Blended"};
            var graphics=new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0]);var shaders=graphics.FindProperty("m_AlwaysIncludedShaders");
            graphics.FindProperty("m_InstancingStripping").intValue=2;graphics.FindProperty("m_FogStripping").intValue=1;graphics.FindProperty("m_FogKeepExp2").boolValue=true;graphics.FindProperty("m_FogKeepLinear").boolValue=true;graphics.FindProperty("m_FogKeepExp").boolValue=true;
            for(int i=shaders.arraySize-1;i>=0;i--){var s=shaders.GetArrayElementAtIndex(i).objectReferenceValue as Shader;if(s&&(s.hideFlags&HideFlags.DontSave)!=0){shaders.GetArrayElementAtIndex(i).objectReferenceValue=null;shaders.DeleteArrayElementAtIndex(i);}}
            foreach(string name in shaderNames){var s=Shader.Find(name);if(!s)throw new Exception("Missing shader: "+name);bool exists=false;for(int i=0;i<shaders.arraySize;i++)if(shaders.GetArrayElementAtIndex(i).objectReferenceValue==s)exists=true;if(!exists){int n=shaders.arraySize;shaders.InsertArrayElementAtIndex(n);shaders.GetArrayElementAtIndex(n).objectReferenceValue=s;}}
            graphics.ApplyModifiedPropertiesWithoutUndo();
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);new GameObject("STORMFALL / Game Director").AddComponent<StormGame>();RenderSettings.fog=true;RenderSettings.fogMode=FogMode.ExponentialSquared;RenderSettings.fogDensity=.0028f;EditorSceneManager.SaveScene(scene,"Assets/Scenes/DawnIsland.unity");
            EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene("Assets/Scenes/DawnIsland.unity",true)};AssetDatabase.SaveAssets();
            Validate();
            EditorUtility.UnloadUnusedAssetsImmediate();GC.Collect();GC.WaitForPendingFinalizers();
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{"Assets/Scenes/DawnIsland.unity"},locationPathName=Path.Combine(output,"Stormfall.exe"),target=BuildTarget.StandaloneWindows64,options=BuildOptions.None});
            string summary="STORM_BUILD_"+(report.summary.result==BuildResult.Succeeded?"PASS":"FAIL")+" errors="+report.summary.totalErrors+" warnings="+report.summary.totalWarnings+" bytes="+report.summary.totalSize;
            Debug.Log(summary);File.WriteAllText("Validation/build.txt",summary+Environment.NewLine);
            if(report.summary.result!=BuildResult.Succeeded||report.summary.totalErrors>0)throw new Exception(summary);
            if(Application.isBatchMode)EditorApplication.Exit(0);
        }
        catch(Exception e){Debug.LogException(e);if(Application.isBatchMode)EditorApplication.Exit(1);else throw;}
    }
    [MenuItem("STORMFALL/Validate rules")]
    public static void Validate()
    {
        int checks=0;Action<bool,string> check=(ok,name)=>{checks++;if(!ok)throw new Exception("Validation failed: "+name);};
        check(Weapon.All.Length==40,"forty verified Peacekeeper Elite weapons");
        float weight=0;var categories=new System.Collections.Generic.HashSet<WeaponClass>();foreach(var w in Weapon.All){weight+=w.groundWeight;categories.Add(w.category);check(Weapon.FromLoot(w.loot)>=0,"valid weapon pickup mapping");}check(Mathf.Abs(weight-100)<.001f&&categories.Count==7,"complete core categories and ground quotas");
        foreach(var w in Weapon.All){check(w.damage>0&&w.range>0&&w.interval>.04f,"weapon damage and cadence");check(w.capacity>0&&w.reload>1,"weapon reload and magazines");}
        for(int a=0;a<=100;a+=10)for(int d=0;d<=150;d+=10){float armor=a;float healthDamage=Rules.DamageAfterArmor(d,ref armor);check(armor>=0&&armor<=a,"bounded armor");check(Mathf.Abs(healthDamage+a-armor-d)<.001f,"damage conservation");}
        check(Rules.Inside(Vector3.zero,Vector2.zero,1),"zone inside");check(!Rules.Inside(new Vector3(2,0,0),Vector2.zero,1),"zone outside");
        for(int i=0;i<6;i++){check(Rules.Radii[i]>Rules.Radii[i+1],"shrinking circles");check(Rules.Holds[i]>0&&Rules.Moves[i]>0,"valid zone durations");}
        check(Rules.Radii[6]==0,"final circle closes completely");
        for(int x=-250;x<=250;x+=25)for(int z=-250;z<=250;z+=25)check(!float.IsNaN(IslandWorld.Height(x,z)),"finite island height");
        check(IslandWorld.WorldSize==8000,"8 km world extent");
        for(int x=-4000;x<=4000;x+=125)for(int z=-4000;z<=4000;z+=125)check(!float.IsNaN(IslandWorld.Height(x,z)),"finite 64 km2 terrain");
        check(IslandWorld.Height(0,0)>3&&IslandWorld.Height(4000,4000)<0,"land and surrounding sea");
        check(Rules.Radii[0]>=3900,"initial zone covers island");
        check(StormGame.MatchPopulation==100,"100 participant match contract");
        check(IslandLayout.Plots.Count>350,"substantial populated island");check(IslandLayout.VariedHeadingBins>=10,"diverse street-facing building orientations");
        int wet=0;float maxGrade=0;foreach(var r in IslandLayout.Roads)for(int i=0;i<r.points.Count;i++){var q=r.points[i];if(IslandWorld.Height(q.x,q.z)<1)wet++;if(i>0){var d=q-r.points[i-1];maxGrade=Mathf.Max(maxGrade,Mathf.Abs(d.y)/Mathf.Max(.01f,new Vector2(d.x,d.z).magnitude));}}
        Debug.Log("STORM_LAYOUT plots="+IslandLayout.Plots.Count+" roadsKm="+IslandLayout.RoadKilometres.ToString("F1")+" links="+IslandLayout.RoadLinks+" headingBins="+IslandLayout.VariedHeadingBins+" wetRoadSamples="+wet+" maxGrade="+maxGrade.ToString("F2"));
        check(wet==0,"road network stays above water");
        string result="STORM_RULES_PASS checks="+checks+" failed=0";Debug.Log(result);Directory.CreateDirectory("Validation");File.WriteAllText("Validation/rules.txt",result+Environment.NewLine);
    }
}
