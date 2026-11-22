using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Stormfall;

// Tiny GPU regression: two cubes, one camera, no world, match, bots or asset prewarming.
public static class FocusCompositeCheck
{
    const string Folder="Validation/WalkFocus";
    static void Check(bool ok,string label){if(!ok)throw new Exception("FOCUS_COMPOSITE_FAIL "+label);Debug.Log("FOCUS_COMPOSITE_PASS "+label);}
    public static void Run()
    {
        Directory.CreateDirectory(Folder);
        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            Check(SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null,"GPU is available for image comparison");
            ValidateLocomotion();
            var gameRoot=new GameObject("Inactive focus fixture");gameRoot.SetActive(false);
            var game=gameRoot.AddComponent<StormGame>();StormGame.I=game;game.state=MatchState.Playing;
            var actor=new GameObject("Inactive player state");actor.SetActive(false);
            var player=actor.AddComponent<PlayerAgent>();game.player=player;player.deployment=DeploymentStage.Landed;
            player.water=actor.AddComponent<WaterMotion>();
            var cube=GameObject.CreatePrimitive(PrimitiveType.Cube);cube.transform.position=new Vector3(0,0,3);
            cube.transform.localScale=new Vector3(1.4f,.8f,.7f);
            var pickup=cube.AddComponent<LootPickup>();pickup.model=cube.transform;
            var surface=new Material(Shader.Find("Unlit/Color"));surface.color=new Color(.08f,.24f,.36f,1);cube.GetComponent<Renderer>().sharedMaterial=surface;
            var camera=new GameObject("Focus fixture camera").AddComponent<Camera>();camera.enabled=false;
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.035f,.07f,.11f,1);
            camera.nearClipPlane=.05f;camera.farClipPlane=10;camera.depthTextureMode=DepthTextureMode.Depth;
            game.cam=camera;camera.gameObject.AddComponent<ScopePresentation>();
            var outline=camera.gameObject.AddComponent<LootFocusOutline>();
            typeof(LootFocusOutline).GetMethod("Awake",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(outline,null);
            Check(player.CanFocusLoot,"minimal fixture can select loot without world generation");
            foreach(var format in new[]{RenderTextureFormat.ARGB32,RenderTextureFormat.ARGBHalf})
            {
                var target=new RenderTexture(320,180,24,format);target.Create();camera.targetTexture=target;
                var output=new RenderTexture(320,180,0,format);output.Create();
                player.nearby=null;camera.Render();outline.Composite(target,output);var before=Read(output);
                player.nearby=pickup;camera.Render();outline.Composite(target,output);var after=Read(output);
                Check(outline.Highlighted==pickup&&outline.DrawnRenderers==1,"selected mesh rendered "+format);
                int changed=0,white=0,interiorChanged=0;
                var a=before.GetPixels32();var b=after.GetPixels32();
                for(int y=0;y<180;y++)for(int x=0;x<320;x++)
                {
                    int i=y*320+x;
                    if(Mathf.Abs(a[i].r-b[i].r)+Mathf.Abs(a[i].g-b[i].g)+Mathf.Abs(a[i].b-b[i].b)>12)changed++;
                    if(b[i].r>245&&b[i].g>245&&b[i].b>245&&a[i].r<230)white++;
                    if(x>140&&x<180&&y>80&&y<100&&!a[i].Equals(b[i]))interiorChanged++;
                }
                File.WriteAllBytes(Folder+"/focus-"+format+".png",after.EncodeToPNG());
                Debug.Log("FOCUS_COMPOSITE_PIXELS format="+format+" changed="+changed+" white="+white+" interior="+interiorChanged);
                Check(changed>40&&changed<2000,"only a narrow contour changes "+format);
                Check(white==0&&interiorChanged==0,"no white fill and object surface unchanged "+format);
                player.nearby=null;camera.Render();outline.Composite(target,output);var cleared=Read(output);
                Check(cleared.GetPixel(160,90)==before.GetPixel(160,90),"clearing focus restores surface "+format);
                UnityEngine.Object.DestroyImmediate(before);UnityEngine.Object.DestroyImmediate(after);UnityEngine.Object.DestroyImmediate(cleared);
                camera.targetTexture=null;target.Release();output.Release();UnityEngine.Object.DestroyImmediate(target);UnityEngine.Object.DestroyImmediate(output);
            }
            Debug.Log("FOCUS_COMPOSITE_COMPLETE_PASS");EditorApplication.Exit(0);
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
    static Texture2D Read(RenderTexture target)
    {
        var previous=RenderTexture.active;RenderTexture.active=target;
        var image=new Texture2D(target.width,target.height,TextureFormat.RGBA32,false);
        image.ReadPixels(new Rect(0,0,target.width,target.height),0,0);image.Apply();RenderTexture.active=previous;return image;
    }
    static void ValidateLocomotion()
    {
        var library=Resources.Load<LocomotionClipSet>("Stormfall/Locomotion");
        Check(library&&library.walk==library.run,"walk and run still share one clip");
        var root=UnityEngine.Object.Instantiate(Resources.Load<GameObject>("Stormfall/Characters/AnimeFemale_A"));
        root.SetActive(false);
        try
        {
            var sampler=root.AddComponent<AuthoredLocomotion>();sampler.Initialize(root.GetComponent<Animator>());
            Check(sampler.Ready,"single-character movement graph is ready");
            var phase=typeof(AuthoredLocomotion).GetField("phase",BindingFlags.Instance|BindingFlags.NonPublic);
            foreach(float speed in new[]{5.5f,8.6f})
            {
                phase.SetValue(sampler,0f);sampler.Blend(speed,speed,1,.05f);
                float rate=(float)phase.GetValue(sampler)*library.run.length/.05f;
                Check(Mathf.Abs(rate-speed/8.6f*1.3125f)<.001f,"movement cadence matches tuned rate at "+speed+" m/s rate="+rate);
                Check(root.transform.position.sqrMagnitude<.000001f,"animation never adds controller movement");
            }
        }
        finally{UnityEngine.Object.DestroyImmediate(root);}
    }
}
