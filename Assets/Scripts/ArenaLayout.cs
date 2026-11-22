using System.Collections.Generic;
using UnityEngine;
namespace Stormfall
{
    // One layout feeds collision, rendering, the menu preview and traversal validation.
    public sealed class ArenaLayout
    {
        public static readonly string[] Names={"货运站","沙漠集市","林间哨站","水处理厂"};
        public static readonly string[] Descriptions={"集装箱侧路 / 装卸高台","穿堂街巷 / 屋顶连廊","林地木屋 / 双向栈桥","沉淀池环路 / 检修平台"};
        public struct Block {public string name,material;public Vector3 p,size;public bool solid,traversal;}
        public struct Pipe {public string name,material;public Vector3 a,b;public float radius;public bool solid;}
        public readonly List<Pipe> pipes=new List<Pipe>();
        void PipeRun(string name,string material,Vector3 a,Vector3 b,float radius,bool solid=true){pipes.Add(new Pipe{name=name,material=material,a=a,b=b,radius=radius,solid=solid});}
        public struct Prop {public string model;public Vector3 p;public float scale,angle;}
        public struct Stair {public Vector3 bottom,top;}
        public readonly List<Block> blocks=new List<Block>();
        public readonly List<Prop> props=new List<Prop>();
        public readonly List<Stair> stairs=new List<Stair>();
        public readonly List<Vector3> vantages=new List<Vector3>();
        public readonly Vector3[] objectives=new Vector3[3];
        static readonly ArenaLayout[] cache=new ArenaLayout[4];
        public static ArenaLayout Get(int map){map=Mathf.Clamp(map,0,3);return cache[map]??(cache[map]=Create(map));}
        void B(string name,string mat,float x,float y,float z,float w,float h,float d,bool solid=true,bool traversal=false)
        {blocks.Add(new Block{name=name,material=mat,p=new Vector3(x,y,z),size=new Vector3(w,h,d),solid=solid,traversal=traversal});}
        void Crate(float x,float z,float size=2)
        {B("Stacked supply crates","wood",x,size/2,z,size,size,size);for(int i=-1;i<=1;i+=2)B("Crate bands","metal",x+i*size*.33f,size/2,z,size*.06f,size+.04f,size+.04f,false);}
        void Deck(float x,float z,float width,float depth,string mat)
        {
            B("Accessible upper deck",mat,x,2.85f,z,width,.3f,depth,true,true);
            foreach(int side in new[]{-1,1}){
                B("Deck railing", "metal",x,3.85f,z+side*depth/2,width, .12f,.12f);
                for(float t=-width/2;t<=width/2;t+=3)B("Railing post","metal",x+t,3.5f,z+side*depth/2,.12f,1.1f,.12f);
                B("Deck support",mat,x+side*(width/2-1),1.4f,z+depth/2-1,.6f,2.8f,.6f);
                B("Deck support",mat,x+side*(width/2-1),1.4f,z-depth/2+1,.6f,2.8f,.6f);
                // Wide, shallow steps: real geometry and matching controller collision.
                float edge=x+side*width/2;
                B("Stair approach",mat,edge+side*11.8f,-.04f,z,2.4f,.1f,3.6f,true,true);
                for(int i=0;i<12;i++){float height=(i+1)*.25f;B("Stair tread",mat,edge+side*(10.8f-(i+.5f)*.9f),height/2,z,.9f,height,3.6f,true,true);}
                stairs.Add(new Stair{bottom=new Vector3(edge+side*11.7f,.06f,z),top=new Vector3(edge-side*1.2f,3.06f,z)});
            }
            vantages.Add(new Vector3(x,3.06f,z));
        }
        void House(float x,float z,string wall,string roof)
        {
            // Four wide doors connect both axes; no dead-end interiors or invisible windows.
            foreach(int side in new[]{-1,1}){
                foreach(int split in new[]{-1,1}){
                    B("Open room facade",wall,x+split*5,1.8f,z+side*7,6,3.6f,.5f);
                    B("Open room side",wall,x+side*8,1.8f,z+split*4.5f,.5f,3.6f,5);
                }
                B("Door lintel",wall,x,3.2f,z+side*7,4, .8f,.5f);
                B("Side door lintel",wall,x+side*8,3.2f,z,.5f,.8f,4);
            }
            B("Shelter roof",roof,x,3.8f,z,17,.4f,15);
            B("Interior floor","wood",x,.015f,z,15.5f,.03f,13.5f,false);
            foreach(int side in new[]{-1,1}){
                foreach(int split in new[]{-1,1}){
                    B("Door jamb","wood",x+split*2.08f,1.35f,z+side*7.05f,.14f,2.7f,.65f,false);
                    B("Corner post","wood",x+split*7.9f,1.85f,z+side*6.9f,.24f,3.7f,.24f,false);
                    B("Window shutter panel","blue",x+split*5,2,z+side*7.29f,1.8f,1.25f,.09f,false);
                    for(int slat=-2;slat<=2;slat++)B("Shutter louvre","wood",x+split*5,2+slat*.22f,z+side*7.35f,1.8f,.05f,.07f,false);
                }
                B("Eave trim","wood",x,3.6f,z+side*7.6f,17,.25f,.25f,false);
                B("Door sill trim","brick",x,.04f,z+side*7.1f,3.8f,.08f,.65f,false);
            }
            Crate(x-5,z-4,1.4f);Crate(x+5,z+4,1.4f);
        }
        static ArenaLayout Create(int map)
        {
            var l=new ArenaLayout();string ground=map==1?"sand":map==2?"forest":"asphalt";
            l.B("District ground",ground,0,-3,0,1600,4,1600);
            l.B("Arena floor",ground,0,-.5f,0,144,1,104);
            foreach(int side in new[]{-1,1}){
                l.B("Boundary",map==2?"wood":"plaster",side*73,map==2?1.75f:4,0,2,map==2?3.5f:8,108);
                l.B("Boundary",map==2?"wood":"plaster",0,map==2?1.75f:4,side*53,148,map==2?3.5f:8,2);
                l.B("Home protection screen",side<0?"blue":"orange",side*51,2,0,2,4,22);
                l.B("Home canopy","metal",side*65,5,0,12,.3f,14);
                for(int z=-1;z<=1;z+=2)l.B("Home canopy post","metal",side*68,2.5f,z*6,.4f,5,.4f);
                l.B("Base stripe",side<0?"blue":"orange",side*61,.025f,0,1,.04f,86,false);
            }
            if(map==0){
                foreach(int side in new[]{-1,1}){
                    foreach(int lane in new[]{-1,1}){
                        float x=side*28,z=lane*18;
                        l.B("Freight container",side<0?"blue":"orange",x,2,z,15,4,6);
                        foreach(int face in new[]{-1,1})for(int rib=-7;rib<=7;rib++)l.B("Corrugated ribs","metal",x+rib,2,z+face*3.06f,.08f,3.8f,.1f,false);
                        l.B("Container door","metal",x+side*7.53f,2,z,.08f,3.8f,5.8f,false);
                        l.Crate(side*42,lane*31);l.Crate(side*18,lane*40,2.5f);
                        l.B("Workshop wall","brick",side*9,1.7f,lane*9,9,3.4f,1);
                    }
                    l.B("Freight warehouse","plaster",side*82,8,80,46,16,38,false);
                    l.B("Crane mast","metal",side*92,14,-25,2,28,2,false);
                    l.B("Crane boom","orange",side*72,27,-25,43,1.5f,2,false);
                }
                l.Deck(0,-32,22,8,"metal");
                foreach(int side in new[]{-1,1}){
                    l.B("Loading dock storage","metal",side*40,2,-37,10,4,6);
                    for(int rib=-4;rib<=4;rib++)l.B("Loading storage rib","blue",side*40+rib,2,-33.95f,.08f,3.7f,.1f,false);
                    l.B("Workshop workbench","wood",side*10, .85f,5,3,1.7f,1.2f);
                    for(int j=0;j<3;j++)l.PipeRun("Stacked steel tubes","metal",new Vector3(side*36+j*.65f,.7f,32),new Vector3(side*36+j*.65f,.7f,38),.3f);
                    l.B("Loading gantry beam","orange",side*35,6,0,1,1,45);
                    foreach(int z in new[]{-1,1})l.B("Loading gantry post","metal",side*35,3,z*25,.6f,6,.6f);
                }
                l.B("Workshop shelter","metal",0,5.2f,0,25,.35f,22);
                foreach(int x in new[]{-1,1})foreach(int z in new[]{-1,1})l.B("Workshop pillar","metal",x*11,2.5f,z*9.5f,.5f,5,.5f);
                for(int i=-1;i<=1;i++)l.B("Freight lane paint","stripe",0,.025f,i*26,136,.03f,.14f,false);
                l.objectives[0]=new Vector3(-32,.06f,0);l.objectives[1]=new Vector3(0,.06f,27);l.objectives[2]=new Vector3(32,.06f,0);
            }else if(map==1){
                foreach(int side in new[]{-1,1})foreach(int lane in new[]{-1,1}){
                    l.House(side*29,lane*26,"plaster","brick");
                    l.B("Market awning",side<0?"blue":"orange",side*29,3.1f,lane*15,15,.15f,6);
                    l.B("Market counter","wood",side*33, .65f,lane*14,5,1.3f,1.4f);
                    foreach(int post in new[]{-1,1})l.B("Awning posts","wood",side*29+post*7,1.5f,lane*12,.14f,3,.14f);
                    for(int stripe=-6;stripe<=6;stripe+=2)l.B("Woven canopy stripe","stripe",side*29+stripe,3.19f,lane*15,.6f,.03f,6,false);
                    l.B("Shop sign board","wood",side*29,2.7f,lane*11.95f,3,.65f,.1f,false);
                    for(int basket=0;basket<3;basket++)l.Crate(side*33+(basket-1)*1.2f,lane*13.7f,.75f);
                    l.B("Roof parapet","plaster",side*29,4.1f,lane*26+lane*7.3f,16,.6f,.3f);
                    l.B("Rooftop vent","plaster",side*29+5,4.7f,lane*26-3,1.5f,1.8f,1.5f);
                    l.Crate(side*40,lane*8,1.4f);
                    l.B("Distant village","plaster",side*90,6,lane*80,29,12,25,false);
                    l.B("Village tower","brick",side*78,10,lane*95,6,20,6,false);
                }
                l.Deck(0,35,16,8,"brick");
                foreach(int side in new[]{-1,1}){
                    for(int i=-1;i<=1;i++){l.B("Arcade pillar","plaster",side*8,2.3f,i*8,1.1f,4.6f,1.1f);}
                    l.B("Arcade beam","plaster",side*8,4.5f,0,1.8f,.7f,21);
                    l.B("Courtyard screen","brick",side*19,1.25f,0,1.2f,2.5f,8);
                }
                l.B("Fountain base","brick",0,.55f,-24,7,1.1f,7);l.B("Fountain pillar","plaster",0,2,-24,1.2f,3,1.2f);
                l.objectives[0]=new Vector3(-30,.06f,0);l.objectives[1]=new Vector3(0,.06f,4);l.objectives[2]=new Vector3(30,.06f,0);
            }else if(map==2){
                foreach(int side in new[]{-1,1})foreach(int lane in new[]{-1,1}){
                    l.House(side*29,lane*22,"wood","metal");
                    for(int rafter=-7;rafter<=7;rafter+=2){
                        l.PipeRun("Timber roof frame","wood",new Vector3(side*29+rafter,3.9f,lane*22-7.5f),new Vector3(side*29+rafter,5.4f,lane*22),.11f,false);
                        l.PipeRun("Timber roof frame","wood",new Vector3(side*29+rafter,5.4f,lane*22),new Vector3(side*29+rafter,3.9f,lane*22+7.5f),.11f,false);
                    }
                    l.PipeRun("Roof ridge","wood",new Vector3(side*21,5.4f,lane*22),new Vector3(side*37,5.4f,lane*22),.18f,false);
                    for(int log=0;log<4;log++)l.PipeRun("Stored cut logs","bark",new Vector3(side*42,.45f+log%2*.8f,lane*30+log/2),new Vector3(side*48,.45f+log%2*.8f,lane*30+log/2),.42f);
                    l.props.Add(new Prop{model="shrub_01",p=new Vector3(side*48,0,lane*29),scale=1.4f,angle=lane*25});
                    l.B("Timber stack","wood",side*12,1.1f,lane*32,5,2.2f,3);
                    l.Crate(side*43,lane*8);
                    l.B("Sandbag barricade","sand",side*25,1.1f,lane*42,8,2.2f,1.5f);
                }
                l.Deck(0,0,22,9,"wood");
                // Sparse playable vegetation preserves silhouettes; dense trees form the outer vista.
                for(int i=0;i<28;i++){float a=i*Mathf.PI*2/28;l.props.Add(new Prop{model=i%2==0?"island_tree_01":"island_tree_02",p=new Vector3(Mathf.Cos(a)*100, -1,Mathf.Sin(a)*81),scale=1.8f+(i%3)*.25f,angle=i*37});}
                foreach(int x in new[]{-45,45})foreach(int z in new[]{-43,43}){l.props.Add(new Prop{model="island_tree_02",p=new Vector3(x,0,z),scale=1.35f,angle=x});l.B("Tree trunk","bark",x,3,z,.9f,6,.9f);}
                for(int i=0;i<20;i++)l.props.Add(new Prop{model="fern_02",p=new Vector3((i%2==0?-1:1)*(47+i%3),0,-43+(i/2)*9),scale=.7f,angle=i*51});
                l.objectives[0]=new Vector3(-30,.06f,-38);l.objectives[1]=new Vector3(0,.06f,0);l.objectives[2]=new Vector3(30,.06f,38);
            }else{
                foreach(int side in new[]{-1,1})foreach(int lane in new[]{-1,1}){
                    float x=side*28,z=lane*26;
                    l.B("Sealed settling basin","plaster",x,.8f,z,19,1.6f,16);
                    l.B("Basin water surface","water",x,1.61f,z,17,.03f,14,false);
                    foreach(int rim in new[]{-1,1}){l.B("Basin coping","brick",x+rim*9.5f,1.7f,z,.5f,.4f,16);l.B("Basin coping","brick",x,1.7f,z+rim*8,19,.4f,.5f);}
                    l.B("Pump housing","blue",side*42,1.7f,lane*8,4,3.4f,3);
                    l.Crate(side*14,lane*42);
                }
                l.Deck(0,0,18,7,"metal");
                foreach(int side in new[]{-1,1}){
                    l.B("Filter machinery","metal",side*10,2,side*10,7,4,7);
                    l.PipeRun("Main service pipe","orange",new Vector3(side*15,5,-30),new Vector3(side*15,5,30),.65f);
                    l.PipeRun("Return pipe","metal",new Vector3(side*17,5,-30),new Vector3(side*17,5,30),.25f);
                    for(int flange=-3;flange<=3;flange++)l.PipeRun("Pipe flange","metal",new Vector3(side*15,5,flange*8-.14f),new Vector3(side*15,5,flange*8+.14f),.85f,false);
                    l.PipeRun("Water tower cylinder","plaster",new Vector3(side*84,0,-80),new Vector3(side*84,18,-80),9,false);
                    l.PipeRun("Water tower rim","blue",new Vector3(side*84,18,-80),new Vector3(side*84,18.5f,-80),9.3f,false);
                    for(int z=-1;z<=1;z+=2)l.B("Pipe support","metal",side*15,2.5f,z*20,.5f,5,.5f);
                    l.B("Treatment building","brick",side*85,9,80,35,18,45,false);
                    l.B("Exhaust stack","metal",side*98,18,50,4,36,4,false);
                }
                l.objectives[0]=new Vector3(-32,.06f,0);l.objectives[1]=new Vector3(0,.06f,-29);l.objectives[2]=new Vector3(32,.06f,0);
            }
            return l;
        }
    }
    public sealed partial class TeamArena
    {
        public int MapIndex{get;private set;}
        public string MapTitle=>ArenaLayout.Names[MapIndex];
        public ArenaLayout Layout=>ArenaLayout.Get(MapIndex);
        public int StaticBatches{get;private set;}
        public bool UsedPreparedMap{get;private set;}
        public void CopyPreparedGeometry(TeamArena source)
        {
            // Instances share immutable, startup-prepared meshes and materials.
            // Only match objects/colliders are copied; the cache owns the assets.
            foreach(Transform child in source.transform)Instantiate(child.gameObject,transform,false);
            foreach(var collider in GetComponentsInChildren<Collider>(true))collider.enabled=true;
            cover.AddRange(source.cover);StaticBatches=source.StaticBatches;UsedPreparedMap=true;
        }
        Material Surface(string id,Color tint){var m=VisualLibrary.I?VisualLibrary.I.Material(id,tint):game.world.Mat(id,tint);arenaMaterials.Add(m);return m;}
        Material Tint(string id,Color tint,float metal=0){var m=game.world.Mat(id,tint,metal);arenaMaterials.Add(m);return m;}
        void BuildMap()
        {foreach(var step in BuildMapSteps()){} }
        public System.Collections.Generic.IEnumerable<int> PrepareMenuPreview(StormGame owner,int map)
        {
            game=owner;MapIndex=Mathf.Clamp(map,0,3);
            foreach(var step in BuildMapSteps())yield return step;
            foreach(var collider in GetComponentsInChildren<Collider>(true))collider.enabled=false;
        }
        System.Collections.Generic.IEnumerable<int> BuildMapSteps()
        {
            var mats=new Dictionary<string,Material>{
                {"asphalt",Surface("asphalt_02",Color.white)}, {"sand",Surface("coast_sand_01",Color.white)},
                {"forest",Surface("forest_floor",Color.white)}, {"wood",Surface("weathered_brown_planks",Color.white)},
                {"brick",Surface("red_brick",new Color(.94f,.87f,.75f))}, {"plaster",Surface("worn_plaster_wall",MapIndex==1?new Color(1,.87f,.68f):Color.white)},
                {"bark",Surface("bark_brown_02",Color.white)}, {"metal",Tint("Zinc steel",new Color(.45f,.49f,.48f),.55f)},
                {"blue",Tint("Blue paint",new Color(.19f,.42f,.51f),.22f)}, {"orange",Tint("Ochre paint",new Color(.77f,.36f,.14f),.2f)},
                {"stripe",Tint("Lane paint",new Color(.77f,.72f,.51f))}, {"water",Tint("Basin surface",new Color(.11f,.31f,.32f),.55f)}
            };
            var drafts=new Dictionary<Material,MeshDraft>();
            foreach(var b in Layout.blocks){yield return 0;
                var mat=mats[b.material];if(!drafts.TryGetValue(mat,out var draft))drafts[mat]=draft=new MeshDraft();draft.Box(b.p,b.size);
                if(!b.solid)continue;
                var go=new GameObject(b.name);go.transform.SetParent(transform,false);go.transform.localPosition=b.p+Vector3.up*Floor;go.AddComponent<BoxCollider>().size=b.size;
                if(b.traversal)go.AddComponent<BuildingTraversal>().windows=new WindowOpening[0];
                if(b.size.y>1&&b.p.y-b.size.y/2<.5f&&b.p.y+b.size.y/2>.5f)cover.Add(new Rect(b.p.x-b.size.x/2,b.p.z-b.size.z/2,b.size.x,b.size.z));
            }
            foreach(var p in Layout.pipes){yield return 0;
                var mat=mats[p.material];if(!drafts.TryGetValue(mat,out var draft))drafts[mat]=draft=new MeshDraft();draft.Beam(p.a,p.b,p.radius,12);
                draft.Ellipsoid(p.a,Vector3.one*p.radius,4,12);draft.Ellipsoid(p.b,Vector3.one*p.radius,4,12);
                if(p.solid){var go=new GameObject(p.name);go.transform.SetParent(transform,false);go.transform.localPosition=(p.a+p.b)/2+Vector3.up*Floor;go.transform.localRotation=Quaternion.FromToRotation(Vector3.up,p.b-p.a);var c=go.AddComponent<CapsuleCollider>();c.radius=p.radius;c.height=Vector3.Distance(p.a,p.b)+p.radius*2;}
            }
            foreach(var pair in drafts){var mesh=pair.Value.Finish(MapTitle+" static "+pair.Key.name);AddBatch(mesh,pair.Key);yield return 0;}
            var props=new Dictionary<Material,List<CombineInstance>>();
            foreach(var p in Layout.props){yield return 0;
                var model=VisualLibrary.I?VisualLibrary.I.Model(p.model):null;if(model==null||model.lods.Length==0)continue;
                var lod=model.lods[Mathf.Min(model.lods.Length-1,p.model.Contains("tree")?1:0)];
                foreach(var part in lod.parts){if(!props.TryGetValue(part.material,out var list))props[part.material]=list=new List<CombineInstance>();list.Add(new CombineInstance{mesh=part.mesh,transform=Matrix4x4.TRS(p.p,Quaternion.Euler(0,p.angle,0),Vector3.one*p.scale)});}
            }
            foreach(var pair in props){var mesh=new Mesh{name="Arena foliage batch",indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};mesh.CombineMeshes(pair.Value.ToArray(),true,true);AddBatch(mesh,pair.Key);yield return 0;}
        }
        void AddBatch(Mesh mesh,Material material){arenaMeshes.Add(mesh);var go=new GameObject(mesh.name);go.transform.SetParent(transform,false);go.transform.localPosition=Vector3.up*Floor;go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=material;StaticBatches++;}
    }
}
