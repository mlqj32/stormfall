using System.Collections.Generic;
using UnityEngine;

namespace Stormfall
{
    public partial class BotAgent
    {
        public RoverVehicle vehicle;
        RoverVehicle boardingVehicle;
        float nextVehicleSearch,boardingDeadline,driveStall,reverseUntil,driveBest,driveProgressAt;
        Vector3 driveDestination,drivePrevious;
        readonly List<Vector3> drivePath=new List<Vector3>();int driveIndex,reverseCount;
        public int VehicleTrips {get;private set;}
        public float DrivenMetres {get;private set;}
        public int VehicleRecoveries {get;private set;}
        public bool Driving=>vehicle;
        public bool BeginVehicleTrip(RoverVehicle car,Vector3 goal)
        {
            if(!car||!car.Available||water.swimming||dead||StormGame.I.IsArena)return false;
            var route=VehicleRoadRoute.Build(car.transform.position,goal);
            if(route.Count<2)return false;
            if(!car.EnterBot(this))return false;
            boardingVehicle=null;drivePath.Clear();drivePath.AddRange(route);driveIndex=0;driveDestination=goal;
            drivePrevious=car.transform.position;driveStall=0;reverseCount=0;reverseUntil=0;driveBest=float.PositiveInfinity;driveProgressAt=Time.time;
            CancelItemAction();Navigator.CancelSearch(this);target=null;VehicleTrips++;return true;
        }
        void ConsiderVehicle()
        {
            if(StormGame.I.IsArena||vehicle||target||ItemBusy||water.swimming||Time.time-lastHitTime<5){ReleaseBoarding();return;}
            if(boardingVehicle){if(!boardingVehicle.Available||Time.time>boardingDeadline){ReleaseBoarding();nextVehicleSearch=Time.time+12;}return;}
            if(Time.time<nextVehicleSearch)return;nextVehicleSearch=Time.time+4;
            if(Intent!=BotIntent.Rotate&&Intent!=BotIntent.Scavenge)return;
            if(FlatDistance(transform.position,destination)<350||Mathf.Abs(transform.position.y-IslandWorld.Height(transform.position.x,transform.position.z))>2)return;
            float best=125;
            foreach(var car in RoverVehicle.All){if(!car.Available||car.fuel<5||car.health<100||car.claim&&car.claim!=this)continue;float d=FlatDistance(car.transform.position,transform.position);if(d<best&&Mathf.Abs(car.transform.position.y-transform.position.y)<30){best=d;boardingVehicle=car;}}
            if(boardingVehicle){boardingVehicle.claim=this;boardingDeadline=Time.time+35;}
        }
        void ReleaseBoarding(){if(boardingVehicle&&boardingVehicle.claim==this)boardingVehicle.claim=null;boardingVehicle=null;}
        Vector3 BoardingMove()
        {
            if(FlatDistance(transform.position,boardingVehicle.transform.position)<4.6f){var car=boardingVehicle;if(BeginVehicleTrip(car,destination))return Vector3.zero;ReleaseBoarding();nextVehicleSearch=Time.time+20;return Vector3.zero;}
            Vector3 entry=boardingVehicle.transform.position-boardingVehicle.transform.right*2.5f;
            return MoveTo(entry);
        }
        bool TickDriving(float dt)
        {
            if(!vehicle)return false;var car=vehicle;
            Vector3 before=car.transform.position;float moved=FlatDistance(before,drivePrevious);DrivenMetres+=moved;Travelled+=moved;drivePrevious=before;
            NavigationGoal=driveDestination;WantsMovement=true;MotionBlockedSeconds=0;previous=transform.position;
            while(driveIndex<drivePath.Count&&FlatDistance(before,drivePath[driveIndex])<9) {driveIndex++;driveBest=float.PositiveInfinity;driveProgressAt=Time.time;}
            float distance=driveIndex<drivePath.Count?FlatDistance(before,drivePath[driveIndex]):0;
            if(distance<driveBest-2){driveBest=distance;driveProgressAt=Time.time;}
            bool threatened=DrivingThreat(car,out var drivingThreat);
            bool stop=driveIndex>=drivePath.Count||FlatDistance(before,driveDestination)<38||car.fuel<.5f||car.health<90||reverseCount>=3||Time.time-driveProgressAt>24;
            // Only observed close danger causes dismounting; no global enemy tracking.
            if(lastAttacker&&Time.time-lastHitTime<2&&FlatDistance(before,lastAttackerPosition)<65)stop=true;
            if(threatened&&car.health<150)stop=true;
            if(stop){car.Drive(0,0,false,dt);if(Mathf.Abs(car.speed)<2){if(car.ExitBot()){nextVehicleSearch=Time.time+35;ClearPath();ResetProgress();history.Clear();think=0;WantsMovement=false;return false;}car.Drive(-.3f,.7f,false,dt);}return true;}
            Vector3 direction=drivePath[driveIndex]-before;direction.y=0;float angle=Vector3.SignedAngle(car.transform.forward,direction,Vector3.up);
            float steer=Mathf.Clamp(angle/32,-1,1);float range=Mathf.Clamp(Mathf.Abs(car.speed)*1.1f+5,7,30);
            bool blocked=!car.ClearAhead(car.transform.forward,range);
            if(blocked){bool left=car.ClearAhead(Quaternion.Euler(0,-30,0)*car.transform.forward,9),right=car.ClearAhead(Quaternion.Euler(0,30,0)*car.transform.forward,9);if(left!=right)steer=left?-1:1;}
            if(threatened&&!blocked)steer=EvasiveSteering(car,drivingThreat,steer);
            if(moved<dt*.5f)driveStall+=dt;else driveStall=Mathf.Max(0,driveStall-dt*2);
            if((driveStall>2.2f||Mathf.Abs(angle)>125&&Mathf.Abs(car.speed)<2)&&Time.time>=reverseUntil){reverseUntil=Time.time+2.2f;driveStall=0;reverseCount++;VehicleRecoveries++;}
            if(Time.time<reverseUntil){car.Drive(car.ClearAhead(-car.transform.forward,5)?-.55f:0,-Mathf.Sign(angle==0?1:angle),false,dt);}
            else{
                float desired=blocked?3:Mathf.Abs(angle)>55?7:Mathf.Abs(angle)>25?12:23;
                // Brake on steep terrain and near the end of the route.
                if(driveIndex>=drivePath.Count-2)desired=Mathf.Min(desired,12);
                else if(threatened&&!blocked)desired=30;
                car.Drive(car.speed>desired+1?0:desired/(threatened?40:29),steer,threatened,dt);
            }
            car.PoseOccupant(this);
            velocity=car.transform.forward*car.speed;Animate(0);return true;
        }
    }
    public static class VehicleRoadRoute
    {
        static float Flat(Vector3 a,Vector3 b){a.y=b.y;return Vector3.Distance(a,b);}
        static IslandLayout.Road Nearest(Vector3 p,out int index)
        {IslandLayout.Road chosen=null;index=0;float best=float.MaxValue;foreach(var road in IslandLayout.Roads)if(road.from>=0)for(int i=0;i<road.points.Count;i++){float d=Flat(p,road.points[i]);if(d<best){best=d;chosen=road;index=i;}}return chosen;}
        static float Length(IslandLayout.Road r,int a,int b){float d=0;for(int i=Mathf.Min(a,b)+1;i<=Mathf.Max(a,b);i++)d+=Vector3.Distance(r.points[i-1],r.points[i]);return d;}
        static void Append(List<Vector3> result,IslandLayout.Road r,int a,int b)
        {int step=a<=b?1:-1;for(int i=a;;i+=step){if(result.Count==0||Flat(result[result.Count-1],r.points[i])>=10||i==b)result.Add(r.points[i]);if(i==b)break;}}
        public static List<Vector3> Build(Vector3 from,Vector3 to)
        {
            var result=new List<Vector3>();var start=Nearest(from,out int si);var end=Nearest(to,out int ei);if(start==null||end==null||Flat(from,start.points[si])>160)return result;
            if(start==end){Append(result,start,si,ei);return result;}
            float best=float.MaxValue;List<Vector3> bestPath=null;
            for(int s=0;s<2;s++)for(int e=0;e<2;e++){
                int a=s==0?start.from:start.to,b=e==0?end.from:end.to;
                float[] cost=new float[25];bool[] closed=new bool[25];var parent=new IslandLayout.Road[25];for(int i=0;i<25;i++)cost[i]=float.MaxValue;cost[a]=0;
                for(int n=0;n<25;n++){int current=-1;float lowest=float.MaxValue;for(int i=0;i<25;i++)if(!closed[i]&&cost[i]<lowest){lowest=cost[i];current=i;}if(current<0||current==b)break;closed[current]=true;
                    foreach(var road in IslandLayout.Roads){if(road.from<0)continue;int next=road.from==current?road.to:road.to==current?road.from:-1;if(next<0)continue;float c=cost[current]+road.length;if(c<cost[next]){cost[next]=c;parent[next]=road;}}}
                float total=cost[b]+Length(start,si,s==0?0:start.points.Count-1)+Length(end,ei,e==0?0:end.points.Count-1);if(total>=best)continue;
                var chain=new List<IslandLayout.Road>();int node=b;for(int n=0;node!=a&&n<25;n++){var road=parent[node];if(road==null)break;chain.Add(road);node=road.from==node?road.to:road.from;}if(node!=a)continue;chain.Reverse();
                var route=new List<Vector3>();Append(route,start,si,s==0?0:start.points.Count-1);node=a;
                foreach(var road in chain){bool forward=road.from==node;Append(route,road,forward?0:road.points.Count-1,forward?road.points.Count-1:0);node=forward?road.to:road.from;}
                Append(route,end,e==0?0:end.points.Count-1,ei);best=total;bestPath=route;
            }
            return bestPath??result;
        }
    }
}
