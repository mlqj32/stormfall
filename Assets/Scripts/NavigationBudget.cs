using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

namespace Stormfall
{
    [DefaultExecutionOrder(-80)]
    public sealed class NavigationBudget : MonoBehaviour
    {
        void Update(){var game=StormGame.I;if(game&&game.InMatch&&!game.paused)Navigator.TickRequests();}
    }
    public static partial class Navigator
    {
        sealed class Request
        {
            public BotAgent owner;public Vector3 from,to;public bool escape,low,localExit,complete;
            public readonly List<Vector3> result=new List<Vector3>();public IEnumerator steps;
            public LinkedListNode<Request> node;
            public float queuedAt;
        }
        static readonly Dictionary<BotAgent,Request> pendingPaths=new Dictionary<BotAgent,Request>();
        static readonly LinkedList<Request> pathQueue=new LinkedList<Request>();static Request activePath;
        public static int PendingPaths=>pendingPaths.Count;
        public static bool IsPathPending(BotAgent owner)=>pendingPaths.ContainsKey(owner);
        public static double LargestSliceMilliseconds{get;private set;}
        public static int CompletedPaths{get;private set;}
        public static float LongestPathWait{get;private set;}
        static double Milliseconds(long ticks)=>ticks*1000.0/Stopwatch.Frequency;
        static void ResetRequests(){pendingPaths.Clear();pathQueue.Clear();activePath=null;LargestSliceMilliseconds=0;CompletedPaths=0;LongestPathWait=0;}
        static void CancelRequest(BotAgent owner)
        {
            if(!pendingPaths.TryGetValue(owner,out var request))return;
            if(request.node!=null)pathQueue.Remove(request.node);
            if(activePath==request)activePath=null;pendingPaths.Remove(owner);
        }
        // Keep the previous useful path while waiting. Publish only a complete result,
        // and discard stale results when the actor/goal has actually moved away.
        public static bool TryPath(BotAgent owner,Vector3 from,Vector3 to,List<Vector3> result,bool escape=false,bool low=false,bool localExit=false)
        {
            if(pendingPaths.TryGetValue(owner,out var request))
            {
                if((request.to-to).sqrMagnitude>4||request.escape!=escape||request.low!=low||request.localExit!=localExit||(request.from-from).sqrMagnitude>4)
                {CancelRequest(owner);request=null;}
                else if(request.complete){result.Clear();result.AddRange(request.result);CancelRequest(owner);return true;}
                else if(request.steps==null)request.from=from;
            }
            if(request==null)
            {
                request=new Request{owner=owner,from=from,to=to,escape=escape,low=low,localExit=localExit,queuedAt=Time.realtimeSinceStartup};
                request.node=pathQueue.AddLast(request);pendingPaths.Add(owner,request);
            }
            return false;
        }
        internal static void TickRequests()
        {
            long start=Stopwatch.GetTimestamp();
            // Bound the work per displayed frame, including time-accelerated play.
            // Increased frame rate supplies more slices; direct routes avoid A* work.
            double budget=pathQueue.Count>16?3:2;
            // Slice the same height-aware A*, without lowering its search limit or
            // replacing real wall/stair checks. Slow searches resume next frame.
            while(pathQueue.First!=null&&Milliseconds(Stopwatch.GetTimestamp()-start)<budget)
            {
                activePath=pathQueue.First.Value;
                if(!activePath.owner||activePath.owner.dead||!activePath.owner.gameObject.activeInHierarchy){CancelRequest(activePath.owner);continue;}
                if(activePath.steps==null)activePath.steps=SearchWork(activePath.from,activePath.to,activePath.result,activePath.escape,activePath.localExit);
                crouched=activePath.low;escaping=activePath.escape;
                long step=Stopwatch.GetTimestamp();bool more=activePath.steps.MoveNext();SearchMilliseconds+=Milliseconds(Stopwatch.GetTimestamp()-step);crouched=false;
                if(!more){CompletedPaths++;LongestPathWait=Mathf.Max(LongestPathWait,Time.realtimeSinceStartup-activePath.queuedAt);activePath.complete=true;pathQueue.RemoveFirst();activePath.node=null;activePath=null;}
            }
            LargestSliceMilliseconds=System.Math.Max(LargestSliceMilliseconds,Milliseconds(Stopwatch.GetTimestamp()-start));
        }
        static void Search(Vector3 from,Vector3 to,List<Vector3> result,bool escape)
        {
            // Synchronous tooling shares the buffers. Restart a pending job if a test
            // explicitly invokes the synchronous API between ordinary player frames.
            if(activePath!=null){activePath.steps=null;activePath.result.Clear();activePath=null;}
            long start=Stopwatch.GetTimestamp();var search=SearchWork(from,to,result,escape);while(search.MoveNext()){}
            SearchMilliseconds+=Milliseconds(Stopwatch.GetTimestamp()-start);
        }
    }
}
