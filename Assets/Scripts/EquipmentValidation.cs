using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace Stormfall
{
    public sealed class EquipmentValidation : MonoBehaviour
    {
        const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        readonly List<string> lines=new List<string>();int checks,failed,errors;string folder;
        StormGame g;PlayerAgent p;BotAgent bot;
        static void Set(object obj,string field,object value)=>obj.GetType().GetField(field,Private).SetValue(obj,value);
        static object Call(object obj,string method,params object[] args)=>obj.GetType().GetMethod(method,Private).Invoke(obj,args);
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach()
        {
            if(!Array.Exists(Environment.GetCommandLineArgs(),s=>s=="-storm-equipment-test"))return;
            StormGame.I.world.enabled=false;StormGame.I.world.GetComponent<NearGroundCover>().enabled=false;
            StormGame.I.gameObject.AddComponent<EquipmentValidation>();
        }
        void Check(bool ok,string name){checks++;if(!ok)failed++;string row=(ok?"PASS ":"FAIL ")+name;lines.Add(row);Debug.Log(row);}
        void Error(string text,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception){errors++;lines.Add(text+" "+stack);}}
        static void ClearProtection(Combatant a){a.vestLevel=a.helmetLevel=0;a.vestDurability=a.helmetDurability=0;a.armor=0;a.health=1000;}
        int scopeDropsStart;
        int ScopeCount(Optic optic){int count=p.optics[(int)optic];foreach(var mounted in p.mountedOptics)if(mounted==optic)count++;for(int i=scopeDropsStart;i<g.loot.Count;i++){var item=g.loot[i];if(item&&!item.taken&&item.available&&EquipmentRules.IsOptic(item.kind)&&EquipmentRules.Scope(item.kind)==optic)count+=Mathf.Max(1,item.quantity);}return count;}
        LootPickup Spawn(LootKind kind,Combatant actor){var l=g.SpawnLoot(actor.transform.position+actor.transform.right*.8f+Vector3.up*.12f,kind);Physics.SyncTransforms();return l;}
        IEnumerator Start()
        {
            Application.logMessageReceived+=Error;g=StormGame.I;folder=Path.GetFullPath("Validation/Equipment/Map"+g.mapIndex);Directory.CreateDirectory(folder);
            yield return null;g.StartMatch(false,61203);g.enabled=false;g.flight.enabled=false;g.flight.staging=false;g.flight.aircraft.gameObject.SetActive(false);g.state=MatchState.Playing;
            var counts=new Dictionary<LootKind,int>();foreach(var l in g.loot){counts.TryGetValue(l.kind,out int n);counts[l.kind]=n+1;}
            var csv=new List<string>{"item,count"};foreach(var kind in EquipmentRules.Items){counts.TryGetValue(kind,out int count);Check(count>0,"natural map has "+Rules.LootName(kind)+"="+count);csv.Add(Rules.LootName(kind)+","+count);}File.WriteAllLines(Path.Combine(folder,"equipment.csv"),csv);
            for(int seed=1;seed<=40;seed++)
            {
                var plan=LootDistribution.Build(g.world.lootAnchors,seed);var found=new HashSet<LootKind>(plan);bool all=true;
                foreach(var kind in EquipmentRules.Items)all&=found.Contains(kind);Check(all,"all 13 equipment kinds appear at seed "+seed);
            }
            foreach(var actor in g.actors){actor.Teleport(new Vector3(500+g.actors.IndexOf(actor)*3,700,500));if(actor is BotAgent b)b.enabled=false;if(actor is PlayerAgent player)player.enabled=false;}
            p=g.player;bot=(BotAgent)g.actors[1];p.deployment=bot.deployment=DeploymentStage.Landed;p.Teleport(new Vector3(0,600.1f,0));bot.Teleport(new Vector3(0,600.1f,6));ClearProtection(p);ClearProtection(bot);
            var floor=new GameObject("Equipment fixture floor");floor.transform.position=new Vector3(0,599.9f,0);floor.AddComponent<BoxCollider>().size=new Vector3(100,.2f,100);
            yield return null;
            int renderers=p.visual.GetComponentsInChildren<Renderer>(true).Length,transforms=p.visual.GetComponentsInChildren<Transform>(true).Length;
            for(int level=1;level<=3;level++)foreach(bool helmet in new[]{false,true})
            {
                var kind=EquipmentRules.ProtectionLoot(helmet,level);var item=Spawn(kind,p);
                Check(item.Collect(p)&&!item.Collect(p),"real protection pickup consumed once "+kind);
                Check((helmet?p.helmetLevel:p.vestLevel)==level,"correct equipment slot and level "+kind);
            }
            Check(p.visual.GetComponentsInChildren<Renderer>(true).Length==renderers&&p.visual.GetComponentsInChildren<Transform>(true).Length==transforms,"all armor tiers leave character meshes and transforms unchanged");
            var inferior=Spawn(LootKind.Vest2,p);Check(!inferior.Collect(p)&&!inferior.taken&&p.vestLevel==3,"inferior vest is not consumed or auto-equipped");
            var wornUpgrade=Spawn(LootKind.Vest3,p);p.vestLevel=2;p.vestDurability=220;wornUpgrade.durability=1;Check(!wornUpgrade.Collect(p)&&!wornUpgrade.taken,"nearly broken higher tier cannot displace a healthy vest");p.vestLevel=3;p.vestDurability=250;
            var equal=Spawn(LootKind.Helmet3,p);Check(!equal.Collect(p)&&!equal.taken,"same full-durability helmet is not wasted");
            p.vestDurability=27;int before=g.loot.Count;var fresh=Spawn(LootKind.Vest3,p);Check(fresh.Collect(p)&&p.vestDurability==250,"same tier replaces damaged vest");
            var swap=g.loot[g.loot.Count-1];Check(g.loot.Count==before+2&&swap.kind==LootKind.Vest3&&swap.durability==27,"replacement drops previous remaining durability without repair");
            var forbidden=Spawn(LootKind.Helmet3,p);p.helmetDurability=10;g.SetPaused(true);Check(!forbidden.Collect(p)&&!forbidden.taken,"pause blocks protection pickup");g.SetPaused(false);
            p.water.swimming=true;Check(!forbidden.Collect(p),"swimming blocks protection pickup");p.water.swimming=false;
            var wall=new GameObject("Pickup wall");Vector3 endpoint=forbidden.transform.position+Vector3.up*.25f;wall.transform.position=(p.Eye+endpoint)*.5f;wall.transform.rotation=Quaternion.LookRotation(endpoint-p.Eye);wall.AddComponent<BoxCollider>().size=new Vector3(3,3,.1f);Physics.SyncTransforms();
            Check(!forbidden.Collect(p)&&!forbidden.taken,"wall blocks equipment pickup");wall.SetActive(false);Destroy(wall);
            foreach(Combatant actor in new Combatant[]{p,bot})for(int tier=1;tier<=3;tier++)
            {
                ClearProtection(actor);actor.vestLevel=actor.helmetLevel=tier;actor.vestDurability=EquipmentRules.MaxDurability(false,tier);actor.helmetDurability=EquipmentRules.MaxDurability(true,tier);
                float helmet=actor.helmetDurability;actor.Damage(40,null);float expected=40*(1-EquipmentRules.Reduction(tier));
                Check(Mathf.Abs(1000-actor.health-expected)<.01f&&actor.helmetDurability==helmet,"body hit uses only vest tier="+tier+" player="+actor.isPlayer);
                float vest=actor.vestDurability,hp=actor.health;actor.Damage(40,null,true);
                Check(Mathf.Abs(hp-actor.health-expected)<.01f&&actor.vestDurability==vest,"head hit uses only helmet tier="+tier+" player="+actor.isPlayer);
                hp=actor.health;vest=actor.vestDurability;helmet=actor.helmetDurability;actor.Damage(10,null,false,true);
                Check(actor.health==hp-10&&actor.vestDurability==vest&&actor.helmetDurability==helmet,"storm bypasses gear without consuming durability tier="+tier);
            }
            ClearProtection(bot);bot.vestLevel=3;bot.vestDurability=10;bot.Damage(40,null);Check(Mathf.Abs(bot.health-965.5f)<.01f&&bot.vestDurability==0&&bot.vestLevel==0,"last durability protects only remaining fraction and clears broken gear");
            bot.Damage(40,null);Check(Mathf.Abs(bot.health-925.5f)<.01f,"broken vest gives no continued protection");
            ClearProtection(bot);bot.helmetLevel=3;bot.helmetDurability=230;bot.Damage(40,null);Check(bot.health==960&&bot.helmetDurability==230,"helmet never protects torso");
            ClearProtection(bot);bot.vestLevel=3;bot.vestDurability=250;bot.Damage(40,null,true);Check(bot.health==960&&bot.vestDurability==250,"vest never protects head");
            ClearProtection(p);p.vestLevel=2;p.vestDurability=220;p.armor=100;p.Damage(100,null);
            Check(Mathf.Abs(p.health-983.2f)<.01f&&Mathf.Abs(p.armor-56.8f)<.01f&&p.vestDurability==120,"vest and existing energy shield apply once in a defined order");
            p.cells=1;Check(p.BeginUse(true),"battery still usable with vest");p.TickActions(3);Check(p.armor==100&&p.vestDurability==120,"battery restores shield without repairing body armor");
            ClearProtection(p);ClearProtection(bot);p.owned[0]=true;p.magazines[0]=30;p.SwitchWeapon(0);p.aiming=true;
            bot.vestLevel=bot.helmetLevel=2;bot.vestDurability=220;bot.helmetDurability=150;
            foreach(bool head in new[]{false,true})
            {
                Vector3 point=head?bot.headHitbox.transform.position:bot.transform.position+Vector3.up*.8f;g.cam.transform.position=p.transform.position+Vector3.up*1.6f+Vector3.forward*.65f;g.cam.transform.LookAt(point);Physics.SyncTransforms();
                float vest=bot.vestDurability,helmet=bot.helmetDurability;Set(p,"fireTime",0f);UnityEngine.Random.InitState(123);
                Check(p.TryFire()&&(head?bot.helmetDurability<helmet&&bot.vestDurability==vest:bot.vestDurability<vest&&bot.helmetDurability==helmet),"actual player ray selects correct protection hitbox head="+head);
            }
            Array.Clear(p.optics,0,8);Array.Clear(p.mountedOptics,0,p.mountedOptics.Length);p.aiming=false;scopeDropsStart=g.loot.Count;
            foreach(var kind in EquipmentRules.Items)if(EquipmentRules.IsOptic(kind)){var l=Spawn(kind,p);Check(l.Collect(p)&&!l.Collect(p)&&ScopeCount(EquipmentRules.Scope(kind))==1,"scope pickup creates exactly one physical item "+kind);}
            Check(p.CurrentOptic==Optic.RedDot&&p.optics[(int)Optic.X6]==1&&p.optics[(int)Optic.X8]==1&&!p.MountOptic(Optic.X8),"new scopes preserve fitted red dot; incompatible 8x stays in bag");
            Check(p.MountOptic(Optic.X6)&&p.optics[(int)Optic.RedDot]==1,"manual AR 6x replacement returns red dot to bag");
            p.owned[2]=true;p.SwitchWeapon(2);Check(p.CurrentOptic==Optic.None&&p.MountOptic(Optic.X8)&&ScopeCount(Optic.X8)==1,"switching alone does not auto-install; explicit DMR 8x installation conserves count");
            p.owned[25]=true;p.SwitchWeapon(25);Check(p.CurrentOptic!=Optic.X8&&ScopeCount(Optic.X8)==1,"switching guns cannot duplicate a mounted scope");
            p.SwitchWeapon(2);Check(p.MountOptic(Optic.None)&&p.optics[(int)Optic.X8]==1,"unmount returns exactly one scope to inventory");p.SwitchWeapon(25);Check(p.MountOptic(Optic.X8)&&ScopeCount(Optic.X8)==1,"scope can be moved to another compatible rifle");
            for(int index=0;index<Weapon.All.Length;index++)
            {
                p.owned[index]=true;p.SwitchWeapon(index);int total=0;for(int i=1;i<8;i++)total+=ScopeCount((Optic)i);
                for(int cycle=0;cycle<10;cycle++)p.CycleOptic();int after=0;for(int i=1;i<8;i++)after+=ScopeCount((Optic)i);
                Check(total==after&&EquipmentRules.Compatible(p.Current,p.CurrentOptic),"scope cycling preserves inventory and compatibility "+p.Current.name);
            }
            p.SwitchWeapon(21);p.aiming=true;Check(p.IsScoped&&p.ScopeZoom==4&&!p.MountOptic(Optic.X8),"VSS keeps fixed 4x and rejects replacement");
            p.SwitchWeapon(26);p.aiming=true;Check(p.IsScoped&&Mathf.Abs(p.ScopeZoom-2.7f)<.01f,"win94 keeps fixed 2.7x");
            p.SwitchWeapon(12);Check(!p.MountOptic(Optic.X4),"S686 rejects optics");p.SwitchWeapon(13);Check(!p.MountOptic(Optic.X4),"pistol rejects magnified optics");
            p.SwitchWeapon(2);p.SetPerspective(true);p.yaw=p.pitch=0;p.health=100;p.hurt=0;g.cam.transform.rotation=Quaternion.identity;StormFX.I.shake=0;
            bool graphics=Array.Exists(Environment.GetCommandLineArgs(),s=>s=="-storm-equipment-visual");
            for(int i=1;i<8;i++)
            {
                var optic=(Optic)i;p.optics[i]++;if(p.CurrentOptic!=optic)Check(p.MountOptic(optic),"mount test optic "+optic);p.aiming=true;
                float start=Time.time;while(Time.time-start<.8f){Call(p,"LateUpdate");yield return null;}
                float expected=EquipmentRules.FieldOfView(EquipmentRules.Zoom(optic));
                Check(p.IsScoped&&Mathf.Abs(g.cam.fieldOfView-expected)<.3f,"actual camera FOV matches optical magnification "+optic+" fov="+g.cam.fieldOfView.ToString("F2"));
                int visible=0;foreach(var renderer in p.visual.GetComponentsInChildren<Renderer>(true))if(renderer.enabled&&renderer.gameObject.activeInHierarchy&&renderer.shadowCastingMode!=UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly)visible++;
                Check(visible==0,"scope hides own character and third-person gun "+optic);
                var mounted=p.gun.Find(EquipmentRules.Zoom(optic)>1?"Mounted magnified optic":"Mounted reflex sight");Check(mounted&&mounted.gameObject.activeSelf,"mounted gun visual matches equipped scope "+optic);
                if(graphics)Capture("scope-"+optic);
            }
            p.aiming=false;float recover=Time.time;while(Time.time-recover<.8f){Call(p,"LateUpdate");yield return null;}
            Check(p.thirdPerson&&!p.IsScoped&&g.cam.fieldOfView>77,"release returns to third-person and normal FOV");
            // Exercise production Decide / navigation / LootMove, not just direct inventory methods.
            foreach(var l in g.loot)l.available=false;
            Vector3 playerPosition=p.transform.position;p.Teleport(new Vector3(600,700,600));
            ClearProtection(bot);bot.Teleport(new Vector3(0,600.1f,0));bot.AcquireWeapon(0);bot.optic=Optic.None;bot.target=bot.lastAttacker=null;bot.lastHitTime=-100;
            Set(bot,"lootTarget",null);Set(bot,"lastSeenTime",-100f);Set(bot,"think",0f);Set(bot,"initialized",false);Call(bot,"ClearPath");
            g.zoneRadius=g.nextRadius=10000;g.zoneCenter=g.nextCenter=Vector2.zero;g.elapsed=30;
            var walkVest=g.SpawnLoot(new Vector3(8,600.2f,0),LootKind.Vest2);var walkHelmet=g.SpawnLoot(new Vector3(9,600.2f,1),LootKind.Helmet2);var walkScope=g.SpawnLoot(new Vector3(10,600.2f,2),LootKind.Scope4);
            Physics.SyncTransforms();bot.enabled=true;Time.timeScale=4;float until=Time.time+18;
            while(Time.time<until&&!(walkVest.taken&&walkHelmet.taken&&walkScope.taken))yield return null;
            bot.enabled=false;Time.timeScale=1;
            Check(walkVest.taken&&walkHelmet.taken&&walkScope.taken&&bot.vestLevel==2&&bot.helmetLevel==2&&bot.optic==Optic.X4,"live AI walks to and collects vest, helmet and compatible scope without getting stuck");
            p.Teleport(playerPosition);bot.Teleport(new Vector3(0,600.1f,6));
            // AI uses the same physical items and cannot turn better sights into unlimited range.
            ClearProtection(bot);bot.AcquireWeapon(2);bot.optic=Optic.None;float engagement=bot.EngagementRange;
            foreach(var kind in new[]{LootKind.Vest2,LootKind.Helmet3,LootKind.Scope8}){var l=Spawn(kind,bot);Check(l.Collect(bot)&&!l.Collect(bot),"AI actually equips "+kind);}
            Check(bot.vestLevel==2&&bot.helmetLevel==3&&bot.optic==Optic.X8&&bot.EngagementRange==engagement,"AI gear is real and optics do not extend engagement limit");
            bot.vestDurability=41;bot.helmetDurability=73;before=g.loot.Count;bot.health=1;bot.Damage(10000,p,false,true);
            Check(bot.dead&&g.loot.Count==before+5,"AI death drops gun, separate reserve ammo, vest, helmet and optic");
            bool savedVest=false,savedHead=false,savedScope=false;for(int i=before;i<g.loot.Count;i++){var l=g.loot[i];savedVest|=l.kind==LootKind.Vest2&&l.durability==41;savedHead|=l.kind==LootKind.Helmet3&&l.durability==73;savedScope|=l.kind==LootKind.Scope8;}
            Check(savedVest&&savedHead&&savedScope,"death drops preserve wear and equipped scope");before=g.loot.Count;bot.Damage(10000,p);Check(g.loot.Count==before,"dead actor cannot duplicate equipment drops");
            ClearProtection(p);p.health=100;g.StartMatch(false,61204);Check(g.player.vestLevel==0&&g.player.helmetLevel==0&&g.player.optics[(int)Optic.X8]==0,"new match clears equipment and optics");
            string result="EQUIPMENT_"+(failed==0&&errors==0?"PASS":"FAIL")+" map="+g.mapIndex+" checks="+checks+" failed="+failed+" errors="+errors;lines.Add(result);Debug.Log(result);File.WriteAllLines(Path.Combine(folder,"results.txt"),lines);Application.logMessageReceived-=Error;Application.Quit(failed==0&&errors==0?0:1);
        }
        void Capture(string name)
        {
            g.cam.Render();var old=RenderTexture.active;var rt=RenderTexture.GetTemporary(1280,720,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);bool srgb=GL.sRGBWrite;GL.sRGBWrite=true;Graphics.Blit(g.cam.targetTexture,rt);GL.sRGBWrite=srgb;RenderTexture.active=rt;
            var image=new Texture2D(1280,720,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1280,720),0,0);image.Apply();File.WriteAllBytes(Path.Combine(folder,name+".png"),image.EncodeToPNG());Destroy(image);RenderTexture.active=old;RenderTexture.ReleaseTemporary(rt);
        }
    }
}
