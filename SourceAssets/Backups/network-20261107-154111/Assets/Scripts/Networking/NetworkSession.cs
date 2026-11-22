using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Stormfall
{
    public sealed class NetworkIdentity : MonoBehaviour { public int id; }
    [DefaultExecutionOrder(-200)]
    public sealed partial class NetworkSession : MonoBehaviour
    {
        public static NetworkSession I{get;private set;}
        public static bool Active=>I&&I.MatchActive;
        public static bool Replica=>Active&&!I.IsHost;
        public static bool RemoteContext=>Active&&I.context&&I.context!=I.localPlayer;
        public static bool Waiting=>Active&&!I.Running;
        public static bool LeaveOnMenu=>Active&&!I.preparing;
        public bool Running{get;private set;}
        public static MatchInputFrame InputFrame=>I?I.currentFrame:null;
        public bool MatchActive{get;private set;}
        public bool IsHost=>Room!=null&&Room.host==UserId;
        public bool IsDuel=>Room!=null&&(Room.rule=="duel"||Room.rule=="doubles");
        public string UserId{get;private set;}="";
        public LobbyPacket Room{get;private set;}
        public LobbyPacket Listing{get;private set;}=new LobbyPacket();
        public string Status="未连接",ServerUrl="ws://127.0.0.1:8787/ws";
        public bool Open;public LobbyPacket Invitation;
        public LobbyTransport Transport{get;private set;}
        readonly Dictionary<int,Combatant> entities=new Dictionary<int,Combatant>();
        readonly Dictionary<int,MatchInputFrame> inputs=new Dictionary<int,MatchInputFrame>();
        readonly Dictionary<int,float> inputTime=new Dictionary<int,float>();
        readonly Dictionary<int,Camera> cameras=new Dictionary<int,Camera>();
        readonly Dictionary<int,LootPickup> loot=new Dictionary<int,LootPickup>();
        readonly Dictionary<int,bool> lootAvailability=new Dictionary<int,bool>();
        readonly HashSet<int> newLoot=new HashSet<int>();
        readonly HashSet<LootPickup> registeredLoot=new HashSet<LootPickup>();
        PlayerAgent context;MatchInputFrame currentFrame,pendingInput;
        PlayerAgent localPlayer;Camera localCamera;int tick,inputSequence,lastWorld,lootSequence,winnerTeam=-1;float sendClock;bool preparing;
        public int LocalSlot=>Room?.members?.FirstOrDefault(m=>m.id==UserId)?.slot??0;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach(){if(!I&&StormGame.I){var go=new GameObject("Stormfall Online");go.AddComponent<NetworkSession>();}}
        public static bool IsNetworkTest=>Array.Exists(Environment.GetCommandLineArgs(),a=>a=="-network-test");
        void Awake(){I=this;Transport=gameObject.AddComponent<LobbyTransport>();ServerUrl=Transport.DefaultServer();}
        public void Connect(){if(string.IsNullOrWhiteSpace(ServerUrl)){Status="在线服务暂未启用，仍可游玩单机模式";return;}Status="连接中…";Transport.Connect(ServerUrl);}
        public void Send(string type,string target=null,string code=null,string rule=null,bool ready=false)
        {Transport.Send(new LobbyPacket{type=type,target=target,code=code,rule=rule,ready=ready,map=StormGame.I.mapIndex});}
        public void Leave(){if(Transport.Connected)Send("leave");EndMatch("已离开房间");Room=null;}
        void EndMatch(string note)
        {
            MatchActive=false;Running=false;preparing=false;Status=note;currentFrame=null;context=null;
            foreach(var camera in cameras.Values)if(camera)Destroy(camera.gameObject);cameras.Clear();entities.Clear();inputs.Clear();inputTime.Clear();loot.Clear();lootAvailability.Clear();newLoot.Clear();registeredLoot.Clear();
            var game=StormGame.I;if(game&&game.InMatch||game&&game.state==MatchState.Finished)game.ReturnToMenu();Open=true;
        }
        void Update()
        {
            foreach(var frame in inputs.Values){frame.down=frame.mouseDown=0;frame.scroll=0;}
            int messages=0;
            while(messages++<128&&Transport.Incoming.TryDequeue(out var json))
            {
                try{Receive(JsonUtility.FromJson<LobbyPacket>(json));}catch(Exception e){Debug.LogError("联机消息处理失败: "+e.GetType().Name);}
            }
            if(!Active||!Running||preparing||!StormGame.I.player)return;
            foreach(var pair in inputs)if(Time.unscaledTime-inputTime[pair.Key]>.4f){pair.Value.x=pair.Value.y=0;pair.Value.held=pair.Value.mouse=pair.Value.down=pair.Value.mouseDown=0;}
            if(!IsHost)
            {
                var frame=NetworkInput.Capture(StormGame.I.player,++inputSequence,Open||StormGame.I.GameplayMouseBlocked);
                if(pendingInput!=null){frame.down|=pendingInput.down;frame.mouseDown|=pendingInput.mouseDown;frame.scroll+=pendingInput.scroll;}pendingInput=frame;
            }
        }
        void LateUpdate()
        {
            if(!Active||!Running||preparing||!localPlayer)return;
            sendClock+=Time.unscaledDeltaTime;
            if(sendClock>=1f/15){sendClock=0;if(IsHost)SendWorld();else if(pendingInput!=null){Transport.Send(new LobbyPacket{type="input",data=JsonUtility.ToJson(pendingInput)});pendingInput=null;}}
        }
        void Receive(LobbyPacket packet)
        {
            switch(packet.type)
            {
                case "connected":
                    Transport.Send(new LobbyPacket{type="hello",id=IsNetworkTest?"":PlayerPrefs.GetString("storm.net.id",""),token=IsNetworkTest?"":PlayerPrefs.GetString("storm.net.token",""),model=StormGame.I.PlayerCharacterIndex});Status="正在进入大厅…";break;
                case "identity":if(!IsNetworkTest){PlayerPrefs.SetString("storm.net.id",packet.id);PlayerPrefs.SetString("storm.net.token",packet.token);PlayerPrefs.Save();}UserId=packet.id;break;
                case "ack":if(packet.ok){if(!string.IsNullOrEmpty(packet.id))UserId=packet.id;}else Status=packet.note;break;
                case "lobby":Listing=packet;Status="已连接 · 在线 "+(packet.users?.Length??0)+" 人";break;
                case "room":Room=packet;break;
                case "invite":Invitation=packet;Open=true;break;
                case "profile":Transport.Send(new LobbyPacket{type="profile",name=packet.name});break;
                case "start":Room=packet;if(!preparing)StartCoroutine(Begin(packet));break;
                case "begin":Running=true;Status="联机对局中";break;
                case "input":if(IsHost)ReceiveInput(packet);break;
                case "action":if(IsHost)ReceiveAction(packet);break;
                case "world":if(Replica&&!preparing&&packet.seq>lastWorld){ApplyWorld(JsonUtility.FromJson<NetworkWorldState>(packet.data));lastWorld=packet.seq;}break;
                case "ended":EndMatch(packet.note);Room=null;break;
                case "disconnected":if(MatchActive)EndMatch("连接中断，对局已结束");Room=null;Status="已断开连接";break;
                case "error":Status=packet.note;break;
            }
        }
        IEnumerator Begin(LobbyPacket packet)
        {
            preparing=true;Status="正在准备原地图…";Open=false;
            var game=StormGame.I;
            while(!game.BootReady&&!game.BootFailed)yield return null;
            if(game.BootFailed){preparing=false;Leave();yield break;}
            game.SelectBattleMap(packet.map);
            while(game.MenuMaps.Loading)yield return null;
            game.arenaMap=packet.map;game.selectedMode=IsDuel?GameMode.TeamArena:GameMode.BattleRoyale;
            entities.Clear();inputs.Clear();loot.Clear();lootAvailability.Clear();newLoot.Clear();registeredLoot.Clear();lootSequence=0;lastWorld=0;tick=0;Running=false;
            winnerTeam=-1;MatchActive=true;
            game.StartMatch(false,packet.seed);
            localPlayer=game.player;localCamera=game.cam;
            foreach(var item in game.loot)RegisterLoot(item,false);
            if(Replica)foreach(var actor in game.actors)if(actor is BotAgent bot)bot.enabled=false;
            preparing=false;Status="等待其他玩家加载…";Send("loaded");
        }
        public static bool CreateBattleRoster(StormGame game)
        {
            if(!Active)return false;
            for(int index=0;index<StormGame.MatchPopulation;index++)
            {
                var go=new GameObject("Network participant "+index);go.transform.SetParent(game.matchRoot,false);
                var actor=I.CreateActor(go,index);actor.armor=0;game.actors.Add(actor);
            }
            return true;
        }
        Combatant CreateActor(GameObject go,int index)
        {
            var game=StormGame.I;var member=Room.members.FirstOrDefault(m=>m.slot==index);
            Combatant actor;
            if(member!=null)
            {
                var player=go.AddComponent<PlayerAgent>();actor=player;player.modelIndexOverride=member.model;
                Camera previous=game.cam;
                if(index!=LocalSlot){if(cameras.TryGetValue(index,out var oldCamera)&&oldCamera)Destroy(oldCamera.gameObject);var camera=new GameObject("Remote aim camera "+index).AddComponent<Camera>();camera.enabled=false;cameras[index]=camera;game.cam=camera;}
                try{player.Setup(true,member.name);}finally{game.cam=previous;}
                inputs[index]=new MatchInputFrame();inputTime[index]=Time.unscaledTime;
                if(index==LocalSlot){game.player=player;localPlayer=player;localCamera=previous;}else player.PresentNetworkRemote();
            }
            else {var bot=go.AddComponent<BotAgent>();bot.modelIndexOverride=CharacterRoster.BotIndex(index,game.MatchSeed);bot.Setup(false,PlayerProfile.BotName(index,game.MatchSeed));actor=bot;}
            actor.team=index/Room.teamSize;var identity=go.AddComponent<NetworkIdentity>();identity.id=index;entities[index]=actor;return actor;
        }
        public static Combatant CreateArenaActor(GameObject go,int index,string name)
        {return Active?I.CreateActor(go,index):null;}
        public static int ArenaTeamSize=>Active&&I.IsDuel?I.Room.members.Length/2:5;
        public static bool IsLocal(Combatant actor)=>!Active||actor==I.localPlayer;
        public static bool ShouldSimulate(PlayerAgent player)=>!Replica||player==I.localPlayer;
        public static int EntityId(Combatant actor){var identity=actor?actor.GetComponent<NetworkIdentity>():null;return identity?identity.id:-1;}
        public static ActorContext Scope(PlayerAgent player)=>new ActorContext(player);
        public static Camera AimCamera(PlayerAgent player)
        {if(Active&&player&&player!=I.localPlayer&&I.cameras.TryGetValue(EntityId(player),out var camera))return camera;return StormGame.I.cam;}
        public struct ActorContext : IDisposable
        {
            readonly bool enabled;readonly PlayerAgent previous,oldContext;readonly Camera camera;readonly bool automated;readonly MatchInputFrame frame;
            public ActorContext(PlayerAgent player)
            {
                enabled=Active&&player;previous=oldContext=null;camera=null;automated=false;frame=null;if(!enabled)return;
                var game=StormGame.I;previous=game.player;camera=game.cam;automated=game.automated;oldContext=I.context;frame=I.currentFrame;
                I.context=player;int index=EntityId(player);bool remote=player!=I.localPlayer;
                I.currentFrame=remote&&I.inputs.TryGetValue(index,out var input)?input:null;
                if(remote&&I.cameras.TryGetValue(index,out var remoteCamera)){game.cam=remoteCamera;game.automated=false;}
                game.player=player;
            }
            public void Dispose(){if(!enabled||!I)return;var game=StormGame.I;game.player=previous;game.cam=camera;game.automated=automated;I.context=oldContext;I.currentFrame=frame;}
        }
        void ReceiveInput(LobbyPacket packet)
        {
            var member=Room.members.FirstOrDefault(m=>m.id==packet.id);if(member==null||member.id==UserId)return;
            var frame=JsonUtility.FromJson<MatchInputFrame>(packet.data);if(frame==null||!Finite(frame.x)||!Finite(frame.y)||!Finite(frame.yaw)||!Finite(frame.pitch))return;
            if(inputs.TryGetValue(member.slot,out var previous)){if(frame.seq<=previous.seq)return;frame.down|=previous.down;frame.mouseDown|=previous.mouseDown;}
            frame.x=Mathf.Clamp(frame.x,-1,1);frame.y=Mathf.Clamp(frame.y,-1,1);frame.yaw=Mathf.Repeat(frame.yaw,360);frame.pitch=Mathf.Clamp(frame.pitch,-82,82);frame.scroll=Mathf.Clamp(frame.scroll,-3,3);
            inputs[member.slot]=frame;inputTime[member.slot]=Time.unscaledTime;
            if(entities.TryGetValue(member.slot,out var actor)&&actor is PlayerAgent player){player.yaw=frame.yaw;player.pitch=frame.pitch;player.thirdPerson=frame.thirdPerson;}
        }
        static bool Finite(float value)=>!float.IsNaN(value)&&!float.IsInfinity(value);
        public static void RegisterLoot(LootPickup item,bool dynamic=true)
        {
            if(!Active||!item||(dynamic&&(I.preparing||Replica))||!I.registeredLoot.Add(item))return;
            int id=I.lootSequence++;I.loot[id]=item;I.lootAvailability[id]=true;if(dynamic&&!I.preparing)I.newLoot.Add(id);
        }
        void SendWorld()
        {
            var game=StormGame.I;var actorStates=new List<NetworkActorState>();
            foreach(var pair in entities)
            {
                var actor=pair.Value;if(!actor)continue;Vector3 p=actor.transform.position,v=actor.velocity;var player=actor as PlayerAgent;
                actorStates.Add(new NetworkActorState{id=pair.Key,model=actor.FemaleModelIndex,team=actor.team,stage=(int)actor.deployment,kills=actor.kills,x=p.x,y=p.y,z=p.z,yaw=player?player.yaw:actor.transform.eulerAngles.y,pitch=player?player.pitch:0,vx=v.x,vy=v.y,vz=v.z,health=actor.health,armor=actor.armor,dead=actor.dead,active=actor.gameObject.activeSelf,crouching=player&&player.crouching,prone=player&&player.prone,aiming=player&&player.aiming,weapon=player?player.HasWeapon?player.weaponIndex:-1:actor is BotAgent bot&&bot.HasWeapon?bot.weaponType:-1,inventory=player?player.CaptureNetworkInventory():null});
            }
            var changes=new List<NetworkLootState>();
            foreach(var pair in loot)
            {
                var item=pair.Value;bool available=item&&!item.taken&&item.available;
                if(lootAvailability[pair.Key]==available&&!newLoot.Contains(pair.Key))continue;
                lootAvailability[pair.Key]=available;Vector3 p=item?item.transform.position:Vector3.zero;
                changes.Add(new NetworkLootState{id=pair.Key,available=available,kind=item?(int)item.kind:0,x=p.x,y=p.y,z=p.z,rounds=item?item.rounds:0,reserve=item?item.reserveRounds:0,quantity=item?item.quantity:0,ammo=item?item.ammoCount:0,optic=item?(int)item.attachedOptic:0,durability=item?item.durability:0});
            }
            newLoot.Clear();
            var vehicles=new List<NetworkVehicleState>();
            for(int i=0;i<RoverVehicle.All.Count;i++){var car=RoverVehicle.All[i];var p=car.transform.position;var r=car.transform.eulerAngles;vehicles.Add(new NetworkVehicleState{id=i,driver=EntityId(car.driver? (Combatant)car.driver:car.botDriver),x=p.x,y=p.y,z=p.z,rx=r.x,ry=r.y,rz=r.z,health=car.health,fuel=car.fuel,speed=car.speed,wrecked=car.wrecked});}
            var world=new NetworkWorldState{tick=++tick,state=(int)game.state,elapsed=game.elapsed,phase=game.phase,zoneClock=game.zoneClock,zoneX=game.zoneCenter.x,zoneY=game.zoneCenter.y,zoneRadius=game.zoneRadius,nextX=game.nextCenter.x,nextY=game.nextCenter.y,nextRadius=game.nextRadius,flightClock=game.flight?game.flight.clock:0,staging=game.flight&&game.flight.staging,winnerTeam=winnerTeam,finished=game.state==MatchState.Finished,scores=game.arena?game.arena.scores:null,actors=actorStates.ToArray(),loot=changes.ToArray(),vehicles=vehicles.ToArray()};
            Transport.Send(new LobbyPacket{type="world",seq=tick,data=JsonUtility.ToJson(world)});
        }
        void ApplyWorld(NetworkWorldState world)
        {
            if(world?.actors==null)return;var game=StormGame.I;
            if(!world.finished)game.state=(MatchState)world.state;
            game.elapsed=world.elapsed;game.phase=world.phase;game.zoneClock=world.zoneClock;game.zoneCenter=new Vector2(world.zoneX,world.zoneY);game.zoneRadius=world.zoneRadius;game.nextCenter=new Vector2(world.nextX,world.nextY);game.nextRadius=world.nextRadius;
            if(game.flight)game.flight.ApplyNetworkState(world.flightClock,world.staging);
            foreach(var state in world.actors)
            {
                if(!entities.TryGetValue(state.id,out var actor)||!actor)continue;
                Vector3 wanted=new Vector3(state.x,state.y,state.z);bool local=actor==localPlayer;
                if(local){if(Vector3.Distance(actor.transform.position,wanted)>1.5f)actor.Teleport(wanted);}
                else {var proxy=actor.GetComponent<NetworkActorProxy>();if(!proxy){proxy=actor.gameObject.AddComponent<NetworkActorProxy>();proxy.actor=actor;}proxy.Push(wanted,state.yaw);}
                actor.gameObject.SetActive(state.active);actor.team=state.team;actor.health=state.health;actor.armor=state.armor;actor.kills=state.kills;
                if(state.dead&&!actor.dead){actor.dead=true;if(actor.motor)actor.motor.enabled=false;if(actor.headHitbox)actor.headHitbox.enabled=false;var death=actor.gameObject.AddComponent<DeathMotion>();death.Begin(actor,null);}
                else if(!state.dead&&actor.dead){actor.dead=false;foreach(var death in actor.GetComponents<DeathMotion>())Destroy(death);actor.visual.localPosition=Vector3.zero;actor.visual.localRotation=Quaternion.identity;if(actor.motor)actor.motor.enabled=local;if(actor.headHitbox)actor.headHitbox.enabled=true;}
                if(game.flight)game.flight.ApplyNetworkStage(actor,(DeploymentStage)state.stage);else actor.deployment=(DeploymentStage)state.stage;
                actor.velocity=new Vector3(state.vx,state.vy,state.vz);
                if(actor is PlayerAgent player){player.ApplyNetworkInventory(state.inventory);if(!local){player.yaw=state.yaw;player.pitch=state.pitch;player.ApplyNetworkStance(state.prone,state.crouching,state.aiming);player.transform.rotation=Quaternion.Euler(0,state.yaw,0);if(!player.dead)player.PresentNetworkRemote();}}
                else {actor.CharacterRig?.Ground(new Vector2(state.vx,state.vz).magnitude,1f/15);}
            }
            if(world.vehicles!=null)foreach(var state in world.vehicles)
            {
                if(state.id<0||state.id>=RoverVehicle.All.Count)continue;var car=RoverVehicle.All[state.id];car.ApplyNetworkVehicle(state);
                if(car.driver)car.driver.vehicle=null;car.driver=null;car.botDriver=null;
                if(entities.TryGetValue(state.driver,out var rider)){if(rider is PlayerAgent p){car.driver=p;p.vehicle=car;}else if(rider is BotAgent b){car.botDriver=b;b.vehicle=car;}}
            }
            if(world.loot!=null)foreach(var state in world.loot)
            {
                if(loot.TryGetValue(state.id,out var item)&&item)
                {if(!state.available){item.taken=true;game.loot.Remove(item);Destroy(item.gameObject);}}
                else if(state.available)
                {
                    item=game.SpawnLoot(new Vector3(state.x,state.y,state.z),(LootKind)state.kind);item.rounds=state.rounds;item.reserveRounds=state.reserve;item.quantity=state.quantity;item.ammoCount=state.ammo;item.attachedOptic=(Optic)state.optic;item.durability=state.durability;loot[state.id]=item;
                }
            }
            if(world.scores!=null&&game.arena)Array.Copy(world.scores,game.arena.scores,Math.Min(2,world.scores.Length));
            if(world.finished&&game.InMatch){bool win=game.IsArena?game.arena.scores[localPlayer.team]>game.arena.scores[1-localPlayer.team]:localPlayer.team==world.winnerTeam;game.Finish(win);}
        }
        public static bool HandleElimination(Combatant actor)
        {if(!Active||!actor.isPlayer)return false;if(IsLocal(actor))StormGame.I.Announce("你已阵亡","等待队友，或离开本局");return true;}
        public static bool TeamVictory(StormGame game)
        {
            if(!Active||game.IsArena)return false;
            var survivors=game.actors.Where(a=>a&&!a.dead).ToArray();
            if(survivors.Length>0&&survivors.All(a=>a.team==survivors[0].team)){I.winnerTeam=survivors[0].team;game.Finish(game.player.team==survivors[0].team);return true;}return false;
        }
        public static bool QueueAction(PlayerAgent player,string action,int argument)
        {
            if(!Replica||player!=I.localPlayer||I.preparing||I.context==player)return false;
            I.Transport.Send(new LobbyPacket{type="action",data=action,model=argument});return true;
        }
        void ReceiveAction(LobbyPacket packet)
        {
            var member=Room.members.FirstOrDefault(m=>m.id==packet.id);
            if(member==null||!entities.TryGetValue(member.slot,out var actor)||!(actor is PlayerAgent player)||player.dead)return;
            using(Scope(player))switch(packet.data)
            {case "slot":player.SelectWeaponSlot(packet.model);break;case "drop":player.DropWeaponSlot(packet.model);break;case "optic":player.MountOptic((Optic)packet.model);break;case "treat":player.RequestTreatment(packet.model);break;}
        }
        void OnDestroy(){if(I==this)I=null;}
    }
}
