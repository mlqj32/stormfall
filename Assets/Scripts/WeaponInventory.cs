using UnityEngine;

namespace Stormfall
{
    [System.Serializable]
    public sealed class CarriedWeapon
    {
        public int index=-1,rounds;
        public Optic optic;
        public bool Empty=>index<0;
    }

    public partial class PlayerAgent
    {
        public readonly CarriedWeapon[] weaponSlots={new CarriedWeapon(),new CarriedWeapon(),new CarriedWeapon()};
        public int SelectedWeaponSlot {get;private set;}=-1;
        int lastPrimarySlot;
        public void SaveWeaponSlot()
        {
            if(SelectedWeaponSlot<0)return;
            var slot=weaponSlots[SelectedWeaponSlot];if(slot.Empty||slot.index!=weaponIndex)return;
            slot.rounds=magazines[weaponIndex];slot.optic=mountedOptics[weaponIndex];
        }
        void RefreshOwnedWeapons()
        {
            System.Array.Clear(owned,0,owned.Length);
            System.Array.Clear(mountedOptics,0,mountedOptics.Length);
            foreach(var slot in weaponSlots)if(!slot.Empty){owned[slot.index]=true;magazines[slot.index]=slot.rounds;mountedOptics[slot.index]=slot.optic;}
        }
        public void SelectWeaponSlot(int slot)
        {
            if(NetworkSession.QueueAction(this,"slot",slot))return;
            if(slot<0||slot>=3||weaponSlots[slot].Empty)return;
            SaveWeaponSlot();LoadWeaponSlot(slot);
        }
        void LoadWeaponSlot(int slot)
        {
            SelectedWeaponSlot=slot;if(slot<2)lastPrimarySlot=slot;
            var item=weaponSlots[slot];weaponIndex=item.index;owned[weaponIndex]=true;magazines[weaponIndex]=item.rounds;mountedOptics[weaponIndex]=item.optic;
            PresentSelectedWeapon();SaveWeaponSlot();
        }
        public int PickupWeaponSlot(int index)
        {
            if(Weapon.All[index].category==WeaponClass.Pistol)return 2;
            if(weaponSlots[0].Empty)return 0;if(weaponSlots[1].Empty)return 1;
            return SelectedWeaponSlot>=0&&SelectedWeaponSlot<2?SelectedWeaponSlot:lastPrimarySlot;
        }
        public string WeaponPickupHint(int index)
        {
            int slot=PickupWeaponSlot(index);return weaponSlots[slot].Empty?"装备到 "+(slot+1)+" 号槽":"替换 "+Weapon.All[weaponSlots[slot].index].name+" · 旧枪落地";
        }
        public void AcquireWeapon(LootPickup item)
        {
            SaveWeaponSlot();int slot=PickupWeaponSlot(item.WeaponIndex);
            if(!weaponSlots[slot].Empty)DropSlotContents(slot,item.transform.position);
            int index=item.WeaponIndex;var weapon=Weapon.All[index];
            var next=weaponSlots[slot];next.index=index;next.rounds=item.rounds<0?weapon.capacity:Mathf.Clamp(item.rounds,0,weapon.capacity);next.optic=item.attachedOptic;
            if(!EquipmentRules.Compatible(weapon,next.optic)){if(next.optic!=Optic.None)optics[(int)next.optic]++;next.optic=Optic.None;}
            reserves[(int)weapon.ammunition]+=item.reserveRounds<0?weapon.StartingReserve:Mathf.Max(0,item.reserveRounds);
            SelectedWeaponSlot=-1;RefreshOwnedWeapons();LoadWeaponSlot(slot);AutoMountOptic();SaveWeaponSlot();
        }
        void DropSlotContents(int slot,Vector3 position)
        {
            var old=weaponSlots[slot];if(old.Empty)return;
            var drop=StormGame.I.SpawnLoot(position,Weapon.All[old.index].loot);drop.rounds=old.rounds;drop.reserveRounds=0;drop.attachedOptic=old.optic;
            old.index=-1;old.rounds=0;old.optic=Optic.None;
        }
        public bool DropWeaponSlot(int slot)
        {
            if(NetworkSession.QueueAction(this,"drop",slot))return false;
            if(!CanUseEquipment||slot<0||slot>=3||weaponSlots[slot].Empty)return false;
            SaveWeaponSlot();int selected=SelectedWeaponSlot;
            // Stay inside the player's collision footprint, never place a discarded gun through a wall.
            DropSlotContents(slot,transform.position+Vector3.up*.12f);
            SelectedWeaponSlot=-1;RefreshOwnedWeapons();
            if(selected>=0&&!weaponSlots[selected].Empty)LoadWeaponSlot(selected);
            else {handsSelected=true;for(int i=0;i<3;i++)if(!weaponSlots[i].Empty){LoadWeaponSlot(i);break;}}
            reloadRemaining=useRemaining=0;CancelGrenade();burstRemaining=0;SetPerspective(thirdPerson);return true;
        }
    }
}
