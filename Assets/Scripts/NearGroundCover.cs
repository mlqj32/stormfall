using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Stormfall
{
    public sealed class NearGroundCover : MonoBehaviour
    {
        sealed class Patch{public Matrix4x4[][] instances;public Vector3 center;}
        readonly Dictionary<Vector2Int,Patch> patches=new Dictionary<Vector2Int,Patch>();readonly List<Vector2Int> stale=new List<Vector2Int>();
        readonly Plane[] planes=new Plane[6];Vector2Int cell=new Vector2Int(int.MinValue,0);VisualModel[] plants;
#if (UNITY_WEBGL && !UNITY_EDITOR) || STORM_COMPARE_WEB
        readonly Matrix4x4[][] webBatches=new Matrix4x4[9][];readonly int[] webCounts=new int[9];
        void SubmitWeb(Vector3 eye,Camera camera)
        {
            System.Array.Clear(webCounts,0,webCounts.Length);
            float projection=Screen.height/(2*Mathf.Tan(camera.fieldOfView*Mathf.Deg2Rad*.5f));
            foreach(var patch in patches.Values)
            {
                if(!GeometryUtility.TestPlanesAABB(planes,new Bounds(patch.center,new Vector3(70,40,70))))continue;
                for(int kind=0;kind<3;kind++)foreach(var matrix in patch.instances[kind])
                {
                    Vector3 position=matrix.GetColumn(3);float height=plants[kind].height*matrix.GetColumn(1).magnitude;
                    Vector3 center=position+Vector3.up*height*.5f;bool visible=true;
                    for(int plane=0;plane<6;plane++)if(planes[plane].GetDistanceToPoint(center)<-height){visible=false;break;}
                    if(!visible)continue;
                    float pixels=height*projection/Mathf.Max(1,Vector3.Distance(eye,position));
                    int lod=pixels>(UltraRender.Extreme?50:70)?0:pixels>(UltraRender.Extreme?12:18)?1:2,key=kind*3+lod;
                    if(webBatches[key]==null)webBatches[key]=new Matrix4x4[1023];
                    if(webCounts[key]==1023)FlushWeb(kind,lod);
                    webBatches[key][webCounts[key]++]=matrix;
                }
            }
            for(int kind=0;kind<3;kind++)for(int lod=0;lod<3;lod++)FlushWeb(kind,lod);
        }
        void FlushWeb(int kind,int lod)
        {
            int key=kind*3+lod,count=webCounts[key];if(count==0)return;
            foreach(var part in plants[kind].lods[lod].parts)Graphics.DrawMeshInstanced(part.mesh,0,part.material,webBatches[key],count,null,kind==2&&lod==0?ShadowCastingMode.On:ShadowCastingMode.Off,true,0,StormGame.I.cam,LightProbeUsage.Off);
            webCounts[key]=0;
        }
#endif
        void Start(){var library=VisualLibrary.I;plants=new[]{library.Model("grass_medium_01"),library.Model("fern_02"),library.Model("shrub_01")};}
        void LateUpdate(){var g=StormGame.I;if(g&&g.cam&&g.cam.enabled)Submit();}
        // Manual camera validation must submit the same vegetation as normal rendering.
        public void Submit()
        {
            var g=StormGame.I;if(!g||!g.cam||plants==null||g.IsArena||g.MenuShowsArena)return;Vector3 eye=g.cam.transform.position;int map=g.world.MapVariant;
            var next=new Vector2Int(Mathf.FloorToInt(eye.x/64),Mathf.FloorToInt(eye.z/64));
            if(next!=cell)
            {
                cell=next;stale.Clear();foreach(var key in patches.Keys)if(Mathf.Abs(key.x-cell.x)>1||Mathf.Abs(key.y-cell.y)>1)stale.Add(key);foreach(var key in stale)patches.Remove(key);
                for(int z=-1;z<=1;z++)for(int x=-1;x<=1;x++)
                {
                    var key=cell+new Vector2Int(x,z);if(patches.ContainsKey(key))continue;var rng=new System.Random(unchecked(key.x*73856093^key.y*19349663^995));var groups=new[]{new List<Matrix4x4>(),new List<Matrix4x4>(),new List<Matrix4x4>()};
                    int attempts=map==1?100:map==2?800:680;
                    for(int i=0;i<attempts;i++)
                    {
                        float wx=key.x*64+(float)rng.NextDouble()*64,wz=key.y*64+(float)rng.NextDouble()*64;Vector3 p=IslandWorld.Ground(wx,wz);
                        if(map==3&&Mathf.Max(Mathf.Abs(wx-Mathf.Clamp(Mathf.Round(wx/900),-2,2)*900),Mathf.Abs(wz-Mathf.Clamp(Mathf.Round(wz/900),-2,2)*900))<375)continue;
                        if(p.y<2||IslandWorld.RoadDistance(wx,wz)<11||g.world.Blocked(p,.6f))continue;
                        if(Physics.Raycast(p+Vector3.up*12,Vector3.down,out var hit,20,~0,QueryTriggerInteraction.Ignore)&&hit.point.y>p.y+.4f)continue;
                        int kind=map==1?2:i%23==0?2:map==2&&i%7==0?1:0;
                        Vector3 normal=new Vector3(IslandWorld.Height(wx-.5f,wz)-IslandWorld.Height(wx+.5f,wz),1,IslandWorld.Height(wx,wz-.5f)-IslandWorld.Height(wx,wz+.5f)).normalized;
                        if(normal.y<.75f)continue;
                        float scale=.65f+(float)rng.NextDouble()*.6f;if(map==1)scale*=.5f;
                        groups[kind].Add(Matrix4x4.TRS(p,Quaternion.FromToRotation(Vector3.up,normal)*Quaternion.Euler(0,(float)rng.NextDouble()*360,0),Vector3.one*scale));
                    }
                    patches[key]=new Patch{center=IslandWorld.Ground(key.x*64+32,key.y*64+32),instances=new[]{groups[0].ToArray(),groups[1].ToArray(),groups[2].ToArray()}};
                }
            }
            GeometryUtility.CalculateFrustumPlanes(g.cam,planes);
#if (UNITY_WEBGL && !UNITY_EDITOR) || STORM_COMPARE_WEB
            if(!WebFrameTelemetry.SkipFoliage)SubmitWeb(eye,g.cam);return;
#else
            foreach(var patch in patches.Values)
            {
                if(!GeometryUtility.TestPlanesAABB(planes,new Bounds(patch.center,new Vector3(70,40,70))))continue;
                float distance=Vector3.Distance(eye,patch.center);int lod=distance<35?0:distance<85?1:2;
                for(int kind=0;kind<3;kind++)if(patch.instances[kind].Length>0)foreach(var part in plants[kind].lods[lod].parts)Graphics.DrawMeshInstanced(part.mesh,0,part.material,patch.instances[kind],patch.instances[kind].Length,null,kind==2&&distance<55?ShadowCastingMode.On:ShadowCastingMode.Off,true);
            }
#endif
        }
    }
}
