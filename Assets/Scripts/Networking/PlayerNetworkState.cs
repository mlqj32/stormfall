using System;
using System.Linq;
using UnityEngine;

namespace Stormfall
{
    public partial class PlayerAgent
    {
        public void ApplyNetworkStance(bool crawl,bool crouch,bool aim){prone=crawl;crouching=crouch;aiming=aim;}
        public PlayerNetworkInventory CaptureNetworkInventory()=>new PlayerNetworkInventory{
            hands=handsSelected,weapon=weaponIndex,selected=SelectedWeaponSlot,medkits=medkits,bandages=bandages,cells=cells,grenades=grenades,upgrade=upgrade,
            vestLevel=vestLevel,helmetLevel=helmetLevel,vestDurability=vestDurability,helmetDurability=helmetDurability,
            magazines=(int[])magazines.Clone(),reserves=(int[])reserves.Clone(),optics=(int[])optics.Clone(),owned=(bool[])owned.Clone(),
            mounted=mountedOptics.Select(o=>(int)o).ToArray(),slots=weaponSlots.Select(s=>new CarriedWeapon{index=s.index,rounds=s.rounds,optic=s.optic}).ToArray()};
        public void ApplyNetworkInventory(PlayerNetworkInventory state)
        {
            if(state==null)return;
            Optic previousOptic=CurrentOptic;bool previousHands=handsSelected;
            bool change=weaponIndex!=state.weapon||owned[weaponIndex]!=(state.owned!=null&&state.weapon>=0&&state.weapon<state.owned.Length&&state.owned[state.weapon]);
            weaponIndex=Mathf.Clamp(state.weapon,0,Weapon.All.Length-1);SelectedWeaponSlot=state.selected;
            medkits=state.medkits;bandages=state.bandages;cells=state.cells;grenades=state.grenades;upgrade=state.upgrade;
            vestLevel=state.vestLevel;helmetLevel=state.helmetLevel;vestDurability=state.vestDurability;helmetDurability=state.helmetDurability;
            if(state.magazines!=null)Array.Copy(state.magazines,magazines,Math.Min(state.magazines.Length,magazines.Length));
            if(state.reserves!=null)Array.Copy(state.reserves,reserves,Math.Min(state.reserves.Length,reserves.Length));
            if(state.optics!=null)Array.Copy(state.optics,optics,Math.Min(state.optics.Length,optics.Length));
            if(state.owned!=null)Array.Copy(state.owned,owned,Math.Min(state.owned.Length,owned.Length));
            if(state.mounted!=null)for(int i=0;i<Math.Min(state.mounted.Length,mountedOptics.Length);i++)mountedOptics[i]=(Optic)state.mounted[i];
            if(state.slots!=null)for(int i=0;i<Math.Min(state.slots.Length,weaponSlots.Length);i++){weaponSlots[i].index=state.slots[i].index;weaponSlots[i].rounds=state.slots[i].rounds;weaponSlots[i].optic=state.slots[i].optic;}
            handsSelected=state.hands;
            if(change){ChangeModel();EquipVisual(weaponIndex);worldWeaponRenderers=gun.GetComponentsInChildren<Renderer>(true);RefreshOpticVisual();}
            else if(previousOptic!=CurrentOptic||previousHands!=handsSelected)RefreshOpticVisual();
        }
        public void PresentNetworkRemote(bool pose=true)
        {
            if(viewmodel)viewmodel.gameObject.SetActive(false);if(fists)fists.gameObject.SetActive(false);
            PresentWorldBody(true);if(gun)gun.gameObject.SetActive(HasWeapon);
            if(pose){if(deployment==DeploymentStage.Landed||deployment==DeploymentStage.SpawnIsland)Animate(new Vector2(velocity.x,velocity.z).magnitude);
            else SetFemaleAirbornePose(deployment);}
        }
    }
}
