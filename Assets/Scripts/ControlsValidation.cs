using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;

namespace Stormfall
{
    public sealed class ControlsValidation : MonoBehaviour
    {
        StormGame g;PlayerAgent p;int checks,failures,errors;readonly List<string> lines=new List<string>();
        static readonly MethodInfo late=typeof(PlayerAgent).GetMethod("LateUpdate",BindingFlags.Instance|BindingFlags.NonPublic);
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach(){if(Array.Exists(Environment.GetCommandLineArgs(),s=>s=="-storm-controls-test"))StormGame.I.gameObject.AddComponent<ControlsValidation>();}
        void Check(bool ok,string name){checks++;if(!ok)failures++;string row=(ok?"PASS ":"FAIL ")+name;lines.Add(row);Debug.Log(row);}
        void Log(string text,string stack,LogType kind){if(kind==LogType.Error||kind==LogType.Exception){errors++;lines.Add(text);}}
        IEnumerator Start()
        {
            Application.logMessageReceived+=Log;g=StormGame.I;g.world.enabled=false;g.world.GetComponent<NearGroundCover>().enabled=false;
            var run=Run();while(true){object next;try{if(!run.MoveNext())break;next=run.Current;}catch(Exception e){Debug.LogException(e);break;}yield return next;}
            string summary="CONTROLS_"+(failures+errors==0?"PASS":"FAIL")+" checks="+checks+" failures="+failures+" errors="+errors;Debug.Log(summary);lines.Add(summary);
            Directory.CreateDirectory("Validation/Controls");File.WriteAllLines("Validation/Controls/results.txt",lines);Application.logMessageReceived-=Log;Application.Quit(failures+errors==0?0:1);
        }
        void Place(Vector3 position)
        {p.Teleport(position);p.transform.rotation=Quaternion.identity;p.yaw=0;p.pitch=12;Physics.SyncTransforms();for(int i=0;i<5;i++)p.motor.Move(Vector3.down*.04f);Physics.SyncTransforms();}
        GameObject Box(string name,Vector3 pos,Vector3 size)
        {var box=GameObject.CreatePrimitive(PrimitiveType.Cube);box.name=name;box.transform.SetParent(g.matchRoot);box.transform.position=pos;box.transform.localScale=size;Physics.SyncTransforms();return box;}
        IEnumerator Run()
        {
            yield return null;g.StartMatch(false,81730);g.enabled=false;g.flight.enabled=false;g.flight.staging=false;g.flight.aircraft.gameObject.SetActive(false);g.state=MatchState.Playing;
            foreach(var actor in g.actors){actor.enabled=false;if(actor!=g.player)actor.gameObject.SetActive(false);}
            foreach(var item in g.loot)item.available=false;
            p=g.player;p.deployment=DeploymentStage.Landed;p.health=100;p.armor=0;
            Box("Posture test ground",new Vector3(0,599.9f,0),new Vector3(80,.2f,80));Place(new Vector3(0,600.1f,0));
            float legacyStamina=100;bool previous=false;int legacyChanges=0;
            for(int i=0;i<1200;i++){bool run=legacyStamina>0;if(run!=previous)legacyChanges++;previous=run;legacyStamina=Mathf.Clamp(legacyStamina+(run?-14:20)/60f,0,100);}
            Check(legacyChanges>100,"old held-run stamina rule reproduces frame-to-frame toggles count="+legacyChanges);
            foreach(int fps in new[]{30,60,120})
            {
                p.CancelSprint();p.stamina=100;p.TickSprint(Vector2.zero,false,0);p.ToggleSprint();int changes=0;bool was=false;float minFov=100,maxFov=0;
                for(int i=0;i<fps*30;i++)
                {
                    p.TickSprint(Vector2.up,p.SprintRequested,1f/fps);if(was!=p.sprinting)changes++;was=p.sprinting;
                    minFov=Mathf.Min(minFov,p.TargetFieldOfView);maxFov=Mathf.Max(maxFov,p.TargetFieldOfView);
                }
                Check(changes==2&&!p.SprintRequested&&!p.sprinting,"single toggle runs then stops once on exhaustion fps="+fps+" transitions="+changes);
                Check(maxFov-minFov<.001f&&minFov==EquipmentRules.HipFieldOfView,"sustained run never pumps distant-view FOV fps="+fps);
                Check(p.stamina>99,"walking recovers stamina without automatically restarting fps="+fps);
            }
            p.ToggleSprint();p.TickSprint(Vector2.up,p.SprintRequested,.1f);Check(p.sprinting,"T resumes after recovery");p.ToggleSprint();Check(!p.sprinting&&!p.SprintRequested,"T stops running without holding key");
            Check(p.TrySetStance(PlayerStance.Crouching)&&p.crouching&&Mathf.Abs(p.motor.height-1.15f)<.001f,"C crouch changes controller and persists");
            p.TickStance(.2f);Check(p.crouching,"crouch is a latched stance");
            Check(p.TrySetStance(PlayerStance.Prone)&&p.prone&&!p.crouching,"Z enters prone from crouch");
            for(int i=0;i<60;i++)p.CharacterRig.Ground(0,1f/60);Physics.SyncTransforms();
            Check(p.motor.height<.8f&&p.Eye.y-p.transform.position.y<.85f,"prone has low physical body and head height="+(p.Eye.y-p.transform.position.y));
            Check(Vector3.Dot(p.visual.up,Vector3.forward)>.9f,"prone animation lays the body horizontally");
            Check(p.headHitbox.enabled&&Vector3.Distance(p.headHitbox.transform.position,p.Eye)<.01f,"prone head hitbox follows animated head");
            Vector3 side=p.transform.position+new Vector3(-2,.37f,-.45f);bool torso=false;
            foreach(var hit in Physics.RaycastAll(side,Vector3.right,4,~0,QueryTriggerInteraction.Collide))if(hit.collider.GetComponentInParent<PlayerAgent>()==p)torso=true;
            Check(torso,"extended prone torso remains hittable away from standing capsule");
            var ceiling=Box("Low tunnel ceiling",new Vector3(0,601.0f,0),new Vector3(5,.2f,5));
            Check(!p.TrySetStance(PlayerStance.Standing)&&p.prone,"prone cannot stand into low ceiling");
            Check(!p.TrySetStance(PlayerStance.Crouching)&&p.prone,"prone cannot crouch into low ceiling");
            ceiling.SetActive(false);Physics.SyncTransforms();Check(p.TrySetStance(PlayerStance.Standing)&&!p.prone,"can stand after ceiling clears");
            var wall=Box("Prone obstruction",new Vector3(0,600.5f,.7f),new Vector3(3,1,.15f));
            Check(!p.TrySetStance(PlayerStance.Prone)&&!p.prone,"near wall rejects body-length prone penetration");wall.SetActive(false);Physics.SyncTransforms();
            Place(new Vector3(0,600.1f,-2));Check(p.TrySetStance(PlayerStance.Prone),"prone starts in clear space");wall.SetActive(true);Physics.SyncTransforms();
            for(int i=0;i<240;i++)p.MoveGrounded(Vector3.forward*1.25f,-2,1f/60);
            Check(p.transform.position.z<-.15f&&p.ProneSpaceClear(p.transform.position,p.transform.rotation),"crawl capsule sweep stops whole body before wall");
            wall.SetActive(false);Physics.SyncTransforms();Place(new Vector3(0,600.1f,0));
            Check(!p.TryWindowVault(),"prone cannot vault through a window");
            var gun=g.SpawnLoot(p.transform.position+Vector3.right,LootKind.M416);Check(gun.Collect(p),"prone can collect reachable weapon");p.AcquireOptic(Optic.RedDot);p.aiming=true;
            Check(p.IsScoped&&Mathf.Abs(p.TargetFieldOfView-60)<.001f,"prone supports 1x ADS");p.aiming=false;
            var enemy=g.actors[1];enemy.gameObject.SetActive(true);enemy.enabled=false;enemy.deployment=DeploymentStage.Landed;enemy.Teleport(new Vector3(0,600.05f,12));enemy.health=100;enemy.armor=0;
            enemy.CharacterRig.Ground(0,0);Physics.SyncTransforms();p.SetPerspective(false);p.aiming=true;g.cam.transform.position=p.transform.position+new Vector3(0,.42f,-1.5f);g.cam.transform.LookAt(enemy.transform.position+Vector3.up*.8f);
            Check(p.TryFire()&&enemy.health<100,"prone shot ignores own extended torso and damages actual target");p.aiming=false;enemy.gameObject.SetActive(false);
            p.health=40;p.medkits=1;Check(p.BeginUse(false),"prone supports first aid");p.TickActions(4);Check(p.health>40&&p.medkits==0,"prone first aid actually heals and consumes inventory");
            p.SetPerspective(true);for(int i=0;i<30;i++){p.CharacterRig.Ground(0,1f/60);late.Invoke(p,null);yield return null;}
            if(SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null){Capture("prone-side",true);}
            Check(p.TrySetStance(PlayerStance.Crouching),"C rises from prone to crouch");
            for(int i=0;i<30;i++){p.CharacterRig.Ground(0,1f/60);late.Invoke(p,null);yield return null;}
            if(SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null)Capture("crouch-side",true);
            Check(p.TrySetStance(PlayerStance.Standing),"C returns to standing");p.aiming=false;
            // No implicit replacement; all manual replacements conserve physical optic count.
            int lootCount=g.loot.Count;p.AcquireOptic(Optic.X4);
            Check(p.CurrentOptic==Optic.RedDot&&p.optics[(int)Optic.X4]==1,"higher-power pickup never replaces installed red dot");
            Check(p.MountOptic(Optic.X4)&&p.optics[(int)Optic.RedDot]==1&&g.loot.Count==lootCount,"manual scope swap returns previous sight to bag without drops");
            for(int i=0;i<12;i++){p.MountOptic(Optic.RedDot);p.MountOptic(Optic.X4);}
            Check(p.optics[(int)Optic.RedDot]==1&&p.optics[(int)Optic.X4]==0&&g.loot.Count==lootCount,"repeated swaps neither lose nor duplicate scopes");
            var second=g.SpawnLoot(p.transform.position+Vector3.right,LootKind.Rifle);Check(second.Collect(p),"second primary pickup succeeds");p.SelectWeaponSlot(0);
            Check(p.CurrentOptic==Optic.X4,"first gun preserves its explicit scope after acquiring second gun");
            Check(p.MountOptic(Optic.None),"explicit unmount succeeds");p.SelectWeaponSlot(1);p.SelectWeaponSlot(0);
            Check(p.CurrentOptic==Optic.None&&p.optics[(int)Optic.X4]==1,"switching back does not undo explicit scope removal");
            var hud=g.GetComponent<StormHUD>();hud.opticPickerOpen=true;
            Check(g.InventoryOpen&&g.GameplayMouseBlocked&&!p.IsScoped,"optic picker releases gameplay input and ADS");
            if(SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null){yield return new WaitForEndOfFrame();ScreenCapture.CaptureScreenshot(Path.GetFullPath("Validation/Controls/optic-picker.png"));yield return null;}
            hud.opticPickerOpen=false;Check(!g.InventoryOpen,"closing optic picker returns gameplay input");
            p.water.swimming=true;Check(!p.TrySetStance(PlayerStance.Prone),"swimming blocks prone");p.water.swimming=false;
            g.SetPaused(true);Check(!p.TrySetStance(PlayerStance.Prone),"pause blocks stance changes");g.SetPaused(false);
        }
        void Capture(string name,bool side)
        {
            Directory.CreateDirectory("Validation/Controls");g.cam.transform.position=p.transform.position+new Vector3(3,1.1f,-2.5f);g.cam.transform.LookAt(p.transform.position+Vector3.up*.55f);g.cam.fieldOfView=58;g.cam.Render();
            var old=RenderTexture.active;var target=RenderTexture.GetTemporary(1600,900,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            bool srgb=GL.sRGBWrite;GL.sRGBWrite=true;Graphics.Blit(g.cam.targetTexture,target);GL.sRGBWrite=srgb;RenderTexture.active=target;
            var image=new Texture2D(1600,900,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1600,900),0,0);image.Apply();File.WriteAllBytes(Path.GetFullPath("Validation/Controls/"+name+".png"),image.EncodeToPNG());Destroy(image);RenderTexture.active=old;RenderTexture.ReleaseTemporary(target);
            Check(true,"rendered posture screenshot "+name);
        }
    }
}
