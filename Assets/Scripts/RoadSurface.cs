using System.Collections.Generic;
using UnityEngine;

namespace Stormfall
{
    // Clip painted road polygons against the actual terrain triangles, so their
    // interiors follow collision geometry as well as their outside vertices.
    public static class RoadSurface
    {
        const float Step=8000f/(IslandLayout.Resolution-1);
        static float Cross(Vector2 a,Vector2 b)=>a.x*b.y-a.y*b.x;
        static List<Vector2> Clip(List<Vector2> source,Vector2 a,Vector2 b)
        {
            var result=new List<Vector2>();if(source.Count==0)return result;
            Vector2 previous=source[source.Count-1];float pd=Cross(b-a,previous-a);
            foreach(var current in source)
            {
                float cd=Cross(b-a,current-a);
                if((cd>=0)!=(pd>=0))result.Add(Vector2.Lerp(previous,current,pd/(pd-cd)));
                if(cd>=0)result.Add(current);previous=current;pd=cd;
            }
            return result;
        }
        static void Triangle(MeshDraft mesh,Vector3 a,Vector3 b,Vector3 c,float lift)
        {
            var source=new List<Vector2>{new Vector2(a.x,a.z),new Vector2(b.x,b.z),new Vector2(c.x,c.z)};
            int x0=Mathf.FloorToInt((Mathf.Min(a.x,Mathf.Min(b.x,c.x))+4000)/Step),x1=Mathf.FloorToInt((Mathf.Max(a.x,Mathf.Max(b.x,c.x))+4000)/Step);
            int z0=Mathf.FloorToInt((Mathf.Min(a.z,Mathf.Min(b.z,c.z))+4000)/Step),z1=Mathf.FloorToInt((Mathf.Max(a.z,Mathf.Max(b.z,c.z))+4000)/Step);
            void Emit(Vector2 p,Vector2 q,Vector2 r)
            {
                var polygon=Clip(Clip(Clip(source,p,q),q,r),r,p);if(polygon.Count<3)return;
                float hp=IslandWorld.Height(p.x,p.y),hq=IslandWorld.Height(q.x,q.y),hr=IslandWorld.Height(r.x,r.y),area=Cross(q-p,r-p);
                Vector3 Project(Vector2 v){float u=Cross(v-p,r-p)/area,w=Cross(q-p,v-p)/area;return new Vector3(v.x,hp+u*(hq-hp)+w*(hr-hp)+lift,v.y);}
                for(int i=1;i<polygon.Count-1;i++)if(Mathf.Abs(Cross(polygon[i]-polygon[0],polygon[i+1]-polygon[0]))>.00001f)mesh.GroundTriangle(Project(polygon[0]),Project(polygon[i]),Project(polygon[i+1]));
            }
            for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++)
            {
                Vector2 p=new Vector2(-4000+x*Step,-4000+z*Step),q=p+Vector2.right*Step,r=p+Vector2.up*Step,s=p+Vector2.one*Step;
                Emit(p,q,r);Emit(q,s,r);
            }
        }
        public static void Quad(MeshDraft mesh,Vector3 a,Vector3 b,Vector3 c,Vector3 d,float lift=.04f)
        {Triangle(mesh,a,b,c,lift);Triangle(mesh,a,c,d,lift);}
    }
}
