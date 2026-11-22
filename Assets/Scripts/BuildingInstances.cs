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
        Mesh[] shadowMeshes;Material shadowMaterial;
        public BuildingOcclusion Occlusion{get;private set;}
        public int OccludedBuildings{get;private set;}
        public static bool MergeShadows=true;
        public int VisibleBuildings{get;private set;}public int ShadowBuildings{get;private set;}
        public void Initialize(BuildingModel[] templates,Material[] surfaces)
        {
            models=templates;materials=surfaces;for(int i=0;i<batches.Length;i++)batches[i]=new Matrix4x4[1023];
            // These authored building surfaces are fully opaque. A shadow pass does
            // not use plaster/brick/metal colour or PBR textures; keep the EXACT same
            // medium-LOD triangles and normals in one draw instead of eight surfaces.
            bool opaque=true;foreach(var material in materials)
                if(!material||material.shader.name!="Standard"&&material.shader.name!="Stormfall/ScannedSurface"||material.renderQueue>2500||material.HasProperty("_Mode")&&material.GetFloat("_Mode")!=0||material.IsKeywordEnabled("_ALPHATEST_ON")||material.IsKeywordEnabled("_ALPHABLEND_ON"))opaque=false;
            if(!opaque)return;
            Occlusion=new BuildingOcclusion(models);
            shadowMaterial=new Material(Shader.Find("Standard")){name="Opaque building shadow geometry",enableInstancing=true};
            shadowMeshes=new Mesh[models.Length];
            for(int style=0;style<models.Length;style++)
            {
                var combine=new List<CombineInstance>();long indices=0;int vertices=0;
                foreach(var mesh in models[style].medium)if(mesh&&mesh.vertexCount>0){combine.Add(new CombineInstance{mesh=mesh,subMeshIndex=0,transform=Matrix4x4.identity});vertices+=mesh.vertexCount;indices+=mesh.GetIndexCount(0);}
                var merged=new Mesh{name="Building shadow / unchanged geometry / "+style,indexFormat=vertices>65535?IndexFormat.UInt32:IndexFormat.UInt16};
                merged.CombineMeshes(combine.ToArray(),true,false);
                if(merged.vertexCount!=vertices||merged.GetIndexCount(0)!=(ulong)indices)throw new System.InvalidOperationException("Building shadow merge changed geometry.");
                if(RenderComparison.Requested)
                {
                    var positions=merged.vertices;var normals=merged.normals;var mergedIndices=merged.GetTriangles(0);int offset=0,index=0;
                    foreach(var part in combine)
                    {
                        var sourcePositions=part.mesh.vertices;var sourceNormals=part.mesh.normals;
                        for(int v=0;v<sourcePositions.Length;v++)if((positions[offset+v]-sourcePositions[v]).sqrMagnitude>1e-12f||(normals[offset+v]-sourceNormals[v]).sqrMagnitude>1e-12f)throw new System.InvalidOperationException("Building shadow vertex/normal changed.");
                        foreach(int triangleIndex in part.mesh.GetTriangles(0))if(mergedIndices[index++]!=triangleIndex+offset)throw new System.InvalidOperationException("Building shadow topology changed.");
                        offset+=sourcePositions.Length;
                    }
                    Debug.Log("BUILDING_SHADOW_GEOMETRY_PASS style="+style+" vertices="+vertices+" indices="+indices+" sourceDraws="+combine.Count+" mergedDraws=1");
                }
                shadowMeshes[style]=merged;
            }
        }
        public void Register(int style,Vector3 position,Quaternion rotation)
        {
            var bounds=new Bounds();bool first=true;
            foreach(var mesh in models[style].near)if(mesh&&mesh.vertexCount>0){if(first){bounds=mesh.bounds;first=false;}else bounds.Encapsulate(mesh.bounds);}
            var matrix=Matrix4x4.TRS(position,rotation,Vector3.one);Vector3 x=rotation*Vector3.right*bounds.extents.x,y=rotation*Vector3.up*bounds.extents.y,z=rotation*Vector3.forward*bounds.extents.z;
            Vector3 extent=new Vector3(Mathf.Abs(x.x)+Mathf.Abs(y.x)+Mathf.Abs(z.x),Mathf.Abs(x.y)+Mathf.Abs(y.y)+Mathf.Abs(z.y),Mathf.Abs(x.z)+Mathf.Abs(y.z)+Mathf.Abs(z.z));
            var worldBounds=new Bounds(matrix.MultiplyPoint3x4(bounds.center),extent*2);
            houses.Add(new House{matrix=matrix,bounds=worldBounds,style=style});Occlusion?.Register(style,matrix,worldBounds);
        }
        void OnEnable(){Camera.onPreCull+=Submit;}
        void OnDisable(){Camera.onPreCull-=Submit;}
        void Submit(Camera camera)
        {
            var game=StormGame.I;if(models==null||!game||camera!=game.cam||game.IsArena||game.MenuShowsArena)return;
            Occlusion?.Begin(camera);GeometryUtility.CalculateFrustumPlanes(camera,planes);System.Array.Clear(counts,0,counts.Length);VisibleBuildings=ShadowBuildings=OccludedBuildings=0;
            Vector3 eye=camera.transform.position;float projection=QualitySettings.lodBias/(2*Mathf.Tan(camera.fieldOfView*Mathf.Deg2Rad*.5f));
            for(int houseIndex=0;houseIndex<houses.Count;houseIndex++)
            {
                var house=houses[houseIndex];
                float distance=Vector3.Distance(eye,house.bounds.center),size=Mathf.Max(house.bounds.size.x,Mathf.Max(house.bounds.size.y,house.bounds.size.z));
                if(distance<QualitySettings.shadowDistance+size){Add(house,3);ShadowBuildings++;}
                if(!GeometryUtility.TestPlanesAABB(planes,house.bounds))continue;
                float relative=size*projection/Mathf.Max(1,distance);
                if(relative<.0015f)continue;
                if(Occlusion!=null&&Occlusion.Hidden(house.bounds,houseIndex)){OccludedBuildings++;continue;}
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
            if(lod==3&&MergeShadows&&shadowMeshes!=null)
            {
                Graphics.DrawMeshInstanced(shadowMeshes[style],0,shadowMaterial,batches[key],count,null,ShadowCastingMode.ShadowsOnly,false,0,StormGame.I.cam,LightProbeUsage.Off);
                counts[key]=0;return;
            }
            var mesh=lod==0?models[style].near:lod==2?models[style].far:models[style].medium;
            for(int i=0;i<mesh.Length;i++)if(mesh[i]&&mesh[i].vertexCount>0)
                Graphics.DrawMeshInstanced(mesh[i],0,materials[i],batches[key],count,null,lod==3?ShadowCastingMode.ShadowsOnly:ShadowCastingMode.Off,lod!=3,0,StormGame.I.cam,LightProbeUsage.Off);
            counts[key]=0;
        }
        void OnDestroy(){if(shadowMeshes!=null)foreach(var mesh in shadowMeshes)if(mesh)Destroy(mesh);if(shadowMaterial)Destroy(shadowMaterial);}
    }
}
