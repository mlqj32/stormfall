using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
namespace Stormfall
{
    // Submit identical vehicle parts together. Wheels and suspension retain their live transforms;
    // controllers, hitboxes, seats and all driveable vehicles remain ordinary gameplay objects.
    public sealed class VehicleInstances : MonoBehaviour
    {
        sealed class Batch {public Mesh mesh;public Material material;public int sub;public readonly Matrix4x4[] visible=new Matrix4x4[1023],shadow=new Matrix4x4[1023];public int count,shadowCount;}
        sealed class Part {public Renderer renderer;public Transform transform;public Batch batch;}
        sealed class Vehicle {public RoverVehicle owner;public readonly List<Part> parts=new List<Part>();}
        readonly List<Vehicle> vehicles=new List<Vehicle>();readonly List<Batch> batches=new List<Batch>();readonly Plane[] planes=new Plane[6];
        public int VisibleVehicles{get;private set;}public int DrawBatches{get;private set;}
        public static void Register(RoverVehicle owner)
        {
            var world=IslandWorld.I;var manager=world.GetComponent<VehicleInstances>();if(!manager)manager=world.gameObject.AddComponent<VehicleInstances>();
            var vehicle=new Vehicle{owner=owner};manager.vehicles.Add(vehicle);
            foreach(var r in owner.GetComponentsInChildren<MeshRenderer>(true)){
                var filter=r.GetComponent<MeshFilter>();if(!filter||!filter.sharedMesh)continue;
                var mesh=filter.sharedMesh;var materials=r.sharedMaterials;
                for(int sub=0;sub<Mathf.Min(mesh.subMeshCount,materials.Length);sub++){
                    var material=materials[sub];if(!material)continue;material.enableInstancing=true;Batch batch=null;
                    foreach(var candidate in manager.batches)if(candidate.mesh==mesh&&candidate.material==material&&candidate.sub==sub){batch=candidate;break;}
                    if(batch==null){batch=new Batch{mesh=mesh,material=material,sub=sub};manager.batches.Add(batch);}
                    vehicle.parts.Add(new Part{renderer=r,transform=r.transform,batch=batch});
                }
                r.forceRenderingOff=true;
            }
        }
        void OnEnable(){Camera.onPreCull+=Submit;foreach(var v in vehicles)foreach(var p in v.parts)if(p.renderer)p.renderer.forceRenderingOff=true;}
        void OnDisable(){Camera.onPreCull-=Submit;foreach(var v in vehicles)foreach(var p in v.parts)if(p.renderer)p.renderer.forceRenderingOff=false;}
        void Submit(Camera camera)
        {
            var game=StormGame.I;if(!game||game.cam!=camera||game.IsArena||WebFrameTelemetry.SkipVehicles)return;
            GeometryUtility.CalculateFrustumPlanes(camera,planes);VisibleVehicles=DrawBatches=0;
            foreach(var b in batches)b.count=b.shadowCount=0;
            for(int i=vehicles.Count-1;i>=0;i--){
                var v=vehicles[i];if(!v.owner){vehicles.RemoveAt(i);continue;}if(!v.owner.gameObject.activeInHierarchy)continue;
                Vector3 center=v.owner.transform.position+Vector3.up*1.1f;bool visible=GeometryUtility.TestPlanesAABB(planes,new Bounds(center,new Vector3(7,5,7)));
                bool shadow=(center-camera.transform.position).sqrMagnitude<Mathf.Pow(QualitySettings.shadowDistance+7,2);if(!visible&&!shadow)continue;if(visible)VisibleVehicles++;
                foreach(var p in v.parts){if(!p.renderer||!p.renderer.enabled||!p.renderer.gameObject.activeInHierarchy)continue;
                    var b=p.batch;var matrix=p.transform.localToWorldMatrix;
                    if(visible){if(b.count==1023)Flush(b,false);b.visible[b.count++]=matrix;}
                    if(shadow){if(b.shadowCount==1023)Flush(b,true);b.shadow[b.shadowCount++]=matrix;}
                }
            }
            foreach(var b in batches){Flush(b,false);Flush(b,true);}
        }
        void Flush(Batch b,bool shadow)
        {
            int count=shadow?b.shadowCount:b.count;if(count==0)return;
            Graphics.DrawMeshInstanced(b.mesh,b.sub,b.material,shadow?b.shadow:b.visible,count,null,shadow?ShadowCastingMode.ShadowsOnly:ShadowCastingMode.Off,!shadow,0,StormGame.I.cam,LightProbeUsage.Off);
            if(shadow)b.shadowCount=0;else b.count=0;DrawBatches++;
        }
    }
}
