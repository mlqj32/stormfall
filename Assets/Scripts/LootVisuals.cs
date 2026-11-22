using System.Collections.Generic;
using UnityEngine;

namespace Stormfall
{
    // Thousands of dormant supplies should not each receive a Unity Update callback.
    // Gameplay queries keep the complete loot list; only nearby presentation is active.
    public sealed class LootVisuals : MonoBehaviour
    {
        readonly List<LootPickup> nearby=new List<LootPickup>();
        readonly HashSet<LootPickup> shown=new HashSet<LootPickup>();
        readonly HashSet<LootPickup> wanted=new HashSet<LootPickup>();
        float nextCheck;Vector3 previous;PlayerAgent previousPlayer;
        void Update()
        {
            var g=StormGame.I;if(!g)return;
            var player=g.player;
            if(player==previousPlayer&&Time.unscaledTime<nextCheck&&(!player||(player.transform.position-previous).sqrMagnitude<100))return;
            previousPlayer=player;nextCheck=Time.unscaledTime+.25f;wanted.Clear();
            if(player&&g.InMatch)
            {
                previous=player.transform.position;g.lootIndex.Query(g.loot,previous,100,nearby);
                foreach(var item in nearby)if(item.gameObject.activeInHierarchy)wanted.Add(item);
            }
            foreach(var item in shown)if(item&&!wanted.Contains(item))item.ShowVisual(false);
            foreach(var item in wanted)if(!shown.Contains(item))item.ShowVisual(true);
            shown.Clear();foreach(var item in wanted)shown.Add(item);
        }
    }
}
