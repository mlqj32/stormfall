using UnityEngine;

namespace Stormfall
{
    public partial class StormHUD : MonoBehaviour
    {
        StormGame g;StormUITheme ui;Texture2D map;float width;int deploymentPage;
        public bool surveyMap,showHelp,showSettings;bool startThird;
        public bool InterfaceReady=>g&&ui!=null;
        static readonly Color Cyan=StormUITheme.Blue,Amber=StormUITheme.Gold,Ink=StormUITheme.Ink,Muted=StormUITheme.Muted,White=StormUITheme.Paper;
        static readonly Color Marker=new Color(1,.49f,.56f);
        void Start(){g=StormGame.I;ui=new StormUITheme();startThird=PlayerPrefs.GetInt("storm.thirdperson",1)==1;if(g.BootReady)BuildMap();}
        void OnGUI()
        {long start=FrameCosts.Begin();try{DrawInterface();}finally{FrameCosts.End(start,ref FrameCosts.Hud);}}
        void DrawInterface()
        {
            if(!g||ui==null)return;
            if(NetworkSession.I&&NetworkSession.I.Open)return;
            // Fixed rectangles do not need IMGUI layout. In-match HUD has no mouse
            // controls unless the map/inventory/settings/results is open.
            if(Event.current.type==EventType.Layout)return;
            if(Event.current.type!=EventType.Repaint&&g.InMatch&&!g.paused&&!g.TacticalMapOpen&&!g.InventoryOpen)return;
            GUI.depth=0;float scale=Screen.height/900f;width=Screen.width/scale;GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
            if(!g.BootReady){Startup();return;}
            if(g.InMatch)Text(new Rect(width-218,4,184,20),g.CurrentFps.ToString("0")+" FPS",12,Muted,TextAnchor.MiddleRight);
            if(g.state==MatchState.Menu){bool enabled=GUI.enabled;GUI.enabled=enabled&&!characterPickerOpen&&!showSettings&&!showHelp;Menu();GUI.enabled=enabled;if(characterPickerOpen)CharacterPicker();else if(showSettings)Settings(true);else if(showHelp)Help();return;}
            if(g.TacticalMapOpen){FullMap();RedZoneWarning();return;}
            if(g.state==MatchState.Finished){Results();return;}if(g.player)HUD();if(g.IsArena&&Input.GetKey(KeyCode.Tab)&&!g.paused)ArenaScoreboard();if(g.InventoryOpen){if(opticPickerOpen)OpticPicker();else Backpack();}RedZoneWarning();if(g.state==MatchState.Finished)Results();else if(g.paused)Settings(false);
        }
        void Box(Rect r,Color c)=>ui.Fill(r,c);
        void Text(Rect r,string t,int size,Color c,TextAnchor align=TextAnchor.UpperLeft,bool bold=false)=>ui.Label(r,t,size,c,bold,align,false,true);
        void Label(float x,float y,float w,float h,string t,int size,Color c,bool bold=false)=>ui.Label(new Rect(x,y,w,h),t,size,c,bold);
        void Number(float x,float y,float w,float h,string t,int size,Color c)=>ui.Label(new Rect(x,y,w,h),t,size,c,false,TextAnchor.UpperLeft,true,true);
        void Line(Vector2 a,Vector2 b,Color c,float thickness=1)
        {
            // GUI.matrix is already scaled to the logical 900px canvas. Rotate in
            // that same logical space; RotateAroundPivot would apply the scale a
            // second time and scatter circles/brand marks at 1280px and 4:3.
            var matrix=GUI.matrix;Vector2 d=b-a;float length=d.magnitude;
            GUI.matrix=matrix*Matrix4x4.TRS(new Vector3(a.x,a.y,0),Quaternion.Euler(0,0,Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg),Vector3.one);
            Box(new Rect(0,-thickness*.5f,length,thickness),c);GUI.matrix=matrix;
        }
        void Circle(Vector2 center,float radius,Color c,float thickness=1,int segments=48)
        {if(segments>=32){ui.Ring(center,radius,c,thickness);return;}Vector2 last=center+Vector2.right*radius;for(int i=1;i<=segments;i++){float a=i*Mathf.PI*2/segments;Vector2 next=center+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*radius;Line(last,next,c,thickness);last=next;}}
        void Brand(float x,float y,bool small=false)
        {
            float s=small?22:32;Vector2 p=new Vector2(x+s/2,y+s/2);Line(p+Vector2.up*s/2,p+Vector2.right*s/2,Amber,2);Line(p+Vector2.right*s/2,p+Vector2.down*s/2,Amber,2);Line(p+Vector2.down*s/2,p+Vector2.left*s/2,Amber,2);Line(p+Vector2.left*s/2,p+Vector2.up*s/2,Amber,2);Line(p+new Vector2(-s*.15f,s*.15f),p+new Vector2(s*.15f,-s*.15f),White,2);
            ui.Label(new Rect(x+s+14,y-2,230,s+5),"STORMFALL",small?17:23,White,true,TextAnchor.MiddleLeft,true);
        }
        void Startup()
        {
            if(Event.current.type==EventType.Repaint)g.RecordBootGui();
            Box(new Rect(0,0,width,900),new Color(.025f,.045f,.065f));
            ui.Fade(new Rect(0,0,width,900),new Color(.07f,.14f,.18f));Brand(60,56);
            Label(60,336,width-120,80,"风暴边境",58,White,true);
            Label(64,440,width-128,40,g.MapName,24,Amber,true);
            Label(64,499,width-128,34,g.BootStatus,18,Muted);
            if(!g.BootFailed)
            {
                Box(new Rect(64,561,360,3),new Color(.2f,.28f,.32f));
                Box(new Rect(64,561,360*g.BootProgress,3),Amber);
                Label(64,590,width-128,25,"正在预载全部地图 · "+Mathf.FloorToInt(g.BootProgress*100)+"%",14,Muted);
            }
            if(ui.Button(new Rect(width-190,803,126,43),GameExit.Label,"boot-exit"))GameExit.Request();
        }
        void Menu()
        {
            // OnGUI can receive a selection before Update switches the camera.
            if(g.MenuPreviewPending){Box(new Rect(0,0,width,900),new Color(.025f,.045f,.065f));Label(width*.5f,105,width*.45f,28,"正在准备 "+(g.MenuShowsArena?ArenaLayout.Names[g.arenaMap]:g.MapName)+" 漫游",16,Amber);}
            ui.Fade(new Rect(0,0,width*.78f,900),new Color(.012f,.022f,.029f,.96f));
            ui.Fade(new Rect(0,640,width,260),new Color(.012f,.022f,.029f,.96f),true);
            Box(new Rect(0,0,width,92),new Color(.02f,.03f,.04f,.73f));Brand(52,31);
            Label(390,36,125,30,"开始游戏",18,White,true);Box(new Rect(390,89,74,3),Amber);
            if(ui.Button(new Rect(520,26,118,42),"操作指南","guide"))showHelp=true;
            if(ui.Button(new Rect(654,26,145,42),"画面与声音","settings"))showSettings=true;
            if(!NetworkSession.I)ui.Label(new Rect(width-250,36,198,28),"单人  /  离线生存",14,Muted,false,TextAnchor.MiddleRight);
            PlayerNameInput();Box(new Rect(58,219,35,3),Amber);Label(108,209,400,30,"STORMFALL MAP  /  "+(g.selectedMode!=GameMode.BattleRoyale?ArenaLayout.Names[g.arenaMap]:g.MapName),15,Amber);
            Label(52,263,640,112,"风暴边境",78,White,true);
            Label(58,391,550,55,g.selectedMode!=GameMode.BattleRoyale?"协同推进，夺取团队胜利。":"每一次落地，都是新的战场。",25,White);
            Label(60,461,600,30,g.selectedMode!=GameMode.BattleRoyale?"玩家 + AI 队友  ·  四张战场  ·  四种玩法":"乘机空降  ·  搜刮交战  ·  成为最后幸存者",17,Muted);
            ui.Rule(60,538,425);
            Number(60,563,110,55,g.selectedMode!=GameMode.BattleRoyale?"5 v 5":"100",46,White);Label(61,620,120,30,"参赛者",13,Muted);
            Number(217,563,160,55,g.selectedMode!=GameMode.BattleRoyale?"144":"8 × 8",46,White);Label(218,620,140,30,g.selectedMode!=GameMode.BattleRoyale?"米紧凑战场":"公里战区",13,Muted);
            Number(408,563,110,55,g.selectedMode!=GameMode.BattleRoyale?TeamArena.TargetFor(g.selectedMode).ToString():"25",46,White);Label(410,620,140,30,g.selectedMode!=GameMode.BattleRoyale?"分取得胜利":"探索区域",13,Muted);
            if(ui.Button(new Rect(60,656,414,32),"出战角色："+CharacterRoster.Names[g.PlayerCharacterIndex]+"  ▾","player-character"))characterPickerOpen=true;
            ui.Panel(new Rect(60,699,414,78),new Color(.04f,.06f,.07f,.72f));ui.Icon(new Rect(78,721,30,30),"air",Amber);
            Label(124,711,330,24,g.selectedMode!=GameMode.BattleRoyale?"选好装备，投入团队交战":"从空手开始，凭实力生存",17,White,true);Label(124,742,330,23,g.selectedMode!=GameMode.BattleRoyale?"单人 AI 对战 · 真人对战请进入联机大厅":"百人同机 · 徒手近战 · 海域潜游",13,Muted);
            float x=width-440;ui.Panel(new Rect(x,136,384,668),Ink);Box(new Rect(x+26,136,50,3),Amber);
            Label(x+26,155,300,34,"准备部署",25,White,true);
            for(int i=0;i<5;i++){var mode=(GameMode)i;if(ui.Button(new Rect(x+26+(i%2)*170,198+(i/2)*34,162,29),TeamArena.ModeNames[i],"mode-"+i,false,g.selectedMode==mode))g.selectedMode=mode;}
            Label(x+204,270,160,24,"离线 · 玩家 + AI",12,Muted);
            bool smallMap=g.selectedMode!=GameMode.BattleRoyale;
            if(smallMap)DrawArenaMap(new Rect(x+26,308,112,108),false);else DrawMap(new Rect(x+26,308,112,108),false);
            Label(x+154,309,200,23,"当前地图",12,Amber);Label(x+154,337,205,32,smallMap?ArenaLayout.Names[g.arenaMap]:g.MapName,22,White,true);
            Label(x+154,377,205,25,smallMap?"5 对 5 · 3 秒复活":"百人空降 · 自动航线",13,Muted);
            Label(x+26,424,340,26,!smallMap&&g.MenuMaps.Loading?g.MenuMaps.Status:smallMap?TeamArena.RulesFor(g.selectedMode):"选择地图 · 出生岛集合后登机",12,Amber);
            if(smallMap){
                for(int i=0;i<4;i++)if(ui.Button(new Rect(x+26+i%2*170,456+i/2*35,162,30),ArenaLayout.Names[i],"arena-map"+i,false,g.arenaMap==i))g.arenaMap=i;
                Label(x+26,528,330,22,"出战装备 · 阵亡后可在设置中更换",12,Muted);
                for(int i=0;i<4;i++)if(ui.Button(new Rect(x+26+i%2*170,555+i/2*34,162,29),TeamArena.LoadoutNames[i],"arena-loadout"+i,false,g.arenaLoadout==i))g.arenaLoadout=i;
            }else{
                string[] maps={"黎明海岛","赤沙荒漠","翡翠雨林","霓港都市"};
                for(int i=0;i<4;i++)if(ui.Button(new Rect(x+26+i%2*170,456+i/2*43,162,37),maps[i]+(g.MenuMaps.Loading&&g.MenuMaps.RequestedMap==i?" · 准备中":""),"map"+i,false,g.mapIndex==i))g.SelectBattleMap(i);
                Label(x+26,546,332,22,g.mapIndex==3?"规则路网 · 商住街区 · 港区与公园":"海岛丘陵 / 荒漠峡谷 / 雨林湿地",13,Muted);
                if(ui.Button(new Rect(x+26,580,162,34),"日间作战","day",false,!g.nightBattle))g.nightBattle=false;
                if(ui.Button(new Rect(x+196,580,162,34),"昼夜交替 · 夜视仪","night",false,g.nightBattle))g.nightBattle=true;
            }
            Label(x+26,640,90,24,"交战难度",13,Muted);string[] modes={"轻松","标准","硬核"};for(int i=0;i<3;i++)if(ui.Button(new Rect(x+118+i*81,635,75,32),modes[i],"difficulty"+i,false,g.difficulty==i))g.difficulty=i;
            if(ui.Button(new Rect(x+26,679,332,30),startThird?"第三人称 / 点击切换第一人称":"第一人称 / 点击切换第三人称","perspective")){startThird=!startThird;PlayerPrefs.SetInt("storm.thirdperson",startThird?1:0);}
            bool wasEnabled=GUI.enabled;GUI.enabled=wasEnabled&&(smallMap||!g.MenuMaps.Loading);
            if(ui.Button(new Rect(x+26,725,332,58),!smallMap&&g.MenuMaps.Loading?"首次载入中":"开始行动    →","deploy",true)){SaveNickname();g.StartMatch();if(g.player)g.player.SetPerspective(startThird);}
            GUI.enabled=wasEnabled;
            Box(new Rect(0,829,width,71),new Color(.025f,.036f,.043f,.92f));
            Label(60,852,600,25,"行动记录   "+PlayerPrefs.GetInt("storm.live.matches",0)+" 场对局     "+PlayerPrefs.GetInt("storm.live.wins",0)+" 次胜利     "+PlayerPrefs.GetInt("storm.live.kills",0)+" 次淘汰",13,Muted);
            if(ui.Button(new Rect(width-196,844,140,36),GameExit.Label,"exit"))GameExit.Request();
        }
        void HUD()
        {
            var p=g.player;float cx=width/2;bool landed=p.deployment==DeploymentStage.Landed;
            ui.Fade(new Rect(0,0,width,130),new Color(.01f,.02f,.03f,.52f),true,true);
            ui.Fade(new Rect(0,740,width,160),new Color(.01f,.02f,.03f,.65f),true);
            ui.Panel(new Rect(30,28,224,65),new Color(.025f,.04f,.05f,.74f));
            Number(46,35,72,48,g.Alive.ToString("00"),38,White);Label(115,53,48,23,"存活",12,Muted);Box(new Rect(161,42,1,36),StormUITheme.Line);Number(178,41,56,35,p.kills.ToString("00"),28,Amber);
            Label(32,107,360,25,g.CurrentDistrict,14,White);Label(32,135,360,23,g.MapName+(g.IsArena?" / 蓝队 · AI 团队对战":g.DayNightEnabled?" / "+g.DayNightLabel:" / 单人行动"),11,Muted);
            if(g.NightActive)Label(32,158,380,23,g.NightVisionActive?"夜视增强已开启  [N] 关闭":p.hasNightVision?"夜视仪已关闭  [N] 开启":"未携带夜视仪 · 搜索物资点",14,g.NightVisionActive?Cyan:Amber);
            EliminationFeed();
            Compass(cx,p.yaw);
            Rect mini=new Rect(width-218,28,184,184);ui.Panel(new Rect(mini.x-8,mini.y-8,200,231),new Color(.025f,.04f,.05f,.87f));DrawMap(mini,false);
            ui.Key(mini.x+2,mini.yMax+12,"M",25);Label(mini.x+37,mini.yMax+13,145,24,g.Closing?"风暴收缩中":"战术地图",12,g.Closing?Amber:White);
            // The zone clock has not started during deployment. FlightHUD already
            // shows the real boarding countdown and jump instructions near the bottom.
            bool deploying=g.flight&&(g.flight.staging||g.flight.clock<AirborneDeployment.FlightDuration);
            if(g.IsArena||!deploying){ui.Panel(new Rect(cx-140,92,280,32),new Color(.025f,.04f,.05f,.69f));ui.Label(new Rect(cx-133,94,266,28),(g.IsArena?"蓝队 "+g.arena.scores[0]+" : "+g.arena.scores[1]+" 橙队":g.Closing?"风暴收缩":"安全区更新")+"   "+FormatTime(g.IsArena?g.arena.Remaining:g.ZoneTimeLeft),13,g.Closing?Amber:White,false,TextAnchor.MiddleCenter);}
            if(g.IsArena)ArenaOverlay();
            if(g.bannerTime>0){float alpha=Mathf.Clamp01(g.bannerTime),bannerY=g.redZone&&g.redZone.Active?170:151;ui.Panel(new Rect(cx-280,bannerY,560,68),new Color(.025f,.04f,.05f,.78f*alpha));ui.Label(new Rect(cx-235,bannerY+4,470,31),g.banner,21,new Color(.94f,.95f,.92f,alpha),true,TextAnchor.MiddleCenter);ui.Label(new Rect(cx-275,bannerY+40,550,24),g.bannerSub,12,new Color(.76f,.80f,.80f,alpha),false,TextAnchor.MiddleCenter);}
            if(landed&&!p.dead&&!g.paused){Crosshair(cx,450,p);ThreatCue(p);}
            if(p.hurt>.05f){Box(new Rect(0,0,5,900),new Color(.8f,.12f,.08f,p.hurt*.65f));Box(new Rect(width-5,0,5,900),new Color(.8f,.12f,.08f,p.hurt*.65f));}
            if(!landed&&g.flight)FlightHUD(cx,p);
            if(p.nearby&&landed&&!p.water.swimming)
            {
                bool accepted=p.nearby.CanAccept(p);Color accent=accepted?Amber:StormUITheme.UnavailableName;
                ui.Panel(new Rect(cx-168,592,336,61),Ink);ui.Fill(new Rect(cx-168,603,3,39),accepted?Amber:StormUITheme.UnavailableReason);
                ui.Key(cx-151,608,"E",27,accepted);ui.Icon(new Rect(cx-106,609,22,22),p.nearby.IsWeapon?"gun":"health",accent);
                Label(cx-69,600,226,25,p.nearby.DisplayName,15,accepted?White:StormUITheme.UnavailableName,true);
                string detail=!accepted?p.nearby.AcceptanceFailure(p).Replace("无法拾取：",""):EquipmentRules.IsProtection(p.nearby.kind)?"耐久 "+Mathf.CeilToInt(p.nearby.durability<0?EquipmentRules.MaxDurability(EquipmentRules.IsHelmet(p.nearby.kind),EquipmentRules.Level(p.nearby.kind)):p.nearby.durability):p.nearby.IsWeapon?p.WeaponPickupHint(p.nearby.WeaponIndex):"拾取物资";
                Label(cx-69,627,220,20,detail,10,accepted?Muted:StormUITheme.UnavailableReason);
            }
            if(p.useRemaining>0||p.reloadRemaining>0||p.GrenadeAnimating){string name=p.GrenadeAnimating?(p.GrenadeReleased?"投掷手雷":"拔销 · 准备投掷"):p.useRemaining>0?p.useLabel+" · 右键取消":"更换弹匣";float fill=p.GrenadeAnimating?p.GrenadeProgress:p.useRemaining>0?p.UseFraction:p.ReloadFraction;ui.Label(new Rect(cx-130,661,260,25),name,14,White,false,TextAnchor.MiddleCenter);Bar(new Rect(cx-100,697,200,3),fill,Amber);}
            if(p.water.swimming)
            {ui.Icon(new Rect(cx-158,660,25,25),"swim",Cyan);ui.Label(new Rect(cx-120,660,280,24),p.water.submerged?"潜水  /  氧气 "+Mathf.CeilToInt(p.water.oxygen)+" s":"水面游动",15,White,false,TextAnchor.MiddleCenter);Bar(new Rect(cx-150,697,300,4),p.water.oxygen/WaterMotion.BreathSeconds,p.water.oxygen<7?StormUITheme.Red:Cyan);ui.Label(new Rect(cx-220,712,440,23),"WASD 游动  ·  双击 W 加速  ·  Ctrl 下潜  ·  Space 上浮",12,White,false,TextAnchor.MiddleCenter);if(p.water.submerged)Box(new Rect(0,0,width,900),new Color(.02f,.19f,.24f,.12f));}
            if(landed&&!Rules.Inside(p.transform.position,g.zoneCenter,g.zoneRadius)&&!p.dead){ui.Panel(new Rect(cx-170,262,340,37),new Color(.3f,.08f,.06f,.88f));ui.Label(new Rect(cx-165,266,330,29),"身处风暴 · 尽快进入安全区",15,White,true,TextAnchor.MiddleCenter);}
            if(g.toastTime>0&&landed)ui.Notice(new Rect(cx-300,717,600,34),g.toast,15,Amber);
            // Compact health cluster; the center of the scene stays clear.
            bool critical=p.health<=25;float pulse=critical?(0.5f+0.5f*Mathf.Sin(Time.unscaledTime*7f)):0;
            ui.Panel(new Rect(cx-205,791,410,71),critical?new Color(.20f,.025f,.028f,.90f):new Color(.025f,.04f,.05f,.76f));
            if(critical){Box(new Rect(cx-209,787,418,79),new Color(.95f,.10f,.08f,.38f+.38f*pulse));Box(new Rect(cx-201,795,402,63),new Color(.55f,.05f,.04f,.12f*pulse));}
            ui.Icon(new Rect(cx-188,812,22,22),"health",critical?StormUITheme.Red:White);
            Label(cx-151,800,280,22,critical?"生命危急  /  LOW HP":p.callsign,11,critical?StormUITheme.Red:Muted);Number(cx+145,798,50,28,Mathf.CeilToInt(Mathf.Min(100,p.health)).ToString(),23,critical?StormUITheme.Red:White);
            Bar(new Rect(cx-151,833,332,8),p.health/100,critical?StormUITheme.Red:p.health<40?Amber:White);Bar(new Rect(cx-151,824,332,3),p.armor/100,Cyan);Bar(new Rect(cx-151,850,332,2),p.stamina/100,Amber);
            ProtectionStatus(cx-205,751,199,true);ProtectionStatus(cx+6,751,199,false);
            // Reserve separate rows for quick items and hints on the logical canvas.
            // Anchoring the hints below the cards keeps their key/count labels clear at every scale.
            const float itemY=777,itemHeight=63;
            Resource(32,itemY,"H","health",p.medkits);Resource(99,itemY,"Q","shield",p.cells);Resource(166,itemY,"G","grenade",p.grenades);Resource(233,itemY,"T","health",p.bandages);
            float hintY=itemY+itemHeight+10;
            Label(32,hintY,420,20,(p.prone?"趴下":p.crouching?"蹲下":p.sprinting?"奔跑":p.SprintRequested?"奔跑已开启":"站立")+"   双击 W 奔跑 · Ctrl 蹲下 · Z 趴下",11,Muted);
            Label(32,hintY+24,420,21,(p.thirdPerson?"第三人称":"第一人称")+"   [V] 切换视角     [ESC] 设置",11,Muted);
            float wx=width-327;ui.Panel(new Rect(wx,763,293,100),new Color(.025f,.04f,.05f,.77f));ui.Icon(new Rect(wx+16,791,38,38),p.HasWeapon?"gun":"fist",p.HasWeapon?White:Amber);
            Label(wx+68,776,210,24,p.water.swimming?"游泳 / 武器收起":p.HasWeapon?p.Current.name.Split('/')[0]:"徒手格斗",17,White,true);
            if(p.HasWeapon){Number(wx+68,807,85,46,p.magazines[p.weaponIndex].ToString("00"),38,White);Number(wx+149,826,100,28,"/ "+p.ReserveAmmo,18,Muted);Label(wx+216,805,72,18,Weapon.AmmoNames[(int)p.Current.ammunition],9,Muted);Label(wx+221,831,60,21,"[R]",12,Muted);}
            else Label(wx+68,814,211,28,p.water.swimming?"Space 上浮  /  Ctrl 下潜":"左键出拳  ·  X 切换装备",12,Muted);
            p.SaveWeaponSlot();for(int i=0;i<3;i++)
            {
                var slot=p.weaponSlots[i];float x=wx+i*98;
                Box(new Rect(x,714,94,36),i==p.SelectedWeaponSlot?new Color(.6f,.47f,.22f,.8f):new Color(.03f,.05f,.06f,.7f));
                ui.Label(new Rect(x+2,716,90,32),(i+1)+" "+(slot.Empty?"空":Weapon.All[slot.index].name),11,slot.Empty?Muted:White,false,TextAnchor.MiddleCenter);
            }
            if(p.HasWeapon)Label(wx,658,293,23,p.ScopeName+"   [O] 选择瞄准镜",12,Amber);
            Label(wx,684,293,21,"1 / 2 主武器 · 3 手枪 · Tab 背包",10,Muted);
            if(p.vehicle)ui.Notice(new Rect(cx-270,645,540,42),"R-4  ·  "+p.vehicle.Kph.ToString("0")+" km/h    耐久 "+p.vehicle.health.ToString("0")+"    [J] 下车",18,White,true);
            else if(p.nearbyVehicle)ui.Notice(new Rect(cx-200,645,400,36),"[J] 驾驶 R-4 越野车",16,Amber);
        }
        void Crosshair(float x,float y,PlayerAgent p)
        {
            Color c=p.hitMarker>0?Amber:new Color(1,1,1,.78f);float gap=CrosshairStyle.Gap(p.HasWeapon?p.Current:null,p.velocity.magnitude,p.aiming,p.RecoilAmount);
            if(p.IsScoped){} // Optic mask and reticle are composited with the camera after TAA.
            else if(!p.HasWeapon)Circle(new Vector2(x,y),3,c,1,16);
            else
            {
                var shape=CrosshairStyle.For(p.Current);var center=new Vector2(x,y);
                if(shape==CrosshairStyle.Shape.Ring){Circle(center,gap+6,c,1.2f,40);Box(new Rect(x-1,y-1,2,2),c);}
                else if(shape==CrosshairStyle.Shape.Chevron){Line(center+new Vector2(-gap,5),center+new Vector2(0,-3),c,1.5f);Line(center+new Vector2(0,-3),center+new Vector2(gap,5),c,1.5f);Box(new Rect(x-.8f,y-.8f,1.6f,1.6f),c);}
                else if(shape==CrosshairStyle.Shape.Dot){Box(new Rect(x-1.5f,y-1.5f,3,3),c);Line(center+new Vector2(-gap-3,0),center+new Vector2(-gap,0),c);Line(center+new Vector2(gap,0),center+new Vector2(gap+3,0),c);}
                else if(shape==CrosshairStyle.Shape.Brackets)for(int side=-1;side<=1;side+=2){float bx=x+side*(gap+3);Line(new Vector2(bx,y-6),new Vector2(bx,y+6),c,1.5f);Line(new Vector2(bx,y-6),new Vector2(bx-side*4,y-6),c,1.5f);Line(new Vector2(bx,y+6),new Vector2(bx-side*4,y+6),c,1.5f);}
                else{Line(new Vector2(x-gap-5,y),new Vector2(x-gap,y),c,1.5f);Line(new Vector2(x+gap,y),new Vector2(x+gap+5,y),c,1.5f);Line(new Vector2(x,y-gap-5),new Vector2(x,y-gap),c,1.5f);Line(new Vector2(x,y+gap),new Vector2(x,y+gap+5),c,1.5f);Box(new Rect(x-1,y-1,2,2),c);}
            }
            if(p.hitMarker>0)for(int i=0;i<4;i++){float a=(45+i*90)*Mathf.Deg2Rad;Vector2 d=new Vector2(Mathf.Cos(a),Mathf.Sin(a));Line(new Vector2(x,y)+d*8,new Vector2(x,y)+d*15,p.headMarker>0?StormUITheme.Red:White,2);}
        }
        void ThreatCue(PlayerAgent p)
        {
            if(g.threatTime<=0)return;Vector3 local=p.transform.InverseTransformDirection(g.threatDirection);float angle=Mathf.Atan2(local.x,local.z);Vector2 d=new Vector2(Mathf.Sin(angle),-Mathf.Cos(angle));Vector2 center=new Vector2(width*.5f,450),tip=center+d*174;Color c=g.threatIsFootstep?StormUITheme.Blue:StormUITheme.Gold;
            Vector2 side=new Vector2(-d.y,d.x);Line(tip,tip-d*20+side*11,c,3);Line(tip,tip-d*20-side*11,c,3);Line(tip-d*20+side*11,tip-d*20-side*11,c,2);
            string[] names={"前方","右前方","右侧","右后方","后方","左后方","左侧","左前方"};int index=Mathf.RoundToInt(Mathf.Repeat(angle*Mathf.Rad2Deg+360,360)/45)%8;ui.Panel(new Rect(tip.x-54,tip.y-48,108,24),new Color(.02f,.035f,.04f,.76f));ui.Label(new Rect(tip.x-50,tip.y-46,100,20),(g.threatIsFootstep?"脚步声  ":"枪声  ")+names[index],11,c,false,TextAnchor.MiddleCenter,true);
        }
        void FlightHUD(float cx,PlayerAgent p)
        {
            var f=g.flight;ui.Panel(new Rect(cx-260,624,520,88),new Color(.025f,.04f,.05f,.82f));ui.Icon(new Rect(cx-239,642,30,30),"air",Amber);
            string title=f.staging?"出生岛集合  ·  "+Mathf.Max(0,Mathf.CeilToInt(AirborneDeployment.SpawnIslandTime-f.clock))+" s":p.deployment==DeploymentStage.Aboard?(f.CanJump?"F  ·  跳伞离机":"准备跳伞  ·  "+Mathf.Max(0,Mathf.CeilToInt(AirborneDeployment.BoardingTime-f.clock))+" s"):p.deployment==DeploymentStage.Freefall?"自由落体  /  近地自动开伞":"降落伞已展开  /  WASD 控制落点";
            Label(cx-191,635,440,28,title,18,White,true);Label(cx-191,675,f.staging?430:320,23,f.staging?"WASD 漫游 · 双击 W 奔跑 · Space 跳跃 · V 视角":"机上 "+f.Aboard+"     空中 "+f.Airborne+"     已落地 "+f.landings+"     / 100",12,Muted);
            if(!f.staging)ui.Label(new Rect(cx+135,675,112,24),"离地 "+Mathf.Max(0,p.transform.position.y-IslandWorld.Height(p.transform.position.x,p.transform.position.z)).ToString("0")+" m",12,White,false,TextAnchor.MiddleCenter,true,true);
        }
        void Resource(float x,float y,string key,string icon,int count){ui.Panel(new Rect(x,y,56,63),new Color(.025f,.04f,.05f,.68f));ui.Icon(new Rect(x+16,y+9,24,24),icon,count>0?White:Muted);ui.Label(new Rect(x+6,y+40,20,19),key,11,Muted);ui.Label(new Rect(x+28,y+38,23,22),count.ToString(),14,White,false,TextAnchor.MiddleRight,true);}
        void Bar(Rect r,float fill,Color c){Box(r,new Color(.6f,.67f,.69f,.21f));Box(new Rect(r.x,r.y,r.width*Mathf.Clamp01(fill),r.height),c);}
        void Compass(float cx,float yaw)
        {float angle=Mathf.Repeat(yaw,360);for(int i=-6;i<=6;i++){float v=Mathf.Repeat(Mathf.Round(angle/15)*15+i*15,360),dx=Mathf.DeltaAngle(angle,v)*3.2f;if(Mathf.Abs(dx)>270)continue;float alpha=1-Mathf.Abs(dx)/340;Box(new Rect(cx+dx,25,1,7),new Color(.8f,.85f,.85f,alpha));string t=v==0?"N":v==90?"E":v==180?"S":v==270?"W":Mathf.RoundToInt(v).ToString();ui.Label(new Rect(cx+dx-22,38,44,25),t,13,new Color(.94f,.95f,.92f,alpha),false,TextAnchor.MiddleCenter,true,true);}Box(new Rect(cx-1,20,2,13),Amber);}
        void FullMap()
        {
            // The battlefield keeps rendering at full brightness between the local cards.
            ui.Panel(new Rect(30,22,260,46),new Color(.02f,.035f,.04f,.72f));Brand(45,34,true);
            ui.Panel(new Rect(30,112,320,305),new Color(.02f,.035f,.04f,.78f));
            Label(47,130,280,42,"战术地图",29,White,true);Label(47,182,280,26,g.MapName+(g.IsArena?" / 144 × 104 m":" / 64 km²"),15,White);
            ui.Rule(47,224,286);Label(47,242,280,23,"当前区域",12,Amber);Label(47,272,280,35,g.CurrentDistrict,22,White,true);
            Label(47,330,280,28,"存活  "+g.Alive+"     淘汰  "+g.player.kills,16,White);Label(47,370,280,25,g.IsArena?"剩余时间  "+FormatTime(g.arena.Remaining):g.flight&&g.flight.staging?"登机倒计时  "+Mathf.Max(0,Mathf.CeilToInt(AirborneDeployment.SpawnIslandTime-g.flight.clock))+" 秒":g.flight&&g.flight.clock<AirborneDeployment.FlightDuration?"运输机航行中":"安全区更新  "+FormatTime(g.ZoneTimeLeft),14,White);
            ui.Panel(new Rect(30,574,350,272),new Color(.02f,.035f,.04f,.8f));
            Label(47,590,320,28,g.HasWaypoint?"我的标记   "+FormatDistance(g.WaypointDistance):"在右侧地图选择目的地",18,g.HasWaypoint?Marker:White,true);
            Label(47,629,320,25,"左键 标记 / 改点   ·   右键 清除",14,White);Label(47,660,320,23,"粉色虚线  你与标记的水平距离",13,Marker);
            ui.Rule(47,695,316);Label(47,710,315,25,g.IsArena?"蓝点：队友 · 对手不标记":"青色 当前安全区  /  白色 下一安全区",12,White);
            Label(47,739,315,25,g.IsArena?g.arena.TargetScore+" 分胜利 · "+(g.arena.TimeLimit/60).ToString("0")+" 分钟限时":"金色 航线 / 本波空投 / 载具",12,Amber);Label(47,766,315,25,g.IsArena?"无友伤 · 复活保护 2 秒，开火解除":"红色圆圈 轰炸区 · 进入屋内或避让",12,StormUITheme.Red);Label(47,795,320,28,"松开 M 返回战场 · 对局继续进行",14,White);
            Rect rect=FullMapRect(width);DrawMap(rect,true);
            var e=Event.current;
            if(e.type==EventType.MouseDown&&TryMapClick(rect,ScreenPointToCanvas(Input.mousePosition,Screen.height),e.button))e.Use();
        }
        public static Vector2 ScreenPointToCanvas(Vector2 screenPoint,float screenHeight){float scale=screenHeight/900f;return new Vector2(screenPoint.x/scale,(screenHeight-screenPoint.y)/scale);}
        public static Rect FullMapRect(float canvasWidth){float size=Mathf.Min(700,canvasWidth-435);return new Rect(canvasWidth-size-55,112,size,size);}
        public bool TryMapClick(Rect rect,Vector2 point,int button)
        {
            if(!g.TacticalMapOpen||!rect.Contains(point))return false;
            if(button==0)g.SetWaypoint(MapWorldPoint(rect,point));else if(button==1)g.ClearWaypoint();else return false;
            return true;
        }
        public static string FormatDistance(float meters)=>meters>=1000?(meters/1000).ToString("0.00")+" km":Mathf.RoundToInt(meters)+" m";
        void Settings(bool menu)
        {
            Box(new Rect(0,0,width,900),new Color(.012f,.022f,.028f,.88f));float x=width/2-350;ui.Panel(new Rect(x,48,700,804),Ink);Brand(x+35,75,true);Label(x+35,130,600,50,menu?"设置":"战术暂停",32,White,true);Label(x+35,182,610,30,menu?"显示、声音和操作均可随时调整。":"战场已暂停，准备好后继续行动。",14,Muted);
            ui.Rule(x+35,225,630);Label(x+35,248,450,30,"鼠标灵敏度",17,White);Number(x+565,246,90,32,g.sensitivity.ToString("0.0"),24,Amber);g.sensitivity=ui.Slider(new Rect(x+35,292,630,30),g.sensitivity,.4f,5);
            Label(x+35,342,450,30,"主音量",17,White);Number(x+565,340,90,32,Mathf.RoundToInt(g.volume*100)+"%",24,Amber);g.volume=ui.Slider(new Rect(x+35,386,630,30),g.volume,0,1);AudioListener.volume=g.volume;
#if UNITY_WEBGL && !UNITY_EDITOR
            Label(x+35,438,260,26,"显示模式",15,Muted);Label(x+300,438,365,26,"窗口模式",15,Amber,true);
            if(ui.Button(new Rect(x+35,474,200,36),"全屏","web-fullscreen"))g.ToggleFullscreen();
            Label(x+35,528,260,26,"分辨率",15,Muted);Label(x+300,528,365,26,Screen.width+" × "+Screen.height,15,Amber,true);
#else
            Label(x+35,438,260,26,"显示模式",15,Muted);Label(x+300,438,365,26,g.DisplayModeName,15,Amber,true);
            string[] modes={"窗口模式","无边框全屏","独占全屏"};for(int i=0;i<3;i++)if(ui.Button(new Rect(x+35+i*211,474,200,36),modes[i],"display-mode"+i,false,g.displayModeIndex==i))g.ApplyDisplaySettings(i,g.resolutionIndex,g.displayVsync,true);
            Label(x+35,528,260,26,"分辨率",15,Muted);Label(x+300,528,365,26,g.ResolutionName,15,Amber,true);
            string[] resolutions={"1280 × 720","1600 × 900","1920 × 1080","2560 × 1440","屏幕原生（推荐）"};for(int i=0;i<resolutions.Length;i++)if(ui.Button(new Rect(x+35+(i%2)*317,558+(i/2)*28,300,24),resolutions[i],"resolution"+i,false,g.resolutionIndex==i))g.ApplyDisplaySettings(g.displayModeIndex,i,g.displayVsync,true);
#endif
#if UNITY_WEBGL && !UNITY_EDITOR
            if(ui.Button(new Rect(x+35,650,306,38),"阴影："+(UltraRender.Extreme?"精细":"标准"),"render-quality"))UltraRender.SetExtreme(!UltraRender.Extreme);
            if(ui.Button(new Rect(x+359,650,306,38),"目标帧率："+Mathf.RoundToInt(UltraRender.FpsTarget)+" FPS","web-fps"))UltraRender.SetFpsTarget(UltraRender.FpsTarget>30?30:60);
#else
            if(ui.Button(new Rect(x+35,650,196,38),g.displayVsync?"垂直同步：开启":"垂直同步：关闭","vsync",false,g.displayVsync))g.ApplyDisplaySettings(g.displayModeIndex,g.resolutionIndex,!g.displayVsync,true);
            if(ui.Button(new Rect(x+239,650,196,38),"画质："+UltraRender.QualityName,"render-quality"))UltraRender.SetExtreme(!UltraRender.Extreme);
            if(ui.Button(new Rect(x+443,650,222,38),"自适应超采样："+(UltraRender.Adaptive?"开 "+Mathf.RoundToInt(UltraRender.FpsTarget)+" FPS":"关"),"render-adaptive"))UltraRender.SetAdaptive(!UltraRender.Adaptive);
#endif
            var render=g.cam.GetComponent<UltraRender>();var pixels=render?render.RenderSize:new Vector2Int(Screen.width,Screen.height);
            if(g.IsArena){for(int i=0;i<4;i++)if(ui.Button(new Rect(x+35+i*158,704,152,29),TeamArena.LoadoutNames[i],"respawn-loadout"+i,false,g.arenaLoadout==i))g.arenaLoadout=i;}
#if UNITY_WEBGL && !UNITY_EDITOR
            else Label(x+35,703,630,24,"渲染 "+pixels.x+" × "+pixels.y+" · FXAA · 精细阴影",13,Muted);
#else
            else Label(x+35,703,630,24,UltraRender.QualityName+" · 渲染 "+pixels.x+" × "+pixels.y+(UltraRender.Adaptive?" · 自适应 "+Mathf.RoundToInt(UltraRender.FpsTarget)+" FPS":" · 固定分辨率")+" · TAA · HDR · 精细阴影",13,Muted);
#endif
            Label(x+35,728,500,24,"实时帧率  "+g.CurrentFps.ToString("0")+" FPS   ·   F11 / Alt+Enter 切换全屏",13,Amber);
            if(ui.Button(new Rect(x+550,728,115,22),"操作指南","settings-help"))showHelp=true;
            ui.Rule(x+35,755,630);
            if(ui.Button(new Rect(x+35,775,306,55),menu?"保存并返回":"继续行动","resume",true)){PlayerPrefs.SetFloat("storm.sensitivity",g.sensitivity);PlayerPrefs.SetFloat("storm.volume",g.volume);PlayerPrefs.Save();showSettings=false;if(!menu)g.SetPaused(false);}
            if(ui.Button(new Rect(x+359,775,306,55),menu?"关闭设置":"返回主菜单","back")){showSettings=false;if(!menu)g.ReturnToMenu();}
            if(showHelp)Help();
        }
        void Help()
        {
            Box(new Rect(0,0,width,900),new Color(.01f,.02f,.025f,.94f));float x=width/2-400;ui.Panel(new Rect(x,85,800,730),Ink);Label(x+36,121,700,55,"战区生存指南",31,White,true);Label(x+36,181,720,28,"从跳伞到最后一战，每一步都由你决定。",14,Muted);ui.Rule(x+36,235,728);
            string[] keys={"WASD","鼠标左键","右键 / R / O","X / 1–3 / Tab","F","E / J","W×2 / Ctrl / Z","Ctrl / Space","H / T / Q","G","V / M / N"};
            string[] values={"移动；水中游动","持枪射击；空手交替出拳","瞄准 / 换弹 / 打开瞄准镜选择","收起武器 / 切枪 / 背包（团战为计分板）","机上 F 离机；近地自动开伞","拾取物资 / 上下越野车","双击前进奔跑，松开停止 / 蹲下 / 趴下","水中下潜 / 上浮；留意氧气条","急救包 / 绷带 / 电池；再按或右键取消","投掷手雷","第一、第三人称 / 战术地图 / 夜视仪"};
            for(int i=0;i<keys.Length;i++){float y=254+i*36;Label(x+40,y,170,27,keys[i],14,Amber,true);Label(x+226,y,535,27,values[i],15,White);if(i%2==1)ui.Rule(x+36,y+30,728);}
            if(ui.Button(new Rect(x+236,718,328,55),"准备好了","help-close",true))showHelp=false;
        }
        void Results()=>OutcomePresentation();
        public static string FormatTime(float t){int n=Mathf.Max(0,Mathf.CeilToInt(t));return(n/60).ToString("00")+":"+(n%60).ToString("00");}
        void OnDestroy(){ui?.Dispose();if(nicknameStyle?.font)Destroy(nicknameStyle.font);foreach(var texture in menuMapTextures.Values)if(texture)Destroy(texture);if(dangerDisc)Destroy(dangerDisc);}
        readonly System.Collections.Generic.Dictionary<int,Texture2D> menuMapTextures=new System.Collections.Generic.Dictionary<int,Texture2D>();
        void BuildMap(){foreach(var step in PrepareMapSteps(g.world)){} map=menuMapTextures[g.world.MapVariant];}
        public System.Collections.Generic.IEnumerable<int> PrepareMapSteps(IslandWorld target)
        {
            int variant=target.MapVariant;if(menuMapTextures.ContainsKey(variant))yield break;
            const int n=768;var texture=new Texture2D(n,n,TextureFormat.RGB24,false);var colors=new Color[n*n];
            for(int z=0;z<n;z++){if(z%4==0)yield return 0;for(int x=0;x<n;x++){float wx=(x/(float)(n-1)-.5f)*IslandWorld.WorldSize,wz=(z/(float)(n-1)-.5f)*IslandWorld.WorldSize;float h=IslandWorld.Height(wx,wz);
                float shade=Mathf.Clamp((IslandWorld.Height(wx-10,wz+10)-h)*.035f+1,.55f,1.3f);Color c=h<1?Color.Lerp(new Color(.035f,.12f,.19f),new Color(.12f,.36f,.38f),Mathf.InverseLerp(-28,1,h)):Color.Lerp(new Color(.39f,.46f,.27f),new Color(.17f,.29f,.20f),IslandLayout.ForestDensity(wx,wz));
                if(h>=1&&variant==1)c=Color.Lerp(new Color(.76f,.61f,.36f),new Color(.48f,.31f,.18f),Mathf.Clamp01(h/140));
                if(h>=1&&variant==3)c=new Color(.52f,.55f,.55f);
                if(h>=1&&variant==2)c=Color.Lerp(new Color(.30f,.46f,.21f),new Color(.08f,.25f,.17f),IslandLayout.ForestDensity(wx,wz));
                if(h>=1&&h<6)c=new Color(.62f,.59f,.40f);if(h>1)c*=shade;if(IslandWorld.RoadDistance(wx,wz)<9&&h>3)c=new Color(.67f,.64f,.49f);colors[z*n+x]=c;}}
            foreach(var plot in IslandLayout.Plots){int px=Mathf.RoundToInt((plot.position.x/8000+.5f)*(n-1)),pz=Mathf.RoundToInt((plot.position.z/8000+.5f)*(n-1));for(int dz=-1;dz<=1;dz++)for(int dx=-1;dx<=1;dx++)if(px+dx>=0&&px+dx<n&&pz+dz>=0&&pz+dz<n)colors[(pz+dz)*n+px+dx]=new Color(.74f,.73f,.65f);}
            texture.SetPixels(colors);texture.Apply();menuMapTextures.Add(variant,texture);
        }

