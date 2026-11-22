using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using Stormfall;

public static class MainWalkCadenceBuild
{
    const string Folder="Validation/WalkCadence20261117";
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    public static void Run()
    {
        Directory.CreateDirectory(Folder);
        try
        {
            MainAnimationGuard.Validate();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var rows=new List<string>();
            var set=Resources.Load<LocomotionClipSet>("Stormfall/Locomotion");
            foreach(int index in new[]{0,7})
            {
                var model=UnityEngine.Object.Instantiate(Resources.Load<GameObject>(CharacterRoster.Paths[index]));
                AuthoredLocomotion motion=null;
                try
                {
                    foreach(var b in model.GetComponentsInChildren<Behaviour>())b.enabled=false;
                    motion=model.AddComponent<AuthoredLocomotion>();motion.Initialize(model.GetComponentInChildren<Animator>());
                    if(!motion.Ready)throw new Exception("Animation graph failed for "+index);
                    var phase=typeof(AuthoredLocomotion).GetField("phase",Private);
                    foreach(float speed in new[]{PlayerAgent.WalkSpeed,8.6f})
                    {
                        foreach(float direction in new[]{1f,-1f})
                        {
                            float advanced=0,elapsed=0;Vector3 position=model.transform.position;
                            for(int f=0;f<120;f++)
                            {
                                float dt=f%2==0?1f/45:1f/90;
                                float before=(float)phase.GetValue(motion);
                                motion.ResetPose();motion.Blend(speed,direction,1,dt);
                                float after=(float)phase.GetValue(motion);
                                advanced+=direction>0?Mathf.Repeat(after-before,1):Mathf.Repeat(before-after,1);
                                elapsed+=dt;
                            }
                            float actual=advanced*set.run.length/elapsed;
                            float expected=speed==8.6f?1.3125f:.951867f;
                            if(Mathf.Abs(actual-expected)>.0001f)throw new Exception("Unexpected animation playback rate "+actual);
                            if(Vector3.Distance(position,model.transform.position)>.00001f)throw new Exception("Animation moved actor root");
                            rows.Add("PASS model="+index+" speed="+speed+" direction="+direction+" measuredClipRate="+actual.ToString("F6")+" rootMotion=0");
                        }
                    }
                    var idle=typeof(AuthoredLocomotion).GetField("idleTime",Private);
                    float idleBefore=(float)idle.GetValue(motion);
                    motion.Blend(0,1,1,.1f);
                    if(Mathf.Abs((float)idle.GetValue(motion)-idleBefore-.1f)>.00001f)throw new Exception("Idle speed changed");
                }
                finally
                {
                    if(motion)typeof(AuthoredLocomotion).GetMethod("OnDestroy",Private).Invoke(motion,null);
                    UnityEngine.Object.DestroyImmediate(model);
                }
                EditorUtility.UnloadUnusedAssetsImmediate();GC.Collect();
            }
            if(Mathf.Abs(PlayerAgent.WalkSpeed-5.775f)>.00001f||StormGame.MatchPopulation!=100||IslandWorld.WorldSize!=8000)throw new Exception("Movement or main profile changed");
            rows.Add("PASS idleRate=1 walkingMovement=5.775 mainProfile=100/8000");
            File.WriteAllLines(Folder+"/checks.txt",rows);Debug.Log("WALK_CADENCE_PASS checks="+rows.Count);
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path).ToArray(),target=BuildTarget.StandaloneWindows64,locationPathName="Builds/WalkCadence-20261117/Stormfall.exe",options=BuildOptions.None});
            string result="WALK_CADENCE_BUILD_"+report.summary.result+" errors="+report.summary.totalErrors+" warnings="+report.summary.totalWarnings;
            File.WriteAllText(Folder+"/build.txt",result);Debug.Log(result);
            EditorApplication.Exit(report.summary.result==BuildResult.Succeeded?0:1);
        }
        catch(Exception e){File.WriteAllText(Folder+"/error.txt",e.ToString());Debug.LogException(e);EditorApplication.Exit(1);}
    }
}
