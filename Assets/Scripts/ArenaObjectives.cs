using System.Collections.Generic;
using UnityEngine;
namespace Stormfall
{
    public sealed partial class TeamArena
    {
        public static readonly string[] ModeNames={"经典生存","团队歼灭","据点争夺","轮换热点","击杀确认"};
        public static int TargetFor(GameMode mode)=>mode==GameMode.Domination?150:mode==GameMode.Hardpoint?120:mode==GameMode.KillConfirmed?30:ScoreLimit;
        public static string RulesFor(GameMode mode)=>mode==GameMode.Domination?"占领 A/B/C 持续得分 · 150 分胜":mode==GameMode.Hardpoint?"争夺热点 · 每 60 秒轮换 · 120 分胜":mode==GameMode.KillConfirmed?"拾取敌方铭牌得分 · 30 分胜":"淘汰敌方得分 · 40 分胜";
        public GameMode Mode{get;private set;}
        public string ModeName=>ModeNames[(int)Mode];
        public string RuleSummary=>RulesFor(Mode);
        public int TargetScore=>TargetFor(Mode);
        public float TimeLimit=>Mode==GameMode.TeamArena?Duration:480;
        public const float CaptureSeconds=5,ObjectiveRadius=6,HotpointSeconds=60,TagLifetime=25,TagPickupRadius=1.8f;
        public sealed class Objective
        {public Vector3 position;public int owner=-1;public float capture;public bool contested;public readonly int[] occupants=new int[2];internal LineRenderer ring;}
        public sealed class DogTag {public int team;public Vector3 position;public float expires;public Transform visual;}
        public readonly List<Objective> objectives=new List<Objective>();
        public readonly List<DogTag> tags=new List<DogTag>();
        public int ActivePoint{get;private set;}
        public int ConfirmedTags{get;private set;}
        public int DeniedTags{get;private set;}
        public int ExpiredTags{get;private set;}
        public int ObjectiveOrders{get;private set;}
        public float RotationLeft=>HotpointSeconds-game.elapsed%HotpointSeconds;
        public string ObjectiveStatus=>Mode==GameMode.Hardpoint?"热点 "+(char)('A'+ActivePoint)+" · "+Mathf.CeilToInt(RotationLeft)+" 秒后转移至 "+(char)('A'+(ActivePoint+1)%3):Mode==GameMode.KillConfirmed?"敌方铭牌 +1 分 / 回收己方铭牌可阻止得分":Mode==GameMode.Domination?"站入圈内 5 秒占领 · 双方在圈内则争夺暂停":"率先 40 分胜利 · 阵亡 3 秒复活";
        float objectiveClock;Material objectiveMaterial,blueTagMaterial,orangeTagMaterial;Mesh tagMesh;
        public Color TeamColor(int team)=>team==0?new Color(.2f,.75f,1):team==1?new Color(1,.48f,.18f):new Color(.78f,.82f,.77f);
        void InitializeObjectives()
        {
            objectiveMaterial=new Material(Shader.Find("Unlit/Color")){color=Color.white};arenaMaterials.Add(objectiveMaterial);
            blueTagMaterial=Tint("Blue dog tag",TeamColor(0),.5f);orangeTagMaterial=Tint("Orange dog tag",TeamColor(1),.5f);
            var draft=new MeshDraft();draft.Box(Vector3.zero,new Vector3(.45f,.65f,.07f));tagMesh=draft.Finish("Collectible dog tag");arenaMeshes.Add(tagMesh);
            if(Mode!=GameMode.Domination&&Mode!=GameMode.Hardpoint)return;
            foreach(var p in Layout.objectives){
                var o=new Objective{position=p+Vector3.up*Floor};objectives.Add(o);
                var go=new GameObject("Objective "+(char)('A'+objectives.Count-1));go.transform.SetParent(transform,false);var ring=go.AddComponent<LineRenderer>();o.ring=ring;
                var ringMaterial=new Material(objectiveMaterial);arenaMaterials.Add(ringMaterial);ring.sharedMaterial=ringMaterial;ring.useWorldSpace=true;ring.loop=true;ring.positionCount=64;ring.startWidth=ring.endWidth=.12f;ring.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;ring.receiveShadows=false;
                for(int i=0;i<64;i++){float a=i*Mathf.PI*2/64;ring.SetPosition(i,o.position+new Vector3(Mathf.Cos(a)*ObjectiveRadius,.03f,Mathf.Sin(a)*ObjectiveRadius));}
            }
        }
        bool InsideObjective(Combatant a,Objective point)
        {var d=a.transform.position-point.position;return !a.dead&&a.team>=0&&a.team<2&&Mathf.Abs(d.y)<1.25f&&d.x*d.x+d.z*d.z<=ObjectiveRadius*ObjectiveRadius&&Navigator.Sight(a.Eye,point.position+Vector3.up*.8f);}
        public void TickObjectives(float dt)
        {
            if(!game.InMatch||game.paused)return;
            if(Mode==GameMode.KillConfirmed){TickTags();return;}
            if(Mode!=GameMode.Domination&&Mode!=GameMode.Hardpoint)return;
            int active=(Mathf.FloorToInt(game.elapsed/HotpointSeconds))%3;
            if(Mode==GameMode.Hardpoint&&active!=ActivePoint){ActivePoint=active;objectiveClock=0;game.Toast("热点转移至 "+(char)('A'+ActivePoint));}
            for(int i=0;i<objectives.Count;i++){
                var o=objectives[i];o.occupants[0]=o.occupants[1]=0;
                foreach(var a in game.actors)if(a&&InsideObjective(a,o))o.occupants[a.team]++;
                bool blue=o.occupants[0]>0,orange=o.occupants[1]>0;o.contested=blue&&orange;
                if(Mode==GameMode.Domination&&!o.contested&&(blue||orange)){
                    int side=blue?0:1;float sign=side==0?-1:1;
                    o.capture=Mathf.Clamp(o.capture+sign*dt,-CaptureSeconds,CaptureSeconds);
                    if(o.owner==0&&o.capture>=0||o.owner==1&&o.capture<=0)o.owner=-1;
                    if(Mathf.Abs(o.capture)>=CaptureSeconds)o.owner=side;
                }
                if(Mode==GameMode.Hardpoint)o.owner=i==ActivePoint&&!o.contested?(blue?0:orange?1:-1):-1;
                if(o.ring){o.ring.enabled=Mode==GameMode.Domination||i==ActivePoint;var color=o.contested?Color.yellow:TeamColor(o.owner);o.ring.startColor=o.ring.endColor=color;o.ring.sharedMaterial.color=color;}
            }
            objectiveClock+=dt;
            while(objectiveClock>=1){objectiveClock-=1;foreach(var o in objectives)if(o.owner>=0&&!o.contested)scores[o.owner]++;CheckScore();if(!game.InMatch)break;}
        }
        void CheckScore(){if(game.InMatch&&(scores[0]>=TargetScore||scores[1]>=TargetScore))game.Finish(scores[0]>scores[1]);}
        public void SpawnTag(Combatant victim)
        {
            if(victim.team<0||victim.team>1)return;
            Vector3 p=victim.transform.position;if(Navigator.TryStand(p,p.y,out var stand))p=stand;
            var go=new GameObject("Recoverable "+(victim.team==0?"blue":"orange")+" dog tag");go.transform.SetParent(transform,false);go.transform.position=p+Vector3.up*.65f;
            go.AddComponent<MeshFilter>().sharedMesh=tagMesh;go.AddComponent<MeshRenderer>().sharedMaterial=victim.team==0?blueTagMaterial:orangeTagMaterial;
            tags.Add(new DogTag{team=victim.team,position=p,expires=game.elapsed+TagLifetime,visual=go.transform});
        }
        public void TickTags()
        {
            for(int i=tags.Count-1;i>=0;i--){
                var tag=tags[i];bool remove=game.elapsed>=tag.expires;if(remove)ExpiredTags++;
                Combatant collector=null;float best=TagPickupRadius*TagPickupRadius;
                if(!remove)foreach(var a in game.actors){
                    if(!a||a.dead||a.team<0||a.team>1)continue;Vector3 d=a.transform.position-tag.position;float flat=d.x*d.x+d.z*d.z;
                    if(Mathf.Abs(d.y)>1.25f||flat>best||!Navigator.Sight(a.Eye,tag.position+Vector3.up*.6f))continue;
                    best=flat;collector=a;
                }
                if(collector){remove=true;if(collector.team!=tag.team){scores[collector.team]++;ConfirmedTags++;}else DeniedTags++;if(collector.isPlayer)game.Toast(collector.team==tag.team?"己方铭牌已回收 · 阻止敌方得分":"击杀已确认 · 团队 +1 分");}
                if(remove){if(tag.visual){tag.visual.gameObject.SetActive(false);Destroy(tag.visual.gameObject);}tags.RemoveAt(i);}
                else if(tag.visual){tag.visual.position=tag.position+Vector3.up*(.65f+Mathf.Sin(Time.time*3+i)*.12f);tag.visual.rotation=Quaternion.Euler(12,Time.time*75,0);}
            }
            CheckScore();
        }
        public bool TryCombatTagGoal(BotAgent bot,out Vector3 goal)
        {
            goal=bot.transform.position;if(Mode!=GameMode.KillConfirmed||bot.health<55)return false;
            DogTag best=null;float distance=18;
            foreach(var tag in tags){float d=Vector3.Distance(bot.transform.position,tag.position);if(d>=distance||tag.expires-game.elapsed<d/3.6f+1||!Navigator.Sight(bot.Eye,tag.position+Vector3.up*.6f))continue;best=tag;distance=d;}
            if(best==null)return false;goal=best.position;ObjectiveOrders++;return true;
        }
        public bool TryObjectiveGoal(BotAgent bot,out Vector3 goal)
        {
            goal=bot.transform.position;
            if(Mode==GameMode.KillConfirmed){
                DogTag best=null;float distance=float.PositiveInfinity;
                foreach(var tag in tags){float d=Vector3.Distance(bot.transform.position,tag.position);if(tag.expires-game.elapsed<d/5.3f+1)continue;float score=d*(tag.team==bot.team?1.1f:1);if(score<distance){best=tag;distance=score;}}
                if(best==null)return false;goal=best.position;ObjectiveOrders++;return true;
            }
            if(objectives.Count==0)return false;
            int index=ActivePoint;
            if(Mode==GameMode.Domination){
                float best=float.PositiveInfinity;int assignment=(bot.arenaLane+1)%3;
                for(int i=0;i<3;i++){var o=objectives[i];float score=Vector3.Distance(bot.transform.position,o.position)+(o.owner==bot.team?24:0)+(i==assignment?-18:0)+o.occupants[bot.team]*8;if(score<best){best=score;index=i;}}
            }
            var point=objectives[index];
            // Spread teammates inside the zone rather than stacking every capsule at its centre.
            float angle=(bot.GetInstanceID()%13)*Mathf.PI*2/13;
            Vector3 candidate=point.position+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*2.2f;
            goal=Navigator.TryStand(candidate,point.position.y,out var stand)&&Navigator.Sight(stand+Vector3.up*1.5f,point.position+Vector3.up*.8f)?stand:point.position;
            ObjectiveOrders++;return true;
        }
    }
    public partial class BotAgent
    {
        float nextObjectiveDecision;
        bool ArenaObjectiveIntent()
        {
            if(!StormGame.I.IsArena)return false;var arena=StormGame.I.arena;
            if(Time.time<nextObjectiveDecision&&Intent==BotIntent.Patrol)return arena.Mode!=GameMode.TeamArena;
            nextObjectiveDecision=Time.time+1.5f;
            if(!arena.TryObjectiveGoal(this,out var goal))return false;
            SetIntent(BotIntent.Patrol,goal);return true;
        }
    }
}
