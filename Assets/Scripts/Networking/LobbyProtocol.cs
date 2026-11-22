using System;

namespace Stormfall
{
    [Serializable] public class LobbyMember { public string id,name;public int slot,team,model;public bool online,ready; }
    [Serializable] public class LobbyRoom { public string code,host,rule;public int capacity,teamSize,map,mode;public bool playing;public LobbyMember[] members; }
    [Serializable] public class LobbyPacket : LobbyRoom
    {
        public string type,q,id,token,name,target,note,data;
        public bool ok,ready;public int model,seed,seq;
        public LobbyMember[] users,friends,requests;public LobbyRoom[] rooms;
    }
    [Serializable] public class MatchInputFrame
    {
        public int seq,held,down,mouse,mouseDown;public float x,y,yaw,pitch,scroll;public bool thirdPerson;
    }
    [Serializable] public class NetworkActorState
    {
        public int id,model,team,stage,kills,weapon=-1;public float x,y,z,yaw,pitch,vx,vy,vz,health,armor;
        public bool dead,active,crouching,prone,aiming;
        public PlayerNetworkInventory inventory;
    }
    [Serializable] public class NetworkWorldState
    {
        public int tick,state,phase,winnerTeam=-1;public float elapsed,zoneClock,zoneX,zoneY,zoneRadius,nextX,nextY,nextRadius,flightClock;
        public bool staging,finished;public int[] scores;
        public NetworkActorState[] actors;public NetworkLootState[] loot;public NetworkVehicleState[] vehicles;
    }
    [Serializable] public class NetworkLootState
    {public int id,kind,rounds,reserve,quantity,ammo,optic;public float x,y,z,durability;public bool available;}
    [Serializable] public class NetworkVehicleState
    {public int id,driver=-1;public float x,y,z,rx,ry,rz,health,fuel,speed;public bool wrecked;}
    [Serializable] public class PlayerNetworkInventory
    {
        public bool hands;public int weapon,selected,medkits,bandages,cells,grenades,upgrade;
        public int vestLevel,helmetLevel;public float vestDurability,helmetDurability;
        public int[] magazines,reserves,optics,mounted;public bool[] owned;public CarriedWeapon[] slots;
    }
}
