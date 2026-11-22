using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Stormfall;

// Inspect one small template, never a generated world.
public static class ArchitectureSurfaceAudit
{
    public static int WindowSillConflicts(Mesh[] surfaces)
    {
        int count=0;var trim=surfaces[2];var tv=trim.vertices;var tn=trim.normals;
        foreach(int slot in new[]{0,1})
        {
            var v=surfaces[slot].vertices;var n=surfaces[slot].normals;
            for(int i=0;i+3<v.Length;i+=4)
            {
                if(n[i].y<.9999f||Mathf.Abs(Mathf.Repeat(v[i].y,3.25f)-1.05f)>.0001f)continue;
                for(int j=0;j+3<tv.Length;j+=4)
                {
                    if(tn[j].y<.9999f||Mathf.Abs(v[i].y-tv[j].y)>.00005f)continue;
                    Vector3 amin=v[i],amax=v[i],bmin=tv[j],bmax=tv[j];
                    for(int k=1;k<4;k++){amin=Vector3.Min(amin,v[i+k]);amax=Vector3.Max(amax,v[i+k]);bmin=Vector3.Min(bmin,tv[j+k]);bmax=Vector3.Max(bmax,tv[j+k]);}
                    if(Mathf.Min(amax.x,bmax.x)-Mathf.Max(amin.x,bmin.x)>.0001f&&Mathf.Min(amax.z,bmax.z)-Mathf.Max(amin.z,bmin.z)>.0001f)count++;
                }
            }
        }
        return count;
    }
    struct Face {public int material,index,axis;public float plane;public Vector3 min,max,normal;}
    public static void Run()
    {
        try
        {
            Directory.CreateDirectory("Validation/PresentationPolish");
            var lines=new List<string>();
            var model=Architecture.Build(0,3);var faces=new List<Face>();
            for(int m=0;m<model.near.Length;m++)
            {
                var mesh=model.near[m];var v=mesh.vertices;var normals=mesh.normals;
                for(int i=0;i+3<v.Length;i+=4)
                {
                    Vector3 n=normals[i];int axis=Mathf.Abs(n.x)>.9999f?0:Mathf.Abs(n.y)>.9999f?1:Mathf.Abs(n.z)>.9999f?2:-1;
                    if(axis<0)continue;var min=v[i];var max=min;for(int j=1;j<4;j++){min=Vector3.Min(min,v[i+j]);max=Vector3.Max(max,v[i+j]);}
                    faces.Add(new Face{material=m,index=i,axis=axis,plane=v[i][axis],min=min,max=max,normal=n});
                }
            }
            for(int i=0;i<faces.Count;i++)for(int j=i+1;j<faces.Count;j++)
            {
                var a=faces[i];var b=faces[j];if(a.axis!=b.axis||Mathf.Abs(a.plane-b.plane)>.00005f||Vector3.Dot(a.normal,b.normal)<.999f)continue;
                int u=(a.axis+1)%3,w=(a.axis+2)%3;
                float width=Mathf.Min(a.max[u],b.max[u])-Mathf.Max(a.min[u],b.min[u]),height=Mathf.Min(a.max[w],b.max[w])-Mathf.Max(a.min[w],b.min[w]);
                if(width*height>.0002f&&width>.0001f&&height>.0001f)
                    lines.Add("coplanar area="+(width*height)+" materials="+a.material+","+b.material+" quads="+a.index+","+b.index+" normal="+a.normal+" plane="+a.plane+" range="+a.min+"/"+a.max+" vs "+b.min+"/"+b.max);
            }
            File.WriteAllLines("Validation/PresentationPolish/coplanar-audit.txt",lines);Debug.Log("ARCHITECTURE_SURFACE_AUDIT overlaps="+lines.Count);
            foreach(var mesh in model.near)UnityEngine.Object.DestroyImmediate(mesh);foreach(var mesh in model.far)if(mesh)UnityEngine.Object.DestroyImmediate(mesh);
            EditorApplication.Exit(0);
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
}
