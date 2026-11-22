using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Stormfall
{
    public class MapWaypointValidation : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach(){if(Array.Exists(Environment.GetCommandLineArgs(),s=>s=="-storm-map-test"))StormGame.I.gameObject.AddComponent<MapWaypointValidation>();}
        readonly List<string> results=new List<string>();int failed,errors;string output;
        void Check(bool ok,string name){results.Add((ok?"PASS ":"FAIL ")+name);if(!ok)failed++;Debug.Log(results[results.Count-1]);}
        void Log(string message,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception){errors++;results.Add(message+" "+stack);}}
        IEnumerator Shot(string name){yield return new WaitForEndOfFrame();ScreenCapture.CaptureScreenshot(Path.Combine(output,name+".png"));yield return null;}
        IEnumerator Start()
        {
            output=Path.GetFullPath("Validation/MapWaypoint");Directory.CreateDirectory(output);Application.logMessageReceived+=Log;
            yield return null;while(!UnityEngine.Rendering.SplashScreen.isFinished)yield return null;
            var g=StormGame.I;var hud=g.GetComponent<StormHUD>();g.SetWaypoint(Vector2.one);g.StartMatch(false,81730);Check(!g.HasWaypoint,"new match clears old waypoint");
            g.enabled=false;g.flight.enabled=false;g.flight.aircraft.gameObject.SetActive(false);foreach(var a in g.actors)if(a is BotAgent bot)bot.enabled=false;
            var p=g.player;p.deployment=DeploymentStage.Landed;g.state=MatchState.Playing;g.bannerTime=0;
            var anchor=g.world.lootAnchors.Find(a=>a.groundFloor);p.Teleport(anchor.entry);p.yaw=Quaternion.LookRotation(anchor.inside-anchor.entry).eulerAngles.y;p.pitch=8;p.SetPerspective(true);g.world.UpdateSectors(p.transform.position,true);
            yield return new WaitForSeconds(.7f);Vector3 start=p.transform.position;
            foreach(var resolution in new[]{new Vector2Int(1600,900),new Vector2Int(1280,720),new Vector2Int(1200,900)})
            {
                float canvasWidth=resolution.x/(resolution.y/900f);Rect rect=StormHUD.FullMapRect(canvasWidth);hud.surveyMap=true;
                foreach(var point in new[]{Vector2.zero,new Vector2(-3999,3999),new Vector2(3999,-3999),new Vector2(750,-1320)})
                {Vector2 pixel=StormHUD.MapPoint(rect,point);float scale=resolution.y/900f;Vector2 screen=new Vector2(pixel.x*scale,resolution.y-pixel.y*scale);Vector2 canvas=StormHUD.ScreenPointToCanvas(screen,resolution.y);
                    Check(Vector2.Distance(StormHUD.MapWorldPoint(rect,canvas),point)<.01f,"screen-to-world coordinate roundtrip "+resolution+" / "+point);Check(hud.TryMapClick(rect,canvas,0)&&Vector2.Distance(g.Waypoint,point)<.01f,"left click places waypoint "+resolution+" / "+point);}
                Vector2 previous=g.Waypoint;Check(!hud.TryMapClick(rect,rect.position-Vector2.one,0)&&g.Waypoint==previous,"outside click preserves waypoint "+resolution);
                Check(hud.TryMapClick(rect,rect.center,1)&&!g.HasWaypoint,"right click clears waypoint "+resolution);
            }
            g.SetWaypoint(new Vector2(start.x+300,start.z+400));Check(Mathf.Abs(g.WaypointDistance-500)<.1f,"distance uses horizontal 3-4-5 triangle");
            p.Teleport(start+Vector3.up*200);Check(Mathf.Abs(g.WaypointDistance-500)<.1f,"airborne altitude does not inflate map distance");
            p.Teleport(start+new Vector3(150,0,200));Check(Mathf.Abs(g.WaypointDistance-250)<.1f,"distance updates with player movement");p.Teleport(start);
            Check(StormHUD.FormatDistance(500)=="500 m"&&StormHUD.FormatDistance(1500)=="1.50 km","distance unit formatting");
            hud.surveyMap=true;g.UpdateMapMouseCapture(true,false);Check(g.GameplayMouseBlocked,"map captures gameplay mouse");
            hud.surveyMap=false;g.UpdateMapMouseCapture(true,false);Check(g.GameplayMouseBlocked,"closing map while left held still blocks fire");
            g.UpdateMapMouseCapture(false,false);Check(!g.GameplayMouseBlocked,"release restores gameplay mouse");
            Check(g.HasWaypoint,"closing map preserves waypoint for minimap");
            hud.surveyMap=true;g.SetPaused(true);Check(!g.TacticalMapOpen,"pause takes priority over map");g.SetPaused(false);Check(g.TacticalMapOpen,"resume restores held map");
            g.SetWaypoint(new Vector2(start.x+950,start.z+650));
            Screen.SetResolution(1600,900,false);hud.surveyMap=false;yield return new WaitForSeconds(.5f);yield return Shot("01-battlefield");
            hud.surveyMap=true;yield return new WaitForSeconds(.2f);yield return Shot("02-map-1600");
            Screen.SetResolution(1280,720,false);yield return new WaitForSeconds(.5f);yield return Shot("03-map-1280");
            Screen.SetResolution(1200,900,false);yield return new WaitForSeconds(.5f);yield return Shot("04-map-4x3");
            hud.surveyMap=false;g.ReturnToMenu();Check(!g.HasWaypoint&&!g.TacticalMapOpen,"return to menu clears marker and map");
            string summary="MAP_TEST_"+(failed==0&&errors==0?"PASS":"FAIL")+" checks="+results.Count+" failures="+failed+" errors="+errors;results.Add(summary);File.WriteAllLines(Path.Combine(output,"results.txt"),results);Debug.Log(summary);Application.logMessageReceived-=Log;
            if(Array.Exists(Environment.GetCommandLineArgs(),s=>s=="-storm-map-inspect"))
            {
                g.StartMatch(false,81730);g.enabled=false;g.flight.enabled=false;foreach(var a in g.actors)if(a is BotAgent bot)bot.enabled=false;
                p=g.player;p.deployment=DeploymentStage.Landed;g.state=MatchState.Playing;g.bannerTime=0;p.Teleport(start);p.yaw=Quaternion.LookRotation(anchor.inside-anchor.entry).eulerAngles.y;p.pitch=8;g.world.UpdateSectors(start,true);
                Screen.SetResolution(1280,720,false);hud.surveyMap=true;g.RefreshCursor();yield break;
            }
            Application.Quit(failed==0&&errors==0?0:1);
        }
    }
}
