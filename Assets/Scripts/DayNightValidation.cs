using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace Stormfall
{
    public sealed class DayNightValidation : MonoBehaviour
    {
        StormGame g;int checks,failures,errors;string folder;
        readonly List<string> rows=new List<string>();
        bool GraphicsReady=>SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach()
        {
            if(!Array.Exists(Environment.GetCommandLineArgs(),s=>s=="-storm-day-night-test"))return;
            var game=StormGame.I;
            if(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null){game.world.enabled=false;game.world.GetComponent<NearGroundCover>().enabled=false;}
            game.gameObject.AddComponent<DayNightValidation>();
        }
        void Check(bool ok,string text){checks++;if(!ok)failures++;string row=(ok?"PASS ":"FAIL ")+text;rows.Add(row);Debug.Log(row);}
        void Log(string text,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception){errors++;rows.Add(text);}}
        IEnumerator Start()
        {
            g=StormGame.I;folder=Path.GetFullPath("Validation/DayNight/Map"+g.mapIndex);Directory.CreateDirectory(folder);Application.logMessageReceived+=Log;
            var stack=new Stack<IEnumerator>();stack.Push(Run());
            while(stack.Count>0)
            {
                object next;
                try{var current=stack.Peek();if(!current.MoveNext()){stack.Pop();continue;}next=current.Current;}
                catch(Exception e){Debug.LogException(e);break;}
                if(next is IEnumerator nested){stack.Push(nested);continue;}yield return next;
            }
            string result="DAY_NIGHT_"+(failures+errors==0?"PASS":"FAIL")+" checks="+checks+" failures="+failures+" errors="+errors;
            rows.Add(result);Debug.Log(result);File.WriteAllLines(Path.Combine(folder,"results.txt"),rows);Application.logMessageReceived-=Log;Application.Quit(failures+errors==0?0:1);
        }
        void Freeze()
        {
            g.enabled=false;g.flight.enabled=false;g.flight.aircraft.gameObject.SetActive(false);g.state=MatchState.Playing;
            foreach(var actor in g.actors){actor.enabled=false;actor.gameObject.SetActive(false);}
            g.cam.enabled=GraphicsReady;
            foreach(var line in FindObjectsByType<LineRenderer>(FindObjectsSortMode.None))line.enabled=false;
            GameObject.Find("Electromagnetic storm wall")?.SetActive(false);
            g.PositionMenuCamera();g.world.UpdateSectors(g.cam.transform.position,true);
        }
        IEnumerator Run()
        {
            yield return null;
            g.nightBattle=true;g.StartMatch(false,83712);Freeze();var player=g.player;var bot=(BotAgent)g.actors[1];
            Check(g.DayNightEnabled&&!g.NightActive&&g.NightAmount==0&&g.DayNightClock==0,"cycle starts in daylight");
            int goggles=g.loot.FindAll(l=>l.kind==LootKind.NightVision).Count;
            Check(goggles>=100,"goggles already distributed before dusk count="+goggles);
            var item=g.loot.Find(l=>l.kind==LootKind.NightVision);player.gameObject.SetActive(true);player.enabled=false;player.deployment=DeploymentStage.Landed;player.Teleport(new Vector3(0,600,0));item.transform.position=player.transform.position+Vector3.right*.8f;Physics.SyncTransforms();
            Check(item.Collect(player)&&player.hasNightVision&&!g.NightVisionActive,"daytime pickup preserves goggles without enabling overlay");
            Check(bot.WantsLoot(g.SpawnLoot(bot.transform.position,LootKind.NightVision)),"AI seeks goggles in daylight before night arrives");
            bot.AcquireWeapon(Weapon.FromLoot(LootKind.AWM));float dayRange=bot.EngagementRange;
            float dayLight=RenderSettings.sun.intensity;Material sky=RenderSettings.skybox;Light sun=RenderSettings.sun;
            float[] brightness=new float[4];
            yield return Capture("01-day",value=>brightness[0]=value);
            g.TickDayNight(240);Check(g.NightAmount==0,"initial daylight lasts four minutes");
            float priorRange=bot.EngagementRange,priorLight=RenderSettings.sun.intensity;bool smooth=true;
            for(int i=0;i<45*60;i++)
            {
                g.TickDayNight(1f/60);float range=bot.EngagementRange,light=RenderSettings.sun.intensity;
                smooth&=range<=priorRange+.001f&&priorRange-range<.1f&&light<=priorLight+.0001f&&priorLight-light<.001f;
                priorRange=range;priorLight=light;
            }
            Check(smooth&&g.NightAmount>.49f&&g.NightAmount<.51f,"dusk smoothly interpolates lighting and AI sight every frame");
            Check(Mathf.Abs(sky.GetFloat("_Night")-g.NightAmount)<.001f,"sky receives continuous dusk amount");
            yield return Capture("02-dusk",value=>brightness[1]=value);
            g.TickDayNight(46);
            Check(g.NightActive&&RenderSettings.sun.intensity<.2f&&bot.EngagementRange<=65.01f&&dayRange>65,"night lights and unaided AI range take effect");
            g.SetNightVision(true);Check(g.NightVisionActive,"owned goggles can be enabled at night");
            g.SetNightVision(false);yield return Capture("03-night",value=>brightness[2]=value);
            g.SetNightVision(true);yield return Capture("04-night-vision",value=>brightness[3]=value);
            bot.hasNightVision=true;Check(bot.EngagementRange<=170&&bot.EngagementRange>65,"goggles extend AI sight with bounded range");
            g.SetPaused(true);float pausedAt=g.DayNightClock;g.TickDayNight(60);
            Check(g.DayNightClock==pausedAt&&g.NightVisionActive,"pause freezes time and current night vision");g.SetPaused(false);
            g.TickDayNight(570-g.DayNightClock);
            Check(!g.NightActive&&!g.NightVisionActive&&player.hasNightVision&&Mathf.Abs(RenderSettings.sun.intensity-dayLight)<.001f,"dawn turns goggles off but retains ownership and restores daylight");
            Check(sky==RenderSettings.skybox&&sun==RenderSettings.sun,"cycle reuses sky material and sun light");
            float maxJump=0;for(int i=0;i<1440;i++){float a=StormGame.DarknessAt(i*.5f),b=StormGame.DarknessAt((i+1)*.5f);maxJump=Mathf.Max(maxJump,Mathf.Abs(a-b));}
            Check(maxJump<.009f&&StormGame.DarknessAt(720)==0,"full cycle including wrap has no abrupt brightness change maxHalfSecondDelta="+maxJump);
            g.TickDayNight(480);Check(g.NightActive&&Mathf.Abs(g.DayNightClock-330)<.01f,"second cycle returns to night");
            g.ReturnToMenu();Check(!g.DayNightEnabled&&!g.NightActive&&RenderSettings.sun.intensity>1,"menu always restores readable daylight");
            g.StartMatch(false,83713);Check(g.DayNightClock==0&&!g.NightActive&&!g.player.hasNightVision,"rematch resets cycle and goggles ownership");
            g.ReturnToMenu();yield return null;
            g.nightBattle=false;g.StartMatch(false,83714);Freeze();g.TickDayNight(360);
            Check(!g.DayNightEnabled&&!g.NightActive&&!g.loot.Exists(l=>l.kind==LootKind.NightVision),"day-only option retains daytime and normal loot");
            g.ReturnToMenu();yield return null;
            g.nightBattle=true;g.selectedMode=GameMode.TeamArena;g.StartMatch(false,83715);g.TickDayNight(360);
            Check(g.IsArena&&!g.DayNightEnabled&&!g.NightActive,"arena remains independent of BR day/night option");
            g.ReturnToMenu();
            if(GraphicsReady)Check(brightness[0]>brightness[1]&&brightness[1]>brightness[2]&&brightness[3]>brightness[2]*1.4f,"actual rendered day > dusk > night; goggles brighten night "+string.Join(",",brightness));
        }
        IEnumerator Capture(string name,Action<float> measured)
        {
            if(!GraphicsReady)yield break;
            g.cam.GetComponent<VisualPipeline>().ResetTemporal("day night validation");
            for(int i=0;i<10;i++)yield return null;
            g.cam.Render();var old=RenderTexture.active;var rt=RenderTexture.GetTemporary(1280,720,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            bool srgb=GL.sRGBWrite;GL.sRGBWrite=true;Graphics.Blit(g.cam.targetTexture,rt);GL.sRGBWrite=srgb;RenderTexture.active=rt;
            var image=new Texture2D(1280,720,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1280,720),0,0);image.Apply();File.WriteAllBytes(Path.Combine(folder,name+".png"),image.EncodeToPNG());
            float light=0;var pixels=image.GetPixels();foreach(var color in pixels)light+=color.grayscale;measured(light/pixels.Length);Destroy(image);RenderTexture.active=old;RenderTexture.ReleaseTemporary(rt);
        }
    }
}
