using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;

namespace Stormfall
{
    // Exercises production camera, pickup, sight, firing and action paths in a deterministic range.
    public sealed class OpticsValidation : MonoBehaviour
    {
        static readonly BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        StormGame g;PlayerAgent p;BotAgent target;bool graphics;string folder;int checks,failed,errors;
        readonly List<string> rows=new List<string>();readonly List<string> measurements=new List<string>{"view,optic,fov,projected_width,rendered_green_width"};
        static object Call(object obj,string method,params object[] args)=>obj.GetType().GetMethod(method,Private).Invoke(obj,args);
        static T Field<T>(object obj,string name)=>(T)obj.GetType().GetField(name,Private).GetValue(obj);
        static void Set(object obj,string name,object value)=>obj.GetType().GetField(name,Private).SetValue(obj,value);
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach()
        {
            if(!Array.Exists(Environment.GetCommandLineArgs(),s=>s=="-storm-optics-test"))return;
            var game=StormGame.I;game.world.enabled=false;game.world.GetComponent<NearGroundCover>().enabled=false;
            game.gameObject.AddComponent<OpticsValidation>();
        }
        void Check(bool ok,string name){checks++;if(!ok)failed++;string row=(ok?"PASS ":"FAIL ")+name;rows.Add(row);Debug.Log(row);}
        void Error(string text,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception){errors++;rows.Add(text+" "+stack);}}
        IEnumerator Start()
        {
            graphics=SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null;folder=Path.GetFullPath("Validation/Optics/"+(graphics?"Graphics":"Headless"));Directory.CreateDirectory(folder);
            Application.logMessageReceived+=Error;g=StormGame.I;
            var run=Run();while(true){object current;try{if(!run.MoveNext())break;current=run.Current;}catch(Exception e){Debug.LogException(e);break;}yield return current;}
            string summary="OPTICS_"+(failed==0&&errors==0?"PASS":"FAIL")+" checks="+checks+" failures="+failed+" errors="+errors;
            rows.Add(summary);Debug.Log(summary);File.WriteAllLines(Path.Combine(folder,"results.txt"),rows);File.WriteAllLines(Path.Combine(folder,"magnification.csv"),measurements);
            Application.logMessageReceived-=Error;Application.Quit(failed==0&&errors==0?0:1);
        }
        IEnumerator Settle(){float until=Time.time+.85f;while(Time.time<until){StormFX.I.shake=0;Call(p,"LateUpdate");yield return null;}}
        void Provision(int index,Optic optic)
        {
            p.aiming=false;Array.Clear(p.optics,0,p.optics.Length);Array.Clear(p.mountedOptics,0,p.mountedOptics.Length);
            p.owned[index]=true;p.SwitchWeapon(index);p.magazines[index]=p.Current.capacity;p.reserves[(int)p.Current.ammunition]=100;
            if(optic!=Optic.None){p.optics[(int)optic]=1;Check(p.MountOptic(optic),"mount "+p.Current.name+" / "+optic);}p.aiming=true;
        }
        bool BodyHidden(){foreach(var r in p.visual.GetComponentsInChildren<Renderer>(true))if(r.enabled&&r.gameObject.activeInHierarchy&&r.shadowCastingMode!=ShadowCastingMode.ShadowsOnly)return false;return true;}
        IEnumerator Run()
        {
            yield return null;g.StartMatch(false,61203);g.enabled=false;g.flight.enabled=false;g.flight.staging=false;g.flight.aircraft.gameObject.SetActive(false);g.state=MatchState.Playing;
            foreach(var actor in g.actors){actor.Teleport(new Vector3(500+g.actors.IndexOf(actor)*3,700,500));if(actor is BotAgent b)b.enabled=false;}
            p=g.player;p.enabled=false;p.deployment=DeploymentStage.Landed;p.Teleport(new Vector3(0,600.1f,0));p.health=100;p.armor=0;p.yaw=p.pitch=0;p.hurt=0;
            target=(BotAgent)g.actors[1];target.deployment=DeploymentStage.Landed;target.Teleport(new Vector3(0,600.1f,15));target.health=10000;target.armor=0;target.vestLevel=target.helmetLevel=0;
            var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);floor.name="Optics controlled range";floor.transform.position=new Vector3(0,599.9f,30);floor.transform.localScale=new Vector3(150,.2f,150);
            var marker=GameObject.CreatePrimitive(PrimitiveType.Cube);marker.name="Half metre optical measurement target at 30 metres";marker.transform.position=new Vector3(.8f,602.26f,30);marker.transform.localScale=new Vector3(.5f,.5f,.05f);
            var green=new Material(Shader.Find("Unlit/Color"));green.color=new Color(.01f,1,.01f);marker.GetComponent<Renderer>().sharedMaterial=green;
            Physics.SyncTransforms();yield return null;
            float firstFov=0,firstWidth=0;int firstPixels=0;
            foreach(bool third in new[]{false,true})
            {
                p.SetPerspective(third);string view=third?"TPS":"FPS";
                Provision(2,Optic.None);p.aiming=false;yield return Settle();Check(Mathf.Abs(g.cam.fieldOfView-78)<.3f,view+" hip FOV recovers to 78");if(graphics)Capture(view+"-hip",0);
                p.aiming=true;yield return Settle();Check(Mathf.Abs(g.cam.fieldOfView-60)<.3f&&!p.IsScoped,view+" iron aim has normal ADS FOV and no scope mask");
                for(int i=1;i<8;i++)
                {
                    var optic=(Optic)i;Provision(2,optic);yield return Settle();
                    float fov=g.cam.fieldOfView;float width=Mathf.Abs(g.cam.WorldToViewportPoint(marker.transform.position+Vector3.right*.25f).x-g.cam.WorldToViewportPoint(marker.transform.position-Vector3.right*.25f).x);
                    int pixels=graphics?Capture(view+"-"+optic,ScopePresentation.Mode(p)):0;float zoom=EquipmentRules.Zoom(optic);
                    if(i==1){firstFov=fov;firstWidth=width;firstPixels=pixels;}
                    Check(p.IsScoped&&fov<61&&fov>7,view+" "+optic+" enters bounded ADS FOV="+fov.ToString("F3"));
                    Check(Mathf.Abs(width/firstWidth-zoom)<.05f,view+" "+optic+" projected target scales by "+zoom+"x");
                    if(graphics)Check(firstPixels>0&&Mathf.Abs(pixels/(float)firstPixels-zoom)<.8f,view+" "+optic+" actual rendered target scales by "+zoom+"x pixels="+pixels);
                    if(i==2)Check(Mathf.Abs(fov-firstFov)<.05f,view+" red dot and holo share 1x optics");
                    Check(BodyHidden(),view+" "+optic+" hides local body and world gun, preserves shadow");
                    var rig=Field<Transform>(p,"viewmodel");Check(rig.gameObject.activeSelf==(zoom==1),view+" "+optic+" correct weapon rig visibility");
                    if(zoom==1){var center=Field<Transform>(p,"weaponModel").Find("Mounted reflex sight/Sight center");var screen=g.cam.WorldToViewportPoint(center.position);Check(Vector2.Distance(new Vector2(screen.x,screen.y),new Vector2(.5f,.5f))<.002f&&screen.z>g.cam.nearClipPlane,view+" "+optic+" physical sight centered in front of near clip");}
                    float yaw=p.yaw;p.ApplyLook(new Vector2(1,0));float turned=p.yaw-yaw;Check(turned>0&&turned<g.sensitivity,view+" "+optic+" reduces actual mouse rotation");p.yaw=0;
                    Set(p,"fireTime",0f);UnityEngine.Random.InitState(123);float hp=target.health;Check(p.TryFire()&&target.health<hp,view+" "+optic+" reticle-centred real shot hits target");Set(p,"recoil",0f);
                    measurements.Add(view+","+optic+","+fov+","+width+","+pixels);
                }
                foreach(var kind in new[]{LootKind.VSS,LootKind.Win94})
                {
                    Provision(Weapon.FromLoot(kind),Optic.None);yield return Settle();float width=Mathf.Abs(g.cam.WorldToViewportPoint(marker.transform.position+Vector3.right*.25f).x-g.cam.WorldToViewportPoint(marker.transform.position-Vector3.right*.25f).x);
                    Check(p.IsScoped&&BodyHidden()&&Mathf.Abs(width/firstWidth-(kind==LootKind.VSS?4:2.7f))<.05f,view+" "+kind+" built-in scope has correct optical ratio");if(graphics)Capture(view+"-"+kind,3);
                }
                p.aiming=false;yield return Settle();Check(!p.IsScoped&&ScopePresentation.Mode(p)==0&&g.cam.fieldOfView>77,view+" release ADS clears mask and restores hip FOV");
            }
            // Every catalog weapon goes through production compatibility, mounting and first-person pose.
            for(int index=0;index<Weapon.All.Length;index++)
            {
                Provision(index,Optic.None);p.SetPerspective(true);
                for(int i=1;i<8;i++)
                {
                    var optic=(Optic)i;p.optics[i]=1;bool compatible=EquipmentRules.Compatible(p.Current,optic);bool mounted=p.CurrentOptic==optic||p.MountOptic(optic);
                    Check(mounted==compatible,"catalog compatibility "+p.Current.name+" / "+optic);
                    if(!compatible)continue;p.aiming=true;g.cam.fieldOfView=EquipmentRules.FieldOfView(p.ScopeZoom);Call(p,"LateUpdate");
                    if(i<=2)
                    {
                        var model=Field<Transform>(p,"weaponModel");var center=model.Find("Mounted reflex sight/Sight center");Vector3 point=g.cam.WorldToViewportPoint(center.position);
                        Check(p.ReflexADS&&BodyHidden()&&Mathf.Abs(point.x-.5f)<.002f&&Mathf.Abs(point.y-.5f)<.002f,"catalog clear aligned reflex "+p.Current.name+" / "+optic);
                        if(graphics){yield return null;Capture("catalog-"+index.ToString("00")+"-"+optic,i);}
                    }
                }
                yield return null;
            }
            Provision(2,Optic.X4);p.aiming=true;p.magazines[2]=0;Check(p.BeginReload()&&!p.IsScoped&&ScopePresentation.Mode(p)==0,"reload immediately clears ADS overlay");p.TickActions(10);
            p.aiming=true;p.health=25;p.medkits=1;Check(p.BeginUse(false)&&!p.IsScoped,"healing immediately exits ADS");p.TickActions(4);p.health=100;
            p.aiming=true;p.grenades=1;Check(p.ThrowGrenade()&&!p.IsScoped,"grenade pull exits ADS before release");p.CancelGrenade();
            var hud=g.GetComponent<StormHUD>();p.aiming=true;hud.surveyMap=true;Check(!p.IsScoped&&ScopePresentation.Mode(p)==0,"tactical map clears scope overlay");hud.surveyMap=false;
            hud.inventoryOpen=true;Check(!p.IsScoped&&ScopePresentation.Mode(p)==0,"backpack clears scope overlay");hud.inventoryOpen=false;g.UpdateMapMouseCapture(false,false);
            p.water.swimming=true;Check(!p.IsScoped,"swimming blocks ADS");p.water.swimming=false;Set(p,"vaultTimer",.3f);Check(!p.IsScoped,"vaulting blocks ADS");Set(p,"vaultTimer",0f);
            p.handsSelected=true;Check(!p.IsScoped,"holstered weapon cannot leave scope mask");p.handsSelected=false;
            p.dead=true;Check(!p.IsScoped&&ScopePresentation.Mode(p)==0,"death clears scope overlay");p.dead=false;g.state=MatchState.Menu;Check(!p.IsScoped,"leaving match clears scope overlay");g.state=MatchState.Playing;
            Provision(2,Optic.RedDot);var pipeline=g.cam.GetComponent<VisualPipeline>();int resets=pipeline.HistoryResets;p.optics[2]=1;Check(p.MountOptic(Optic.Holographic)&&pipeline.HistoryResets>resets,"same-FOV red dot to holo invalidates temporal history");
            // Use actual pickups and slots to check identical guns retain independent attached optics.
            p.aiming=false;Array.Clear(p.optics,0,8);Array.Clear(p.mountedOptics,0,p.mountedOptics.Length);
            foreach(var optic in new[]{Optic.RedDot,Optic.Holographic}){var item=g.SpawnLoot(p.transform.position+Vector3.right*.7f+Vector3.up*.1f,Weapon.All[0].loot);item.attachedOptic=optic;Physics.SyncTransforms();Check(item.Collect(p),"physical AKM pickup with "+optic);}
            p.SelectWeaponSlot(0);Check(p.CurrentOptic==Optic.RedDot,"first duplicate AKM retains red dot");p.SelectWeaponSlot(1);Check(p.CurrentOptic==Optic.Holographic,"second duplicate AKM retains holo");p.SelectWeaponSlot(0);Check(p.CurrentOptic==Optic.RedDot,"return to first AKM does not clone or swap optics");
        }
        int Capture(string name,int mode)
        {
            g.cam.Render();var old=RenderTexture.active;var rt=RenderTexture.GetTemporary(1600,900,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);bool srgb=GL.sRGBWrite;GL.sRGBWrite=true;Graphics.Blit(g.cam.targetTexture,rt);GL.sRGBWrite=srgb;RenderTexture.active=rt;
            var image=new Texture2D(1600,900,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1600,900),0,0);image.Apply();File.WriteAllBytes(Path.Combine(folder,name+".png"),image.EncodeToPNG());
            if(mode>0){var center=image.GetPixel(800,450);Check(center.r>center.g*1.5f&&center.r>center.b*1.5f,"rendered reticle is visible at image centre "+name);if(mode==3)Check(image.GetPixel(5,5).maxColorComponent<.2f,"rendered high-power scope has opaque outer mask "+name);}
            int min=1600,max=-1;var pixels=image.GetPixels32();for(int y=452;y<870;y++)for(int x=810;x<1500;x++){var c=pixels[y*1600+x];if(c.g>150&&c.g>c.r*1.5f&&c.g>c.b*1.5f){min=Mathf.Min(min,x);max=Mathf.Max(max,x);}}
            Destroy(image);RenderTexture.active=old;RenderTexture.ReleaseTemporary(rt);return max>=min?max-min+1:0;
        }
    }
}
