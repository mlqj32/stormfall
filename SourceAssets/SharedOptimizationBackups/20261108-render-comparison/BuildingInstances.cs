using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Stormfall
{
    // Shared building templates need hundreds of instanced draws, not thousands of
    // individual material renderers/depth/shadow submissions. Collision stays on the houses.
    public sealed class BuildingInstances : MonoBehaviour
    {
        sealed class House {public Matrix4x4 matrix;public Bounds bounds;public int style,lod;}
        readonly List<House> houses=new List<House>();
        readonly Plane[] planes=new Plane[6];
        readonly Matrix4x4[][] batches=new Matrix4x4[24][];readonly int[] counts=new int[24];
        BuildingModel[] models;Material[] materials;
        public int VisibleBuildings{get;private set;}public int ShadowBuildings{get;private set;}
        public void Initialize(BuildingModel[] templates,Material[] surfaces)
        {models=templates;materials=surfaces;for(int i=0;i<batches.Length;i++)batches[i]=new Matrix4x4[1023];}
        public void Register(int style,Vector3 position,Quaternion rotation)
        {
            var bounds=new Bounds();bool first=true;
            foreach(var mesh in models[style].near)if(mesh&&mesh.vertexCount>0){if(first){bounds=mesh.bounds;first=false;}else bounds.Encapsulate(mesh.bounds);}
            var matrix=Matrix4x4.TRS(position,rotation,Vector3.one);Vector3 x=rotation*Vector3.right*bounds.extents.x,y=rotation*Vector3.up*bounds.extents.y,z=rotation*Vector3.forward*bounds.extents.z;
            Vector3 extent=new Vector3(Mathf.Abs(x.x)+Mathf.Abs(y.x)+Mathf.Abs(z.x),Mathf.Abs(x.y)+Mathf.Abs(y.y)+Mathf.Abs(z.y),Mathf.Abs(x.z)+Mathf.Abs(y.z)+Mathf.Abs(z.z));
            houses.Add(new House{matrix=matrix,bounds=new Bounds(matrix.MultiplyPoint3x4(bounds.center),extent*2),style=style});
        }
        void OnEnable(){Camera.onPreCull+=Submit;}
        void OnDisable(){Camera.onPreCull-=Submit;}
        void Submit(Camera camera)
        {
            var game=StormGame.I;if(models==null||!game||camera!=game.cam||game.IsArena||game.MenuShowsArena)return;
            GeometryUtility.CalculateFrustumPlanes(camera,planes);System.Array.Clear(counts,0,counts.Length);VisibleBuildings=ShadowBuildings=0;
            Vector3 eye=camera.transform.position;float projection=QualitySettings.lodBias/(2*Mathf.Tan(camera.fieldOfView*Mathf.Deg2Rad*.5f));
            foreach(var house in houses)
            {
                float distance=Vector3.Distance(eye,house.bounds.center),size=Mathf.Max(house.bounds.size.x,Mathf.Max(house.bounds.size.y,house.bounds.size.z));
                if(distance<QualitySettings.shadowDistance+size){Add(house,3);ShadowBuildings++;}
                if(!GeometryUtility.TestPlanesAABB(planes,house.bounds))continue;
                float relative=size*projection/Mathf.Max(1,distance);
                if(relative<.0015f)continue;
                float near=.22f*(house.lod==0?.92f:1.08f),medium=.055f*(house.lod<2?.92f:1.08f);
                house.lod=relative>near?0:relative>medium?1:2;Add(house,house.lod);VisibleBuildings++;
            }
            for(int style=0;style<6;style++)for(int lod=0;lod<4;lod++)Flush(style,lod);
        }
        void Add(House house,int lod)
        {
            int key=house.style*4+lod;if(counts[key]==1023)Flush(house.style,lod);batches[key][counts[key]++]=house.matrix;
        }
        void Flush(int style,int lod)
        {
            int key=style*4+lod,count=counts[key];if(count==0)return;
            var mesh=lod==0?models[style].near:lod==2?models[style].far:models[style].medium;
            for(int i=0;i<mesh.Length;i++)if(mesh[i]&&mesh[i].vertexCount>0)
                Graphics.DrawMeshInstanced(mesh[i],0,materials[i],batches[key],count,null,lod==3?ShadowCastingMode.ShadowsOnly:ShadowCastingMode.Off,lod!=3,0,StormGame.I.cam,LightProbeUsage.Off);
            counts[key]=0;
        }
    }
}
