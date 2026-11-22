using UnityEngine;
namespace Stormfall
{
    [DefaultExecutionOrder(100)]
    public sealed class NetworkActorProxy : MonoBehaviour
    {
        public Combatant actor;Vector3 target;float yaw;bool initialized;
        public void Push(Vector3 position,float angle)
        {
            target=position;yaw=angle;
            if(!initialized||Vector3.Distance(transform.position,target)>20){actor.Teleport(target);initialized=true;}
            if(actor.motor)actor.motor.enabled=false;
        }
        void LateUpdate()
        {
            if(!initialized||!NetworkSession.Replica||!actor)return;
            float blend=1-Mathf.Exp(-22*Time.unscaledDeltaTime);
            transform.position=Vector3.Lerp(transform.position,target,blend);transform.rotation=Quaternion.Slerp(transform.rotation,Quaternion.Euler(0,yaw,0),blend);
            if(!actor.dead){if(actor is PlayerAgent player)player.PresentNetworkRemote();else if(actor.deployment==DeploymentStage.Landed||actor.deployment==DeploymentStage.SpawnIsland)actor.CharacterRig?.Ground(new Vector2(actor.velocity.x,actor.velocity.z).magnitude,Time.deltaTime);}
        }
    }
    public sealed partial class RoverVehicle
    {
        public void ApplyNetworkVehicle(NetworkVehicleState state)
        {
            motor.enabled=false;transform.SetPositionAndRotation(new Vector3(state.x,state.y,state.z),Quaternion.Euler(state.rx,state.ry,state.rz));
            health=state.health;fuel=state.fuel;speed=state.speed;wrecked=state.wrecked;
        }
    }
}
