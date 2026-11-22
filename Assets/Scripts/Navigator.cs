using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Stormfall
{
    // Bounded, height-aware local A*. Every edge is swept against actual wall geometry.
    public static partial class Navigator
    {
        const int Nodes=129*129*3;const float Radius=.38f,Lower=.5f,MaxDrop=12;
        static int Size=65,Plane=65*65;static float Cell=.75f;
        static readonly float[] costs=new float[Nodes];static readonly int[] parents=new int[Nodes];
        static readonly float[] heuristics=new float[Nodes],terrainColumns=new float[129*129];
        static readonly byte[] terrainSampled=new byte[129*129];
        static readonly byte[] state=new byte[Nodes],blocked=new byte[Nodes],sampled=new byte[Nodes];
        static readonly Vector3[] points=new Vector3[Nodes];
        static readonly Collider[] surfaces=new Collider[Nodes];static readonly float[] surfaceUp=new float[Nodes];
        static readonly int[] heap=new int[Nodes],heapPositions=new int[Nodes];static int heapCount,searchEnd,budgetFrame=-1,budgetUsed;
        static readonly Dictionary<Collider,bool> solidCache=new Dictionary<Collider,bool>();
        public static int SearchCount{get;private set;}public static double SearchMilliseconds{get;private set;}
        public static int DirectPathCount{get;private set;}
        static readonly RaycastHit[] hits=new RaycastHit[32];static readonly Collider[] overlaps=new Collider[32];static Vector3 origin;
        static readonly LinkedList<BotAgent> waiting=new LinkedList<BotAgent>();
        static readonly Dictionary<BotAgent,LinkedListNode<BotAgent>> tickets=new Dictionary<BotAgent,LinkedListNode<BotAgent>>();
        static readonly Dictionary<BotAgent,float> requested=new Dictionary<BotAgent,float>();
        static bool escaping,crouched;
        static float Upper=>crouched?.73f:1.43f;
        public static void Build(IslandWorld world){ResetRequests();solidCache.Clear();SearchCount=DirectPathCount=0;SearchMilliseconds=0;waiting.Clear();tickets.Clear();requested.Clear();budgetFrame=-1;budgetUsed=0;}
        public static void CancelSearch(BotAgent owner){CancelRequest(owner);if(tickets.TryGetValue(owner,out var node)){waiting.Remove(node);tickets.Remove(owner);requested.Remove(owner);}}
        public static bool TryReserveSearch(BotAgent owner)
        {
            if(budgetFrame!=Time.frameCount){budgetFrame=Time.frameCount;budgetUsed=0;}
            if(!tickets.ContainsKey(owner))tickets[owner]=waiting.AddLast(owner);requested[owner]=Time.time;
            while(waiting.First!=null)
            {
                var first=waiting.First.Value;
                if(first&&!first.dead&&Time.time-requested[first]<1.5f)break;
                CancelSearch(first);
            }
            if(budgetUsed>=2||waiting.First==null||waiting.First.Value!=owner)return false;
            CancelSearch(owner);budgetUsed++;return true;
        }
        static bool Solid(Collider c){if(!c)return false;if(solidCache.TryGetValue(c,out bool solid))return solid;solid=!c.GetComponentInParent<Combatant>()&&!c.GetComponentInParent<LootPickup>();solidCache[c]=solid;return solid;}
        static float Score(int id)=>costs[id]+heuristics[id];
        static void Up(int index){int id=heap[index];while(index>0){int parent=(index-1)/2;if(Score(heap[parent])<=Score(id))break;heap[index]=heap[parent];heapPositions[heap[index]]=index;index=parent;}heap[index]=id;heapPositions[id]=index;}
        static void Push(int id){heap[heapCount]=id;heapPositions[id]=heapCount;Up(heapCount++);}
        static int Pop(){int result=heap[0],last=heap[--heapCount];if(heapCount>0){int index=0;while(index*2+1<heapCount){int child=index*2+1;if(child+1<heapCount&&Score(heap[child+1])<Score(heap[child]))child++;if(Score(last)<=Score(heap[child]))break;heap[index]=heap[child];heapPositions[heap[index]]=index;index=child;}heap[index]=last;heapPositions[last]=index;}return result;}
        public static bool Clear(Vector3 from,Vector3 to){return Sweep(from,to,false);}
        public static bool ClearSurface(Vector3 from,Vector3 to){return Sweep(from,to,true);}
        static bool WalkEdge(Vector3 from,Vector3 to)
        {
            float rise=to.y-from.y;
            if(rise>(Cell<.5f?.35f:.65f)||rise< -MaxDrop)return false;
            if(rise< -.4f)
            {
                // Walking off a low wall is horizontal first, then a fall. Sweeping a
                // diagonal through its top falsely traps actors who land on the wall.
                Vector3 ledge=new Vector3(to.x,from.y,to.z);
                return ClearSurface(from,ledge)&&ClearSurface(ledge,to);
            }
            return ClearSurface(from,to);
        }
        static bool Sweep(Vector3 from,Vector3 to,bool followSurface)
        {
            Vector3 delta=to-from;
            // Loot goals can be on tables: navigation concerns the floor below, not the item height.
            if(!followSurface&&Mathf.Abs(delta.y)<1.3f)delta.y=0;
            if(CapsuleSweep(from,delta))return true;
            // Match the controller's small automatic step without making the shins
            // disappear from collision against beds, tables and hillside walls.
            return Mathf.Abs(delta.y)<=.4f&&CapsuleSweep(from,Vector3.up*.2f)&&CapsuleSweep(from+Vector3.up*.2f,delta);
        }
        static bool CapsuleSweep(Vector3 from,Vector3 delta)
        {
            float distance=delta.magnitude;if(distance<.01f)return true;
            int count=Physics.CapsuleCastNonAlloc(from+Vector3.up*Lower,from+Vector3.up*Upper,Radius,delta/distance,hits,distance,~0,QueryTriggerInteraction.Ignore);
            if(count==hits.Length)return false;
            for(int i=0;i<count;i++)if(Solid(hits[i].collider)&&!(hits[i].distance<.001f&&LeavingMargin(hits[i].collider,from,delta)))return false;
            return true;
        }
        static bool LeavingMargin(Collider obstacle,Vector3 from,Vector3 direction)
        {
            // A controller can stand inside our extra navigation clearance at a convex
            // rock/wall. A zero-distance sweep there must allow retreat, never traversal.
            if(!(obstacle is BoxCollider||obstacle is SphereCollider||obstacle is CapsuleCollider||obstacle is MeshCollider mesh&&mesh.convex))return false;
            Vector3 normal=Vector3.zero;float nearest=float.PositiveInfinity;
            for(int i=0;i<3;i++)
            {
                Vector3 axis=from+Vector3.up*Mathf.Lerp(Lower,Upper,i*.5f),offset=axis-obstacle.ClosestPoint(axis);
                if(offset.sqrMagnitude<nearest){nearest=offset.sqrMagnitude;normal=offset;}
            }
            return nearest>.001f&&Vector3.Dot(normal.normalized,direction.normalized)>.05f;
        }
        // Perception ignores actors' own capsules and head triggers, but not world cover.
        public static bool Sight(Vector3 from,Vector3 to)
        {
            Vector3 d=to-from;int count=Physics.RaycastNonAlloc(from,d.normalized,hits,d.magnitude,~0,QueryTriggerInteraction.Ignore);
            if(count==hits.Length)return false;
            for(int i=0;i<count;i++)if(Solid(hits[i].collider))return false;
            return true;
        }
        public static bool TryStand(Vector3 at,float level,out Vector3 result)
        {
            result=at;float distance=float.PositiveInfinity;
            int count=Physics.RaycastNonAlloc(new Vector3(at.x,level+1,at.z),Vector3.down,hits,3,~0,QueryTriggerInteraction.Ignore);
            for(int i=0;i<count;i++)if(Solid(hits[i].collider)&&hits[i].normal.y>.68f&&hits[i].distance<distance){result.y=hits[i].point.y+.06f;distance=hits[i].distance;}
            if(float.IsPositiveInfinity(distance)||Mathf.Abs(result.y-level)>.65f)return false;
            count=Physics.OverlapCapsuleNonAlloc(result+Vector3.up*Lower,result+Vector3.up*Upper,Radius,overlaps,~0,QueryTriggerInteraction.Ignore);
            if(count==overlaps.Length)return false;
            for(int i=0;i<count;i++)if(Solid(overlaps[i]))return false;
            return true;
        }
        static Vector3 Point(int id)
        {
            if(sampled[id]!=0)return points[id];sampled[id]=1;
            int level=id/Plane;float x=origin.x+(id%Size-Size/2)*Cell,z=origin.z+(id%Plane/Size-Size/2)*Cell;
            // Keep three distinct height bands. A single highest-floor sample loses the
            // stairs underneath an upper storey and can strand an actor on the balcony.
            int column=id%Plane;
            if(terrainSampled[column]==0){terrainColumns[column]=IslandWorld.Height(x,z);terrainSampled[column]=1;}
            float terrain=terrainColumns[column],floor=-10000;
            Vector3 top=new Vector3(x,Mathf.Max(terrain+.2f,origin.y+2.1f+(level-1)*3.25f),z);
            int count=Physics.RaycastNonAlloc(top,Vector3.down,hits,level==0?MaxDrop+1:3.5f,~0,QueryTriggerInteraction.Ignore);float nearest=float.PositiveInfinity;surfaces[id]=null;surfaceUp[id]=1;
            for(int i=0;i<count;i++)if(Solid(hits[i].collider)&&hits[i].normal.y>.1f&&hits[i].distance<nearest){floor=hits[i].point.y;nearest=hits[i].distance;surfaces[id]=hits[i].collider;surfaceUp[id]=hits[i].normal.y;}
            points[id]=new Vector3(x,floor+.06f,z);return points[id];
        }
        static bool Blocked(int id)
        {
            if(blocked[id]!=0)return blocked[id]==2;Vector3 p=Point(id);bool occupied=p.y<WaterMotion.SeaLevel-1;
            // Discard the terrain hidden just under a foundation slab: it is not a
            // second traversable floor merely because the ray started inside the slab.
            if(!occupied&&id/Plane!=1&&Mathf.Abs(p.y-Point(id%Plane+Plane).y)<.35f)occupied=true;
            if(!occupied)occupied=Occupied(p)&&Occupied(p+Vector3.up*.2f);
            blocked[id]=(byte)(occupied?2:1);return occupied;
        }
        static bool Occupied(Vector3 p)
        {
            int count=Physics.OverlapCapsuleNonAlloc(p+Vector3.up*Lower,p+Vector3.up*Upper,Radius,overlaps,~0,QueryTriggerInteraction.Ignore);
            if(count==overlaps.Length)return true;
            for(int i=0;i<count;i++)if(Solid(overlaps[i]))return true;
            return false;
        }
        static float H(int a,int b){float x=Mathf.Abs(a%Size-b%Size),z=Mathf.Abs(a%Plane/Size-b%Plane/Size);return Mathf.Max(Mathf.Max(x,z)+Mathf.Min(x,z)*.4142136f,Mathf.Abs(Point(a).y-Point(b).y)/.65f);}
        public static void Find(Vector3 from,Vector3 to,List<Vector3> result){Search(from,to,result,false);}
        public static bool CanStand(Vector3 p)=>!Occupied(p);
        public static bool ClearCrouched(Vector3 from,Vector3 to){crouched=true;try{return ClearSurface(from,to);}finally{crouched=false;}}
        public static void EscapeCrouched(Vector3 from,Vector3 to,List<Vector3> result){crouched=true;try{Search(from,to,result,true);}finally{crouched=false;}}
        public static void FindCrouched(Vector3 from,Vector3 to,List<Vector3> result){crouched=true;try{Search(from,to,result,false);}finally{crouched=false;}}
        public static void Escape(Vector3 from,Vector3 preferred,List<Vector3> result){Search(from,preferred,result,true);}
        public static bool GroundCorridor(Vector3 from,Vector3 goal,out Vector3 waypoint)
        {
            waypoint=from;float ground=IslandWorld.Height(from.x,from.z);
            // Only open terrain: stairs, roofs and furniture keep the full height-aware A*.
            if(Mathf.Abs(from.y-ground)>.4f||OnBuilding(from))return false;
            Vector3 delta=goal-from;delta.y=0;float length=Mathf.Min(16,delta.magnitude);if(length<2)return false;
            Vector3 direction=delta.normalized;float previous=ground;int steps=Mathf.CeilToInt(length/.75f);
            for(int i=1;i<=steps;i++)
            {
                Vector3 point=from+direction*(length*i/steps);float height=IslandWorld.Height(point.x,point.z);
                if(height<WaterMotion.SeaLevel+1||Mathf.Abs(height-previous)>.55f)return false;previous=height;waypoint=new Vector3(point.x,height+.1f,point.z);
            }
            return ClearSurface(from,waypoint)&&!Occupied(waypoint);
        }
        static bool OnBuilding(Vector3 from)
        {
            int count=Physics.RaycastNonAlloc(from+Vector3.up*.3f,Vector3.down,hits,1.2f,~0,QueryTriggerInteraction.Ignore);
            for(int i=0;i<count;i++)if(hits[i].collider.GetComponent<BuildingTraversal>())return true;
            return false;
        }
        static IEnumerator LocalExit(Vector3 from,Vector3 preferred,List<Vector3> result)
        {
            float best=.15f;Vector3 wanted=preferred-from;wanted.y=0;
            var trial=new List<Vector3>(16);
            for(int angle=0;angle<48;angle++){
                if(angle%2==0)yield return null;
                Vector3 direction=new Vector3(Mathf.Cos(angle*Mathf.PI/24),0,Mathf.Sin(angle*Mathf.PI/24));trial.Clear();Vector3 previous=from;
                for(int step=1;step<=16;step++){
                    Vector3 candidate=from+direction*(step*.125f);
                    if(!TryStand(candidate,previous.y,out var stand)||Mathf.Abs(stand.y-previous.y)>.35f||!WalkEdge(previous,stand))break;
                    trial.Add(stand);previous=stand;
                }
                if(trial.Count<2)continue;
                float score=trial.Count*.125f+Vector3.Dot(direction,wanted.normalized)*.1f;
                if(score>best){best=score;result.Clear();result.AddRange(trial);}
            }
        }
        static IEnumerator SearchWork(Vector3 from,Vector3 to,List<Vector3> result,bool escape,bool preferLocalExit=false)
        {
            SearchCount++;escaping=escape;
            result.Clear();
            // A recovery route can be geometrically valid but blocked by the live
            // controller. Try short supported, swept steps before repeating A*.
            if(escape&&preferLocalExit){var exit=LocalExit(from,to,result);while(exit.MoveNext())yield return null;if(result.Count>0)yield break;}
            // A clear room/floor need not enter A*. Validate the entire capsule and
            // actual support at tread-sized intervals first. Height changes, stairs,
            // gaps, blocked headroom and escape requests keep the full search below.
            Vector3 direct=to-from;
            if(!escape&&direct.sqrMagnitude<=21*21&&Mathf.Abs(direct.y)<=.25f&&ClearSurface(from,to)&&TryStand(from,from.y,out var supported)&&Mathf.Abs(supported.y-from.y)<=.12f)
            {
                bool continuous=true;Vector3 previous=supported;int steps=Mathf.Max(1,Mathf.CeilToInt(direct.magnitude/.375f));
                for(int i=1;i<=steps;i++){
                    if(i%4==0)yield return null;
                    Vector3 sample=Vector3.Lerp(from,to,i/(float)steps);
                    if(!TryStand(sample,previous.y,out var stand)||Mathf.Abs(stand.y-previous.y)>.08f){continuous=false;break;}
                    previous=stand;if(i%4==0||i==steps)result.Add(stand);
                }
                if(continuous&&Mathf.Abs(previous.y-to.y)<=.12f){DirectPathCount++;yield break;}
                result.Clear();
            }
            // Stair treads are 0.48m deep and the controller can step only 0.35m.
            // Refine inside buildings so an edge cannot skip two risers sideways.
            bool fine=OnBuilding(from);Size=fine?129:65;Plane=Size*Size;Cell=fine?.375f:.75f;
            result.Clear();origin=from;Vector3 delta=to-from;delta.y=0;Vector3 goal=from+Vector3.ClampMagnitude(delta,21);
            // The distant destination may be on another hill. Its altitude must not
            // select a roof above the local waypoint instead of the ground below it.
            float goalHeight=delta.magnitude>21?IslandWorld.Height(goal.x,goal.z)+.1f:to.y;
            int start=Plane+Size/2*Size+Size/2,end=Plane+Mathf.Clamp(Mathf.RoundToInt((goal.z-origin.z)/Cell)+Size/2,0,Size-1)*Size+Mathf.Clamp(Mathf.RoundToInt((goal.x-origin.x)/Cell)+Size/2,0,Size-1);
            System.Array.Fill(costs,float.PositiveInfinity);System.Array.Clear(state,0,state.Length);System.Array.Clear(blocked,0,blocked.Length);System.Array.Clear(sampled,0,sampled.Length);System.Array.Clear(terrainSampled,0,Plane);
            points[start]=from;sampled[start]=1;blocked[start]=1;
            if(!escape)
            {
                int groundEnd=end%Plane;float bestHeight=float.PositiveInfinity;
                for(int layer=0;layer<3;layer++){int n=groundEnd+layer*Plane;if(!Blocked(n)&&Mathf.Abs(Point(n).y-goalHeight)<bestHeight){bestHeight=Mathf.Abs(Point(n).y-goalHeight);end=n;}}
            }
            if(!escape&&Blocked(end)){int ex=end%Size,ez=end%Plane/Size,found=-1;float best=float.PositiveInfinity;
                for(int layer=0;layer<3;layer++)for(int dz=-5;dz<=5;dz++){
                    yield return null;
                    for(int dx=-5;dx<=5;dx++){
                        int x=ex+dx,z=ez+dz;if(x<0||x>=Size||z<0||z>=Size||dx*dx+dz*dz>=best)continue;
                        int n=layer*Plane+z*Size+x;if(Blocked(n))continue;float score=dx*dx+dz*dz+Mathf.Abs(Point(n).y-goalHeight)*2;if(score<best){found=n;best=score;}
                    }
                }
                if(found>=0)end=found;
                else {points[end]=new Vector3(goal.x,goalHeight,goal.z);sampled[end]=1;blocked[end]=2;} // Still search for useful progress toward an unreachable local endpoint.
            }
            searchEnd=end;heapCount=0;costs[start]=0;parents[start]=-1;heuristics[start]=escape?0:H(start,end);Push(start);int nearest=start;float nearestH=H(start,end);
            float escapeScore=float.NegativeInfinity;
            for(int step=0;step<(fine?5200:2600)&&heapCount>0;step++)
            {
                if(step%4==0)yield return null;
                int current=Pop();state[current]=2;float h=H(current,end);
                if(escape)
                {
                    Vector3 offset=Point(current)-from;offset.y=0;float radius=offset.magnitude;
                    float descent=to.y<from.y-1?Mathf.Clamp(from.y-Point(current).y,-4,8)*.8f:0;
                    float score=Mathf.Min(radius,10)-Mathf.Abs(radius-10)*.6f-costs[current]*.04f+Vector3.Dot(offset.normalized,delta.normalized)*.5f+descent;
                    if(radius>3&&score>escapeScore){escapeScore=score;nearest=current;}
                    if(costs[current]>17.25f/Cell)continue;
                }
                else{if(h<nearestH){nearestH=h;nearest=current;}if(current==end){nearest=current;break;}}
                int cx=current%Size,cz=current%Plane/Size,level=current/Plane;
                for(int dz=-2;dz<=2;dz++)for(int dx=-2;dx<=2;dx++)for(int layer=Mathf.Max(0,level-1);layer<=Mathf.Min(2,level+1);layer++)
                {
                    int x=cx+dx,z=cz+dz;if(dx==0&&dz==0||x<0||x>=Size||z<0||z>=Size)continue;
                    bool dropLink=Mathf.Abs(dx)>1||Mathf.Abs(dz)>1;
                    if(dropLink&&dx!=0&&dz!=0&&Mathf.Abs(dx)!=Mathf.Abs(dz))continue;
                    int n=layer*Plane+z*Size+x;if(state[n]==2)continue;
                    float horizontalCost=costs[current]+Mathf.Sqrt(dx*dx+dz*dz);
                    // Vertical penalties are nonnegative. A route already worse in
                    // the horizontal plane cannot improve after sampling its floor.
                    if(horizontalCost>=costs[n])continue;
                    Vector3 a=Point(current),b=Point(n);
                    float rise=b.y-a.y;
                    if(rise>.35f&&surfaces[n] is BoxCollider||rise>.05f&&surfaceUp[n]<.68f)continue;
                    if(dropLink&&(a.y-b.y<=.65f||a.y-b.y>MaxDrop))continue;
                    float drop=a.y-b.y;
                    float cost=horizontalCost+(drop>.65f?4+drop*4:0);
                    // A worse route can never be accepted: reject it before the expensive
                    // floor occupancy and capsule sweeps. Search ordering is unchanged.
                    if(cost>=costs[n]||Blocked(n)||!WalkEdge(a,b))continue;
                    costs[n]=cost;parents[n]=current;
                    if(state[n]==0){heuristics[n]=escape?0:H(n,end);state[n]=1;Push(n);}else Up(heapPositions[n]);
                }
            }
            for(int id=nearest,count=0;id!=start&&id>=0&&count<500;id=parents[id],count++)result.Add(Point(id));result.Reverse();
            if(!escape&&nearest==end&&delta.magnitude<21&&Clear(Point(end),to))result.Add(new Vector3(to.x,Point(end).y,to.z));
            // A rotated furniture gap can be walkable but narrower than the A* lattice.
            // Bootstrap an empty escape route with short, swept radial steps; the actor
            // still walks them through its controller, then returns to ordinary A*.
            if(escape&&result.Count==0){var exit=LocalExit(from,to,result);while(exit.MoveNext())yield return null;}

        }
    }
}
