using System.Collections.Generic;
using UnityEngine;

namespace Stormfall
{
    public partial class PlayerAgent
    {
        readonly Dictionary<Mesh,LootFocusMesh> focusMeshes=new Dictionary<Mesh,LootFocusMesh>();
        readonly RaycastHit[] focusObstructions=new RaycastHit[64];
        Vector3 focusedSurface;
        public bool CanFocusLoot=>CanUseEquipment&&!StormGame.I.GameplayMouseBlocked;

        // Called after the camera has followed the player, before both E and HUD rendering.
        public void RefreshLootFocus()
        {
            nearby=null;if(!CanFocusLoot)return;
            var g=StormGame.I;var cam=g.cam;
            // The centre of the unjittered camera is also the rendered crosshair.
            Ray ray=new Ray(cam.transform.position,cam.transform.forward);
            g.lootIndex.Query(g.loot,transform.position,3.2f,nearbySupplies);
            float closest=float.PositiveInfinity;LootPickup candidate=null;
            foreach(var item in nearbySupplies)
            {
                if(!item.gameObject.activeInHierarchy)continue;
                item.ShowVisual(true);
                foreach(var renderer in item.FocusRenderers)
                {
                    if(!renderer||!renderer.enabled||!renderer.gameObject.activeInHierarchy)continue;
                    var filter=renderer.GetComponent<MeshFilter>();if(!filter||!filter.sharedMesh)continue;
                    var mesh=filter.sharedMesh;
                    if(!focusMeshes.TryGetValue(mesh,out var geometry)){geometry=new LootFocusMesh(mesh);focusMeshes.Add(mesh,geometry);}
                    var local=renderer.transform.worldToLocalMatrix;
                    Vector3 direction=local.MultiplyVector(ray.direction);float scale=direction.magnitude;
                    Ray localRay=new Ray(local.MultiplyPoint3x4(ray.origin),direction);
                    if(geometry.Intersect(localRay,closest*scale,out float distance)){closest=distance/scale;candidate=item;}
                }
            }
            // Focus the foremost reachable object even when the carried armor is better.
            // Collection reports the restriction instead of making the object unresponsive.
            if(!candidate)return;focusedSurface=ray.GetPoint(closest);
            if(!candidate.CanCollect(this,focusedSurface))return;
            int count=Physics.RaycastNonAlloc(ray,focusObstructions,Mathf.Max(0,closest-.015f),~0,QueryTriggerInteraction.Ignore);
            var hits=count==focusObstructions.Length?Physics.RaycastAll(ray,Mathf.Max(0,closest-.015f),~0,QueryTriggerInteraction.Ignore):focusObstructions;
            if(hits!=focusObstructions)count=hits.Length;
            for(int i=0;i<count;i++)if(hits[i].collider.GetComponentInParent<Combatant>()!=this&&hits[i].collider.GetComponentInParent<LootPickup>()!=candidate)return;
            nearby=candidate;
        }
        public bool CollectFocusedLoot()
        {
            if(!CanFocusLoot)return false;RefreshLootFocus();var target=nearby;
            if(!target){StormGame.I.Toast("未对准可拾取物资 · 请靠近，并确认没有遮挡");return false;}
            bool collected=target&&target.Collect(this,focusedSurface);
            RefreshLootFocus();return collected;
        }
    }

    // Exact rendered triangles, including combined gun meshes; no giant gun bounding-box target.
    sealed class LootFocusMesh
    {
        readonly Bounds bounds;readonly Vector3[] vertices;readonly int[] triangles;
        public LootFocusMesh(Mesh mesh){bounds=mesh.bounds;vertices=mesh.vertices;triangles=mesh.triangles;}
        public bool Intersect(Ray ray,float maximum,out float distance)
        {
            distance=maximum;if(!bounds.IntersectRay(ray,out float entry)||entry>maximum)return false;
            bool hit=false;
            for(int i=0;i<triangles.Length;i+=3)
            {
                Vector3 a=vertices[triangles[i]],e1=vertices[triangles[i+1]]-a,e2=vertices[triangles[i+2]]-a;
                Vector3 h=Vector3.Cross(ray.direction,e2);float det=Vector3.Dot(e1,h);if(Mathf.Abs(det)<1e-8f)continue;
                float inverse=1/det;Vector3 s=ray.origin-a;float u=inverse*Vector3.Dot(s,h);if(u<0||u>1)continue;
                Vector3 q=Vector3.Cross(s,e1);float v=inverse*Vector3.Dot(ray.direction,q);if(v<0||u+v>1)continue;
                float t=inverse*Vector3.Dot(e2,q);if(t<0||t>=distance)continue;
                hit=true;distance=t;
            }
            return hit;
        }
    }
}
