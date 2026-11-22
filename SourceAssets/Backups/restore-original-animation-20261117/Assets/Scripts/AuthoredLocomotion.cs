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
        public float FootPhase=>phase;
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
            var source=new[]{library.idle,library.walk?library.walk:library.run,library.jog?library.jog:library.run,library.run,library.crouchIdle?library.crouchIdle:library.idle,library.crouchWalk?library.crouchWalk:library.walk?library.walk:library.run};
            mixer=AnimationMixerPlayable.Create(graph,source.Length);clips=new AnimationClipPlayable[source.Length];
            for(int i=0;i<source.Length;i++){clips[i]=AnimationClipPlayable.Create(graph,source[i]);clips[i].SetApplyFootIK(false);clips[i].SetApplyPlayableIK(false);graph.Connect(clips[i],0,mixer,i);}
            var output=AnimationPlayableOutput.Create(graph,"Humanoid pose",animator);output.SetSourcePlayable(mixer);graph.Play();
        }
        public void ResetPose()
        {
            if(!Ready)return;
            for(int i=0;i<bones.Count;i++){bones[i].localRotation=restRotation[i];bones[i].localPosition=restPosition[i];}
        }
        public void Blend(float speed,float forward,float weight,float dt,float crouch=0)
        {
            if(!Ready)return;dt=Mathf.Max(0,dt);idleTime+=dt;
            float moving=Mathf.SmoothStep(0,1,Mathf.Clamp01(speed/1.1f));
            float jog=Mathf.SmoothStep(0,1,Mathf.InverseLerp(2,5.5f,speed));
            float sprint=Mathf.SmoothStep(0,1,Mathf.InverseLerp(5.5f,8.6f,speed));
            // All gaits share a foot phase; cycle rate follows travelled distance.
            float frequency=speed/Mathf.Lerp(2.1f,4.1f,Mathf.Clamp01(speed/8.6f));
            phase=Mathf.Repeat(phase+dt*frequency*(forward<-.1f?-1:1),1);
            if(weight<.001f)return;
            for(int i=0;i<bones.Count;i++){fallbackRotation[i]=bones[i].localRotation;fallbackPosition[i]=bones[i].localPosition;}
            var position=transform.localPosition;var rotation=transform.localRotation;var scale=transform.localScale;
            crouch=library.crouchIdle&&library.crouchWalk?Mathf.Clamp01(crouch):0;
            mixer.SetInputWeight(0,(1-moving)*(1-crouch));mixer.SetInputWeight(1,moving*(1-jog)*(1-crouch));
            mixer.SetInputWeight(2,moving*jog*(1-sprint)*(1-crouch));mixer.SetInputWeight(3,moving*jog*sprint*(1-crouch));
            mixer.SetInputWeight(4,(1-moving)*crouch);mixer.SetInputWeight(5,moving*crouch);
            for(int i=0;i<clips.Length;i++){float length=clips[i].GetAnimationClip().length;clips[i].SetTime(i==0||i==4?idleTime%length:phase*length);}
            graph.Evaluate(0);
            for(int i=0;i<bones.Count;i++){bones[i].localRotation=Quaternion.Slerp(fallbackRotation[i],bones[i].localRotation,weight);bones[i].localPosition=Vector3.Lerp(fallbackPosition[i],bones[i].localPosition,weight);}
            transform.localPosition=position;transform.localRotation=rotation;transform.localScale=scale;
        }
        void OnDestroy(){if(graph.IsValid())graph.Destroy();}
    }
}
