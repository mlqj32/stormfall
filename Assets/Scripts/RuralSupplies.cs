using System.Collections.Generic;
using UnityEngine;

namespace Stormfall
{
    // Small, finite field caches shared by players and AI. Created once per world,
    // well away from house clusters, with normal seeded gun/ammo/equipment allocation.
    public sealed class RuralSupplies : MonoBehaviour
    {
        public int Count {get;private set;}
        Mesh mesh;
        public static void Ensure(IslandWorld world)
        {
            if(world.GetComponent<RuralSupplies>())return;
            var cache=world.gameObject.AddComponent<RuralSupplies>();cache.Build(world);
        }
        void Build(IslandWorld world)
        {
            var random=new System.Random(791361+world.MapVariant*971);var points=new List<Vector3>();
            for(int z=-3500;z<=3500;z+=280)for(int x=-3500;x<=3500;x+=280)
            {
                float px=x+(float)random.NextDouble()*40-20,pz=z+(float)random.NextDouble()*40-20;
                Vector3 p=IslandWorld.Ground(px,pz,.04f);
                if(p.y<5||IslandWorld.RoadDistance(px,pz)<15||world.Blocked(p,5))continue;
                bool clear=true;foreach(var building in world.buildingPositions){var delta=building-p;delta.y=0;if(delta.sqrMagnitude<185*185){clear=false;break;}}
                if(!clear||!world.RuralCacheClear(p))continue;
                for(int i=0;i<8;i++){float angle=i*Mathf.PI/4;if(Mathf.Abs(IslandWorld.Height(px+Mathf.Cos(angle)*4,pz+Mathf.Sin(angle)*4)-p.y)>1.1f){clear=false;break;}}
                if(clear)points.Add(p);
            }
            for(int i=points.Count-1;i>0;i--){int j=random.Next(i+1);var p=points[i];points[i]=points[j];points[j]=p;}
            var draft=new MeshDraft();var root=new GameObject("Scattered field supply caches");root.transform.SetParent(world.transform,false);
            Count=Mathf.Min(220,points.Count);
            for(int i=0;i<Count;i++)
            {
                Vector3 p=points[i];int district=0;float nearest=float.PositiveInfinity;
                for(int d=0;d<world.districts.Length;d++){float distance=(new Vector2(p.x,p.z)-world.districts[d]).sqrMagnitude;if(distance<nearest){nearest=distance;district=d;}}
                for(int item=0;item<4;item++)
                {
                    Vector3 position=IslandWorld.Ground(p.x+(item%2==0?-.7f:.7f),p.z+(item<2?-.7f:.7f),.15f);
                    world.lootAnchors.Add(new LootAnchor{position=position,entry=p,inside=p,rotation=Quaternion.identity,groundFloor=true,outdoor=true,district=district});world.lootSpots.Add(position);
                }
                Vector3 box=IslandWorld.Ground(p.x-2.5f,p.z,.38f);draft.Box(box,new Vector3(1.2f,.7f,.9f));
                var obstacle=new GameObject("Field supply crate");obstacle.transform.SetParent(root.transform,false);obstacle.transform.position=box;obstacle.AddComponent<BoxCollider>().size=new Vector3(1.2f,.7f,.9f);
            }
            // One shared mesh rather than hundreds of independent draw submissions.
            mesh=draft.Finish("Field cache crates");root.AddComponent<MeshFilter>().sharedMesh=mesh;root.AddComponent<MeshRenderer>().sharedMaterial=world.wood;
            world.InvalidateRendererCache();Physics.SyncTransforms();Debug.Log("RURAL_SUPPLIES map="+world.MapVariant+" caches="+Count+" items="+(Count*4));
        }
        void OnDestroy(){if(mesh)Destroy(mesh);}
    }
}
