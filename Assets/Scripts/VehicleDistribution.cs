using System;
using System.Collections.Generic;
using UnityEngine;

namespace Stormfall
{
    // Seeded roadside parking, selected for coverage rather than a fixed pair per town.
    public static class VehicleDistribution
    {
        public struct Site {public Vector3 position;public Quaternion rotation;}
        static IslandWorld cachedWorld;static readonly List<Site> candidates=new List<Site>();
        static readonly List<Vector3> roadSamples=new List<Vector3>();
        public static IReadOnlyList<Site> Candidates=>candidates;
        public static IReadOnlyList<Vector3> RoadSamples=>roadSamples;
        public static float Horizontal(Vector3 a,Vector3 b)=>new Vector2(a.x-b.x,a.z-b.z).magnitude;
        public static bool LandConnection(Vector3 a,Vector3 b)
        {
            if(IslandWorld.Height(a.x,a.z)<1||IslandWorld.Height(b.x,b.z)<1)return false;
            int steps=Mathf.Max(1,Mathf.CeilToInt(Horizontal(a,b)/20));
            for(int i=1;i<steps;i++){Vector3 p=Vector3.Lerp(a,b,i/(float)steps);if(IslandWorld.Height(p.x,p.z)<1)return false;}return true;
        }
        public static float Nearest(Vector3 point,IReadOnlyList<Site> sites,bool land=true)
        {float best=float.PositiveInfinity;foreach(var site in sites){float distance=Horizontal(point,site.position);if(distance<best&&(!land||LandConnection(point,site.position)))best=distance;}return best;}
        static void Shuffle<T>(List<T> values,System.Random random)
        {for(int i=values.Count-1;i>0;i--){int j=random.Next(i+1);var temp=values[i];values[i]=values[j];values[j]=temp;}}
        static bool Clear(IslandWorld world,Vector3 p,float margin)
            =>IslandWorld.Height(p.x,p.z)>3&&IslandWorld.RoadDistance(p.x,p.z)<14&&!world.Blocked(p,margin);
        static bool Safe(IslandWorld world,Vector3 position,Vector3 forward)
        {
            Vector3 right=Vector3.Cross(Vector3.up,forward);float ground=IslandWorld.Height(position.x,position.z);
            // Entire footprint and both exits must be dry, clear and reasonably level.
            foreach(float x in new[]{-2.9f,0,2.9f})foreach(float z in new[]{-2.4f,0,2.4f})
            {Vector3 q=position+right*x+forward*z;if(!Clear(world,q,1)||Mathf.Abs(IslandWorld.Height(q.x,q.z)-ground)>.85f)return false;}
            // A car must be able to leave its parking place, not merely fit at the initial point.
            float previous=IslandWorld.Height(position.x-forward.x*4,position.z-forward.z*4);
            for(int i=-1;i<=7;i++)
            {Vector3 q=position+forward*(i*4);float h=IslandWorld.Height(q.x,q.z);if(!Clear(world,q,2.3f)||Mathf.Abs(h-previous)>1.2f)return false;previous=h;}
            return true;
        }
        public static void Prepare(IslandWorld world)
        {
            if(cachedWorld==world&&candidates.Count>0)return;cachedWorld=world;candidates.Clear();roadSamples.Clear();
            foreach(var road in IslandLayout.Roads)
            {
                float candidateClock=45,sampleClock=80;
                for(int i=1;i<road.points.Count-1;i++)
                {
                    Vector3 point=road.points[i],direction=road.points[i+1]-road.points[i-1];direction.y=0;if(direction.sqrMagnitude<.01f)continue;direction.Normalize();
                    float length=Horizontal(point,road.points[i-1]);candidateClock+=length;sampleClock+=length;
                    if(sampleClock>=80){sampleClock=0;roadSamples.Add(point);}
                    if(candidateClock<45)continue;candidateClock=0;
                    for(int side=-1;side<=1;side+=2)
                    {
                        Vector3 p=point+Vector3.Cross(Vector3.up,direction)*side*(road.width*.5f+1.7f),forward=direction*side;
                        if(!Safe(world,p,forward))continue;
                        p.y=IslandWorld.Height(p.x,p.z)+.09f;
                        // Terrain collision triangles are authoritative, including their interpolated height.
                        if(Physics.Raycast(p+Vector3.up*8,Vector3.down,out var hit,12,~0,QueryTriggerInteraction.Ignore)&&hit.collider is MeshCollider)p.y=hit.point.y+.09f;
                        candidates.Add(new Site{position=p,rotation=Quaternion.LookRotation(forward)});
                    }
                }
            }
            if(candidates.Count<50)throw new InvalidOperationException("Insufficient safe roadside vehicle sites: "+candidates.Count);
        }
        public static List<Site> Build(IslandWorld world,int seed)
        {
            Prepare(world);var random=new System.Random(unchecked(seed^0x72B31));var available=new List<Site>(candidates);Shuffle(available,random);var result=new List<Site>();
            void Cover(Vector3 point,float radius,bool optional=false)
            {
                if(Nearest(point,result)<=radius)return;
                int best=-1;float cost=float.PositiveInfinity;
                for(int i=0;i<available.Count;i++)
                {
                    float distance=Horizontal(point,available[i].position);if(distance>=cost||Nearest(available[i].position,result,false)<110||!LandConnection(point,available[i].position))continue;
                    cost=distance;best=i;
                }
                if(best<0||optional&&cost>radius)return;
                // Randomize among comparably accessible sites, keeping coverage within the requested radius.
                var choices=new List<int>();float limit=Mathf.Min(radius,cost+65);
                for(int i=0;i<available.Count;i++)if(Horizontal(point,available[i].position)<=limit&&Nearest(available[i].position,result,false)>=110&&LandConnection(point,available[i].position))choices.Add(i);
                if(choices.Count>0)best=choices[random.Next(choices.Count)];result.Add(available[best]);available.RemoveAt(best);
            }
            var towns=new List<Vector3>(IslandLayout.Deployments);Shuffle(towns,random);foreach(var town in towns)Cover(town,220);
            var houses=new List<Vector3>();foreach(var plot in IslandLayout.Plots)houses.Add(plot.position);Shuffle(houses,random);foreach(var house in houses)Cover(house,250);
            var roads=new List<Vector3>(roadSamples);Shuffle(roads,random);foreach(var road in roads)Cover(road,280);
            // Add edge-of-network coverage for sparse mainland landings where a safe road site exists.
            var land=new List<Vector3>();for(int z=-3750;z<=3750;z+=250)for(int x=-3750;x<=3750;x+=250){Vector3 p=IslandWorld.Ground(x,z);if(p.y>3)land.Add(p);}Shuffle(land,random);foreach(var point in land)Cover(point,700,true);
            return result;
        }
    }
}
