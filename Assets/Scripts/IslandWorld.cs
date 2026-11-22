
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Stormfall
{
    public partial class IslandWorld : MonoBehaviour
    {
        public const float WorldSize=8000,HalfSize=4000;
        public static IslandWorld I;
        public int MapVariant{get;private set;}
        public string GenerationStage{get;internal set;}="layout";
        public readonly List<Vector3> lootSpots=new List<Vector3>(); public readonly List<LootAnchor> lootAnchors=new List<LootAnchor>();
        public readonly List<Rect> obstacles=new List<Rect>();
        struct Footprint {public Vector3 center;public Vector2 half;public Quaternion inverse;}
        readonly Dictionary<Vector2Int,List<Footprint>> obstacleCells=new Dictionary<Vector2Int,List<Footprint>>();
        public readonly Vector2[] districts=new Vector2[25];
        public string[] districtNames;
        static readonly string[] IslandDistrictNames={"曙光旧城","灰港镇","日冕工业区","北部货运镇","雷达高地","南湾渔村","松林农场","红砖镇","风车村","灯塔海岸","西岭疗养院","河谷庄园","中央车站","东部集市","旧矿区","北港住宅区","翠谷村","机场生活区","山麓营地","石桥镇","西北哨所","松涛镇","望海村","东岭镇","白沙村"};
        static readonly string[] DesertDistrictNames={"熔砂城","裂谷关","盐脊集市","月牙井","赤岩矿镇","驼铃绿洲","风蚀台地","烈日驿站","干河谷","灰烬工坊","沙镜湖","断壁哨所","金穗农场","古堡遗址","荒原车站","铜锈营地","鸣沙村","石骨峡口","风暴仓镇","天穹光伏站","白盐洼","红沙码头","落日牧场","深井聚落","黑曜高地"};
        static readonly string[] RainforestDistrictNames={"雾藤港","巨木村","翡翠河口","雨幕营地","红泥台地","鹭鸣湿地","密叶集市","藤桥镇","雷雨哨站","沉香农场","瀑布谷","苔石水站","猿啸高地","棕榈湾","雾岭医院","河心码头","绿荫工坊","白鹭村","雨林机场","榕根聚落","暗河矿区","翠瀑庄园","蝉鸣坡","竹影镇","季风观测站"};
        static readonly string[] CityDistrictNames={"南环车站","河滨公寓","旧货市场","创意工坊","集装箱港","西城医院","大学街区","市政广场","金融街","保税仓库","西环枢纽","中央商街","会展中心","商务园区","东岸货场","体育公园","剧院街","北城高新园","传媒广场","机修总站","郊区物流园","北苑社区","科技大学","航运大厦","海关检查站"};
        public static string[] DistrictNamesFor(int variant)=>(string[])(variant==1?DesertDistrictNames:variant==2?RainforestDistrictNames:variant==3?CityDistrictNames:IslandDistrictNames).Clone();
        public Material concrete,metal,dark,wood,cyan,gold,leaves,rock,white,red;
        public int BuildingCount{get;private set;}public int TreeCount{get;private set;}public int TerrainTileCount{get;private set;}
        public int DetailedTriangles{get;private set;}public int ActiveSectors{get;private set;}
        public float LandAreaKm2{get;private set;}
        public readonly List<Vector3> buildingPositions=new List<Vector3>(),vehicleSpawns=new List<Vector3>();
        public bool RuralCacheClear(Vector3 point)
        {
            foreach(var sector in sectors)
            {
                if(Mathf.Abs(sector.center.x-point.x)>260||Mathf.Abs(sector.center.z-point.z)>260)continue;
                foreach(var matrix in sector.trees){Vector3 delta=(Vector3)matrix.GetColumn(3)-point;delta.y=0;float radius=5+.35f*matrix.GetColumn(0).magnitude;if(delta.sqrMagnitude<radius*radius)return false;}
                foreach(var matrix in sector.rocks){Vector3 delta=(Vector3)matrix.GetColumn(3)-point;delta.y=0;float radius=5+1.5f*matrix.GetColumn(0).magnitude;if(delta.sqrMagnitude<radius*radius)return false;}
            }
            return true;
        }
        readonly List<Sector> sectors=new List<Sector>();readonly List<TerrainTile> terrainTiles=new List<TerrainTile>();
        VisualModel scannedTree,scannedCrate;Material[] architectureMaterials;BuildingModel[] models;Mesh[] treeMeshes,treeMid,treeFar;Mesh boulderMesh;Material foliage,asphalt;float sectorTimer;
        Renderer[] islandRenderers;
        public int RoadTerrainTiles{get;private set;}
        public void InvalidateRendererCache(){islandRenderers=null;}
        public void SetArenaRendering(bool arena){if(islandRenderers==null)islandRenderers=GetComponentsInChildren<Renderer>(true);foreach(var renderer in islandRenderers)if(renderer)renderer.forceRenderingOff=arena;}
        BuildingInstances buildings;
        readonly Plane[] viewPlanes=new Plane[6];
        class Sector {public Vector3 center;public GameObject root,treeCollision;public List<Matrix4x4> trees=new List<Matrix4x4>(),rocks=new List<Matrix4x4>();public List<Matrix4x4> crates=new List<Matrix4x4>();public Matrix4x4[] treeArray,rockArray,crateArray;public Matrix4x4[][] treeLods;public int[] treeCounts=new int[6];public byte[] treeLevels;public Bounds vegetationBounds;}
#if (UNITY_WEBGL && !UNITY_EDITOR) || STORM_COMPARE_WEB
        sealed class WebWorldBatch {public Mesh mesh;public Material material;public ShadowCastingMode shadows;public bool receive;public Matrix4x4[] matrices=new Matrix4x4[1023];public int count;}
        readonly Dictionary<(Mesh,Material,ShadowCastingMode,bool),WebWorldBatch> webWorldBatches=new Dictionary<(Mesh,Material,ShadowCastingMode,bool),WebWorldBatch>();
#endif
        void SubmitInstances(Mesh mesh,int sub,Material material,Matrix4x4[] matrices,int count,MaterialPropertyBlock block,ShadowCastingMode shadows,bool receive)
        {
#if (UNITY_WEBGL && !UNITY_EDITOR) || STORM_COMPARE_WEB
            var key=(mesh,material,shadows,receive);
            if(!webWorldBatches.TryGetValue(key,out var batch)){batch=new WebWorldBatch{mesh=mesh,material=material,shadows=shadows,receive=receive};webWorldBatches.Add(key,batch);}
            for(int i=0;i<count;i++){if(batch.count==1023)FlushInstances(batch);batch.matrices[batch.count++]=matrices[i];}
#else
            Graphics.DrawMeshInstanced(mesh,sub,material,matrices,count,block,shadows,receive);
#endif
        }
#if (UNITY_WEBGL && !UNITY_EDITOR) || STORM_COMPARE_WEB
        void FlushInstances(WebWorldBatch batch)
        {
            if(batch.count==0)return;
            if(WebFrameTelemetry.SkipFoliage){batch.count=0;return;}
            Graphics.DrawMeshInstanced(batch.mesh,0,batch.material,batch.matrices,batch.count,null,batch.shadows,batch.receive,0,StormGame.I.cam,LightProbeUsage.Off);batch.count=0;
        }
#endif
        class TerrainTile{public Vector3 center;public Mesh near,far;public MeshFilter filter;}

        public static float Coast(float x,float z)=>IslandLayout.Coast(x,z);
        public static float RoadDistance(float x,float z)=>IslandLayout.RoadDistance(x,z);
        public static float Height(float x,float z)=>StormGame.I&&StormGame.I.IsArena?TeamArena.Floor:IslandLayout.Height(x,z);
        public static Vector3 Ground(float x,float z,float up=0){return new Vector3(x,Height(x,z)+up,z);}
        public Material Mat(string n,Color color,float metallic=0,float smooth=.3f,float glow=0)
        {var m=new Material(Shader.Find("Standard")){name=n,color=color,enableInstancing=true};m.SetFloat("_Metallic",metallic);m.SetFloat("_Glossiness",smooth);if(glow>0){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",color*glow);}ownedMaterials.Add(m);return m;}
        public void Generate(){foreach(var step in GenerateSteps()){} UpdateSectors(Vector3.zero,true);ApplyLighting();}
        public IEnumerable<int> GenerateSteps()
        {
            MapVariant=IslandLayout.MapVariant;districtNames=DistrictNamesFor(MapVariant);Random.InitState(71539+MapVariant*991);foreach(var step in IslandLayout.EnsureSteps())yield return 0;System.Array.Copy(IslandLayout.Centers,districts,25);
            vehicleSpawns.Clear();
            GenerationStage="materials";Color groundTint=MapVariant==1?new Color(.82f,.63f,.34f):MapVariant==2?new Color(.35f,.49f,.29f):new Color(.78f,.74f,.61f);
            concrete=Surface(MapVariant==1?"Sunbaked sandstone":MapVariant==2?"Rainforest plaster":"Salt-weathered plaster",groundTint,0);metal=Surface("Galvanised steel",new Color(.32f,.4f,.42f),3,.65f);dark=Surface("Graphite composite",new Color(.075f,.10f,.12f),3,.15f);
            wood=Surface("Aged cedar grain",new Color(.30f,.205f,.115f),2);rock=Surface("Fractured granite",new Color(.40f,.425f,.38f),0);white=Mat("Ceramic",new Color(.78f,.82f,.78f),.2f,.45f);
            cyan=Mat("Ion cyan",new Color(.06f,.64f,.92f),.5f,.6f,3.5f);gold=Mat("Amber signal",new Color(1,.36f,.045f),.3f,.5f,3);red=Surface("Oxidised red brick",new Color(.52f,.255f,.16f),1);
            leaves=Mat(MapVariant==1?"Desert scrub":MapVariant==2?"Rainforest canopy":"Forest green",MapVariant==1?new Color(.36f,.30f,.10f):MapVariant==2?new Color(.06f,.25f,.07f):new Color(.16f,.29f,.11f));asphalt=Surface(MapVariant==1?"Dust road":"Weathered asphalt",MapVariant==1?new Color(.33f,.24f,.14f):new Color(.18f,.20f,.20f),0);
            architectureMaterials=new[]{concrete,red,Surface("Limestone mouldings",new Color(.63f,.63f,.54f),0),wood,Surface("Terracotta roof",new Color(.44f,.20f,.11f),1),metal,dark,Surface("Interior oak floors",new Color(.40f,.32f,.23f),2)};
            if(MapVariant==1){architectureMaterials[1]=concrete;architectureMaterials[4]=concrete;architectureMaterials[2]=rock;}
            if(MapVariant==2){architectureMaterials[0]=wood;architectureMaterials[1]=wood;architectureMaterials[4]=Surface("Monsoon cedar shingles",new Color(.28f,.27f,.16f),2);architectureMaterials[2]=rock;}
            if(MapVariant==3){architectureMaterials[0]=Surface("Urban white concrete",new Color(.75f,.78f,.8f),0);architectureMaterials[1]=architectureMaterials[0];architectureMaterials[2]=metal;architectureMaterials[3]=metal;architectureMaterials[7]=Surface("Urban concrete floor",new Color(.65f,.68f,.7f),0);architectureMaterials[4]=Surface("Urban asphalt slab",new Color(.3f,.33f,.36f),0);}
            GenerationStage="building templates";models=new BuildingModel[6];for(int i=0;i<6;i++){models[i]=Architecture.Build(i,MapVariant);DetailedTriangles+=models[i].triangles;foreach(var mesh in models[i].near)ownedMeshes.Add(mesh);foreach(var mesh in models[i].medium)ownedMeshes.Add(mesh);foreach(var mesh in models[i].far)ownedMeshes.Add(mesh);yield return 0;}
            buildings=gameObject.AddComponent<BuildingInstances>();buildings.Initialize(models,architectureMaterials);
            GenerationStage="vegetation templates";CreateVegetationMeshes();yield return 0;
            GenerationStage="terrain";foreach(var step in MakeTerrain())yield return 0;MakeOcean();
            GenerationStage="roads";foreach(var step in MakeRoads())yield return 0;
            GenerationStage="towns";for(int d=0;d<districts.Length;d++)foreach(var step in BuildTown(d))yield return 0;
            GenerationStage="wilderness";foreach(var step in PopulateWilderness())yield return 0;
            GenerationStage="static batching";foreach(var sector in sectors){StaticBatchingUtility.Combine(sector.root);yield return 0;}
            GenerationStage="overview";
            int land=0;for(int z=0;z<200;z++)for(int x=0;x<200;x++)if(Height(-3980+x*40,-3980+z*40)>.5f)land++;LandAreaKm2=land*.0016f;
            Debug.Log("STORM_WORLD_READY size=8000x8000m area=64km2 land="+LandAreaKm2.ToString("F2")+"km2 terrainTiles="+TerrainTileCount+" towns=25 buildings="+BuildingCount+" trees="+TreeCount+" templateTriangles="+DetailedTriangles+" districts="+string.Join("|",districtNames));
        }
        Material Surface(string name,Color tint,int pattern,float metallic=0)
        {
            if(VisualLibrary.I)
            {
                string id=name.Contains("roof")?"clay_roof_tiles":name.Contains("brick")?"red_brick":name.Contains("cedar")||name.Contains("oak")?"weathered_brown_planks":name.Contains("granite")||name.Contains("Limestone")?"rock_face_03":name.Contains("asphalt")?"asphalt_02":name.Contains("Dust road")?"dry_ground_rocks":"worn_plaster_wall";
                if(metallic>0||name.Contains("composite"))return Mat(name,tint,metallic,.4f);
                Color color=Color.white;if(id=="worn_plaster_wall")color=MapVariant==1?new Color(1,.88f,.72f):MapVariant==2?new Color(.91f,.96f,.91f):new Color(.97f,.95f,.9f);
                if(MapVariant==3&&name.StartsWith("Urban"))color=tint;
                var surface=VisualLibrary.I.Material(id,color);ownedMaterials.Add(surface);return surface;
            }
            var m=Mat(name,tint,metallic,.23f);const int n=1024;var t=new Texture2D(n,n,TextureFormat.RGB24,true);var normal=new Texture2D(n,n,TextureFormat.RGBA32,true,true);var c=new Color[n*n];var b=new Color[n*n];var heights=new float[n*n];
            for(int y=0;y<n;y++)for(int x=0;x<n;x++){float px=x*.25f,py=y*.25f,grain=Mathf.PerlinNoise(x*.3f,y*.3f)*.06f,noise=Mathf.PerlinNoise(px*.075f,py*.075f)*.22f,value=.7f+noise+grain;
                if(pattern==1){int row=(int)(py/32);float xx=(px+row%2*32)%64;value=py%32<3||xx<3?.43f:value+(Mathf.PerlinNoise(px/64,py/32)-.5f)*.25f;}
                if(pattern==2)value=.6f+Mathf.PerlinNoise(px*.38f,py*.009f)*.32f+Mathf.Sin(px*.5f+Mathf.Sin(py*.03f))*.06f+grain*.4f;if(pattern==3)value=.82f+Mathf.Sin(py*2)*.045f+grain*.5f;heights[y*n+x]=value;c[y*n+x]=new Color(value,value,value);}
            for(int y=0;y<n;y++)for(int x=0;x<n;x++){float dx=heights[y*n+(x+1)%n]-heights[y*n+(x+n-1)%n],dy=heights[((y+1)%n)*n+x]-heights[((y+n-1)%n)*n+x];Vector3 v=new Vector3(-dx*2,-dy*2,1).normalized;b[y*n+x]=new Color(v.x*.5f+.5f,v.y*.5f+.5f,v.z*.5f+.5f,v.x*.5f+.5f);}
            t.name=name+" albedo";t.SetPixels(c);t.Apply();t.anisoLevel=16;t.filterMode=FilterMode.Trilinear;t.wrapMode=TextureWrapMode.Repeat;normal.name=name+" normal";normal.SetPixels(b);normal.Apply();normal.anisoLevel=16;normal.filterMode=FilterMode.Trilinear;normal.wrapMode=TextureWrapMode.Repeat;m.mainTexture=t;m.SetTexture("_BumpMap",normal);m.EnableKeyword("_NORMALMAP");m.SetFloat("_BumpScale",.28f);return m;
        }
        IEnumerable<int> MakeTerrain()
        {
            var mat=new Material(Shader.Find("Stormfall/Ground"));ownedMaterials.Add(mat);mat.SetFloat("_MapVariant",MapVariant);if(VisualLibrary.I)VisualLibrary.I.ApplyGround(mat,MapVariant);
            for(int z=0;z<16;z++)for(int x=0;x<16;x++){float wx=-HalfSize+x*500,wz=-HalfSize+z*500;var go=new GameObject("Terrain sector "+x+" "+z);go.transform.SetParent(transform);go.transform.position=new Vector3(wx,0,wz);
                Mesh near=TerrainMesh(wx,wz,65),far=TerrainMesh(wx,wz,33);var mf=go.AddComponent<MeshFilter>();mf.sharedMesh=near;go.AddComponent<MeshRenderer>().sharedMaterial=mat;go.AddComponent<MeshCollider>().sharedMesh=near;
                terrainTiles.Add(new TerrainTile{center=new Vector3(wx+250,0,wz+250),near=near,far=far,filter=mf});TerrainTileCount++;var root=new GameObject("Streamed sector "+x+" "+z);root.transform.SetParent(transform);sectors.Add(new Sector{center=new Vector3(wx+250,0,wz+250),root=root});yield return 0;}
        }
        Mesh TerrainMesh(float wx,float wz,int n)
        {
            var v=new List<Vector3>();var normals=new List<Vector3>();var uv=new List<Vector2>();var tris=new List<int>();float step=500f/(n-1);
            for(int z=0;z<n;z++)for(int x=0;x<n;x++){float xx=wx+x*step,zz=wz+z*step;v.Add(new Vector3(x*step,Height(xx,zz),z*step));normals.Add(new Vector3(Height(xx-2,zz)-Height(xx+2,zz),4,Height(xx,zz-2)-Height(xx,zz+2)).normalized);uv.Add(new Vector2(xx,zz)*.05f);int id=z*n+x;if(x<n-1&&z<n-1)tris.AddRange(new[]{id,id+n,id+1,id+1,id+n,id+n+1});}
            for(int edge=0;edge<4;edge++)for(int i=0;i<n-1;i++){int a=edge==0?i:edge==1?(n-1)*n+i:edge==2?i*n:i*n+n-1,b=a+(edge<2?1:n),k=v.Count;v.AddRange(new[]{v[a],v[b],v[a]-Vector3.up*15,v[b]-Vector3.up*15});normals.AddRange(new[]{normals[a],normals[b],normals[a],normals[b]});uv.AddRange(new[]{uv[a],uv[b],uv[a],uv[b]});tris.AddRange(new[]{k,k+1,k+2,k+1,k+3,k+2,k+2,k+1,k,k+2,k+3,k+1});}
            var m=new Mesh{name="500m terrain "+n};m.SetVertices(v);m.SetNormals(normals);m.SetUVs(0,uv);m.SetTriangles(tris,0);m.RecalculateBounds();m.RecalculateTangents();ownedMeshes.Add(m);return m;
        }
        void MakeOcean(){WaterSceneSurface.Create(transform,MapVariant);}
        Sector SectorAt(Vector3 p){int x=Mathf.Clamp((int)((p.x+HalfSize)/500),0,15),z=Mathf.Clamp((int)((p.z+HalfSize)/500),0,15);return sectors[z*16+x];}
        void MeshObject(string name,Mesh mesh,Material mat,Transform parent,Vector3 position,bool solid=false){ownedMeshes.Add(mesh);var go=new GameObject(name);go.transform.SetParent(parent,false);go.transform.localPosition=position;go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=mat;if(solid&&mesh.vertexCount>0)go.AddComponent<MeshCollider>().sharedMesh=mesh;}
        IEnumerable<int> MakeRoads()
        {
            // WebGL uses conventional depth: centimetre-separated coplanar
            // surfaces still fight at range, even with perfectly matched LOD.
            var roadShader=Resources.Load<Shader>("Stormfall/RoadOverlay");
            if(!roadShader)throw new System.InvalidOperationException("Missing road depth-overlay shader");
            asphalt.shader=roadShader;
            var roadPaint=new Material(white){name="Depth-stable road markings",shader=roadShader,renderQueue=2002};
            roadPaint.SetFloat("_DepthBias",-2);roadPaint.SetFloat("_DepthUnits",-4);ownedMaterials.Add(roadPaint);
            var roads=new Dictionary<Sector,MeshDraft>();var markings=new Dictionary<Sector,MeshDraft>();
            foreach(var route in IslandLayout.Roads)for(int i=0;i<route.points.Count-1;i++)
            {
                if(i%32==0)yield return 0;Vector3 a=route.points[i],b=route.points[i+1];Sector sector=SectorAt(a);
                if(!roads.ContainsKey(sector)){roads[sector]=new MeshDraft();markings[sector]=new MeshDraft();}
                Vector3 da=route.points[Mathf.Min(i+1,route.points.Count-1)]-route.points[Mathf.Max(0,i-1)],db=route.points[Mathf.Min(i+2,route.points.Count-1)]-a;da.y=db.y=0;
                Vector3 ra=Vector3.Cross(Vector3.up,da.normalized),rb=Vector3.Cross(Vector3.up,db.normalized);
                Vector3 P(Vector3 c,Vector3 r,float side,float up=.16f){Vector3 v=c+r*side;return Ground(v.x,v.z,up);}
                float half=route.width*.5f;
                RoadSurface.Quad(roads[sector],P(a,ra,-half),P(b,rb,-half),P(b,rb,half),P(a,ra,half));
                if(route.district<0){if(i%3==0)RoadSurface.Quad(markings[sector],P(a,ra,-.075f),P(b,rb,-.075f),P(b,rb,.075f),P(a,ra,.075f),.065f);
                    for(int side=-1;side<=1;side+=2)RoadSurface.Quad(markings[sector],P(a,ra,side*(half-.3f)-.065f),P(b,rb,side*(half-.3f)-.065f),P(b,rb,side*(half-.3f)+.065f),P(a,ra,side*(half-.3f)+.065f),.065f);}
            }
            // Road strips stay visible beyond the architecture streaming radius.
            foreach(var kv in roads){var mesh=kv.Value.Finish("Road strip");PreserveRoadTerrain(mesh.bounds);MeshObject("Terrain-following curved road",mesh,asphalt,transform,Vector3.zero);MeshObject("Road markings",markings[kv.Key].Finish("Markings"),roadPaint,transform,Vector3.zero);yield return 0;}
        }
        void PreserveRoadTerrain(Bounds bounds)
        {
            // Road polygons follow the 65x65 collision grid. Preserve that grid
            // on road tiles so the coarser distant surface cannot cover them.
            int x0=Mathf.Clamp(Mathf.FloorToInt((bounds.min.x+HalfSize)/500),0,15),x1=Mathf.Clamp(Mathf.FloorToInt((bounds.max.x+HalfSize)/500),0,15);
            int z0=Mathf.Clamp(Mathf.FloorToInt((bounds.min.z+HalfSize)/500),0,15),z1=Mathf.Clamp(Mathf.FloorToInt((bounds.max.z+HalfSize)/500),0,15);
            for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++)
            {
                var tile=terrainTiles[z*16+x];if(tile.far==tile.near)continue;
                ownedMeshes.Remove(tile.far);Destroy(tile.far);tile.far=tile.near;RoadTerrainTiles++;
            }
        }
        IEnumerable<int> BuildTown(int district)
        {
            foreach(var plot in IslandLayout.Plots)if(plot.district==district)
            {
                Vector3 p=plot.position;Quaternion r=plot.Rotation;BuildHouse(p,plot.style,r);
                var stone=new MeshDraft();Sector sector=SectorAt(p);
                // Short irregular courtyards and individual front paths, never a town-sized platform.
                stone.Box(p+r*new Vector3(1.625f,.04f,-10),new Vector3(2.1f,.08f,7),r);
                if(Random.value<.55f){float side=Random.value<.5f?-1:1,length=Random.Range(7f,16f);Vector3 c=p+r*new Vector3(side*13,.55f,Random.Range(-2f,3f));
                    stone.Box(c,new Vector3(.25f,1.1f,length),r);AddOrientedObstacle(c,new Vector2(.25f,length),r);
                    for(float z=-length/2;z<=length/2;z+=3.5f)stone.Box(c+r*new Vector3(0,.12f,z),new Vector3(.44f,1.34f,.44f),r);}
                for(int k=0;k<2;k++){Vector3 crate=p+r*new Vector3(-9+k*1.2f,0,5);AddYardCrate(sector,crate,r);}
                MeshObject("Individual paths and courtyard",stone.Finish("Courtyard"),architectureMaterials[2],sector.root.transform,Vector3.zero,true);yield return 0;
            }
            var steel=new MeshDraft(true);var lamps=new MeshDraft();var street=IslandLayout.Streets[district];
            for(int i=7;i<street.points.Count-7;i+=11){Vector3 p=street.points[i],d=street.points[i+1]-p;Vector3 side=Vector3.Cross(Vector3.up,d.normalized);p+=side*(street.width*.5f+1.8f);p=Ground(p.x,p.z);
                steel.Beam(p,p+Vector3.up*6.5f,.075f,10);steel.Beam(p+Vector3.up*6.5f,p+Vector3.up*6.5f-side*1.6f,.06f,8);lamps.Box(p+Vector3.up*6.4f-side*1.6f,new Vector3(.7f,.12f,.4f));}
            Sector s=SectorAt(IslandLayout.Deployments[district]);MeshObject("Curved street lamp frames",steel.Finish("Lamps"),metal,s.root.transform,Vector3.zero,true);MeshObject("Street lights",lamps.Finish("Lenses"),gold,s.root.transform,Vector3.zero,true);
            BuildLandmark(district);
        }
        void BuildLandmark(int district)
        {
            Vector3 p=IslandLayout.Landmarks[district];var steel=new MeshDraft(true);var masonry=new MeshDraft(true);var signal=new MeshDraft(true);
            if(MapVariant!=0){BuildBiomeLandmark(district,p,steel,masonry,signal);}
            else if(district%5==0){ // Water tower with diagonal trusses, ladder and service deck.
                for(int a=-1;a<=1;a+=2)for(int b=-1;b<=1;b+=2){Vector3 foot=p+new Vector3(a*5,0,b*5),top=p+new Vector3(a*3,24,b*3);steel.Beam(foot,top,.18f,12);for(int level=0;level<3;level++){steel.Beam(p+new Vector3(a*4,level*7,b*4),p+new Vector3(-a*4,(level+1)*7,b*4),.09f,8);}}
                steel.Beam(p+Vector3.up*23,p+Vector3.up*31,6,32);masonry.Ellipsoid(p+Vector3.up*31,new Vector3(6,2,6),6,24);signal.Beam(p+Vector3.up*24,p+Vector3.up*24.2f,6.1f,32);
                for(int rung=0;rung<65;rung++)steel.Beam(p+new Vector3(-.4f,rung*.4f,-6.1f),p+new Vector3(.4f,rung*.4f,-6.1f),.025f,6);
            }
            else if(district%5==1){ // Grain silos: rolled seams and sloping caps.
                for(int i=0;i<3;i++){Vector3 q=p+Vector3.right*i*9;steel.Beam(q,q+Vector3.up*17,3.8f,32);masonry.Beam(q+Vector3.up*17,q+Vector3.up*20,3.8f,24,.06f);for(int ring=1;ring<10;ring++)signal.Beam(q+Vector3.up*ring*1.7f,q+Vector3.up*(ring*1.7f+.07f),3.85f,32);}
            }
            else if(district%5==2){ // Factory chimney and ribbed machinery.
                masonry.Beam(p,p+Vector3.up*37,2.8f,32,1.5f);for(int ring=0;ring<7;ring++)steel.Beam(p+Vector3.up*(ring*5+1),p+Vector3.up*(ring*5+1.2f),2.8f-ring*.17f,32);
                for(int i=0;i<4;i++)steel.Box(p+new Vector3(10+i*6,2,0),new Vector3(5,4,9));
            }
            else if(district%5==3){ // Freight gantry: trusses and suspended hook.
                for(int side=-1;side<=1;side+=2){steel.Box(p+new Vector3(side*14,13,0),new Vector3(1.2f,26,1.2f));for(int i=0;i<5;i++)signal.Beam(p+new Vector3(side*14,i*5,-2),p+new Vector3(side*14,(i+1)*5,2),.14f,8);}
                steel.Box(p+Vector3.up*26,new Vector3(34,1.5f,3));steel.Beam(p+new Vector3(6,25,0),p+new Vector3(6,6,0),.065f,8);masonry.Box(p+new Vector3(6,5.5f,0),new Vector3(.8f,1,.8f));
            }
            else { // Communications tower with actual parabolic dish strips.
                for(int side=-1;side<=1;side+=2)steel.Beam(p+new Vector3(side*5,0,0),p+Vector3.up*29,.22f,10);
                steel.Beam(p+new Vector3(0,0,5),p+Vector3.up*29,.22f,10);for(int i=0;i<14;i++)steel.Beam(p+new Vector3(-4+i*.25f,i*2,0),p+new Vector3(4-i*.25f,i*2+2,0),.07f,8);
                for(int i=0;i<48;i++){float a=i*Mathf.PI*2/48,b=(i+1)*Mathf.PI*2/48;for(int r=0;r<8;r++){float r0=r*.6f,r1=(r+1)*.6f;System.Func<float,float,Vector3> point=(rad,angle)=>p+new Vector3(Mathf.Cos(angle)*rad,26+Mathf.Sin(angle)*rad,rad*rad*.12f);masonry.Quad(point(r0,a),point(r1,a),point(r1,b),point(r0,b));masonry.Quad(point(r0,b),point(r1,b),point(r1,a),point(r0,a));}}
                signal.Beam(p+new Vector3(0,26,0),p+new Vector3(0,26,4),.09f,12);
            }
            Sector sector=SectorAt(p);MeshObject("District landmark steel",steel.Finish("Landmark structural detail"),metal,sector.root.transform,Vector3.zero,true);MeshObject("District landmark masonry",masonry.Finish("Landmark silhouette"),concrete,sector.root.transform,Vector3.zero,true);MeshObject("District landmark accents",signal.Finish("Landmark accents"),MapVariant==3?dark:MapVariant==2?wood:MapVariant==1?metal:red,sector.root.transform,Vector3.zero,true);
            // Register only ground-level solids: leave gateways and gantries traversable.
            RegisterLandmarkFootprints(district,p);
        }
        void AddYardCrate(Sector sector,Vector3 position,Quaternion rotation)
        {
            sector.crates.Add(Matrix4x4.TRS(position,rotation,Vector3.one));
            // All parts use the same model coordinates as the instanced renderer.
            var parts=scannedCrate.lods[0].parts;var bounds=new Bounds();bool found=false;
            foreach(var part in parts)if(part.mesh&&part.mesh.vertexCount>0){if(!found){bounds=part.mesh.bounds;found=true;}else bounds.Encapsulate(part.mesh.bounds);}
            if(!found)return;
            var go=new GameObject("Yard crate collision");go.transform.SetParent(sector.root.transform);go.transform.SetPositionAndRotation(position,rotation);
            var collider=go.AddComponent<BoxCollider>();collider.center=bounds.center;collider.size=bounds.size;
            AddOrientedObstacle(position+rotation*bounds.center,new Vector2(bounds.size.x,bounds.size.z),rotation);
        }
        void RegisterLandmarkFootprints(int district,Vector3 p)
        {
            void Block(float x,float z,float width,float depth)=>AddOrientedObstacle(p+new Vector3(x,0,z),new Vector2(width,depth),Quaternion.identity);
            if(MapVariant==3){Block(0,0,12,12);return;}
            if(MapVariant==1){
                if(district%3==0)Block(0,0,12,12);
                else if(district%3==1){for(int i=0;i<5;i++)Block((i-2)*7,Mathf.Sin(i)*5,4.6f,4.6f);}
                else{for(int x=-2;x<=2;x++)for(int z=-1;z<=1;z++)Block(x*7,z*8,.28f,.28f);Block(0,15,.44f,.44f);}
                return;
            }
            if(MapVariant==2){
                if(district%3==0)Block(0,0,20,20);
                else if(district%3==1){for(int x=-1;x<=1;x+=2)for(int z=-1;z<=1;z+=2)Block(x*4,z*4,.48f,.48f);}
                else{Block(-6,0,3.5f,4.5f);Block(6,0,3.5f,4.5f);}
                return;
            }
            switch(district%5){
                case 0:for(int x=-1;x<=1;x+=2)for(int z=-1;z<=1;z+=2)Block(x*5,z*5,.7f,.7f);break;
                case 1:for(int i=0;i<3;i++)Block(i*9,0,7.6f,7.6f);break;
                case 2:Block(0,0,5.6f,5.6f);for(int i=0;i<4;i++)Block(10+i*6,0,5,9);break;
                case 3:Block(-14,0,1.2f,1.2f);Block(14,0,1.2f,1.2f);break;
                case 4:Block(-5,0,.8f,.8f);Block(5,0,.8f,.8f);Block(0,5,.8f,.8f);break;
            }
        }
        void BuildBiomeLandmark(int district,Vector3 p,MeshDraft steel,MeshDraft stone,MeshDraft accents)
        {
            if(MapVariant==3){
                float h=district%3==0?54:district%3==1?32:21;
                stone.Box(p+Vector3.up*(h*.5f),new Vector3(12,h,12));
                for(int f=1;f<h/3;f++){steel.Box(p+new Vector3(0,f*3,0),new Vector3(12.3f,.22f,12.3f));for(int side=-1;side<=1;side+=2)accents.Box(p+new Vector3(side*6.04f,f*3+1.3f,0),new Vector3(.04f,1.8f,9));}
                steel.Box(p+Vector3.up*(h+1),new Vector3(6,2,5));
                return;
            }
            if(MapVariant==1){
                if(district%3==0){ // Desert watch fort: stepped masonry and crenellated tower.
                    for(int tier=0;tier<4;tier++)stone.Box(p+Vector3.up*(tier*4+2),new Vector3(12-tier*1.4f,4,12-tier*1.4f));
                    for(int x=-1;x<=1;x++)for(int z=-1;z<=1;z++)if(x!=0||z!=0)stone.Box(p+new Vector3(x*3.6f,17,z*3.6f),new Vector3(1.2f,2,1.2f));
                }else if(district%3==1){ // Wind-eroded monumental pillars.
                    for(int i=0;i<5;i++){Vector3 q=p+new Vector3((i-2)*7,0,Mathf.Sin(i)*5);stone.Beam(q,q+Vector3.up*(13+i*2),2.3f,7,1.5f);stone.Box(q+Vector3.up*(13+i*2),new Vector3(5,1.4f,5));}
                }else{ // Solar field, low silhouette with service mast.
                    for(int x=-2;x<=2;x++)for(int z=-1;z<=1;z++){Vector3 q=p+new Vector3(x*7,0,z*8);steel.Beam(q,q+Vector3.up*3,.14f,8);accents.Box(q+Vector3.up*3,new Vector3(5.5f,.16f,5),Quaternion.Euler(24,0,0));}
                    steel.Beam(p+new Vector3(0,0,15),p+new Vector3(0,19,15),.22f,12);
                }
            }else{
                if(district%3==0){ // Stepped rainforest shrine.
                    for(int tier=0;tier<6;tier++)stone.Box(p+Vector3.up*(tier*1.4f+.7f),new Vector3(20-tier*2.5f,1.4f,20-tier*2.5f));
                    stone.Beam(p+Vector3.up*8,p+Vector3.up*17,2.5f,6,.3f);
                }else if(district%3==1){ // Timber canopy lookout with a broad rain roof.
                    for(int x=-1;x<=1;x+=2)for(int z=-1;z<=1;z+=2){Vector3 q=p+new Vector3(x*4,0,z*4);accents.Beam(q,q+Vector3.up*19,.24f,8);accents.Beam(q+Vector3.up*3,p+new Vector3(-x*4,14,z*4),.12f,8);}
                    accents.Box(p+Vector3.up*15,new Vector3(10,.35f,10));
                    for(int side=-1;side<=1;side+=2)accents.Box(p+new Vector3(0,20,side*3),new Vector3(12,.2f,7),Quaternion.Euler(side*32,0,0));
                }else{ // Ruined stone gateway.
                    for(int side=-1;side<=1;side+=2){stone.Box(p+new Vector3(side*6,6,0),new Vector3(3,12,4));for(int i=0;i<5;i++)stone.Box(p+new Vector3(side*6,i*2.5f,0),new Vector3(3.5f,.45f,4.5f));}
                    stone.Box(p+Vector3.up*12,new Vector3(16,2,4));stone.Box(p+Vector3.up*14,new Vector3(12,2,3));
                }
            }
        }
        void BuildHouse(Vector3 p,int style,Quaternion rotation)
        {
            var m=models[style];var root=new GameObject("Enterable "+new[]{"cottage","villa","apartment","workshop","townhouse","tenement"}[style]);root.transform.SetParent(SectorAt(p).root.transform);root.transform.SetPositionAndRotation(p,rotation);
            buildings.Register(style,p,rotation);
            root.AddComponent<BuildingTraversal>().windows=m.windows;
            foreach(var bounds in m.collision){var col=root.AddComponent<BoxCollider>();col.center=bounds.center;col.size=bounds.size;if(bounds.size.y>.45f){Vector3 q=p+rotation*bounds.center;AddOrientedObstacle(q,new Vector2(bounds.size.x,bounds.size.z),rotation);}}
            float width=style==3?21:style==2||style==5?17:13,depth=style==3?15:12;int bays=Mathf.RoundToInt(width/3.4f);float door=-width/2+(bays/2+.5f)*width/bays;
            foreach(var q in m.loot){var point=p+rotation*q;lootSpots.Add(point);lootAnchors.Add(new LootAnchor{position=point,rotation=rotation,groundFloor=q.y<2,entry=p+rotation*new Vector3(door,.25f,-depth/2-3),inside=p+rotation*new Vector3(door,.25f,-depth/2+1.5f),hasStairs=style==1||style==2||style==4||style==5,stairEntry=p+rotation*new Vector3(-width/2+1,.24f,-depth/2+.6f),stairExit=p+rotation*new Vector3(-width/2+1,3.31f,3.4f)});}buildingPositions.Add(p);BuildingCount++;
        }
        void AddObstacle(Rect r)=>AddOrientedObstacle(new Vector3(r.center.x,0,r.center.y),r.size,Quaternion.identity);
        void AddOrientedObstacle(Vector3 center,Vector2 size,Quaternion rotation)
        {
            Vector3 x=rotation*Vector3.right*size.x*.5f,z=rotation*Vector3.forward*size.y*.5f;Vector2 extent=new Vector2(Mathf.Abs(x.x)+Mathf.Abs(z.x),Mathf.Abs(x.z)+Mathf.Abs(z.z));
            Rect r=new Rect(new Vector2(center.x,center.z)-extent,extent*2);obstacles.Add(r);var footprint=new Footprint{center=center,half=size*.5f,inverse=Quaternion.Inverse(rotation)};
            for(int iz=Mathf.FloorToInt(r.yMin/32);iz<=Mathf.FloorToInt(r.yMax/32);iz++)for(int ix=Mathf.FloorToInt(r.xMin/32);ix<=Mathf.FloorToInt(r.xMax/32);ix++){var key=new Vector2Int(ix,iz);if(!obstacleCells.TryGetValue(key,out var list)){list=new List<Footprint>();obstacleCells[key]=list;}list.Add(footprint);}
        }
        void CreateVegetationMeshes()
        {
            scannedTree=VisualLibrary.I.Model(MapVariant==1?"quiver_tree_01":MapVariant==2?"island_tree_02":"island_tree_01");scannedCrate=VisualLibrary.I.Model("wooden_crate_01");
            var stone=new MeshDraft();stone.Ellipsoid(new Vector3(0,.55f,0),new Vector3(1.7f,1.25f,1.5f),18,28,.65f);boulderMesh=stone.Finish("Eroded granite boulder");ownedMeshes.Add(boulderMesh);
        }
        Texture2D LeafTexture()
        {
            const int n=1024;var t=new Texture2D(n,n,TextureFormat.RGBA32,true);var pixels=new Color[n*n];
            // Keep transparent texels leaf-coloured so filtered edges cannot turn black.
            Color edge=MapVariant==1?new Color(.37f,.26f,.066f,0):MapVariant==2?new Color(.05f,.27f,.062f,0):new Color(.166f,.315f,.087f,0);
            for(int i=0;i<pixels.Length;i++)pixels[i]=edge;
            for(int i=0;i<150;i++){float cx=Random.Range(96,928),cy=Random.Range(96,928),r=Random.Range(24,72),shade=Random.Range(.78f,1f);if(new Vector2(cx-512,cy-512).magnitude>424)continue;
                for(int y=Mathf.Max(0,(int)(cy-r));y<Mathf.Min(n,cy+r);y++)for(int x=Mathf.Max(0,(int)(cx-r));x<Mathf.Min(n,cx+r);x++){
                    float d=new Vector2((x-cx)*.7f,y-cy).magnitude,alpha=Mathf.Clamp01((r-d)*.5f);if(alpha<=pixels[y*n+x].a)continue;
                    float vein=1-.12f*Mathf.Exp(-Mathf.Abs(x-cx)*.25f),v=shade*vein*(.85f+.15f*(1-d/r));pixels[y*n+x]=MapVariant==1?new Color(.45f*v,.31f*v,.08f*v,alpha):MapVariant==2?new Color(.06f*v,.32f*v,.075f*v,alpha):new Color(.20f*v,.38f*v,.105f*v,alpha);}}
            t.SetPixels(pixels);t.Apply();
            // Preserve cutout coverage across mips instead of losing the canopy at distance.
            int covered=0;foreach(var pixel in pixels)if(pixel.a>=.45f)covered++;float coverage=covered/(float)pixels.Length;
            for(int mip=1;mip<t.mipmapCount;mip++)
            {
                var level=t.GetPixels(mip);var histogram=new int[256];foreach(var pixel in level)histogram[Mathf.Clamp(Mathf.RoundToInt(pixel.a*255),0,255)]++;
                int target=Mathf.Max(1,Mathf.RoundToInt(level.Length*coverage)),sum=0,threshold=255;
                for(;threshold>0;threshold--){sum+=histogram[threshold];if(sum>=target)break;}
                float scale=Mathf.Clamp(.45f/Mathf.Max(1f/255,threshold/255f),.5f,4);
                for(int i=0;i<level.Length;i++)level[i].a=Mathf.Clamp01(level[i].a*scale);t.SetPixels(level,mip);
            }
            t.Apply(false,true);t.wrapMode=TextureWrapMode.Clamp;t.anisoLevel=16;t.filterMode=FilterMode.Trilinear;return t;
        }
        Mesh[] TreeModel(int leavesCount)
        {
            var trunk=new MeshDraft();var crown=new MeshDraft();trunk.Beam(Vector3.zero,new Vector3(.25f,7,0),.33f,10,.08f);
            for(int i=0;i<12;i++){float a=i*2.4f;Vector3 tip=new Vector3(Mathf.Cos(a)*2.5f,4+i*.28f,Mathf.Sin(a)*2.5f);if(leavesCount>12)trunk.Beam(new Vector3(.1f,2.5f+i*.27f,0),tip,.10f,7,.015f);}
            var random=new System.Random(771);for(int i=0;i<leavesCount;i++){float a=(float)random.NextDouble()*Mathf.PI*2,r=Mathf.Sqrt((float)random.NextDouble())*3.5f;Vector3 p=new Vector3(Mathf.Cos(a)*r,5.8f+(float)random.NextDouble()*2.5f-r*.24f,Mathf.Sin(a)*r);float size=Mathf.Clamp(1.05f*Mathf.Sqrt((MapVariant==2?150f:100f)/leavesCount),1.05f,3.1f),yaw=(float)random.NextDouble()*Mathf.PI*2;crown.Leaf(p,new Vector3(Mathf.Cos(yaw),0,Mathf.Sin(yaw))*size,new Vector3(.2f,1,.1f)*size);}
            return new[]{trunk.Finish("Branching broadleaf trunk "+leavesCount),crown.Finish("Wind animated leaf clusters "+leavesCount)};
        }
        Mesh[] CactusModel(int count)
        {var trunk=new MeshDraft();var crown=new MeshDraft();trunk.Beam(Vector3.zero,Vector3.up*4.2f,.38f,10,.12f);trunk.Beam(new Vector3(.0f,2.1f,0),new Vector3(1.15f,2.8f,0),.22f,8,.1f);trunk.Beam(new Vector3(0,2.7f,0),new Vector3(-.9f,3.25f,0),.2f,8,.1f);for(int i=0;i<8;i++){float a=i*Mathf.PI/4;Vector3 p=new Vector3(Mathf.Cos(a)*1.6f,4.4f+Mathf.Sin(a)*.45f,Mathf.Sin(a)*1.6f);crown.Leaf(p,new Vector3(.22f,.08f,.05f),new Vector3(.12f,.12f,.12f));}return new[]{trunk.Finish("Desert saguaro trunk "+count),crown.Finish("Desert cactus ribs "+count)};}
        IEnumerable<int> PopulateWilderness()
        {
            foreach(var s in sectors){for(int i=0;i<500;i++){if(i%50==0)yield return 0;float x=s.center.x+Random.Range(-248,248),z=s.center.z+Random.Range(-248,248);Vector3 p=Ground(x,z);
                    if(p.y<4||Coast(x,z)>-80||RoadDistance(x,z)<17||Blocked(p,5))continue;
                    bool yard=false;foreach(var plot in IslandLayout.Plots)if((plot.position-p).sqrMagnitude<23*23){yard=true;break;}if(yard)continue;
                    if(i%13==0){s.rocks.Add(Matrix4x4.TRS(p,Quaternion.Euler(0,Random.Range(0,360),0),Vector3.one*Random.Range(1.2f,3.8f)));continue;}
                    if(Random.value>IslandLayout.ForestDensity(x,z)||Mathf.Abs(Height(x+4,z)-Height(x-4,z))>5)continue;
                    s.trees.Add(Matrix4x4.TRS(p,Quaternion.Euler(0,Random.Range(0,360),0),Vector3.one*Random.Range(.9f,2.1f)));TreeCount++;}s.treeArray=s.trees.ToArray();s.rockArray=s.rocks.ToArray();s.crateArray=s.crates.ToArray();
                s.treeLods=new Matrix4x4[6][];for(int lod=0;lod<6;lod++)s.treeLods[lod]=new Matrix4x4[s.treeArray.Length];s.treeLevels=new byte[s.treeArray.Length];
                s.vegetationBounds=new Bounds(s.center+Vector3.up*160,new Vector3(550,440,550));}
        }
        void Update()
        {long start=FrameCosts.Begin();try{SubmitWorld();}finally{FrameCosts.End(start,ref FrameCosts.World);}}
        void SubmitWorld()
        {
            var g=StormGame.I;if(!g||!g.cam||g.IsArena||g.MenuShowsArena)return;Vector3 focus=g.player?g.player.transform.position:g.cam.transform.position;sectorTimer-=Time.unscaledDeltaTime;if(sectorTimer<=0){sectorTimer=.35f;UpdateSectors(focus,false);}
            var camera=g.cam;Vector3 eye=camera.transform.position;
            float projectionScale=(camera.targetTexture?camera.targetTexture.height:Screen.height)/(2*Mathf.Tan(camera.fieldOfView*Mathf.Deg2Rad*.5f));
            GeometryUtility.CalculateFrustumPlanes(camera,viewPlanes);
            float nearPixels=UltraRender.Extreme?520:640,midPixels=UltraRender.Extreme?165:200,farPixels=UltraRender.Extreme?38:46;
            int sectorIndex=0;bool scoped=g.player&&g.player.IsScoped;
            foreach(var s in sectors)
            {
                Vector3 delta=s.center-eye;delta.y=0;float distance=delta.magnitude;if(distance>4200)continue;
                // Offscreen near sectors can still cast visible shadows.
                if(distance>QualitySettings.shadowDistance+400&&!GeometryUtility.TestPlanesAABB(viewPlanes,s.vegetationBounds))continue;
                // Trees are static, so LOD selection only follows the camera: refresh a third of
                // the sectors per frame; scoped aiming keeps the original per-frame guarantee.
                if(scoped||sectorIndex%3==Time.frameCount%3)
                {
                    sectorIndex++;
                    System.Array.Clear(s.treeCounts,0,s.treeCounts.Length);
                    for(int i=0;i<s.treeArray.Length;i++)
                    {
                        Vector3 position=s.treeArray[i].GetColumn(3);float realDistance=Vector3.Distance(position,eye);
                        float height=scannedTree.height*s.treeArray[i].GetColumn(1).magnitude;Vector3 center=position+Vector3.up*height*.5f;bool visible=true;
                        for(int plane=0;plane<6;plane++)if(viewPlanes[plane].GetDistanceToPoint(center)<-height*.85f){visible=false;break;}
                        // Use canopy-preserving shadow meshes instead of repeating the full
                        // near tree in every cascade. Close shadows retain the middle LOD.
                        if(realDistance<QualitySettings.shadowDistance+height*2)
                        {
                            int shadowLevel=realDistance<25?5:4;s.treeLods[shadowLevel][s.treeCounts[shadowLevel]++]=s.treeArray[i];
                        }
                        if(!visible)continue;
                        // Match mesh complexity to actual projected size, including tree scale,
                        // scoped FOV and internal resolution. Preserve a hysteresis band.
                        float pixels=height*projectionScale/Mathf.Max(1,realDistance);int previous=s.treeLevels[i];
                        float nearLimit=nearPixels*(previous==0?.92f:1.08f),midLimit=midPixels*(previous<2?.92f:1.08f),farLimit=farPixels*(previous<3?.92f:1.08f);
                        int level=pixels>nearLimit?0:pixels>midLimit?1:pixels>farLimit?2:3;s.treeLevels[i]=(byte)level;s.treeLods[level][s.treeCounts[level]++]=s.treeArray[i];
                    }
                }
                else sectorIndex++;
                var shadows=distance<QualitySettings.shadowDistance+350?ShadowCastingMode.On:ShadowCastingMode.Off;
                for(int lod=0;lod<4;lod++)if(s.treeCounts[lod]>0)
                {
                    var matrices=s.treeLods[lod];int count=s.treeCounts[lod];
                    if(lod==3&&scannedTree.impostor!=null)SubmitInstances(scannedTree.impostor.mesh,0,scannedTree.impostor.material,matrices,count,null,ShadowCastingMode.Off,true);
                    else foreach(var part in scannedTree.lods[lod].parts)SubmitInstances(part.mesh,0,part.material,matrices,count,null,ShadowCastingMode.Off,true);
                }
                if(s.treeCounts[4]>0)foreach(var part in scannedTree.lods[2].parts)SubmitInstances(part.mesh,0,part.material,s.treeLods[4],s.treeCounts[4],null,ShadowCastingMode.ShadowsOnly,false);
                if(s.treeCounts[5]>0)foreach(var part in scannedTree.lods[1].parts)SubmitInstances(part.mesh,0,part.material,s.treeLods[5],s.treeCounts[5],null,ShadowCastingMode.ShadowsOnly,false);
                if(s.crateArray.Length>0&&distance<1400)foreach(var part in scannedCrate.lods[distance<200?0:distance<600?1:2].parts)SubmitInstances(part.mesh,0,part.material,s.crateArray,s.crateArray.Length,null,shadows,true);
                if(s.rockArray.Length>0&&distance<2000)SubmitInstances(boulderMesh,0,rock,s.rockArray,s.rockArray.Length,null,shadows,true);
            }
#if (UNITY_WEBGL && !UNITY_EDITOR) || STORM_COMPARE_WEB
            foreach(var batch in webWorldBatches.Values)FlushInstances(batch);
#endif
        }
        public void UpdateSectors(Vector3 p,bool force)
        {
            Vector3 eye=StormGame.I&&StormGame.I.cam?StormGame.I.cam.transform.position:p;
            ActiveSectors=0;foreach(var s in sectors){Vector3 delta=s.center-p;delta.y=0;float d=delta.magnitude;Vector3 viewDelta=s.center-eye;viewDelta.y=0;bool visible=d<1550||viewDelta.sqrMagnitude<(UltraRender.Extreme?3200*3200:2600*2600);if(!visible&&StormGame.I!=null)foreach(var a in StormGame.I.actors)if(a&&!a.dead&&(a.transform.position-s.center).sqrMagnitude<420*420){visible=true;break;}if(s.root.activeSelf!=visible)s.root.SetActive(visible);if(visible)ActiveSectors++;
                bool collision=d<650&&(!StormGame.I||StormGame.I.state!=MatchState.Menu);if(collision&&!s.treeCollision){s.treeCollision=new GameObject("Local vegetation collision");s.treeCollision.transform.SetParent(transform);foreach(var matrix in s.trees){var go=new GameObject("Tree trunk collision");go.transform.SetParent(s.treeCollision.transform);go.transform.position=matrix.GetColumn(3);float scale=matrix.GetColumn(0).magnitude;var c=go.AddComponent<CapsuleCollider>();c.radius=.35f*scale;c.height=6*scale;c.center=Vector3.up*3*scale;}foreach(var matrix in s.rocks){var go=new GameObject("Boulder collision");go.transform.SetParent(s.treeCollision.transform);go.transform.position=matrix.GetColumn(3);float scale=matrix.GetColumn(0).magnitude;var c=go.AddComponent<SphereCollider>();c.radius=1.5f*scale;c.center=Vector3.up*.55f*scale;}}if(s.treeCollision&&s.treeCollision.activeSelf!=collision)s.treeCollision.SetActive(collision);}
            foreach(var tile in terrainTiles){Vector3 d=tile.center-eye;d.y=0;float range=UltraRender.Extreme?1400:1000;Mesh wanted=d.sqrMagnitude<range*range?tile.near:tile.far;if(tile.filter.sharedMesh!=wanted)tile.filter.sharedMesh=wanted;}
        }
        public bool Blocked(Vector3 p,float margin=.3f)
        {if(StormGame.I&&StormGame.I.IsArena)return Physics.CheckCapsule(p+Vector3.up*.5f,p+Vector3.up*1.4f,Mathf.Max(.35f,margin),~0,QueryTriggerInteraction.Ignore);for(int z=Mathf.FloorToInt((p.z-margin)/32);z<=Mathf.FloorToInt((p.z+margin)/32);z++)for(int x=Mathf.FloorToInt((p.x-margin)/32);x<=Mathf.FloorToInt((p.x+margin)/32);x++)if(obstacleCells.TryGetValue(new Vector2Int(x,z),out var list))foreach(var r in list){Vector3 local=r.inverse*(p-r.center);if(Mathf.Abs(local.x)<=r.half.x+margin&&Mathf.Abs(local.z)<=r.half.y+margin)return true;}return false;}
        public Vector3 SafePoint(Vector2 center,float radius)
        {if(StormGame.I&&StormGame.I.IsArena)return StormGame.I.arena.SafePoint(center,radius);for(int i=0;i<120;i++){Vector2 q=center+Random.insideUnitCircle*radius;if(Mathf.Abs(q.x)>3900||Mathf.Abs(q.y)>3900)continue;Vector3 p=Ground(q.x,q.y,.25f);if(p.y>3&&!Blocked(p,1))return p;}return Ground(Mathf.Clamp(center.x,-2800,2800),Mathf.Clamp(center.y,-2800,2800),.25f);}
        public void ApplyLighting(){I=this;VisualLighting.Apply(this);}
    }
}
