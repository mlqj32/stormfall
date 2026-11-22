using System;
using UnityEngine;

namespace Stormfall
{
    // Choose the eventual land destination first, then nest every circle around
    // it. Independent RNG prevents combat, particles or loot from steering zones.
    public sealed class SafetyZonePlan
    {
        public readonly int seed,map;
        public readonly Vector2[] centers=new Vector2[Rules.Radii.Length];
        public Vector2 FinalCenter=>centers[centers.Length-1];
        SafetyZonePlan(int matchSeed,int mapIndex){seed=matchSeed;map=mapIndex;}
        static Vector2 Disk(System.Random random,float radius)
        {
            float angle=(float)random.NextDouble()*Mathf.PI*2;
            float distance=Mathf.Sqrt((float)random.NextDouble())*radius;
            return new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*distance;
        }
        public static SafetyZonePlan Build(int seed,int map,Func<Vector2,bool> validLand)
        {
            var plan=new SafetyZonePlan(seed,map);var random=new System.Random(unchecked(seed^((map+1)*73856093)));
            Vector2 goal=Vector2.zero;
            for(int attempt=0;attempt<1024;attempt++)
            {
                Vector2 candidate=Disk(random,Rules.Radii[0]-80);
                if(validLand(candidate)){goal=candidate;break;}
            }
            for(int i=1;i<plan.centers.Length;i++)
            {
                Vector2 previous=plan.centers[i-1];float radius=Rules.Radii[i],priorRadius=Rules.Radii[i-1];
                if(radius<=0){plan.centers[i]=goal;continue;}
                Vector2 basis=Vector2.Lerp(goal,previous,radius/priorRadius),next=basis;
                float movement=priorRadius-radius;
                for(int attempt=0;attempt<128;attempt++)
                {
                    Vector2 candidate=basis+Disk(random,movement*.7f);
                    if(Vector2.Distance(candidate,previous)>movement-.01f||Vector2.Distance(candidate,goal)>radius-.01f)continue;
                    if(validLand(candidate)){next=candidate;break;}
                }
                plan.centers[i]=next;
            }
            return plan;
        }
    }
}
