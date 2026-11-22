using UnityEngine;

namespace Stormfall
{
    // Per-player input source. Host simulates remote PlayerAgent using the same
    // movement, inventory, weapon, healing and interaction code as the local player.
    public static class NetworkInput
    {
        public static readonly KeyCode[] Keys={KeyCode.W,KeyCode.A,KeyCode.S,KeyCode.D,KeyCode.Space,KeyCode.LeftShift,KeyCode.LeftControl,KeyCode.RightControl,KeyCode.Z,KeyCode.F,KeyCode.J,KeyCode.E,KeyCode.R,KeyCode.H,KeyCode.T,KeyCode.Q,KeyCode.G,KeyCode.X,KeyCode.Alpha1,KeyCode.Alpha2,KeyCode.Alpha3,KeyCode.N,KeyCode.V};
        static MatchInputFrame Frame=>NetworkSession.InputFrame;
        static int Bit(KeyCode key){for(int i=0;i<Keys.Length;i++)if(Keys[i]==key)return 1<<i;return 0;}
        public static bool GetKey(KeyCode key)=>Frame!=null?(Frame.held&Bit(key))!=0:UnityEngine.Input.GetKey(key);
        public static bool GetKeyDown(KeyCode key)=>Frame!=null?(Frame.down&Bit(key))!=0:UnityEngine.Input.GetKeyDown(key);
        public static bool GetMouseButton(int button)=>Frame!=null?(Frame.mouse&(1<<button))!=0:UnityEngine.Input.GetMouseButton(button);
        public static bool GetMouseButtonDown(int button)=>Frame!=null?(Frame.mouseDown&(1<<button))!=0:UnityEngine.Input.GetMouseButtonDown(button);
        public static float GetAxisRaw(string axis)=>Frame!=null?(axis=="Horizontal"?Frame.x:axis=="Vertical"?Frame.y:0):UnityEngine.Input.GetAxisRaw(axis);
        public static Vector2 mouseScrollDelta=>Frame!=null?new Vector2(0,Frame.scroll):UnityEngine.Input.mouseScrollDelta;
        public static MatchInputFrame Capture(PlayerAgent player,int seq,bool blocked)
        {
            var frame=new MatchInputFrame{seq=seq,yaw=player.yaw,pitch=player.pitch,thirdPerson=player.thirdPerson};
            if(NetworkSession.IsNetworkTest&&NetworkAcceptance.Steering){frame.y=1;frame.held=1;if(StormGame.I.IsArena)frame.mouse=1;return frame;}
            if(blocked)return frame;
            frame.x=UnityEngine.Input.GetAxisRaw("Horizontal");frame.y=UnityEngine.Input.GetAxisRaw("Vertical");frame.scroll=UnityEngine.Input.mouseScrollDelta.y;
            for(int i=0;i<Keys.Length;i++){if(UnityEngine.Input.GetKey(Keys[i]))frame.held|=1<<i;if(UnityEngine.Input.GetKeyDown(Keys[i]))frame.down|=1<<i;}
            for(int i=0;i<3;i++){if(UnityEngine.Input.GetMouseButton(i))frame.mouse|=1<<i;if(UnityEngine.Input.GetMouseButtonDown(i))frame.mouseDown|=1<<i;}
            return frame;
        }
    }
}
