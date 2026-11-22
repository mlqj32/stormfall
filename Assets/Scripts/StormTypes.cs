using System;
using UnityEngine;

namespace Stormfall
{
    public enum MatchState { Menu, Dropping, Playing, Finished }
    public enum LootKind { Ammo, Medkit, Shield, Rifle, SMG, Sniper, Shotgun, Upgrade, Grenade, RetiredStrike, M416, SCARL, Vector, Mini14, Kar98k, AWM, M249, DP28, S686, P92, Ammo762, Ammo45, Ammo556, Ammo12, Ammo9, Ammo300, M16A4, Groza, AUG, QBZ, M762, MK47, G36C, VSS, Mk14, SLR, QBU, M24, Win94, UZI, Thompson, Bizon, S1897, DBS, MG3, P1911, R1895, P18C, R45, SawedOff, Skorpion, LeeEnfield, Vest1, Vest2, Vest3, Helmet1, Helmet2, Helmet3, RedDot, Holographic, Scope2, Scope3, Scope4, Scope6, Scope8, NightVision, Bandage }
    public enum WeaponClass { Assault, SMG, DMR, Shotgun, Sniper, LMG, Pistol }
    public enum AmmoType { Seven62, ACP45, Five56, Shell12, Nine9, Magnum300 }

    [Serializable]
    public class Weapon
    {
        public string name;
        public WeaponClass category;
        public AmmoType ammunition;
        public LootKind loot;
        public float groundWeight;
        public string officialId,officialSource;
        public int burstCount=1,airdropWeight;
        public float burstPause=.25f;
        public bool automaticOverride;
        public static int SelectAirdrop(float roll)
        {
            int total=0;foreach(var w in All)total+=w.airdropWeight;
            float ticket=Mathf.Clamp(roll,0,.999999f)*total;
            for(int i=0;i<All.Length;i++){ticket-=All[i].airdropWeight;if(ticket<0)return i;}
            throw new InvalidOperationException("Empty airdrop weapon pool");
        }
        public bool Scoped=>category==WeaponClass.DMR||category==WeaponClass.Sniper;
        public bool Automatic=>burstCount==1&&(automaticOverride||category==WeaponClass.Assault||category==WeaponClass.SMG||category==WeaponClass.LMG);
        public int StartingReserve=>category==WeaponClass.LMG?capacity:capacity*2;
        public static readonly string[] ClassNames={"步枪","冲锋枪","射手","霰弹","栓狙","机枪","手枪"};
        public static readonly string[] AmmoNames={"7.62mm",".45 ACP","5.56mm","12号霰弹","9mm",".300马格南"};
        public static readonly int[] AmmoPack={60,60,60,12,60,10};
        public static int FromLoot(LootKind kind){for(int i=0;i<All.Length;i++)if(All[i].loot==kind)return i;return -1;}
        public static bool IsAmmo(LootKind kind)=>kind==LootKind.Ammo||kind>=LootKind.Ammo762&&kind<=LootKind.Ammo300;
        public static LootKind AmmoLoot(AmmoType type)=>(LootKind)((int)LootKind.Ammo762+(int)type);
        public static bool Compatible(LootKind kind,AmmoType type)=>kind==LootKind.Ammo||kind==AmmoLoot(type);
        public static int AmmoQuantity(LootKind kind,AmmoType type)=>kind==LootKind.Ammo?(type==AmmoType.Magnum300?0:type==AmmoType.Shell12?12:90):Compatible(kind,type)?AmmoPack[(int)type]:0;
        public float damage, interval, reload, spread, range;
        public int capacity, pellets;
        public float falloffStart, falloffEnd, minimumDamage, botRange;
        // One pellet's damage. Shotguns must apply protection separately per pellet.
        public float HeadshotMultiplier=>ammunition==AmmoType.Shell12?1.5f:category==WeaponClass.Sniper?2.5f:category==WeaponClass.DMR?2.35f:category==WeaponClass.Assault||category==WeaponClass.LMG?2.3f:2f;
        public float DamageAtDistance(float distance)
        {return float.IsNaN(distance)||distance>range?0:damage*Mathf.Lerp(1,minimumDamage,Mathf.InverseLerp(falloffStart,falloffEnd,Mathf.Max(0,distance)));}
        public float HitDamage(float distance,bool head)=>DamageAtDistance(distance)*(head?HeadshotMultiplier:1);
        public Color color;
        public Weapon(string n,float d,float i,float r,float s,float distance,int c,int p,Color col,float start,float end,float minimum,float engagement)
        { name=n;damage=d;interval=i;reload=r;spread=s;range=distance;capacity=c;pellets=p;color=col;falloffStart=start;falloffEnd=end;minimumDamage=minimum;botRange=engagement; }
        public static readonly Weapon[] All = {
            new Weapon("AKM", 47f, .105f, 1.9f, .6f, 600f, 30, 1, new Color(.15f,.9f,1), 100f, 450f, 0.65f, 105){category=WeaponClass.Assault,ammunition=AmmoType.Seven62,loot=LootKind.Rifle,groundWeight=8f,officialId="101001"},
            new Weapon("UMP45", 41f, .065f, 1.45f, 1.15f, 200f, 25, 1, new Color(.35f,1,.65f), 40f, 160f, 0.45f, 55){category=WeaponClass.SMG,ammunition=AmmoType.ACP45,loot=LootKind.SMG,groundWeight=5f,officialId="102002"},
            new Weapon("SKS", 53f, .58f, 2.4f, .15f, 1000f, 10, 1, new Color(.8f,.45f,1), 150f, 800f, 0.7f, 140){category=WeaponClass.DMR,ammunition=AmmoType.Seven62,loot=LootKind.Sniper,groundWeight=4f,officialId="103004"},
            new Weapon("S12K", 22f, .82f, 2.3f, 3.2f, 70f, 5, 9, new Color(1,.65f,.16f), 10f, 45f, 0.12f, 28){category=WeaponClass.Shotgun,ammunition=AmmoType.Shell12,loot=LootKind.Shotgun,groundWeight=2f,officialId="104003"},
            new Weapon("M416", 41f, .085f, 2.1f, .48f, 600f, 30, 1, Color.cyan, 110f, 450f, 0.65f, 105){category=WeaponClass.Assault,ammunition=AmmoType.Five56,loot=LootKind.M416,groundWeight=8f,officialId="101004"},
            new Weapon("SCAR-L", 41f, .095f, 2.2f, .52f, 600f, 30, 1, Color.cyan, 110f, 450f, 0.65f, 105){category=WeaponClass.Assault,ammunition=AmmoType.Five56,loot=LootKind.SCARL,groundWeight=5f,officialId="101003"},
            new Weapon("Vector", 31f, .055f, 1.6f, .95f, 180f, 19, 1, Color.green, 35f, 140f, 0.4f, 50){category=WeaponClass.SMG,ammunition=AmmoType.Nine9,loot=LootKind.Vector,groundWeight=4f,officialId="102003"},
            new Weapon("Mini14", 46f, .35f, 2.4f, .2f, 900f, 20, 1, new Color(.8f,.45f,1), 150f, 700f, 0.7f, 130){category=WeaponClass.DMR,ammunition=AmmoType.Five56,loot=LootKind.Mini14,groundWeight=4f,officialId="103006"},
            new Weapon("Kar98k", 79f, 1.6f, 3.8f, .1f, 1200f, 5, 1, new Color(.8f,.45f,1), 250f, 1000f, 0.8f, 140){category=WeaponClass.Sniper,ammunition=AmmoType.Seven62,loot=LootKind.Kar98k,groundWeight=1.5f,officialId="103001"},
            new Weapon("AWM", 120f, 2f, 4.2f, .075f, 1400f, 5, 1, Color.yellow, 300f, 1200f, 0.85f, 140){category=WeaponClass.Sniper,ammunition=AmmoType.Magnum300,loot=LootKind.AWM,groundWeight=0f,officialId="103003",airdropWeight=4},
            new Weapon("M249", 45f, .085f, 6.2f, .9f, 650f, 100, 1, new Color(1,.8f,.3f), 100f, 500f, 0.6f, 100){category=WeaponClass.LMG,ammunition=AmmoType.Five56,loot=LootKind.M249,groundWeight=2f,officialId="105001",airdropWeight=1},
            new Weapon("DP-28", 51f, .11f, 5.2f, .75f, 650f, 47, 1, new Color(1,.8f,.3f), 110f, 520f, 0.65f, 110){category=WeaponClass.LMG,ammunition=AmmoType.Seven62,loot=LootKind.DP28,groundWeight=4f,officialId="105002"},
            new Weapon("S686", 26f, .28f, 2.6f, 3.1f, 70f, 2, 9, new Color(1,.65f,.16f), 10f, 45f, 0.12f, 28){category=WeaponClass.Shotgun,ammunition=AmmoType.Shell12,loot=LootKind.S686,groundWeight=2f,officialId="104001"},
            new Weapon("P92", 35f, .22f, 1.4f, 1.1f, 120f, 15, 1, Color.white, 20f, 100f, 0.4f, 30){category=WeaponClass.Pistol,ammunition=AmmoType.Nine9,loot=LootKind.P92,groundWeight=1.5f,officialId="106001"},
            new Weapon("M16A4", 43f, 0.075f, 2.2f, 0.45f, 650f, 30, 1, Color.white, 120f, 500f, 0.65f, 105f){category=WeaponClass.Assault,ammunition=AmmoType.Five56,loot=LootKind.M16A4,groundWeight=5f,officialId="101002",burstCount=3,burstPause=.26f},
            new Weapon("Groza", 47f, 0.08f, 2.8f, 0.8f, 600f, 30, 1, Color.white, 90f, 450f, 0.65f, 100f){category=WeaponClass.Assault,ammunition=AmmoType.Seven62,loot=LootKind.Groza,groundWeight=0f,officialId="101005",airdropWeight=3},
            new Weapon("AUG", 41f, 0.09f, 3f, 0.4f, 650f, 30, 1, Color.white, 110f, 500f, 0.65f, 110f){category=WeaponClass.Assault,ammunition=AmmoType.Five56,loot=LootKind.AUG,groundWeight=0f,officialId="101006",airdropWeight=3},
            new Weapon("QBZ", 41f, 0.095f, 3f, 0.5f, 600f, 30, 1, Color.white, 110f, 450f, 0.65f, 105f){category=WeaponClass.Assault,ammunition=AmmoType.Five56,loot=LootKind.QBZ,groundWeight=4f,officialId="101007"},
            new Weapon("M762", 46f, 0.086f, 2.5f, 0.8f, 600f, 30, 1, Color.white, 90f, 450f, 0.65f, 105f){category=WeaponClass.Assault,ammunition=AmmoType.Seven62,loot=LootKind.M762,groundWeight=5f,officialId="101008"},
            new Weapon("MK47", 49f, 0.1f, 2.4f, 0.5f, 650f, 20, 1, Color.white, 120f, 500f, 0.65f, 115f){category=WeaponClass.Assault,ammunition=AmmoType.Seven62,loot=LootKind.MK47,groundWeight=3f,officialId="101009",burstCount=2,burstPause=.32f},
            new Weapon("G36C", 41f, 0.09f, 2.4f, 0.48f, 600f, 30, 1, Color.white, 110f, 450f, 0.65f, 105f){category=WeaponClass.Assault,ammunition=AmmoType.Five56,loot=LootKind.G36C,groundWeight=3f,officialId="101010"},
            new Weapon("VSS", 41f, 0.1f, 2.8f, 0.45f, 450f, 10, 1, Color.white, 60f, 300f, 0.6f, 80f){category=WeaponClass.DMR,ammunition=AmmoType.Nine9,loot=LootKind.VSS,groundWeight=2f,officialId="103005",automaticOverride=true},
            new Weapon("Mk14", 61f, 0.14f, 3.2f, 0.65f, 1000f, 10, 1, Color.white, 160f, 800f, 0.7f, 135f){category=WeaponClass.DMR,ammunition=AmmoType.Seven62,loot=LootKind.Mk14,groundWeight=0f,officialId="103007",automaticOverride=true,airdropWeight=2},
            new Weapon("SLR", 58f, 0.48f, 3f, 0.22f, 1000f, 10, 1, Color.white, 160f, 800f, 0.7f, 140f){category=WeaponClass.DMR,ammunition=AmmoType.Seven62,loot=LootKind.SLR,groundWeight=2f,officialId="103009"},
            new Weapon("QBU", 48f, 0.4f, 2.6f, 0.18f, 900f, 10, 1, Color.white, 150f, 700f, 0.7f, 130f){category=WeaponClass.DMR,ammunition=AmmoType.Five56,loot=LootKind.QBU,groundWeight=2f,officialId="103010"},
            new Weapon("M24", 84f, 1.8f, 4f, 0.1f, 1200f, 5, 1, Color.white, 250f, 1000f, 0.8f, 140f){category=WeaponClass.Sniper,ammunition=AmmoType.Seven62,loot=LootKind.M24,groundWeight=1f,officialId="103002"},
            new Weapon("win94", 66f, 1.1f, 3.5f, 0.18f, 700f, 8, 1, Color.white, 120f, 480f, 0.65f, 115f){category=WeaponClass.Sniper,ammunition=AmmoType.ACP45,loot=LootKind.Win94,groundWeight=.5f,officialId="103008"},
            new Weapon("UZI", 26f, 0.05f, 2.1f, 1.4f, 180f, 25, 1, Color.white, 30f, 140f, 0.4f, 45f){category=WeaponClass.SMG,ammunition=AmmoType.Nine9,loot=LootKind.UZI,groundWeight=4f,officialId="102001"},
            new Weapon("汤姆逊", 40f, 0.085f, 2.5f, 1.15f, 220f, 30, 1, Color.white, 45f, 180f, 0.45f, 55f){category=WeaponClass.SMG,ammunition=AmmoType.ACP45,loot=LootKind.Thompson,groundWeight=3f,officialId="102004"},
            new Weapon("野牛冲锋枪", 35f, 0.09f, 2.8f, 1.05f, 200f, 53, 1, Color.white, 40f, 160f, 0.45f, 55f){category=WeaponClass.SMG,ammunition=AmmoType.Nine9,loot=LootKind.Bizon,groundWeight=3f,officialId="102005"},
            new Weapon("S1897", 25f, 0.95f, 3.2f, 3f, 70f, 5, 9, Color.white, 10f, 45f, 0.12f, 28f){category=WeaponClass.Shotgun,ammunition=AmmoType.Shell12,loot=LootKind.S1897,groundWeight=2f,officialId="104002"},
            new Weapon("DBS", 24f, 0.45f, 4.6f, 3.1f, 70f, 14, 9, Color.white, 10f, 45f, 0.12f, 28f){category=WeaponClass.Shotgun,ammunition=AmmoType.Shell12,loot=LootKind.DBS,groundWeight=2f,officialId="104004"},
            new Weapon("MG3轻机枪", 40f, 0.07f, 6.8f, 1.05f, 650f, 75, 1, Color.white, 100f, 500f, 0.6f, 110f){category=WeaponClass.LMG,ammunition=AmmoType.Seven62,loot=LootKind.MG3,groundWeight=0f,officialId="105003",airdropWeight=2},
            new Weapon("P1911", 41f, 0.27f, 1.6f, 0.9f, 120f, 7, 1, Color.white, 20f, 100f, 0.4f, 35f){category=WeaponClass.Pistol,ammunition=AmmoType.ACP45,loot=LootKind.P1911,groundWeight=1.2f,officialId="106002"},
            new Weapon("R1895", 55f, 0.65f, 4.5f, 0.8f, 180f, 7, 1, Color.white, 30f, 140f, 0.5f, 40f){category=WeaponClass.Pistol,ammunition=AmmoType.Seven62,loot=LootKind.R1895,groundWeight=1f,officialId="106003"},
            new Weapon("P18C", 23f, 0.07f, 1.5f, 1.4f, 110f, 17, 1, Color.white, 15f, 80f, 0.35f, 30f){category=WeaponClass.Pistol,ammunition=AmmoType.Nine9,loot=LootKind.P18C,groundWeight=1f,officialId="106004",automaticOverride=true},
            new Weapon("R45", 55f, 0.5f, 2.7f, 0.75f, 180f, 6, 1, Color.white, 30f, 140f, 0.5f, 40f){category=WeaponClass.Pistol,ammunition=AmmoType.ACP45,loot=LootKind.R45,groundWeight=1f,officialId="106005"},
            new Weapon("短管霰弹枪", 20f, 0.3f, 2.2f, 4f, 45f, 2, 8, Color.white, 6f, 30f, 0.1f, 20f){category=WeaponClass.Pistol,ammunition=AmmoType.Shell12,loot=LootKind.SawedOff,groundWeight=1f,officialId="106006"},
            new Weapon("蝎式手枪", 22f, 0.075f, 2f, 1.3f, 110f, 20, 1, Color.white, 15f, 80f, 0.35f, 35f){category=WeaponClass.Pistol,ammunition=AmmoType.Nine9,loot=LootKind.Skorpion,groundWeight=1.3f,officialId="106008",automaticOverride=true},
            new Weapon("李-恩菲尔德", 76f, .95f, 3.3f, .14f, 1100f, 10, 1, new Color(.8f,.45f,1), 220f, 850f, 0.78f, 130f){category=WeaponClass.Sniper,ammunition=AmmoType.Seven62,loot=LootKind.LeeEnfield,groundWeight=1f,officialSource="https://gp.qq.com/"}
        };
    }

