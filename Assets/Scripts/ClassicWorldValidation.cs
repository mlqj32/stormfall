using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace Stormfall
{
    public sealed class ClassicWorldValidation : MonoBehaviour
    {
        StormGame g;PlayerAgent p;BotAgent bot;int failed,errors;readonly List<string> rows=new List<string>();string folder;
        static readonly BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach(){if(Array.Exists(Environment.GetCommandLineArgs(),s=>s=="-storm-classic-test")){if(SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null){StormGame.I.world.enabled=false;StormGame.I.world.GetComponent<NearGroundCover>().enabled=false;}StormGame.I.gameObject.AddComponent<ClassicWorldValidation>();}}
        void Check(bool ok,string label){if(!ok)failed++;string row=(ok?"PASS ":"FAIL ")+label;rows.Add(row);Debug.Log(row);}
        void Error(string text,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception){errors++;rows.Add(text+" "+stack);}}
        IEnumerator Start()
        {
            g=StormGame.I;folder=Path.GetFullPath("Validation/ClassicWorld/Map"+g.mapIndex);Directory.CreateDirectory(folder);Application.logMessageReceived+=Error;
            var run=Run();while(true){object current;try{if(!run.MoveNext())break;current=run.Current;}catch(Exception e){errors++;Debug.LogException(e);break;}yield return current;}
            string summary="CLASSIC_WORLD_"+(failed==0&&errors==0?"PASS":"FAIL")+" checks="+rows.Count+" failures="+failed+" errors="+errors;rows.Add(summary);Debug.Log(summary);File.WriteAllLines(Path.Combine(folder,"results.txt"),rows);Application.logMessageReceived-=Error;Application.Quit(failed==0&&errors==0?0:1);
        }
        LootPickup Pick(int index,int rounds=-1,int spare=-1,Optic optic=Optic.None)
        {var item=g.SpawnLoot(p.transform.position+Vector3.right*.8f+Vector3.up*.1f,Weapon.All[index].loot);item.rounds=rounds;item.reserveRounds=spare;item.attachedOptic=optic;Physics.SyncTransforms();Check(item.Collect(p),"actual weapon pickup "+Weapon.All[index].name);Check(!item.Collect(p),"pickup consumed once "+Weapon.All[index].name);return item;}
        int Loaded(){p.SaveWeaponSlot();int count=0;foreach(var slot in p.weaponSlots)if(!slot.Empty)count+=slot.rounds;return count;}
        IEnumerator Run()
        {
            yield return null;g.StartMatch(false,61203);g.enabled=false;g.flight.enabled=false;g.flight.staging=false;g.flight.clock=91;g.flight.aircraft.gameObject.SetActive(false);g.state=MatchState.Playing;
            g.world.enabled=false;g.world.GetComponent<NearGroundCover>().enabled=false;
            p=g.player;p.enabled=false;foreach(var a in g.actors){a.Teleport(new Vector3(500+g.actors.IndexOf(a)*3,700,500));if(a is BotAgent b)b.enabled=false;}
            bot=(BotAgent)g.actors[1];p.deployment=bot.deployment=DeploymentStage.Landed;p.Teleport(new Vector3(0,600.1f,0));bot.Teleport(new Vector3(8,600.1f,15));p.health=bot.health=10000;p.armor=bot.armor=0;
            var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);floor.name="Classic systems fixture floor";floor.transform.position=new Vector3(0,599.8f,0);floor.transform.localScale=new Vector3(100,.4f,100);Physics.SyncTransforms();
            Check(!g.HasAirdrop&&g.drops.Count==0,"no marker before first airdrop");
            Check(!g.loot.Exists(l=>l.kind==LootKind.RetiredStrike),"no strike beacons in natural map loot");
            Check(typeof(PlayerAgent).GetMethod("CallStrike")==null&&typeof(StormGame).GetMethod("StartStrike")==null,"player strike capability removed");
            var retired=g.SpawnLoot(p.transform.position,LootKind.RetiredStrike);Check(!retired.CanAccept(p)&&!retired.Collect(p),"legacy enum value cannot revive strike item");
            Pick(0,17,40);Check(p.weaponSlots[0].index==0&&p.SelectedWeaponSlot==0,"first AKM occupies primary slot 1");
            Pick(4,22,50);Check(p.weaponSlots[0].index==0&&p.weaponSlots[1].index==4,"second assault rifle keeps first rifle");
            p.AcquireOptic(Optic.X4);p.magazines[4]=11;p.SaveWeaponSlot();int reserve=p.reserves[2],before=g.loot.Count;
            Pick(5,24,7);var old=g.loot[g.loot.Count-1];
            Check(g.loot.Count==before+2&&old.WeaponIndex==4&&old.rounds==11&&old.reserveRounds==0&&old.attachedOptic==Optic.X4,"full slots drop selected M416 with exact magazine and scope");
            Check(p.reserves[2]==reserve+7&&!p.owned[4]&&p.owned[0]&&p.owned[5],"swap retains shared reserve without inventing loaded rounds");
            p.SelectWeaponSlot(0);int reserve762=p.reserves[0];before=g.loot.Count;Pick(0,5,0);
            Check(p.weaponSlots[0].rounds==5&&g.loot[g.loot.Count-1].rounds==17&&p.reserves[0]==reserve762,"same model swap drops old gun instead of converting it into free ammo");
            p.SelectWeaponSlot(1);Pick(0,9,0);p.SelectWeaponSlot(0);Check(p.magazines[0]==5,"two AKMs retain independent first magazine");p.magazines[0]=3;p.SelectWeaponSlot(1);Check(p.magazines[0]==9,"two AKMs retain independent second magazine");p.SelectWeaponSlot(0);Check(p.magazines[0]==3,"switching back retains spent rounds");
            p.AcquireOptic(Optic.RedDot);p.SelectWeaponSlot(1);Check(p.CurrentOptic==Optic.None,"identical guns cannot duplicate mounted optic");p.SelectWeaponSlot(0);Check(p.CurrentOptic==Optic.RedDot,"original identical gun retains optic");
            p.magazines[0]=0;reserve762=p.reserves[0];Check(p.BeginReload(),"slot-based gun reload starts");p.TickActions(10);p.SelectWeaponSlot(1);p.SelectWeaponSlot(0);Check(p.magazines[0]==30&&p.reserves[0]==reserve762-30,"reload survives slot switching and conserves ammo");
            Pick(13,10,0);Check(p.SelectedWeaponSlot==2&&p.weaponSlots[0].index==0&&p.weaponSlots[1].index==0,"pistol has separate slot without replacing primaries");
            before=g.loot.Count;Pick(33,4,0);Check(p.weaponSlots[2].index==33&&g.loot.Count==before+2&&g.loot[g.loot.Count-1].WeaponIndex==13,"second pistol drops old pistol only");
            p.SelectWeaponSlot(0);p.SelectWeaponSlot(2);Pick(4,13,0);Check(p.weaponSlots[0].index==4&&p.weaponSlots[1].index==0&&p.weaponSlots[2].index==33,"primary pickup while pistol selected replaces last selected primary");
            p.SelectWeaponSlot(0);p.CycleWeapon(-1);Check(p.SelectedWeaponSlot==2,"wheel cycles physical slots");
            before=g.loot.Count;Check(p.DropWeaponSlot(1)&&g.loot.Count==before+1&&p.weaponSlots[1].Empty,"manual discard creates actual ground gun");var discarded=g.loot[g.loot.Count-1];Check(discarded.rounds==9&&discarded.reserveRounds==0,"manual discard retains magazine and leaves reserve in backpack");
            Physics.SyncTransforms();Check(discarded.Collect(p)&&p.weaponSlots[1].rounds==9,"discarded weapon can be recovered with exact ammunition");
            int loaded=Loaded();g.SetPaused(true);Check(!p.DropWeaponSlot(0)&&!old.Collect(p)&&Loaded()==loaded,"pause rejects weapon drop and pickup without loss");g.SetPaused(false);
            var hud=g.GetComponent<StormHUD>();hud.inventoryOpen=true;Check(g.InventoryOpen&&g.GameplayMouseBlocked,"backpack captures gameplay mouse");hud.inventoryOpen=false;g.UpdateMapMouseCapture(false,false);
            p.EquipProtection(LootKind.Vest2);p.EquipProtection(LootKind.Helmet3);float hp=p.health;p.Damage(40,bot);Check(p.vestDurability==180&&p.helmetDurability==230&&p.health<hp,"body damage depletes only visible vest durability");p.Damage(20,bot,true);Check(p.helmetDurability==210&&p.vestDurability==180,"head damage depletes only helmet durability");
            p.vestLevel=p.helmetLevel=0;p.vestDurability=p.helmetDurability=0;
            // Check schedule boundaries across seeds without targeting any actor positions.
            for(int seed=0;seed<24;seed++)
            {
                var zone=g.redZone;zone.Initialize(g,seed);float initial=zone.NextAt;g.elapsed=initial-.1f;zone.Tick(.05f);Check(!zone.Active,"no early bombardment seed "+seed);
                g.elapsed=initial;zone.Tick(.1f);Check(zone.Active&&zone.Waves==seed+1&&Vector2.Distance(zone.Center,g.zoneCenter)+zone.Radius<=g.zoneRadius,"seeded natural zone inside current circle "+seed);
                zone.Tick(RedZone.WarningSeconds+RedZone.BombingSeconds+RedZone.FallSeconds+1);Check(!zone.Active&&zone.NextAt-g.elapsed>=RedZone.MinGap&&zone.NextAt-g.elapsed<=RedZone.MaxGap,"3-4 minute quiet gap after wave "+seed);
            }
            g.phase=4;g.elapsed=g.redZone.NextAt+1000;g.redZone.Tick(1);Check(!g.redZone.Active,"no new red zone in final phases");g.phase=0;g.elapsed=0;
            var rz=g.redZone;rz.Begin(new Vector2(0,15));float age=rz.Age;g.SetPaused(true);rz.Tick(30);Check(rz.Age==age&&!rz.Bombing,"pause freezes red-zone warning");g.SetPaused(false);
            Check(rz.Contains(new Vector3(0,0,15))&&!rz.Contains(new Vector3(1000,0,15)),"map danger region uses same world-space disk");
            hud.surveyMap=true;Check(g.TacticalMapOpen&&rz.Active,"red-zone warning state survives full map");g.Announce("其他公告","不会覆盖轰炸状态");Check(rz.Active&&rz.Age==0,"shared banner cannot erase dedicated red-zone warning");hud.surveyMap=false;
            Vector3 target=new Vector3(0,600.15f,15);bot.Teleport(target+Vector3.right*2);Physics.SyncTransforms();hp=bot.health;
            var bomb=rz.SpawnBomb(target);bomb.enabled=false;Vector3 start=bomb.transform.position;bomb.Tick(1);Check(bomb.transform.position.y<start.y&&bomb.transform.position.y>target.y&&bot.health==hp&&!bomb.Impacted,"bomb visibly falls before damage");
            age=bomb.Age;g.SetPaused(true);bomb.Tick(9);Check(bomb.Age==age&&bot.health==hp,"pause freezes bomb descent and impact");g.SetPaused(false);bomb.Tick(2.21f);Check(bomb.Impacted&&bot.health<hp,"damage occurs only when falling bomb reaches impact");hp=bot.health;bomb.Tick(5);Check(bot.health==hp,"impact cannot detonate twice");yield return null;
            var roof=GameObject.CreatePrimitive(PrimitiveType.Cube);roof.transform.position=new Vector3(0,605,15);roof.transform.localScale=new Vector3(24,.4f,24);Physics.SyncTransforms();
            var rooftop=StormGame.BombSurface(target);Check(Mathf.Abs(rooftop.y-605.35f)<.05f,"bomb impacts highest solid roof");
            hp=bot.health;g.Blast(rooftop,12,180,null,"轰炸区",true);Check(bot.health==hp,"complete roof fully shields red-zone explosion");
            bot.Teleport(new Vector3(2,605.3f,15));Physics.SyncTransforms();hp=bot.health;g.Blast(rooftop,12,180,null,"轰炸区",true);Check(bot.health<hp,"exposed rooftop still takes blast damage");
            roof.SetActive(false);Destroy(roof);bot.Teleport(new Vector3(2,600.1f,15));bot.health=1;Physics.SyncTransforms();g.Blast(target,12,180,null,"轰炸区",true);Check(bot.dead&&g.killfeed[g.killfeed.Count-1].StartsWith("轰炸区"),"red-zone death is correctly attributed");
            g.nextCenter=Vector2.zero;g.nextRadius=80;before=g.loot.Count;g.DropSupplies();Check(g.drops.Count==1&&g.loot.Count==before,"first actual airdrop creates marker but no premature payload");
            Time.timeScale=8;yield return new WaitForSeconds(9.3f);Time.timeScale=1;
            Check(g.loot.Count==before+5&&!g.loot.Exists(l=>l.kind==LootKind.RetiredStrike&&l.available&&!l.taken&&l!=retired),"landed airdrop has five usable supplies and no beacon");
            var plume=FindFirstObjectByType<AirdropSmoke>();Check(plume&&plume.Plume.isPlaying&&plume.Plume.main.startColor.color.r>plume.Plume.main.startColor.color.g*10,"landed airdrop emits actual red smoke particles");
            Vector3 first=g.LatestAirdrop;g.nextCenter=new Vector2(600,600);g.DropSupplies();Check(g.drops.Count==1&&g.LatestAirdrop!=first,"next wave replaces marker without retaining previous locations");
            var safe=(LineRenderer)typeof(StormGame).GetField("safeRing",Private).GetValue(g);typeof(StormGame).GetMethod("UpdateStorm",Private).Invoke(g,null);Check(!safe.enabled,"world safe-ring chords cannot draw lines across the sky");
            Check(RenderSettings.skybox.shader.name=="Stormfall/SeamlessSky","sky uses wrapped longitude gradients, not seam-spanning implicit mip gradients");
            Check(VisualLibrary.I.sky.wrapModeU==TextureWrapMode.Repeat&&VisualLibrary.I.sky.wrapModeV==TextureWrapMode.Clamp,"panoramic sky wraps longitude without clamping seam");
            if(Array.Exists(Environment.GetCommandLineArgs(),s=>s=="-storm-classic-visual"))
            {
                floor.SetActive(false);foreach(var actor in g.actors)if(actor&&actor!=p)actor.gameObject.SetActive(false);
                p.visual.gameObject.SetActive(false);p.HideHeldWeapons();
                g.world.enabled=true;g.world.GetComponent<NearGroundCover>().enabled=true;
                p.Teleport(first+new Vector3(0,0,-35));p.health=100;p.EquipProtection(LootKind.Vest2);p.EquipProtection(LootKind.Helmet3);g.world.UpdateSectors(p.transform.position,true);g.cam.transform.position=p.transform.position+Vector3.up*7;g.cam.transform.LookAt(first+Vector3.up*12);g.cam.fieldOfView=65;g.bannerTime=g.toastTime=0;p.hurt=0;
                for(int i=0;i<50;i++)yield return null;
                yield return new WaitForSeconds(8);Capture("airdrop-smoke");
                var visualBomb=rz.SpawnBomb(first+Vector3.right*8);visualBomb.enabled=false;g.cam.fieldOfView=35;
                for(int i=0;i<56;i++){visualBomb.Tick(.05f);g.cam.transform.LookAt(visualBomb.transform.position);yield return null;}
                Capture("falling-bomb");visualBomb.gameObject.SetActive(false);g.cam.fieldOfView=65;
                for(int heading=0;heading<4;heading++){g.cam.transform.rotation=Quaternion.Euler(-25,heading*90,0);for(int i=0;i<8;i++)yield return null;Capture("sky-"+heading);}
                int mask=g.cam.cullingMask;g.cam.cullingMask=0;g.cam.GetComponent<VisualPipeline>().ResetTemporal("sky isolation");for(int i=0;i<8;i++)yield return null;Capture("diagnostic-sky-only");g.cam.cullingMask=mask;
                var lines=FindObjectsByType<LineRenderer>(FindObjectsSortMode.None);var lineStates=new bool[lines.Length];for(int i=0;i<lines.Length;i++){lineStates[i]=lines[i].enabled;lines[i].enabled=false;}
                g.cam.GetComponent<VisualPipeline>().ResetTemporal("line isolation");for(int i=0;i<8;i++)yield return null;Capture("diagnostic-no-lines");for(int i=0;i<lines.Length;i++)if(lines[i])lines[i].enabled=lineStates[i];
                g.world.gameObject.SetActive(false);g.cam.GetComponent<VisualPipeline>().ResetTemporal("world isolation");for(int i=0;i<8;i++)yield return null;Capture("diagnostic-no-world");g.world.gameObject.SetActive(true);
                g.matchRoot.gameObject.SetActive(false);g.cam.GetComponent<VisualPipeline>().ResetTemporal("actor isolation");for(int i=0;i<8;i++)yield return null;Capture("diagnostic-no-match");g.matchRoot.gameObject.SetActive(true);
                g.cam.transform.LookAt(first+Vector3.up*18);hud.inventoryOpen=true;
                for(int i=0;i<10;i++)yield return null;
                ScreenCapture.CaptureScreenshot(Path.Combine(folder,"backpack-hud.png"));yield return new WaitForSeconds(1);
                hud.inventoryOpen=false;hud.surveyMap=true;ScreenCapture.CaptureScreenshot(Path.Combine(folder,"map-hud.png"));yield return new WaitForSeconds(1);hud.surveyMap=false;
            }
            g.StartMatch(false,61204);Check(!g.HasAirdrop&&!g.redZone.Active&&g.player.weaponSlots[0].Empty&&g.player.weaponSlots[1].Empty&&g.player.weaponSlots[2].Empty&&!hud.inventoryOpen,"new match resets world events, markers and physical inventory");
        }
        void Capture(string name)
        {
            var camera=g.cam;camera.Render();var previous=RenderTexture.active;bool srgb=GL.sRGBWrite;var rt=RenderTexture.GetTemporary(1280,720,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);GL.sRGBWrite=true;Graphics.Blit(camera.targetTexture,rt);GL.sRGBWrite=srgb;RenderTexture.active=rt;
            var image=new Texture2D(1280,720,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1280,720),0,0);image.Apply();File.WriteAllBytes(Path.Combine(folder,name+".png"),image.EncodeToPNG());Destroy(image);RenderTexture.active=previous;RenderTexture.ReleaseTemporary(rt);
        }
    }
}
