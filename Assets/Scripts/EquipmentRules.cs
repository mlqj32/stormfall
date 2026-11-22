using UnityEngine;

namespace Stormfall
{
    public enum Optic { None, RedDot, Holographic, X2, X3, X4, X6, X8 }

    public static class EquipmentRules
    {
        public static readonly LootKind[] Items={LootKind.Vest1,LootKind.Vest2,LootKind.Vest3,LootKind.Helmet1,LootKind.Helmet2,LootKind.Helmet3,LootKind.RedDot,LootKind.Holographic,LootKind.Scope2,LootKind.Scope3,LootKind.Scope4,LootKind.Scope6,LootKind.Scope8};
        public static readonly int[] Weights={15,12,4,15,12,4,10,8,7,5,4,3,1};
        public static readonly string[] OpticNames={"机械瞄具","红点瞄准镜","全息瞄准镜","2倍镜","3倍镜","4倍镜","6倍镜","8倍镜"};
        public static bool IsVest(LootKind k)=>k>=LootKind.Vest1&&k<=LootKind.Vest3;
        public static bool IsHelmet(LootKind k)=>k>=LootKind.Helmet1&&k<=LootKind.Helmet3;
        public static bool IsProtection(LootKind k)=>IsVest(k)||IsHelmet(k);
        public static bool IsOptic(LootKind k)=>k>=LootKind.RedDot&&k<=LootKind.Scope8;
        public static bool IsEquipment(LootKind k)=>IsProtection(k)||IsOptic(k);
        public static int Level(LootKind k)=>IsVest(k)?(int)k-(int)LootKind.Vest1+1:IsHelmet(k)?(int)k-(int)LootKind.Helmet1+1:0;
        public static Optic Scope(LootKind k)=>IsOptic(k)?(Optic)((int)k-(int)LootKind.RedDot+1):Optic.None;
        public static LootKind ScopeLoot(Optic optic)=>(LootKind)((int)LootKind.RedDot+(int)optic-1);
        public static LootKind ProtectionLoot(bool helmet,int level)=>(LootKind)((int)(helmet?LootKind.Helmet1:LootKind.Vest1)+level-1);
        public static float MaxDurability(bool helmet,int level)=>level<1||level>3?0:helmet?(level==1?80:level==2?150:230):(level==1?200:level==2?220:250);
        public static float Reduction(int level)=>level==1?.30f:level==2?.40f:level==3?.55f:0;
        public static float Zoom(Optic optic)=>optic==Optic.X2?2:optic==Optic.X3?3:optic==Optic.X4?4:optic==Optic.X6?6:optic==Optic.X8?8:1;
        public static string Name(LootKind k)=>IsProtection(k)?Level(k)+"级"+(IsHelmet(k)?"头盔":"防弹衣"):OpticNames[(int)Scope(k)];
        public static float BuiltInZoom(Weapon w)=>w.loot==LootKind.VSS?4:w.loot==LootKind.Win94?2.7f:0;
        public static bool Compatible(Weapon w,Optic optic)
        {
            if((int)optic<0||(int)optic>7)return false;
            if(optic==Optic.None)return true;
            if(BuiltInZoom(w)>0)return false;
            if(w.loot==LootKind.S686||w.loot==LootKind.S1897||w.loot==LootKind.SawedOff||w.loot==LootKind.R1895)return false;
            if(optic==Optic.X8)return w.category==WeaponClass.DMR||w.category==WeaponClass.Sniper;
            if(w.category==WeaponClass.Pistol||w.loot==LootKind.UZI||w.loot==LootKind.Thompson)return Zoom(optic)==1;
            return true;
        }
        public const float HipFieldOfView=78,AdsFieldOfView=60;
        public static float FieldOfView(float zoom)=>2*Mathf.Atan(Mathf.Tan(AdsFieldOfView*Mathf.Deg2Rad*.5f)/Mathf.Max(1,zoom))*Mathf.Rad2Deg;
        public static float ReflexHeight(Weapon w)=>w.category==WeaponClass.Pistol?.23f:w.loot==LootKind.M16A4||w.loot==LootKind.Thompson?.4f:w.loot==LootKind.DP28?.34f:.32f;
        // Wear is based on incoming damage; the last fraction of durability only protects that fraction of a hit.
        public static float Protect(float damage,int level,ref float durability)
        {
            damage=Mathf.Max(0,damage);float covered=Mathf.Min(damage,Mathf.Max(0,durability));
            durability=Mathf.Max(0,durability-damage);return damage-covered*Reduction(level);
        }
    }
}