    public static class Rules
    {
        public static readonly float[] Radii={3900,2800,1700,850,350,110,0};
        public static readonly float[] Holds={180,150,120,80,50,30};
        public static readonly float[] Moves={180,160,140,100,80,50};
        public static float ZoneDamage(int phase) { return 2f+phase*2.4f; }
        public static float DamageAfterArmor(float incoming,ref float armor)
        { float absorbed=Mathf.Min(armor,incoming*.72f);armor-=absorbed;return incoming-absorbed; }
        public static bool Inside(Vector3 p,Vector2 center,float radius)
        { return (new Vector2(p.x,p.z)-center).sqrMagnitude<=radius*radius; }
        public static string LootName(LootKind k)
        {
            if(k==LootKind.NightVision)return "夜视仪";
            if(EquipmentRules.IsEquipment(k))return EquipmentRules.Name(k);
            int weapon=Weapon.FromLoot(k);if(weapon>=0)return Weapon.All[weapon].name;
            if(k>=LootKind.Ammo762&&k<=LootKind.Ammo300){int index=(int)k-(int)LootKind.Ammo762;return Weapon.AmmoNames[index]+" +"+Weapon.AmmoPack[index];}
            switch(k){case LootKind.Ammo:return "通用弹药箱（不含 .300）";case LootKind.Medkit:return "急救包 +1（恢复75）";case LootKind.Bandage:return "绷带 +1（恢复25）";
            case LootKind.Shield:return "护盾电池 +1";case LootKind.Rifle:return Weapon.All[0].name;
            case LootKind.SMG:return Weapon.All[1].name;case LootKind.Sniper:return Weapon.All[2].name;
            case LootKind.Shotgun:return Weapon.All[3].name;case LootKind.Upgrade:return "枪械增幅器";
            case LootKind.Grenade:return "破片手雷 +2";default:return "已停用物品";}
        }
    }
}
