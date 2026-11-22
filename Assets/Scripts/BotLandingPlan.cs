using System;
using System.Collections.Generic;
using UnityEngine;

namespace Stormfall
{
    public enum LandingStyle { Balanced, Outskirts, HotDrop }

    // Choose distinct resource sites first, then the closest reachable exit on the flight.
    // This is a match-start allocation only; no per-frame scans or extra world objects.
    public static class BotLandingPlan
    {
        public struct Landing {public Vector3 point;public float jumpTime;public LandingStyle style;public int nearbyBuildings;}
        sealed class Site {public Vector3 point;public float jumpTime,flightDistance;public int density,claims;}
        public static List<Landing> Build(IReadOnlyList<LootAnchor> anchors,Vector3 start,Vector3 end,int count,int seed)
        {
            var random=new System.Random(unchecked(seed^0x27AD51));
            var unique=new HashSet<Vector3>();var sites=new List<Site>();
            Vector3 route=end-start;route.y=0;
            foreach(var a in anchors)
            {
                if(!a.groundFloor||!unique.Add(a.entry)||IslandWorld.Height(a.entry.x,a.entry.z)<3)continue;
                Vector3 delta=a.entry-start;delta.y=0;
                float t=Mathf.Clamp(Vector3.Dot(delta,route)/route.sqrMagnitude*AirborneDeployment.FlightDuration,AirborneDeployment.BoardingTime+3,AirborneDeployment.FlightDuration-6);
                Vector3 exit=Vector3.Lerp(start,end,t/AirborneDeployment.FlightDuration);exit.y=a.entry.y;
                float distance=Vector3.Distance(exit,a.entry);
                // Conservative flight envelope, including the canopy's slower final approach.
                float reach=Mathf.Min(850,42*Mathf.Max(0,start.y-a.entry.y-AirborneDeployment.AutoParachuteHeight)/58+30*AirborneDeployment.AutoParachuteHeight/AirborneDeployment.ParachuteDescentSpeed-180);
                if(distance>reach)continue;
                sites.Add(new Site{point=a.entry,jumpTime=t,flightDistance=distance});
            }
            if(sites.Count==0)throw new InvalidOperationException("No reachable dry landing supplies for this flight.");
            foreach(var site in sites)foreach(var entry in unique)
                if(FlatSquared(site.point,entry)<220*220)site.density++;
            var result=new List<Landing>();
            int outskirts=Mathf.RoundToInt(count*.60f),balanced=Mathf.RoundToInt(count*.25f);
            for(int i=0;i<count;i++)
            {
                var style=i<outskirts?LandingStyle.Outskirts:i<outskirts+balanced?LandingStyle.Balanced:LandingStyle.HotDrop;
                Site chosen=null;float best=float.PositiveInfinity;
                foreach(var site in sites)
                {
                    float nearest=float.PositiveInfinity;int nearby=0;
                    foreach(var assigned in result){float distance=Mathf.Sqrt(FlatSquared(site.point,assigned.point));nearest=Mathf.Min(nearest,distance);if(distance<150)nearby++;}
                    float spacing=style==LandingStyle.Outskirts?380:style==LandingStyle.Balanced?220:65;
                    float crowd=Mathf.Clamp01(1-nearest/spacing);
                    float density=site.density*(style==LandingStyle.HotDrop?-10:style==LandingStyle.Outskirts?10:2);
                    float score=site.claims*10000+density+crowd*crowd*1200+nearby*70+site.flightDistance*.025f+(float)random.NextDouble()*35;
                    if(score<best){best=score;chosen=site;}
                }
                chosen.claims++;
                result.Add(new Landing{point=chosen.point,jumpTime=chosen.jumpTime,style=style,nearbyBuildings=chosen.density});
            }
            // Do not tie landing personality or early/late jumps to actor/model ordering.
            for(int i=result.Count-1;i>0;i--){int j=random.Next(i+1);var value=result[i];result[i]=result[j];result[j]=value;}
            return result;
        }
        static float FlatSquared(Vector3 a,Vector3 b){a.y=b.y;return (a-b).sqrMagnitude;}
    }
}
