using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.PostProcessing;
using Stormfall;

public sealed class VisualTextureImporter : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        if(!assetPath.StartsWith("Assets/Art/VisualOverhaul/"))return;
        var importer=(TextureImporter)assetImporter;
        importer.mipmapEnabled=true;importer.filterMode=FilterMode.Trilinear;importer.anisoLevel=16;
        importer.maxTextureSize=4096;importer.textureCompression=TextureImporterCompression.CompressedHQ;
        if(assetPath.EndsWith("_Normal.png")){importer.textureType=TextureImporterType.NormalMap;importer.sRGBTexture=false;}
        else if(assetPath.EndsWith("_Mask.png")||assetPath.EndsWith("_WorldNormal.png")){importer.sRGBTexture=false;}
        else if(assetPath.EndsWith("_Color.png")){importer.sRGBTexture=true;importer.alphaSource=TextureImporterAlphaSource.FromInput;importer.alphaIsTransparency=true;importer.mipMapsPreserveCoverage=true;importer.alphaTestReferenceValue=.4f;}
        if(assetPath.EndsWith("Reflection.hdr")){importer.textureShape=TextureImporterShape.TextureCube;importer.generateCubemap=TextureImporterGenerateCubemap.Cylindrical;var settings=new TextureImporterSettings();importer.ReadTextureSettings(settings);settings.cubemapConvolution=TextureImporterCubemapConvolution.Specular;importer.SetTextureSettings(settings);importer.maxTextureSize=512;}
        if(assetPath.EndsWith("Daylight.hdr")){importer.textureShape=TextureImporterShape.Texture2D;importer.wrapModeU=TextureWrapMode.Repeat;importer.wrapModeV=TextureWrapMode.Clamp;}
        if(assetPath.Contains("Impostor")){importer.wrapMode=TextureWrapMode.Clamp;importer.npotScale=TextureImporterNPOTScale.None;importer.maxTextureSize=2048;}
    }
}

public static class VisualAssetBuild
{
    const string Root="Assets/Art/VisualOverhaul",Generated="Assets/Resources/VisualOverhaul";
    [Serializable] class Catalog {public SurfaceInfo[] textures;public ModelRef[] models;}
    [Serializable] class SurfaceInfo {public string id;public float meters;public int resolution;}
    [Serializable] class ModelRef {public string id;}
    [Serializable] class ModelInfo {public string id;public float height;public MaterialInfo[] materials;public LodInfo[] lods;}
    [Serializable] class MaterialInfo {public string stem,name;public bool cutout;}
    [Serializable] class LodInfo {public PartInfo[] parts;}
    [Serializable] class PartInfo {public string file;public int material,vertices,triangles;}
    static T Save<T>(T value,string path) where T:UnityEngine.Object
    {var existing=AssetDatabase.LoadAssetAtPath<T>(path);if(existing){EditorUtility.CopySerialized(value,existing);UnityEngine.Object.DestroyImmediate(value);return existing;}AssetDatabase.CreateAsset(value,path);return value;}
    static Texture2D Texture(string path)=>AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    static void SetMaps(Material m,string folder,string stem)
    {m.SetTexture("_MainTex",Texture(folder+"/"+stem+"_Color.png"));m.SetTexture("_BumpMap",Texture(folder+"/"+stem+"_Normal.png"));m.SetTexture("_MaskMap",Texture(folder+"/"+stem+"_Mask.png"));m.SetFloat("_BumpScale",.8f);m.SetColor("_Color",Color.white);m.enableInstancing=true;}