        public void RefreshMap(){BuildMap();}
        public static Vector2 MapPoint(Rect r,Vector2 p){return new Vector2(r.x+(p.x/(StormGame.I&&StormGame.I.IsArena?144:IslandWorld.WorldSize)+.5f)*r.width,r.y+(.5f-p.y/(StormGame.I&&StormGame.I.IsArena?104:IslandWorld.WorldSize))*r.height);}
        public static Vector2 MapWorldPoint(Rect r,Vector2 p){return new Vector2(((p.x-r.x)/r.width-.5f)*(StormGame.I&&StormGame.I.IsArena?144:IslandWorld.WorldSize),(.5f-(p.y-r.y)/r.height)*(StormGame.I&&StormGame.I.IsArena?104:IslandWorld.WorldSize));}
        void DrawWaypoint(Rect rect,bool full)
        {
            if(!g.HasWaypoint||!g.player)return;
            Vector2 from=MapPoint(rect,new Vector2(g.player.transform.position.x,g.player.transform.position.z)),to=MapPoint(rect,g.Waypoint);
            Vector2 delta=to-from;float distance=delta.magnitude;Vector2 direction=distance>.001f?delta/distance:Vector2.zero;float dash=full?9:4,gap=full?6:3;
            for(float step=0;step<distance;step+=dash+gap){Vector2 a=from+direction*step,b=from+direction*Mathf.Min(step+dash,distance);Line(a,b,new Color(0,0,0,.75f),full?4:3);Line(a,b,Marker,full?2:1);}
            if(full){Vector2 mid=Vector2.Lerp(from,to,.5f);float x=Mathf.Clamp(mid.x-68,rect.x+4,rect.xMax-140),y=Mathf.Max(from.y,to.y)+18;
                if(y>rect.yMax-62)y=Mathf.Min(from.y,to.y)-44;y=Mathf.Clamp(y,rect.y+30,rect.yMax-62);
                ui.Panel(new Rect(x,y,136,27),new Color(.02f,.035f,.04f,.92f));ui.Label(new Rect(x+4,y+2,128,23),FormatDistance(g.WaypointDistance),15,Marker,true,TextAnchor.MiddleCenter);}
            else{ui.Panel(new Rect(rect.x+4,rect.yMax-22,rect.width-8,20),new Color(.02f,.035f,.04f,.86f));ui.Label(new Rect(rect.x+7,rect.yMax-22,rect.width-14,20),"标记 "+FormatDistance(g.WaypointDistance),11,Marker,false,TextAnchor.MiddleCenter);}
            Circle(to,full?10:5,new Color(.03f,.04f,.05f,.95f),full?6:4,4);Circle(to,full?10:5,Marker,full?3:2,4);
            Box(new Rect(to.x-2,to.y-2,4,4),White);Circle(from,full?6:4,White,full?3:2,12);
        }
        void DrawMap(Rect r,bool full)
        {
            if(g.IsArena){DrawArenaMap(r,full);return;}
            Box(new Rect(r.x-2,r.y-2,r.width+4,r.height+4),new Color(.7f,.75f,.72f,.22f));GUI.DrawTexture(r,map);
            for(int i=1;i<8;i++){Line(new Vector2(r.x+r.width*i/8,r.y),new Vector2(r.x+r.width*i/8,r.yMax),new Color(.6f,.8f,.8f,.12f));Line(new Vector2(r.x,r.y+r.height*i/8),new Vector2(r.xMax,r.y+r.height*i/8),new Color(.6f,.8f,.8f,.12f));}
            // Deployment previews must not draw the previous match's tactical state,
            // especially the arena's 10 km zone, which exceeds the island thumbnail.
            if(g.state==MatchState.Menu){Text(new Rect(r.x+8,r.y+5,40,25),"N ↑",13,Color.white);return;}
            DrawRedZone(r);
            Circle(MapPoint(r,g.zoneCenter),g.zoneRadius/IslandWorld.WorldSize*r.width,Cyan,2);Circle(MapPoint(r,g.nextCenter),g.nextRadius/IslandWorld.WorldSize*r.width,Color.white,1);
            if(g.flight&&g.flight.clock<AirborneDeployment.FlightDuration){var f=g.flight;Vector2 start=MapPoint(r,new Vector2(f.routeStart.x,f.routeStart.z)),end=MapPoint(r,new Vector2(f.routeEnd.x,f.routeEnd.z));Line(start,end,Amber,2);Vector2 plane=MapPoint(r,new Vector2(f.aircraft.position.x,f.aircraft.position.z));Circle(plane,full?8:5,Amber,3,4);}
            foreach(var drop in g.drops){Vector2 v=MapPoint(r,new Vector2(drop.x,drop.z));ui.Icon(new Rect(v.x-7,v.y-7,14,14),"crate",Amber);if(full)Text(new Rect(v.x+10,v.y-12,100,23),"本波空投",12,Amber);}
            if(g.player){Vector2 p=MapPoint(r,new Vector2(g.player.transform.position.x,g.player.transform.position.z));Circle(p,full?6:4,Color.white,3,12);Vector2 dir=new Vector2(Mathf.Sin(g.player.yaw*Mathf.Deg2Rad),-Mathf.Cos(g.player.yaw*Mathf.Deg2Rad));Line(p,p+dir*15,Cyan,3);
             foreach(var a in g.actors)if(a&&!a.dead&&!a.isPlayer&&Time.time-a.lastHitTime<1.5f&&(a.transform.position-g.player.transform.position).sqrMagnitude<75*75){Vector2 e=MapPoint(r,new Vector2(a.transform.position.x,a.transform.position.z));Box(new Rect(e.x-2,e.y-2,4,4),new Color(1,.3f,.15f));}}
            Text(new Rect(r.x+8,r.y+5,40,25),"N ↑",13,Color.white);
            if(full){Text(new Rect(r.x+12,r.yMax-32,480,25),"每格 1 km · 黄块：可用载具 · J 上下车",14,Color.white);foreach(var v in RoverVehicle.All)if(v.Available){Vector2 pos=MapPoint(r,new Vector2(v.transform.position.x,v.transform.position.z));Box(new Rect(pos.x-3,pos.y-3,6,6),Amber);}}
            if(full){var labels=new System.Collections.Generic.List<Rect>();for(int i=0;i<g.world.districts.Length;i++){Vector2 p=MapPoint(r,g.world.districts[i]);float w=g.world.districtNames[i].Length*13+12;Rect label=new Rect(p.x-w*.5f,p.y+9,w,21);
                for(int attempt=0;attempt<12;attempt++){bool clear=true;foreach(var previous in labels)if(label.Overlaps(previous)){clear=false;break;}if(clear)break;label.y+=20;}
                if(label.y>p.y+30)Line(p,new Vector2(label.center.x,label.y),new Color(.8f,.85f,.7f,.7f));labels.Add(label);Text(label,g.world.districtNames[i],12,Color.white,TextAnchor.MiddleCenter,true);}}
            DrawWaypoint(r,full);
        }

    }
}
