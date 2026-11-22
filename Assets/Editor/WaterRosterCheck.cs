using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Stormfall;

// One camera, one water surface, one ramp, 640x360. No world/map/AI generation.
public static class WaterRosterCheck
{
    const string Folder="Validation/WaterRoster";static int checks;
    static void Check(bool ok,string label){checks++;if(!ok)throw new Exception("WATER_CHECK_FAIL "+label);Debug.Log("WATER_CHECK_PASS "+label);}
    public static void PrepareAndImportLods()
    {
        try
        {
            foreach(string name in new[]{"FoamSurface.png","WaveFoam_N.tga"})
            {
                var importer=(TextureImporter)AssetImporter.GetAtPath("Assets/Resources/WaterScenes/"+name);
                importer.textureType=name.Contains("_N")?TextureImporterType.NormalMap:TextureImporterType.Default;
                importer.sRGBTexture=false;importer.maxTextureSize=name.Contains("_N")?2048:1024;
                importer.mipmapEnabled=true;importer.anisoLevel=8;importer.wrapMode=TextureWrapMode.Repeat;importer.filterMode=FilterMode.Trilinear;
                importer.textureCompression=TextureImporterCompression.CompressedHQ;importer.SaveAndReimport();
            }
            AssetDatabase.SaveAssets();CharacterLodBuild.Import();
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
    public static void Run()
    {
        Directory.CreateDirectory(Folder);
        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            Check(GraphicsSettings.currentRenderPipeline==null,"project retains Built-in rendering");
            Check(SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null,"small GPU fixture available");
            var shader=Shader.Find("Stormfall/Water");Check(shader&&shader.isSupported,"water shader supported");
            Check(!ShaderUtil.GetShaderMessages(shader).Any(m=>m.severity.ToString()=="Error"),"no water shader compiler errors");
            var surface=WaterSceneSurface.Create(null,0);var renderers=surface.GetComponentsInChildren<MeshRenderer>();
            Check(renderers.Length==2&&surface.GetComponentsInChildren<Collider>().Length==0,"two shared patches and no physical water barrier");
            var material=renderers[0].sharedMaterial;
            Check(material.GetTexture("_FoamTex")&&material.GetTexture("_WaveNormal"),"WaterScenes textures are loaded");
            Check(material.GetColor("_DeepColor")==WaterSceneSurface.ReferenceDeep&&material.GetFloat("_AbsorptionDistance")==3.6f,"source scattering and absorption parameters transferred");
            int triangles=surface.GetComponentsInChildren<MeshFilter>().Sum(m=>(int)m.sharedMesh.GetIndexCount(0)/3);
            Check(triangles<66000,"bounded water mesh cost "+triangles+" triangles");
            var ramp=new GameObject("Shoreline ramp");var mesh=new Mesh();
            mesh.vertices=new[]{new Vector3(-22,1.8f,-22),new Vector3(-22,1.8f,30),new Vector3(22,-7,30),new Vector3(22,-7,-22)};
            mesh.triangles=new[]{0,1,2,0,2,3};mesh.RecalculateNormals();ramp.AddComponent<MeshFilter>().sharedMesh=mesh;
            ramp.AddComponent<MeshRenderer>().sharedMaterial=new Material(Shader.Find("Standard")){color=new Color(.48f,.39f,.23f)};
            var cube=GameObject.CreatePrimitive(PrimitiveType.Cube);cube.transform.position=new Vector3(-11,1,7);cube.transform.localScale=new Vector3(2,3,2);
            var sun=new GameObject("6000K sample sun").AddComponent<Light>();sun.type=LightType.Directional;sun.intensity=1.2f;sun.transform.rotation=Quaternion.Euler(38,-38,0);sun.useColorTemperature=true;sun.colorTemperature=6000;
            RenderSettings.sun=sun;RenderSettings.fog=false;RenderSettings.ambientMode=AmbientMode.Custom;SetAmbient(.6f);
            RenderSettings.defaultReflectionMode=DefaultReflectionMode.Custom;RenderSettings.customReflectionTexture=VisualLibrary.I.reflection;
            var camera=new GameObject("Small water fixture camera").AddComponent<Camera>();camera.enabled=false;camera.depthTextureMode=DepthTextureMode.Depth;
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.46f,.60f,.72f);camera.nearClipPlane=.05f;camera.farClipPlane=120;camera.fieldOfView=55;
            camera.transform.position=new Vector3(0,7,-13);camera.transform.LookAt(new Vector3(-2,0,4));
            material.SetFloat("_FoamAmount",0);var none=Capture(camera,"water-no-foam");
            material.SetFloat("_FoamAmount",.934f);var day=Capture(camera,"water-day");
            int changed=0,magenta=0;var a=none.GetPixels32();var b=day.GetPixels32();
            for(int i=0;i<a.Length;i++){if(Mathf.Abs(a[i].r-b[i].r)+Mathf.Abs(a[i].g-b[i].g)+Mathf.Abs(a[i].b-b[i].b)>15)changed++;if(b[i].r>240&&b[i].b>240&&b[i].g<35)magenta++;}
            Check(changed>80&&changed<a.Length*.5f,"depth-based shoreline foam changes a bounded region pixels="+changed);
            Check(magenta==0,"no magenta shader fallback");
            sun.intensity=.18f;sun.color=new Color(.55f,.68f,1);SetAmbient(.08f);RenderSettings.reflectionIntensity=.08f;
            var night=Capture(camera,"water-night");Check(Brightness(day)>Brightness(night)*1.12f,"water follows night lighting");
            Check(!ShaderUtil.GetShaderMessages(shader).Any(m=>m.severity.ToString()=="Error"),"rendered shader variants compile");
            File.WriteAllText(Folder+"/water-checks.txt","WATER_PORT_PASS checks="+checks+" failed=0\n640x360 one camera, one ramp; no full map or stress test.\n");Debug.Log("WATER_PORT_PASS checks="+checks);EditorApplication.Exit(0);
        }
        catch(Exception e){Debug.LogException(e);File.WriteAllText(Folder+"/water-checks.txt","FAIL "+e);EditorApplication.Exit(1);}
    }
    static void SetAmbient(float value){var probe=new SphericalHarmonicsL2();probe.AddAmbientLight(new Color(value,value,value));RenderSettings.ambientProbe=probe;}
    static float Brightness(Texture2D image){var pixels=image.GetPixels();float sum=0;for(int y=180;y<350;y++)for(int x=170;x<500;x++)sum+=pixels[y*640+x].grayscale;return sum/(170*330);}
    static Texture2D Capture(Camera camera,string name)
    {
        var rt=RenderTexture.GetTemporary(640,360,24,RenderTextureFormat.ARGB32);var previous=RenderTexture.active;
        try
        {
            camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;var texture=new Texture2D(640,360,TextureFormat.RGB24,false);texture.ReadPixels(new Rect(0,0,640,360),0,0);texture.Apply();File.WriteAllBytes(Folder+"/"+name+".png",texture.EncodeToPNG());return texture;
        }
        finally{camera.targetTexture=null;RenderTexture.active=previous;RenderTexture.ReleaseTemporary(rt);}
    }
}
