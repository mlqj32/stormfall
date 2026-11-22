using UnityEngine;

namespace Stormfall
{
    public partial class BotAgent
    {
        public int VehicleThreatsObserved {get;private set;}
        public int VehicleEvades {get;private set;}
        public int VehicleAttacksObserved {get;private set;}
        public int DrivingEvasions {get;private set;}
        RoverVehicle observedVehicle,dodgedVehicle;float vehicleScanAt,vehicleDodgeUntil,driveThreatUntil,nextDriveEvasion,driveEvasionUntil,driveEvasionDirection;
        Vector3 vehicleDodgeGoal,driveThreatPosition;
        public void ObserveVehicleAttack(Combatant source)
        {
            if(!source||source==this||dead||StormGame.I.Friendly(this,source))return;
            // Damage/contact supplies a last known direction, never a live through-wall target.
            driveThreatPosition=source.transform.position;driveThreatUntil=Time.time+3;
            VehicleAttacksObserved++;think=0;
        }
        bool ObserveThreateningVehicle(bool driving)
        {
            if(Time.time<vehicleScanAt)return observedVehicle;
            vehicleScanAt=Time.time+.12f;var previousVehicle=observedVehicle;observedVehicle=null;
            float best=float.PositiveInfinity;var g=StormGame.I;
            foreach(var car in RoverVehicle.All)
            {
                var pilot=car.Operator;
                if(car==vehicle||car.wrecked||!pilot||pilot.dead||g.Friendly(this,pilot))continue;
                Vector3 delta=car.transform.position-transform.position;float d=delta.sqrMagnitude;
                float radius=driving?70:Mathf.Max(55,EngagementRange);
                if(d>radius*radius)continue;
                float priority=car.Approaching(transform.position,driving&&vehicle?vehicle.transform.forward*vehicle.speed:velocity,out _)?d-100000:d;
                if(priority>=best)continue;
                bool audible=Mathf.Abs(car.speed)>4&&d<55*55;
                if(!audible&&(d>EngagementRange*EngagementRange||Vector3.Dot(transform.forward,delta.normalized)<.5f))continue;
                if(!car.VisibleFrom(Eye,vehicle))continue;
                observedVehicle=car;best=priority;
            }
            if(observedVehicle&&observedVehicle!=previousVehicle)VehicleThreatsObserved++;
            return observedVehicle;
        }
        bool EvadeApproachingVehicle()
        {
            ObserveThreateningVehicle(false);
            bool committed=Time.time<vehicleDodgeUntil&&FlatDistance(transform.position,vehicleDodgeGoal)>.7f;
            var car=committed?dodgedVehicle:observedVehicle;
            // Recheck occlusion between observations. Buildings still conceal drivers/engines.
            if(!car||!car.Operator||car.wrecked||!car.VisibleFrom(Eye))return false;
            if(!committed&&!car.Approaching(transform.position,velocity,out _))return false;
            if(Time.time>=vehicleDodgeUntil||FlatDistance(transform.position,vehicleDodgeGoal)<.7f)
            {
                Vector3 heading=car.transform.forward*Mathf.Sign(car.speed),side=Vector3.Cross(Vector3.up,heading);
                float preference=Vector3.Dot(transform.position-car.transform.position,side)>=0?1:-1;
                bool found=false;Vector3 goal=transform.position;
                for(int n=0;n<4;n++)
                {
                    Vector3 direction=side*preference*(n%2==0?1:-1);
                    float length=n<2?7:4;
                    if(!Navigator.TryStand(transform.position+direction*length,transform.position.y,out var stand)||!Navigator.Clear(transform.position,stand))continue;
                    goal=stand;found=true;break;
                }
                if(!found)return false;
                dodgedVehicle=car;vehicleDodgeGoal=goal;vehicleDodgeUntil=Time.time+.85f;VehicleEvades++;
            }
            CancelItemAction();ReleaseBoarding();
            target=car.Operator;lastSeen=target.transform.position;lastSeenTime=Time.time;
            SetIntent(BotIntent.Evade,vehicleDodgeGoal);tacticalUntil=vehicleDodgeUntil;return true;
        }
        bool AcquireVehicleOpponent(out Combatant opponent)
        {
            opponent=null;if(!ObserveThreateningVehicle(false))return false;
            var car=observedVehicle;
            if(!car||!car.Operator||car.wrecked||!car.VisibleFrom(Eye))return false;
            opponent=car.Operator;return true;
        }
        bool DrivingThreat(RoverVehicle car,out Vector3 threat)
        {
            threat=driveThreatPosition;
            if(ObserveThreateningVehicle(true)&&observedVehicle&&observedVehicle.VisibleFrom(Eye,car)&&
                observedVehicle.Approaching(car.transform.position,car.transform.forward*car.speed,out _))
            {threat=observedVehicle.transform.position;return true;}
            return Time.time<driveThreatUntil;
        }
        float EvasiveSteering(RoverVehicle car,Vector3 threat,float fallback)
        {
            if(Time.time<driveEvasionUntil)
                return car.ClearAhead(Quaternion.Euler(0,driveEvasionDirection*30,0)*car.transform.forward,10)?driveEvasionDirection:fallback;
            if(Time.time<nextDriveEvasion)return fallback;
            Vector3 delta=threat-car.transform.position;float turn=Vector3.Dot(delta,car.transform.right)>=0?-1:1;
            if(!car.ClearAhead(Quaternion.Euler(0,turn*30,0)*car.transform.forward,10))turn=-turn;
            if(!car.ClearAhead(Quaternion.Euler(0,turn*30,0)*car.transform.forward,10))return fallback;
            // A short lane-change pulse, then route correction; continuous full lock would circle.
            DrivingEvasions++;driveEvasionDirection=turn;driveEvasionUntil=Time.time+.45f;nextDriveEvasion=Time.time+1.3f;
            return turn;
        }
    }
}
