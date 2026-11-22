using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Stormfall
{
    // WaterScenes art/settings adapted to Built-in, without extra cameras or FFT.
    public sealed class WaterSceneSurface : MonoBehaviour
    {
        static Mesh nearMesh,farMesh;Material material;
        public static readonly Color ReferenceShallow=new Color(.6157535f,.80695236f,.7983804f);
        public static readonly Color ReferenceDeep=new Color(.0072250944f,.086332254f,.2243641f);
        public const float AbsorptionDistance=3.6f;
        public static WaterSceneSurface Create(Transform parent,int map)
        {
            var go=new GameObject("WaterScenes / adapted ocean");go.transform.SetParent(parent,false);go.transform.position=Vector3.up*WaterMotion.SeaLevel;
            var surface=go.AddComponent<WaterSceneSurface>();surface.Initialize(map);return surface;
        }
        void Initialize(int map)
        {
            if(!nearMesh)nearMesh=Grid(512,128,0,"Near water 4m grid");
            if(!farMesh)farMesh=Grid(32768,128,512,"Distant water ring");
            material=new Material(Shader.Find("Stormfall/Water")){name="WaterScenes portable ocean"};
            material.SetTexture("_FoamTex",Resources.Load<Texture2D>("WaterScenes/FoamSurface"));
            material.SetTexture("_WaveNormal",Resources.Load<Texture2D>("WaterScenes/WaveFoam_N"));
            material.SetColor("_ShallowColor",map==1?ReferenceShallow*new Color(1.06f,1,.88f):map==2?ReferenceShallow*new Color(.78f,1,.85f):ReferenceShallow);
            material.SetColor("_DeepColor",map==2?new Color(.01f,.115f,.13f):ReferenceDeep);
            material.SetFloat("_AbsorptionDistance",AbsorptionDistance);material.SetFloat("_FoamAmount",.934f);material.SetFloat("_FoamTiling",.2f);
            Part(nearMesh);Part(farMesh);
        }
        void Part(Mesh mesh)
        {
            var go=new GameObject(mesh.name);go.transform.SetParent(transform,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterial=material;renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.receiveShadows=true;renderer.lightProbeUsage=LightProbeUsage.BlendProbes;renderer.reflectionProbeUsage=ReflectionProbeUsage.Simple;
        }
        public static Mesh Grid(float size,int cells,float hole,string name)
        {
            var vertices=new Vector3[(cells+1)*(cells+1)];var normals=new Vector3[vertices.Length];var indices=new List<int>(cells*cells*6);float step=size/cells;
            for(int z=0;z<=cells;z++)for(int x=0;x<=cells;x++){int i=z*(cells+1)+x;vertices[i]=new Vector3(x*step-size/2,0,z*step-size/2);normals[i]=Vector3.up;}
            for(int z=0;z<cells;z++)for(int x=0;x<cells;x++)
            {
                float cx=(x+.5f)*step-size/2,cz=(z+.5f)*step-size/2;
                if(hole>0&&Mathf.Abs(cx)<hole/2&&Mathf.Abs(cz)<hole/2)continue;
                int i=z*(cells+1)+x;indices.AddRange(new[]{i,i+cells+1,i+1,i+1,i+cells+1,i+cells+2});
            }
            var mesh=new Mesh{name=name};mesh.vertices=vertices;mesh.normals=normals;mesh.SetTriangles(indices,0);
            mesh.bounds=new Bounds(Vector3.zero,new Vector3(size,4,size));mesh.UploadMeshData(true);return mesh;
        }
        void LateUpdate()
        {
            var g=StormGame.I;if(!g||!g.cam)return;Vector3 p=g.cam.transform.position;
            transform.position=new Vector3(Mathf.Floor(p.x/16)*16,WaterMotion.SeaLevel,Mathf.Floor(p.z/16)*16);
        }
        void OnDestroy(){if(material)Destroy(material);}
    }
}
