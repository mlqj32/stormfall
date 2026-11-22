using System.Collections;
using System.IO;
using UnityEngine;

namespace Stormfall
{
    // Explicit opt-in smoke check. Exits before loading assets or generating any map.
    public static class StartupShellValidation
    {
        public static IEnumerator Run(StormGame game)
        {
            Application.targetFrameRate=30;
            int first=Time.frameCount;
            for(int i=0;i<30;i++)yield return null;
            bool pass=!game.world&&game.actors.Count==0&&!game.BootReady&&game.BootSlices==0&&game.GetComponent<StormHUD>().InterfaceReady&&Time.frameCount-first>=30;
            Directory.CreateDirectory("Validation/TitleRoster/Shell");
            if(game.BootGuiFrames>0)ScreenCapture.CaptureScreenshot(Path.GetFullPath("Validation/TitleRoster/Shell/startup.png"));
            for(int i=0;i<4;i++)yield return null;
            string result="STARTUP_SHELL_LIFECYCLE_"+(pass?"PASS":"FAIL")+" guiFrames="+game.BootGuiFrames+" frames="+(Time.frameCount-first)+" interfaceReady="+game.GetComponent<StormHUD>().InterfaceReady+" generatedWorlds="+(game.world?1:0)+" map="+game.mapIndex+" visualVerification="+(game.BootGuiFrames>0?"captured":"not-rendered-hidden-window");
            Debug.Log(result);File.WriteAllText("Validation/TitleRoster/Shell/result.txt",result);Application.Quit(pass?0:1);
        }
    }
}
