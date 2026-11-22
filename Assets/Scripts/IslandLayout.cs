using System;
using System.Collections.Generic;
using UnityEngine;

namespace Stormfall
{
    // Authored geographical anchors + terrain-aware routes. Rendering tile coordinates never place settlements.
    public static partial class IslandLayout
    {
        public const int Resolution=1025;
        const float Step=8000f/(Resolution-1);
        public sealed class Road
        {public readonly List<Vector3> points=new List<Vector3>();public float width=8;public int district=-1,from=-1,to=-1;public float length;}
        public struct Plot
        {public Vector3 position;public float yaw;public int style,district;public Quaternion Rotation=>Quaternion.Euler(0,yaw,0);}
        public static Vector2[] Centers={
            new Vector2(-380,-220),new Vector2(-2110,-610),new Vector2(1420,-970),new Vector2(-1830,1560),new Vector2(1440,1910),
            new Vector2(-1570,-2380),new Vector2(-1060,-1140),new Vector2(580,-760),new Vector2(-1100,720),new Vector2(2490,740),
            new Vector2(-2480,780),new Vector2(360,780),new Vector2(-580,2110),new Vector2(1810,740),new Vector2(790,2450),
            new Vector2(-1790,2400),new Vector2(540,1560),new Vector2(-2240,-1510),new Vector2(-390,-1520),new Vector2(890,40),
            new Vector2(-2580,1920),new Vector2(-1040,2800),new Vector2(2150,1670),new Vector2(1810,-1810),new Vector2(430,-1810)};
        static readonly Vector2[] DefaultCenters=(Vector2[])Centers.Clone();
        // Independently authored settlements: desert ring towns around the central basin,
        // rainforest riverbank clusters and scattered highland outposts.
        static readonly Vector2[] DesertCenters={
            new Vector2(-850,-650),new Vector2(1950,-150),new Vector2(-1700,200),new Vector2(-2200,1100),new Vector2(1900,1200),
            new Vector2(-1200,-1700),new Vector2(-2500,-400),new Vector2(300,-1300),new Vector2(-300,1100),new Vector2(2300,-800),
            new Vector2(0,2100),new Vector2(2650,350),new Vector2(-1750,1850),new Vector2(1050,1700),new Vector2(-2300,-1200),
            new Vector2(-650,2350),new Vector2(1500,-1550),new Vector2(1000,-600),new Vector2(-300,-2200),new Vector2(450,2600),
            new Vector2(-2850,300),new Vector2(2000,1900),new Vector2(-1450,-2450),new Vector2(750,-2300),new Vector2(-800,400)};
        static readonly Vector2[] JungleCenters={
            new Vector2(-2000,-700),new Vector2(-1350,100),new Vector2(550,-1550),new Vector2(2350,-1400),new Vector2(-500,1750),
            new Vector2(50,-550),new Vector2(-1800,1450),new Vector2(1100,100),new Vector2(2600,300),new Vector2(-1050,-1800),
            new Vector2(-2500,500),new Vector2(300,900),new Vector2(-1200,2400),new Vector2(1850,-2400),new Vector2(-2200,2200),
            new Vector2(550,2150),new Vector2(1800,-600),new Vector2(-400,-2450),new Vector2(1100,-3100),new Vector2(-2850,-250),
            new Vector2(-800,800),new Vector2(2300,2050),new Vector2(900,2850),new Vector2(2850,-700),new Vector2(-1550,-1100)};
        public static int PlotTarget(int town)=>MapVariant==3?(town%5>0&&town%5<4&&town/5>0&&town/5<4?60:32):MapVariant==1?(town%5==0?76:town%3==0?42:20):MapVariant==2?(town%6==0?44:town%3==0?28:16):TargetPlots[town];
        public static int MapVariant{get;private set;}
        static readonly int[] TargetPlots={64,72,58,48,24,20,32,46,22,18,30,34,54,62,24,38,28,30,24,28,16,24,22,40,20};
        public static List<Road> Roads=new List<Road>();
        public static List<Plot> Plots=new List<Plot>();
        public static Road[] Streets=new Road[25];
        public static Vector3[] Deployments=new Vector3[25],Landmarks=new Vector3[25];
        public static List<Vector3> Parking=new List<Vector3>();
        static float[] heights,roadDistances,routeAltitudes;
        static bool ready,preparing;
        public static int RoadLinks{get;private set;}
        public static float RoadKilometres{get;private set;}
        public static int VariedHeadingBins{get;private set;}
        static float Ellipse(float x,float z,float cx,float cz,float rx,float rz,float angle=0)
        {float a=angle*Mathf.Deg2Rad,dx=x-cx,dz=z-cz,u=dx*Mathf.Cos(a)+dz*Mathf.Sin(a),v=-dx*Mathf.Sin(a)+dz*Mathf.Cos(a);return (Mathf.Sqrt(u*u/(rx*rx)+v*v/(rz*rz))-1)*Mathf.Min(rx,rz);}
        static float SmoothMin(float a,float b,float k){float h=Mathf.Clamp01(.5f+.5f*(b-a)/k);return Mathf.Lerp(b,a,h)-k*h*(1-h);}
        public static void SelectVariant(int variant)
        {
            variant=Mathf.Clamp(variant,0,3);
            if(ready&&MapVariant==variant)return;
            if(ready)layoutCache[MapVariant]=Capture();
            if(layoutCache.TryGetValue(variant,out var cached)){Restore(cached);return;}
            MapVariant=variant;ready=false;preparing=false;heights=null;roadDistances=null;routeAltitudes=null;
            Centers=(Vector2[])(variant==1?DesertCenters:variant==2?JungleCenters:variant==3?CityCenters():DefaultCenters).Clone();
            Roads=new List<Road>();Plots=new List<Plot>();Parking=new List<Vector3>();
            Deployments=new Vector3[25];Landmarks=new Vector3[25];Streets=new Road[25];
        }
        public static float Coast(float x,float z)
        {
            if(MapVariant==3){float edge=Mathf.Max(Mathf.Abs(x)-2500,Mathf.Abs(z)-2500);float harbour=-Ellipse(x,z,2660,-900,410,720);return Mathf.Max(edge,harbour);}
            if(MapVariant==1){float c=Ellipse(x*.96f,z*1.04f,120,-80,3450,3050,8);c=Mathf.Max(c,-Ellipse(x,z,720,170,1100,470,-18));return c+Mathf.PerlinNoise(x*.0023f+9,z*.0023f+4)*95-48;}
            if(MapVariant==2){float c=SmoothMin(Ellipse(x,z,-500,450,3300,2800,-12),Ellipse(x,z,1050,-900,2550,2350,18),340);c=Mathf.Max(c,-Ellipse(x,z,-700,-250,600,330,22));c=Mathf.Max(c,-Ellipse(x,z,1600,1450,460,860,-18));return c+(Mathf.PerlinNoise(x*.003f+41,z*.003f+7)-.5f)*180;}
            x*=.9f;z=z*.9f+100;
            float wx=x+(Mathf.PerlinNoise(x*.00085f+22,z*.00085f+37)-.5f)*380+(Mathf.PerlinNoise(x*.004f+11,z*.004f+77)-.5f)*90,wz=z+(Mathf.PerlinNoise(x*.001f+73,z*.001f+11)-.5f)*350+(Mathf.PerlinNoise(x*.0035f+82,z*.0035f+19)-.5f)*95;
            float mainland=SmoothMin(Ellipse(wx,wz,-650,850,2550,2360,-18),Ellipse(wx,wz,1320,1370,1680,1740,22),270);
            mainland=SmoothMin(mainland,Ellipse(wx,wz,-1500,-1240,1300,1760,-23),230);
            mainland=SmoothMin(mainland,Ellipse(wx,wz,1090,-1300,1570,1190,32),240);
            // Bays carve the western coast, eastern gulf, southern estuary, and northern fjord.
            mainland=Mathf.Max(mainland,-Ellipse(wx,wz,-3190,-130,930,810,-22));
            mainland=Mathf.Max(mainland,-Ellipse(wx,wz,2880,-360,1230,800,-28));
            mainland=Mathf.Max(mainland,-Ellipse(wx,wz,-80,-2800,660,1090,-18));
            mainland=Mathf.Max(mainland,-Ellipse(wx,wz,330,3250,390,790,25));
            mainland=Mathf.Min(mainland,Ellipse(wx,wz,-3200,-2370,260,440,35));
            mainland=Mathf.Min(mainland,Ellipse(wx,wz,3060,2380,300,440,-28));
            mainland=Mathf.Min(mainland,Ellipse(wx,wz,3000,-2180,390,250,22));
            return mainland+(Mathf.PerlinNoise(x*.006f+17,z*.006f+62)-.5f)*55;
        }
        static float Ridge(float x,float z,float cx,float cz,float length,float width,float angle,float height)
        {float a=angle*Mathf.Deg2Rad,dx=x-cx,dz=z-cz,u=dx*Mathf.Cos(a)+dz*Mathf.Sin(a),v=-dx*Mathf.Sin(a)+dz*Mathf.Cos(a);return Mathf.Exp(-u*u/(length*length)-v*v/(width*width))*height;}
        public static float RawHeight(float x,float z)
        {
            float coast=Coast(x,z);if(coast>180)return -35-Mathf.Min(20,coast*.02f);
            if(MapVariant==3){float urbanHeight=18+Mathf.PerlinNoise(x*.0006f+19,z*.0006f+61)*9+Mathf.Max(0,-z-2700)*.035f;return Mathf.Lerp(urbanHeight,-35,Mathf.SmoothStep(0,1,Mathf.InverseLerp(-40,180,coast)));}
            if(MapVariant==1){float dune=Mathf.PerlinNoise(x*.0013f+17,z*.0013f+31);float canyon=Ridge(x,z,720,170,1200,190,-18,-62);float hDesert=4+dune*dune*72+Mathf.PerlinNoise(x*.004f+5,z*.004f+19)*12+canyon;return Mathf.Lerp(hDesert,-35,Mathf.SmoothStep(0,1,Mathf.InverseLerp(-25,180,coast)));}
            if(MapVariant==2){float warpJungle=(Mathf.PerlinNoise(x*.001f+7,z*.001f+19)-.5f)*160;float hJungle=9+Ridge(x+warpJungle,z,-1050,1160,1350,520,-28,260)+Ridge(x,z+warpJungle,1300,-1250,1150,430,32,220)+Mathf.PerlinNoise(x*.0024f+17,z*.0024f+61)*55;float river=Mathf.Abs(Mathf.Sin((x+z*.35f)*.0013f))*220;hJungle-=Mathf.Exp(-river*.004f)*36;return Mathf.Lerp(hJungle,-35,Mathf.SmoothStep(0,1,Mathf.InverseLerp(-25,180,coast)));}
            float warp=(Mathf.PerlinNoise(x*.00085f+41,z*.00085f+7)-.5f)*190;
            float h=12+Ridge(x+warp,z,-1050,1490,1450,510,-35,225)+Ridge(x,z+warp,1350,1700,1050,450,40,310)+Ridge(x+warp,z,-1380,-1430,920,410,60,180);
            float n=Mathf.PerlinNoise(x*.00115f+31,z*.00115f+18);h+=n*n*66+Mathf.PerlinNoise(x*.0032f+5,z*.0032f+76)*11+Mathf.PerlinNoise(x*.012f+52,z*.012f+24)*1.6f;
            h=Mathf.Lerp(4,h,Mathf.SmoothStep(0,1,Mathf.InverseLerp(-20,-190-Mathf.PerlinNoise(x*.001f,z*.001f)*100,coast)));
            return Mathf.Lerp(h,-35,Mathf.SmoothStep(0,1,Mathf.InverseLerp(-25,180,coast)));
        }
        public static float Height(float x,float z)
        {if(!ready&&!preparing)Ensure();return heights==null?RawHeight(x,z):Sample(heights,x,z);}
        public static float RoadDistance(float x,float z)
        {if(!ready&&!preparing)Ensure();return roadDistances==null?10000:Sample(roadDistances,x,z);}
        static float Sample(float[] values,float x,float z)
        {float fx=Mathf.Clamp((x+4000)/Step,0,Resolution-1.001f),fz=Mathf.Clamp((z+4000)/Step,0,Resolution-1.001f);int ix=(int)fx,iz=(int)fz,k=iz*Resolution+ix;return Mathf.Lerp(Mathf.Lerp(values[k],values[k+1],fx-ix),Mathf.Lerp(values[k+Resolution],values[k+Resolution+1],fx-ix),fz-iz);}
        static float Distance(Vector2 p,Vector2 a,Vector2 b){Vector2 d=b-a;return Vector2.Distance(p,a+d*Mathf.Clamp01(Vector2.Dot(p-a,d)/Mathf.Max(.001f,d.sqrMagnitude)));}
        public static float ForestDensity(float x,float z)
        {if(MapVariant==3){float park=Mathf.PerlinNoise(x*.0016f+42,z*.0016f+7);return park>.67f?.45f:.035f;}if(MapVariant==1){float oasis=Mathf.PerlinNoise(x*.0018f+12,z*.0018f+55);return Mathf.SmoothStep(.72f,.9f,oasis)*.18f;}if(MapVariant==2){float n=Mathf.PerlinNoise(x*.0011f+28,z*.0011f+12)*.65f+Mathf.PerlinNoise(x*.004f+9,z*.004f+71)*.35f;return Mathf.Lerp(.62f,.98f,Mathf.SmoothStep(.2f,.7f,n));}float n0=Mathf.PerlinNoise(x*.00125f+8,z*.00125f+42)*.7f+Mathf.PerlinNoise(x*.003f+31,z*.003f+17)*.3f;return Mathf.SmoothStep(0,1,Mathf.InverseLerp(.33f,.64f,n0));}
        public static void Ensure(){foreach(var step in EnsureSteps()){} }
        public static IEnumerable<int> EnsureSteps()
        {
            if(ready||preparing)yield break;preparing=true;Roads.Clear();Plots.Clear();Parking.Clear();RoadLinks=0;RoadKilometres=0;
            heights=new float[Resolution*Resolution];roadDistances=new float[heights.Length];Array.Fill(roadDistances,10000);
            for(int z=0;z<Resolution;z++){for(int x=0;x<Resolution;x++)heights[z*Resolution+x]=RawHeight(-4000+x*Step,-4000+z*Step);if(z%4==0)yield return 0;}
            // Move a preferred settlement only if a bay or steep ridge makes its proposed centre unsuitable.
            for(int i=0;i<Centers.Length;i++){Vector2 preferred=Centers[i],best=preferred;float bestCost=float.PositiveInfinity;
                for(int j=0;j<160;j++){float a=j*2.399963f,r=j==0?0:Mathf.Sqrt(j/159f)*430;Vector2 p=preferred+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*r;float h=RawHeight(p.x,p.y);if(h<10||Coast(p.x,p.y)>-170)continue;
                    float slope=Mathf.Abs(RawHeight(p.x+30,p.y)-RawHeight(p.x-30,p.y))+Mathf.Abs(RawHeight(p.x,p.y+30)-RawHeight(p.x,p.y-30));float cost=r*.12f+slope*3;if(cost<bestCost){bestCost=cost;best=p;}}
                // A central lake can be wider than the normal local relocation radius.
                // Never retain an underwater preferred centre when that local search found nothing.
                if(float.IsPositiveInfinity(bestCost))for(int j=0;j<1024;j++)
                {float a=j*2.399963f,r=Mathf.Sqrt(j/1023f)*1400;Vector2 p=preferred+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*r;float h=RawHeight(p.x,p.y);if(h<10||Coast(p.x,p.y)>-170)continue;
                    float slope=Mathf.Abs(RawHeight(p.x+30,p.y)-RawHeight(p.x-30,p.y))+Mathf.Abs(RawHeight(p.x,p.y+30)-RawHeight(p.x,p.y-30));float cost=r*.12f+slope*3;if(cost<bestCost){bestCost=cost;best=p;}}
                if(float.IsPositiveInfinity(bestCost))throw new InvalidOperationException("No dry settlement site for district "+i);
                Centers[i]=best;yield return 0;}
            foreach(var step in BuildRegionalRoutes())yield return 0;for(int town=0;town<Centers.Length;town++)foreach(var step in PlanSettlement(town))yield return step;
            // A later branch must not cut through a plot placed beside an earlier street.
            for(int index=Plots.Count-1;index>=0;index--){Vector2 q=new Vector2(Plots[index].position.x,Plots[index].position.z);bool overlaps=false;foreach(var road in Roads){for(int j=1;j<road.points.Count;j++){var a=road.points[j-1];var b=road.points[j];if(Distance(q,new Vector2(a.x,a.z),new Vector2(b.x,b.z))<16){overlaps=true;break;}}if(overlaps)break;}if(overlaps)Plots.RemoveAt(index);yield return 0;}
            foreach(var step in FillSmallSettlements())yield return 0;
            // Roads alter only their verges; villages never receive square terrain platforms.
            foreach(var road in Roads)for(int i=0;i<road.points.Count;i++){Vector3 p=road.points[i];float sum=0;int n=0;for(int k=Mathf.Max(0,i-5);k<=Mathf.Min(road.points.Count-1,i+5);k++){sum+=RawHeight(road.points[k].x,road.points[k].z);n++;}road.points[i]=new Vector3(p.x,sum/n,p.z);if(i%32==0)yield return 0;}
            foreach(var road in Roads)for(int i=0;i<road.points.Count;i++){StampRoad(road.points[i],road.width);if(i%32==0)yield return 0;}
            // Compact rounded pads below individual houses leave the intervening slopes intact.
            for(int i=0;i<Plots.Count;i++){var plot=Plots[i];plot.position.y=Sample(heights,plot.position.x,plot.position.z);Plots[i]=plot;StampPad(plot.position,14,24);if(i%16==0)yield return 0;}
            for(int i=0;i<Plots.Count;i++){var p=Plots[i];p.position.y=Sample(heights,p.position.x,p.position.z);Plots[i]=p;}
            foreach(var road in Roads){for(int i=0;i<road.points.Count;i++){var p=road.points[i];p.y=Sample(heights,p.x,p.z)+.12f;road.points[i]=p;if(i>0)road.length+=Vector3.Distance(p,road.points[i-1]);}RoadKilometres+=road.length*.001f;}
            for(int i=0;i<Centers.Length;i++){var road=Streets[i];for(int j=0;j<road.points.Count;j++){var q=road.points[j];q.y=Sample(heights,q.x,q.z)+.12f;road.points[j]=q;}Vector3 p=road.points[road.points.Count/2];Deployments[i]=p+Vector3.up*.2f;
                for(int side=-1;side<=1;side+=2){Vector3 a=road.points[road.points.Count/2+side*3],dir=(road.points[road.points.Count/2+side*3+1]-a).normalized;Vector3 car=a+Vector3.Cross(Vector3.up,dir)*side*(road.width*.5f+2.2f);car.y=Sample(heights,car.x,car.z)+.25f;Parking.Add(car);}
                Vector3 landmark=new Vector3(Centers[i].x+180,0,Centers[i].y+90);if(RawHeight(landmark.x,landmark.z)<4)landmark=new Vector3(Centers[i].x-170,0,Centers[i].y-120);landmark.y=Sample(heights,landmark.x,landmark.z);Landmarks[i]=landmark;}
            bool[] bins=new bool[12];foreach(var plot in Plots)bins[(int)Mathf.Repeat(plot.yaw/30,12)]=true;VariedHeadingBins=0;foreach(bool b in bins)if(b)VariedHeadingBins++;
            preparing=false;ready=true;layoutCache[MapVariant]=Capture();
        }
        static void StampPad(Vector3 p,float inside,float outside)
        {int x0=Mathf.Max(0,(int)((p.x-outside+4000)/Step)),x1=Mathf.Min(Resolution-1,(int)((p.x+outside+4000)/Step)),z0=Mathf.Max(0,(int)((p.z-outside+4000)/Step)),z1=Mathf.Min(Resolution-1,(int)((p.z+outside+4000)/Step));
            for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++){float d=Vector2.Distance(new Vector2(-4000+x*Step,-4000+z*Step),new Vector2(p.x,p.z));float blend=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(inside,outside,d));int id=z*Resolution+x;heights[id]=Mathf.Lerp(heights[id],p.y,blend);}}
        static void StampRoad(Vector3 p,float width)
        {float radius=28;int x0=Mathf.Max(0,(int)((p.x-radius+4000)/Step)),x1=Mathf.Min(Resolution-1,(int)((p.x+radius+4000)/Step)),z0=Mathf.Max(0,(int)((p.z-radius+4000)/Step)),z1=Mathf.Min(Resolution-1,(int)((p.z+radius+4000)/Step));
            for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++){float d=Vector2.Distance(new Vector2(-4000+x*Step,-4000+z*Step),new Vector2(p.x,p.z));int id=z*Resolution+x;roadDistances[id]=Mathf.Min(roadDistances[id],d);float blend=(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(width*.6f,24,d)))*.45f;heights[id]=Mathf.Lerp(heights[id],p.y,blend);}}
        static IEnumerable<int> BuildRegionalRoutes()
        {
            if(MapVariant==3){foreach(var step in CityRoutes())yield return step;yield break;}
            var connected=new bool[25];connected[0]=true;var links=new HashSet<int>();
            for(int count=1;count<25;count++){float nearest=float.PositiveInfinity;int a=0,b=0;for(int i=0;i<25;i++)if(connected[i])for(int j=0;j<25;j++)if(!connected[j]){float d=(Centers[i]-Centers[j]).sqrMagnitude;if(d<nearest){nearest=d;a=i;b=j;}}connected[b]=true;foreach(var step in AddLink(a,b,links))yield return step;}
            for(int i=0;i<25;i+=2){float nearest=float.PositiveInfinity;int other=-1;for(int j=0;j<25;j++){int key=Mathf.Min(i,j)*25+Mathf.Max(i,j);float d=(Centers[i]-Centers[j]).sqrMagnitude;if(i!=j&&!links.Contains(key)&&d<nearest&&d<1800*1800){nearest=d;other=j;}}if(other>=0)foreach(var step in AddLink(i,other,links))yield return step;}
        }
        static IEnumerable<int> AddLink(int a,int b,HashSet<int> links)
        {int key=Mathf.Min(a,b)*25+Mathf.Max(a,b);if(!links.Add(key))yield break;var coarse=new List<Vector2>();foreach(var step in RouteSteps(Centers[a],Centers[b],coarse))yield return step;var road=SmoothRoad(coarse,9.5f);road.from=a;road.to=b;Roads.Add(road);RoadLinks++;yield return 0;}
        public static List<Vector2> Route(Vector2 from,Vector2 to)
        {var result=new List<Vector2>();foreach(var step in RouteSteps(from,to,result)){}return result;}
        static IEnumerable<int> RouteSteps(Vector2 from,Vector2 to,List<Vector2> result)
        {
            const int n=81;const float step=100;int Index(Vector2 p)=>Mathf.Clamp(Mathf.RoundToInt((p.y+4000)/step),0,n-1)*n+Mathf.Clamp(Mathf.RoundToInt((p.x+4000)/step),0,n-1);
            Vector2 Point(int id)=>new Vector2(id%n*step-4000,id/n*step-4000);int start=Index(from),end=Index(to);float[] cost=new float[n*n];int[] parent=new int[n*n];bool[] closed=new bool[n*n];Array.Fill(cost,float.PositiveInfinity);
            if(routeAltitudes==null){routeAltitudes=new float[n*n];for(int i=0;i<routeAltitudes.Length;i++){routeAltitudes[i]=RawHeight(Point(i).x,Point(i).y);if(i%128==0)yield return 0;}}float[] alt=routeAltitudes;
            var open=new List<int>{start};cost[start]=0;parent[start]=-1;bool found=false;
            for(int iteration=0;iteration<6000&&open.Count>0;iteration++){if(iteration%32==0)yield return 0;int bi=0;float best=float.PositiveInfinity;for(int i=0;i<open.Count;i++){int id=open[i];float f=cost[id]+Vector2.Distance(Point(id),to);if(f<best){best=f;bi=i;}}int current=open[bi];open.RemoveAt(bi);if(closed[current])continue;closed[current]=true;if(current==end){found=true;break;}
                int x=current%n,z=current/n;for(int dz=-1;dz<=1;dz++)for(int dx=-1;dx<=1;dx++){if(dx==0&&dz==0||x+dx<0||x+dx>=n||z+dz<0||z+dz>=n)continue;int next=current+dz*n+dx;if(closed[next]||alt[next]<3||alt[current+dx]<1||alt[current+dz*n]<1)continue;float length=dx==0||dz==0?100:141.42f,grade=Mathf.Abs(alt[next]-alt[current])/length;float c=cost[current]+length*(1+grade*5+Mathf.Max(0,grade-.17f)*35)+alt[next]*.018f;if(c<cost[next]){cost[next]=c;parent[next]=current;open.Add(next);}}}
            if(found){for(int id=end,s=0;id!=start&&id>=0&&s<500;id=parent[id],s++)result.Add(Point(id));result.Reverse();}while(result.Count>0&&Vector2.Distance(result[0],from)<105)result.RemoveAt(0);while(result.Count>0&&Vector2.Distance(result[result.Count-1],to)<105)result.RemoveAt(result.Count-1);result.Insert(0,from);result.Add(to);
            // Remove grid stair steps only where the shortcut has safe water clearance and grade.
            for(int a=0;a<result.Count-2;a++){yield return 0;int furthest=a+1;for(int b=a+2;b<result.Count;b++){float length=Vector2.Distance(result[a],result[b]);if(length>700)break;bool safe=true;float previous=RawHeight(result[a].x,result[a].y);int samples=Mathf.CeilToInt(length/12);for(int k=1;k<=samples;k++){Vector2 q=Vector2.Lerp(result[a],result[b],k/(float)samples);float h=RawHeight(q.x,q.y);if(h<5||Mathf.Abs(h-previous)/(length/samples)>.27f){safe=false;break;}previous=h;}if(safe)furthest=b;}if(furthest>a+1)result.RemoveRange(a+1,furthest-a-1);}
            // Simplify collinear stair steps before smoothing; curves then follow the terrain corridor.
            for(int i=result.Count-2;i>0;i--){Vector2 a=(result[i]-result[i-1]).normalized,b=(result[i+1]-result[i]).normalized;if(Vector2.Dot(a,b)>.995f)result.RemoveAt(i);}
            yield return 0;
        }
        static Road SmoothRoad(List<Vector2> controls,float width)
        {
            var road=new Road{width=width};for(int i=0;i<controls.Count-1;i++){Vector2 p0=controls[Mathf.Max(0,i-1)],p1=controls[i],p2=controls[i+1],p3=controls[Mathf.Min(controls.Count-1,i+2)];int samples=Mathf.Max(2,Mathf.CeilToInt(Vector2.Distance(p1,p2)/7));
                for(int j=0;j<samples;j++){float t=j/(float)samples;Vector2 p=.5f*((2*p1)+(-p0+p2)*t+(2*p0-5*p1+4*p2-p3)*t*t+(-p0+3*p1-3*p2+p3)*t*t*t);
                    if(RawHeight(p.x,p.y)<3)p=Vector2.Lerp(p1,p2,t);road.points.Add(new Vector3(p.x,RawHeight(p.x,p.y),p.y));}}
            Vector2 last=controls[controls.Count-1];road.points.Add(new Vector3(last.x,RawHeight(last.x,last.y),last.y));return road;
        }
        static IEnumerable<int> FillSmallSettlements()
        {
            for(int town=0;town<25;town++){int count=Plots.FindAll(p=>p.district==town).Count;if(count>=12)continue;var random=new System.Random(81021+town+MapVariant*751);
                for(int attempt=0;attempt<2400&&count<12;attempt++){if(attempt%16==0)yield return 0;float a=(float)random.NextDouble()*Mathf.PI*2,r=45+Mathf.Sqrt((float)random.NextDouble())*380;Vector2 q=Centers[town]+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*r;float h=RawHeight(q.x,q.y);if(h<8||Coast(q.x,q.y)>-85)continue;
                    if(Mathf.Abs(RawHeight(q.x+14,q.y)-RawHeight(q.x-14,q.y))+Mathf.Abs(RawHeight(q.x,q.y+14)-RawHeight(q.x,q.y-14))>13)continue;
                    bool clear=true;foreach(var plot in Plots)if((new Vector2(plot.position.x,plot.position.z)-q).sqrMagnitude<36*36){clear=false;break;}if(!clear)continue;
                    float distance=9999;Vector2 closest=q;foreach(var road in Roads)for(int j=0;j<road.points.Count;j+=2){Vector2 point=new Vector2(road.points[j].x,road.points[j].z);float d=Vector2.Distance(point,q);if(d<distance){distance=d;closest=point;}}
                    if(distance<21||distance>65)continue;Vector2 facing=q-closest;Plots.Add(new Plot{position=new Vector3(q.x,h,q.y),yaw=Mathf.Atan2(facing.x,facing.y)*Mathf.Rad2Deg,style=attempt%3==0?1:0,district=town});count++;}
            }
        }
        static IEnumerable<int> PlanSettlement(int town)
        {
            if(MapVariant==3){foreach(var step in PlanCityBlocks(town))yield return step;yield break;}
            var random=new System.Random(18071+town*109);int target=PlotTarget(town),count=0;
            // The settlement's main street is part of an existing regional road, not an overlapping cross.
            Road source=null;foreach(var road in Roads)if(road.district<0&&(road.from==town||road.to==town)&&(source==null||road.points.Count>source.points.Count))source=road;
            var main=new Road{district=town,width=source.width};float walked=0;bool reverse=source.to==town;
            for(int i=0;i<source.points.Count;i++){int id=reverse?source.points.Count-1-i:i;Vector3 q=source.points[id];if(i>0)walked+=Vector3.Distance(main.points[main.points.Count-1],q);main.points.Add(q);if(walked>350+target*5)break;}
            Streets[town]=main;
            var local=new List<Road>{main};int branches=target>45?3:target>28?2:1;
            for(int branch=0;branch<branches;branch++){yield return 0;
                int index=Mathf.Clamp(Mathf.RoundToInt(main.points.Count*(.22f+branch*.25f)),2,main.points.Count-3);Vector3 p=main.points[index],d=(main.points[index+2]-main.points[index-2]).normalized;Vector2 tangent=new Vector2(d.x,d.z),side=new Vector2(d.z,-d.x)*(branch%2==0?1:-1);Vector2 anchor=new Vector2(p.x,p.z);
                float length=145+target*2+(float)random.NextDouble()*65;var controls=new List<Vector2>{anchor};
                for(int j=1;j<=5;j++){float t=j/5f;Vector2 q=anchor+side*length*t+tangent*(Mathf.Sin(t*2.8f+branch)*50*t+t*t*65);if(RawHeight(q.x,q.y)<9)break;controls.Add(q);}
                if(controls.Count<3)continue;var street=SmoothRoad(controls,5.4f);street.district=town;Roads.Add(street);local.Add(street);
            }
            foreach(var street in local){float spacing=0,nextSpacing=(MapVariant==1?34:MapVariant==2?46:30)+random.Next(13);for(int i=4;i<street.points.Count-4&&count<target;i++){
                spacing+=Vector3.Distance(street.points[i],street.points[i-1]);if(spacing<nextSpacing)continue;spacing=0;nextSpacing=(MapVariant==1?34:MapVariant==2?46:30)+random.Next(13);Vector3 point=street.points[i],dir=(street.points[i+1]-street.points[i-1]).normalized;Vector2 right=new Vector2(dir.z,-dir.x);
                for(int sign=-1;sign<=1;sign+=2){yield return 0;if(random.NextDouble()<.12)continue;Vector2 q=new Vector2(point.x,point.z)+right*sign*(21+(float)random.NextDouble()*12);float h=RawHeight(q.x,q.y);if(h<8||Coast(q.x,q.y)>-70)continue;
                    if(Mathf.Abs(RawHeight(q.x+14,q.y)-RawHeight(q.x-14,q.y))+Mathf.Abs(RawHeight(q.x,q.y+14)-RawHeight(q.x,q.y-14))>10)continue;
                    bool clear=true;foreach(var plot in Plots)if((new Vector2(plot.position.x,plot.position.z)-q).sqrMagnitude<34*34){clear=false;break;}if(!clear)continue;
                    foreach(var road in Roads){for(int j=1;j<road.points.Count;j++){var a=road.points[j-1];var b=road.points[j];if(Distance(q,new Vector2(a.x,a.z),new Vector2(b.x,b.z))<17){clear=false;break;}}if(!clear)break;}if(!clear)continue;
                    float yaw=Mathf.Atan2(right.x*sign,right.y*sign)*Mathf.Rad2Deg+(float)random.NextDouble()*10-5;int style=target>45?random.Next(6):random.NextDouble()<.6?0:random.Next(1,5);
                    Plots.Add(new Plot{position=new Vector3(q.x,h,q.y),yaw=yaw,style=style,district=town});count++;if(count>=target)break;}
            }}
        }
    }
}
