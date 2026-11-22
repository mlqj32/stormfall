using System;
using System.Collections.Generic;
using UnityEngine;

namespace Stormfall
{
    // Finite, seeded building loot. Every building offers a reachable ground-floor weapon.
    public static class LootDistribution
    {
        public struct OpticSupply {public LootAnchor anchor;public LootKind kind;}
        // Reserve separate medical positions: the baseline ground slots are already
        // occupied by each building's guaranteed weapon and matching ammunition.
        // Budget healing against all non-healing ground loot, per district. A building
        // percentage alone over-supplies small houses and maps with fewer loot slots.
        public const float HealingLootShare=.12f;
        public static List<LootAnchor> AdditionalMedical(IReadOnlyList<LootAnchor> anchors,int seed,bool bandages=false)
        {
            var random=new System.Random(unchecked(seed^(bandages?0x4BAAD:0x4ED1C)));
            var baseline=Build(anchors,seed);var nonmedical=new int[25];var existing=new int[25];
            for(int i=0;i<baseline.Length;i++)
            {
                int d=District(anchors[i]);var kind=baseline[i];
                if(kind!=LootKind.Medkit&&kind!=LootKind.Bandage)nonmedical[d]++;
                else if(kind==(bandages?LootKind.Bandage:LootKind.Medkit))existing[d]++;
            }
            foreach(var optic in AdditionalOptics(anchors,seed))nonmedical[District(optic.anchor)]++;
            var floors=new Dictionary<Vector3,LootAnchor>();
            foreach(var a in anchors)if(a.groundFloor&&(!floors.TryGetValue(a.entry,out var old)||a.position.y<old.position.y))floors[a.entry]=a;
            var groups=new List<LootAnchor>[50];for(int i=0;i<groups.Length;i++)groups[i]=new List<LootAnchor>();
            foreach(var a in floors.Values)groups[District(a)*2+(a.outdoor?1:0)].Add(a);
            var result=new List<LootAnchor>();
            for(int district=0;district<25;district++)
            {
                int healing=Mathf.RoundToInt(nonmedical[district]*HealingLootShare/(1-HealingLootShare));
                int medkits=Mathf.RoundToInt(healing/3f);
                int needed=Mathf.Max(bandages?2:1,(bandages?healing-medkits:medkits)-existing[district]);
                var indoor=groups[district*2];var outdoor=groups[district*2+1];int total=indoor.Count+outdoor.Count;
                if(total==0)continue;needed=Mathf.Min(needed,total);
                int inside=Mathf.Clamp(Mathf.RoundToInt(needed*indoor.Count/(float)total),0,indoor.Count);
                if(indoor.Count>0&&needed>1)inside=Mathf.Max(1,inside);
                if(outdoor.Count>0&&needed>1)inside=Mathf.Min(needed-1,inside);
                inside=Mathf.Max(inside,needed-outdoor.Count);
                for(int location=0;location<2;location++)
                {
                    var group=location==0?indoor:outdoor;Shuffle(group,random);int count=location==0?inside:needed-inside;
                    for(int n=0;n<count;n++)
                    {
                        var a=group[n];a.position+=a.rotation*new Vector3(-.9f,0,bandages?-.9f:.9f);
                        if(a.outdoor)a.position.y=IslandWorld.Height(a.position.x,a.position.z)+.15f;
                        result.Add(a);
                    }
                }
            }
            return result;
        }
        // Extra floor supplies do not replace the existing gun, ammunition, medical or armor plan.
        public static List<OpticSupply> AdditionalOptics(IReadOnlyList<LootAnchor> anchors,int seed)
        {
            var random=new System.Random(unchecked(seed^0x51C07));var floors=new Dictionary<Vector3,LootAnchor>();
            foreach(var anchor in anchors)if(anchor.groundFloor&&(!floors.TryGetValue(anchor.entry,out var old)||anchor.position.y<old.position.y))floors[anchor.entry]=anchor;
            var districts=new List<LootAnchor>[25];for(int i=0;i<25;i++)districts[i]=new List<LootAnchor>();
            foreach(var anchor in floors.Values)districts[District(anchor)].Add(anchor);
            var selected=new List<LootAnchor>();var districtCounts=new int[25];
            for(int i=0;i<25;i++)
            {
                Shuffle(districts[i],random);int count=Mathf.Min(districts[i].Count,Mathf.Max(2,Mathf.CeilToInt(districts[i].Count*.5f)));districtCounts[i]=count;
                for(int n=0;n<count;n++){var anchor=districts[i][n];anchor.position+=anchor.rotation*new Vector3(.9f,0,.9f);if(anchor.outdoor)anchor.position.y=IslandWorld.Height(anchor.position.x,anchor.position.z)+.15f;selected.Add(anchor);}
            }
            int[] weights={35,18,18,12,10,5,2};var bag=new List<LootKind>();var order=new List<int>();var fractions=new float[7];
            for(int i=0;i<7;i++){float exact=selected.Count*weights[i]/100f;int count=Mathf.FloorToInt(exact);for(int n=0;n<count;n++)bag.Add(EquipmentRules.ScopeLoot((Optic)(i+1)));fractions[i]=exact-count;order.Add(i);}
            order.Sort((a,b)=>fractions[b].CompareTo(fractions[a]));int remainder=selected.Count-bag.Count;for(int i=0;i<remainder;i++)bag.Add(EquipmentRules.ScopeLoot((Optic)(order[i]+1)));Shuffle(bag,random);
            var result=new List<OpticSupply>();var assigned=new LootKind[selected.Count];var reserved=new bool[selected.Count];int offset=0;
            // Reserve all districts before distributing the remainder, so early towns cannot exhaust a category.
            for(int d=0;d<25;d++)
            {
                for(int i=0;i<Mathf.Min(2,districtCounts[d]);i++){int found=bag.FindIndex(kind=>i==0?kind==LootKind.RedDot||kind==LootKind.Holographic:kind==LootKind.Scope2||kind==LootKind.Scope3||kind==LootKind.Scope4);if(found>=0){assigned[offset+i]=bag[found];reserved[offset+i]=true;bag.RemoveAt(found);}}
                offset+=districtCounts[d];
            }
            int cursor=0;for(int i=0;i<selected.Count;i++)result.Add(new OpticSupply{anchor=selected[i],kind=reserved[i]?assigned[i]:bag[cursor++]});
            return result;
        }
        sealed class Building {public readonly List<int> slots=new List<int>(),guns=new List<int>();}
        static void Shuffle<T>(List<T> list,System.Random random)
        {for(int i=list.Count-1;i>0;i--){int j=random.Next(i+1);T temp=list[i];list[i]=list[j];list[j]=temp;}}
        public static void EnsureDistrictSupplies(IslandWorld world)
        {
            var covered=new bool[25];foreach(var a in world.lootAnchors)covered[District(a)]=true;
            for(int district=0;district<25;district++)if(!covered[district])
            {
                Vector2 center=IslandLayout.Centers[district];var chosen=new List<Vector3>();
                for(int sample=0;sample<8000&&chosen.Count<4;sample++)
                {
                    float angle=sample*2.399963f,radius=30+Mathf.Sqrt(sample/7999f)*650;
                    float x=center.x+Mathf.Cos(angle)*radius,z=center.y+Mathf.Sin(angle)*radius;
                    Vector3 point=IslandWorld.Ground(x,z,.04f);float road=IslandWorld.RoadDistance(x,z);
                    if(point.y<4||road<6||road>14||world.Blocked(point,4)||Mathf.Abs(IslandWorld.Height(x+2,z)-IslandWorld.Height(x-2,z))>1.2f||Mathf.Abs(IslandWorld.Height(x,z+2)-IslandWorld.Height(x,z-2))>1.2f)continue;
                    bool spaced=true;foreach(var previous in chosen)if((previous-point).sqrMagnitude<25*25)spaced=false;if(!spaced)continue;
                    chosen.Add(point);
                    for(int item=0;item<3;item++)
                    {
                        Vector3 position=IslandWorld.Ground(x+(item-1)*.85f,z,.15f);
                        world.lootAnchors.Add(new LootAnchor{position=position,entry=point,inside=point,rotation=Quaternion.identity,groundFloor=true,outdoor=true,district=district});world.lootSpots.Add(position);
                    }
                }
                if(chosen.Count<4)throw new InvalidOperationException("Cannot place accessible district supply caches: "+district);
            }
        }
        public static int District(LootAnchor anchor)=>anchor.outdoor?anchor.district:District(anchor.entry);
        public static LootKind[] Build(IReadOnlyList<LootAnchor> anchors,int seed)
        {
            var random=new System.Random(unchecked(seed^0x57A12));var result=new LootKind[anchors.Count];
            var buildings=new List<Building>();var lookup=new Dictionary<Vector3,Building>();
            for(int i=0;i<anchors.Count;i++)
            {
                if(!lookup.TryGetValue(anchors[i].entry,out var building)){building=new Building();lookup.Add(anchors[i].entry,building);buildings.Add(building);}
                building.slots.Add(i);
                int roll=random.Next(100);
                result[i]=roll<10?LootKind.Ammo:roll<45?Weapon.AmmoLoot((AmmoType)new[]{0,0,1,2,2,3,4}[random.Next(7)]):roll<63?LootKind.Medkit:roll<78?LootKind.Shield:roll<93?LootKind.Grenade:LootKind.Upgrade;
            }
            int count=0;
            foreach(var b in buildings)
            {
                Shuffle(b.slots,random);int firstIndex=b.slots.FindIndex(i=>anchors[i].groundFloor);
                if(firstIndex<0)continue;int first=b.slots[firstIndex];
                b.guns.Add(first);count++;
                if(b.slots.Count>=4&&!anchors[first].outdoor&&random.NextDouble()<.25){int second=b.slots.Find(i=>i!=first);b.guns.Add(second);count++;}
            }
            // Largest-remainder quotas prevent rare types disappearing or dominating through random streaks.
            var bag=new List<int>();var remainder=new List<int>();var fractions=new float[Weapon.All.Length];
            for(int i=0;i<Weapon.All.Length;i++)
            {
                float exact=count*Weapon.All[i].groundWeight/100f;int quota=Mathf.FloorToInt(exact);
                for(int n=0;n<quota;n++)bag.Add(i);fractions[i]=exact-quota;if(Weapon.All[i].groundWeight>0)remainder.Add(i);
            }
            Shuffle(remainder,random);remainder.Sort((a,b)=>fractions[b].CompareTo(fractions[a]));
            int missing=count-bag.Count;for(int i=0;i<missing;i++)bag.Add(remainder[i%remainder.Count]);Shuffle(bag,random);
            var ordered=buildings.FindAll(b=>anchors[b.slots[0]].outdoor);ordered.AddRange(buildings.FindAll(b=>!anchors[b.slots[0]].outdoor));
            int cursor=0;var outdoorPrimary=new int[25];var spareSlots=new List<int>();var ammoPartners=new Dictionary<int,int>();var gunSlots=new List<int>();var protectedGuns=new HashSet<int>();
            foreach(var b in ordered)
            {
                var occupied=new HashSet<int>(b.guns);
                foreach(int slot in b.guns)
                {
                    var anchor=anchors[slot];
                    if(anchor.outdoor&&outdoorPrimary[anchor.district]<2)
                    {
                        int swap=bag.FindIndex(cursor,index=>Weapon.All[index].category==WeaponClass.Assault||Weapon.All[index].category==WeaponClass.SMG);
                        if(swap>=0){int value=bag[cursor];bag[cursor]=bag[swap];bag[swap]=value;outdoorPrimary[anchor.district]++;protectedGuns.Add(slot);}
                    }
                    var w=Weapon.All[bag[cursor++]];result[slot]=w.loot;gunSlots.Add(slot);
                    int ammoIndex=b.slots.FindIndex(i=>!occupied.Contains(i)&&anchors[i].groundFloor==anchors[slot].groundFloor);
                    if(ammoIndex<0)ammoIndex=b.slots.FindIndex(i=>!occupied.Contains(i));
                    if(ammoIndex>=0){int ammo=b.slots[ammoIndex];result[ammo]=Weapon.AmmoLoot(w.ammunition);occupied.Add(ammo);ammoPartners[slot]=ammo;}
                }
                foreach(int slot in b.slots)if(!occupied.Contains(slot))spareSlots.Add(slot);
            }
            // Preserve exact firearm quotas, but prevent sidearms clustering in only a few towns.
            var pistolCounts=new int[25];var gunDistricts=new Dictionary<int,int>();
            foreach(int slot in gunSlots){int d=District(anchors[slot]);gunDistricts[slot]=d;if(Weapon.All[Weapon.FromLoot(result[slot])].category==WeaponClass.Pistol)pistolCounts[d]++;}
            for(int d=0;d<25;d++)if(pistolCounts[d]==0)
            {
                int recipient=gunSlots.FindIndex(s=>gunDistricts[s]==d&&anchors[s].groundFloor&&!protectedGuns.Contains(s));
                int donor=gunSlots.FindIndex(s=>pistolCounts[gunDistricts[s]]>1&&Weapon.All[Weapon.FromLoot(result[s])].category==WeaponClass.Pistol);
                if(recipient<0||donor<0)continue;int a=gunSlots[recipient],b=gunSlots[donor];var kind=result[a];result[a]=result[b];result[b]=kind;
                pistolCounts[d]++;pistolCounts[gunDistricts[b]]--;
                foreach(int slot in new[]{a,b})if(ammoPartners.TryGetValue(slot,out int partner))result[partner]=Weapon.AmmoLoot(Weapon.All[Weapon.FromLoot(result[slot])].ammunition);
            }
            // Add protection and optics only after reserving every gun and its matching ammunition.
            Shuffle(spareSlots,random);int equipmentCount=Mathf.RoundToInt(spareSlots.Count*.4f);
            var equipment=new List<LootKind>();var order=new List<int>();var parts=new float[EquipmentRules.Items.Length];
            for(int i=0;i<EquipmentRules.Items.Length;i++)
            {
                float exact=equipmentCount*EquipmentRules.Weights[i]/100f;int quota=Mathf.FloorToInt(exact);
                for(int n=0;n<quota;n++)equipment.Add(EquipmentRules.Items[i]);parts[i]=exact-quota;order.Add(i);
            }
            order.Sort((a,b)=>parts[b].CompareTo(parts[a]));int remainderCount=equipmentCount-equipment.Count;
            for(int i=0;i<remainderCount;i++)equipment.Add(EquipmentRules.Items[order[i%order.Count]]);
            Shuffle(equipment,random);for(int i=0;i<equipment.Count;i++)result[spareSlots[i]]=equipment[i];
            // Split existing healing slots too; bandages supplement the medkit pool rather
            // than accumulating a second full pool on top of it. Keep all firearm/ammo slots.
            var healingByDistrict=new List<int>[25];for(int d=0;d<25;d++)healingByDistrict[d]=new List<int>();
            for(int i=0;i<result.Length;i++)if(result[i]==LootKind.Medkit)healingByDistrict[District(anchors[i])].Add(i);
            var medicalRandom=new System.Random(unchecked(seed^0x2BAAD));
            foreach(var slots in healingByDistrict){Shuffle(slots,medicalRandom);int kits=Mathf.RoundToInt(slots.Count/3f);for(int i=kits;i<slots.Count;i++)result[slots[i]]=LootKind.Bandage;}
            return result;
        }
        public static int District(Vector3 position)
        {
            int best=0;float distance=float.PositiveInfinity;
            // Streets can extend across a map-label boundary; use the building's authored district.
            foreach(var plot in IslandLayout.Plots){float d=(new Vector2(position.x,position.z)-new Vector2(plot.position.x,plot.position.z)).sqrMagnitude;if(d<distance){distance=d;best=plot.district;}}
            return best;
        }
    }
}
