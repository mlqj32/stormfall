using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Stormfall
{
    public partial class StormGame : MonoBehaviour
    {
        public static StormGame I;
        public MatchState state=MatchState.Menu;
        public MenuMapLoader MenuMaps{get;private set;}
        public IslandWorld world;public Camera cam;public PlayerAgent player;public Transform matchRoot;
        public readonly List<Combatant> actors=new List<Combatant>();public readonly List<LootPickup> loot=new List<LootPickup>();public readonly LootSearchIndex lootIndex=new LootSearchIndex();
        public const int MatchPopulation=100;
        public int difficulty=1,botCount=MatchPopulation-1,dropSite=1,mapIndex,phase,placement,totalKills;
        int commandMapOverride=-1;
        public string MapName=>IsArena?arena.MapTitle+" / "+arena.ModeName:mapIndex==1?"赤沙荒漠":mapIndex==2?"翡翠雨林":mapIndex==3?"霓港都市":"黎明海岛";
        public float elapsed,zoneClock,zoneRadius=3900,nextRadius=2800,sensitivity=2,volume=.7f;
        public int displayModeIndex=1,resolutionIndex=1;public bool displayVsync=true;public float CurrentFps{get;private set;}=90;
        public static readonly Vector2Int[] DisplayResolutions={new Vector2Int(1280,720),new Vector2Int(1600,900),new Vector2Int(1920,1080),new Vector2Int(2560,1440),new Vector2Int(0,0)};
        public string DisplayModeName=>displayModeIndex==0?"窗口模式":displayModeIndex==2?"独占全屏":"无边框全屏";
        public string ResolutionName=>resolutionIndex==4?"屏幕原生":DisplayResolutions[Mathf.Clamp(resolutionIndex,0,DisplayResolutions.Length-1)].x+" × "+DisplayResolutions[Mathf.Clamp(resolutionIndex,0,DisplayResolutions.Length-1)].y;
        public Vector2 zoneCenter,nextCenter;Vector2 phaseStartCenter;float phaseStartRadius;
        public int MatchSeed {get;private set;}
        static int matchSequence;
        public bool paused,automated,won; public AirborneDeployment flight;public RedZone redZone;
        public int NaturalAirdrops {get;private set;}
        public bool HasAirdrop=>drops.Count>0;public Vector3 LatestAirdrop=>HasAirdrop?drops[0]:Vector3.zero;
        public bool HasWaypoint{get;private set;}
        public Vector2 Waypoint{get;private set;}
        bool mapMouseCaptured;
        public bool TacticalMapOpen=>InMatch&&!paused&&(Input.GetKey(KeyCode.M)||(GetComponent<StormHUD>()?.surveyMap??false));
        public bool InventoryOpen=>InMatch&&!paused&&((GetComponent<StormHUD>()?.opticPickerOpen??false)||!IsArena&&(GetComponent<StormHUD>()?.inventoryOpen??false));
        public bool GameplayMouseBlocked=>NetworkSession.RemoteContext?false:TacticalMapOpen||InventoryOpen||mapMouseCaptured||(NetworkSession.I&&NetworkSession.I.Open);
        public float WaypointDistance=>HasWaypoint&&player?Vector2.Distance(Waypoint,new Vector2(player.transform.position.x,player.transform.position.z)):0;
        public void SetWaypoint(Vector2 point){Waypoint=new Vector2(Mathf.Clamp(point.x,-IslandWorld.HalfSize,IslandWorld.HalfSize),Mathf.Clamp(point.y,-IslandWorld.HalfSize,IslandWorld.HalfSize));HasWaypoint=true;}
        public void ClearWaypoint(){HasWaypoint=false;}
        public void UpdateMapMouseCapture(bool leftHeld,bool rightHeld)
        {if(TacticalMapOpen||InventoryOpen)mapMouseCaptured=true;else if(!leftHeld&&!rightHeld)mapMouseCaptured=false;}
        public void RefreshCursor()
        {bool free=automated||!InMatch||paused||TacticalMapOpen||InventoryOpen||(NetworkSession.I&&NetworkSession.I.Open);Cursor.lockState=free?CursorLockMode.None:CursorLockMode.Locked;Cursor.visible=free;Input.imeCompositionMode=free?IMECompositionMode.Auto:IMECompositionMode.Off;}
        public Vector3 damageDirection,threatDirection;
        public float threatTime;public bool threatIsFootstep;
        public string banner="",bannerSub="",toast="";public float bannerTime,toastTime;
        public readonly List<string> killfeed=new List<string>();
        public readonly List<Vector3> drops=new List<Vector3>();
        Transform stormWall;LineRenderer safeRing;float damageTick,lightningTime,lastDropPhase=-1,feedTimer,fpsClock;int fpsFrames;
        public int Alive {get{int n=0;foreach(var a in actors)if(a&&!a.dead)n++;return n;}}
        public bool InMatch {get{return state==MatchState.Playing||state==MatchState.Dropping;}}
        public bool Closing {get{return phase<6&&zoneClock>Rules.Holds[phase];}}
        public float ZoneTimeLeft {get{return phase>=6?0:Closing?Rules.Holds[phase]+Rules.Moves[phase]-zoneClock:Rules.Holds[phase]-zoneClock;}}
        public string CurrentDistrict
        {get{if(IsArena)return arena.MapTitle+" / "+(player&&player.team==0?"蓝队":"橙队");if(!player)return MapName+" / 荒野";float d=240;string n=MapName+" / 荒野";for(int i=0;i<world.districts.Length;i++){float v=Vector2.Distance(new Vector2(player.transform.position.x,player.transform.position.z),world.districts[i]);if(v<d){d=v;n=world.districtNames[i];}}return n;}}

        void Awake()
        {
            I=this;UltraRender.ApplyQuality();gameObject.AddComponent<NavigationBudget>();gameObject.AddComponent<LootVisuals>();
            sensitivity=PlayerPrefs.GetFloat("storm.sensitivity",2);volume=PlayerPrefs.GetFloat("storm.volume",.7f);AudioListener.volume=volume;
            displayModeIndex=Mathf.Clamp(PlayerPrefs.GetInt("storm.display.mode",1),0,2);resolutionIndex=Mathf.Clamp(PlayerPrefs.GetInt("storm.display.res.ultra",4),0,DisplayResolutions.Length-1);displayVsync=PlayerPrefs.GetInt("storm.display.vsync.ultra",0)==1;
            mapIndex=Mathf.Clamp(PlayerPrefs.GetInt("storm.map",0),0,3);
            var commandLine=Environment.GetCommandLineArgs();
            for(int i=0;i<commandLine.Length-1;i++)if(commandLine[i]=="-storm-map"&&int.TryParse(commandLine[i+1],out var requestedMap)){commandMapOverride=Mathf.Clamp(requestedMap,0,3);mapIndex=commandMapOverride;}
            automated=Array.Exists(commandLine,s=>s=="-storm-day-night-test"||s=="-storm-github-characters-test"||s=="-storm-medical-test"||s=="-storm-night-city-test"||s=="-storm-controls-test"||s=="-storm-loot-focus-test"||s=="-storm-menu-map-test"||s=="-storm-smoke"||s=="-storm-airborne-test"||s=="-storm-survival-test"||s=="-storm-movement-test"||s=="-storm-map-test"||s=="-storm-ultra-test"||s=="-storm-ai-test"||s=="-storm-ai-match-test"||s=="-storm-shadow-test"||s=="-storm-items-test"||s=="-storm-item-fx-test"||s=="-storm-clarity-test"||s=="-storm-visual-test"||s=="-storm-balance-test"||s=="-storm-arsenal-test"||s=="-storm-equipment-test"||s=="-storm-classic-test"||s=="-storm-optics-test"||s=="-storm-daylight-test"||s=="-storm-vehicle-test"||s=="-storm-tactics-test"||s=="-storm-world-arena-test"||s=="-storm-lifecycle-test"||s=="-storm-performance-test"||s=="-storm-arena-expansion-test"||s=="-storm-loot-visual-test"||s=="-storm-loot-integrity-test");
            bool explicitDisplay=Array.Exists(commandLine,s=>s=="-screen-width"||s=="-screen-height"||s=="-screen-fullscreen");
            if(!automated&&!explicitDisplay)ApplyDisplaySettings(displayModeIndex,resolutionIndex,displayVsync,false);else{QualitySettings.vSyncCount=displayVsync?1:0;Application.targetFrameRate=-1;}
            cam=new GameObject("Tactical camera").AddComponent<Camera>();cam.tag="MainCamera";cam.nearClipPlane=.035f;cam.farClipPlane=12000;cam.allowHDR=true;cam.depthTextureMode=DepthTextureMode.Depth|DepthTextureMode.MotionVectors;cam.backgroundColor=new Color(.08f,.12f,.16f);cam.clearFlags=CameraClearFlags.SolidColor;cam.gameObject.AddComponent<AudioListener>();
            gameObject.AddComponent<StormHUD>();
            // Existing automated match harnesses require a complete world on attach.
            // Interactive launches always yield a visible shell before loading assets.
            if(automated)InitializeLegacyMenu();else StartCoroutine(InitializeMenuGuarded());
            Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
        }
        public void StartMatch(bool instant=false,int seed=0)
        {
            if(NetworkSession.LeaveOnMenu)NetworkSession.I.Leave();
            if(!BootReady)return;
            HideMenuArenaPreview();
            if(selectedMode!=GameMode.BattleRoyale){if(MenuMaps)MenuMaps.Request(mapIndex);StartArena(seed);return;}
            if(MenuMaps&&MenuMaps.Loading)return;
            StopAllCoroutines();Time.timeScale=1;paused=false;botCount=MatchPopulation-1;cam.nearClipPlane=.035f;
            ClearWaypoint();mapMouseCaptured=false;var matchHud=GetComponent<StormHUD>();if(matchHud){matchHud.surveyMap=false;matchHud.inventoryOpen=false;matchHud.opticPickerOpen=false;}
            mapIndex=commandMapOverride>=0?commandMapOverride:Mathf.Clamp(PlayerPrefs.GetInt("storm.map",mapIndex),0,3);EnsureWorldVariant();
            nightVisionEnabled=false;cam.GetComponent<VisualPipeline>().ResetTemporal("match lighting");
            world.SetMenuPhysics(false);dropSite=mapIndex==1?12:mapIndex==2?17:1;
            if(matchRoot){matchRoot.gameObject.SetActive(false);Destroy(matchRoot.gameObject);}StormFX.I.ResetMatchEffects();actors.Clear();loot.Clear();lootIndex.Clear();drops.Clear();killfeed.Clear();ResetMatchPresentation();Navigator.Build(world);
            matchRoot=new GameObject("Current battle / runtime entities").transform;MatchSeed=seed==0?unchecked(Environment.TickCount+(++matchSequence)*7919):seed;Random.InitState(MatchSeed);
            state=MatchState.Dropping;ResetDayNight();world.ApplyLighting();won=false;phase=0;zoneClock=elapsed=damageTick=0;threatTime=0;zoneCenter=Vector2.zero;zoneRadius=Rules.Radii[0];lastDropPhase=-1;NaturalAirdrops=0;PreparePhase();bannerTime=toastTime=0;
            redZone=matchRoot.gameObject.AddComponent<RedZone>();redZone.Initialize(this,MatchSeed);
            Vector2 dc=world.districts[dropSite];Vector3 spawn=IslandLayout.Deployments[dropSite]+Vector3.up*.25f;
            if(!NetworkSession.CreateBattleRoster(this))
            {
            var go=new GameObject("Player");go.transform.SetParent(matchRoot);go.transform.position=Vector3.zero;player=go.AddComponent<PlayerAgent>();player.Setup(true,PlayerProfile.Name);player.yaw=0;player.pitch=8;actors.Add(player);
            for(int i=0;i<botCount;i++)
            {
                var obj=new GameObject("Operator");obj.transform.SetParent(matchRoot);obj.transform.position=Vector3.zero;var bot=obj.AddComponent<BotAgent>();bot.Setup(false,BotName(i));bot.armor=0;actors.Add(bot);
            }
            }
            world.vehicleSpawns.Clear();
            foreach(var site in VehicleDistribution.Build(world,MatchSeed)){world.vehicleSpawns.Add(site.position);RoverVehicle.Spawn(site.position,matchRoot).transform.rotation=site.rotation;}
            world.UpdateSectors(spawn,true);
            LootDistribution.EnsureDistrictSupplies(world);
            RuralSupplies.Ensure(world);
            var allocation=LootDistribution.Build(world.lootAnchors,MatchSeed);
            for(int item=0;item<world.lootAnchors.Count;item++)
            {
                var anchor=world.lootAnchors[item];var pickup=SpawnLoot(anchor.position,allocation[item]);
                pickup.environmental=true;pickup.anchor=anchor;pickup.transform.rotation=anchor.rotation;
            }
            foreach(var supply in LootDistribution.AdditionalOptics(world.lootAnchors,MatchSeed))
            {
                var pickup=SpawnLoot(supply.anchor.position,supply.kind);pickup.environmental=true;pickup.anchor=supply.anchor;pickup.transform.rotation=supply.anchor.rotation;
            }
            foreach(var anchor in LootDistribution.AdditionalMedical(world.lootAnchors,MatchSeed))
            {
                var pickup=SpawnLoot(anchor.position,LootKind.Medkit);pickup.environmental=true;pickup.anchor=anchor;pickup.transform.rotation=anchor.rotation;
            }
            foreach(var anchor in LootDistribution.AdditionalMedical(world.lootAnchors,MatchSeed,true))
            {
                var pickup=SpawnLoot(anchor.position,LootKind.Bandage);pickup.environmental=true;pickup.anchor=anchor;pickup.transform.rotation=anchor.rotation;
            }
            SpawnNightSupplies();
            flight=new GameObject("100 participant airborne deployment").AddComponent<AirborneDeployment>();flight.transform.SetParent(matchRoot,false);flight.Initialize();
            Cursor.lockState=automated?CursorLockMode.None:CursorLockMode.Locked;Cursor.visible=automated;
            Announce("出生岛集合", "WASD 漫游 · 双击 W 奔跑 · Space 跳跃 · 10 秒后登机");
        }
        public void SelectBattleMap(int index)
        {if(state==MatchState.Menu){commandMapOverride=-1;MenuMaps.Request(index);}}
        void EnsureWorldVariant()
        {
            if(world&&world.MapVariant==mapIndex)return;
            if(world){world.gameObject.SetActive(false);Destroy(world.gameObject);}
            IslandLayout.SelectVariant(mapIndex);
            world=new GameObject("STORMFALL / "+MapName+" / procedural world").AddComponent<IslandWorld>();
            world.Generate();world.gameObject.AddComponent<NearGroundCover>();Navigator.Build(world);
            var hud=GetComponent<StormHUD>();if(hud)hud.RefreshMap();
        }
        public void ReturnToMenu()
        {if(NetworkSession.LeaveOnMenu){NetworkSession.I.Leave();return;}StopAllCoroutines();world.SetArenaRendering(false);world.SetMenuPhysics(true);paused=false;Time.timeScale=1;state=MatchState.Menu;nightVisionEnabled=false;world.ApplyLighting();cam.GetComponent<VisualPipeline>().ResetTemporal("daylight menu");ClearWaypoint();mapMouseCaptured=false;GetComponent<StormHUD>().surveyMap=false;GetComponent<StormHUD>().inventoryOpen=false;GetComponent<StormHUD>().opticPickerOpen=false;if(matchRoot){matchRoot.gameObject.SetActive(false);Destroy(matchRoot.gameObject);}StormFX.I.ResetMatchEffects();actors.Clear();loot.Clear();lootIndex.Clear();player=null;arena=null;drops.Clear();Cursor.lockState=CursorLockMode.None;Cursor.visible=true;}
        public void TrackFrameRate(){fpsClock+=Time.unscaledDeltaTime;fpsFrames++;if(fpsClock>=.5f){CurrentFps=fpsFrames/fpsClock;fpsClock=0;fpsFrames=0;}}
        void Update()
        {
            if(!automated&&InMatch&&!paused)
            {
                var hud=GetComponent<StormHUD>();
                if(Input.GetKeyDown(KeyCode.O)){hud.opticPickerOpen=!hud.opticPickerOpen;hud.inventoryOpen=false;}
                if(Input.GetKeyDown(KeyCode.Tab)){if(hud.opticPickerOpen)hud.opticPickerOpen=false;else if(!IsArena)hud.inventoryOpen=!hud.inventoryOpen;}
            }
            UpdateMapMouseCapture(Input.GetMouseButton(0),Input.GetMouseButton(1));RefreshCursor();
            TrackFrameRate();
            if(!automated&&Input.GetKeyDown(KeyCode.Escape)&&InMatch){if(InventoryOpen){var hud=GetComponent<StormHUD>();hud.inventoryOpen=hud.opticPickerOpen=false;}else SetPaused(!paused);}
            if(!automated&&(Input.GetKeyDown(KeyCode.F11)||(Input.GetKey(KeyCode.LeftAlt)&&Input.GetKeyDown(KeyCode.Return))))ToggleFullscreen();
            if(!BootReady)return;
            if(state==MatchState.Menu){TickMenuArenaPreview();PositionMenuCamera();stormWall.gameObject.SetActive(false);safeRing.enabled=false;return;}
            if(!InMatch||paused)return;
            if(NetworkSession.Waiting||NetworkSession.Replica)return;
            float dt=Time.deltaTime;elapsed+=dt;TickDayNight(dt);threatTime=Mathf.Max(0,threatTime-dt);bannerTime=Mathf.Max(0,bannerTime-dt);toastTime=Mathf.Max(0,toastTime-dt);
            TickKillfeed();
            if(IsArena){arena.Tick();return;}if(!flight||flight.clock>=AirborneDeployment.FlightDuration)TickZone(dt);UpdateStorm();redZone.Tick(dt);
            damageTick+=dt;if(damageTick>=1){damageTick-=1;var copy=actors.ToArray();foreach(var a in copy)if(a&&!a.dead&&a.deployment==DeploymentStage.Landed&&!Rules.Inside(a.transform.position,zoneCenter,zoneRadius))a.Damage(Rules.ZoneDamage(phase),null,false,true);}
            TickNaturalAirdrops();
            if(NetworkSession.Active)NetworkSession.TeamVictory(this);
            else if(Alive==1&&player&&!player.dead)Finish(true);
        }
        public void PositionMenuCamera()
        {if(!world||!cam)return;cam.nearClipPlane=2;if(PositionArenaMenuCamera())return;float t=Time.unscaledTime*.025f;Vector2 c=world.districts[0];cam.transform.position=IslandWorld.Ground(c.x+Mathf.Sin(t)*170,c.y-185+Mathf.Cos(t)*20,85);cam.transform.LookAt(IslandWorld.Ground(c.x,c.y,8));cam.fieldOfView=63;}
        public void TickNaturalAirdrops()
        {if(InMatch&&!paused&&!IsArena&&Closing&&phase<5&&lastDropPhase<phase){lastDropPhase=phase;NaturalAirdrops++;DropSupplies();}}
        public void ApplyDisplaySettings(int mode,int resolution,bool vsync,bool save=true)
        {
            displayModeIndex=Mathf.Clamp(mode,0,2);resolutionIndex=Mathf.Clamp(resolution,0,DisplayResolutions.Length-1);displayVsync=vsync;
            QualitySettings.vSyncCount=displayVsync?1:0;Application.targetFrameRate=-1;
#if !UNITY_WEBGL || UNITY_EDITOR
            if(!automated){Vector2Int size=resolutionIndex==4?new Vector2Int(Screen.currentResolution.width,Screen.currentResolution.height):DisplayResolutions[resolutionIndex];FullScreenMode full=displayModeIndex==0?FullScreenMode.Windowed:displayModeIndex==2?FullScreenMode.ExclusiveFullScreen:FullScreenMode.FullScreenWindow;Screen.SetResolution(size.x,size.y,full);}
#else
            // The browser owns canvas size and fullscreen; desktop display modes
            // must not race its resize handler or request fullscreen during startup.
            QualitySettings.vSyncCount=0;Application.targetFrameRate=Mathf.RoundToInt(PlayerPrefs.GetFloat("toy.render.fpsTarget",120f));
#endif
            if(save){PlayerPrefs.SetInt("storm.display.mode",displayModeIndex);PlayerPrefs.SetInt("storm.display.res.ultra",resolutionIndex);PlayerPrefs.SetInt("storm.display.vsync.ultra",displayVsync?1:0);PlayerPrefs.Save();}
        }
        public void ToggleFullscreen()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            StormToyFullscreen();
#else
            ApplyDisplaySettings(displayModeIndex==0?1:0,resolutionIndex,displayVsync,true);
#endif
        }
#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void StormToyFullscreen();
#endif
        public void SetPaused(bool value)
        {if(NetworkSession.Active){NetworkSession.I.Open=value;RefreshCursor();return;}paused=value;Time.timeScale=value?0:1;RefreshCursor();}
        SafetyZonePlan safetyZonePlan;
        void PreparePhase()
        {
            if(phase>=6){zoneRadius=0;nextRadius=0;nextCenter=zoneCenter;return;}
            phaseStartRadius=Rules.Radii[phase];phaseStartCenter=zoneCenter;nextRadius=Rules.Radii[phase+1];
            if(safetyZonePlan==null||safetyZonePlan.seed!=MatchSeed||safetyZonePlan.map!=mapIndex)
                safetyZonePlan=SafetyZonePlan.Build(MatchSeed,mapIndex,p=>IslandWorld.Height(p.x,p.y)>8&&!world.Blocked(IslandWorld.Ground(p.x,p.y),3));
            nextCenter=safetyZonePlan.centers[phase+1];
        }
        public void TickZone(float dt)
        {
            if(phase>=6)return;bool wasClosing=Closing;zoneClock+=dt;
            while(phase<6&&zoneClock>=Rules.Holds[phase]+Rules.Moves[phase])
            {zoneClock-=Rules.Holds[phase]+Rules.Moves[phase];zoneCenter=nextCenter;zoneRadius=nextRadius;phase++;PreparePhase();Announce(phase>=5?"最终决战":"安全区已更新","白圈内是下一安全区 · 提前转移");}
            if(phase<6){float t=Mathf.Clamp01((zoneClock-Rules.Holds[phase])/Rules.Moves[phase]);zoneRadius=Mathf.Lerp(phaseStartRadius,nextRadius,t);zoneCenter=Vector2.Lerp(phaseStartCenter,nextCenter,t);if(!wasClosing&&Closing)Announce("风暴正在逼近","离开蓝色风暴 · 向安全区移动");}
        }
        public LootPickup SpawnLoot(Vector3 p,LootKind kind)
        {if(kind==LootKind.Upgrade&&difficulty!=0)kind=LootKind.Shield;var go=new GameObject(Rules.LootName(kind));go.transform.SetParent(matchRoot);go.transform.position=p;var l=go.AddComponent<LootPickup>();l.Setup(kind);loot.Add(l);lootIndex.Invalidate();NetworkSession.RegisterLoot(l);return l;}
        public void OnEliminated(Combatant victim,Combatant source,bool headshot,string cause=null)
        {
            if(!InMatch)return;if(IsArena){arena.Eliminated(victim,source,headshot,cause);return;}if(source&&source!=victim){source.kills++;if(source.isPlayer)totalKills++;}
            RecordElimination(victim,source,headshot,cause);
            victim.DropEquipment();
            if(!victim.isPlayer){var bot=victim as BotAgent;if(bot&&bot.HasWeapon){Vector3 p=victim.transform.position+Vector3.up*.12f;var weapon=Weapon.All[bot.weaponType];var dropped=SpawnLoot(p,weapon.loot);dropped.rounds=bot.MagazineAmmo;dropped.reserveRounds=0;if(bot.reserve>0){var ammo=SpawnLoot(p,Weapon.AmmoLoot(weapon.ammunition));ammo.ammoCount=bot.reserve;}bot.reserve=0;}}
            else {placement=Alive+1;if(!NetworkSession.HandleElimination(victim))Finish(false);}
        }
        public void Finish(bool victory)
        {
            if(!InMatch)return;state=MatchState.Finished;won=victory;BeginResultPresentation();if(victory)placement=1;paused=false;Time.timeScale=1;Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
            if(!automated&&!IsArena){PlayerPrefs.SetInt("storm.live.matches",PlayerPrefs.GetInt("storm.live.matches",0)+1);PlayerPrefs.SetInt("storm.live.kills",PlayerPrefs.GetInt("storm.live.kills",0)+(player?player.kills:0));if(victory)PlayerPrefs.SetInt("storm.live.wins",PlayerPrefs.GetInt("storm.live.wins",0)+1);PlayerPrefs.Save();}
            // Outcome effects are drawn by the result UI without leaving combat particles alive.
        }
        public void Blast(Vector3 p,float radius,float damage,Combatant owner,string cause="破片手雷",bool solidCover=false)
        {
            if(!InMatch||paused)return;StormFX.I.Explosion(p,radius/11);foreach(var vehicle in RoverVehicle.All){float d=Vector3.Distance(vehicle.transform.position,p);if(d<radius)vehicle.Damage(damage*RoverVehicle.ExplosiveDamageMultiplier*Mathf.Lerp(1,.1f,d/radius)*ExplosionCover(p,vehicle.transform.position+Vector3.up,vehicle,solidCover),owner);}
            foreach(var a in actors)
            {if(!a||a.dead||!a.gameObject.activeInHierarchy||a.deployment!=DeploymentStage.Landed)continue;float d=Vector3.Distance(a.Eye,p);if(d>radius)continue;
             float amount=damage*Mathf.Lerp(1,.1f,d/radius)*ExplosionCover(p,a.Eye,null,solidCover);if(a==owner)amount*=.65f;float before=a.health+a.armor;a.Damage(amount,owner,false,false,cause);
             if(owner is PlayerAgent shooter&&a!=owner){shooter.damageDealt+=Mathf.Max(0,before-a.health-a.armor);shooter.hitMarker=1;}}
        }
        static float ExplosionCover(Vector3 origin,Vector3 target,RoverVehicle targetVehicle=null,bool solidCover=false)
        {
            Vector3 start=origin+Vector3.up*.15f,to=target-start;if(to.sqrMagnitude<.001f)return 1;
            foreach(var hit in Physics.RaycastAll(start,to.normalized,to.magnitude,~0,QueryTriggerInteraction.Ignore))
                if(!hit.collider.GetComponentInParent<Combatant>()&&!hit.collider.GetComponent<Grenade>()&&(!targetVehicle||hit.collider.GetComponentInParent<RoverVehicle>()!=targetVehicle))return solidCover?0:.18f;
            return 1;
        }
        public static Vector3 BombSurface(Vector3 point)
        {
            float nearest=260;Vector3 result=IslandWorld.Ground(point.x,point.z,.4f);
            foreach(var hit in Physics.RaycastAll(point+Vector3.up*130,Vector3.down,260,~0,QueryTriggerInteraction.Ignore))
                if(!hit.collider.GetComponentInParent<Combatant>()&&!hit.collider.GetComponent<Grenade>()&&hit.distance<nearest){nearest=hit.distance;result=hit.point+Vector3.up*.15f;}
            return result;
        }
        public void DropSupplies(){StartCoroutine(Airdrop());}
        IEnumerator Airdrop()
        {
            Vector3 p=world.SafePoint(nextCenter,Mathf.Max(8,nextRadius*.6f));drops.Clear();drops.Add(p);Announce("新一波空投抵达","地图已标出本波位置 · 落地后持续冒红烟");
            var crate=Combatant.MeshPart("Descending airdrop",PrimitiveType.Cube,p+Vector3.up*65,new Vector3(2,1.8f,2),world.metal,matchRoot);
            var canopy=Combatant.MeshPart("Airdrop canopy",PrimitiveType.Sphere,new Vector3(0,7,0),new Vector3(5,.8f,5),world.gold,crate);
            float t=0;while(t<9&&InMatch){t+=Time.deltaTime;crate.position=Vector3.Lerp(p+Vector3.up*65,p+Vector3.up,t/9);yield return null;}
            if(!InMatch)yield break;Destroy(canopy.gameObject);crate.gameObject.AddComponent<AirdropSmoke>();StormFX.I.Burst(p,new Color(.55f,.48f,.38f,.5f),45,5,2,2,true);
            var rare=Weapon.All[Weapon.SelectAirdrop(UnityEngine.Random.value)];SpawnLoot(p+new Vector3(2,.7f,0),rare.loot);SpawnLoot(p+new Vector3(2,.7f,1),Weapon.AmmoLoot(rare.ammunition));SpawnLoot(p+new Vector3(-2,.7f,0),LootKind.Upgrade);SpawnLoot(p+new Vector3(0,.7f,2),LootKind.Medkit);SpawnLoot(p+new Vector3(0,.7f,-2),LootKind.Shield);
        }
        void CreateStorm()
        {
            var go=new GameObject("Electromagnetic storm wall");stormWall=go.transform;var mesh=new Mesh();var v=new Vector3[258];var uv=new Vector2[258];var tri=new int[128*6];
            for(int i=0;i<=128;i++){float a=i/128f*Mathf.PI*2;v[i*2]=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));v[i*2+1]=v[i*2]+Vector3.up*600;uv[i*2]=new Vector2(i/128f,0);uv[i*2+1]=new Vector2(i/128f,1);if(i<128){int k=i*6,n=i*2;tri[k]=n;tri[k+1]=n+1;tri[k+2]=n+2;tri[k+3]=n+1;tri[k+4]=n+3;tri[k+5]=n+2;}}
            mesh.vertices=v;mesh.uv=uv;mesh.triangles=tri;mesh.RecalculateNormals();go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=new Material(Shader.Find("Stormfall/Storm"));
            safeRing=new GameObject("Next safe zone boundary").AddComponent<LineRenderer>();safeRing.sharedMaterial=StormFX.I.additive;safeRing.positionCount=129;safeRing.widthMultiplier=.18f;safeRing.startColor=new Color(.7f,1,1,.75f);safeRing.endColor=safeRing.startColor;
        }
        void UpdateStorm()
        {
            stormWall.gameObject.SetActive(true);stormWall.position=new Vector3(zoneCenter.x,0,zoneCenter.y);stormWall.localScale=new Vector3(Mathf.Max(.1f,zoneRadius),1,Mathf.Max(.1f,zoneRadius));safeRing.enabled=false;

            lightningTime-=Time.deltaTime;if(lightningTime<=0){lightningTime=Random.Range(1.5f,3.5f);float a=Random.value*Mathf.PI*2;Vector3 p=IslandWorld.Ground(zoneCenter.x+Mathf.Cos(a)*zoneRadius,zoneCenter.y+Mathf.Sin(a)*zoneRadius,1);StormFX.I.Lightning(p+Vector3.up*95,p);}
        }
        public void Announce(string title,string sub){banner=title;bannerSub=sub;bannerTime=4.5f;}
        public void Toast(string text){toast=text;toastTime=3;}
        public void RegisterThreat(Vector3 source,bool footstep)
        {
            if(!player||player.dead||player.deployment!=DeploymentStage.Landed)return;
            Vector3 d=source-player.Eye;float distance=d.magnitude;float maxDistance=footstep?42:180;float maxVertical=footstep?12:35;
            if(distance<.01f||distance>maxDistance||Mathf.Abs(d.y)>maxVertical)return;
            d.y=0;if(d.sqrMagnitude<.01f)return;
            threatDirection=d.normalized;threatIsFootstep=footstep;threatTime=Mathf.Max(threatTime,footstep ? .95f : 1.35f);
        }
        string BotName(int i)=>PlayerProfile.BotName(i,MatchSeed);
        void OnApplicationQuit(){Time.timeScale=1;Cursor.lockState=CursorLockMode.None;}
    }
}
