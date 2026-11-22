using System;
using System.Collections.Generic;
using UnityEngine;

namespace Stormfall
{
    // Convex shadow volumes of actual opaque wall patches, not solid house boxes.
    // An AABB is hidden only when ALL of it is strictly inside one such volume.
    public sealed class BuildingOcclusion
    {
        public struct Patch {public Vector3 a,b,c,d,normal;public float area;}
        struct House {public int style;public Matrix4x4 matrix;public Bounds bounds;}
        struct Volume
        {
            public Plane a,b,c,d,depth;public float score;public int owner;
            static bool Inside(Plane p,Bounds box)
            {var n=p.normal;var e=box.extents;return p.GetDistanceToPoint(box.center)-Mathf.Abs(n.x)*e.x-Mathf.Abs(n.y)*e.y-Mathf.Abs(n.z)*e.z>.015f;}
            public bool Contains(Bounds box)=>Inside(depth,box)&&Inside(a,box)&&Inside(b,box)&&Inside(c,box)&&Inside(d,box);
        }
        public static bool Enabled=true;
        const int MaxHouses=12,MaxVolumes=48;
        readonly List<House> houses=new List<House>();readonly Patch[][] patches;
        readonly Plane[] frustum=new Plane[6];readonly int[] candidates=new int[MaxHouses];readonly float[] distances=new float[MaxHouses];
        readonly Volume[] volumes=new Volume[MaxVolumes];int count,frame=-1;Camera lastCamera;Matrix4x4 lastView;bool lastEnabled;
        public int VolumeCount=>count;public int Queries{get;private set;}public int Rejected{get;private set;}
        public BuildingOcclusion(BuildingModel[] models)
        {patches=new Patch[models.Length][];for(int i=0;i<models.Length;i++)patches[i]=CommonPatches(models[i]);}
        public void Register(int style,Matrix4x4 matrix,Bounds bounds){houses.Add(new House{style=style,matrix=matrix,bounds=bounds});frame=-1;}
        static string VertexKey(Vector3 p)=>Mathf.RoundToInt(p.x*10000)+","+Mathf.RoundToInt(p.y*10000)+","+Mathf.RoundToInt(p.z*10000);
        static string Key(Patch p){var keys=new[]{VertexKey(p.a),VertexKey(p.b),VertexKey(p.c),VertexKey(p.d)};Array.Sort(keys,StringComparer.Ordinal);return string.Join(";",keys);}
        static Dictionary<string,Patch> Extract(Mesh[] meshes)
        {
            var result=new Dictionary<string,Patch>();foreach(var mesh in meshes)if(mesh&&mesh.vertexCount>0)
            {
                var v=mesh.vertices;var t=mesh.GetTriangles(0);
                for(int i=0;i+5<t.Length;)
                {
                    // MeshDraft.Quad's exact two-triangle contract. Standalone
                    // triangles, curved beams and non-planar surfaces are omitted.
                    if(t[i]!=t[i+3]||t[i+2]!=t[i+4]){i+=3;continue;}
                    Vector3 a=v[t[i]],b=v[t[i+1]],c=v[t[i+2]],d=v[t[i+5]];i+=6;
                    Vector3 cross=Vector3.Cross(b-a,c-a);float area=cross.magnitude*.5f+Vector3.Cross(c-a,d-a).magnitude*.5f;
                    if(area<.3f||cross.sqrMagnitude<.0001f)continue;Vector3 normal=cross.normalized;
                    if(Mathf.Abs(Vector3.Dot(normal,d-a))>.00005f||Vector3.Dot(Vector3.Cross(c-a,d-a),normal)<=0)continue;
                    if(Vector3.Dot(Vector3.Cross(c-b,d-b),normal)<=0||Vector3.Dot(Vector3.Cross(d-c,a-c),normal)<=0||Vector3.Dot(Vector3.Cross(a-d,b-d),normal)<=0)continue;
                    var p=new Patch{a=a,b=b,c=c,d=d,normal=normal,area=area};result[Key(p)]=p;
                }
            }return result;
        }
        public static Patch[] CommonPatches(BuildingModel model)
        {
            var near=Extract(model.near);var medium=Extract(model.medium);var far=Extract(model.far);var result=new List<Patch>();
            foreach(var pair in far)if(near.ContainsKey(pair.Key)&&medium.ContainsKey(pair.Key))
            {
                var p=pair.Value;var n=near[pair.Key];var m=medium[pair.Key];
                // Consistent front faces are required in every active LOD.
                if(Vector3.Dot(p.normal,n.normal)<.999f||Vector3.Dot(p.normal,m.normal)<.999f)continue;
                Vector3 center=(p.a+p.b+p.c+p.d)*.25f;
                // Inset absorbs coordinate-key rounding, raster edges and depth bias.
                p.a=Vector3.Lerp(p.a,center,.02f);p.b=Vector3.Lerp(p.b,center,.02f);p.c=Vector3.Lerp(p.c,center,.02f);p.d=Vector3.Lerp(p.d,center,.02f);result.Add(p);
            }return result.ToArray();
        }
        static Plane Side(Vector3 eye,Vector3 a,Vector3 b,Vector3 middle)
        {var p=new Plane(eye,a,b);if(p.GetDistanceToPoint(middle)<0)p.Flip();return p;}
        public void Begin(Camera camera)
        {
            var view=camera.projectionMatrix*camera.worldToCameraMatrix;
            if(frame==Time.frameCount&&camera==lastCamera&&view==lastView&&lastEnabled==Enabled)return;
            frame=Time.frameCount;lastCamera=camera;lastView=view;lastEnabled=Enabled;count=Queries=Rejected=0;
            if(!Enabled||camera.orthographic)return;
            long start=FrameCosts.Begin();
            GeometryUtility.CalculateFrustumPlanes(camera,frustum);Vector3 eye=camera.transform.position,forward=camera.transform.forward;int nearest=0;
            for(int i=0;i<houses.Count;i++)
            {
                var house=houses[i];float distance=(house.bounds.center-eye).sqrMagnitude;
                if(distance>300*300||!GeometryUtility.TestPlanesAABB(frustum,house.bounds))continue;
                int at=nearest;while(at>0&&distances[at-1]>distance)at--;
                if(at>=MaxHouses)continue;for(int j=Math.Min(nearest,MaxHouses-1);j>at;j--){distances[j]=distances[j-1];candidates[j]=candidates[j-1];}
                candidates[at]=i;distances[at]=distance;nearest=Math.Min(MaxHouses,nearest+1);
            }
            int weakest=0;float minimum=0;
            for(int h=0;h<nearest;h++)
            {
                int owner=candidates[h];var house=houses[owner];
                foreach(var patch in patches[house.style])
                {
                    Vector3 a=house.matrix.MultiplyPoint3x4(patch.a),b=house.matrix.MultiplyPoint3x4(patch.b),c=house.matrix.MultiplyPoint3x4(patch.c),d=house.matrix.MultiplyPoint3x4(patch.d);
                    Vector3 middle=(a+b+c+d)*.25f,normal=house.matrix.MultiplyVector(patch.normal).normalized;float facing=Vector3.Dot(normal,eye-middle);
                    if(facing<.12f)continue;
                    // A clipped-away near face must never hide a visible target.
                    float near=camera.nearClipPlane+.05f,far=camera.farClipPlane-.05f;
                    float za=Vector3.Dot(a-eye,forward),zb=Vector3.Dot(b-eye,forward),zc=Vector3.Dot(c-eye,forward),zd=Vector3.Dot(d-eye,forward);
                    if(Mathf.Min(Mathf.Min(za,zb),Mathf.Min(zc,zd))<near||Mathf.Max(Mathf.Max(za,zb),Mathf.Max(zc,zd))>far)continue;
                    float distance=(middle-eye).magnitude,score=patch.area*facing/Mathf.Max(1,distance*distance*distance);
                    if(score<.00003f||count==MaxVolumes&&score<=minimum)continue;
                    var volume=new Volume{a=Side(eye,a,b,middle),b=Side(eye,b,c,middle),c=Side(eye,c,d,middle),d=Side(eye,d,a,middle),depth=new Plane(-normal,middle-normal*.03f),score=score,owner=owner};
                    if(count<MaxVolumes)volumes[count++]=volume;else volumes[weakest]=volume;
                    if(count==MaxVolumes){minimum=float.PositiveInfinity;for(int v=0;v<count;v++)if(volumes[v].score<minimum){minimum=volumes[v].score;weakest=v;}}
                }
            }
            FrameCosts.End(start,ref FrameCosts.Occlusion);
        }
        public bool Hidden(Bounds bounds,int ownHouse=-1)
        {
            if(!Enabled||count==0)return false;Queries++;long start=FrameCosts.Begin();bool hidden=false;
            for(int i=0;i<count;i++)if(volumes[i].owner!=ownHouse&&volumes[i].Contains(bounds)){hidden=true;Rejected++;break;}
            FrameCosts.End(start,ref FrameCosts.Occlusion);return hidden;
        }
    }
}
