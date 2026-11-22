using System;
using UnityEngine;

namespace Stormfall
{
    public partial class StormHUD
    {
        string nicknameDraft;GUIStyle nicknameStyle;float nicknameSavedUntil;bool characterPickerOpen;
        void CharacterPicker()
        {
            ui.Fill(new Rect(0,0,width,900),new Color(0,0,0,.65f));
            int rows=(CharacterRoster.Names.Length+4)/5;
            float panelHeight=191+rows*58,x=(width-710)/2,y=(900-panelHeight)/2;
            ui.Panel(new Rect(x,y,710,panelHeight),Ink);
            Label(x+24,y+18,560,35,"选择出战角色",24,White,true);
            Label(x+24,y+61,660,28,"点击角色即可选用 · 当前："+CharacterRoster.Names[g.PlayerCharacterIndex],15,White);
            for(int i=0;i<CharacterRoster.Names.Length;i++)
                if(ui.Button(new Rect(x+24+i%5*134,y+109+i/5*58,126,47),CharacterRoster.Names[i],"character-choice-"+i,false,g.PlayerCharacterIndex==i))
                {g.SelectPlayerCharacter(i);characterPickerOpen=false;GUI.FocusControl(null);}
            if(ui.Button(new Rect(x+24,y+124+rows*58,662,42),"关闭","character-picker-close"))characterPickerOpen=false;
            if(Event.current.type==EventType.KeyDown&&Event.current.keyCode==KeyCode.Escape){characterPickerOpen=false;Event.current.Use();}
        }
        void PlayerNameInput()
        {
            if(nicknameDraft==null)nicknameDraft=PlayerProfile.Name;
            ui.Panel(new Rect(60,129,414,76),new Color(.025f,.04f,.05f,.86f));
            Label(74,145,78,24,"玩家昵称",13,Muted);
            if(nicknameStyle==null){nicknameStyle=new GUIStyle(GUI.skin.textField);nicknameStyle.font=Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei UI","Microsoft YaHei"},17);nicknameStyle.fontSize=17;nicknameStyle.padding=new RectOffset(8,8,4,4);nicknameStyle.normal.textColor=White;nicknameStyle.focused.textColor=White;}
            GUI.SetNextControlName("player-nickname");string edited=GUI.TextField(new Rect(153,141,222,31),nicknameDraft,32,nicknameStyle);
            if(edited!=nicknameDraft)nicknameSavedUntil=0;nicknameDraft=edited;
            if(ui.Button(new Rect(386,141,73,31),Time.unscaledTime<nicknameSavedUntil?"已保存":"保存","profile-save")){SaveNickname();GUI.FocusControl(null);}
            if(Event.current.isKey&&Event.current.keyCode==KeyCode.Return&&GUI.GetNameOfFocusedControl()=="player-nickname"){SaveNickname();GUI.FocusControl(null);Event.current.Use();}
            if(Time.unscaledTime<nicknameSavedUntil)Label(153,177,310,22,"昵称已保存："+nicknameDraft,12,White,true);
        }
        void SaveNickname(){PlayerProfile.Save(nicknameDraft??PlayerProfile.Name);nicknameDraft=PlayerProfile.Name;nicknameSavedUntil=Time.unscaledTime+3;}
        void EliminationFeed()
        {
            for(int i=0;i<g.killfeed.Count;i++)
            {
                float age=i<g.killfeedTimes.Count?Time.unscaledTime-g.killfeedTimes[i]:0;
                float alpha=Mathf.Clamp01(6-age);float slide=(1-Mathf.Clamp01(age*7))*12;
                float rowWidth=Mathf.Clamp(Mathf.Ceil(ui.TextWidth(g.killfeed[i],11))+20,40,425);
                var row=new Rect(30-slide,181+i*37,rowWidth,33);
                ui.Panel(row,new Color(.025f,.04f,.05f,.57f*alpha));
                ui.Label(new Rect(row.x+9,row.y+2,row.width-18,29),g.killfeed[i],11,new Color(.94f,.95f,.92f,alpha),false,TextAnchor.MiddleLeft,false,true,true);
            }
            if(Time.unscaledTime<g.PlayerKillUntil)
            {
                float fade=Mathf.Clamp01(g.PlayerKillUntil-Time.unscaledTime);
                ui.Notice(new Rect(width/2-320,548,640,40),g.PlayerKillText,14,new Color(1,.88f,.61f,fade),true);
            }
        }
        void TeamTable(float x,float y,float tableWidth,bool final)
        {
            float half=(tableWidth-18)/2;
            for(int side=0;side<2;side++)
            {
                float left=x+side*(half+18);Color accent=side==0?Cyan:Amber;
                ui.Panel(new Rect(left,y,half,326),new Color(.025f,.04f,.055f,.85f));
                Label(left+18,y+13,half-36,29,(side==0?"蓝队":"橙队")+"    "+g.arena.scores[side]+" 分",21,accent,true);
                Label(left+18,y+54,half-185,22,"玩家",12,Muted);
                Label(left+half-172,y+54,48,22,"淘汰",12,Muted);
                Label(left+half-118,y+54,48,22,"阵亡",12,Muted);
                Label(left+half-63,y+54,50,22,"K/D",12,Muted);
                ui.Rule(left+15,y+84,half-30);int row=0;
                foreach(var entry in g.arena.ScoreEntries(side))
                {
                    float top=y+94+row++*42;
                    if(entry.player)ui.Panel(new Rect(left+9,top-2,half-18,36),new Color(.2f,.31f,.32f,.58f));
                    Label(left+18,top,half-200,31,(entry.player?"你 · ":"")+entry.name,13,entry.player?White:Muted,entry.player);
                    Number(left+half-172,top,45,31,entry.kills.ToString(),19,White);
                    Number(left+half-118,top,45,31,entry.deaths.ToString(),19,White);
                    Number(left+half-63,top,54,31,((float)entry.kills/Mathf.Max(1,entry.deaths)).ToString("0.0"),17,accent);
                }
            }
        }
        void OutcomePresentation()
        {
            float age=g.ResultAge,entry=Mathf.SmoothStep(0,1,Mathf.Clamp01(age/.85f));bool arena=g.IsArena;
            bool draw=arena&&g.arena.Draw;Color accent=draw?Cyan:g.won?Amber:StormUITheme.Red;
            ui.Fade(new Rect(0,0,width,900),new Color(.015f,.025f,.035f,.45f*entry));
            ui.Fade(new Rect(0,900-240*entry,width,240*entry),new Color(.015f,.025f,.035f,.86f),true);
            float y=105+(1-entry)*60;float lineWidth=Mathf.Lerp(0,Mathf.Min(980,width-80),entry);
            Box(new Rect((width-lineWidth)/2,y+96,lineWidth,3),accent);
            string title=arena?(draw?"势均力敌 · 平局":g.won?"蓝队胜利":"橙队胜利"):g.won?"大吉大利 · 成功突围":"本次行动结束";
            ui.Label(new Rect(30,y,width-60,86),title,48,accent,true,TextAnchor.MiddleCenter,false,true);
            ui.Label(new Rect(30,y+113,width-60,38),arena?g.arena.MapTitle+"  /  "+g.arena.ModeName+"    "+g.arena.scores[0]+" : "+g.arena.scores[1]:PlayerProfile.Name+"    第 "+g.placement+" / 100 名",21,White,true,TextAnchor.MiddleCenter,false,true);
            // Restrained screen particles use IMGUI only; no world FX/audio survives restart.
            if(g.won)for(int i=0;i<22;i++)
            {float px=Mathf.Repeat(i*137.1f+Mathf.Sin(age+i)*15,width),py=Mathf.Repeat(i*51.7f+age*38,900);Box(new Rect(px,py,2,5),new Color(accent.r,accent.g,accent.b,.3f*entry));}
            if(age<1.15f)return;
            float reveal=Mathf.SmoothStep(0,1,Mathf.Clamp01((age-1.15f)/.55f));float contentY=306+(1-reveal)*32;
            if(arena)TeamTable(width/2-Mathf.Min(1020,width-80)/2,contentY,Mathf.Min(1020,width-80),true);
            else
            {
                float left=width/2-365;ui.Panel(new Rect(left,contentY+30,730,178),new Color(.025f,.04f,.055f,.82f));
                string[] labels={"本局淘汰","造成伤害","生存时间"};string[] values={(g.player?g.player.kills:0).ToString(),Mathf.RoundToInt(g.player?g.player.damageDealt:0).ToString(),FormatTime(g.elapsed)};
                for(int i=0;i<3;i++){float col=left+i*243;ui.Label(new Rect(col,contentY+54,243,31),labels[i],14,Muted,false,TextAnchor.MiddleCenter);ui.Label(new Rect(col,contentY+101,243,57),values[i],38,White,true,TextAnchor.MiddleCenter,true);}
                ui.Label(new Rect(left,contentY+233,730,40),g.won?"最后一名幸存者 · 这片战场属于你":g.LastElimination,15,White,false,TextAnchor.MiddleCenter,false,true,true);
            }
            ui.Notice(new Rect(width/2-280,669,560,40),arena?"双方完整战绩 · 按淘汰数排序":g.won?"风暴退去，下一场传奇即将开始":"调整策略，下一次落地再见",16,White,true);
            bool previous=GUI.enabled;GUI.enabled=previous&&age>1.7f;
            if(ui.Button(new Rect(width/2-320,745,305,54),"再来一局    →","again",true)){g.StartMatch();if(g.player)g.player.SetPerspective(startThird);}
            if(ui.Button(new Rect(width/2+15,745,305,54),"返回主菜单","results-menu"))g.ReturnToMenu();GUI.enabled=previous;
        }
    }
}
