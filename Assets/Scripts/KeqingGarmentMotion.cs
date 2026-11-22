using System.Collections.Generic;
using UnityEngine;

namespace Stormfall
{
    // Keqing's long sleeves are PMX cloth chains, not humanoid arm bones. The
    // importer preserves their mesh/bones but only imports spring motion for hair.
    [DefaultExecutionOrder(11010)]
    public sealed class KeqingGarmentMotion : MonoBehaviour
    {
        sealed class Segment
        {
            public Transform bone,tip;
            public Quaternion rest;
            public Vector3 direction,settled;
            public float length;
        }
        readonly List<Segment> segments=new List<Segment>(14);
        Combatant owner;
        float elapsed;
        public int SegmentCount=>segments.Count;
        public static KeqingGarmentMotion Attach(Combatant actor)
        {
            if(!actor.visual.Find("Keqing_OfficialMMD"))return null;
            var existing=actor.visual.GetComponent<KeqingGarmentMotion>();if(existing)return existing;
            Transform right=null,left=null;
            foreach(var bone in actor.visual.GetComponentsInChildren<Transform>(true))
            {if(bone.name.EndsWith("右袖_0_1"))right=bone;if(bone.name.EndsWith("左袖_0_1"))left=bone;}
            if(!right||!left)return null;
            var motion=actor.visual.gameObject.AddComponent<KeqingGarmentMotion>();motion.owner=actor;
            motion.AddChain(right);motion.AddChain(left);return motion;
        }
        void AddChain(Transform root)
        {
            for(var bone=root;bone.childCount==1;bone=bone.GetChild(0))
            {
                var tip=bone.GetChild(0);Vector3 delta=tip.position-bone.position;
                if(delta.sqrMagnitude<.000001f)continue;
                segments.Add(new Segment{bone=bone,tip=tip,rest=bone.localRotation,length=delta.magnitude,direction=owner.transform.InverseTransformDirection(delta.normalized)});
            }
        }
        void LateUpdate()
        {
            if(!owner||owner.dead)return;var game=StormGame.I;if(game&&game.paused)return;
            elapsed+=Time.deltaTime;
            if(!owner.isPlayer&&game&&game.cam&&(game.cam.transform.position-owner.transform.position).sqrMagnitude>100*100&&elapsed<.25f)return;
            Apply(elapsed);elapsed=0;
        }
        public void Apply(float dt)
        {
            float blend=dt<=0?1:1-Mathf.Exp(-12*Mathf.Min(dt,.05f));
            Quaternion yaw=Quaternion.Euler(0,owner.transform.eulerAngles.y,0);
            Vector3 drift=Vector3.ClampMagnitude(-Vector3.ProjectOnPlane(owner.velocity,Vector3.up)*.012f,.1f);
            foreach(var s in segments)
            {
                // Preserve each attachment/segment length. Only free cloth rotates,
                // after humanoid animation and hair spring jobs have finished.
                s.bone.localRotation=s.rest;
                Vector3 wanted=(yaw*Vector3.Slerp(s.direction,Vector3.down,.86f)+drift).normalized;
                s.settled=s.settled.sqrMagnitude<.5f?wanted:Vector3.Slerp(s.settled,wanted,blend);
                Vector3 down=s.settled;
                float clearance=owner.transform.position.y+.055f-s.bone.position.y;
                if(down.y*s.length<clearance)
                {
                    down.y=Mathf.Clamp(clearance/Mathf.Max(.001f,s.length),-1,0);
                    Vector3 flat=Vector3.ProjectOnPlane(down,Vector3.up);
                    if(flat.sqrMagnitude<.001f)flat=-owner.transform.forward;
                    down=flat.normalized*Mathf.Sqrt(1-down.y*down.y)+Vector3.up*down.y;
                }
                Vector3 current=s.tip.position-s.bone.position;
                if(current.sqrMagnitude>.000001f)s.bone.rotation=Quaternion.FromToRotation(current,down)*s.bone.rotation;
            }
        }
    }
}
