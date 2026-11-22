using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Stormfall
{
    // Keep every bevel/rail/receiver detail, but submit rigid parts once per material.
    // Optics remain separate so changing sights never changes the combined gun body.
    public sealed class WeaponMeshBatch : MonoBehaviour
    {
        struct Part{public Mesh mesh;public Material material;}
        readonly Dictionary<int,List<Part>> cache=new Dictionary<int,List<Part>>();
        static WeaponMeshBatch Library
        {get{var world=IslandWorld.I;var library=world.GetComponent<WeaponMeshBatch>();return library?library:world.gameObject.AddComponent<WeaponMeshBatch>();}}
        static void Add(Transform root,List<Part> parts)
        {
            foreach(var part in parts){var go=new GameObject("Batched weapon / "+part.material.name);go.transform.SetParent(root,false);go.AddComponent<MeshFilter>().sharedMesh=part.mesh;go.AddComponent<MeshRenderer>().sharedMaterial=part.material;}
        }
        public static bool TryCreate(Transform root,int type)
        {if(!Library.cache.TryGetValue(type,out var parts))return false;Add(root,parts);return true;}
        public static void Compact(Transform root,int type)
        {
            var groups=new Dictionary<Material,List<CombineInstance>>();var remove=new List<GameObject>();
            foreach(Transform child in root)
            {
                if(!child.gameObject.activeSelf||child.name.StartsWith("Mounted "))continue;
                var filter=child.GetComponent<MeshFilter>();var renderer=child.GetComponent<MeshRenderer>();if(!filter||!renderer)continue;
                var material=renderer.sharedMaterial;if(!groups.TryGetValue(material,out var instances)){instances=new List<CombineInstance>();groups.Add(material,instances);}
                instances.Add(new CombineInstance{mesh=filter.sharedMesh,transform=Matrix4x4.TRS(child.localPosition,child.localRotation,child.localScale)});
                renderer.enabled=false;child.gameObject.SetActive(false);remove.Add(child.gameObject);
            }
            var parts=new List<Part>();foreach(var group in groups)
            {
                var mesh=new Mesh{name=Weapon.All[type].name+" / combined "+group.Key.name,indexFormat=IndexFormat.UInt32};mesh.CombineMeshes(group.Value.ToArray(),true,true);mesh.RecalculateBounds();
                parts.Add(new Part{mesh=mesh,material=group.Key});
            }
            Library.cache[type]=parts;Add(root,parts);foreach(var go in remove)Destroy(go);
        }
        void OnDestroy(){foreach(var parts in cache.Values)foreach(var part in parts)if(part.mesh)Destroy(part.mesh);}
    }
}
