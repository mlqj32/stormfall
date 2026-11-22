using System.Collections.Generic;
using UnityEngine;

namespace Stormfall
{
    // PMX rear fins have no imported rigid-body simulation. Keep the waist attachment
    // while letting the long hem hang in gravity, independently of humanoid hip tilt.
    [DefaultExecutionOrder(11010)]
    public sealed class KokomiGarmentMotion : MonoBehaviour
    {
        sealed class Segment
        {
            public Transform bone,tip;
            public Quaternion rest;
            public Vector3 direction,settled;
            public float length,gravity;
        }
        readonly List<Segment> segments=new List<Segment>();
        Combatant owner;
        public int SegmentCount=>segments.Count;
        public static KokomiGarmentMotion Attach(Combatant actor)
        {
            Transform right=null,left=null;
            foreach(var bone in actor.visual.GetComponentsInChildren<Transform>(true))
            {if(bone.name.EndsWith("右后摆_0_1"))right=bone;if(bone.name.EndsWith("左后摆_0_1"))left=bone;}
            if(!right||!left)return null;
            var motion=actor.visual.gameObject.AddComponent<KokomiGarmentMotion>();motion.owner=actor;
            motion.AddChain(right,.42f);motion.AddChain(left,.42f);
            foreach(var bone in actor.visual.GetComponentsInChildren<Transform>(true))
                if(bone.name.EndsWith("右带_0_1")||bone.name.EndsWith("左带_0_1"))motion.AddChain(bone,.7f);
            return motion;
        }
        void AddChain(Transform root,float gravity)
        {
            for(var bone=root;bone.childCount>0;bone=bone.GetChild(0))
            {
                var tip=bone.GetChild(0);Vector3 delta=tip.position-bone.position;
                segments.Add(new Segment{bone=bone,tip=tip,rest=bone.localRotation,length=delta.magnitude,gravity=gravity,direction=owner.transform.InverseTransformDirection(delta.normalized)});
            }
        }
        void LateUpdate(){if(owner&&!owner.dead)Apply(Time.deltaTime);}
        public void Apply(float dt)
        {
            float blend=dt<=0?1:1-Mathf.Exp(-12*Mathf.Min(dt,.05f));
            // World-space directions, without storing world-space tail positions:
            // aircraft travel and teleports cannot stretch the garment behind the actor.
            Quaternion yaw=Quaternion.Euler(0,owner.transform.eulerAngles.y,0);
            Vector3 drift=Vector3.ClampMagnitude(-owner.velocity*.012f,.10f);
            foreach(var s in segments)
            {
                s.bone.localRotation=s.rest;
                Vector3 wanted=(yaw*Vector3.Slerp(s.direction,Vector3.down,s.gravity)+drift).normalized;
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
