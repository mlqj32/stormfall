using System.Collections.Generic;
using UnityEngine;
using Input = Stormfall.NetworkInput;

namespace Stormfall
{
    public enum DeploymentStage { SpawnIsland, Aboard, Freefall, Parachute, Landed }

    // Owns the flight, not the match population. Every seat belongs to a real combatant.
    public class AirborneDeployment : MonoBehaviour
    {
        public const float SpawnIslandTime=10,BoardingTime=8, FlightDuration=90/1.08f;
        public const float ParachuteDescentSpeed=18*1.08f;
        public const float AutoParachuteHeight=220;
        public static bool ShouldAutoOpen(DeploymentStage stage,float groundClearance)=>stage==DeploymentStage.Freefall&&groundClearance<=AutoParachuteHeight;
        public Transform aircraft;
        public Vector3 routeStart,routeEnd;
        public Vector3 spawnIslandCenter;
        public const float SpawnIslandRadius=75f;
        public float clock;public bool staging=true;
        public int jumps,landings;
        readonly Dictionary<Combatant,Vector3> seats=new Dictionary<Combatant,Vector3>();
        readonly Dictionary<Combatant,float> jumpTimes=new Dictionary<Combatant,float>();
        readonly Dictionary<Combatant,Vector3> destinations=new Dictionary<Combatant,Vector3>();
        readonly Dictionary<Combatant,Transform> parachutes=new Dictionary<Combatant,Transform>();
        readonly Dictionary<Combatant,Renderer[]> renderers=new Dictionary<Combatant,Renderer[]>();
        AudioSource flightAudio;AudioClip flightClip;float visibilityClock;
        static readonly RaycastHit[] descentHits=new RaycastHit[32];
        public static Vector3 SweepDescent(Combatant actor,Vector3 delta,out bool landed)
        {
            Vector3 position=actor.transform.position;landed=false;
            // Airborne controllers are disabled. Sweep the complete body so lateral
            // steering cannot put a capsule inside a wall, window frame or roof edge.
            for(int slide=0;slide<4&&delta.sqrMagnitude>.000001f;slide++)
            {
                float distance=delta.magnitude;Vector3 direction=delta/distance;
                int count=Physics.CapsuleCastNonAlloc(position+Vector3.up*.34f,position+Vector3.up*1.46f,.34f,direction,descentHits,distance,~0,QueryTriggerInteraction.Ignore);
                if(count==descentHits.Length)break;
                float nearest=distance;int found=-1;
                for(int i=0;i<count;i++)if(!descentHits[i].collider.GetComponentInParent<Combatant>()&&descentHits[i].distance<nearest){nearest=descentHits[i].distance;found=i;}
                if(found<0){position+=delta;break;}
                var hit=descentHits[found];position+=direction*Mathf.Max(0,nearest-.025f);
                if(hit.normal.y>.6f&&delta.y<0){position+=Vector3.up*.04f;landed=true;break;}
                delta=Vector3.ProjectOnPlane(direction*(distance-nearest),hit.normal);position+=hit.normal*.015f;
            }
            return position;
        }
        public int Aboard {get{int n=0;foreach(var a in StormGame.I.actors)if(a&&!a.dead&&a.deployment==DeploymentStage.Aboard)n++;return n;}}
        public int Airborne {get{int n=0;foreach(var a in StormGame.I.actors)if(a&&!a.dead&&(a.deployment==DeploymentStage.Freefall||a.deployment==DeploymentStage.Parachute))n++;return n;}}
        public bool CanJump=>clock>=BoardingTime&&clock<FlightDuration;
        // Separate RNG keeps a replay seed stable even when loot / cosmetic generation changes.
        public static void GenerateRoute(int seed,out Vector3 start,out Vector3 end)
        {
            var random=new System.Random(seed);start=end=Vector3.zero;int bestLand=-1;
            for(int attempt=0;attempt<24;attempt++)
            {
                float heading=(float)random.NextDouble()*Mathf.PI*2;
                Vector3 direction=new Vector3(Mathf.Sin(heading),0,Mathf.Cos(heading));
                float offset=((float)random.NextDouble()*2-1)*850;
                Vector3 center=Vector3.Cross(Vector3.up,direction)*offset+Vector3.up*1150;
                Vector3 a=center-direction*3300,b=center+direction*3300;int land=0;
                for(int i=0;i<41;i++){Vector3 p=Vector3.Lerp(a,b,i/40f);if(IslandWorld.Height(p.x,p.z)>3)land++;}
                if(land>bestLand){bestLand=land;start=a;end=b;}
                if(land>=26)break;
            }
        }
        public void Initialize()
        {
            var g=StormGame.I;staging=true;clock=0;
            GenerateRoute(g.MatchSeed,out routeStart,out routeEnd);
            int botCount=0;foreach(var actor in g.actors)if(actor is BotAgent)botCount++;
            var landingPlan=BotLandingPlan.Build(g.world.lootAnchors,routeStart,routeEnd,botCount,g.MatchSeed);int landingIndex=0;
            Vector3 direction=(routeEnd-routeStart).normalized;
            aircraft=new GameObject("AT-100 transport / occupied cabin").transform;aircraft.SetParent(transform,false);
            aircraft.SetPositionAndRotation(routeStart,Quaternion.LookRotation(direction));BuildAircraft();aircraft.gameObject.SetActive(false);
            var samples=new float[44100*4];var noise=new System.Random(3901);float filtered=0;
            for(int i=0;i<samples.Length;i++){float t=i/44100f;filtered=Mathf.Lerp(filtered,(float)noise.NextDouble()*2-1,.07f);samples[i]=filtered*.4f+Mathf.Sin(t*Mathf.PI*2*64)*.12f+Mathf.Sin(t*Mathf.PI*2*128)*.06f;}
            flightClip=AudioClip.Create("Transport engine and slipstream",samples.Length,1,44100,false);flightClip.SetData(samples,0);flightAudio=gameObject.AddComponent<AudioSource>();flightAudio.clip=flightClip;flightAudio.loop=true;flightAudio.volume=.35f;flightAudio.Pause();
            Vector3 birth=new Vector3(-3650,0,-3650);float highest=1;
            for(int x=-80;x<=80;x+=10)for(int z=-80;z<=80;z+=10)highest=Mathf.Max(highest,IslandWorld.Height(birth.x+x,birth.z+z));
            birth.y=highest+2;spawnIslandCenter=birth;var island=GameObject.CreatePrimitive(PrimitiveType.Cylinder);island.name="Birth island waiting deck";island.transform.SetParent(transform,false);island.transform.position=birth+Vector3.down*.8f;island.transform.localScale=new Vector3(SpawnIslandRadius*2,.8f,SpawnIslandRadius*2);island.GetComponent<Renderer>().sharedMaterial=g.world.wood;
            // A scaled primitive capsule becomes a huge rounded obstacle, not a flat deck.
            var primitiveCollider=island.GetComponent<Collider>();primitiveCollider.enabled=false;Destroy(primitiveCollider);
            island.AddComponent<MeshCollider>().sharedMesh=island.GetComponent<MeshFilter>().sharedMesh;Physics.SyncTransforms();
            for(int i=0;i<g.actors.Count;i++)
            {
                var a=g.actors[i];a.deployment=DeploymentStage.SpawnIsland;a.motor.enabled=true;a.headHitbox.enabled=true;
                int seatIndex=i==0?97:i==97?0:i;
                var seat=new Vector3(new[]{-2.5f,-1.35f,1.35f,2.5f}[seatIndex%4],-.3f,21-(seatIndex/4)*1.65f);
                seats[a]=seat;renderers[a]=a.visual.GetComponentsInChildren<Renderer>(true);
                float angle=i*Mathf.PI*2/g.actors.Count;a.Teleport(birth+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*Random.Range(18f,58f)+Vector3.up*.08f);a.transform.rotation=Quaternion.Euler(0,angle*Mathf.Rad2Deg+180,0);SetPose(a,DeploymentStage.Landed);
                if(a is BotAgent bot){var plan=landingPlan[landingIndex++];jumpTimes[a]=plan.jumpTime;destinations[a]=plan.point;bot.SetLandingPreference(plan.style,plan.point);}
            }
            g.world.UpdateSectors(birth,true);g.player.yaw=0;g.player.pitch=0;g.Announce("出生岛集合", "WASD 漫游 · 双击 W 奔跑 · Space 跳跃 · 10 秒后登机");
        }
        void Update()
        {
            if(NetworkSession.Waiting)return;
            var g=StormGame.I;if(!g.InMatch||g.paused){if(flightAudio)flightAudio.Pause();return;}if(flightAudio&&!staging&&!flightAudio.isPlaying)flightAudio.UnPause();float dt=Time.deltaTime;clock+=dt;
            if(staging){if(!NetworkSession.Replica&&clock>=SpawnIslandTime)BoardActors();return;}
            if(flightAudio)flightAudio.volume=g.player.deployment==DeploymentStage.Aboard?.35f:g.player.deployment==DeploymentStage.Freefall?.22f:g.player.deployment==DeploymentStage.Parachute?.09f:0;
            aircraft.position=Vector3.LerpUnclamped(routeStart,routeEnd,Mathf.Min(clock,FlightDuration+35)/FlightDuration);visibilityClock-=dt;bool refreshVisibility=visibilityClock<=0;if(refreshVisibility)visibilityClock=.12f;
            foreach(var a in g.actors)
            {
                if(!a||a.dead)continue;
                if(NetworkSession.Replica&&a!=g.player)continue;
                if(a.deployment==DeploymentStage.Aboard)
                {
                    a.transform.position=aircraft.TransformPoint(seats[a]);
                    if(!a.isPlayer&&clock>=jumpTimes[a]||clock>=FlightDuration)Jump(a);
                }
                else if(a.deployment!=DeploymentStage.Landed)Descend(a,dt);
                // Stage changes used to write a static pose once. Advance only
                // the short transition, so seated/airborne actors can settle
                // without evaluating every actor's pose throughout the flight.
                if(a.deployment!=DeploymentStage.Landed&&a.CharacterRig!=null&&a.CharacterRig.PoseTransitioning)
                    a.CharacterRig.Airborne(a.deployment,dt);
                if(refreshVisibility&&!a.isPlayer&&a.deployment!=DeploymentStage.Landed)
                {
                    bool show=(a.transform.position-g.cam.transform.position).sqrMagnitude<(a.deployment==DeploymentStage.Aboard?28*28:900*900);
                    foreach(var r in renderers[a])if(r)r.enabled=show;
                }
            }
            if(clock>FlightDuration+35)aircraft.gameObject.SetActive(false);
        }
        public void ApplyNetworkState(float authoritativeClock,bool authoritativeStaging)
        {
            if(staging&&!authoritativeStaging)BoardActors();
            staging=authoritativeStaging;clock=authoritativeClock;
        }
        void BoardActors()
        {
            staging=false;clock=0;visibilityClock=0;aircraft.gameObject.SetActive(true);if(flightAudio)flightAudio.Play();var g=StormGame.I;
            foreach(var a in g.actors){if(!a||a.dead)continue;int i=g.actors.IndexOf(a);int seatIndex=i==0?97:i==97?0:i;var seat=new Vector3(new[]{-2.5f,-1.35f,1.35f,2.5f}[seatIndex%4],-.3f,21-(seatIndex/4)*1.65f);a.deployment=DeploymentStage.Aboard;a.motor.enabled=false;a.headHitbox.enabled=false;a.transform.position=aircraft.TransformPoint(seat);a.transform.rotation=aircraft.rotation;SetPose(a,DeploymentStage.Aboard);}
            g.Announce("全员登机", "航线已锁定 · 8 秒后开放跳伞");
        }
        public bool Jump(Combatant a)
        {
            if(!a||a.deployment!=DeploymentStage.Aboard||!CanJump&&clock<FlightDuration)return false;
            a.deployment=DeploymentStage.Freefall;a.transform.position=aircraft.TransformPoint(new Vector3((jumps%2==0?-1:1)*4,-1,-25));a.headHitbox.enabled=true;jumps++;
            SetPose(a,DeploymentStage.Freefall);
            if(a.isPlayer){StormGame.I.state=MatchState.Playing;StormGame.I.Toast("已离机 · WASD 调整方向 · 近地自动开伞 · V 切换视角");}
            return true;
        }
        public void ApplyNetworkStage(Combatant actor,DeploymentStage stage)
        {
            if(actor.deployment!=stage)
            {
                if(stage==DeploymentStage.Parachute)OpenParachute(actor,true);
                else if(stage==DeploymentStage.Landed){if(parachutes.TryGetValue(actor,out var canopy)&&canopy)Destroy(canopy.gameObject);SetPose(actor,stage);}
                else SetPose(actor,stage);
            }
            actor.deployment=stage;
            if(actor.motor)actor.motor.enabled=!actor.dead&&NetworkSession.IsLocal(actor)&&(stage==DeploymentStage.Landed||stage==DeploymentStage.SpawnIsland);
            if(actor.headHitbox)actor.headHitbox.enabled=!actor.dead&&stage!=DeploymentStage.Aboard;
        }
        public bool OpenParachute(Combatant a,bool force=false)
        {
            float surface=Mathf.Max(IslandWorld.Height(a.transform.position.x,a.transform.position.z),WaterMotion.SeaLevel-1.1f);
            if(!force&&!ShouldAutoOpen(a.deployment,a.transform.position.y-surface))return false;a.deployment=DeploymentStage.Parachute;
            SetPose(a,DeploymentStage.Parachute);
            var root=new GameObject("Ram-air parachute / suspension lines").transform;root.SetParent(a.transform,false);parachutes[a]=root;
            var w=IslandWorld.I;var mesh=new MeshDraft();
            for(int i=0;i<9;i++){float x=(i-4)*.76f;mesh.Ellipsoid(new Vector3(x,6.2f-Mathf.Abs(x)*.19f,0),new Vector3(.8f,.65f,3),8,12,0);}
            root.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh.Finish("Nine-cell ram air canopy");root.gameObject.AddComponent<MeshRenderer>().sharedMaterial=a.isPlayer?w.gold:w.wood;
            for(int i=0;i<5;i++)for(int z=-1;z<=1;z+=2)
            {var line=new GameObject("Suspension cord").AddComponent<LineRenderer>();line.transform.SetParent(root,false);line.useWorldSpace=false;line.sharedMaterial=w.white;line.startWidth=line.endWidth=.018f;line.positionCount=2;float x=(i-2)*1.45f;line.SetPosition(0,new Vector3(x,6.05f-Mathf.Abs(x)*.19f,z*1.15f));line.SetPosition(1,new Vector3(i<2?-.3f:.3f,1.35f,z*.15f));}
            return true;
        }
        void Descend(Combatant a,float dt)
        {using(NetworkSession.Scope(a as PlayerAgent))DescendNetworkActor(a,dt);}
        void DescendNetworkActor(Combatant a,float dt)
        {
            Vector3 pos=a.transform.position;float floor=Mathf.Max(IslandWorld.Height(pos.x,pos.z),WaterMotion.SeaLevel-1.1f),height=pos.y-floor;
            if(ShouldAutoOpen(a.deployment,height))OpenParachute(a);
            bool chute=a.deployment==DeploymentStage.Parachute;Vector3 horizontal;
            if(a.isPlayer)
            {
                var p=(PlayerAgent)a;Vector2 input=StormGame.I.automated?Vector2.zero:new Vector2(Input.GetAxisRaw("Horizontal"),Input.GetAxisRaw("Vertical"));
                horizontal=Quaternion.Euler(0,p.yaw,0)*new Vector3(input.x,0,input.y);horizontal=Vector3.ClampMagnitude(horizontal,1)*(chute?22:38);
            }
            else
            {
                Vector3 to=destinations[a]-pos;to.y=0;horizontal=Vector3.ClampMagnitude(to/Mathf.Max(.2f,height/(chute?8*1.08f:48)),chute?30:42);
                if(horizontal.sqrMagnitude>.1f)a.transform.rotation=Quaternion.LookRotation(horizontal);
            }
            Vector3 delta=(horizontal+Vector3.down*(chute?ParachuteDescentSpeed:58))*dt;
            Vector3 before=pos;pos=SweepDescent(a,delta,out bool touched);floor=Mathf.Max(IslandWorld.Height(pos.x,pos.z),WaterMotion.SeaLevel-1.1f);
            if(touched||pos.y<=floor+.2f)
            {
                if(!touched)pos.y=floor+.2f;a.transform.position=pos;a.deployment=DeploymentStage.Landed;a.motor.enabled=true;landings++;
                SetPose(a,DeploymentStage.Landed);
                if(parachutes.TryGetValue(a,out var canopy))Destroy(canopy.gameObject);
                if(renderers.TryGetValue(a,out var rs))foreach(var r in rs)if(r)r.enabled=true;
                if(a.isPlayer)StormGame.I.Announce("空手落地", "进入建筑搜刮 · E 拾取 · V 第一 / 第三人称");
            }
            else {a.transform.position=pos;a.velocity=(pos-before)/Mathf.Max(dt,.001f);}
        }
        void BuildAircraft()
        {
            var w=IslandWorld.I;
            Part("Cargo deck",new Vector3(0,0,0),new Vector3(7,.4f,49),w.dark);
            Part("Non-slip central walkway",new Vector3(0,.215f,0),new Vector3(1.4f,.025f,47),w.metal);
            for(int side=-1;side<=1;side+=2)
            {
                Part("Lower fuselage",new Vector3(side*3.6f,1,0),new Vector3(.25f,2,49),w.metal);
                Part("Upper fuselage",new Vector3(side*3.35f,3.5f,0),new Vector3(.35f,1,49),w.metal);
                for(int row=0;row<25;row++)
                {
                    float z=21-row*1.65f;
                    Part("Cabin rib",new Vector3(side*3.55f,2,z),new Vector3(.16f,3.8f,.1f),w.dark);
                    Part("Window wall panel",new Vector3(side*3.58f,2.5f,z+.6f),new Vector3(.24f,1.2f,.5f),w.metal);
                    Part("Window sill",new Vector3(side*3.58f,2,z),new Vector3(.25f,.08f,1.45f),w.white);
                    for(int col=0;col<2;col++)
                    {float x=side*(1.35f+col*1.15f);Part("Canvas jump seat",new Vector3(x,.5f,z),new Vector3(.85f,.15f,.7f),w.wood);Part("Seat back",new Vector3(x,.83f,z-.35f),new Vector3(.85f,.65f,.12f),w.dark);Part("Harness",new Vector3(x,.85f,z-.27f),new Vector3(.09f,.55f,.025f),w.gold);}
                }
                Part("Wing",new Vector3(side*12,-.4f,2),new Vector3(19,.7f,7),w.metal);
                for(int e=0;e<2;e++){var engine=Combatant.MeshPart("Turbofan nacelle",PrimitiveType.Cylinder,new Vector3(side*(8+e*8),-1.4f,2),new Vector3(2.8f,3.2f,2.8f),w.dark,aircraft);engine.localRotation=Quaternion.Euler(90,0,0);}
            }
            Part("Arched roof spine",new Vector3(0,4.1f,0),new Vector3(7,.28f,49),w.metal);
            for(int i=0;i<13;i++){float z=22-i*3.6f;Part("Overhead rib",new Vector3(0,3.9f,z),new Vector3(7,.13f,.12f),w.dark);Part("Cabin light",new Vector3(0,3.8f,z),new Vector3(1,.06f,.32f),w.white);}
            Part("Cockpit bulkhead",new Vector3(0,2,24),new Vector3(7,4,.25f),w.dark);
            Part("Flight deck door",new Vector3(0,1.5f,23.8f),new Vector3(1.5f,2.7f,.08f),w.metal);
            Combatant.MeshPart("Rounded cockpit",PrimitiveType.Sphere,new Vector3(0,1.5f,25),new Vector3(7,5,9),w.metal,aircraft);
            Part("Tail stabilizer",new Vector3(0,5,-25),new Vector3(.5f,9,7),w.metal);
            Part("Horizontal tail",new Vector3(0,2,-25),new Vector3(18,.4f,4),w.metal);
            Part("Open aft ramp",new Vector3(0,-.3f,-26),new Vector3(7,.25f,5),w.dark);
            for(int z=-20;z<=20;z+=8){var light=new GameObject("Warm cabin fixture").AddComponent<Light>();light.transform.SetParent(aircraft,false);light.transform.localPosition=new Vector3(0,3.3f,z);light.type=LightType.Point;light.color=new Color(1,.79f,.52f);light.range=9;light.intensity=2;}
        }
        void SetPose(Combatant a,DeploymentStage stage)
        {a.SetFemaleAirbornePose(stage);}
        void Part(string name,Vector3 p,Vector3 size,Material mat)=>Combatant.MeshPart(name,PrimitiveType.Cube,p,size,mat,aircraft);
        void OnDestroy(){if(flightClip)Destroy(flightClip);}
    }
    public struct LootAnchor
    {
        public Vector3 position,entry,inside;
        public Vector3 stairEntry,stairExit;public bool hasStairs;
        public Quaternion rotation;
        public bool groundFloor,outdoor;
        public int district;
    }
}
