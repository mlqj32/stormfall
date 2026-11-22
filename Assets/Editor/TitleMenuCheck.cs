using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Stormfall;

// Four tiny metadata fixtures, not four generated maps or running matches.
public static class TitleMenuCheck
{
    const BindingFlags Flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    static void Set(object target,string name,object value)=>target.GetType().GetField(name,Flags).SetValue(target,value);
    static void Check(bool condition,string label){if(!condition)throw new Exception("TITLE_MENU_FAIL "+label);Debug.Log("TITLE_MENU_PASS "+label);}
    public static void Prepare()
    {
        var library=Resources.Load<LocomotionClipSet>("Stormfall/Locomotion");library.walk=library.run;
        EditorUtility.SetDirty(library);AssetDatabase.SaveAssets();MapCycleCharacterCheck.Run();
    }
    public static void Run()
    {try{Validate();Debug.Log("TITLE_MENU_COMPLETE_PASS");EditorApplication.Exit(0);}catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}}
    public static void Validate()
    {
        var prior=IslandLayout.Capture();var priorGame=StormGame.I;var priorWorld=IslandWorld.I;
        bool had=PlayerPrefs.HasKey("storm.map");int saved=PlayerPrefs.GetInt("storm.map");
        var root=new GameObject("Menu metadata checks");root.SetActive(false);var game=root.AddComponent<StormGame>();StormGame.I=game;
        var camera=new GameObject("Menu test camera").AddComponent<Camera>();camera.enabled=false;game.cam=camera;camera.gameObject.AddComponent<VisualPipeline>();
        var hud=root.AddComponent<StormHUD>();Set(hud,"g",game);
        var thumbnails=(Dictionary<int,Texture2D>)typeof(StormHUD).GetField("menuMapTextures",Flags).GetValue(hud);
        var worlds=new List<IslandWorld>();
        try
        {
            var boot=(IEnumerator)typeof(StormGame).GetMethod("InitializeMenuGuarded",Flags).Invoke(game,null);
            Check(boot.MoveNext()&&boot.Current==null&&!game.world,"first frame precedes assets and world");
            Check(boot.MoveNext()&&boot.Current==null&&!game.world,"second frame keeps shell responsive");(boot as IDisposable)?.Dispose();
            var snapshots=new IslandLayout.Snapshot[4];
            for(int i=0;i<4;i++)
            {
                IslandLayout.SelectVariant(i);snapshots[i]=IslandLayout.Capture();
                var heights=new float[IslandLayout.Resolution*IslandLayout.Resolution];Array.Fill(heights,10+i*30);
                Set(snapshots[i],"ready",true);Set(snapshots[i],"preparing",false);Set(snapshots[i],"heights",heights);
                var obj=new GameObject("Map metadata "+i);obj.SetActive(false);var world=obj.AddComponent<IslandWorld>();worlds.Add(world);
                typeof(IslandWorld).GetProperty("MapVariant").SetValue(world,i);world.districtNames=IslandWorld.DistrictNamesFor(i);world.districts[0]=new Vector2(i*100,i*80);
                thumbnails.Add(i,new Texture2D(1,1));
            }
            game.world=worlds[0];game.mapIndex=0;IslandLayout.Restore(snapshots[0]);
            var loader=root.AddComponent<MenuMapLoader>();typeof(MenuMapLoader).GetMethod("Awake",Flags).Invoke(loader,null);loader.PrewarmEnabled=false;
            var entries=(IDictionary)typeof(MenuMapLoader).GetField("entries",Flags).GetValue(loader);
            var entryType=typeof(MenuMapLoader).GetNestedType("Entry",BindingFlags.NonPublic);
            for(int i=1;i<4;i++){var entry=Activator.CreateInstance(entryType,true);Set(entry,"world",worlds[i]);Set(entry,"layout",snapshots[i]);Set(entry,"ready",true);entries.Add(i,entry);}
            foreach(int index in new[]{3,1,2,0,2,3,0})
            {
                loader.Request(index);
                Check(!loader.Loading&&game.mapIndex==index&&game.world==worlds[index]&&IslandWorld.I==worlds[index],"cached selection and displayed world commit together "+index);
                Check(IslandLayout.MapVariant==index&&Mathf.Abs(camera.transform.position.y-(95+index*30))<.01f,"camera height samples selected map "+index);
                Check(ReferenceEquals(typeof(StormHUD).GetField("map",Flags).GetValue(hud),thumbnails[index]),"thumbnail belongs to selected map "+index);
            }
            Set(entries[1],"ready",false);loader.Request(1);
            Check(loader.Loading&&loader.RequestedMap==1&&game.mapIndex==0&&game.world==worlds[0],"pending request leaves active selection and flyover matched");
            loader.Request(0);Check(!loader.Loading&&game.world==worlds[0],"cancel pending selection");
            game.selectedMode=GameMode.TeamArena;game.arenaMap=2;
            Check(game.MenuShowsArena&&game.ArenaPreviewLoading,"arena selection hides unrelated backdrop until ready");
            // The actual same layout object is used for previews and matches.
            Check(ArenaLayout.Get(2)!=ArenaLayout.Get(1)&&ArenaLayout.Get(2)==ArenaLayout.Get(2),"arena previews have distinct cached layouts");
            var tick=typeof(StormGame).GetMethod("TickMenuArenaPreview",Flags);
            foreach(int index in new[]{0,1,2,3,1})
            {
                game.arenaMap=index;int slices=0;
                do{tick.Invoke(game,null);if(++slices>2000)throw new Exception("Preview did not complete");}while(game.ArenaPreviewLoading);
                var previews=(Dictionary<int,TeamArena>)typeof(StormGame).GetField("menuArenas",Flags).GetValue(game);
                Check(previews[index].MapIndex==index&&previews[index].StaticBatches>0&&previews[index].gameObject.activeSelf,"actual arena preview matches selection "+index);
                foreach(var pair in previews)Check(pair.Value.gameObject.activeSelf==(pair.Key==index),"only selected arena is active "+index+" / "+pair.Key);
                Check(game.actors.Count==0&&!game.IsArena,"preview creates no actors or match "+index);
            }
            game.selectedMode=GameMode.BattleRoyale;tick.Invoke(game,null);
            Check(!game.MenuPreviewPending&&camera.cullingMask!=0,"return to battle royale restores camera");
        }
        finally
        {
            foreach(var preview in root.GetComponentsInChildren<TeamArena>(true))
            {
                var meshes=(List<Mesh>)typeof(TeamArena).GetField("arenaMeshes",Flags).GetValue(preview);
                var materials=(List<Material>)typeof(TeamArena).GetField("arenaMaterials",Flags).GetValue(preview);
                foreach(var mesh in meshes)if(mesh)UnityEngine.Object.DestroyImmediate(mesh);meshes.Clear();
                foreach(var material in materials)if(material)UnityEngine.Object.DestroyImmediate(material);materials.Clear();
            }
            foreach(var texture in thumbnails.Values)UnityEngine.Object.DestroyImmediate(texture);thumbnails.Clear();
            foreach(var world in worlds)
            {
                var field=typeof(IslandWorld).GetField("menuSky",Flags);var sky=(Material)field.GetValue(world);if(sky)UnityEngine.Object.DestroyImmediate(sky);field.SetValue(world,null);
                UnityEngine.Object.DestroyImmediate(world.gameObject);
            }
            UnityEngine.Object.DestroyImmediate(camera.gameObject);UnityEngine.Object.DestroyImmediate(root);
            IslandLayout.Restore(prior);StormGame.I=priorGame;IslandWorld.I=priorWorld;
            if(had)PlayerPrefs.SetInt("storm.map",saved);else PlayerPrefs.DeleteKey("storm.map");
        }
    }
}
