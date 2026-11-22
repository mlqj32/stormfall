using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace Stormfall
{
    public sealed class VehicleValidation : MonoBehaviour
    {
        StormGame g;PlayerAgent p;string folder;int checks,failed,errors;readonly List<string> rows=new List<string>();
        static readonly System.Reflection.BindingFlags Private=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach(){if(Array.Exists(Environment.GetCommandLineArgs(),s=>s=="-storm-vehicle-test")){StormGame.I.world.enabled=false;StormGame.I.world.GetComponent<NearGroundCover>().enabled=false;StormGame.I.gameObject.AddComponent<VehicleValidation>();}}
        void Check(bool ok,string label){checks++;if(!ok)failed++;string line=(ok?"PASS ":"FAIL ")+label;rows.Add(line);Debug.Log(line);}
        void Log(string message,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception){errors++;rows.Add(message+" "+stack);}}
        IEnumerator Start()
        {
            g=StormGame.I;folder=Path.GetFullPath("Validation/Vehicles/Map"+g.mapIndex);Directory.CreateDirectory(folder);Application.logMessageReceived+=Log;
            var run=Run();while(true){object item;try{if(!run.MoveNext())break;item=run.Current;}catch(Exception e){Debug.LogException(e);break;}yield return item;}
            string result="VEHICLE_"+(failed+errors==0?"PASS":"FAIL")+" checks="+checks+" failures="+failed+" errors="+errors;rows.Add(result);Debug.Log(result);File.WriteAllLines(Path.Combine(folder,"results.txt"),rows);Application.logMessageReceived-=Log;Application.Quit(failed+errors==0?0:1);
        }
        static List<VehicleDistribution.Site> OldPlan(){var sites=new List<VehicleDistribution.Site>();foreach(var point in IslandLayout.Parking)sites.Add(new VehicleDistribution.Site{position=point,rotation=Quaternion.identity});return sites;}
        string Coverage(string label,List<Vector3> points,IReadOnlyList<VehicleDistribution.Site> plan)
        {
            var distances=new List<float>();int disconnected=0;foreach(var point in points){float d=VehicleDistribution.Nearest(point,plan);if(float.IsInfinity(d))disconnected++;else distances.Add(d);}distances.Sort();
            float Q(float q)=>distances.Count==0?float.PositiveInfinity:distances[Mathf.Min(distances.Count-1,Mathf.FloorToInt((distances.Count-1)*q))];
            string line=label+","+points.Count+","+disconnected+","+Q(.5f)+","+Q(.95f)+","+Q(1);Debug.Log("VEHICLE_COVERAGE "+line);return line;
        }
        void ResetCar(RoverVehicle car,VehicleDistribution.Site site)
        {
            var motor=car.GetComponent<CharacterController>();motor.enabled=false;car.transform.SetPositionAndRotation(site.position,site.rotation);motor.enabled=true;car.speed=0;
            typeof(RoverVehicle).GetField("vertical",Private).SetValue(car,0f);car.fuel=100;car.health=450;
        }
        IEnumerator Run()
        {
            yield return null;g.StartMatch(false,61203);g.enabled=false;g.flight.enabled=false;g.flight.aircraft.gameObject.SetActive(false);g.state=MatchState.Playing;
            p=g.player;p.enabled=false;p.deployment=DeploymentStage.Landed;p.health=10000;
            foreach(var actor in g.actors)if(actor!=p){actor.enabled=false;actor.gameObject.SetActive(false);}p.Teleport(new Vector3(0,1000,0));
            var plan=VehicleDistribution.Build(g.world,g.MatchSeed);var old=OldPlan();var cars=new List<RoverVehicle>(RoverVehicle.All);
            Check(old.Count==50,"baseline fixed vehicle count="+old.Count);Check(cars.Count==plan.Count&&cars.Count==g.world.vehicleSpawns.Count,"actual vehicle instances match seeded plan count="+cars.Count);
            Check(cars.Count>=75&&cars.Count<=240,"bounded vehicle population for 8 km map count="+cars.Count);
            var houses=new List<Vector3>();foreach(var plot in IslandLayout.Plots)houses.Add(plot.position);
            var roads=new List<Vector3>(VehicleDistribution.RoadSamples);var land=new List<Vector3>();
            int wetRoads=0;foreach(var road in IslandLayout.Roads)foreach(var point in road.points)if(IslandWorld.Height(point.x,point.z)<1)wetRoads++;
            Check(wetRoads==0,"all generated road points stay above water count="+wetRoads);
            int surfaceSamples=0;float surfaceError=0;
            foreach(var filter in g.world.GetComponentsInChildren<MeshFilter>())if(filter.name=="Terrain-following curved road")
            {
                var mesh=filter.sharedMesh;var vertices=mesh.vertices;var indices=mesh.triangles;
                for(int i=0;i<indices.Length;i+=93)
                {
                    Vector3 centre=(vertices[indices[i]]+vertices[indices[i+1]]+vertices[indices[i+2]])/3;
                    foreach(var hit in Physics.RaycastAll(centre+Vector3.up*20,Vector3.down,40,~0,QueryTriggerInteraction.Ignore))if(hit.collider.name.StartsWith("Terrain sector "))
                    {surfaceSamples++;surfaceError=Mathf.Max(surfaceError,Mathf.Abs(centre.y-hit.point.y-.04f));break;}
                }
            }
            Check(surfaceSamples>1000&&surfaceError<.025f,"rendered road triangles match real terrain collision samples="+surfaceSamples+" max error="+surfaceError.ToString("F4")+"m");
            var diagnostics=new List<string>{"x,z,height,nearest_any,nearest_land,candidate_land"};foreach(var point in roads)diagnostics.Add(point.x+","+point.z+","+IslandWorld.Height(point.x,point.z)+","+VehicleDistribution.Nearest(point,plan,false)+","+VehicleDistribution.Nearest(point,plan)+","+VehicleDistribution.Nearest(point,VehicleDistribution.Candidates));File.WriteAllLines(Path.Combine(folder,"road-diagnostics.csv"),diagnostics);
            for(int z=-3750;z<=3750;z+=250)for(int x=-3750;x<=3750;x+=250){var point=IslandWorld.Ground(x,z);if(point.y>3)land.Add(point);}
            var metrics=new List<string>{"sample,count,no_dry_straight_connection,p50_metres,p95_metres,max_metres",Coverage("old_houses",houses,old),Coverage("new_houses",houses,plan),Coverage("old_roads",roads,old),Coverage("new_roads",roads,plan),Coverage("old_land",land,old),Coverage("new_land",land,plan)};File.WriteAllLines(Path.Combine(folder,"coverage.csv"),metrics);
            var csv=new List<string>{"x,y,z,yaw"};foreach(var site in plan)csv.Add(site.position.x+","+site.position.y+","+site.position.z+","+site.rotation.eulerAngles.y);File.WriteAllLines(Path.Combine(folder,"vehicles.csv"),csv);
            csv=new List<string>{"x,y,z"};foreach(var site in old)csv.Add(site.position.x+","+site.position.y+","+site.position.z);File.WriteAllLines(Path.Combine(folder,"old-vehicles.csv"),csv);
            csv=new List<string>{"road,x,z"};for(int r=0;r<IslandLayout.Roads.Count;r++)foreach(var point in IslandLayout.Roads[r].points)csv.Add(r+","+point.x+","+point.z);File.WriteAllLines(Path.Combine(folder,"roads.csv"),csv);
            for(int seed=1;seed<=16;seed++)
            {
                var a=VehicleDistribution.Build(g.world,seed);var b=VehicleDistribution.Build(g.world,seed);bool same=a.Count==b.Count,spread=true;
                for(int i=0;i<a.Count;i++){same&=a[i].position==b[i].position&&a[i].rotation==b[i].rotation;for(int j=0;j<i;j++)spread&=VehicleDistribution.Horizontal(a[i].position,a[j].position)>=109.9f;}
                Check(same&&spread,"seed "+seed+" deterministic and parking spacing >=110m");
                float worstHouse=0,worstRoad=0;foreach(var point in houses)worstHouse=Mathf.Max(worstHouse,VehicleDistribution.Nearest(point,a));foreach(var point in roads)worstRoad=Mathf.Max(worstRoad,VehicleDistribution.Nearest(point,a));
                Check(worstHouse<400&&worstRoad<450,"seed "+seed+" coverage houses="+worstHouse.ToString("F0")+"m roads="+worstRoad.ToString("F0")+"m cars="+a.Count);
            }
            var next=VehicleDistribution.Build(g.world,61204);var previous=new HashSet<Vector3>();foreach(var site in plan)previous.Add(site.position);int changed=0;foreach(var site in next)if(!previous.Contains(site.position))changed++;
            Check(changed>next.Count*.3f,"new match changes parking sites changed="+changed+"/"+next.Count);
            // Exercise the production CharacterController and real world collision at every spawn.
            for(int i=0;i<cars.Count;i++)
            {
                var car=cars[i];var site=plan[i];g.world.UpdateSectors(site.position,true);p.Teleport(site.position+site.rotation*Vector3.right*2.4f);Physics.SyncTransforms();
                Check(car.Available&&car.health==450&&car.fuel==100&&IslandWorld.Height(site.position.x,site.position.z)>3,"car "+i+" spawns dry, healthy and fueled");
                bool entry=car.Enter(p);Check(entry&&p.vehicle==car&&!p.motor.enabled,"car "+i+" real boarding");if(!entry)continue;
                float hp=car.health;for(int frame=0;frame<180;frame++){car.Drive(.5f,0,false,1f/60);p.transform.position=car.transform.position+Vector3.up*.6f;}
                float travel=VehicleDistribution.Horizontal(site.position,car.transform.position);
                Check(travel>20&&car.health==hp&&!car.wrecked&&car.fuel<100,"car "+i+" actually drives out distance="+travel.ToString("F1")+"m hp="+car.health.ToString("F0"));
                // Reverse along the corridor just traversed, including opposite road grades.
                car.speed=0;Vector3 reverseStart=car.transform.position;for(int frame=0;frame<180;frame++){car.Drive(-1,0,false,1f/60);p.transform.position=car.transform.position+Vector3.up*.6f;}
                Check(Vector3.Dot(car.transform.position-reverseStart,site.rotation*Vector3.forward)<-15&&car.health==hp,"car "+i+" reverses along actual road without collision damage");
                Check(car.Exit()&&p.vehicle==null&&p.motor.enabled,"car "+i+" real safe disembark");ResetCar(car,site);yield return null;
            }
            var sample=cars[0];p.Teleport(sample.transform.position+sample.transform.right*2.4f);sample.fuel=0;Check(!sample.Available&&!sample.Enter(p),"empty-fuel car is not advertised or boardable");sample.fuel=100;
            sample.wrecked=true;Check(!sample.Available&&!sample.Enter(p),"wrecked car is not advertised or boardable");sample.wrecked=false;g.SetPaused(true);Check(!sample.Enter(p),"pause rejects vehicle boarding");g.SetPaused(false);
            if(SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null)
            {
                p.HideHeldWeapons();p.gameObject.SetActive(false);g.world.enabled=true;g.world.GetComponent<NearGroundCover>().enabled=true;
                var site=plan[0];p.Teleport(site.position);g.world.UpdateSectors(site.position,true);g.cam.transform.position=site.position+site.rotation*new Vector3(7,3,-9);g.cam.transform.LookAt(site.position+Vector3.up);g.cam.fieldOfView=60;
                for(int i=0;i<12;i++)yield return null;Shot("roadside-vehicle");g.world.enabled=false;g.world.GetComponent<NearGroundCover>().enabled=false;
            }
            int expected=next.Count;g.StartMatch(false,61204);g.enabled=false;g.flight.enabled=false;
            Check(RoverVehicle.All.Count==expected,"new round removes old vehicles and spawns exactly its new plan count="+RoverVehicle.All.Count);
        }
        void Shot(string name)
        {
            g.cam.Render();var old=RenderTexture.active;var rt=RenderTexture.GetTemporary(1600,900,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);bool srgb=GL.sRGBWrite;GL.sRGBWrite=true;Graphics.Blit(g.cam.targetTexture,rt);GL.sRGBWrite=srgb;RenderTexture.active=rt;
            var texture=new Texture2D(1600,900,TextureFormat.RGB24,false);texture.ReadPixels(new Rect(0,0,1600,900),0,0);texture.Apply();File.WriteAllBytes(Path.Combine(folder,name+".png"),texture.EncodeToPNG());Destroy(texture);RenderTexture.active=old;RenderTexture.ReleaseTemporary(rt);
        }
    }
}
