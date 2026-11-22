using UnityEngine;

namespace Stormfall
{
    public partial class StormHUD
    {
        public bool inventoryOpen,opticPickerOpen;
        Texture2D dangerDisc;
        void ProtectionStatus(float x,float y,float w,bool helmet)
        {
            var p=g.player;int level=helmet?p.helmetLevel:p.vestLevel;float remaining=helmet?p.helmetDurability:p.vestDurability;
            float max=EquipmentRules.MaxDurability(helmet,level);float fraction=max>0?remaining/max:0;
            Color c=level==0?Muted:fraction<.25f?StormUITheme.Red:level==3?Amber:Cyan;
            ui.Panel(new Rect(x,y,w,36),new Color(.025f,.04f,.05f,.85f));ui.Icon(new Rect(x+6,y+5,20,20),helmet?"helmet":"vest",c);
            Label(x+31,y+3,w-34,23,(helmet?"头盔":"防弹衣")+(level>0?" Lv"+level+"  "+Mathf.CeilToInt(remaining)+"/"+Mathf.RoundToInt(max):" · 未装备"),w>300?15:11,c,true);
            Bar(new Rect(x+31,y+28,w-41,4),fraction,c);
        }
        void RedZoneWarning()
        {
            var zone=g.redZone;if(!g.InMatch||!zone||!zone.Active)return;
            bool inside=g.player&&zone.Contains(g.player.transform.position);
            float x=width*.5f-225,y=g.TacticalMapOpen||g.InventoryOpen?65:130;
            ui.Panel(new Rect(x,y,450,32),new Color(.32f,.035f,.025f,.91f));
            ui.Label(new Rect(x+8,y+3,434,27),(inside?"身处轰炸区 · ":"红色轰炸区 · ")+(zone.Bombing?"轰炸中 ":"倒计时 ")+Mathf.CeilToInt(zone.Remaining)+" s"+(inside?" · 进入完整屋顶下":" · 查看地图避让"),13,White,true,TextAnchor.MiddleCenter);
        }
        void DrawRedZone(Rect mapRect)
        {
            if(!g.InMatch||!g.redZone||!g.redZone.Active)return;
            if(!dangerDisc){const int n=128;dangerDisc=new Texture2D(n,n,TextureFormat.RGBA32,false);var pixels=new Color[n*n];for(int y=0;y<n;y++)for(int x=0;x<n;x++){float d=Vector2.Distance(new Vector2(x,y),new Vector2(63.5f,63.5f));pixels[y*n+x]=new Color(1,1,1,Mathf.Clamp01(63.5f-d));}dangerDisc.SetPixels(pixels);dangerDisc.Apply();}
            var zone=g.redZone;Vector2 p=MapPoint(mapRect,zone.Center);float radius=zone.Radius/IslandWorld.WorldSize*mapRect.width;
            GUI.color=new Color(.95f,.06f,.025f,.35f);GUI.DrawTexture(new Rect(p.x-radius,p.y-radius,radius*2,radius*2),dangerDisc);GUI.color=Color.white;
            Circle(p,radius,new Color(1,.15f,.08f),2,64);
        }
        void Backpack()
        {
            var p=g.player;p.SaveWeaponSlot();float panelWidth=Mathf.Min(1120,width-48),x=(width-panelWidth)*.5f;
            float left=panelWidth*.55f,rightX=x+left+24,rightWidth=panelWidth-left-48;
            Box(new Rect(0,0,width,900),new Color(0,0,0,.38f));
            ui.Panel(new Rect(x,74,panelWidth,752),new Color(.022f,.032f,.042f,.98f));
            Label(x+24,95,600,42,"背包 / 装备管理",28,White,true);
            if(ui.Button(new Rect(x+panelWidth-162,99,138,36),"关闭 [Tab]","bag-close"))inventoryOpen=false;
            Label(x+24,148,panelWidth-48,25,"两把主武器 + 一把手枪  ·  对局继续进行  ·  丢弃的武器留在脚边",16,Muted);
            Label(x+24,192,left-24,28,"携带武器",20,White,true);
            for(int i=0;i<3;i++)
            {
                var slot=p.weaponSlots[i];float y=233+i*146;bool selected=i==p.SelectedWeaponSlot&&!slot.Empty;
                ui.Panel(new Rect(x+24,y,left-24,132),selected?new Color(.13f,.18f,.19f):new Color(.06f,.083f,.10f));
                if(selected)Box(new Rect(x+24,y,4,132),Amber);
                string name=slot.Empty?(i==2?"手枪槽 · 空":"主武器槽 · 空"):Weapon.All[slot.index].name;
                Label(x+40,y+10,left-185,33,(i+1)+"  "+name,23,selected?Amber:White,true);
                if(slot.Empty){Label(x+40,y+62,left-60,25,"拾取对应武器后放入此槽位",16,Muted);continue;}
                var gun=Weapon.All[slot.index];string optic=EquipmentRules.BuiltInZoom(gun)>0?"内置瞄准镜":EquipmentRules.OpticNames[(int)slot.optic];
                Label(x+40,y+50,left-60,25,"弹匣 "+slot.rounds+" / "+gun.capacity+"    备弹 "+p.reserves[(int)gun.ammunition]+"    "+Weapon.AmmoNames[(int)gun.ammunition],17,White);
                Label(x+40,y+91,left-280,25,"瞄准镜："+optic,17,Cyan);
                if(ui.Button(new Rect(x+left-132,y+10,116,32),selected?"当前使用":"切换使用","bag-gun-"+i,false,selected))p.SelectWeaponSlot(i);
                if(ui.Button(new Rect(x+left-222,y+86,104,34),"配置瞄准镜","bag-sight-"+i)){p.SelectWeaponSlot(i);inventoryOpen=false;opticPickerOpen=true;}
                if(ui.Button(new Rect(x+left-106,y+86,90,34),"丢弃","bag-drop-"+i))p.DropWeaponSlot(i);
            }
            Label(rightX,192,rightWidth,28,"防护装备",20,White,true);
            ProtectionStatus(rightX,233,rightWidth,false);ProtectionStatus(rightX,276,rightWidth,true);
            Label(rightX,334,rightWidth,28,"弹药 / 按口径共享",20,White,true);
            for(int i=0;i<6;i++)
            {
                float xx=rightX+i%2*(rightWidth*.5f),yy=375+i/2*41;
                Label(xx,yy,rightWidth*.5f-65,29,Weapon.AmmoNames[i],17,White);
                Label(xx+rightWidth*.5f-64,yy,60,29,p.reserves[i].ToString(),19,p.reserves[i]>0?Amber:Muted,true);
            }
            Label(rightX,515,rightWidth,28,"补给与投掷物",20,White,true);
            bool enabled=GUI.enabled;
            GUI.enabled=enabled&&p.medkits>0;if(ui.Button(new Rect(rightX,555,rightWidth*.5f-6,42),"急救包 ×"+p.medkits+" [H]","bag-med"))p.RequestTreatment(0);
            GUI.enabled=enabled&&p.cells>0;if(ui.Button(new Rect(rightX+rightWidth*.5f+6,555,rightWidth*.5f-6,42),"电池 ×"+p.cells+" [Q]","bag-cell"))p.RequestTreatment(2);
            GUI.enabled=enabled&&p.bandages>0;if(ui.Button(new Rect(rightX,605,rightWidth*.5f-6,42),"绷带 ×"+p.bandages+" [T]","bag-bandage"))p.RequestTreatment(1);
            GUI.enabled=enabled;Label(rightX+rightWidth*.5f+6,614,rightWidth*.5f-6,28,"手雷 ×"+p.grenades+" [G]",18,White);
            Label(x+24,687,left-24,28,"备用瞄准镜",19,White,true);
            string sights="";for(int i=1;i<8;i++)if(p.optics[i]>0)sights+=(sights.Length>0?"   /   ":"")+EquipmentRules.OpticNames[i]+" ×"+p.optics[i];
            // Wrap long inventories rather than compressing seven tiny installation buttons.
            ui.Label(new Rect(x+24,727,left-24,65),sights.Length>0?sights:"暂无备用镜 · O 打开瞄准镜管理",16,White,wrap:true);
            Label(rightX,687,rightWidth,28,"夜视仪",19,White,true);
            GUI.enabled=enabled&&g.NightActive&&p.hasNightVision;
            if(ui.Button(new Rect(rightX,727,rightWidth,42),!p.hasNightVision?"未装备 · 昼夜模式物资点可拾取":!g.NightActive?"已携带 · 日间停用":g.NightVisionActive?"已开启 · 点击关闭 [N]":"已关闭 · 点击开启 [N]","bag-night",false,g.NightVisionActive))g.ToggleNightVision();
            GUI.enabled=enabled;
            if(g.toastTime>0)ui.Label(new Rect(x+24,837,panelWidth-48,35),g.toast,18,Amber,false,TextAnchor.MiddleCenter);
        }
        void OpticPicker()
        {
            var p=g.player;p.SaveWeaponSlot();float x=width*.5f-330;
            ui.Panel(new Rect(x,160,660,557),new Color(.025f,.04f,.05f,.96f));
            Label(x+24,181,470,34,"选择瞄准镜",24,White,true);
            if(ui.Button(new Rect(x+502,180,134,34),"关闭 [O]","optic-close"))opticPickerOpen=false;
            Label(x+24,222,610,23,"先选择武器，再点瞄准镜。对局继续，旧镜保留在背包。",13,Muted);
            for(int i=0;i<3;i++)
            {
                var slot=p.weaponSlots[i];bool enabled=GUI.enabled;GUI.enabled=enabled&&!slot.Empty;
                if(ui.Button(new Rect(x+24+i*206,260,198,42),(i+1)+" "+(slot.Empty?"空槽":Weapon.All[slot.index].name),"optic-gun-"+i,false,i==p.SelectedWeaponSlot))p.SelectWeaponSlot(i);
                GUI.enabled=enabled;
            }
            Label(x+24,318,610,26,p.HasWeapon?"正在设置："+p.Current.name+"  ·  当前："+p.ScopeName:"请先装备武器",15,Amber,true);
            for(int i=0;i<8;i++)
            {
                Optic optic=(Optic)i;bool fixedSight=p.HasWeapon&&EquipmentRules.BuiltInZoom(p.Current)>0;
                bool installed=p.HasWeapon&&!fixedSight&&p.CurrentOptic==optic;
                bool compatible=p.HasWeapon&&!fixedSight&&EquipmentRules.Compatible(p.Current,optic);
                string status=fixedSight?"内置镜不可更换":installed?"已安装":!compatible?"不兼容":i==0?"卸下至背包":p.optics[i]>0?"库存 ×"+p.optics[i]:"无库存";
                bool enabled=GUI.enabled;GUI.enabled=enabled&&compatible&&!installed&&(i==0||p.optics[i]>0);
                if(ui.Button(new Rect(x+24+i%2*309,361+i/2*63,301,52),EquipmentRules.OpticNames[i]+" · "+status,"optic-select-"+i,false,installed))
                {if(p.MountOptic(optic))g.Toast(p.Current.name+" 已切换为 "+p.ScopeName);}
                GUI.enabled=enabled;
            }
            Label(x+24,630,610,22,"拾取新镜不会覆盖已安装的镜；每个武器槽单独保存。",12,Muted);
            if(g.toastTime>0)Label(x+24,668,610,25,g.toast,13,Amber);
        }
    }
}