    [MenuItem("STORMFALL/Prepare scanned environment")]
    public static void Prepare()
    {
        if(!File.Exists(Root+"/catalog.json"))throw new Exception("Run Tools/import_cc0_visuals.py first.");
        Directory.CreateDirectory(Generated);
        if(!File.Exists(Root+"/Sky/Reflection.hdr"))File.Copy(Root+"/Sky/Daylight.hdr",Root+"/Sky/Reflection.hdr");
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        var catalog=JsonUtility.FromJson<Catalog>(File.ReadAllText(Root+"/catalog.json"));
        var surfaces=new List<VisualSurface>();var models=new List<VisualModel>();
        foreach(var s in catalog.textures)
        {
            string folder=Root+"/Textures/"+s.id;var m=new Material(Shader.Find("Stormfall/ScannedSurface")){name=s.id};SetMaps(m,folder,s.id);m.SetFloat("_WorldScale",1/s.meters);
            m=Save(m,Generated+"/"+s.id+".mat");surfaces.Add(new VisualSurface{id=s.id,material=m,meters=s.meters,color=Texture(folder+"/"+s.id+"_Color.png"),normal=Texture(folder+"/"+s.id+"_Normal.png"),mask=Texture(folder+"/"+s.id+"_Mask.png")});
        }
        foreach(var model in catalog.models)
        {
            string folder=Root+"/Models/"+model.id;var info=JsonUtility.FromJson<ModelInfo>(File.ReadAllText(folder+"/model.json"));var mats=new Material[info.materials.Length];
            for(int i=0;i<mats.Length;i++)
            {
                var source=info.materials[i];var mat=new Material(Shader.Find("Stormfall/ScannedFoliage")){name=source.name};SetMaps(mat,folder,source.stem);
                mat.SetFloat("_Cutoff",source.cutout?.35f:.01f);mat.SetFloat("_Wind",source.cutout?.025f:0);mat.SetFloat("_Transmission",source.cutout?.12f:0);
                mats[i]=Save(mat,Generated+"/"+model.id+"_"+i+".mat");
            }
            var result=new VisualModel{id=model.id,height=info.height,lods=new VisualLod[info.lods.Length]};
            for(int lod=0;lod<info.lods.Length;lod++)
            {
                var parts=new List<VisualMeshPart>();int partIndex=0;
                foreach(var part in info.lods[lod].parts)
                {
                    using(var reader=new BinaryReader(File.OpenRead(folder+"/"+part.file)))
                    {
                        int n=reader.ReadInt32(),count=reader.ReadInt32();var v=new Vector3[n];var normal=new Vector3[n];var uv=new Vector2[n];var indices=new int[count];
                        for(int i=0;i<n;i++){v[i]=new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());normal[i]=new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());uv[i]=new Vector2(reader.ReadSingle(),reader.ReadSingle());}
                        for(int i=0;i<count;i++)indices[i]=reader.ReadInt32();
                        var mesh=new Mesh{name=model.id+" LOD"+lod+" "+partIndex,indexFormat=IndexFormat.UInt32};mesh.vertices=v;mesh.normals=normal;mesh.uv=uv;mesh.triangles=indices;mesh.RecalculateBounds();mesh.RecalculateTangents();
                        mesh=Save(mesh,Generated+"/"+model.id+"_"+lod+"_"+(partIndex++)+".asset");parts.Add(new VisualMeshPart{mesh=mesh,material=mats[part.material]});
                    }
                }
                result.lods[lod]=new VisualLod{parts=parts.ToArray()};
            }
            if(model.id.Contains("tree"))result.impostor=BakeImpostor(result,folder);
            models.Add(result);
        }
        var library=ScriptableObject.CreateInstance<VisualLibrary>();library.surfaces=surfaces.ToArray();library.models=models.ToArray();
        library.sky=AssetDatabase.LoadAssetAtPath<Texture>(Root+"/Sky/Daylight.hdr");library.reflection=AssetDatabase.LoadAssetAtPath<Cubemap>(Root+"/Sky/Reflection.hdr");
        library.postProcessing=AssetDatabase.LoadAssetAtPath<PostProcessResources>("Packages/com.unity.postprocessing/PostProcessing/PostProcessResources.asset");
        if(!library.sky||!library.reflection||!library.postProcessing)throw new Exception("Missing sky / reflection / official post-process resources");
        Save(library,Generated+"/Library.asset");AssetDatabase.SaveAssets();
        Debug.Log("VISUAL_ASSETS_PASS surfaces="+surfaces.Count+" models="+models.Count+" officialTAA=3.5.4");
    }

    static VisualMeshPart BakeImpostor(VisualModel model,string folder)
    {
        var bounds=model.lods[0].parts[0].mesh.bounds;foreach(var p in model.lods[0].parts)bounds.Encapsulate(p.mesh.bounds);
        float radius=Mathf.Max(bounds.extents.x,bounds.extents.y,bounds.extents.z)*1.08f;Vector3 center=bounds.center;
        string colorPath=folder+"/Impostor_Color.png",normalPath=folder+"/Impostor_WorldNormal.png";
        if(!File.Exists(colorPath)||!File.Exists(normalPath))
        {
            var root=new GameObject("Offline tree bake"){hideFlags=HideFlags.HideAndDontSave};root.layer=31;
            var materials=new List<Material>();
            foreach(var part in model.lods[0].parts)
            {
                var obj=new GameObject("Mesh"){layer=31};obj.transform.SetParent(root.transform,false);obj.AddComponent<MeshFilter>().sharedMesh=part.mesh;
                var mat=new Material(Shader.Find("Hidden/Stormfall/BakeVegetation"));mat.SetTexture("_MainTex",part.material.mainTexture);mat.SetFloat("_Cutoff",part.material.GetFloat("_Cutoff"));materials.Add(mat);obj.AddComponent<MeshRenderer>().sharedMaterial=mat;
            }
            var cameraObject=new GameObject("Offline asset camera"){hideFlags=HideFlags.HideAndDontSave};var camera=cameraObject.AddComponent<Camera>();camera.enabled=false;camera.orthographic=true;camera.orthographicSize=radius;camera.aspect=1;camera.nearClipPlane=.1f;camera.farClipPlane=radius*8;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.clear;camera.cullingMask=1<<31;camera.allowHDR=false;camera.allowMSAA=false;
            for(int pass=0;pass<2;pass++)
            {
                foreach(var m in materials)m.SetFloat("_NormalPass",pass);
                var atlas=new Texture2D(2048,1536,TextureFormat.RGBA32,false,pass==1);var empty=new Color32[2048*1536];atlas.SetPixels32(empty);
                var rt=new RenderTexture(512,512,24,RenderTextureFormat.ARGB32,pass==0?RenderTextureReadWrite.sRGB:RenderTextureReadWrite.Linear);rt.Create();camera.targetTexture=rt;var old=RenderTexture.active;
                for(int view=0;view<9;view++)
                {
                    float angle=view*Mathf.PI/4;Vector3 direction=view==8?Vector3.up:new Vector3(Mathf.Sin(angle),.10f,Mathf.Cos(angle)).normalized;
                    camera.transform.SetPositionAndRotation(center+direction*radius*3,Quaternion.LookRotation(-direction,view==8?Vector3.forward:Vector3.up));camera.Render();RenderTexture.active=rt;
                    atlas.ReadPixels(new Rect(0,0,512,512),(view%4)*512,(view/4)*512,false);
                }
                atlas.Apply();File.WriteAllBytes(pass==0?colorPath:normalPath,atlas.EncodeToPNG());RenderTexture.active=old;camera.targetTexture=null;rt.Release();UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(atlas);
            }
            UnityEngine.Object.DestroyImmediate(cameraObject);UnityEngine.Object.DestroyImmediate(root);foreach(var m in materials)UnityEngine.Object.DestroyImmediate(m);
            GC.Collect();GC.WaitForPendingFinalizers();
            AssetDatabase.ImportAsset(colorPath,ImportAssetOptions.ForceSynchronousImport);AssetDatabase.ImportAsset(normalPath,ImportAssetOptions.ForceSynchronousImport);
        }
        var mesh=new Mesh{name=model.id+" 9-view impostor"};mesh.vertices=new[]{new Vector3(-radius,-radius,0),new Vector3(-radius,radius,0),new Vector3(radius,radius,0),new Vector3(radius,-radius,0)};mesh.uv=new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right};mesh.triangles=new[]{0,1,2,0,2,3};mesh.normals=new[]{Vector3.back,Vector3.back,Vector3.back,Vector3.back};mesh.RecalculateTangents();mesh.bounds=new Bounds(center,Vector3.one*radius*2.5f);mesh=Save(mesh,Generated+"/"+model.id+"_Impostor.asset");
        var material=new Material(Shader.Find("Stormfall/TreeImpostor")){name=model.id+" distant atlas",enableInstancing=true};material.mainTexture=Texture(colorPath);material.SetTexture("_WorldNormal",Texture(normalPath));material.SetVector("_Pivot",center);material=Save(material,Generated+"/"+model.id+"_Impostor.mat");
        return new VisualMeshPart{mesh=mesh,material=material};
    }
}
