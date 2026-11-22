using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace Stormfall
{
    // Real pickup and lethal-damage paths; quantities are checked before and after
    // collection, including mounted sights and finite magazines/reserve pools.
    public sealed class LootIntegrityValidation : MonoBehaviour
    {
        StormGame g;PlayerAgent p;string folder;int checks,failures,errors;
        readonly List<string> lines=new List<string>();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach(){if(Array.Exists(Environment.GetCommandLineArgs(),s=>s=="-storm-loot-integrity-test")){var g=StormGame.I;g.world.enabled=false;g.world.GetComponent<NearGroundCover>().enabled=false;g.gameObject.AddComponent<LootIntegrityValidation>();}}
        void Check(bool ok,string message){checks++;if(!ok)failures++;string line=(ok?"PASS ":"FAIL ")+message;lines.Add(line);Debug.Log(line);}
        void Log(string message,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception){errors++;lines.Add(message+" "+stack);}}
        IEnumerator Start()
        {
            folder=Path.GetFullPath("Validation/LootIntegrity");Directory.CreateDirectory(folder);Application.logMessageReceived+=Log;
            var stack=new Stack<IEnumerator>();stack.Push(Run());
            while(stack.Count>0){object value;try{var run=stack.Peek();if(!run.MoveNext()){stack.Pop();continue;}value=run.Current;}catch(Exception e){Debug.LogException(e);break;}if(value is IEnumerator nested){stack.Push(nested);continue;}yield return value;}
            string result="LOOT_INTEGRITY_"+(failures+errors==0?"PASS":"FAIL")+" checks="+checks+" failures="+failures+" errors="+errors;Debug.Log(result);lines.Add(result);File.WriteAllLines(Path.Combine(folder,"results.txt"),lines);Application.logMessageReceived-=Log;Application.Quit(failures+errors==0?0:1);
        }
        void Freeze()
        {
            g.enabled=false;if(g.flight){g.flight.enabled=false;g.flight.staging=false;g.flight.aircraft.gameObject.SetActive(false);}g.state=MatchState.Playing;
            g.world.enabled=false;g.world.GetComponent<NearGroundCover>().enabled=false;
            foreach(var a in g.actors){a.enabled=false;a.Teleport(new Vector3(500+g.actors.IndexOf(a)*4,700,500));}
            foreach(var l in g.loot)l.available=false;
            p=g.player;p.deployment=DeploymentStage.Landed;p.health=100;p.armor=0;p.vestLevel=p.helmetLevel=0;p.Teleport(new Vector3(0,600.1f,-1));
        }
        LootPickup Item(LootKind kind){var l=g.SpawnLoot(p.transform.position+Vector3.forward*.7f+Vector3.up*.12f,kind);Physics.SyncTransforms();return l;}
        void Ground(float y){var floor=new GameObject("Loot integrity floor");floor.transform.SetParent(g.matchRoot);floor.transform.position=new Vector3(0,y-.1f,0);floor.AddComponent<BoxCollider>().size=new Vector3(100,.2f,100);Physics.SyncTransforms();}
        List<LootPickup> NewDrops(int first)=>g.loot.Skip(first).ToList();
        IEnumerator Run()
        {
            yield return null;g=StormGame.I;g.automated=true;g.StartMatch(false,81730);Freeze();Ground(600);
            Check(Item(LootKind.M416).Collect(p),"real player weapon pickup");
            var two=Item(LootKind.Scope2);Check(two.Collect(p)&&p.CurrentOptic==Optic.X2,"real 2x pickup installs on current rifle");
            var three=Item(LootKind.Scope3);int first=g.loot.Count;List<LootPickup> drops;
            Check(three.Collect(p)&&p.CurrentOptic==Optic.X2&&p.optics[(int)Optic.X3]==1&&!three.Collect(p),"3x pickup is stored without overwriting fitted 2x");
            Check(g.loot.Count==first&&p.MountOptic(Optic.X3)&&p.optics[(int)Optic.X2]==1,"manual 3x installation returns 2x to bag without ground drops");
            Check(p.weaponSlots[p.SelectedWeaponSlot].optic==Optic.X3,"selected weapon slot immediately stores chosen sight");
            first=g.loot.Count;Check(p.MountOptic(Optic.X2)&&p.CurrentOptic==Optic.X2,"manual replacement uses inventory sight");
            Check(g.loot.Count==first&&p.optics[(int)Optic.X3]==1,"old 3x is stored exactly once");
            Check(p.MountOptic(Optic.None)&&g.loot.Count==first&&p.optics[(int)Optic.X2]==1,"explicit unmount stores sight without losing or duplicating it");
            var four=Item(LootKind.Scope4);g.SetPaused(true);first=g.loot.Count;Check(!four.Collect(p)&&!p.MountOptic(Optic.X2)&&g.loot.Count==first&&!four.taken,"paused collection/replacement emits and consumes nothing");g.SetPaused(false);
            Check(four.Collect(p)&&p.CurrentOptic==Optic.X4,"empty optic slot can install picked compatible scope");
            // Every ammo type is exercised with a real victim and real ground pickups.
            for(int type=0;type<6;type++)
            {
                // Each independent pickup trial starts without protection; an
                // equal worn vest is correctly rejected by production rules.
                p.vestLevel=p.helmetLevel=0;p.vestDurability=p.helmetDurability=0;
                int index=Array.FindIndex(Weapon.All,w=>(int)w.ammunition==type&&EquipmentRules.Compatible(w,Optic.RedDot));
                Check(index>=0,"fixture weapon supports ammo type="+type);if(index<0)continue;
                var bot=(BotAgent)g.actors[type+1];bot.deployment=DeploymentStage.Landed;bot.Teleport(new Vector3(0,600.1f,0));bot.AcquireWeapon(index,3,17+type);bot.optic=Optic.RedDot;
                bot.health=1;bot.armor=0;bot.vestLevel=2;bot.vestDurability=61;bot.helmetLevel=1;bot.helmetDurability=23;bot.medkits=2;bot.cells=1;bot.grenades=3;
                first=g.loot.Count;bot.Damage(2,p);drops=NewDrops(first);
                var gun=drops.SingleOrDefault(l=>l.IsWeapon);var ammo=drops.SingleOrDefault(l=>Weapon.IsAmmo(l.kind));
                Check(bot.dead&&gun&&gun.WeaponIndex==index&&gun.rounds==3&&gun.reserveRounds==0,"lethal damage preserves exact magazine type="+type);
                Check(ammo&&ammo.kind==Weapon.AmmoLoot((AmmoType)type)&&ammo.ammoCount==17+type,"reserve rounds are a separate exact ammo pickup type="+type);
                Check(drops.Count(l=>l.kind==LootKind.RedDot)==1&&drops.Count(l=>l.kind==LootKind.Medkit)==2&&drops.Count(l=>l.kind==LootKind.Shield)==1&&drops.Where(l=>l.kind==LootKind.Grenade).Sum(l=>l.quantity)==3,"death preserves sight, medical and grenade quantities type="+type);
                Check(drops.Any(l=>l.kind==LootKind.Vest2&&Mathf.Abs(l.durability-59)<.01f)&&drops.Any(l=>l.kind==LootKind.Helmet1&&l.durability==23),"death preserves armor wear after real body damage type="+type);
                first=g.loot.Count;bot.Damage(10000,p);Check(first==g.loot.Count,"dead enemy cannot emit a second inventory type="+type);
                int reserve=p.reserves[type],kits=p.medkits,cells=p.cells,frags=p.grenades;Physics.SyncTransforms();
                Check(gun&&gun.Collect(p)&&p.reserves[type]==reserve&&!gun.Collect(p),"weapon collects once without free reserve ammunition type="+type);
                foreach(var l in drops)if(l!=gun){Check(l.Collect(p)&&!l.Collect(p),"real dropped item collects once type="+type+" item="+l.kind);}
                Check(p.reserves[type]==reserve+17+type&&p.medkits==kits+2&&p.cells==cells+1&&p.grenades==frags+3,"pickup restores exact victim supplies type="+type);
            }
            // Player deaths must also emit every reserve pool and carried consumable.
            p.SaveWeaponSlot();var carried=p.weaponSlots.Where(s=>!s.Empty).Select(s=>new {s.index,s.rounds,s.optic}).ToList();
            var reserves=(int[])p.reserves.Clone();var bag=(int[])p.optics.Clone();p.medkits=2;p.cells=1;p.grenades=4;
            first=g.loot.Count;p.Damage(10000,null,false,true);drops=NewDrops(first);
            Check(p.dead&&drops.Count(l=>l.IsWeapon)==carried.Count&&carried.All(s=>drops.Any(l=>l.WeaponIndex==s.index&&l.rounds==s.rounds&&l.attachedOptic==s.optic)),"player death keeps all weapon slots, magazines and fitted sights");
            for(int type=0;type<6;type++)Check(drops.Where(l=>l.kind==Weapon.AmmoLoot((AmmoType)type)).Sum(l=>Mathf.Max(0,l.ammoCount))==reserves[type]&&p.reserves[type]==0,"player death conserves reserve pool="+type);
            for(int scope=1;scope<8;scope++)Check(drops.Where(l=>EquipmentRules.IsOptic(l.kind)&&EquipmentRules.Scope(l.kind)==(Optic)scope).Sum(l=>l.quantity)==bag[scope]&&p.optics[scope]==0,"player death conserves loose scope="+scope);
            Check(drops.Count(l=>l.kind==LootKind.Medkit)==2&&drops.Count(l=>l.kind==LootKind.Shield)==1&&drops.Where(l=>l.kind==LootKind.Grenade).Sum(l=>l.quantity)==4&&p.medkits+p.cells+p.grenades==0,"player death emits and clears all consumables");
            first=g.loot.Count;p.Damage(10000,null);Check(g.loot.Count==first,"player corpse cannot duplicate supplies");
            yield return Arena();
        }
        IEnumerator Arena()
        {
            g.StartArena(81239);Freeze();float y=TeamArena.Floor+.1f;p.Teleport(new Vector3(0,y,30));
            int weapon=TeamArena.WeaponFor(0);var bot=(BotAgent)g.actors.Find(a=>a is BotAgent b&&a.team!=p.team&&b.weaponType!=weapon);bot.AcquireWeapon(weapon,7,23);bot.optic=Optic.RedDot;bot.protectedUntil=0;bot.health=1;bot.armor=0;bot.vestLevel=bot.helmetLevel=0;bot.medkits=2;bot.cells=1;bot.grenades=3;bot.Teleport(new Vector3(0,y,32));
            int first=g.loot.Count;bot.Damage(10000,p);var drops=NewDrops(first);var gun=drops.SingleOrDefault(l=>l.IsWeapon);var ammo=drops.SingleOrDefault(l=>Weapon.IsAmmo(l.kind));
            Check(bot.dead&&gun&&gun.rounds==7&&gun.reserveRounds==0&&gun.attachedOptic==Optic.RedDot&&ammo&&ammo.ammoCount==23,"arena retains gun-mounted sight and independent exact reserves");
            Check(drops.Count(l=>EquipmentRules.IsOptic(l.kind))==0&&drops.Count(l=>l.kind==LootKind.Medkit)==2&&drops.Count(l=>l.kind==LootKind.Shield)==1&&drops.Where(l=>l.kind==LootKind.Grenade).Sum(l=>l.quantity)==3,"arena emits all consumables without duplicating attached sight");
            int count=g.loot.Count;g.arena.Eliminated(bot,p,false);Check(g.loot.Count==count,"arena duplicate death callback emits no extra supplies");
            yield return new WaitForSeconds(3.1f);g.arena.Tick();foreach(var a in g.actors)a.enabled=false;yield return null;
            Check(drops.All(l=>l&&l.gameObject.activeInHierarchy)&&g.actors.Count==10,"all drops survive corpse removal and real respawn");
            Physics.SyncTransforms();int reserve=p.reserves[(int)Weapon.All[weapon].ammunition],kits=p.medkits,cells=p.cells,frags=p.grenades;
            foreach(var l in drops)Check(l.Collect(p)&&!l.Collect(p),"arena dropped item collects once "+l.kind);
            Check(p.reserves[(int)Weapon.All[weapon].ammunition]==reserve+23&&p.medkits==kits+2&&p.cells==cells+1&&p.grenades==frags+3,"arena restores exact defeated inventory");
        }
    }
}
