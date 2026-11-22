using System;
using System.IO;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Offline LOD preparation. Simplification keeps source vertices, so the imported
// normals, UV seams, four skin weights and bind poses remain exact at every vertex.
public static class CharacterLodBuild
{
    const string Exchange="Validation/Performance60/NativeClosure/MeshExchange";
    const string Output="Assets/Resources/Stormfall/CharacterLods";
    static IEnumerable<Mesh> Sources()
    {
        var seen=new HashSet<Mesh>();
        foreach(string guid in AssetDatabase.FindAssets("t:Prefab",new[]{"Assets/Resources/Stormfall/Characters"}))
            foreach(var r in AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid)).GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if(r.sharedMesh&&seen.Add(r.sharedMesh))yield return r.sharedMesh;
    }
    public static void Export()
    {
        Directory.CreateDirectory(Exchange);var manifest=new List<string>();
        foreach(var mesh in Sources())
        {
            string guid=AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(mesh));
            using(var w=new BinaryWriter(File.Create(Exchange+"/"+guid+".bin")))
            {
                var p=mesh.vertices;var n=mesh.normals;var uv=mesh.uv;var weights=mesh.boneWeights;
                w.Write(p.Length);w.Write(mesh.subMeshCount);
                for(int i=0;i<p.Length;i++)
                {
                    w.Write(p[i].x);w.Write(p[i].y);w.Write(p[i].z);
                    w.Write(n[i].x);w.Write(n[i].y);w.Write(n[i].z);w.Write(uv[i].x);w.Write(uv[i].y);
                    var b=weights[i];w.Write((float)b.boneIndex0);w.Write((float)b.boneIndex1);w.Write((float)b.boneIndex2);w.Write((float)b.boneIndex3);
                    w.Write(b.weight0);w.Write(b.weight1);w.Write(b.weight2);w.Write(b.weight3);
                }
                for(int i=0;i<mesh.subMeshCount;i++){var indices=mesh.GetTriangles(i);w.Write(indices.Length);foreach(int index in indices)w.Write(index);}
            }
            manifest.Add(guid+" "+AssetDatabase.GetAssetPath(mesh));
        }
        File.WriteAllLines(Exchange+"/manifest.txt",manifest);Debug.Log("CHARACTER_LOD_EXPORT "+manifest.Count);EditorApplication.Exit(0);
    }
    public static void Import()
    {
        Directory.CreateDirectory(Output);var report=new List<string>();
        foreach(var source in Sources())
        {
            string guid=AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(source));
            for(int level=1;level<=2;level++)
            {
                var submeshes=new List<int[]>();var used=new List<int>();var remap=new Dictionary<int,int>();
                using(var r=new BinaryReader(File.OpenRead(Exchange+"/"+guid+"-"+level+".lod")))
                {
                    int count=r.ReadInt32();if(count!=source.subMeshCount)throw new Exception("Submesh mismatch");
                    for(int sub=0;sub<count;sub++)
                    {
                        var indices=new int[r.ReadInt32()];
                        for(int i=0;i<indices.Length;i++){int old=r.ReadInt32();if(!remap.TryGetValue(old,out int mapped)){mapped=used.Count;remap.Add(old,mapped);used.Add(old);}indices[i]=mapped;}
                        submeshes.Add(indices);
                    }
                }
                var positions=source.vertices;var normals=source.normals;var uv=source.uv;var tangents=source.tangents;var bones=source.boneWeights;
                var mesh=new Mesh{name=source.name+" / LOD"+level,indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
                mesh.vertices=used.ConvertAll(i=>positions[i]).ToArray();mesh.normals=used.ConvertAll(i=>normals[i]).ToArray();mesh.uv=used.ConvertAll(i=>uv[i]).ToArray();
                if(tangents.Length==positions.Length)mesh.tangents=used.ConvertAll(i=>tangents[i]).ToArray();
                mesh.boneWeights=used.ConvertAll(i=>bones[i]).ToArray();mesh.bindposes=source.bindposes;mesh.subMeshCount=submeshes.Count;
                for(int sub=0;sub<submeshes.Count;sub++)mesh.SetTriangles(submeshes[sub],sub,false);mesh.bounds=source.bounds;
                string path=Output+"/"+guid+"-"+level+".asset";var oldMesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if(oldMesh){EditorUtility.CopySerialized(mesh,oldMesh);EditorUtility.SetDirty(oldMesh);UnityEngine.Object.DestroyImmediate(mesh);}else AssetDatabase.CreateAsset(mesh,path);
                report.Add(guid+" LOD"+level+" vertices="+used.Count+"/"+source.vertexCount+" triangles="+submeshes.ConvertAll(a=>a.Length/3).ToArray().Sum()+"/"+source.triangles.Length/3);
            }
        }
        // Runtime lookup is by original mesh identity, independent of import order.
        var catalog=AssetDatabase.LoadAssetAtPath<CharacterLodCatalog>(Output+"/Catalog.asset");
        if(!catalog){catalog=ScriptableObject.CreateInstance<CharacterLodCatalog>();AssetDatabase.CreateAsset(catalog,Output+"/Catalog.asset");}
        catalog.entries=new List<CharacterLodCatalog.Entry>();
        foreach(var source in Sources()){string guid=AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(source));catalog.entries.Add(new CharacterLodCatalog.Entry{source=source,medium=AssetDatabase.LoadAssetAtPath<Mesh>(Output+"/"+guid+"-1.asset"),far=AssetDatabase.LoadAssetAtPath<Mesh>(Output+"/"+guid+"-2.asset")});}
        EditorUtility.SetDirty(catalog);AssetDatabase.SaveAssets();File.WriteAllLines(Exchange+"/import-report.txt",report);Debug.Log("CHARACTER_LOD_IMPORT "+report.Count);EditorApplication.Exit(0);
    }
}
static class CharacterLodArraySum {public static int Sum(this int[] values){int sum=0;foreach(int value in values)sum+=value;return sum;}}
