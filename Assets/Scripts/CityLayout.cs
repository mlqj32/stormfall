using System.Collections.Generic;
using UnityEngine;

namespace Stormfall
{
    public static partial class IslandLayout
    {
        static Vector2[] CityCenters()
        {
            var centers=new Vector2[25];
            for(int z=0;z<5;z++)for(int x=0;x<5;x++)centers[z*5+x]=new Vector2((x-2)*900,(z-2)*900);
            return centers;
        }
        static IEnumerable<int> CityRoutes()
        {
            // Orthogonal arterial grid, unlike the curved village roads of the other biomes.
            for(int z=0;z<5;z++)for(int x=0;x<5;x++)
            {
                int id=z*5+x;
                if(x<4){CityLink(id,id+1);yield return 0;}
                if(z<4){CityLink(id,id+5);yield return 0;}
            }
        }
        static void CityLink(int a,int b)
        {
            var road=SmoothRoad(new List<Vector2>{Centers[a],Centers[b]},18);
            road.from=a;road.to=b;Roads.Add(road);RoadLinks++;
        }
        static IEnumerable<int> PlanCityBlocks(int town)
        {
            var c=Centers[town];bool central=town%5>0&&town%5<4&&town/5>0&&town/5<4;
            int blocks=central?4:3;float min=-blocks*80;
            for(int i=0;i<=blocks;i++)
            {
                yield return 0;float v=min+i*160;
                var east=SmoothRoad(new List<Vector2>{c+new Vector2(min,v),c+new Vector2(-min,v)},12);
                var north=SmoothRoad(new List<Vector2>{c+new Vector2(v,min),c+new Vector2(v,-min)},12);
                east.district=north.district=town;
                // Main avenues already cover the zero axes in central districts.
                if(Mathf.Abs(v)>.1f){Roads.Add(east);Roads.Add(north);}
                if(i==blocks/2)Streets[town]=east;
            }
            for(int z=0;z<blocks;z++)for(int x=0;x<blocks;x++)
            {
                // One open civic square per district; inner courtyards and alleys in every block.
                if(x==0&&z==0)continue;
                Vector2 block=c+new Vector2(min+80+x*160,min+80+z*160);
                for(int sx=-1;sx<=1;sx+=2)for(int sz=-1;sz<=1;sz+=2)
                {
                    yield return 0;var q=block+new Vector2(sx*34,sz*34);bool clear=true;
                    foreach(var road in Roads)for(int i=1;i<road.points.Count;i++)
                    {var a=road.points[i-1];var b=road.points[i];if(Distance(q,new Vector2(a.x,a.z),new Vector2(b.x,b.z))<22){clear=false;break;}}
                    if(!clear)continue;
                    int style=town%5==4?3:(x+z+town)%3==0?4:(x+z)%2==0?2:5;
                    Plots.Add(new Plot{position=new Vector3(q.x,RawHeight(q.x,q.y),q.y),yaw=sz>0?180:0,style=style,district=town});
                }
            }
        }
    }
}
