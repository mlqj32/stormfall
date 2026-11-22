using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;

namespace Stormfall
{
    public sealed class BuildingLodValidation : MonoBehaviour
    {
        int checks,failures,errors;readonly List<string> lines=new List<string>();
        const string Folder="Validation/BuildingLod";
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach(){if(Array.Exists(Environment.GetCommandLineArgs(),s=>s=="-storm-building-lod-test"))StormGame.I.gameObject.AddComponent<BuildingLodValidation>();}
        void Check(bool ok,string name){checks++;if(!ok)failures++;string line=(ok?"PASS ":"FAIL ")+name;lines.Add(line);Debug.Log(line);}
        void Log(string message,string stack,LogType type){if(type==LogType.Exception||type==LogType.Error){errors++;lines.Add(message+" "+stack);}}
        static bool Hit(Mesh[] meshes,Ray ray,float range)
        {foreach(var mesh in meshes)if(mesh&&mesh.vertexCount>0&&new LootFocusMesh(mesh).Intersect(ray,range,out _))return true;return false;}
        IEnumerator Start()
        {
            Application.logMessageReceived+=Log;Directory.CreateDirectory(Folder);var g=StormGame.I;g.automated=true;g.enabled=false;
            g.world.enabled=false;g.world.GetComponent<NearGroundCover>().enabled=false;g.world.gameObject.SetActive(false);g.cam.enabled=false;
            var materials=(Material[])typeof(IslandWorld).GetField("architectureMaterials",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(g.world);
            for(int biome=0;biome<4;biome++)for(int variant=0;variant<6;variant++)
            {
                var model=Architecture.Build(variant,biome);float width=variant==3?21:variant==2||variant==5?17:13,depth=variant==3?15:12;
                var near=model.near[4].bounds;var far=model.far[4].bounds;
                Check(Vector3.Distance(near.min,far.min)<.35f&&Vector3.Distance(near.max,far.max)<.35f,"roof silhouette biome="+biome+" variant="+variant);
                int nearTris=0,farTris=0;foreach(var mesh in model.near)if(mesh)nearTris+=mesh.triangles.Length/3;foreach(var mesh in model.far)if(mesh)farTris+=mesh.triangles.Length/3;
                Check(farTris<nearTris*.75f,"distant geometry remains reduced "+biome+"/"+variant+" tris="+farTris+"/"+nearTris);
                foreach(var opening in model.windows)
                {
                    Vector3 center=opening.sill+Vector3.up*.65f;Ray ray=new Ray(center+opening.outward*.65f,-opening.outward);
                    Check(!Hit(model.far,ray,.85f)&&!Hit(model.near,ray,.85f)&&!Hit(model.medium,ray,.85f),"window stays open across LOD "+biome+"/"+variant+" "+center);
                    Ray wallRay=new Ray(opening.sill-Vector3.up*.5f+opening.outward*.65f,-opening.outward);
                    Check(Hit(model.far,wallRay,.85f),"wall below window retained "+biome+"/"+variant);
                }
                int bays=Mathf.RoundToInt(width/3.4f);float doorX=-width/2+(bays/2+.5f)*width/bays;
                Check(!Hit(model.far,new Ray(new Vector3(doorX,1.5f,-depth/2-.65f),Vector3.forward),.85f),"door remains open "+biome+"/"+variant);
                if(biome==g.mapIndex&&variant==2&&SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null)
                {
                    var root=new GameObject("LOD visual fixture");root.transform.position=new Vector3(0,600,0);
                    var renderers=new MeshRenderer[8];for(int i=0;i<8;i++){var part=new GameObject("surface "+i);part.transform.SetParent(root.transform,false);part.AddComponent<MeshFilter>();renderers[i]=part.AddComponent<MeshRenderer>();renderers[i].sharedMaterial=materials[i];}
                    var cam=g.cam;cam.transform.position=root.transform.position+new Vector3(22,13,-29);cam.transform.LookAt(root.transform.position+Vector3.up*5);cam.fieldOfView=45;cam.nearClipPlane=.1f;cam.farClipPlane=150;
                    for(int lod=0;lod<3;lod++)
                    {
                        var meshes=lod==0?model.near:lod==1?model.medium:model.far;
                        for(int i=0;i<8;i++)renderers[i].GetComponent<MeshFilter>().sharedMesh=meshes[i];
                        g.cam.GetComponent<VisualPipeline>()?.ResetTemporal("LOD audit");yield return null;cam.Render();
                        var old=RenderTexture.active;var output=RenderTexture.GetTemporary(1280,720,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);bool srgb=GL.sRGBWrite;GL.sRGBWrite=true;Graphics.Blit(cam.targetTexture,output);GL.sRGBWrite=srgb;RenderTexture.active=output;
                        var image=new Texture2D(1280,720,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1280,720),0,0);image.Apply();File.WriteAllBytes(Folder+"/biome-"+biome+"-lod-"+lod+".png",image.EncodeToPNG());Destroy(image);RenderTexture.active=old;RenderTexture.ReleaseTemporary(output);
                    }
                    Destroy(root);yield return null;
                }
                var unique=new HashSet<Mesh>();foreach(var mesh in model.near)if(mesh)unique.Add(mesh);foreach(var mesh in model.medium)if(mesh)unique.Add(mesh);foreach(var mesh in model.far)if(mesh)unique.Add(mesh);foreach(var mesh in unique)Destroy(mesh);
            }
            string summary="BUILDING_LOD_"+(failures+errors==0?"PASS":"FAIL")+" checks="+checks+" failures="+failures+" errors="+errors;lines.Add(summary);Debug.Log(summary);File.WriteAllLines(Folder+"/results.txt",lines);Application.logMessageReceived-=Log;Application.Quit(failures+errors==0?0:1);
        }
    }
}
