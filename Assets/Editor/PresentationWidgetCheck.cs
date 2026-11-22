using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Stormfall;

// Actual IMGUI button events and captures on a blank background, with no map.
[InitializeOnLoad]
public static class PresentationWidgetCheck
{
    const string Pending="storm.presentation.widgets";
    static double started;static bool finished;static EditorWindow gameView;
    static PresentationWidgetCheck(){EditorApplication.playModeStateChanged+=OnPlay;}
    public static void Run()
    {
        Directory.CreateDirectory("Validation/PresentationPolish");
        SessionState.SetBool(Pending,true);
        SessionState.SetBool(Pending+".hasName",PlayerPrefs.HasKey(PlayerProfile.Key));SessionState.SetString(Pending+".name",PlayerPrefs.GetString(PlayerProfile.Key));
        SessionState.SetBool(Pending+".hasCharacter",PlayerPrefs.HasKey("storm.character"));SessionState.SetInt(Pending+".character",PlayerPrefs.GetInt("storm.character"));
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);EditorApplication.EnterPlaymode();
    }
    static void OnPlay(PlayModeStateChange state)
    {
        if(state!=PlayModeStateChange.EnteredPlayMode||!SessionState.GetBool(Pending,false))return;
        started=EditorApplication.timeSinceStartup;finished=false;EditorApplication.update+=Watchdog;
        gameView=EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView"));gameView.Show();gameView.Repaint();
        var host=new GameObject("Blank widget rendering fixture");host.AddComponent<PresentationWidgetFixture>();
    }
    static void Watchdog(){if(gameView)gameView.Repaint();if(!finished&&EditorApplication.timeSinceStartup-started>20)Finish(false,"widget event/capture timeout");}
    internal static void Finish(bool pass,string message)
    {
        if(finished)return;finished=true;SessionState.SetBool(Pending,false);EditorApplication.update-=Watchdog;
        if(SessionState.GetBool(Pending+".hasName",false))PlayerPrefs.SetString(PlayerProfile.Key,SessionState.GetString(Pending+".name",""));else PlayerPrefs.DeleteKey(PlayerProfile.Key);
        if(SessionState.GetBool(Pending+".hasCharacter",false))PlayerPrefs.SetInt("storm.character",SessionState.GetInt(Pending+".character",0));else PlayerPrefs.DeleteKey("storm.character");PlayerPrefs.Save();
        File.WriteAllText("Validation/PresentationPolish/widgets.txt",(pass?"WIDGET_INTERACTION_PASS ":"WIDGET_INTERACTION_FAIL ")+message+"\n");
        Debug.Log((pass?"WIDGET_INTERACTION_PASS ":"WIDGET_INTERACTION_FAIL ")+message);
        EditorApplication.delayCall+=()=>EditorApplication.Exit(pass?0:1);
    }
}

public sealed class PresentationWidgetFixture : MonoBehaviour
{
    const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
    StormGame game;StormHUD hud;StormUITheme theme;int stage,repaints;
    void Set(string name,object value)=>typeof(StormHUD).GetField(name,Flags).SetValue(hud,value);
    object Get(string name)=>typeof(StormHUD).GetField(name,Flags).GetValue(hud);
    void Call(string name)=>typeof(StormHUD).GetMethod(name,Flags).Invoke(hud,null);
    void Start()
    {
        Application.targetFrameRate=30;QualitySettings.vSyncCount=0;Screen.SetResolution(1280,900,false);
        var camera=new GameObject("Blank camera").AddComponent<Camera>();camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.7f,.68f,.63f);
        var director=new GameObject("Inactive UI-only director");director.SetActive(false);game=director.AddComponent<StormGame>();game.state=MatchState.Menu;StormGame.I=game;
        hud=director.AddComponent<StormHUD>();theme=new StormUITheme();Set("g",game);Set("ui",theme);Set("width",1280f);Set("characterPickerOpen",true);Set("nicknameDraft","星薇star");game.SelectPlayerCharacter(0);
    }
    void OnGUI()
    {
        if(!hud||Event.current.type==EventType.Layout)return;
        try
        {
            var original=Event.current;bool repaint=original.type==EventType.Repaint;
            if(repaint)repaints++;
            GUI.matrix=Matrix4x4.Scale(new Vector3(Screen.width/1280f,Screen.height/900f,1));
            // Native button dispatch uses the same sequence of control IDs per event.
            bool inject=repaint&&(stage==0&&(repaints==8||repaints==9)||stage==1&&(repaints==3||repaints==4));
            if(inject)
            {
                bool down=stage==0?repaints==8:repaints==3;
                Event.current=new Event{type=down?EventType.MouseDown:EventType.MouseUp,button=0,mousePosition=stage==0?new Vector2(627,437):new Vector2(420,156)};
            }
            if(stage==0)Call("CharacterPicker");
            else
            {
                Call("PlayerNameInput");
                theme.Notice(new Rect(340,380,600,42),"星薇star 使用 AKM 淘汰 对手",16,StormUITheme.Gold,true);
                theme.Notice(new Rect(370,452,540,42),"R-4 · 58 km/h   耐久 450   [J] 下车",18,StormUITheme.Paper,true);
                theme.Notice(new Rect(360,560,560,40),"调整策略，下一次落地再见",16,StormUITheme.Paper,true);
            }
            Event.current=original;
            if(!repaint)return;
            if(stage==0&&repaints==4)ScreenCapture.CaptureScreenshot(Path.GetFullPath("Validation/PresentationPolish/character-picker.png"));
            if(stage==0&&repaints==11)
            {
                if(game.PlayerCharacterIndex!=7||(bool)Get("characterPickerOpen"))throw new Exception("character grid click did not select slot seven and close");
                stage=1;repaints=0;
            }
            else if(stage==1&&repaints==6)
            {
                if(PlayerProfile.Name!="星薇star"||(float)Get("nicknameSavedUntil")<=Time.unscaledTime)throw new Exception("save click did not persist or show confirmation");
                ScreenCapture.CaptureScreenshot(Path.GetFullPath("Validation/PresentationPolish/save-and-notices.png"));
            }
            else if(stage==1&&repaints==10)PresentationWidgetCheck.Finish(true,"character grid click selects and closes; nickname save click persists and confirms; screenshots captured; no map loaded");
        }
        catch(Exception e){PresentationWidgetCheck.Finish(false,e.ToString());}
    }
}
