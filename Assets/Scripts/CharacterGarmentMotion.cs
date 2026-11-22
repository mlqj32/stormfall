using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Stormfall
{
    // Reviewed cloth roots for every roster model. Short/structured skirts keep
    // their flare; long hems, ribbons and sleeves receive stronger gravity.
    [DefaultExecutionOrder(11020)]
    public sealed class CharacterGarmentMotion : MonoBehaviour
    {
        sealed class Segment
        {
            public Transform bone,tip;public Quaternion rest;
            public Vector3 direction,settled;public float length,gravity;
        }
        readonly List<Segment> segments=new List<Segment>();
        Combatant owner;float elapsed;
        public int SegmentCount=>segments.Count;
        public int ChainCount{get;private set;}
        static string Name(Transform bone)=>Regex.Replace(bone.name,@"^\d+_","");
        static string Pattern(int index)
        {
            switch(index)
            {
                case 0:return @"^(后摆_0_\d+_[LR]|带_0_1_[LR]|帽带_0_1_[LR])$";
                case 1:return @"^(スカート_0_\d+|[左右]带_0_1)$";
                case 2:return @"^(裙_0_\d+|[左右]袖_0_\d+)$";
                case 3:return @"^(裙_0_\d+|[左右]結_0_1|繩1_0_1|[左右]帶1_0_1)$";
                case 4:return @"^裙_0_\d+$";
                case 5:return @"^[前后]摆_0_\d+$";
                case 6:return @"^(スカート_0_\d+|后摆_0_\d+|[左右]袖_0_1|后带_0_1|[左右]结带_0_1)$";
                case 7:return @"^(スカート_0_\d+|[左右]带_0_1)$";
                case 8:return @"^(Q_0_\d+|[左右](HD|QD)_0_1|[左右]X_0_\d+|腰饰_1)$";
                case 9:return @"^(Q_0_\d+|QD_0_1|D2_0_1)$";
                case 10:return @"^(Q_0_\d+|HB[1-4]_0_\d+)$";
                case 11:return @"^(Q_0_\d+|[左右]J_0_1)$";
                case 12:return @"^(Q_0_\d+|S_0_1|QB_0_1|[左右](D|QD|HDJ|TS)_0_1|TS_0_\d+)$";
                case 13:return @"^(後擺_0_1|[左右]袖_0_1)$";
                // Kokomi's existing rear-fin/ribbon solver and Keqing's long
                // sleeve solver remain the sole owners of those specific chains.
                case 14:return @"^[左右]袖_0_1$";
                default:return "(?!)";
            }
        }
        static float Gravity(int index,string name)
        {
            if(name.Contains("袖")||name.Contains("X_"))return .82f;
            if(name.StartsWith("裙_")||name.StartsWith("スカート_")||name.StartsWith("Q_"))return index==3||index==11?.12f:.22f;
            if(name.Contains("摆")||name.Contains("擺")||name.StartsWith("HB"))return .42f;
            return .68f;
        }
        public static CharacterGarmentMotion Attach(Combatant actor)
        {
            var existing=actor.visual.GetComponent<CharacterGarmentMotion>();if(existing)return existing;
            int index=-1;
            for(int i=1;i<CharacterRoster.Sources.Length;i++)if(actor.visual.Find(CharacterRoster.Sources[i])){index=i;break;}
            var bones=actor.visual.GetComponentsInChildren<Transform>(true);
            if(index<0)foreach(var bone in bones)if(Name(bone)=="后摆_0_0_L"){index=0;break;}
            if(index<0)return null;
            var roots=new List<Transform>();var rule=new Regex(Pattern(index));
            foreach(var bone in bones)if(rule.IsMatch(Name(bone)))roots.Add(bone);
            if(roots.Count==0)return null;
            var motion=actor.visual.gameObject.AddComponent<CharacterGarmentMotion>();motion.owner=actor;
            var used=new HashSet<Transform>();
            foreach(var root in roots)motion.AddChain(root,Gravity(index,Name(root)),used);
            return motion;
        }
        void AddChain(Transform root,float gravity,HashSet<Transform> used)
        {
            string stem=Name(root).Split('_')[0];bool added=false;
            for(var bone=root;bone;)
            {
                Transform tip=null;
                for(int i=0;i<bone.childCount;i++){var child=bone.GetChild(i);if(Name(child).Split('_')[0]==stem){tip=child;break;}}
                if(!tip)break;
                Vector3 delta=tip.position-bone.position;
                if(delta.sqrMagnitude>.000001f&&used.Add(bone))
                {
                    segments.Add(new Segment{bone=bone,tip=tip,rest=bone.localRotation,length=delta.magnitude,gravity=gravity,direction=owner.transform.InverseTransformDirection(delta.normalized)});added=true;
                }
                bone=tip;
            }
            if(added)ChainCount++;
        }
        void LateUpdate()
        {
            if(!owner||owner.dead)return;var game=StormGame.I;if(game&&game.paused)return;
            elapsed+=Time.deltaTime;float distance=game&&game.cam?(game.cam.transform.position-owner.transform.position).sqrMagnitude:0;
            float interval=owner.isPlayer?0:distance>100*100?.25f:1/30f;
            if(elapsed<interval)return;Apply(elapsed);elapsed=0;
        }
        public void Apply(float dt)
        {
            float blend=dt<=0?1:1-Mathf.Exp(-12*Mathf.Min(dt,.1f));Quaternion yaw=Quaternion.Euler(0,owner.transform.eulerAngles.y,0);
            Vector3 drift=Vector3.ClampMagnitude(-Vector3.ProjectOnPlane(owner.velocity,Vector3.up)*.009f,.08f);
            foreach(var segment in segments)
            {
                segment.bone.localRotation=segment.rest;
                Vector3 wanted=(yaw*Vector3.Slerp(segment.direction,Vector3.down,segment.gravity)+drift).normalized;
                segment.settled=segment.settled.sqrMagnitude<.5f?wanted:Vector3.Slerp(segment.settled,wanted,blend);
                Vector3 down=segment.settled;
                float clearance=owner.transform.position.y+.055f-segment.bone.position.y;
                if(down.y*segment.length<clearance)
                {
                    down.y=Mathf.Clamp(clearance/segment.length,-1,0);Vector3 flat=Vector3.ProjectOnPlane(down,Vector3.up);
                    if(flat.sqrMagnitude<.001f)flat=-owner.transform.forward;
                    down=flat.normalized*Mathf.Sqrt(1-down.y*down.y)+Vector3.up*down.y;
                }
                Vector3 current=segment.tip.position-segment.bone.position;
                if(current.sqrMagnitude>.000001f)segment.bone.rotation=Quaternion.FromToRotation(current,down)*segment.bone.rotation;
            }
        }
    }
}
