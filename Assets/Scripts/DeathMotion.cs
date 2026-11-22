using UnityEngine;

namespace Stormfall
{
    // Procedural transition from the last live pose; these model packages ship no death clips.
    public sealed class DeathMotion : MonoBehaviour
    {
        Combatant actor;Transform root;Transform[] joints;Quaternion[] rotations;Vector3[] positions;
        Quaternion rootRotation;Vector3 rootPosition,direction;float age;
        public float Progress=>Mathf.Clamp01(age/1.05f);
        public void Begin(Combatant owner,Combatant attacker)
        {
            actor=owner;root=owner.visual;if(!root){enabled=false;return;}
            rootRotation=root.localRotation;rootPosition=root.localPosition;
            joints=root.GetComponentsInChildren<Transform>();rotations=new Quaternion[joints.Length];positions=new Vector3[joints.Length];
            for(int i=0;i<joints.Length;i++){rotations[i]=joints[i].localRotation;positions[i]=joints[i].localPosition;}
            direction=attacker?owner.transform.InverseTransformDirection(owner.transform.position-attacker.transform.position):Vector3.back;
            direction.y=0;if(direction.sqrMagnitude<.01f)direction=Vector3.back;direction.Normalize();
            // Stop held weapon, treatment and locomotion visuals writing over the fallen pose.
            if(owner is PlayerAgent player){player.CancelSprint();player.HideHeldWeapons();player.RevealDeathBody();}
            if(owner.gun)owner.gun.gameObject.SetActive(false);
        }
        public void Sample(float elapsed)
        {
            if(!root||!actor)return;age=elapsed;float p=Progress;
            actor.CharacterRig?.DeathPose(p,direction);
            if(actor.CharacterRig==null){root.localRotation=Quaternion.AngleAxis(Mathf.SmoothStep(0,86,p),Vector3.Cross(Vector3.up,direction));root.localPosition=Vector3.up*.12f;}
            float blend=Mathf.SmoothStep(0,1,Mathf.Clamp01(p/.24f));
            for(int i=0;i<joints.Length;i++)if(joints[i]&&joints[i]!=root)
            {joints[i].localRotation=Quaternion.Slerp(rotations[i],joints[i].localRotation,blend);joints[i].localPosition=Vector3.Lerp(positions[i],joints[i].localPosition,blend);}
            root.localRotation=Quaternion.Slerp(rootRotation,root.localRotation,blend);root.localPosition=Vector3.Lerp(rootPosition,root.localPosition,blend);
        }
        void LateUpdate(){var g=StormGame.I;if(!g||g.paused)return;Sample(age+Time.deltaTime);if(age>1.2f)enabled=false;}
    }
}
