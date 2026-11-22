using UnityEngine;
namespace Stormfall
{
    public partial class StormHUD
    {
        static Vector2 ArenaMapPoint(Rect r,Vector3 p)=>new Vector2(r.x+(p.x/144+.5f)*r.width,r.y+(.5f-p.z/104)*r.height);
        void DrawArenaMap(Rect r,bool full)
        {
            int index=g.IsArena?g.arena.MapIndex:g.arenaMap;var layout=ArenaLayout.Get(index);
            Box(r,index==1?new Color(.26f,.22f,.15f,.96f):index==2?new Color(.1f,.18f,.12f,.96f):new Color(.08f,.12f,.14f,.96f));
            Box(new Rect(r.x+2,r.y+2,r.width*.12f,r.height-4),new Color(.1f,.4f,.7f,.4f));Box(new Rect(r.xMax-r.width*.12f-2,r.y+2,r.width*.12f,r.height-4),new Color(.8f,.3f,.1f,.4f));
            foreach(var b in layout.blocks){
                if(!b.solid||b.size.y<.2f||b.p.y<0||Mathf.Abs(b.p.x)+b.size.x/2>72||Mathf.Abs(b.p.z)+b.size.z/2>52)continue;
                Vector2 p=ArenaMapPoint(r,b.p+new Vector3(-b.size.x/2,0,b.size.z/2));Box(new Rect(p.x,p.y,b.size.x/144*r.width,b.size.z/104*r.height),b.traversal?new Color(.56f,.56f,.4f):new Color(.46f,.49f,.45f));
            }
            var mode=g.IsArena?g.arena.Mode:g.selectedMode;
            if(mode==GameMode.Domination||mode==GameMode.Hardpoint)for(int i=0;i<3;i++){
                Vector2 p=ArenaMapPoint(r,layout.objectives[i]);var o=g.IsArena?g.arena.objectives[i]:null;
                Color color=o!=null?(o.contested?Color.yellow:g.arena.TeamColor(o.owner)):White;
                bool active=mode==GameMode.Domination||i==(g.IsArena?g.arena.ActivePoint:0);
                Circle(p,full?12:5,active?color:Muted,active?2:1,16);Text(new Rect(p.x+7,p.y-7,30,22),((char)('A'+i)).ToString(),full?14:10,color);
            }
            if(g.IsArena){
                foreach(var tag in g.arena.tags){var p=ArenaMapPoint(r,tag.position);Box(new Rect(p.x-2,p.y-2,4,4),g.arena.TeamColor(tag.team));}
                foreach(var a in g.actors)if(a&&!a.dead&&(a.isPlayer||g.player&&a.team==g.player.team)){Vector2 p=ArenaMapPoint(r,a.transform.position);Circle(p,a.isPlayer?4:3,a.isPlayer?White:Cyan,2,8);}
                DrawWaypoint(r,full);
            }
            Text(new Rect(r.x+6,r.y+4,r.width-12,22),ArenaLayout.Names[index]+"  N ↑",full?16:10,White);
            if(full)Text(new Rect(r.x+8,r.yMax-28,r.width-16,24),"144 × 104 m · 蓝点为队友 · 不显示敌人",14,White);
        }
        void ArenaScoreboard()
        {
            float w=Mathf.Min(1020,width-80);TeamTable(width/2-w/2,245,w,false);
            ui.Label(new Rect(width/2-w/2,586,w,25),g.arena.TargetScore+" 分胜利 · "+g.arena.ModeName+" · 松开 Tab 关闭",13,Muted,false,TextAnchor.MiddleCenter);
        }
        void ArenaOverlay()
        {
            ui.Panel(new Rect(width/2-310,126,620,24),new Color(.025f,.04f,.05f,.72f));
            ui.Label(new Rect(width/2-300,127,600,22),g.arena.ModeName+" · "+g.arena.ObjectiveStatus,12,White,false,TextAnchor.MiddleCenter);
            for(int i=0;i<g.arena.objectives.Count;i++){
                var o=g.arena.objectives[i];bool active=g.arena.Mode!=GameMode.Hardpoint||i==g.arena.ActivePoint;if(!active)continue;
                Color color=o.contested?Color.yellow:g.arena.TeamColor(o.owner);
                Vector3 screen=g.cam.WorldToViewportPoint(o.position+Vector3.up*2);
                if(screen.z>0&&screen.x>.1f&&screen.x<.85f&&screen.y>.22f&&screen.y<.75f){
                    string status=o.contested?"争夺中":g.arena.Mode==GameMode.Domination&&o.owner<0?"占领 "+Mathf.RoundToInt(Mathf.Abs(o.capture)/TeamArena.CaptureSeconds*100)+"%":o.owner<0?"待占领":o.owner==0?"蓝队":"橙队";
                    ui.Label(new Rect(screen.x*width-65,(1-screen.y)*900-12,130,22),((char)('A'+i))+" · "+status,12,color,true,TextAnchor.MiddleCenter);
                    ui.Label(new Rect(screen.x*width-50,(1-screen.y)*900+10,100,20),Vector3.Distance(g.player.transform.position,o.position).ToString("0")+" m",10,color,false,TextAnchor.MiddleCenter);
                }
            }
            foreach(var tag in g.arena.tags){
                if(Vector3.Distance(g.player.transform.position,tag.position)>45||!Navigator.Sight(g.player.Eye,tag.position+Vector3.up*.6f))continue;
                var p=g.cam.WorldToViewportPoint(tag.position+Vector3.up*1.3f);if(p.z<=0||p.x<.05f||p.x>.9f||p.y<.2f||p.y>.8f)continue;
                ui.Label(new Rect(p.x*width-60,(1-p.y)*900,120,20),tag.team==g.player.team?"回收己方铭牌":"拾取确认 +1",11,g.arena.TeamColor(tag.team),false,TextAnchor.MiddleCenter);
            }

            if(g.player.dead){ui.Panel(new Rect(width/2-190,300,380,90),Ink);ui.Label(new Rect(width/2-185,310,370,32),"阵亡 · "+g.arena.PlayerRespawnLeft.ToString("F1")+" 秒后复活",21,White,true,TextAnchor.MiddleCenter);ui.Label(new Rect(width/2-185,352,370,24),"[ESC] 可调整下一次出战装备",13,Muted,false,TextAnchor.MiddleCenter);}
            else if(Time.time<g.player.protectedUntil)ui.Label(new Rect(width/2-180,285,360,25),"复活保护 · 开火解除",14,Cyan,false,TextAnchor.MiddleCenter);
            foreach(var a in g.actors)if(a&&!a.dead&&!a.isPlayer&&a.team==g.player.team&&Navigator.Sight(g.player.Eye,a.Eye)){
                Vector3 point=g.cam.WorldToViewportPoint(a.Eye+Vector3.up*.45f);if(point.z<=0||point.x<0||point.x>1||point.y<0||point.y>1)continue;
                ui.Label(new Rect(point.x*width-40,(1-point.y)*900-10,80,18),"队友",10,Cyan,false,TextAnchor.MiddleCenter);
            }
        }
    }
}
