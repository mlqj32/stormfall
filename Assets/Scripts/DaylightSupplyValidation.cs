using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.PostProcessing;

namespace Stormfall
{
    public sealed class DaylightSupplyValidation : MonoBehaviour
    {
        StormGame g;string folder;int errors,failed,checks;readonly List<string> rows=new List<string>();
        static T Field<T>(object obj,string name)=>(T)obj.GetType().GetField(name,BindingFlags.NonPublic|BindingFlags.Instance).GetValue(obj);
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach(){if(Array.Exists(Environment.GetCommandLineArgs(),s=>s=="-storm-daylight-test")){StormGame.I.world.enabled=false;StormGame.I.world.GetComponent<NearGroundCover>().enabled=false;StormGame.I.gameObject.AddComponent<DaylightSupplyValidation>();}}
        void Check(bool ok,string label){checks++;if(!ok)failed++;string line=(ok?"PASS ":"FAIL ")+label;rows.Add(line);Debug.Log(line);}
        void Log(string message,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception){errors++;rows.Add(message+" "+stack);}}
        IEnumerator Start()
        {
            g=StormGame.I;folder=Path.GetFullPath("Validation/DaylightSupplies/Map"+g.mapIndex);Directory.CreateDirectory(folder);Application.logMessageReceived+=Log;
            var run=Run();while(true){object item;try{if(!run.MoveNext())break;item=run.Current;}catch(Exception e){Debug.LogException(e);break;}yield return item;}
            string result="DAYLIGHT_SUPPLY_"+(failed+errors==0?"PASS":"FAIL")+" checks="+checks+" failures="+failed+" errors="+errors;rows.Add(result);Debug.Log(result);File.WriteAllLines(Path.Combine(folder,"results.txt"),rows);Application.logMessageReceived-=Log;Application.Quit(failed+errors==0?0:1);
        }
        IEnumerator Frames(){g.cam.GetComponent<VisualPipeline>().ResetTemporal("lighting fixture");for(int i=0;i<12;i++)yield return null;}
        void Shot(string name)
        {
            g.cam.Render();var old=RenderTexture.active;var rt=RenderTexture.GetTemporary(1600,900,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);bool srgb=GL.sRGBWrite;GL.sRGBWrite=true;Graphics.Blit(g.cam.targetTexture,rt);GL.sRGBWrite=srgb;RenderTexture.active=rt;
            var texture=new Texture2D(1600,900,TextureFormat.RGB24,false);texture.ReadPixels(new Rect(0,0,1600,900),0,0);texture.Apply();File.WriteAllBytes(Path.Combine(folder,name+".png"),texture.EncodeToPNG());Destroy(texture);RenderTexture.active=old;RenderTexture.ReleaseTemporary(rt);
        }
        void ValidateSupplies()
        {
            var original=LootDistribution.Build(g.world.lootAnchors,g.MatchSeed);bool preserved=true;int oldOptics=0;
            for(int i=0;i<original.Length;i++){preserved&=g.loot[i].kind==original[i];if(EquipmentRules.IsOptic(original[i]))oldOptics++;}
            Check(preserved,"original guns, ammo, medical, armor and original optics retain their complete allocation");
            var live=LootDistribution.AdditionalOptics(g.world.lootAnchors,g.MatchSeed);Check(g.loot.Count==original.Length+live.Count+LootDistribution.AdditionalMedical(g.world.lootAnchors,g.MatchSeed).Count+LootDistribution.AdditionalMedical(g.world.lootAnchors,g.MatchSeed,true).Count,"actual daytime match spawns all additional supplies exactly once");
            var supplyBuildings=new HashSet<Vector3>();foreach(var anchor in g.world.lootAnchors)if(anchor.groundFloor)supplyBuildings.Add(anchor.entry);
            Check((g.mapIndex==3?live.Count>=Mathf.CeilToInt(supplyBuildings.Count*.5f):oldOptics+live.Count>=oldOptics*3)&&live.Count<=Mathf.CeilToInt(supplyBuildings.Count*.55f),"optics meet map density target (city: half of ground sites; other maps: tripled total), at most 55 percent of locations; baseline="+oldOptics+" final="+(oldOptics+live.Count));
            var districtLookup=new Dictionary<Vector3,int>();foreach(var a in g.world.lootAnchors)if(!districtLookup.ContainsKey(a.entry))districtLookup[a.entry]=LootDistribution.District(a);
            var stats=new List<string>{"seed,extra_scopes,basic,medium,high"};
            for(int seed=1;seed<=40;seed++)
            {
                var plan=LootDistribution.AdditionalOptics(g.world.lootAnchors,seed);var same=LootDistribution.AdditionalOptics(g.world.lootAnchors,seed);var buildings=new HashSet<Vector3>();var basic=new int[25];var medium=new int[25];int close=0,mid=0,high=0;bool valid=plan.Count==live.Count;
                for(int i=0;i<plan.Count;i++){var item=plan[i];valid&=item.anchor.groundFloor&&EquipmentRules.IsOptic(item.kind)&&buildings.Add(item.anchor.entry)&&item.anchor.position==same[i].anchor.position&&item.kind==same[i].kind;int d=districtLookup[item.anchor.entry];float zoom=EquipmentRules.Zoom(EquipmentRules.Scope(item.kind));if(zoom==1){basic[d]++;close++;}else if(zoom<=4){medium[d]++;mid++;}else high++;}
                Check(valid,"deterministic, unique building, ground-floor optic plan seed="+seed);
                bool spread=true;for(int d=0;d<25;d++)spread&=basic[d]>0&&medium[d]>0;
                Check(spread&&close>mid&&mid>high&&high>0,"all 25 districts have basic + medium optics; high power remains rare seed="+seed);stats.Add(seed+","+plan.Count+","+close+","+mid+","+high);
            }
            File.WriteAllLines(Path.Combine(folder,"seed-supply-statistics.csv"),stats);
            var other=LootDistribution.AdditionalOptics(g.world.lootAnchors,g.MatchSeed+1);int changed=0;for(int i=0;i<live.Count;i++)if(live[i].anchor.position!=other[i].anchor.position||live[i].kind!=other[i].kind)changed++;
            Check(changed>live.Count*.5f,"new match seed changes scope locations and kinds");
            foreach(Transform child in g.world.transform)if(child.name.StartsWith("Streamed sector"))child.gameObject.SetActive(true);
            var p=g.player;Vector3 originalPosition=p.transform.position;p.gameObject.SetActive(true);p.enabled=false;p.deployment=DeploymentStage.Landed;bool reachable=true,exact=true,clear=true;
            for(int i=0;i<live.Count;i++)
            {
                var item=g.loot[original.Length+i];var a=live[i].anchor;exact&=item.kind==live[i].kind&&item.environmental&&item.transform.position==a.position;
                p.Teleport(a.position-a.rotation*Vector3.forward*.65f);Physics.SyncTransforms();reachable&=item.CanCollect(p);
                foreach(var hit in Physics.OverlapSphere(a.position+Vector3.up*.18f,.10f,~0,QueryTriggerInteraction.Ignore))if(!hit.GetComponentInParent<Combatant>()&&!hit.GetComponentInParent<LootPickup>())clear=false;
            }
            Check(exact,"all extra physical pickups match seeded plan");Check(reachable,"all "+live.Count+" extra scopes collectible from same ground-floor room");Check(clear,"no extra scope embedded in walls, furniture or ground");
            var first=g.loot[original.Length];p.Teleport(first.transform.position-Vector3.forward*.65f);Physics.SyncTransforms();Check(first.Collect(p)&&!first.Collect(p),"extra scope is a real single-use pickup");p.Teleport(originalPosition);p.gameObject.SetActive(false);g.world.UpdateSectors(Vector3.zero,true);
        }
        IEnumerator Run()
        {
            yield return null;g.StartMatch(false,61203);g.enabled=false;g.flight.enabled=false;g.flight.aircraft.gameObject.SetActive(false);g.state=MatchState.Playing;
            foreach(var actor in g.actors){actor.enabled=false;actor.gameObject.SetActive(false);}g.player.HideHeldWeapons();
            var counts=new Dictionary<LootKind,int>();foreach(var item in g.loot){counts.TryGetValue(item.kind,out int n);counts[item.kind]=n+1;}
            var csv=new List<string>{"item,count"};foreach(var kind in EquipmentRules.Items){counts.TryGetValue(kind,out int n);csv.Add(kind+","+n);}File.WriteAllLines(Path.Combine(folder,"equipment.csv"),csv);
            ValidateSupplies();
            var probe=RenderSettings.ambientProbe;var directions=new[]{Vector3.up,Vector3.down,Vector3.forward,Vector3.back,Vector3.right,Vector3.left};var colors=new Color[6];probe.Evaluate(directions,colors);
            for(int i=0;i<6;i++){string line="AMBIENT direction="+directions[i]+" linear="+colors[i];rows.Add(line);Debug.Log(line);}
            for(int i=2;i<6;i++)Check(colors[i].r>.35f&&colors[i].g>.35f&&colors[i].b>.35f&&colors[i].maxColorComponent<1.3f,"bounded diffuse light on facade direction "+i);
            Check(RenderSettings.ambientMode==AmbientMode.Custom&&RenderSettings.sun.shadows==LightShadows.Soft&&RenderSettings.sun.shadowStrength>=.85f,"daylight fill retains real directional shadows");
            if(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)yield break;
            var source=Field<Material[]>(g.world,"architectureMaterials");var mats=new Material[8];for(int i=0;i<8;i++)mats[i]=new Material(source[i]);
            var model=Architecture.Build(2);var house=new GameObject("Daylight facade fixture");house.transform.position=new Vector3(0,1000,0);var groups=new GameObject[3];var meshes=new[]{model.near,model.medium,model.far};
            for(int level=0;level<3;level++){groups[level]=new GameObject("Forced LOD "+level);groups[level].transform.SetParent(house.transform,false);for(int i=0;i<8;i++)if(meshes[level][i]){var part=new GameObject("Surface "+i);part.transform.SetParent(groups[level].transform,false);part.AddComponent<MeshFilter>().sharedMesh=meshes[level][i];part.AddComponent<MeshRenderer>().sharedMaterial=mats[i];}groups[level].SetActive(level==0);}
            g.cam.transform.SetPositionAndRotation(new Vector3(28,1002,45),Quaternion.LookRotation(new Vector3(0,1005,0)-new Vector3(28,1002,45)));g.cam.fieldOfView=42;
            yield return Frames();Shot("01-baseline");
            if(Array.Exists(Environment.GetCommandLineArgs(),s=>s=="-storm-light-diagnose"))
            {
                var ao=Field<AmbientOcclusion>(g.cam.GetComponent<VisualPipeline>(),"ao");ao.enabled.Override(false);yield return Frames();Shot("02-no-screen-ao");ao.enabled.Override(true);
                foreach(var mat in mats)if(mat.HasProperty("_BumpScale"))mat.SetFloat("_BumpScale",0);yield return Frames();Shot("03-flat-normals");for(int i=0;i<8;i++)if(mats[i].HasProperty("_BumpScale"))mats[i].SetFloat("_BumpScale",source[i].GetFloat("_BumpScale"));
                var savedMode=RenderSettings.ambientMode;RenderSettings.ambientMode=AmbientMode.Custom;var filled=new SphericalHarmonicsL2();filled.AddAmbientLight(new Color(.32f,.36f,.42f));RenderSettings.ambientProbe=filled;
                yield return Frames();Shot("04-explicit-ambient");RenderSettings.ambientProbe=probe;RenderSettings.ambientMode=savedMode;
            }
            for(int lod=1;lod<3;lod++){groups[lod-1].SetActive(false);groups[lod].SetActive(true);yield return Frames();Shot("lod-"+lod);}
            groups[2].SetActive(false);groups[0].SetActive(true);
            for(int side=0;side<4;side++){Vector3 position=Quaternion.Euler(0,side*90,0)*new Vector3(28,2,45)+Vector3.up*1000;g.cam.transform.SetPositionAndRotation(position,Quaternion.LookRotation(new Vector3(0,1005,0)-position));yield return Frames();Shot("facade-direction-"+side);}
            house.SetActive(false);
            var plot=IslandLayout.Plots.Find(item=>item.district==2);Vector3 town=plot.position;
            Vector3 eye=town+new Vector3(28,3,45);eye.y=Mathf.Max(eye.y,IslandWorld.Height(eye.x,eye.z)+2);g.world.UpdateSectors(eye,true);g.cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(town+Vector3.up*5-eye));g.cam.fieldOfView=65;
            yield return Frames();Shot("town-near");
            eye=town+new Vector3(220,65,360);eye.y=Mathf.Max(eye.y,IslandWorld.Height(eye.x,eye.z)+25);g.cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(town+Vector3.up*5-eye));g.world.UpdateSectors(eye,true);
            yield return Frames();Shot("town-far");g.cam.fieldOfView=16.426f;yield return Frames();Shot("town-far-4x");
            g.player.Teleport(eye);g.world.enabled=true;g.world.GetComponent<NearGroundCover>().enabled=true;yield return Frames();Shot("full-town-far-4x");
            Check(true,"actual three LODs and town camera captures completed");
        }
    }
}
