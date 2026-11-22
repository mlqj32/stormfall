using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace Stormfall
{
    public sealed class ItemPresentationValidation : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach(){if(Array.Exists(Environment.GetCommandLineArgs(),s=>s=="-storm-item-fx-test"))StormGame.I.gameObject.AddComponent<ItemPresentationValidation>();}
        readonly List<string> results=new List<string>();int failures,errors;string folder;PlayerAgent p;StormGame g;
        readonly BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
        void Check(bool ok,string text){string line=(ok?"PASS ":"FAIL ")+text;results.Add(line);Debug.Log(line);if(!ok)failures++;}
        void Log(string message,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception){errors++;results.Add(message+" "+stack);}}
        void Frame(){p.CharacterRig.Ground(0,0);typeof(PlayerAgent).GetMethod("LateUpdate",flags).Invoke(p,null);typeof(ItemUsePresentation).GetMethod("LateUpdate",flags).Invoke(p.ItemPresentation,null);}
        IEnumerator Shot(string name)
        {
            yield return null;Frame();g.cam.Render();var old=RenderTexture.active;RenderTexture.active=g.cam.targetTexture;
            var texture=new Texture2D(g.cam.targetTexture.width,g.cam.targetTexture.height,TextureFormat.RGB24,false);texture.ReadPixels(new Rect(0,0,texture.width,texture.height),0,0);texture.Apply();File.WriteAllBytes(Path.Combine(folder,name+".png"),texture.EncodeToPNG());Destroy(texture);RenderTexture.active=old;
        }
        IEnumerator Start()
        {
            folder=Path.GetFullPath("Validation/ItemPresentation");Directory.CreateDirectory(folder);Application.logMessageReceived+=Log;yield return null;
            g=StormGame.I;g.StartMatch(false,81730);g.enabled=false;g.flight.enabled=false;g.flight.staging=false;g.flight.clock=91;g.flight.aircraft.gameObject.SetActive(false);g.state=MatchState.Playing;
            p=g.player;p.enabled=false;foreach(var actor in g.actors)if(actor!=p)actor.gameObject.SetActive(false);
            var ground=GameObject.CreatePrimitive(PrimitiveType.Cube);ground.transform.position=new Vector3(0,599.9f,0);ground.transform.localScale=new Vector3(60,.2f,60);ground.GetComponent<Renderer>().sharedMaterial=g.world.concrete;
            p.deployment=DeploymentStage.Landed;p.Teleport(new Vector3(0,600.04f,0));p.transform.rotation=Quaternion.identity;p.yaw=0;p.pitch=8;p.owned[0]=true;p.magazines[0]=30;p.SwitchWeapon(0);p.health=20;p.armor=0;p.medkits=p.cells=2;p.grenades=3;p.SetPerspective(false);Screen.SetResolution(1920,1080,false);
            RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;RenderSettings.ambientLight=new Color(.6f,.6f,.6f);RenderSettings.fog=false;Physics.SyncTransforms();Frame();Quaternion rest=p.rightArm.localRotation;
            Check(p.BeginUse(false),"medical use starts");p.TickActions(1.1f);Frame();
            Check(p.ItemPresentation.ActiveKind==0&&p.ItemPresentation.ViewVisible&&!p.gun.gameObject.activeSelf,"first person shows dressing and hands instead of held gun");
            Check(Quaternion.Angle(rest,p.rightArm.localRotation)>5,"world character arms perform medical pose");Check(p.ItemPresentation.ChannelPlaying,"medical wrapping audio plays during use");
            Check(p.health==20&&p.medkits==2,"presentation does not prematurely heal or spend");yield return Shot("01-medical-first-person");
            p.SetPerspective(true);Frame();Check(!p.ItemPresentation.ViewVisible&&p.ItemPresentation.WorldVisible,"third person uses hand-held world prop");yield return Shot("02-medical-third-person");
            p.SetPerspective(false);g.SetPaused(true);float remaining=p.useRemaining;yield return new WaitForSecondsRealtime(.15f);Check(!p.ItemPresentation.ChannelPlaying&&p.useRemaining==remaining,"pause suspends treatment audio and progress");g.SetPaused(false);yield return null;Check(p.ItemPresentation.ChannelPlaying,"resume restores treatment audio");
            p.SwitchWeapon(0);Frame();Check(p.ItemPresentation.ActiveKind<0&&!p.ItemPresentation.ViewVisible&&!p.ItemPresentation.WorldVisible&&!p.ItemPresentation.ChannelPlaying,"switch cancels props, effects and looping sound");Check(p.ItemPresentation.SuccessfulUses==0&&p.medkits==2,"cancel emits no success and consumes no medicine");
            p.BeginUse(true);p.TickActions(1.1f);Frame();Check(p.ItemPresentation.ActiveKind==1&&p.ItemPresentation.ChannelPlaying,"battery uses distinct charging presentation");yield return Shot("03-shield-first-person");
            p.SetPerspective(true);Frame();yield return Shot("04-shield-third-person");p.SetPerspective(false);p.TickActions(1.2f);Frame();Check(p.armor==75&&p.cells==1&&p.ItemPresentation.SuccessfulUses==1,"shield completion matches effect, restoration and one inventory debit");Check(!p.ItemPresentation.ChannelPlaying&&g.toast.Contains("75"),"completion stops loop and reports actual restored amount");yield return Shot("05-shield-complete");
            p.health=95;p.BeginUse(false);p.TickActions(3.3f);Frame();Check(p.health==100&&p.medkits==1&&p.ItemPresentation.SuccessfulUses==2&&g.toast.Contains("5"),"medical completion reports capped actual healing");
            p.health=20;p.BeginUse(false);Frame();p.TryFire();Frame();Check(p.useRemaining==0&&p.ItemPresentation.ActiveKind<0&&p.medkits==1,"firing interrupts visuals and medicine without false completion");
            // The windup owns no projectile or inventory debit until the release event.
            p.pitch=0;Frame();int bombs=p.grenades;Check(p.ThrowGrenade()&&!p.ThrowGrenade(),"one grenade action at a time");yield return new WaitForSeconds(.18f);Frame();Check(p.GrenadeAnimating&&!p.GrenadeReleased&&p.grenades==bombs&&!FindFirstObjectByType<Grenade>(),"pin-pull stage has held prop only");yield return Shot("06-grenade-pin-pull");
            g.SetPaused(true);float progress=p.GrenadeProgress;yield return new WaitForSecondsRealtime(.2f);Check(p.GrenadeProgress==progress&&p.grenades==bombs,"pause freezes grenade windup");g.SetPaused(false);p.SwitchWeapon(0);yield return new WaitForSeconds(.5f);Frame();Check(!p.GrenadeAnimating&&p.grenades==bombs&&!FindFirstObjectByType<Grenade>(),"cancel before release creates no projectile and spends nothing");
            Check(p.ThrowGrenade(),"second throw begins after cancellation");yield return new WaitForSeconds(.25f);Frame();yield return Shot("07-grenade-windup");yield return new WaitForSeconds(.21f);Frame();
            var grenade=FindFirstObjectByType<Grenade>();Check(grenade&&p.GrenadeReleased&&p.grenades==bombs-1,"release event creates real projectile and consumes exactly one");yield return Shot("08-grenade-release");
            yield return new WaitForSeconds(.4f);Frame();Check(!p.GrenadeAnimating&&p.ItemPresentation.ActiveKind<0,"throw recovery restores normal weapon view");if(grenade)Destroy(grenade.gameObject);yield return null;
            p.ThrowGrenade();yield return new WaitForSeconds(.12f);var block=GameObject.CreatePrimitive(PrimitiveType.Cube);block.transform.position=p.transform.position+Vector3.up*1.45f;block.transform.localScale=Vector3.one*.35f;Physics.SyncTransforms();bombs=p.grenades;
            yield return new WaitForSeconds(.4f);Frame();Check(!p.GrenadeAnimating&&p.grenades==bombs&&!FindFirstObjectByType<Grenade>(),"release rechecks obstruction after windup without wasting grenade");block.SetActive(false);Destroy(block);yield return null;
            p.ThrowGrenade();p.water.swimming=true;yield return null;Frame();Check(!p.GrenadeAnimating&&!p.ItemPresentation.ViewVisible,"water cancels windup and presentation");p.water.swimming=false;
            p.ThrowGrenade();p.dead=true;yield return null;Check(!p.GrenadeAnimating&&!p.ItemPresentation.ViewVisible&&!p.ItemPresentation.ChannelPlaying,"death clears pending throw and presentation");p.dead=false;
            p.owned[2]=true;p.SwitchWeapon(2);p.aiming=true;p.SetPerspective(false);Frame();Check(p.IsScoped&&!p.ItemPresentation.ViewVisible,"no stale equipment props in scope");
            bool viewShadows=true;foreach(var r in g.cam.GetComponentsInChildren<Renderer>(true))viewShadows&=r.shadowCastingMode==UnityEngine.Rendering.ShadowCastingMode.Off;Check(viewShadows,"first-person equipment never creates duplicate world shadows");
            g.ReturnToMenu();yield return null;yield return null;Check(!GameObject.Find("First person equipment hands"),"return to menu destroys camera-attached props");
            string summary="ITEM_FX_TEST_"+(failures==0&&errors==0?"PASS":"FAIL")+" checks="+results.Count+" failures="+failures+" errors="+errors;results.Add(summary);File.WriteAllLines(Path.Combine(folder,"results.txt"),results);Debug.Log(summary);Application.logMessageReceived-=Log;Application.Quit(failures==0&&errors==0?0:1);
        }
    }
}
