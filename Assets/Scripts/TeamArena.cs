using System.Collections.Generic;
using UnityEngine;

namespace Stormfall
{
    public enum GameMode { BattleRoyale, TeamArena, Domination, Hardpoint, KillConfirmed }
    public partial class StormGame
    {
        public GameMode selectedMode;
        public TeamArena arena;
        public bool IsArena=>arena;
        public int arenaLoadout,arenaMap;
        public void StartArena(int seed=0)
        {
            if(!BootReady)return;HideMenuArenaPreview();cam.nearClipPlane=.035f;
            ReturnToMenu();world.SetArenaRendering(true);StopAllCoroutines();Time.timeScale=1;paused=false;killfeed.Clear();feedTimer=0;ResetMatchPresentation();
            matchRoot=new GameObject("Team skirmish / runtime").transform;MatchSeed=seed==0?System.Environment.TickCount:seed;Random.InitState(MatchSeed);
            state=MatchState.Playing;elapsed=zoneClock=damageTick=0;phase=0;zoneCenter=nextCenter=Vector2.zero;zoneRadius=nextRadius=10000;won=false;totalKills=0;bannerTime=toastTime=threatTime=0;
            flight=null;redZone=null;stormWall.gameObject.SetActive(false);safeRing.enabled=false;
            arena=matchRoot.gameObject.AddComponent<TeamArena>();arena.Initialize(this);Navigator.Build(world);
            ClearWaypoint();RefreshCursor();Announce(arena.ModeName+" · "+arena.MapTitle, arena.RuleSummary+" · 3 秒复活");
        }
        public bool Friendly(Combatant a,Combatant b)=>(IsArena||NetworkSession.Active)&&a&&b&&a!=b&&a.team>=0&&a.team==b.team;
    }
    public sealed partial class TeamArena : MonoBehaviour
    {
        public const float Floor=500,HalfX=72,HalfZ=52,Duration=600,RespawnDelay=3;
        public const int ScoreLimit=40;
        public readonly int[] scores=new int[2];
        public readonly List<Rect> cover=new List<Rect>();
        public static readonly string[] LoadoutNames={"突击 / M416","冲锋 / UMP45","狙击 / M24","近战 / S12K"};
        readonly List<Slot> slots=new List<Slot>();readonly List<Mesh> arenaMeshes=new List<Mesh>();readonly List<Material> arenaMaterials=new List<Material>();StormGame game;
        public int Respawns {get;private set;}
        public IEnumerable<string> ScoreRows(int team){foreach(var s in ScoreEntries(team))yield return s.name+"     "+s.kills+" / "+s.deaths;}
        public struct ScoreEntry {public string name;public int kills,deaths;public bool player;}
        public List<ScoreEntry> ScoreEntries(int team)
        {var rows=new List<ScoreEntry>();foreach(var s in slots)if(s.team==team)rows.Add(new ScoreEntry{name=s.name,kills=s.actor?s.actor.kills:s.kills,deaths=s.deaths,player=s.player});rows.Sort((a,b)=>a.kills!=b.kills?b.kills.CompareTo(a.kills):a.deaths.CompareTo(b.deaths));return rows;}
        sealed class Supply {public Vector3 position;public LootKind kind;public LootPickup item;public float refillAt=-1;}
        readonly List<Supply> supplies=new List<Supply>();
        public const float DropLifetime=45;
        readonly List<LootPickup> deathDrops=new List<LootPickup>();readonly List<float> dropExpiry=new List<float>();
        public int DeathDropCount=>deathDrops.Count;
        public float Remaining=>Mathf.Max(0,TimeLimit-game.elapsed);
        public bool Draw=>scores[0]==scores[1];
        sealed class Slot {public int team,index,kills,deaths;public bool player;public string name;public Combatant actor;public float respawnAt=-1;}
        public float PlayerRespawnLeft {get{foreach(var s in slots)if(s.actor==game.player&&s.respawnAt>=0)return Mathf.Max(0,s.respawnAt-Time.time);return 0;}}
        public int PlayerDeaths {get{foreach(var s in slots)if(s.actor==game.player)return s.deaths;return 0;}}
        public void Initialize(StormGame g)
        {
            game=g;Mode=g.selectedMode==GameMode.BattleRoyale?GameMode.TeamArena:g.selectedMode;MapIndex=Mathf.Clamp(g.arenaMap,0,3);if(!g.CopyPreparedArena(this))BuildMap();InitializeObjectives();Physics.SyncTransforms();
            for(int side=-1;side<=1;side+=2)for(int lane=-1;lane<=1;lane+=2){Vector3 at=new Vector3(side*43,Floor+.2f,lane*42);var supply=new Supply{position=at,kind=LootKind.Ammo};supply.item=g.SpawnLoot(at,supply.kind);supplies.Add(supply);}

            for(int team=0;team<2;team++)for(int i=0;i<NetworkSession.ArenaTeamSize;i++){int index=team*NetworkSession.ArenaTeamSize+i;bool human=NetworkSession.Active&&NetworkSession.I.IsDuel;var slot=new Slot{team=team,index=i,player=human||team==0&&i==0,name=human?NetworkSession.I.Room.members[index].name:team==0&&i==0?PlayerProfile.Name:PlayerProfile.BotName(team*5+i-1,g.MatchSeed)};slots.Add(slot);Spawn(slot);}
        }
        public static int WeaponFor(int loadout)
        {
            string[] names={"M416","UMP45","M24","S12K"};string name=names[Mathf.Clamp(loadout,0,3)];
            for(int i=0;i<Weapon.All.Length;i++)if(Weapon.All[i].name.Split('/')[0].Trim()==name||Weapon.All[i].name.StartsWith(name+" "))return i;return 0;
        }
        Vector3 SpawnPoint(int team,int index)
        {
            Vector3 best=Vector3.zero;float bestScore=float.NegativeInfinity;float sign=team==0?-1:1;
            for(int i=0;i<8;i++){
                Vector3 p=new Vector3(sign*(60+(i%2)*6),Floor+.12f,new[]{-40,-20,20,40}[i/2]);if(!Navigator.TryStand(p,Floor+.12f,out var stand))continue;
                float score=Random.value*3;
                foreach(var a in game.actors)if(a&&!a.dead){float d=Vector3.Distance(a.transform.position,stand);if(a.team==team)score-=Mathf.Max(0,9-d)*10;else{score+=Mathf.Min(80,d)*.1f;if(Navigator.Sight(stand+Vector3.up*1.5f,a.Eye))score-=100;}}
                if(score>bestScore){bestScore=score;best=stand;}
            }
            return bestScore>float.NegativeInfinity?best:new Vector3(sign*66,Floor+.12f,index*7-14);
        }
        void Spawn(Slot s)
        {
            var old=s.actor;bool perspective=old is PlayerAgent previous?previous.thirdPerson:PlayerPrefs.GetInt("storm.thirdperson",1)==1;
            if(old){game.actors.Remove(old);old.gameObject.SetActive(false);Destroy(old.gameObject);}
            var go=new GameObject(s.player?"YOU":"Arena operator");go.transform.SetParent(transform);go.transform.position=SpawnPoint(s.team,s.index);
            Combatant a=NetworkSession.CreateArenaActor(go,s.team*NetworkSession.ArenaTeamSize+s.index,s.name);
            if(!a){a=s.player?(Combatant)go.AddComponent<PlayerAgent>():go.AddComponent<BotAgent>();a.modelIndexOverride=CharacterRoster.BotIndex(s.team*5+s.index,game.MatchSeed);a.Setup(s.player,s.name);}
            a.team=s.team;a.kills=s.kills;a.deployment=DeploymentStage.Landed;a.protectedUntil=Time.time+2;a.armor=0;a.EquipProtection(LootKind.Vest2);a.EquipProtection(LootKind.Helmet2);
            a.transform.rotation=Quaternion.Euler(0,s.team==0?90:-90,0);s.actor=a;s.respawnAt=-1;game.actors.Add(a);
            int weapon=WeaponFor(s.player?game.arenaLoadout:s.index%4);
            if(a is PlayerAgent player){if(NetworkSession.IsLocal(player))game.player=player;using(NetworkSession.Scope(player)){player.yaw=s.team==0?90:-90;player.pitch=0;var gun=game.SpawnLoot(a.transform.position,Weapon.All[weapon].loot);gun.reserveRounds=240;player.AcquireWeapon(gun);game.loot.Remove(gun);Destroy(gun.gameObject);player.medkits=1;player.cells=0;player.grenades=1;player.SetPerspective(perspective);player.AcquireOptic(weapon==WeaponFor(2)?Optic.X4:Optic.RedDot);}}
            else {var bot=(BotAgent)a;bot.AcquireWeapon(weapon,-1,240);bot.medkits=1;bot.grenades=1;bot.arenaLane=s.index%3-1;bot.EquipOptic(Optic.RedDot);}
        }
        public void Eliminated(Combatant victim,Combatant source,bool headshot,string cause=null)
        {
            Slot slot=slots.Find(s=>s.actor==victim);if(slot==null||slot.respawnAt>=0)return;
            slot.deaths++;slot.kills=victim.kills;slot.respawnAt=Time.time+RespawnDelay;
            if(source&&source!=victim&&source.team!=victim.team){if(Mode==GameMode.TeamArena)scores[source.team]++;source.kills++;var killer=slots.Find(s=>s.actor==source);if(killer!=null)killer.kills=source.kills;}
            if(victim is PlayerAgent p)p.HideHeldWeapons();
            DropEquipment(victim);if(Mode==GameMode.KillConfirmed)SpawnTag(victim);
            game.RecordElimination(victim,source,headshot,cause);
            CheckScore();
        }
        public void Tick()
        {
            if(!game.InMatch||game.paused)return;
            CleanupDrops();TickObjectives(Time.deltaTime);CheckScore();if(!game.InMatch)return;
            if(game.elapsed>=TimeLimit){game.Finish(scores[0]>scores[1]);return;}
            foreach(var supply in supplies)if(!supply.item||supply.item.taken){
                if(supply.refillAt<0)supply.refillAt=Time.time+15;
                if(Time.time>=supply.refillAt){if(supply.item){game.loot.Remove(supply.item);Destroy(supply.item.gameObject);}supply.item=game.SpawnLoot(supply.position,supply.kind);supply.refillAt=-1;}
            }
            foreach(var slot in slots)if(slot.respawnAt>=0&&Time.time>=slot.respawnAt){Respawns++;Spawn(slot);}
        }
        void DropEquipment(Combatant victim)
        {
            int first=game.loot.Count;Vector3 at=victim.transform.position+Vector3.up*.15f;
            if(victim is BotAgent bot&&bot.HasWeapon)
            {
                var weapon=Weapon.All[bot.weaponType];var gun=game.SpawnLoot(at,weapon.loot);
                gun.rounds=bot.MagazineAmmo;gun.reserveRounds=0;gun.attachedOptic=bot.optic;bot.optic=Optic.None;
                DropAmmo(at+Vector3.right*.45f,weapon.ammunition,bot.reserve);bot.reserve=0;
            }
            if(victim is PlayerAgent player)
            {
                for(int i=0;i<player.reserves.Length;i++){DropAmmo(at+Vector3.forward*.45f,(AmmoType)i,player.reserves[i]);player.reserves[i]=0;}
                for(int i=0;i<player.medkits;i++)game.SpawnLoot(at,LootKind.Medkit);
                for(int i=0;i<player.cells;i++)game.SpawnLoot(at,LootKind.Shield);
                if(player.grenades>0)game.SpawnLoot(at,LootKind.Grenade).quantity=player.grenades;
                player.medkits=player.cells=player.grenades=0;
            }
            victim.DropEquipment();
            // Parent is the match root, not the corpse: drops survive the 3-second respawn.
            for(int i=first;i<game.loot.Count;i++){deathDrops.Add(game.loot[i]);dropExpiry.Add(Time.time+DropLifetime);}
        }
        void DropAmmo(Vector3 at,AmmoType type,int count)
        {if(count>0){var ammo=game.SpawnLoot(at,Weapon.AmmoLoot(type));ammo.ammoCount=count;}}
        public void CleanupDrops()
        {
            for(int i=deathDrops.Count-1;i>=0;i--)
            {
                var item=deathDrops[i];if(item&&!item.taken&&Time.time<dropExpiry[i])continue;
                game.loot.Remove(item);if(item){item.gameObject.SetActive(false);Destroy(item.gameObject);}deathDrops.RemoveAt(i);dropExpiry.RemoveAt(i);game.lootIndex.Invalidate();
            }
        }
        void OnDestroy(){foreach(var mesh in arenaMeshes)if(mesh)Destroy(mesh);foreach(var mat in arenaMaterials)if(mat)Destroy(mat);}
        public static Vector3 Clamp(Vector3 p){p.x=Mathf.Clamp(p.x,-68,68);p.z=Mathf.Clamp(p.z,-48,48);p.y=Floor+.12f;return p;}
        public Vector3 SafePoint(Vector2 center,float radius)
        {
            for(int i=0;i<80;i++){var q=center+Random.insideUnitCircle*radius;Vector3 p=Clamp(new Vector3(q.x,Floor+.12f,q.y));if(Navigator.TryStand(p,Floor+.12f,out var result))return result;}
            return new Vector3(-42,Floor+.12f,0);
        }
    }
    public partial class BotAgent
    {
        public int arenaLane;int arenaWaypoint;
        Vector3 ArenaPatrolGoal()
        {
            var arena=StormGame.I.arena;
            if(arena.Layout.vantages.Count>0&&arenaWaypoint%5==3){arenaWaypoint++;return arena.Layout.vantages[0]+Vector3.up*TeamArena.Floor;}
            float side=team==0?1:-1;float[] along={-42,-20,5,28,43,12,-18};int index=(arenaWaypoint++)%along.Length;
            float lane=(index>=4?-arenaLane:arenaLane)*32;
            return StormGame.I.arena.SafePoint(new Vector2(along[index]*side,lane),4);
        }
    }
}
