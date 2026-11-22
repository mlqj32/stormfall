using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Stormfall
{
    // Opt-in integration check of the real interactive boot, never the legacy test boot.
    public sealed class StartupMapsValidation : MonoBehaviour
    {
        readonly List<string> lines=new List<string>();int checks,failures,errors;StormGame g;
        string folder="Validation/StartupMaps";
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach(){if(Array.Exists(Environment.GetCommandLineArgs(),s=>s=="-storm-startup-maps-test"))StormGame.I.gameObject.AddComponent<StartupMapsValidation>();}
        void Check(bool value,string note){checks++;if(!value)failures++;string line=(value?"PASS ":"FAIL ")+note;lines.Add(line);Debug.Log(line);}
        void Error(string text,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception){errors++;lines.Add(text+stack);}}
        IEnumerator Start()
        {
            g=StormGame.I;Directory.CreateDirectory(folder);Application.logMessageReceived+=Error;
            var work=Run();bool complete=false;
            while(true){bool more=false;object value=null;try{more=work.MoveNext();if(more)value=work.Current;}catch(Exception e){Debug.LogException(e);break;}if(!more){complete=true;break;}yield return value;}
            Check(complete,"validation finished");string result="STARTUP_MAPS_"+(failures+errors==0?"PASS":"FAIL")+" checks="+checks+" failures="+failures+" errors="+errors;
            lines.Add(result);Debug.Log(result);File.WriteAllLines(folder+"/results.txt",lines);Application.logMessageReceived-=Error;Application.Quit(failures+errors==0?0:1);
        }
        IEnumerator Run()
        {
            float started=Time.realtimeSinceStartup,progress=0;
            while(!g.BootReady&&!g.BootFailed&&Time.realtimeSinceStartup-started<300)
            {if(g.BootProgress<progress)Check(false,"startup progress never goes backwards");progress=g.BootProgress;yield return null;}
            Check(g.BootReady&&!g.BootFailed,"real boot ready seconds="+(Time.realtimeSinceStartup-started).ToString("F2"));
            if(!g.BootReady)yield break;
            g.automated=true;
            Check(g.BootProgress==1&&g.MenuMaps.ReadyWorlds==4&&g.PreparedArenaMaps==4,"all eight complete maps prepared before menu");
            int built=g.MenuMaps.BuiltWorlds;
            for(int index=0;index<4;index++)
            {
                g.selectedMode=GameMode.BattleRoyale;g.SelectBattleMap(index);yield return null;
                Check(!g.MenuMaps.Loading&&g.mapIndex==index&&g.world.MapVariant==index&&g.world.TerrainTileCount==256,"cached BR switch map="+index);
                g.world.UpdateSectors(new Vector3(20000,200,20000),true);CheckRoads(g.world,index);
                g.PositionMenuCamera();g.world.UpdateSectors(g.cam.transform.position,true);
                Capture("map-"+index);
                yield return null;
            }
            Check(g.MenuMaps.BuiltWorlds==built,"switching never generates another world");
            for(int index=0;index<4;index++)
            {
                g.selectedMode=(GameMode)(index+1);g.arenaMap=index;yield return null;yield return null;
                Check(!g.ArenaPreviewLoading,"cached arena preview map="+index);
                g.StartMatch(false,56790+index);yield return null;
                Check(g.IsArena&&g.arena.UsedPreparedMap&&g.actors.Count==10,"match reuses preloaded arena geometry mode="+g.selectedMode);
                g.ReturnToMenu();yield return null;
            }
            g.selectedMode=GameMode.BattleRoyale;g.SelectBattleMap(2);yield return null;yield return null;
            g.StartMatch(false,17829);yield return null;
            Check(g.actors.Count==100&&g.flight&&g.world.MapVariant==2,"full rainforest 100-player match starts");
            Capture("rainforest-staging");g.ReturnToMenu();yield return null;yield return null;
            Check(g.state==MatchState.Menu&&g.MenuMaps.ReadyWorlds==4,"match exit retains four worlds");
        }
        void Capture(string name)
        {
            var target=new RenderTexture(1280,720,24);var previous=g.cam.targetTexture;var active=RenderTexture.active;
            try{g.cam.targetTexture=target;g.cam.Render();RenderTexture.active=target;var image=new Texture2D(1280,720,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1280,720),0,0);image.Apply();File.WriteAllBytes(folder+"/"+name+".png",image.EncodeToPNG());Destroy(image);}
            finally{g.cam.targetTexture=previous;RenderTexture.active=active;target.Release();Destroy(target);}
        }
        void CheckRoads(IslandWorld world,int map)
        {
            var tiles=new Dictionary<int,MeshFilter>();
            var tileVertices=new Dictionary<int,Vector3[]>();
            foreach(var filter in world.GetComponentsInChildren<MeshFilter>(true))if(filter.name.StartsWith("Terrain sector "))
            {var parts=filter.name.Split(' ');int key=int.Parse(parts[2])+16*int.Parse(parts[3]);tiles[key]=filter;tileVertices[key]=filter.sharedMesh.vertices;}
            int samples=0,covered=0;float clearance=float.MaxValue;
            foreach(var filter in world.GetComponentsInChildren<MeshFilter>(true))if(filter.name=="Terrain-following curved road")
            {
                var mesh=filter.sharedMesh;var vertices=mesh.vertices;var indices=mesh.triangles;
                for(int t=0;t<indices.Length;t+=21)
                {
                    Vector3 p=filter.transform.TransformPoint((vertices[indices[t]]+vertices[indices[t+1]]+vertices[indices[t+2]])/3);
                    int tx=Mathf.Clamp(Mathf.FloorToInt((p.x+4000)/500),0,15),tz=Mathf.Clamp(Mathf.FloorToInt((p.z+4000)/500),0,15);
                    var terrain=tiles[tx+16*tz];var ground=terrain.sharedMesh;int n=ground.name.EndsWith("65")?65:33;
                    Vector3 local=terrain.transform.InverseTransformPoint(p);float gx=Mathf.Clamp(local.x/500*(n-1),0,n-1.0001f),gz=Mathf.Clamp(local.z/500*(n-1),0,n-1.0001f);
                    int x=(int)gx,z=(int)gz;float u=gx-x,v=gz-z;var heights=tileVertices[tx+16*tz];
                    float a=heights[z*n+x].y,b=heights[z*n+x+1].y,c=heights[(z+1)*n+x].y,d=heights[(z+1)*n+x+1].y;
                    float h=u+v<=1?a+(b-a)*u+(c-a)*v:d+(c-d)*(1-u)+(b-d)*(1-v);
                    float gap=local.y-h;clearance=Mathf.Min(clearance,gap);if(gap<.015f)covered++;samples++;
                }
            }
            Check(samples>100&&covered==0,"distant rendered terrain cannot cover road map="+map+" samples="+samples+" covered="+covered+" minimumClearance="+clearance.ToString("F4")+" preservedTiles="+world.RoadTerrainTiles);
        }
    }
}
