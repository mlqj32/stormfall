using UnityEngine;

namespace Stormfall
{
    public sealed partial class RoverVehicle
    {
        // The controller handles terrain and scenery. Car pairs use the full chassis
        // footprint and horizontal contact normals, so neither car becomes a ramp.
        const float ContactHalfWidth=1.2f,ContactHalfLength=2.15f,ContactHeight=2.2f,ContactGap=.06f;
        void ConfigureVehicleContacts()
        {
            if(!motor)return;
            foreach(var other in All)if(other&&other!=this&&other.motor)Physics.IgnoreCollision(motor,other.motor,true);
        }
        static Vector3 ContactAxis(Quaternion rotation,RoverVehicle b,int index)
            =>index==0?rotation*Vector3.right:index==1?rotation*Vector3.forward:index==2?b.transform.right:b.transform.forward;
        static float ContactRadius(Quaternion rotation,Vector3 axis)
            =>Mathf.Abs(Vector3.Dot(rotation*Vector3.right,axis))*ContactHalfWidth+Mathf.Abs(Vector3.Dot(rotation*Vector3.forward,axis))*ContactHalfLength;
        bool ContactHeightOverlaps(RoverVehicle other,float verticalMove=0)
        {
            float y=transform.position.y,end=y+verticalMove,otherY=other.transform.position.y;
            return Mathf.Min(y,end)<otherY+ContactHeight+.08f&&Mathf.Max(y,end)+ContactHeight+.08f>otherY;
        }
        bool ChassisOverlap(RoverVehicle other,Quaternion rotation,out Vector3 correction)
        {
            correction=Vector3.zero;Vector3 delta=transform.position-other.transform.position;delta.y=0;if(delta.sqrMagnitude>26.1f)return false;float depth=float.PositiveInfinity;
            for(int i=0;i<4;i++)
            {
                Vector3 axis=ContactAxis(rotation,other,i);float offset=Vector3.Dot(delta,axis);
                float overlap=ContactRadius(rotation,axis)+ContactRadius(other.transform.rotation,axis)+ContactGap-Mathf.Abs(offset);
                if(overlap<=.0001f)return false;
                if(overlap<depth){depth=overlap;float sign=Mathf.Abs(offset)>.0001f?Mathf.Sign(offset):GetInstanceID()<other.GetInstanceID()?-1:1;correction=axis*sign*(overlap+.005f);}
            }
            return true;
        }
        bool SweepChassis(RoverVehicle other,Vector3 displacement,out float time,out Vector3 normal)
        {
            time=0;normal=Vector3.zero;float exit=1;Vector3 delta=transform.position-other.transform.position;delta.y=0;float reach=displacement.magnitude+5.1f;if(delta.sqrMagnitude>reach*reach)return false;
            for(int i=0;i<4;i++)
            {
                Vector3 axis=ContactAxis(transform.rotation,other,i);float offset=Vector3.Dot(delta,axis),motion=Vector3.Dot(displacement,axis);
                float radius=ContactRadius(transform.rotation,axis)+ContactRadius(other.transform.rotation,axis)+ContactGap;
                if(Mathf.Abs(motion)<.000001f){if(Mathf.Abs(offset)>=radius)return false;continue;}
                float first=(-radius-offset)/motion,last=(radius-offset)/motion;Vector3 face=axis*(motion>0?-1:1);
                if(first>last){float swap=first;first=last;last=swap;}
                if(first>=time){time=first;normal=face;}exit=Mathf.Min(exit,last);if(time>exit)return false;
            }
            return time>=0&&time<=1&&exit>=0&&normal.sqrMagnitude>.5f&&Vector3.Dot(displacement,normal)<-.000001f;
        }
        void SeparateChassis(float verticalMove)
        {
            // This also repairs overlapping spawn/landing states without raising a car.
            for(int pass=0;pass<4;pass++)
            {
                bool moved=false;
                foreach(var other in All)
                {
                    if(!other||other==this||!other.motor||!ContactHeightOverlaps(other,verticalMove)||!ChassisOverlap(other,transform.rotation,out var correction))continue;
                    Vector3 before=transform.position;motor.Move(correction);moved|=(transform.position-before).sqrMagnitude>.000001f;
                    // A wall can prevent this car from separating. Let the other car
                    // move into its free space instead, still through its controller.
                    if(ChassisOverlap(other,transform.rotation,out correction))other.motor.Move(-correction);
                }
                if(!moved)break;
            }
        }
        bool RotationClear(Quaternion rotation)
        {
            foreach(var other in All)if(other&&other!=this&&other.motor&&ContactHeightOverlaps(other)&&ChassisOverlap(other,rotation,out _))return false;
            return true;
        }
        void SteerWithoutClimbing(float degrees)
        {
            SeparateChassis(0);int steps=Mathf.Max(1,Mathf.CeilToInt(Mathf.Abs(degrees)/2));float step=degrees/steps;
            for(int i=0;i<steps;i++)
            {
                Quaternion start=transform.rotation,end=start*Quaternion.Euler(0,step,0);
                if(RotationClear(end)){transform.rotation=end;continue;}
                float low=0,high=1;for(int j=0;j<8;j++){float mid=(low+high)*.5f;if(RotationClear(Quaternion.Slerp(start,end,mid)))low=mid;else high=mid;}
                transform.rotation=Quaternion.Slerp(start,end,low);break;
            }
        }
        void MoveWithVehicleContacts(Vector3 movement)
        {
            SeparateChassis(movement.y);Vector3 remaining=new Vector3(movement.x,0,movement.z);float verticalMove=movement.y;
            for(int pass=0;pass<4;pass++)
            {
                float time=1;RoverVehicle touched=null;Vector3 normal=Vector3.zero;
                foreach(var other in All)
                {
                    if(!other||other==this||!other.motor||!ContactHeightOverlaps(other,verticalMove))continue;
                    if(SweepChassis(other,remaining,out float hitTime,out var hitNormal)&&hitTime<=time){time=hitTime;touched=other;normal=hitNormal;}
                }
                Vector3 travel=remaining*(touched?Mathf.Max(0,time-.0001f):1);
                SweepRoadkill(travel);motor.Move(travel+Vector3.up*verticalMove);verticalMove=0;
                if(!touched)break;
                RegisterVehicleImpact(touched,normal);
                // Lose the part of velocity directed into the other chassis; the
                // tangential component may slide along its side, never over its roof.
                Vector3 velocity=transform.forward*speed;float inward=Mathf.Max(0,-Vector3.Dot(velocity,normal));
                float retained=velocity.sqrMagnitude>.001f?Mathf.Sqrt(Mathf.Max(0,1-inward*inward/velocity.sqrMagnitude)):0;speed*=retained;
                remaining=Vector3.ProjectOnPlane(remaining*(1-time),normal);
                if(remaining.sqrMagnitude<.000001f||wrecked)break;
            }
        }
        void SettleUndrivenVehicle(float dt)
        {
            float wet=WaterDepth;vertical=motor.isGrounded?-3:Mathf.Max(wet>0?-3.5f:-55,vertical-(wet>0?5:28)*dt);
            MoveWithVehicleContacts(Vector3.up*vertical*dt);
        }
    }
}
