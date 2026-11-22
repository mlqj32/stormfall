using System.Collections.Generic;
using UnityEngine;
using Input = Stormfall.NetworkInput;

namespace Stormfall
{
    public sealed partial class RoverVehicle : MonoBehaviour
    {
        public static readonly List<RoverVehicle> All=new List<RoverVehicle>();
        public PlayerAgent driver;public BotAgent botDriver,claim;CapsuleCollider passengerHitbox;public float speed,fuel=100,health=450;public bool wrecked;
        static Mesh cachedTire,cachedHub,cachedFrame,cachedPanels,cachedTrim,cachedSeats;static Material paint;
        CharacterController motor;Transform body;readonly List<Transform> wheels=new List<Transform>();float vertical,damageClock,dust;
        public float Kph=>Mathf.Abs(speed)*3.6f;
        public bool Available=>!wrecked&&health>0&&fuel>.1f&&!driver&&!botDriver;
        public static RoverVehicle Spawn(Vector3 p,Transform parent)
        {var go=new GameObject("R-4 Expedition / driveable rover");go.transform.SetParent(parent);go.transform.position=p;var rover=go.AddComponent<RoverVehicle>();rover.Build();VehicleInstances.Register(rover);return rover;}
        void OnEnable(){All.Add(this);ConfigureVehicleContacts();}void OnDisable(){All.Remove(this);}
        void Build()
        {
            motor=gameObject.AddComponent<CharacterController>();motor.center=Vector3.up*.9f;motor.height=1.8f;motor.radius=.93f;motor.stepOffset=.45f;motor.slopeLimit=40;ConfigureVehicleContacts();
            body=new GameObject("Suspended chassis").transform;body.SetParent(transform,false);BuildCombatHitboxes();var w=IslandWorld.I;if(!paint)paint=w.Mat("Expedition olive automotive paint",new Color(.24f,.29f,.17f),.45f,.42f);
            var frame=new MeshDraft();var panels=new MeshDraft();var trim=new MeshDraft();var seats=new MeshDraft();
            frame.Box(new Vector3(0,.5f,0),new Vector3(1.65f,.18f,3.7f));panels.Box(new Vector3(0,.88f,1.15f),new Vector3(1.6f,.48f,1.1f));panels.Box(new Vector3(0,1.12f,-1.15f),new Vector3(1.65f,.68f,.9f));
            for(int s=-1;s<=1;s+=2){panels.Box(new Vector3(s*.81f,.85f,0),new Vector3(.15f,.6f,1.4f));frame.Beam(new Vector3(s*.78f,.9f,-1.3f),new Vector3(s*.78f,2,-.75f),.06f,12);frame.Beam(new Vector3(s*.78f,2,-.75f),new Vector3(s*.78f,2,.6f),.06f,12);frame.Beam(new Vector3(s*.78f,2,.6f),new Vector3(s*.78f,1.05f,1.1f),.06f,12);
                frame.Box(new Vector3(s*.98f,.48f,0),new Vector3(.3f,.1f,1.9f));trim.Box(new Vector3(s*1.05f,1.36f,.65f),new Vector3(.23f,.2f,.16f));
                seats.Box(new Vector3(s*.4f,.75f,-.05f),new Vector3(.64f,.25f,.72f));seats.Box(new Vector3(s*.4f,1.14f,-.4f),new Vector3(.64f,.8f,.15f),Quaternion.Euler(10,0,0));seats.Box(new Vector3(s*.4f,1.64f,-.4f),new Vector3(.4f,.28f,.18f));
                for(int end=-1;end<=1;end+=2){Vector3 axle=new Vector3(s*.94f,.54f,end*1.2f);frame.Beam(new Vector3(0,.55f,end*1.2f),axle,.08f,12);frame.Beam(axle+Vector3.up*.15f,new Vector3(s*.65f,1,end*1.2f),.06f,12);
                    var tire=new MeshDraft();tire.Beam(new Vector3(-.18f,0,0),new Vector3(.18f,0,0),.51f,32);var hub=new MeshDraft();hub.Beam(new Vector3(-.20f,0,0),new Vector3(.20f,0,0),.27f,24);
                    for(int t=0;t<32;t++){float a=t*Mathf.PI*2/32;Vector3 q=new Vector3(0,Mathf.Cos(a)*.51f,Mathf.Sin(a)*.51f);tire.Box(q,new Vector3(.4f,.06f,.085f),Quaternion.Euler(a*Mathf.Rad2Deg,0,0));}
                    for(int bolt=0;bolt<6;bolt++){float a=bolt*Mathf.PI/3;hub.Beam(new Vector3(-.22f,Mathf.Cos(a)*.17f,Mathf.Sin(a)*.17f),new Vector3(.22f,Mathf.Cos(a)*.17f,Mathf.Sin(a)*.17f),.032f,8);}
                    var pivot=new GameObject("Suspension wheel").transform;pivot.SetParent(body,false);pivot.localPosition=axle;if(!cachedTire)cachedTire=tire.Finish("32 segment treaded tyre");if(!cachedHub)cachedHub=hub.Finish("Alloy wheel with hub bolts");MeshPart(cachedTire,w.dark,pivot);MeshPart(cachedHub,w.metal,pivot);wheels.Add(pivot);
                }
            }
            frame.Beam(new Vector3(-.78f,2,.6f),new Vector3(.78f,2,.6f),.06f,12);frame.Beam(new Vector3(-.78f,2,-.75f),new Vector3(.78f,2,-.75f),.06f,12);
            for(int i=0;i<11;i++)trim.Box(new Vector3(-.65f+i*.13f,.93f,1.72f),new Vector3(.05f,.30f,.035f));
            for(int s=-1;s<=1;s+=2){frame.Box(new Vector3(s*.62f,.7f,1.9f),new Vector3(.35f,.12f,.4f));var lamp=Combatant.MeshPart("Headlight lens",PrimitiveType.Sphere,new Vector3(s*.6f,1.1f,1.73f),new Vector3(.26f,.23f,.06f),w.gold,body);}
            frame.Box(new Vector3(0,1.22f,.7f),new Vector3(1.5f,.28f,.22f));
            for(int i=0;i<5;i++)trim.Box(new Vector3(-.5f+i*.25f,1.35f,.64f),new Vector3(.12f,.04f,.15f));
            if(!cachedFrame){cachedFrame=frame.Finish("Rover chassis and roll cage");cachedPanels=panels.Finish("Rover body panels");cachedTrim=trim.Finish("Rover grille and instruments");cachedSeats=seats.Finish("Contoured rover seating");}MeshPart(cachedFrame,w.metal,body);MeshPart(cachedPanels,paint,body);MeshPart(cachedTrim,w.dark,body);MeshPart(cachedSeats,w.dark,body);
        }
        static void MeshPart(Mesh mesh,Material material,Transform parent){var go=new GameObject(mesh.name);go.transform.SetParent(parent,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=material;}
        public void PoseOccupant(Combatant actor)
        {
            if(!actor)return;var seat=body?body:transform;
            actor.transform.SetPositionAndRotation(seat.TransformPoint(new Vector3(-.4f,.425f,0)),seat.rotation);
            actor.CharacterRig?.DrivingPose();
            FitPassengerHitbox(actor);
        }
        // The vehicle camera is independent of the player's on-foot perspective.
        public bool Enter(PlayerAgent p)
        {var game=StormGame.I;if(!game||!game.InMatch||game.paused||!Available||!p||p.vehicle||p.dead||p.water.swimming||p.deployment!=DeploymentStage.Landed||Vector3.Distance(p.transform.position,transform.position)>5)return false;p.ResetStance();p.CancelSprint();driver=p;p.vehicle=this;p.motor.enabled=false;p.reloadRemaining=p.useRemaining=0;p.HideHeldWeapons();AttachPassengerHitbox(p);PoseOccupant(p);return true;}
        public bool Exit()
        {
            if(!driver)return false;var p=driver;
            for(int side=-1;side<=1;side+=2){Vector3 exit=transform.position+transform.right*side*2.4f;exit.y=Mathf.Max(exit.y,IslandWorld.Height(exit.x,exit.z))+.25f;
                if(Physics.CheckCapsule(exit+Vector3.up*.4f,exit+Vector3.up*1.45f,.34f,~0,QueryTriggerInteraction.Ignore))continue;
                p.CancelSprint();DetachOccupant(p);p.Teleport(exit);p.SetPerspective(p.thirdPerson);speed*=.3f;return true;}
            StormGame.I.Toast("两侧有障碍，移至空旷处再下车");return false;
        }
        public bool EnterBot(BotAgent bot)
        {
            if(!Available||!bot||bot.dead||bot.vehicle||bot.water.swimming||bot.deployment!=DeploymentStage.Landed||Vector3.Distance(bot.transform.position,transform.position)>5||StormGame.I.paused||!StormGame.I.InMatch)return false;
            botDriver=bot;claim=null;bot.vehicle=this;bot.motor.enabled=false;
            AttachPassengerHitbox(bot);
            PoseOccupant(bot);return true;
        }
        public bool ExitBot(bool emergency=false)
        {
            if(!botDriver)return false;var bot=botDriver;
            for(int i=0;i<8;i++){float a=i*Mathf.PI/4;Vector3 p=transform.position+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*3.2f;p.y=IslandWorld.Height(p.x,p.z)+.25f;
                if(Physics.CheckCapsule(p+Vector3.up*.4f,p+Vector3.up*1.45f,.35f,~0,QueryTriggerInteraction.Ignore))continue;
                DetachOccupant(bot);bot.Teleport(p);speed=0;return true;}
            if(emergency){DetachOccupant(bot);bot.Teleport(transform.position+Vector3.up*3);speed=0;return true;}return false;
        }
        public bool ClearAhead(Vector3 direction,float distance)
        {
            var hits=Physics.SphereCastAll(transform.position+Vector3.up*1.1f,.85f,direction,distance,~0,QueryTriggerInteraction.Ignore);
            foreach(var h in hits)if(h.collider!=motor&&h.collider.GetComponentInParent<RoverVehicle>()!=this&&!h.collider.GetComponentInParent<Combatant>())return false;
            Vector3 end=transform.position+direction*distance;return IslandWorld.Height(end.x,end.z)>2&&Mathf.Abs(IslandWorld.Height(end.x,end.z)-IslandWorld.Height(transform.position.x,transform.position.z))<distance*.5f;
        }
        public void Drive(float throttle,float steering,bool boost,float dt)
        {
            if(wrecked)return;float wet=WaterDepth;float target=throttle*(throttle<0?9:boost?40:29)*WaterSpeedFactor(wet);if(fuel<=0)target=0;
            speed=Mathf.MoveTowards(speed,target,dt*(throttle==0?12:8)*(wet>0?2.5f:1));fuel=Mathf.Max(0,fuel-Mathf.Abs(speed)*dt*.0018f);
            SteerWithoutClimbing(steering*48*dt*Mathf.Clamp(speed/8,-1,1));
            float ahead=IslandWorld.Height(transform.position.x+transform.forward.x*2,transform.position.z+transform.forward.z*2);
            float behind=IslandWorld.Height(transform.position.x-transform.forward.x*2,transform.position.z-transform.forward.z*2);
            body.localRotation=Quaternion.Slerp(body.localRotation,Quaternion.Euler(-Mathf.Atan2(ahead-behind,4)*Mathf.Rad2Deg,0,-steering*Mathf.Abs(speed)*.10f),dt*8);
            vertical=motor.isGrounded?-3:Mathf.Max(wet>0?-3.5f:-55,vertical-(wet>0?5:28)*dt);
            // Uphill velocity follows the road grade; the controller still resolves all obstacles.
            Vector3 old=transform.position;float climb=Mathf.Max(0,(ahead-behind)/4*speed);
            Vector3 movement=(transform.forward*speed+Vector3.up*(vertical+climb))*dt;
            MoveWithVehicleContacts(movement);
            float actual=Vector3.Distance(old,transform.position)/Mathf.Max(.001f,dt);damageClock-=dt;
            if(Mathf.Abs(speed)>12&&actual<Mathf.Abs(speed)*.3f&&damageClock<=0){Damage(Mathf.Abs(speed)*1.2f);speed=0;damageClock=.7f;}
            foreach(var wheel in wheels)wheel.Rotate(speed*dt*110,0,0,Space.Self);
            dust-=dt;if(dust<=0&&Mathf.Abs(speed)>5&&wet<.05f){dust=.08f;StormFX.I.Burst(transform.position-transform.forward*1.8f,new Color(.65f,.57f,.4f,.22f),3,2,.8f,1.1f,true);}
            if(Mathf.Abs(transform.position.x)>3990||Mathf.Abs(transform.position.z)>3990){speed=0;Damage(30*dt);}
        }
        public void Damage(float amount,Combatant source=null)
        {
            if(NetworkSession.Replica)return;
            if(wrecked||amount<=0)return;
            health=Mathf.Max(0,health-amount);
            if(source){lastDamageSource=source;lastDamageTime=Time.time;if(botDriver)botDriver.ObserveVehicleAttack(source);}
            if(health<=0)Explode(source?source:Time.time-lastDamageTime<10?lastDamageSource:null);
        }
        void Update()
        {if(NetworkSession.Waiting||NetworkSession.Replica)return;using(NetworkSession.Scope(driver))TickNetworkVehicle();}
        void TickNetworkVehicle()
        {
            var g=StormGame.I;if(!g||!g.InMatch||g.paused)return;
            if(wrecked){if(!motor.isGrounded)SettleUndrivenVehicle(Time.deltaTime);return;}
            if(botDriver){if(botDriver.dead)DetachOccupant(botDriver);return;}
            if(driver){if(driver.dead){DetachOccupant(driver);return;}if(!g.automated)Drive(Input.GetAxisRaw("Vertical"),Input.GetAxisRaw("Horizontal"),driver.SprintRequested,Time.deltaTime);PoseOccupant(driver);}
            else if(Mathf.Abs(speed)>.1f)Drive(0,0,false,Time.deltaTime);else if(!motor.isGrounded)SettleUndrivenVehicle(Time.deltaTime);
        }
        void LateUpdate(){var g=StormGame.I;if(!g||!g.InMatch||g.paused||wrecked)return;if(driver)PoseOccupant(driver);else if(botDriver)PoseOccupant(botDriver);}
        public void FollowCamera(Camera cam,float yaw,float pitch)
        {Quaternion r=Quaternion.Euler(Mathf.Clamp(pitch,-15,50)+12,yaw,0);Vector3 anchor=transform.position+Vector3.up*2,offset=r*new Vector3(0,1,-7);float distance=offset.magnitude;if(Physics.SphereCast(anchor,.2f,offset.normalized,out var hit,distance,~0,QueryTriggerInteraction.Ignore))distance=Mathf.Max(1,hit.distance-.2f);cam.transform.SetPositionAndRotation(anchor+offset.normalized*distance,r);cam.fieldOfView=84;}
    }
}
