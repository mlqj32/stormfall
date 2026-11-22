using System.Collections.Generic;
using UnityEngine;
using Stopwatch=System.Diagnostics.Stopwatch;

namespace Stormfall
{
    public partial class StormGame
    {
        readonly Dictionary<int,TeamArena> menuArenas=new Dictionary<int,TeamArena>();
        IEnumerator<int> menuArenaWork;int preparingArena=-1,displayedArena=-1;
        bool arenaMenuVisible;int menuCameraMask=-1;
        public int PreparedArenaMaps{get;private set;}
        public bool CopyPreparedArena(TeamArena target)
        {
            if(!menuArenas.TryGetValue(target.MapIndex,out var source))return false;
            target.CopyPreparedGeometry(source);return true;
        }
        IEnumerable<int> PreloadArenaMaps()
        {
            for(int index=0;index<4;index++)
            {
                if(menuArenas.ContainsKey(index)){PreparedArenaMaps++;continue;}
                var root=new GameObject("Menu preview / "+ArenaLayout.Names[index]);root.transform.SetParent(transform,false);root.SetActive(false);
                var preview=root.AddComponent<TeamArena>();menuArenas.Add(index,preview);
                using(var work=preview.PrepareMenuPreview(this,index).GetEnumerator())
                {
                    bool more=true;
                    while(more)
                    {
                        var random=Random.state;
                        try{var timer=Stopwatch.StartNew();do{more=work.MoveNext();}while(more&&timer.Elapsed.TotalMilliseconds<4);}
                        finally{Random.state=random;}
                        yield return 0;
                    }
                }
                PreparedArenaMaps++;
            }
        }
        public bool MenuShowsArena=>state==MatchState.Menu&&selectedMode!=GameMode.BattleRoyale;
        public bool ArenaPreviewLoading=>MenuShowsArena&&displayedArena!=arenaMap;
        public bool MenuPreviewPending=>MenuShowsArena?displayedArena!=arenaMap:arenaMenuVisible;
        void TickMenuArenaPreview()
        {
            if(!MenuShowsArena){HideMenuArenaPreview();return;}
            if(!arenaMenuVisible){menuCameraMask=cam.cullingMask;arenaMenuVisible=true;world.SetArenaRendering(true);}
            if(displayedArena==arenaMap)return;
            // A pending selection never displays a different arena behind its title.
            cam.cullingMask=0;
            foreach(var entry in menuArenas)entry.Value.gameObject.SetActive(false);
            if(menuArenaWork!=null&&preparingArena!=arenaMap)
            {
                menuArenaWork.Dispose();menuArenaWork=null;
                Destroy(menuArenas[preparingArena].gameObject);menuArenas.Remove(preparingArena);
            }
            if(menuArenaWork==null&&!menuArenas.ContainsKey(arenaMap))
            {
                var root=new GameObject("Menu preview / "+ArenaLayout.Names[arenaMap]);root.transform.SetParent(transform,false);root.SetActive(false);
                var preview=root.AddComponent<TeamArena>();menuArenas.Add(arenaMap,preview);
                preparingArena=arenaMap;menuArenaWork=preview.PrepareMenuPreview(this,arenaMap).GetEnumerator();
            }
            if(menuArenaWork!=null)
            {
                var timer=Stopwatch.StartNew();bool more;
                do{more=menuArenaWork.MoveNext();}while(more&&timer.Elapsed.TotalMilliseconds<4);
                if(more)return;
                menuArenaWork.Dispose();menuArenaWork=null;
            }
            menuArenas[arenaMap].gameObject.SetActive(true);displayedArena=arenaMap;cam.cullingMask=menuCameraMask;
            cam.GetComponent<VisualPipeline>()?.ResetTemporal("arena menu selection");
        }
        void HideMenuArenaPreview()
        {
            if(!arenaMenuVisible)return;
            foreach(var entry in menuArenas)entry.Value.gameObject.SetActive(false);
            cam.cullingMask=menuCameraMask;world.SetArenaRendering(false);arenaMenuVisible=false;displayedArena=-1;
        }
        bool PositionArenaMenuCamera()
        {
            if(!MenuShowsArena)return false;
            float t=Time.unscaledTime*.06f;Vector3 center=new Vector3(0,TeamArena.Floor+2,0);
            cam.transform.position=center+new Vector3(Mathf.Sin(t)*100,70,-105+Mathf.Cos(t)*20);
            cam.transform.LookAt(center);cam.fieldOfView=57;return true;
        }
    }
}
