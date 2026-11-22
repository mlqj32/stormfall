using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Stormfall
{
    public sealed class SurvivalValidation : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach(){if(Array.Exists(Environment.GetCommandLineArgs(),s=>s=="-storm-survival-test"))StormGame.I.gameObject.AddComponent<SurvivalValidation>();}
        int checks,failed,errors;string folder;readonly List<string> results=new List<string>();
        void Check(bool ok,string label){checks++;results.Add((ok?"PASS ":"FAIL ")+label);if(!ok){failed++;Debug.LogError("SURVIVAL_CHECK_FAIL "+label);}}
        void Log(string m,string s,LogType t){if(t==LogType.Exception||t==LogType.Error&&!m.StartsWith("SURVIVAL_CHECK_FAIL")){errors++;results.Add(m+" "+s);}}
        IEnumerator Shot(string name){yield return new WaitForEndOfFrame();ScreenCapture.CaptureScreenshot(Path.Combine(folder,name+".png"));yield return null;}
        IEnumerator Start()
        {
            folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../../Validation/SurvivalUI/Player"));Directory.CreateDirectory(folder);Application.logMessageReceived+=Log;
            var g=StormGame.I;yield return new WaitForSeconds(1);var hud=g.GetComponent<StormHUD>();Debug.Log("SURVIVAL_TEST_STARTED");
            yield return Shot("01-menu-1600");hud.showHelp=true;yield return Shot("02-guide");hud.showHelp=false;hud.showSettings=true;yield return Shot("03-settings");hud.showSettings=false;
            Screen.SetResolution(1280,720,false);yield return new WaitForSeconds(.5f);yield return Shot("04-menu-1280");Screen.SetResolution(1600,900,false);yield return new WaitForSeconds(.5f);
            g.StartMatch(false,81730);yield return null;Check(g.Alive==100&&g.flight.staging&&g.flight.Aboard==0,"100 unarmed participants on birth island");yield return new WaitForSeconds(AirborneDeployment.SpawnIslandTime+.25f);yield return null;Check(g.flight.Aboard==100,"100 unarmed participants preserved");Check(!g.player.TryPunch(),"punch prohibited aboard");yield return Shot("05-cabin-ui");
            g.flight.enabled=false;g.flight.aircraft.gameObject.SetActive(false);foreach(var a in g.actors)if(a is BotAgent b)b.enabled=false;
            var p=g.player;var enemy=(BotAgent)g.actors[1];Vector3 ground=IslandLayout.Deployments[1];
            p.deployment=enemy.deployment=DeploymentStage.Landed;p.motor.enabled=enemy.motor.enabled=true;enemy.headHitbox.enabled=true;p.Teleport(ground+Vector3.up*.1f);enemy.Teleport(ground+Vector3.forward*1.6f+Vector3.up*.1f);
            p.yaw=0;p.pitch=0;p.thirdPerson=false;g.state=MatchState.Playing;g.flight.clock=91;g.bannerTime=0;g.world.UpdateSectors(ground,true);p.visual.localRotation=enemy.visual.localRotation=Quaternion.identity;enemy.armor=0;enemy.health=100;
            foreach(var r in enemy.visual.GetComponentsInChildren<Renderer>(true))r.enabled=true;enemy.gun.gameObject.SetActive(false);if(enemy.leftLeg)enemy.leftLeg.localRotation=Quaternion.identity;if(enemy.rightLeg)enemy.rightLeg.localRotation=Quaternion.identity;
            yield return new WaitForSeconds(.5f);Physics.SyncTransforms();Check(!p.HasWeapon,"empty hands remain selected");Check(p.TryPunch(),"left click action starts punch");Check(!p.TryPunch(),"punch cadence prevents spam");yield return new WaitForSeconds(.2f);Check(enemy.health==72,"nearby punch deals exactly 28 damage");yield return Shot("06-punch-contact");
            yield return new WaitForSeconds(.4f);enemy.Teleport(ground+Vector3.forward*4);yield return null;float health=enemy.health;p.TryPunch();yield return new WaitForSeconds(.2f);Check(enemy.health==health,"punch cannot reach 4m");
            yield return new WaitForSeconds(.4f);enemy.Teleport(ground+Vector3.forward*1.6f);var wall=GameObject.CreatePrimitive(PrimitiveType.Cube);wall.name="Melee wall test fixture";wall.transform.position=ground+Vector3.forward*.8f+Vector3.up*1.2f;wall.transform.localScale=new Vector3(2,2.4f,.2f);Physics.SyncTransforms();health=enemy.health;p.TryPunch();yield return new WaitForSeconds(.2f);Check(enemy.health==health,"wall blocks melee damage");Destroy(wall);yield return new WaitForSeconds(.4f);
            enemy.melee.TryStart((p.Eye-enemy.Eye).normalized);yield return new WaitForSeconds(.2f);Check(p.health<100,"unarmed AI can punch");p.health=100;p.hurt=0;
            p.owned[0]=true;p.magazines[0]=30;p.SwitchWeapon(0);Check(!p.TryPunch(),"gun in hand prevents fist attack");p.handsSelected=true;Check(!p.HasWeapon,"holstering enables empty hands");yield return new WaitForSeconds(.4f);Check(p.TryPunch(),"fists available after holstering");
            // Real ocean coordinates on the generated island, with a nearby traversable shore.
            Vector3 sea=Vector3.zero,shore=Vector3.zero;float closest=float.PositiveInfinity;
            for(int x=-3600;x<=3600;x+=40)for(int z=-3600;z<=3600;z+=40){float h=IslandWorld.Height(x,z);if(h< -2&&h> -4){float d=(new Vector2(x,z)-new Vector2(ground.x,ground.z)).sqrMagnitude;if(d<closest){closest=d;sea=new Vector3(x,WaterMotion.SeaLevel-1.25f,z);}}}
            Check(!float.IsInfinity(closest)&&WaterMotion.DeepWater(sea),"deep ocean test point found");p.Teleport(sea);float lowest=100;for(int i=0;i<24;i++){float angle=i*15;Vector3 dir=Quaternion.Euler(0,angle,0)*Vector3.forward;float h=IslandWorld.Height(sea.x+dir.x*20,sea.z+dir.z*20);if(h<lowest){lowest=h;p.yaw=angle;}}p.pitch=4;p.thirdPerson=true;g.world.UpdateSectors(sea,true);yield return null;
            p.water.Step(Vector2.up,false,false,false,p.yaw,0,.02f);Check(p.water.swimming,"water entry enables swimming");float hp=p.health;Vector3 start=p.transform.position;
            for(int i=0;i<150;i++)p.water.Step(Vector2.up,false,false,false,p.yaw,0,.02f);
            Check(Vector2.Distance(new Vector2(start.x,start.z),new Vector2(p.transform.position.x,p.transform.position.z))>7,"surface swim travels over 7m in 3s");Check(p.health==hp&&p.transform.position.y> -2,"surface float prevents fall death");
            Check(!p.TryFire()&&!p.TryPunch()&&!p.ThrowGrenade()&&!p.BeginReload(),"water suppresses combat and reload");yield return Shot("07-surface-swimming");
            p.thirdPerson=false;p.pitch=15;for(int i=0;i<100;i++)p.water.Step(Vector2.zero,false,true,false,p.yaw,0,.02f);
            Check(p.water.submerged&&p.water.oxygen<WaterMotion.BreathSeconds,"diving consumes oxygen");yield return Shot("08-underwater-oxygen");
            p.water.oxygen=.1f;hp=p.health;for(int i=0;i<70;i++)p.water.Step(Vector2.zero,false,true,false,p.yaw,0,.02f);Check(p.health<hp,"no oxygen causes drowning damage");
            for(int i=0;i<220;i++)p.water.Step(Vector2.zero,false,false,true,p.yaw,0,.02f);Check(!p.water.submerged&&p.water.oxygen>2,"surfacing restores oxygen");
            // Walk a measured segment from shallow water onto actual terrain, without teleporting across shore.
            start=sea;float best=999999;
            for(int r=10;r<=200;r+=10)for(int i=0;i<48;i++){float a=i*Mathf.PI*2/48;Vector3 q=IslandWorld.Ground(sea.x+Mathf.Sin(a)*r,sea.z+Mathf.Cos(a)*r,.15f);if(q.y>.6f&&(q-sea).sqrMagnitude<best){best=(q-sea).sqrMagnitude;shore=q;}}
            Check(best<999999,"nearby natural shore found");p.Teleport(sea);Vector3 direction=shore-sea;direction.y=0;float heading=Quaternion.LookRotation(direction).eulerAngles.y;bool reached=false;
            for(int i=0;i<4000;i++){if(!p.water.Step(Vector2.up,false,false,true,heading,0,.02f))p.motor.Move((direction.normalized*3+Vector3.down*2)*.02f);if(IslandWorld.Height(p.transform.position.x,p.transform.position.z)>.4f&&!p.water.swimming){reached=true;break;}}
            Check(reached,"swim-to-shore transitions to walking");p.yaw=heading;p.pitch=0;p.health=100;yield return Shot("09-shore-unarmed");
            // AI water safety uses the same controller and aims for dry ground.
            enemy.Teleport(sea);float eh=enemy.health;Check(enemy.water.StepBot(.02f),"AI enters swim mode");for(int i=0;i<100;i++)enemy.water.StepBot(.02f);Check(enemy.health==eh,"AI floats without falling to death");
            p.Teleport(ground);p.water.Step(Vector2.zero,false,false,false,0,0,.02f);p.SwitchWeapon(0);p.yaw=20;p.pitch=8;p.SetPerspective(true);yield return null;Check(Vector3.Distance(p.transform.position,g.cam.transform.position)>2.4f,"third-person camera stays behind player");yield return new WaitForSeconds(.5f);yield return Shot("10-ground-combat-hud");p.owned[2]=true;p.SwitchWeapon(2);p.aimPreview=true;yield return new WaitForSeconds(.5f);yield return Shot("10b-dmr-scope");p.aimPreview=false;
            g.RegisterThreat(p.transform.position+p.transform.right*18,false);Check(g.threatTime>0&&!g.threatIsFootstep,"gun direction cue registered");yield return Shot("10c-gun-direction-cue");
            g.RegisterThreat(p.transform.position-p.transform.right*12+p.transform.forward*6,true);Check(g.threatTime>0&&g.threatIsFootstep,"footstep direction cue registered");yield return Shot("10d-footstep-direction-cue");
            hud.surveyMap=true;yield return Shot("11-tactical-map");hud.surveyMap=false;
            g.SetPaused(true);yield return Shot("12-pause");g.SetPaused(false);g.Finish(true);yield return Shot("13-victory");g.ReturnToMenu();
            Check(errors==0,"no runtime exceptions");string summary="STORM_SURVIVAL_"+(failed==0&&errors==0?"PASS":"FAIL")+" checks="+checks+" failed="+failed+" errors="+errors;results.Add(summary);File.WriteAllLines(Path.Combine(folder,"results.txt"),results);Debug.Log(summary);Application.logMessageReceived-=Log;Application.Quit(failed==0&&errors==0?0:1);
        }
    }
}
