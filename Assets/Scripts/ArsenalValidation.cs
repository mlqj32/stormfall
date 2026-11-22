using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;
using Random=UnityEngine.Random;

namespace Stormfall
{
    public sealed class ArsenalValidation : MonoBehaviour
    {
        const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        static void Set(object o,string f,object v)=>o.GetType().GetField(f,Private).SetValue(o,v);
        static object Call(object o,string f,params object[] args)=>o.GetType().GetMethod(f,Private).Invoke(o,args);
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach()
        {if(Array.Exists(Environment.GetCommandLineArgs(),s=>s=="-storm-arsenal-test")){var g=StormGame.I;g.world.enabled=false;g.world.GetComponent<NearGroundCover>().enabled=false;g.gameObject.AddComponent<ArsenalValidation>();}}
        int checks,failed,errors;string folder;readonly List<string> lines=new List<string>();
        void Check(bool ok,string label){checks++;if(!ok)failed++;Log((ok?"PASS ":"FAIL ")+label);}
        void Log(string s){lines.Add(s);Debug.Log(s);}
        void Error(string s,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception){errors++;lines.Add(s+" "+stack);}}
        IEnumerator Start()
        {
            Application.logMessageReceived+=Error;var g=StormGame.I;folder=Path.GetFullPath("Validation/Equipment/Arsenal/Map"+g.mapIndex);Directory.CreateDirectory(folder);
            yield return null;g.StartMatch(false,61203);g.enabled=false;g.flight.enabled=false;g.state=MatchState.Playing;g.elapsed=30;
            var names=new HashSet<string>();var kinds=new HashSet<LootKind>();var categories=new HashSet<WeaponClass>();float weights=0;
            foreach(var w in Weapon.All){names.Add(w.name);kinds.Add(w.loot);categories.Add(w.category);weights+=w.groundWeight;}
            Check(names.Count==40&&kinds.Count==40&&categories.Count==7&&Mathf.Abs(weights-100)<.001f,"40 unique named guns / 7 classes / 100 percent ground quota");
            int[] counts=new int[Weapon.All.Length],old=new int[4];int ammunition=0,ground=0,upper=0;
            var rows=new List<string>{"weapon,ground_weight,actual_count,capacity,ammo,max_range,ai_range"};
            var byBuilding=new Dictionary<Vector3,List<int>>();
            for(int i=0;i<g.world.lootAnchors.Count;i++)
            {
                var a=g.world.lootAnchors[i];if(!byBuilding.TryGetValue(a.entry,out var group)){group=new List<int>();byBuilding[a.entry]=group;}group.Add(i);
                if(!a.outdoor&&a.groundFloor&&i%2==1)old[(i/2)%4]++;
                var l=g.loot[i];if(l.IsWeapon){counts[l.WeaponIndex]++;if(a.groundFloor)ground++;else upper++;}if(Weapon.IsAmmo(l.kind))ammunition++;
            }
            Log("ALLOCATION map="+g.mapIndex+" buildings="+g.world.BuildingCount+" locations="+byBuilding.Count+" anchors="+g.loot.Count+" guns="+(ground+upper)+" ground="+ground+" upper="+upper+" ammoPacks="+ammunition+" previousGuns="+string.Join("/",old));
            for(int i=0;i<Weapon.All.Length;i++){var w=Weapon.All[i];rows.Add(w.name+","+w.groundWeight+","+counts[i]+","+w.capacity+","+Weapon.AmmoNames[(int)w.ammunition]+","+w.range+","+w.botRange);Check(w.groundWeight==0?counts[i]==0:counts[i]>0,"actual map count "+w.name+"="+counts[i]);}
            File.WriteAllLines(Path.Combine(folder,"weapons.csv"),rows);
            var districtGuns=new int[25];var districtPrimary=new int[25];var districtBuildings=new int[25];
            foreach(var pair in byBuilding){int d=LootDistribution.District(g.world.lootAnchors[pair.Value[0]]);districtBuildings[d]++;foreach(int i in pair.Value)if(g.loot[i].IsWeapon){districtGuns[d]++;var w=Weapon.All[g.loot[i].WeaponIndex];if(w.category==WeaponClass.Assault||w.category==WeaponClass.SMG)districtPrimary[d]++;}}
            rows=new List<string>{"district,supply_locations,weapons,assault_or_smg"};for(int d=0;d<25;d++){rows.Add(d+","+districtBuildings[d]+","+districtGuns[d]+","+districtPrimary[d]);Check(districtBuildings[d]>0&&districtGuns[d]>=districtBuildings[d]&&districtPrimary[d]>=2,"district "+d+" buildings="+districtBuildings[d]+" weapons="+districtGuns[d]+" primary="+districtPrimary[d]);}File.WriteAllLines(Path.Combine(folder,"districts.csv"),rows);
            var plan=LootDistribution.Build(g.world.lootAnchors,61203);bool same=true;for(int i=0;i<plan.Length;i++)same&=plan[i]==g.loot[i].kind;Check(same,"live match uses deterministic allocation plan");
            for(int seed=1;seed<=40;seed++)
            {
                var allocation=LootDistribution.Build(g.world.lootAnchors,seed);int guns=0;bool valid=true;int[] histogram=new int[Weapon.All.Length];
                foreach(var pair in byBuilding)
                {
                    int floorGuns=0;var ammoKinds=new HashSet<LootKind>();foreach(int i in pair.Value)if(Weapon.IsAmmo(allocation[i]))ammoKinds.Add(allocation[i]);
                    foreach(int i in pair.Value){int index=Weapon.FromLoot(allocation[i]);if(index<0)continue;histogram[index]++;guns++;if(g.world.lootAnchors[i].groundFloor)floorGuns++;valid&=ammoKinds.Contains(Weapon.AmmoLoot(Weapon.All[index].ammunition));}
                    valid&=floorGuns>=1;
                }
                valid&=guns>=byBuilding.Count&&guns<=byBuilding.Count*1.4;
                for(int w=0;w<Weapon.All.Length;w++)valid&=Weapon.All[w].groundWeight==0?histogram[w]==0:Mathf.Abs(histogram[w]-guns*Weapon.All[w].groundWeight/100f)<=1.01f;
                Check(valid,"seed "+seed+" reachable ground gun / paired ammo / rarity quotas / no ground airdrop-exclusive gun; guns="+guns);
            }
            var changed=LootDistribution.Build(g.world.lootAnchors,61204);int different=0;for(int i=0;i<plan.Length;i++)if(plan[i]!=changed[i])different++;Check(different>plan.Length*.3f,"new seed changes loot positions / choices changed="+different);
            foreach(var a in g.actors){a.Teleport(new Vector3(600+g.actors.IndexOf(a)*3,700,600));if(a is BotAgent b)b.enabled=false;if(a is PlayerAgent p)p.enabled=false;}
            var player=g.player;var bot=(BotAgent)g.actors[1];g.zoneRadius=g.nextRadius=10000;g.zoneCenter=g.nextCenter=Vector2.zero;
            var floor=new GameObject("Arsenal test floor");floor.transform.position=new Vector3(0,599.9f,0);floor.AddComponent<BoxCollider>().size=new Vector3(100,.2f,100);
            int outdoorLocations=0;foreach(var pair in byBuilding)
            {
                var anchor=g.world.lootAnchors[pair.Value[0]];if(!anchor.outdoor)continue;outdoorLocations++;
                player.deployment=DeploymentStage.Landed;player.Teleport(anchor.entry);g.world.UpdateSectors(anchor.entry,true);Physics.SyncTransforms();
                bool accessible=true;foreach(int slot in pair.Value)accessible&=g.loot[slot].CanCollect(player);
                Check(accessible,"outdoor district supply can actually be collected district="+anchor.district+" position="+anchor.entry);
            }
            Log("OUTDOOR_SUPPLY locations="+outdoorLocations);
            for(int index=0;index<Weapon.All.Length;index++)
            {
                var w=Weapon.All[index];player.Teleport(new Vector3(0,600.1f,0));player.transform.rotation=Quaternion.identity;player.deployment=DeploymentStage.Landed;player.health=10000;player.armor=0;
                bot.Teleport(new Vector3(20,600.1f,0));bot.deployment=DeploymentStage.Landed;bot.health=10000;bot.armor=0;bot.weaponType=-1;bot.reserve=0;
                var pickup=g.SpawnLoot(player.transform.position+Vector3.forward,w.loot);Physics.SyncTransforms();Check(pickup.Collect(player)&&player.weaponIndex==index&&player.magazines[index]==w.capacity,"player picks up / equips "+w.name);
                Check(!pickup.Collect(player),"pickup consumed exactly once "+w.name);
                player.aiming=true;bot.Teleport(new Vector3(0,600.1f,5));g.cam.transform.SetPositionAndRotation(new Vector3(0,601.25f,.6f),Quaternion.identity);Physics.SyncTransforms();Set(player,"fireTime",0f);Random.InitState(123);
                float hp=bot.health;Check(player.TryFire()&&bot.health<hp&&player.magazines[index]==w.capacity-1,"actual player ray damages target / spends ammo "+w.name);
                player.magazines[index]=0;int reserve=player.ReserveAmmo;Check(player.BeginReload(),"starts reload "+w.name);player.TickActions(w.reload+.1f);Check(player.magazines[index]==w.capacity&&player.ReserveAmmo==reserve-w.capacity,"reload consumes matching caliber "+w.name);
                bot.Teleport(new Vector3(20,600.1f,0));var botPickup=g.SpawnLoot(bot.transform.position+Vector3.forward,w.loot);Physics.SyncTransforms();Check(botPickup.Collect(bot)&&bot.weaponType==index&&bot.MagazineAmmo==w.capacity,"AI picks up / equips "+w.name);
                player.Teleport(new Vector3(20,600.1f,5));bot.transform.rotation=Quaternion.identity;bot.target=player;bot.velocity=player.velocity=Vector3.zero;
                Set(bot,"aimTarget",player);Set(bot,"aimPoint",player.transform.position+Vector3.up*1.15f);Set(bot,"aimReady",0f);Set(bot,"shot",0f);Set(bot,"reloadUntil",0f);Set(bot,"burstLeft",0);Physics.SyncTransforms();Random.InitState(123);hp=player.health;
                Call(bot,"Shoot");Check(player.health<hp&&bot.MagazineAmmo==w.capacity-1,"actual AI ray damages target / spends ammo "+w.name);
                Check(w.botRange<=140,"previous perception safety limit retained "+w.name);
                player.aiming=false;yield return null;
            }
            foreach(var slot in player.weaponSlots)slot.index=-1;for(int i=0;i<player.owned.Length;i++)player.owned[i]=true;player.SwitchWeapon(0);
            foreach(WeaponClass category in Enum.GetValues(typeof(WeaponClass)))
            {
                var expected=new HashSet<int>();for(int i=0;i<Weapon.All.Length;i++)if(Weapon.All[i].category==category)expected.Add(i);
                player.SwitchWeapon(new List<int>(expected)[0]);int first=player.weaponIndex;var visited=new HashSet<int>();
                for(int i=0;i<expected.Count;i++){player.CycleClass(category);visited.Add(player.weaponIndex);}
                Check(visited.SetEquals(expected)&&player.weaponIndex==first,"class key visits every owned gun and wraps "+category);
            }
            player.SwitchWeapon(0);player.CycleWeapon(-1);Check(player.weaponIndex==Weapon.All.Length-1,"reverse wheel wraps to last gun");player.CycleWeapon(1);Check(player.weaponIndex==0,"forward wheel wraps to AKM");
            yield return CheckBursts(player,bot);
            var dropTypes=new HashSet<int>();bool validDrop=true;for(int sample=0;sample<=1500;sample++){int choice=Weapon.SelectAirdrop(sample/1500f);dropTypes.Add(choice);validDrop&=Weapon.All[choice].airdropWeight>0;}
            Check(validDrop&&dropTypes.Count==6,"airdrop selection covers all six rare guns and excludes ground-only guns");
            player.Teleport(new Vector3(0,600.1f,0));bot.Teleport(new Vector3(20,600.1f,0));var shared=g.SpawnLoot(player.transform.position+Vector3.forward,LootKind.Ammo556);int before=player.reserves[2];Physics.SyncTransforms();Check(shared.Collect(player)&&player.reserves[2]==before+60,"5.56mm adds one shared pool, not one pack per gun");player.SwitchWeapon(4);int sharedPool=player.ReserveAmmo;player.SwitchWeapon(10);Check(player.ReserveAmmo==sharedPool,"M416 and M249 share 5.56mm reserve");
            var special=g.SpawnLoot(player.transform.position+Vector3.forward,LootKind.Ammo300);int specialBefore=player.reserves[5];before=player.reserves[2];Physics.SyncTransforms();Check(special.Collect(player)&&player.reserves[5]==specialBefore+10&&player.reserves[2]==before,"AWM ammunition adds only .300 pool");
            bot.AcquireWeapon(10);var wrong=g.SpawnLoot(bot.transform.position+Vector3.forward,LootKind.Ammo762);Physics.SyncTransforms();Check(!wrong.Collect(bot)&&!wrong.taken,"AI rejects incompatible ammunition");
            Set(bot,"ammo",3);bot.reserve=7;int lootBefore=g.loot.Count;bot.Damage(100000,player);Check(bot.dead&&g.loot.Count==lootBefore+2,"AI death creates finite weapon and separate reserve ammunition");var dropped=g.loot[lootBefore];var droppedAmmo=g.loot[lootBefore+1];Check(dropped.WeaponIndex==10&&dropped.rounds==3&&dropped.reserveRounds==0&&droppedAmmo.ammoCount==7,"M249 death drops preserve magazine and separate reserve rounds");player.Teleport(dropped.transform.position-Vector3.forward);Physics.SyncTransforms();before=player.reserves[2];Check(dropped.Collect(player)&&player.reserves[2]==before&&player.magazines[10]==3,"weapon pickup preserves dropped magazine without fabricating reserves");Check(droppedAmmo.Collect(player)&&player.reserves[2]==before+7&&!droppedAmmo.Collect(player),"separate reserve pickup transfers exactly once");
            int supplyStart=g.loot.Count;g.nextCenter=Vector2.zero;g.nextRadius=120;Time.timeScale=8;
            yield return (IEnumerator)Call(g,"Airdrop");Time.timeScale=1;
            var rare=g.loot[supplyStart];Check(g.loot.Count==supplyStart+5&&rare.IsWeapon&&Weapon.All[rare.WeaponIndex].airdropWeight>0,"actual descending airdrop contains a valid rare gun plus four supplies");
            Check(g.loot[supplyStart+1].kind==Weapon.AmmoLoot(Weapon.All[rare.WeaponIndex].ammunition),"actual airdrop includes ammunition matching its weapon");
            Log("AIRDROP weapon="+Weapon.All[rare.WeaponIndex].name);
            if(Array.Exists(Environment.GetCommandLineArgs(),s=>s=="-storm-arsenal-visual"))yield return CaptureModels();
            string result="ARSENAL_"+(failed==0&&errors==0?"PASS":"FAIL")+" map="+g.mapIndex+" checks="+checks+" failed="+failed+" errors="+errors;Log(result);File.WriteAllLines(Path.Combine(folder,"results.txt"),lines);Application.logMessageReceived-=Error;Application.Quit(failed==0&&errors==0?0:1);
        }
        IEnumerator CheckBursts(PlayerAgent player,BotAgent bot)
        {
            player.Teleport(new Vector3(0,600.1f,0));player.health=10000;player.armor=0;player.aiming=true;
            bot.Teleport(new Vector3(0,600.1f,5));bot.health=10000;bot.armor=0;
            StormGame.I.cam.transform.SetPositionAndRotation(new Vector3(0,601.25f,.6f),Quaternion.identity);Physics.SyncTransforms();
            foreach(int index in new[]{14,19})
            {
                var w=Weapon.All[index];player.SwitchWeapon(index);player.magazines[index]=w.capacity;Set(player,"fireTime",0f);float hp=bot.health;
                Check(player.TryFire()&&!player.TryFire(),"one trigger starts one burst "+w.name);
                for(int n=1;n<w.burstCount;n++){
                    int ammo=player.magazines[index];player.TickActions(0);Check(player.magazines[index]==ammo,"burst respects shot interval "+w.name);
                    yield return new WaitForSeconds(w.interval+.025f);player.TickActions(w.interval);
                }
                Check(player.magazines[index]==w.capacity-w.burstCount&&bot.health<hp-w.damage*1.5f,"timed burst fires exact rounds and real hits "+w.name);
                Check(!player.TryFire(),"burst recovery blocks immediate retrigger "+w.name);
                yield return new WaitForSeconds(w.burstPause+.025f);player.TickActions(w.burstPause);
                Check(player.magazines[index]==w.capacity-w.burstCount&&player.TryFire(),"burst ends without held trigger and restarts after cooldown "+w.name);
                player.SwitchWeapon(0);yield return new WaitForSeconds(w.interval+.025f);int switchedAmmo=player.magazines[0];player.TickActions(w.interval);
                Check(player.magazines[0]==switchedAmmo&&player.magazines[index]==w.capacity-w.burstCount-1,"switch cancels pending burst "+w.name);
                player.SwitchWeapon(index);player.magazines[index]=1;Set(player,"fireTime",0f);player.TryFire();yield return new WaitForSeconds(w.interval+.025f);player.TickActions(w.interval);
                Check(player.magazines[index]==0&&!player.TryFire(),"one-round magazine never fires phantom burst rounds "+w.name);
                player.SwitchWeapon(index);player.magazines[index]=w.capacity;Set(player,"fireTime",0f);player.TryFire();Check(player.BeginReload(),"reload interrupts burst "+w.name);
                yield return new WaitForSeconds(w.interval+.025f);player.TickActions(.01f);Check(player.magazines[index]==w.capacity-1,"no queued shot during reload "+w.name);
                player.SwitchWeapon(index);Set(player,"fireTime",0f);player.TryFire();player.health=40;player.medkits=2;Check(player.BeginUse(false),"medical use interrupts burst "+w.name);
                int remaining=player.magazines[index];yield return new WaitForSeconds(w.interval+.025f);player.TickActions(.01f);Check(player.magazines[index]==remaining&&player.useRemaining>0,"no queued shot during healing "+w.name);
                player.SwitchWeapon(index);Set(player,"fireTime",0f);player.TryFire();player.handsSelected=true;remaining=player.magazines[index];yield return new WaitForSeconds(w.interval+.025f);player.TickActions(.01f);
                Check(player.magazines[index]==remaining,"holstering cancels queued burst "+w.name);player.handsSelected=false;
                player.SwitchWeapon(index);Set(player,"fireTime",0f);player.TryFire();remaining=player.magazines[index];var hud=StormGame.I.GetComponent<StormHUD>();hud.surveyMap=true;
                yield return new WaitForSeconds(w.interval+.025f);player.TickActions(.01f);hud.surveyMap=false;player.TickActions(.01f);
                Check(player.magazines[index]==remaining,"map cancels pending rounds without resumed shots "+w.name);
                player.SwitchWeapon(index);Set(player,"fireTime",0f);player.TryFire();remaining=player.magazines[index];player.sprinting=true;
                yield return new WaitForSeconds(w.interval+.025f);player.TickActions(.01f);player.sprinting=false;player.TickActions(.01f);
                Check(player.magazines[index]==remaining,"sprint cancels pending rounds "+w.name);
                player.SwitchWeapon(index);Set(player,"fireTime",0f);player.TryFire();remaining=player.magazines[index];player.deployment=DeploymentStage.Aboard;player.TickActions(.01f);player.deployment=DeploymentStage.Landed;
                yield return new WaitForSeconds(w.interval+.025f);player.TickActions(.01f);Check(player.magazines[index]==remaining,"equipment-disabled state cancels pending rounds "+w.name);
            }
            player.SwitchWeapon(0);player.health=10000;player.aiming=false;
        }
        IEnumerator CaptureModels()
        {
            var stage=new GameObject("Weapon visual inspection");stage.transform.position=new Vector3(0,650,0);
            var camera=new GameObject("Weapon inspection camera").AddComponent<Camera>();camera.transform.position=stage.transform.position+new Vector3(1.7f,.8f,1.8f);camera.transform.LookAt(stage.transform.position+new Vector3(0,0,.35f));camera.cullingMask=1<<30;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.065f,.085f,.105f);camera.fieldOfView=40;
            var light=new GameObject("Weapon studio light").AddComponent<Light>();light.type=LightType.Directional;light.intensity=2;light.cullingMask=1<<30;light.transform.rotation=Quaternion.Euler(40,-40,0);
            var rt=new RenderTexture(900,600,24);camera.targetTexture=rt;
            for(int i=0;i<Weapon.All.Length;i++)
            {
                var model=Combatant.MakeGun(stage.transform,i);foreach(var t in model.GetComponentsInChildren<Transform>())t.gameObject.layer=30;
                yield return null;camera.Render();var previous=RenderTexture.active;RenderTexture.active=rt;var image=new Texture2D(900,600,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,900,600),0,0);image.Apply();File.WriteAllBytes(Path.Combine(folder,"weapon-"+i+".png"),image.EncodeToPNG());RenderTexture.active=previous;Destroy(image);model.gameObject.SetActive(false);Destroy(model.gameObject);
            }
            camera.targetTexture=null;rt.Release();Destroy(rt);Destroy(camera.gameObject);Destroy(light.gameObject);Destroy(stage);
            var g=StormGame.I;var player=g.player;player.Teleport(new Vector3(0,600.1f,0));player.health=100;player.armor=50;player.yaw=player.pitch=0;player.velocity=Vector3.zero;player.hurt=0;StormFX.I.shake=0;g.bannerTime=g.toastTime=0;g.threatTime=0;
            foreach(int index in new[]{10,11,13,8,9,14,21,31,32,34,37,39})
            {
                player.owned[index]=true;player.SwitchWeapon(index);player.SetPerspective(false);player.aiming=false;
                for(int frame=0;frame<8;frame++){Call(player,"LateUpdate");yield return null;}
                CaptureScene("scene-"+index);
                if(Weapon.All[index].Scoped){player.AcquireOptic(Optic.X4);player.aiming=true;for(int frame=0;frame<24;frame++){Call(player,"LateUpdate");g.cam.Render();yield return null;}Check(player.IsScoped,"new sniper uses scope camera "+Weapon.All[index].name);CaptureScene("scope-scene-"+index);player.aiming=false;}
            }
        }
        void CaptureScene(string name)
        {
            var camera=StormGame.I.cam;camera.Render();var previous=RenderTexture.active;bool srgb=GL.sRGBWrite;
            var rt=RenderTexture.GetTemporary(1280,720,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            GL.sRGBWrite=true;Graphics.Blit(camera.targetTexture,rt);GL.sRGBWrite=srgb;RenderTexture.active=rt;
            var image=new Texture2D(1280,720,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1280,720),0,0);image.Apply();
            var pixels=image.GetPixels32();int min=765,max=0;for(int i=0;i<pixels.Length;i+=31){var c=pixels[i];int value=c.r+c.g+c.b;min=Mathf.Min(min,value);max=Mathf.Max(max,value);}
            Check(max>60&&max-min>30,"rendered camera image contains visible scene "+name);
            File.WriteAllBytes(Path.Combine(folder,name+".png"),image.EncodeToPNG());Destroy(image);RenderTexture.active=previous;RenderTexture.ReleaseTemporary(rt);
        }
    }
}
