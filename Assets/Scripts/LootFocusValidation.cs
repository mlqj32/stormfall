using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace Stormfall
{
    public sealed class LootFocusValidation : MonoBehaviour
    {
        StormGame g;PlayerAgent p;int checks,failures,errors;readonly List<string> lines=new List<string>();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach(){if(Array.Exists(Environment.GetCommandLineArgs(),s=>s=="-storm-loot-focus-test"))StormGame.I.gameObject.AddComponent<LootFocusValidation>();}
        void Check(bool ok,string name){checks++;if(!ok)failures++;string line=(ok?"PASS ":"FAIL ")+name;lines.Add(line);Debug.Log(line);}
        void Log(string text,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception)errors++;}
        IEnumerator Start()
        {
            Application.logMessageReceived+=Log;g=StormGame.I;g.world.enabled=false;g.world.GetComponent<NearGroundCover>().enabled=false;
            g.StartMatch(false,81730);g.enabled=false;g.flight.enabled=false;g.flight.staging=false;g.flight.aircraft.gameObject.SetActive(false);g.state=MatchState.Playing;
            foreach(var actor in g.actors){actor.enabled=false;actor.Teleport(new Vector3(500,700,500));}
            foreach(var item in g.loot)item.available=false;
            p=g.player;p.deployment=DeploymentStage.Landed;p.Teleport(new Vector3(0,600.1f,0));p.health=100;
            var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);floor.transform.position=new Vector3(0,599.9f,0);floor.transform.localScale=new Vector3(40,.2f,40);
            var a=g.SpawnLoot(new Vector3(-.5f,600.15f,2),LootKind.Medkit);
            var b=g.SpawnLoot(new Vector3(.45f,600.15f,1),LootKind.Ammo556);
            var gun=g.SpawnLoot(new Vector3(.7f,600.15f,2.2f),LootKind.Rifle);
            a.ShowVisual(true);b.ShowVisual(true);gun.ShowVisual(true);Physics.SyncTransforms();yield return null;
            g.cam.enabled=true;g.cam.fieldOfView=76;
            foreach(var item in new[]{a,b})
            {
                var renderer=item.model.GetComponentInChildren<Renderer>();g.cam.transform.position=p.Eye;g.cam.transform.LookAt(renderer.bounds.center);p.RefreshLootFocus();
                Check(p.nearby==item,"model centre focuses non-uniformly scaled "+item.kind);
            }
            // A narrow table/furniture edge can hide the anchor while the visible top remains reachable.
            var lip=GameObject.CreatePrimitive(PrimitiveType.Cube);lip.transform.position=a.transform.position+new Vector3(0,.28f,-.12f);lip.transform.localScale=new Vector3(.7f,.08f,.06f);Physics.SyncTransforms();
            Check(!a.CanCollect(p),"furniture lip reproduces blocked anchor endpoint");
            Aim(a);Check(p.nearby==a,"visible medical surface focuses beside a furniture lip");lip.SetActive(false);Physics.SyncTransforms();
            Aim(a);Check(p.nearby==a,"crosshair selects farther medkit instead of closer ammo");
            Aim(b);Check(p.nearby==b,"moving crosshair immediately switches target");
            Check(p.CollectFocusedLoot()&&b.taken&&!a.taken,"E action collects pointed ammo only");
            Check(!p.CollectFocusedLoot(),"holding empty aim never falls back to neighbouring item");
            Aim(a);int count=p.medkits;
            g.cam.transform.rotation=Quaternion.LookRotation(Vector3.up);Check(!p.CollectFocusedLoot()&&!a.taken&&p.medkits==count,"turning away before E rejects stale previous target");
            Aim(gun);Check(p.nearby==gun,"actual combined gun triangles can be focused");
            var wall=GameObject.CreatePrimitive(PrimitiveType.Cube);wall.transform.position=new Vector3(0,601,1);wall.transform.localScale=new Vector3(5,3,.15f);Physics.SyncTransforms();
            Aim(a);Check(!p.nearby&&!p.CollectFocusedLoot(),"solid wall blocks outline and collection");wall.SetActive(false);Physics.SyncTransforms();
            p.Teleport(new Vector3(0,600.1f,-5));Aim(a);Check(!p.nearby,"visible item outside reach is not selected");p.Teleport(new Vector3(0,600.1f,0));
            Aim(a);g.paused=true;p.RefreshLootFocus();Check(!p.nearby&&!p.CollectFocusedLoot(),"paused game cannot focus or pick");g.paused=false;
            p.EquipProtection(LootKind.Vest3);var inferior=g.SpawnLoot(new Vector3(-1,600.15f,1.4f),LootKind.Vest1);inferior.ShowVisual(true);Physics.SyncTransforms();
            Aim(inferior);Check(p.nearby==inferior&&!inferior.CanAccept(p),"lower armor still focuses and shows its identity");
            Check(!p.CollectFocusedLoot()&&!inferior.taken&&p.vestLevel==3,"lower armor reports restriction without replacing better equipment");inferior.available=false;
            var hud=g.GetComponent<StormHUD>();hud.inventoryOpen=true;p.RefreshLootFocus();Check(!p.nearby,"inventory hides world focus");hud.inventoryOpen=false;
            hud.surveyMap=true;p.RefreshLootFocus();Check(!p.nearby,"map hides world focus");hud.surveyMap=false;
            a.available=false;Aim(a);Check(!p.nearby,"unavailable target is excluded");a.available=true;
            // Exercise the real LateUpdate camera path for both perspectives.
            foreach(bool third in new[]{false,true})
            {
                p.SetPerspective(third);p.yaw=0;p.pitch=third?31:47;p.enabled=true;yield return null;
                p.enabled=false;
                g.cam.transform.LookAt(a.model.GetComponentInChildren<Renderer>().bounds.center);p.RefreshLootFocus();
                Check(p.nearby==a,(third?"third":"first")+" person camera ray selects the same visible item");
                if(SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null)
                {
                    // Hidden test windows may skip automatic presentation; force the real camera render.
                    g.cam.Render();
                    var outline=g.cam.GetComponent<LootFocusOutline>();Check(outline.Highlighted==a&&outline.DrawnRenderers>0,"rendered silhouette belongs only to selected item third="+third);
                    Capture(third?"third":"first");yield return null;
                }
            }
            // A camera-only obstruction is possible with an over-the-shoulder view.
            Aim(a);var target=a.model.GetComponentInChildren<Renderer>().bounds.center;
            g.cam.transform.position=new Vector3(-2,601.6f,-1);g.cam.transform.LookAt(target);
            wall.transform.position=Vector3.Lerp(g.cam.transform.position,target,.2f);wall.transform.localScale=Vector3.one*.3f;wall.SetActive(true);Physics.SyncTransforms();
            Check(a.CanCollect(p),"camera obstruction fixture leaves actor reach clear");p.RefreshLootFocus();Check(!p.nearby,"third person camera obstruction prevents through-wall focus");wall.SetActive(false);Physics.SyncTransforms();
            Aim(a);Check(p.CollectFocusedLoot()&&a.taken&&p.medkits==count+1,"focused medkit transfers once");Check(!p.CollectFocusedLoot(),"consumed item cannot be picked again");
            g.ReturnToMenu();p.RefreshLootFocus();Check(!p.nearby,"menu clears target");yield return null;
            g.StartArena(81730);g.enabled=false;foreach(var actor in g.actors)actor.enabled=false;p=g.player;
            foreach(var item in g.loot)item.available=false;
            p.Teleport(new Vector3(0,TeamArena.Floor+.1f,30));p.deployment=DeploymentStage.Landed;
            var drop=g.SpawnLoot(p.transform.position+new Vector3(0,.1f,1.5f),LootKind.Ammo556);drop.ShowVisual(true);Physics.SyncTransforms();yield return null;
            Aim(drop);Check(p.nearby==drop&&p.CollectFocusedLoot()&&drop.taken,"arena dropped equipment uses the same focused pickup path");
            string summary="LOOT_FOCUS_"+(failures+errors==0?"PASS":"FAIL")+" checks="+checks+" failures="+failures+" errors="+errors;Debug.Log(summary);lines.Add(summary);
            Directory.CreateDirectory("Validation/LootFocus");File.WriteAllLines("Validation/LootFocus/results.txt",lines);Application.logMessageReceived-=Log;Application.Quit(failures+errors==0?0:1);
        }
        void Capture(string name)
        {
            var old=RenderTexture.active;var target=RenderTexture.GetTemporary(1600,900,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            bool srgb=GL.sRGBWrite;GL.sRGBWrite=true;Graphics.Blit(g.cam.targetTexture,target);GL.sRGBWrite=srgb;RenderTexture.active=target;
            var image=new Texture2D(1600,900,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1600,900),0,0);image.Apply();
            int gold=0;var pixels=image.GetPixels32();for(int y=200;y<700;y++)for(int x=550;x<1050;x++){var c=pixels[y*1600+x];if(c.r>240&&c.g>180&&c.g<245&&c.b<155)gold++;}
            Check(gold>10,"visible gold outline pixels near crosshair "+name+" pixels="+gold);
            Directory.CreateDirectory("Validation/LootFocus");File.WriteAllBytes(Path.GetFullPath("Validation/LootFocus/"+name+".png"),image.EncodeToPNG());
            if(name=="first")
            {
                var selected=p.nearby;p.nearby=null;g.cam.Render();GL.sRGBWrite=true;Graphics.Blit(g.cam.targetTexture,target);GL.sRGBWrite=srgb;RenderTexture.active=target;
                image.ReadPixels(new Rect(0,0,1600,900),0,0);image.Apply();var surface=ProjectedSurface(selected);int aligned=0;
                for(int y=200;y<700;y++)for(int x=550;x<1050;x++)
                {
                    var c=pixels[y*1600+x];if(!(c.r>240&&c.g>180&&c.g<245&&c.b<155))continue;
                    bool nearSurface=false;
                    for(int dy=-4;dy<=4&&!nearSurface;dy++)for(int dx=-4;dx<=4;dx++)
                    {if(surface[(y+dy)*1600+x+dx]){nearSurface=true;break;}}
                    if(nearSurface)aligned++;
                }
                Check(gold>0&&aligned/(float)gold>.95f,"outline hugs actual rendered surface aligned="+aligned+"/"+gold);p.nearby=selected;
            }
            Destroy(image);RenderTexture.active=old;RenderTexture.ReleaseTemporary(target);
        }
        // Compare final GPU outline pixels with an independent CPU projection of the
        // selected triangles. Works for white/red medicine as well as dark weapon meshes.
        bool[] ProjectedSurface(LootPickup item)
        {
            var surface=new bool[1600*900];
            foreach(var renderer in item.FocusRenderers)
            {
                if(!renderer.enabled||!renderer.gameObject.activeInHierarchy)continue;
                var mesh=renderer.GetComponent<MeshFilter>().sharedMesh;var vertices=mesh.vertices;var triangles=mesh.triangles;
                var projected=new Vector3[vertices.Length];
                for(int i=0;i<vertices.Length;i++){var point=g.cam.WorldToViewportPoint(renderer.transform.TransformPoint(vertices[i]));projected[i]=new Vector3(point.x*1600,point.y*900,point.z);}
                for(int i=0;i<triangles.Length;i+=3)
                {
                    var a=projected[triangles[i]];var b=projected[triangles[i+1]];var c=projected[triangles[i+2]];
                    if(a.z<=g.cam.nearClipPlane||b.z<=g.cam.nearClipPlane||c.z<=g.cam.nearClipPlane)continue;
                    int left=Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(a.x,Mathf.Min(b.x,c.x))),0,1599),right=Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(a.x,Mathf.Max(b.x,c.x))),0,1599);
                    int bottom=Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(a.y,Mathf.Min(b.y,c.y))),0,899),top=Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(a.y,Mathf.Max(b.y,c.y))),0,899);
                    for(int y=bottom;y<=top;y++)for(int x=left;x<=right;x++)
                    {
                        float ab=(x+.5f-a.x)*(b.y-a.y)-(y+.5f-a.y)*(b.x-a.x),bc=(x+.5f-b.x)*(c.y-b.y)-(y+.5f-b.y)*(c.x-b.x),ca=(x+.5f-c.x)*(a.y-c.y)-(y+.5f-c.y)*(a.x-c.x);
                        if((ab>=0&&bc>=0&&ca>=0)||(ab<=0&&bc<=0&&ca<=0))surface[y*1600+x]=true;
                    }
                }
            }
            return surface;
        }
        void Aim(LootPickup item)
        {
            g.cam.transform.position=p.Eye;item.ShowVisual(true);
            // Aim at a real triangle on the mesh; no test-only pickup bounds or selector.
            foreach(var renderer in item.FocusRenderers)
            {
                var mesh=renderer.GetComponent<MeshFilter>().sharedMesh;var vertices=mesh.vertices;var triangles=mesh.triangles;
                for(int i=0;i<triangles.Length;i+=3)
                {
                    var local=(vertices[triangles[i]]+vertices[triangles[i+1]]+vertices[triangles[i+2]])/3;
                    g.cam.transform.LookAt(renderer.transform.TransformPoint(local));p.RefreshLootFocus();if(p.nearby==item)return;
                }
            }
        }
    }
}
