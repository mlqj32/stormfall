using UnityEngine;

namespace Stormfall
{
    public enum PlayerStance { Standing,Crouching,Prone }
    public partial class PlayerAgent
    {
        public bool prone {get;private set;}
        public bool SprintRequested {get;private set;}
        public bool SprintExhausted {get;private set;}
        float lastForwardTap=-10;
        public void ReadSprintInput(bool pressed,bool held,bool blocked,float time)
        {
            if(blocked){lastForwardTap=-10;CancelSprint();return;}
            if(!held)CancelSprint();
            if(!pressed)return;
            if(time-lastForwardTap<=.28f){if(!SprintRequested)ToggleSprint();lastForwardTap=-10;}
            else lastForwardTap=time;
        }
        public float TargetFieldOfView=>IsScoped?EquipmentRules.FieldOfView(ScopeZoom):aiming?EquipmentRules.AdsFieldOfView:EquipmentRules.HipFieldOfView;
        CapsuleCollider proneHitbox;
        float cameraStanceHeight=-1;
        Vector3 StanceCameraAnchor(float dt)
        {
            float target=prone?.42f:motor.height-.14f;
            if(cameraStanceHeight<0)cameraStanceHeight=target;
            cameraStanceHeight=Mathf.Lerp(cameraStanceHeight,target,1-Mathf.Exp(-14*dt));
            Vector3 desired=transform.position+Vector3.up*cameraStanceHeight+(prone?transform.forward*.65f:Vector3.zero);
            // Start inside the physical body, so an old standing eye height or a jump
            // cannot start the camera sweep already inside the upstairs slab.
            if(deployment==DeploymentStage.Landed||deployment==DeploymentStage.SpawnIsland)
                desired=ConstrainCameraPosition(transform.position+Vector3.up*(motor.height*.5f),desired);
            return desired;
        }
        public Vector3 ConstrainCameraPosition(Vector3 safeOrigin,Vector3 desired)
        {
            Vector3 delta=desired-safeOrigin;float length=delta.magnitude;
            if(length<.0001f)return safeOrigin;
            return safeOrigin+delta/length*Mathf.Min(length,ThirdPersonDistance(safeOrigin,delta));
        }
        readonly Collider[] stanceOverlaps=new Collider[64];
        readonly RaycastHit[] proneSweeps=new RaycastHit[64];
        readonly RaycastHit[] shotHits=new RaycastHit[64];
        bool ShotContact(Vector3 origin,Vector3 direction,float range,out RaycastHit nearest)
        {
            if(!Physics.Raycast(origin,direction,out nearest,range,~0,QueryTriggerInteraction.Collide))return false;
            if(nearest.collider.GetComponentInParent<Combatant>()!=this)return true;
            int count=Physics.RaycastNonAlloc(origin,direction,shotHits,range,~0,QueryTriggerInteraction.Collide);
            var hits=count==shotHits.Length?Physics.RaycastAll(origin,direction,range,~0,QueryTriggerInteraction.Collide):shotHits;
            if(hits!=shotHits)count=hits.Length;
            float distance=range;bool found=false;
            for(int i=0;i<count;i++)if(hits[i].collider.GetComponentInParent<Combatant>()!=this&&hits[i].distance<distance){distance=hits[i].distance;nearest=hits[i];found=true;}
            return found;
        }
        public void CancelSprint(){SprintRequested=false;sprinting=false;if(dead&&proneHitbox)proneHitbox.enabled=false;}
        public void ToggleSprint()
        {
            if(SprintRequested){CancelSprint();return;}
            if(stamina<25||SprintExhausted){StormGame.I.Toast("体力不足，恢复后双击 W 奔跑");return;}
            if(prone||crouching){if(!TrySetStance(PlayerStance.Standing))return;}
            SprintRequested=true;
        }
        public void TickSprint(Vector2 input,bool requested,float dt,bool swimming=false)
        {
            if(SprintExhausted&&stamina>=25)SprintExhausted=false;
            bool permitted=swimming||(!aiming&&!prone&&!crouching&&!GrenadeAnimating&&useRemaining<=0);
            sprinting=requested&&!SprintExhausted&&stamina>0&&input.y>.1f&&permitted;
            stamina=Mathf.Clamp(stamina+(sprinting?(swimming?-8:-14):(swimming?12:20))*dt,0,100);
            if(stamina<=0&&sprinting){SprintExhausted=true;CancelSprint();}
            if(!swimming&&(aiming||prone||crouching||input.y<-.1f))CancelSprint();
        }
        bool OtherCollision(Collider col)=>col&&col.GetComponentInParent<Combatant>()!=this;
        bool ClearCapsule(Vector3 a,Vector3 b,float radius)
        {
            int count=Physics.OverlapCapsuleNonAlloc(a,b,radius,stanceOverlaps,~0,QueryTriggerInteraction.Ignore);
            var overlaps=count==stanceOverlaps.Length?Physics.OverlapCapsule(a,b,radius,~0,QueryTriggerInteraction.Ignore):stanceOverlaps;
            if(overlaps!=stanceOverlaps)count=overlaps.Length;
            for(int i=0;i<count;i++)if(OtherCollision(overlaps[i]))return false;
            return true;
        }
        void ProneEnds(Vector3 feet,Quaternion rotation,out Vector3 a,out Vector3 b)
        {Vector3 centre=feet+Vector3.up*.37f;Vector3 forward=rotation*Vector3.forward;a=centre-forward*.65f;b=centre+forward*.65f;}
        public bool ProneSpaceClear(Vector3 feet,Quaternion rotation)
        {ProneEnds(feet,rotation,out var a,out var b);return ClearCapsule(a,b,.29f);}
        public bool TrySetStance(PlayerStance next)
        {
            var g=StormGame.I;if(!g||!g.InMatch||g.paused||dead||vehicle||water.swimming||Vaulting||deployment!=DeploymentStage.Landed)return false;
            if(next==PlayerStance.Prone)
            {
                if(!motor.isGrounded||!ProneSpaceClear(transform.position,transform.rotation)){g.Toast("这里没有足够空间趴下");return false;}
            }
            else
            {
                float height=next==PlayerStance.Crouching?1.15f:1.8f;
                if(!ClearCapsule(transform.position+Vector3.up*(motor.radius+.045f),transform.position+Vector3.up*(height-motor.radius),motor.radius))
                {g.Toast("上方有障碍，无法改变姿势");return false;}
            }
            prone=next==PlayerStance.Prone;crouching=next==PlayerStance.Crouching;CancelSprint();slideTimer=0;
            TickStance(0);return true;
        }
        public void ResetStance()
        {
            prone=crouching=false;if(proneHitbox)proneHitbox.enabled=false;
            if(motor){motor.height=1.8f;motor.center=Vector3.up*.9f;motor.stepOffset=.35f;}
        }
        public void TickStance(float dt)
        {
            float target=prone?.72f:crouching?1.15f:1.8f;
            // Collision height changes immediately. The rendered pose and eye height ease separately.
            motor.height=target;motor.center=Vector3.up*(target*.5f);motor.stepOffset=prone?.08f:.35f;
            if(prone&&!proneHitbox){proneHitbox=gameObject.AddComponent<CapsuleCollider>();proneHitbox.isTrigger=true;proneHitbox.direction=2;proneHitbox.height=1.88f;proneHitbox.radius=.29f;proneHitbox.center=Vector3.up*.37f;}
            if(proneHitbox)proneHitbox.enabled=prone&&!dead;
            if(headHitbox)headHitbox.transform.position=Eye;
        }
        public void ApplyBodyHeading()
        {
            var desired=Quaternion.Euler(0,yaw,0);
            if(!prone){transform.rotation=desired;return;}
            float delta=Mathf.DeltaAngle(transform.eulerAngles.y,yaw);int steps=Mathf.CeilToInt(Mathf.Abs(delta)/5);
            float start=transform.eulerAngles.y;
            for(int i=1;i<=steps;i++){var next=Quaternion.Euler(0,start+delta*i/steps,0);if(!ProneSpaceClear(transform.position,next))break;transform.rotation=next;}
        }
        public void MoveGrounded(Vector3 move,float vertical,float dt)
        {
            Vector3 delta=move*dt;
            if(prone&&delta.sqrMagnitude>.000001f)
            {
                ProneEnds(transform.position,transform.rotation,out var a,out var b);
                int count=Physics.CapsuleCastNonAlloc(a,b,.29f,delta.normalized,proneSweeps,delta.magnitude+.02f,~0,QueryTriggerInteraction.Ignore);
                var hits=count==proneSweeps.Length?Physics.CapsuleCastAll(a,b,.29f,delta.normalized,delta.magnitude+.02f,~0,QueryTriggerInteraction.Ignore):proneSweeps;
                if(hits!=proneSweeps)count=hits.Length;
                float distance=delta.magnitude;for(int i=0;i<count;i++)if(OtherCollision(hits[i].collider))distance=Mathf.Min(distance,Mathf.Max(0,hits[i].distance-.02f));
                delta=delta.normalized*distance;
                if(!ProneSpaceClear(transform.position+delta,transform.rotation))delta=Vector3.zero;
            }
            var flags=motor.Move(delta+Vector3.up*(vertical*dt));
            if(vertical>0&&(flags&CollisionFlags.Above)!=0)gravity=0;
            else if(vertical<=0&&(flags&CollisionFlags.Below)!=0)gravity=-2;
        }
    }
}
