using System.Collections.Generic;
using UnityEngine;

namespace Stormfall
{
    public sealed class LootSearchIndex
    {
        readonly Dictionary<Vector2Int,List<LootPickup>> cells=new Dictionary<Vector2Int,List<LootPickup>>();int indexedCount=-1;
        static Vector2Int Cell(Vector3 p)=>new Vector2Int(Mathf.FloorToInt(p.x/128),Mathf.FloorToInt(p.z/128));
        public void Clear(){cells.Clear();indexedCount=-1;}
        public void Invalidate(){indexedCount=-1;}
        public void Query(List<LootPickup> all,Vector3 point,float radius,List<LootPickup> result)
        {
            if(indexedCount!=all.Count)
            {
                cells.Clear();foreach(var item in all)if(item){var key=Cell(item.transform.position);if(!cells.TryGetValue(key,out var list)){list=new List<LootPickup>();cells.Add(key,list);}list.Add(item);}indexedCount=all.Count;
            }
            result.Clear();var min=Cell(point-new Vector3(radius,0,radius));var max=Cell(point+new Vector3(radius,0,radius));float range=radius*radius;
            for(int z=min.y;z<=max.y;z++)for(int x=min.x;x<=max.x;x++)if(cells.TryGetValue(new Vector2Int(x,z),out var list))
                foreach(var item in list)if(item&&!item.taken&&item.available&&(item.transform.position-point).sqrMagnitude<=range)result.Add(item);
        }
    }
}
