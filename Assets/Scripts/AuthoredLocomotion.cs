using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Stormfall
{
    // Manual evaluation follows the existing character pose budget. The motor owns
    // translation; authored humanoid movement is blended before weapon/ground IK.
    public sealed class AuthoredLocomotion : MonoBehaviour
    {
        readonly List<Transform> bones=new List<Transform>();
        Quaternion[] restRotation,fallbackRotation;Vector3[] restPosition,fallbackPosition;
        PlayableGraph graph;AnimationMixerPlayable mixer;AnimationClipPlayable[] clips;
        LocomotionClipSet library;float phase,idleTime;
        public bool Ready=>graph.IsValid();
        public void Initialize(Animator animator)
        {
            library=Resources.Load<LocomotionClipSet>("Stormfall/Locomotion");
            if(!library||!library.idle||!library.run||!animator||!animator.isHuman)return;
            for(int i=0;i<(int)HumanBodyBones.LastBone;i++){var bone=animator.GetBoneTransform((HumanBodyBones)i);if(bone&&!bones.Contains(bone))bones.Add(bone);}
            restRotation=new Quaternion[bones.Count];fallbackRotation=new Quaternion[bones.Count];restPosition=new Vector3[bones.Count];fallbackPosition=new Vector3[bones.Count];
            for(int i=0;i<bones.Count;i++){restRotation[i]=bones[i].localRotation;restPosition[i]=bones[i].localPosition;}
            // A disabled Animator does not consume a playable output, even when
            // graph.Evaluate is called. Manual graph time prevents automatic pose writes.
            animator.enabled=true;animator.applyRootMotion=false;animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            graph=PlayableGraph.Create("Stormfall authored locomotion");graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            mixer=AnimationMixerPlayable.Create(graph,2);clips=new AnimationClipPlayable[2];var source=new[]{library.idle,library.run};
            for(int i=0;i<2;i++){clips[i]=AnimationClipPlayable.Create(graph,source[i]);clips[i].SetApplyFootIK(false);clips[i].SetApplyPlayableIK(false);graph.Connect(clips[i],0,mixer,i);}
            var output=AnimationPlayableOutput.Create(graph,"Humanoid pose",animator);output.SetSourcePlayable(mixer);graph.Play();
        }
        public void ResetPose()
        {
            if(!Ready)return;
            for(int i=0;i<bones.Count;i++){bones[i].localRotation=restRotation[i];bones[i].localPosition=restPosition[i];}
        }
        public void Blend(float speed,float forward,float weight,float dt)
        {
            if(!Ready)return;dt=Mathf.Max(0,dt);idleTime+=dt;
            float moving=Mathf.SmoothStep(0,1,Mathf.Clamp01(speed/1.1f));
            // Small walking-only cadence increase; fade it out toward full sprint.
            float walkPlayback=Mathf.Lerp(1.08f,1f,Mathf.InverseLerp(PlayerAgent.WalkSpeed,8.6f,speed));
            float frequency=Mathf.Clamp(speed/8.6f*1.3125f,.15f,1.35f)*walkPlayback/library.run.length;
            phase=Mathf.Repeat(phase+dt*frequency*(forward<-.1f?-1:1),1);
            if(weight<.001f)return;
            for(int i=0;i<bones.Count;i++){fallbackRotation[i]=bones[i].localRotation;fallbackPosition[i]=bones[i].localPosition;}
            var position=transform.localPosition;var rotation=transform.localRotation;var scale=transform.localScale;
            mixer.SetInputWeight(0,1-moving);mixer.SetInputWeight(1,moving);
            clips[0].SetTime(idleTime%library.idle.length);clips[1].SetTime(phase*library.run.length);graph.Evaluate(0);
            for(int i=0;i<bones.Count;i++){bones[i].localRotation=Quaternion.Slerp(fallbackRotation[i],bones[i].localRotation,weight);bones[i].localPosition=Vector3.Lerp(fallbackPosition[i],bones[i].localPosition,weight);}
            transform.localPosition=position;transform.localRotation=rotation;transform.localScale=scale;
        }
        void OnDestroy(){if(graph.IsValid())graph.Destroy();}
    }
}
