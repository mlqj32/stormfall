using System.Linq;
using UnityEngine;

namespace Stormfall
{
    public sealed partial class NetworkSession
    {
        Vector2 onlineScroll,friendScroll;string roomCode="";int selectedRule;
        static readonly string[] RuleNames={"1v1 竞技 · 2 人","2v2 竞技 · 4 人","双人组队吃鸡 · 最多 4 人","四人组队吃鸡 · 最多 4 人"};
        static readonly string[] RuleKeys={"duel","doubles","duo","squad"};
        StormUITheme netTheme;
        void OnGUI()
        {
            var matrix=GUI.matrix;var depth=GUI.depth;var font=GUI.skin.font;
            try{var bundled=Resources.Load<Font>("Toy/NotoSansSC");if(bundled)GUI.skin.font=bundled;DrawNetworkLobby();}
            finally{GUI.matrix=matrix;GUI.depth=depth;GUI.skin.font=font;}
        }
        void DrawNetworkLobby()
        {
            var game=StormGame.I;if(!game||!game.BootReady)return;
            if(netTheme==null)netTheme=new StormUITheme();
            float scale=Mathf.Min(Screen.width/1280f,Screen.height/800f);var previous=GUI.matrix;GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
            float width=Screen.width/scale;
            if(!Open)
            {
                if(game.state==MatchState.Menu&&GUI.Button(new Rect(width-238,15,210,42),Transport.Connected?"在线大厅 / 好友":"联机 / 与 B友开黑"))Open=true;
                if(Active&&GUI.Button(new Rect(width-190,15,170,35),"队伍 / 离开本局"))Open=true;
                if(Waiting)netTheme.Notice(new Rect(width/2-240,80,480,45),"等待队友加载完整地图…",18,StormUITheme.Gold);
                GUI.matrix=previous;return;
            }
            GUI.depth=-100;netTheme.Panel(new Rect(20,10,width-40,775),new Color(.025f,.045f,.065f,.99f));
            netTheme.Label(new Rect(44,24,700,38),"在线大厅 · 组队与好友",26,StormUITheme.Paper,true);
            if(GUI.Button(new Rect(width-110,24,65,34),"收起"))Open=false;
            netTheme.Label(new Rect(44,69,width-90,27),Status,15,StormUITheme.Gold);
            if(!Transport.Connected)
            {
                netTheme.Label(new Rect(48,132,900,30),"最多四名真人同房，支持 1v1、2v2 和双人／四人组队吃鸡。",19,StormUITheme.Paper);
#if UNITY_WEBGL && !UNITY_EDITOR
                netTheme.Label(new Rect(48,181,900,55),"发布者启用在线服务后，可查看大厅玩家并邀请游戏好友。",17,StormUITheme.Muted);
#else
                netTheme.Label(new Rect(48,185,210,30),"局域网房主的服务地址",16,StormUITheme.Paper);
                ServerUrl=GUI.TextField(new Rect(270,182,550,38),ServerUrl,200);
#endif
                if(GUI.Button(new Rect(48,260,230,48),"连接大厅"))Connect();
                netTheme.Label(new Rect(48,334,900,70),"好友仅属于本游戏；在线列表显示已连接本游戏大厅的玩家。",16,StormUITheme.Muted);
                GUI.matrix=previous;return;
            }
            if(Invitation!=null)
            {
                netTheme.Label(new Rect(44,105,700,30),Invitation.name+" 邀请你加入房间 "+Invitation.code,17,StormUITheme.Gold);
                if(GUI.Button(new Rect(width-290,104,100,33),"接受邀请")){Send("join",code:Invitation.code);Invitation=null;}
                if(GUI.Button(new Rect(width-180,104,80,33),"忽略"))Invitation=null;
            }
            float x=44,y=153,column=(width-112)/2;
            if(Room==null)
            {
                netTheme.Label(new Rect(x,y,column,28),"创建房间",20,StormUITheme.Paper,true);y+=38;
                for(int i=0;i<RuleNames.Length;i++)if(GUI.Toggle(new Rect(x,y+i*33,column,30),selectedRule==i,RuleNames[i]))selectedRule=i;
                y+=142;
                if(GUI.Button(new Rect(x,y,200,38),"创建 · 当前所选地图"))Send("create",rule:RuleKeys[selectedRule]);
                y+=53;roomCode=GUI.TextField(new Rect(x,y,210,36),roomCode.ToUpperInvariant(),8);
                if(GUI.Button(new Rect(x+222,y,140,36),"用房间码加入"))Send("join",code:roomCode);
                y+=54;netTheme.Label(new Rect(x,y,column,28),"可加入的房间",18,StormUITheme.Paper,true);y+=34;
                foreach(var room in Listing.rooms??new LobbyRoom[0])
                {
                    if(y>700)break;
                    string title=room.code+"  "+(RuleNames[System.Array.IndexOf(RuleKeys,room.rule)])+"  "+room.members.Length+"/"+room.capacity;
                    if(GUI.Button(new Rect(x,y,column,32),title))Send("join",code:room.code);y+=38;
                }
            }
            else
            {
                netTheme.Label(new Rect(x,y,column,30),"房间 "+Room.code+" · "+RuleNames[System.Array.IndexOf(RuleKeys,Room.rule)],19,StormUITheme.Paper,true);y+=45;
                foreach(var member in Room.members??new LobbyMember[0])
                {netTheme.Label(new Rect(x,y,column,29),(member.team==0?"蓝队 / ":"橙队 / ")+member.name+(member.id==Room.host?" [房主]":"")+(member.ready?" · 已准备":" · 等待准备"),16,member.ready?StormUITheme.Blue:StormUITheme.Paper);y+=41;}
                if(!Active)
                {
                    bool ready=Room.members.Any(m=>m.id==UserId&&m.ready);
                    if(GUI.Button(new Rect(x,y,150,40),ready?"取消准备":"准备"))Send("ready",ready:!ready);
                    if(IsHost&&GUI.Button(new Rect(x+165,y,150,40),"全员准备后开局"))Send("start");
                }
                y+=55;if(GUI.Button(new Rect(x,y,180,37),Active?"离开当前对局":"离开房间"))Leave();
            }
            x=width/2+12;y=153;
            netTheme.Label(new Rect(x,y,column,30),"游戏好友",20,StormUITheme.Paper,true);y+=38;
            friendScroll=GUI.BeginScrollView(new Rect(x,y,column,185),friendScroll,new Rect(0,0,column-20,Mathf.Max(180,(Listing.friends?.Length??0)*38+(Listing.requests?.Length??0)*38)));
            float row=0;
            foreach(var request in Listing.requests??new LobbyMember[0])
            {
                netTheme.Label(new Rect(0,row,column-190,32),request.name+" 申请添加",15,StormUITheme.Gold);
                if(GUI.Button(new Rect(column-180,row,68,30),"接受"))Send("accept",target:request.id);
                if(GUI.Button(new Rect(column-105,row,68,30),"拒绝"))Send("reject",target:request.id);row+=38;
            }
            foreach(var friend in Listing.friends??new LobbyMember[0])
            {
                netTheme.Label(new Rect(0,row,column-190,32),friend.name+(friend.online?" · 在线":" · 离线"),15,friend.online?StormUITheme.Blue:StormUITheme.Muted);
                if(friend.online&&Room!=null&&GUI.Button(new Rect(column-180,row,68,30),"邀请"))Send("invite",target:friend.id);
                if(GUI.Button(new Rect(column-105,row,68,30),"移除"))Send("removeFriend",target:friend.id);row+=38;
            }
            GUI.EndScrollView();y+=205;
            netTheme.Label(new Rect(x,y,column,30),"正在大厅游玩的玩家",20,StormUITheme.Paper,true);y+=38;
            onlineScroll=GUI.BeginScrollView(new Rect(x,y,column,235),onlineScroll,new Rect(0,0,column-20,Mathf.Max(230,(Listing.users?.Length??0)*38)));row=0;
            foreach(var member in Listing.users??new LobbyMember[0])
            {
                netTheme.Label(new Rect(0,row,column-135,30),member.name+(member.id==UserId?" · 你":""),16,StormUITheme.Paper);
                if(member.id!=UserId&&!(Listing.friends??new LobbyMember[0]).Any(f=>f.id==member.id)&&GUI.Button(new Rect(column-130,row,95,30),"添加好友"))Send("friend",target:member.id);row+=38;
            }
            GUI.EndScrollView();
            if(GUI.Button(new Rect(x,720,190,37),"使用 B站昵称"))Transport.RequestProfile();
            if(GUI.Button(new Rect(x+205,720,140,37),"刷新列表"))Send("list");
            GUI.matrix=previous;
        }
    }
}
