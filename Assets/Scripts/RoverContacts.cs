using System.Collections.Generic;
using UnityEngine;

namespace Stormfall
{
    public sealed partial class RoverVehicle
    {
        public const float RoadkillSpeed=4;
        readonly RaycastHit[] contactHits=new RaycastHit[96];
        readonly HashSet<Combatant> contacted=new HashSet<Combatant>();
        public Combatant Operator=>driver?(Combatant)driver:botDriver;
        public float WaterDepth=>Mathf.Max(0,WaterMotion.SeaLevel-(transform.position.y+.65f));
        public static float WaterSpeedFactor(float depth)=>Mathf.Lerp(1,.12f,Mathf.Clamp01(depth/1.2f));
        public bool CanRunOver(Combatant target)
        {
            var g=StormGame.I;var pilot=Operator;
            return g&&g.InMatch&&!g.paused&&!wrecked&&pilot&&!pilot.dead&&Mathf.Abs(speed)>=RoadkillSpeed&&target&&target!=pilot&&!target.dead&&target.deployment==DeploymentStage.Landed&&!g.Friendly(pilot,target);
        }
        public int SweepRoadkill(Vector3 displacement)
        {
            if(displacement.sqrMagnitude<.000001f||!Operator||Mathf.Abs(speed)<RoadkillSpeed)return 0;
            Vector3 lower=transform.position+Vector3.up*.95f,upper=transform.position+Vector3.up*1.1f;
            float distance=displacement.magnitude;Vector3 direction=displacement/distance;
            int count=Physics.CapsuleCastNonAlloc(lower,upper,.96f,direction,contactHits,distance+.03f,~0,QueryTriggerInteraction.Ignore);
            var hits=count==contactHits.Length?Physics.CapsuleCastAll(lower,upper,.96f,direction,distance+.03f,~0,QueryTriggerInteraction.Ignore):contactHits;
            if(hits!=contactHits)count=hits.Length;
            float barrier=distance+.03f;
            for(int i=0;i<count;i++)
            {
                var c=hits[i].collider;if(c.GetComponentInParent<RoverVehicle>()==this)continue;
                // Ground contact is not a frontal barrier.
                if(!c.GetComponentInParent<Combatant>()&&hits[i].normal.y<.65f)barrier=Mathf.Min(barrier,hits[i].distance);
            }
            contacted.Clear();int eliminated=0;
            for(int i=0;i<count;i++)
            {
                if(hits[i].distance>barrier+.015f)continue;
                var actor=hits[i].collider.GetComponentInParent<Combatant>();
                if(!CanRunOver(actor)||!contacted.Add(actor))continue;
                actor.Damage(100000,Operator,false,false,"载具碾压");if(actor.dead)eliminated++;
            }
            return eliminated;
        }
    }
}
