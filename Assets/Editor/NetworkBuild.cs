using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class NetworkBuild
{
    // Build existing project content without regenerating scenes or changing render presets.
    public static void Windows()
    {
        try
        {
            var scenes=EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path).ToArray();
            if(scenes.Length==0)throw new Exception("No enabled scenes");
            var result=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=scenes,target=BuildTarget.StandaloneWindows64,locationPathName="Builds/LAN/Stormfall.exe",options=BuildOptions.None});
            string message="STORM_LAN_BUILD_"+result.summary.result+" errors="+result.summary.totalErrors+" warnings="+result.summary.totalWarnings;
            Directory.CreateDirectory("Validation");File.WriteAllText("Validation/network-build.txt",message);Debug.Log(message);
            EditorApplication.Exit(result.summary.result==BuildResult.Succeeded?0:1);
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
}
