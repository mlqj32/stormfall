using System;
using System.Collections.Generic;
using UnityEngine;

namespace Stormfall
{
    // One pose writer for the normalized VRM humanoid. Every pose starts from the
    // imported bind transforms; rotations cannot accumulate across state changes.
    public sealed class FemaleCharacterRig
    {
        readonly Combatant owner;
        readonly AuthoredLocomotion authored;
        public bool UsesAuthoredLocomotion=>authored&&authored.Ready;
        readonly Transform root,hips,chest,lu,ll,lh,ru,rl,rh,lt,lk,lf,rt,rk,rf;
        readonly List<Transform> bones=new List<Transform>();
        readonly List<Quaternion> rest=new List<Quaternion>();
        readonly Dictionary<Transform,Quaternion> restByBone=new Dictionary<Transform,Quaternion>();
        readonly Vector3 hipsPosition;
        readonly List<Transform> fingers=new List<Transform>();
        readonly List<Quaternion> fingerRest=new List<Quaternion>();
        readonly List<float> fingerSide=new List<float>();
        readonly Transform[] armPoseBones;
        readonly Quaternion[] groundArms,equipmentArms;
        float equipmentRecovery;
        readonly Transform[] poseBones;
        readonly Quaternion[] transitionRotations;
        readonly Vector3[] transitionPositions;
        int poseMode=-1;float transitionTime=.18f,forwardWeight=1;
        public bool PoseTransitioning=>transitionTime<.18f;
        float phase,smoothSpeed,crouchWeight,proneWeight,airWeight,turnLean,lastYaw,landingDip,lastVertical,armedWeight;
        Vector2 travel;bool wasGrounded=true;
        public Transform RightHand=>rh;
        public Transform LeftHand=>lh;
        public void DeathPose(float progress,Vector3 direction)
        {
            // DeathMotion already blends from the last live pose and owns time.
            Reset();float fold=Mathf.Sin(Mathf.Clamp01(progress/.65f)*Mathf.PI)*.75f;
            float fall=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.1f,1,progress));
            Rotate(lt,-45*fold);Rotate(rt,-34*fold);Rotate(lk,68*fold+9*fall);Rotate(rk,55*fold+14*fall);
            Rotate(chest,15*Mathf.Sin(progress*Mathf.PI));
            Point(lu,ll,new Vector3(-.4f,-.35f,.10f));Point(ru,rl,new Vector3(.4f,-.35f,.06f));
            Rotate(ll,25+28*fold);Rotate(rl,35+24*fold);Rotate(owner.head,8*fall,0,10*fall);
            Vector3 axis=Vector3.Cross(Vector3.up,direction);if(axis.sqrMagnitude<.01f)axis=Vector3.right;
            root.localRotation=Quaternion.AngleAxis(86*fall,axis.normalized);
            root.localPosition=Vector3.up*(.12f*fall)-direction*.12f*fold;
            hips.localPosition=hipsPosition+Vector3.down*.22f*fold;
            float settle=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.35f,.9f,progress));
            Vector3 along=owner.transform.TransformDirection(direction),side=Vector3.Cross(Vector3.up,along).normalized;
            Vector3 center=(lu.position+ru.position)*.5f;center.y=Mathf.Min(center.y,owner.transform.position.y+.15f);
            SolveArm(lu,ll,lh,Vector3.Lerp(lh.position,center-side*.38f-along*.06f,settle),-side+Vector3.up*.15f);
            SolveArm(ru,rl,rh,Vector3.Lerp(rh.position,center+side*.38f+along*.1f,settle),side+Vector3.up*.15f);
            // Keep the collapsed body's joints above the local floor without baking
            // skinned meshes or enabling expensive rigid bodies on every casualty.
            float lowest=Mathf.Min(JointFloor(owner.head,.11f),JointFloor(hips,.13f),JointFloor(chest,.15f));
            lowest=Mathf.Min(lowest,JointFloor(lh,.06f),JointFloor(rh,.06f),JointFloor(ll,.07f),JointFloor(rl,.07f));
            lowest=Mathf.Min(lowest,JointFloor(lf,.04f),JointFloor(rf,.04f),JointFloor(lk,.08f),JointFloor(rk,.08f));
            // Imported hair and skirts extend beyond the humanoid joints.
            root.position+=Vector3.up*Mathf.Max(0,owner.transform.position.y+.24f-lowest)*fall;
        }
        static float JointFloor(Transform joint,float radius)=>joint.position.y-radius;
        public void DrivingPose(float dt=-1)
        {
            BeginPose(1,dt);ResetBase();hips.localPosition-=Vector3.up*.45f;
            Rotate(lt,-80);Rotate(rt,-80);Rotate(lk,85);Rotate(rk,85);Rotate(lf,-5);Rotate(rf,-5);
            var facing=owner.transform.rotation;Vector3 center=(ru.position+lu.position)*.5f;
            SolveArm(ru,rl,rh,center+facing*new Vector3(.18f,-.18f,.42f),facing*new Vector3(1,-1,0));
            SolveArm(lu,ll,lh,center+facing*new Vector3(-.18f,-.18f,.42f),facing*new Vector3(-1,-1,0));
            FinishPose();
            if(owner.headHitbox)owner.headHitbox.transform.position=owner.Eye;
        }
        public void EquipmentPose(int kind,float progress)
        {
            float reach=Vector3.Distance(ru.position,rl.position)+Vector3.Distance(rl.position,rh.position);
            Vector3 center=(ru.position+lu.position)*.5f;var facing=owner.transform.rotation;
            float cycle=Mathf.Sin(progress*Mathf.PI*12);
            Vector3 right=new Vector3(.08f,-.16f,.31f),left=new Vector3(-.10f,-.18f,.32f);
            if(kind==0){right+=new Vector3(-.07f,cycle*.015f,cycle*.025f);left=new Vector3(-.10f,-.17f,.30f);}
            if(kind==1){right=new Vector3(.05f,-.19f,.22f);left=new Vector3(-.08f,-.21f,.22f);}
            if(kind==2){float pull=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.05f,.28f,progress));float toss=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.32f,.54f,progress));right=Vector3.Lerp(new Vector3(.22f,.02f,.02f),new Vector3(.05f,.04f,.52f),toss);left=new Vector3(.08f-pull*.3f,-.07f,.13f);}
            float scale=reach/.58f;
            SolveArm(ru,rl,rh,center+facing*(right*scale),facing*new Vector3(.8f,-1,-.2f));
            SolveArm(lu,ll,lh,center+facing*(left*scale),facing*new Vector3(-.8f,-1,-.2f));
            rh.rotation=facing*Quaternion.Euler(0,0,-12);lh.rotation=facing*Quaternion.Euler(0,0,70);
            for(int i=0;i<fingers.Count;i++){float side=fingerSide[i];fingers[i].localRotation=fingerRest[i]*Quaternion.Euler(0,0,side*42);}
            // Blend from this frame's clean locomotion pose, never from the
            // recovery overlay. Finish entering before the grenade pull/toss.
            BlendFrom(groundArms,Mathf.SmoothStep(0,1,Mathf.Clamp01(progress/.10f)));
            SaveArms(equipmentArms);equipmentRecovery=1;
        }

        public FemaleCharacterRig(Combatant actor,Animator animator)
        {
            owner=actor;root=actor.visual;
            KokomiGarmentMotion.Attach(actor);
            KeqingGarmentMotion.Attach(actor);
            CharacterGarmentMotion.Attach(actor);
            if(!animator||!animator.avatar||!animator.avatar.isValid||!animator.avatar.isHuman)
                throw new InvalidOperationException("Female model requires a valid Humanoid Avatar: "+root.name);
            hips=Bone(animator,HumanBodyBones.Hips);chest=Bone(animator,HumanBodyBones.Chest);
            lu=Bone(animator,HumanBodyBones.LeftUpperArm);ll=Bone(animator,HumanBodyBones.LeftLowerArm);lh=Bone(animator,HumanBodyBones.LeftHand);
            ru=Bone(animator,HumanBodyBones.RightUpperArm);rl=Bone(animator,HumanBodyBones.RightLowerArm);rh=Bone(animator,HumanBodyBones.RightHand);
            lt=Bone(animator,HumanBodyBones.LeftUpperLeg);lk=Bone(animator,HumanBodyBones.LeftLowerLeg);lf=Bone(animator,HumanBodyBones.LeftFoot);
            rt=Bone(animator,HumanBodyBones.RightUpperLeg);rk=Bone(animator,HumanBodyBones.RightLowerLeg);rf=Bone(animator,HumanBodyBones.RightFoot);
            owner.head=Bone(animator,HumanBodyBones.Head);owner.leftArm=lu;owner.rightArm=ru;owner.leftLeg=lt;owner.rightLeg=rt;
            hipsPosition=hips.localPosition;
            for(int i=(int)HumanBodyBones.LeftThumbProximal;i<=(int)HumanBodyBones.RightLittleDistal;i++)
            {var b=animator.GetBoneTransform((HumanBodyBones)i);if(b){fingers.Add(b);fingerRest.Add(b.localRotation);fingerSide.Add(i<=(int)HumanBodyBones.LeftLittleDistal?1:-1);}}
            armPoseBones=new Transform[6+fingers.Count];
            armPoseBones[0]=lu;armPoseBones[1]=ll;armPoseBones[2]=lh;
            armPoseBones[3]=ru;armPoseBones[4]=rl;armPoseBones[5]=rh;
            for(int i=0;i<fingers.Count;i++)armPoseBones[i+6]=fingers[i];
            groundArms=new Quaternion[armPoseBones.Length];equipmentArms=new Quaternion[armPoseBones.Length];SaveArms(groundArms);
            var allPoseBones=new List<Transform>{root};
            for(int i=0;i<(int)HumanBodyBones.LastBone;i++)
            {var b=animator.GetBoneTransform((HumanBodyBones)i);if(b&&!allPoseBones.Contains(b))allPoseBones.Add(b);}
            poseBones=allPoseBones.ToArray();transitionRotations=new Quaternion[poseBones.Length];transitionPositions=new Vector3[poseBones.Length];
            // Evaluate authored base locomotion manually within the existing pose budget.
            // Action poses and IK remain layered afterward; spring bones run last.
            animator.enabled=false;
            authored=root.gameObject.AddComponent<AuthoredLocomotion>();authored.Initialize(animator);
        }
        Transform Bone(Animator a,HumanBodyBones id)
        {
            var b=a.GetBoneTransform(id);if(!b)throw new InvalidOperationException("Missing female rig bone: "+id);
            bones.Add(b);rest.Add(b.localRotation);restByBone[b]=b.localRotation;return b;
        }
        void Reset()
        {equipmentRecovery=0;poseMode=-1;transitionTime=.18f;ResetBase();}
        void BeginPose(int mode,float dt)
        {
            if(dt<0)dt=Time.deltaTime;
            if(mode!=poseMode)
            {
                for(int i=0;i<poseBones.Length;i++)
                {transitionRotations[i]=poseBones[i].localRotation;transitionPositions[i]=poseBones[i].localPosition;}
                transitionTime=poseMode<0?.18f:0;poseMode=mode;equipmentRecovery=0;
            }
            transitionTime=dt<=0?.18f:Mathf.Min(.18f,transitionTime+dt);
        }
        void FinishPose()
        {
            if(transitionTime>=.18f)return;
            float weight=Mathf.SmoothStep(0,1,transitionTime/.18f);
            for(int i=0;i<poseBones.Length;i++)
            {
                poseBones[i].localRotation=Quaternion.Slerp(transitionRotations[i],poseBones[i].localRotation,weight);
                poseBones[i].localPosition=Vector3.Lerp(transitionPositions[i],poseBones[i].localPosition,weight);
            }
        }
        void ResetBase()
        {
            if(authored)authored.ResetPose();
            root.localRotation=Quaternion.identity;root.localPosition=Vector3.zero;hips.localPosition=hipsPosition;
            for(int i=0;i<bones.Count;i++)bones[i].localRotation=rest[i];
            for(int i=0;i<fingers.Count;i++)fingers[i].localRotation=fingerRest[i];
        }
        void Rotate(Transform bone,float x,float y=0,float z=0)
        {if(restByBone.TryGetValue(bone,out var bind))bone.localRotation=bind*Quaternion.Euler(x,y,z);}
        void BlendRotate(Transform bone,float weight,float x,float y=0,float z=0)
        {var previous=bone.localRotation;Rotate(bone,x,y,z);bone.localRotation=Quaternion.Slerp(previous,bone.localRotation,weight);}
        void Point(Transform bone,Transform child,Vector3 direction)
        {
            Vector3 current=child.position-bone.position;
            bone.rotation=Quaternion.FromToRotation(current,root.TransformDirection(direction))*bone.rotation;
        }
        void Relax(float swing=0)
        {
            Point(lu,ll,new Vector3(-.14f,-.46f,.04f+swing));Point(ru,rl,new Vector3(.14f,-.46f,.04f-swing));
            Point(ll,lh,new Vector3(-.03f,-.28f,.08f+swing));Point(rl,rh,new Vector3(.03f,-.28f,.08f-swing));
        }
        public void Ground(float speed,float dt)
        {
            BeginPose(0,dt);ResetBase();var p=owner as PlayerAgent;
            float blend=dt<=0?1:1-Mathf.Exp(-10*dt);smoothSpeed=Mathf.Lerp(smoothSpeed,Mathf.Max(0,speed),blend);
            crouchWeight=Mathf.Lerp(crouchWeight,(p&&p.crouching||owner is BotAgent&&owner.motor.height<1.3f)?1:0,blend);
            proneWeight=Mathf.Lerp(proneWeight,p&&p.prone?1:0,blend);
            Vector3 local=owner.transform.InverseTransformDirection(owner.velocity);Vector2 wanted=new Vector2(local.x,local.z);
            if(wanted.sqrMagnitude<.01f&&speed>.1f)wanted=Vector2.up*speed;
            travel=Vector2.Lerp(travel,Vector2.ClampMagnitude(wanted/5.5f,1),blend);
            bool grounded=!owner.motor||!owner.motor.enabled||owner.motor.isGrounded;
            airWeight=Mathf.Lerp(airWeight,!grounded&&Mathf.Abs(owner.velocity.y)>.8f?1:0,blend);
            if(grounded&&!wasGrounded)landingDip=Mathf.Clamp(-lastVertical*.009f,0,.09f);
            wasGrounded=grounded;lastVertical=owner.velocity.y;landingDip=Mathf.Lerp(landingDip,0,blend*.65f);
            float yaw=owner.transform.eulerAngles.y,turn=dt>0?Mathf.Clamp(Mathf.DeltaAngle(lastYaw,yaw)/dt*.018f,-6,6):0;lastYaw=yaw;turnLean=Mathf.Lerp(turnLean,turn,blend);
            phase+=Mathf.Max(0,speed)*dt*Mathf.Lerp(2.2f,2.8f,crouchWeight);
            float moving=Mathf.Clamp01(smoothSpeed/5.5f),cycle=Mathf.Sin(phase),run=Mathf.InverseLerp(5.5f,8.6f,smoothSpeed);
            float stride=cycle*moving*Mathf.Lerp(30+run*9,14,crouchWeight),forward=travel.y,side=travel.x;
            Rotate(lt,Mathf.Lerp(-stride*forward-crouchWeight*58,-25,airWeight),0,-stride*side*.65f);
            Rotate(rt,Mathf.Lerp(stride*forward-crouchWeight*58,-12,airWeight),0,stride*side*.65f);
            float leftKnee=Mathf.Lerp(5+Mathf.Max(0,-cycle)*moving*(48+run*14)+crouchWeight*95,50,airWeight);
            float rightKnee=Mathf.Lerp(5+Mathf.Max(0,cycle)*moving*(48+run*14)+crouchWeight*95,35,airWeight);
            Rotate(lk,leftKnee);Rotate(rk,rightKnee);Rotate(lf,-leftKnee*.45f);Rotate(rf,-rightKnee*.45f);
            float breathe=Mathf.Sin(Time.time*1.7f+owner.GetInstanceID())*.004f*(1-moving);
            hips.localPosition+=Vector3.down*(crouchWeight*.55f+landingDip)+Vector3.up*breathe;
            Rotate(hips,0,cycle*moving*3,-cycle*moving*1.5f);
            Rotate(chest,crouchWeight*12+run*5, -cycle*moving*2,turnLean*.35f);
            root.localRotation=Quaternion.Euler(run*3,0,-turnLean*moving);root.localPosition=Vector3.up*(Mathf.Abs(cycle)*.018f*moving);
            if(proneWeight>.001f)
            {
                root.localRotation=Quaternion.Slerp(root.localRotation,Quaternion.Euler(85,0,0),proneWeight);
                root.localPosition=Vector3.Lerp(root.localPosition,Vector3.up*.12f-Vector3.forward*(hipsPosition.y*root.localScale.y),proneWeight);
                Rotate(owner.head,(-85+(p?Mathf.Clamp(p.pitch,-20,25):0))*proneWeight);
                float crawl=Mathf.Sin(phase*1.4f)*Mathf.Clamp01(speed/1.25f);
                hips.localPosition=Vector3.Lerp(hips.localPosition,hipsPosition,proneWeight);
                BlendRotate(lt,proneWeight,crawl*7,0,8);BlendRotate(rt,proneWeight,-crawl*7,0,-8);
                BlendRotate(lk,proneWeight,8+Mathf.Max(0,crawl)*12);BlendRotate(rk,proneWeight,8+Mathf.Max(0,-crawl)*12);
                BlendRotate(lf,proneWeight,0);BlendRotate(rf,proneWeight,0);
            }
            bool armed=p?p.HasWeapon:owner is BotAgent b&&b.HasWeapon;
            armedWeight=Mathf.Lerp(armedWeight,armed?1:0,blend);
            Relax(cycle*moving*(.14f+run*.06f));
            float forwardBlend=wanted.sqrMagnitude>.01f?Mathf.Abs(wanted.y)/wanted.magnitude:1;
            forwardWeight=Mathf.Lerp(forwardWeight,forwardBlend,blend);
            if(authored)authored.Blend(smoothSpeed,wanted.y,(1-crouchWeight)*(1-proneWeight)*(1-airWeight)*forwardWeight,dt);
            if(armedWeight>.001f){SaveArms(groundArms);HoldWeapon(p);BlendFrom(groundArms,armedWeight);}
            if(proneWeight<.05f&&grounded&&owner.motor&&owner.motor.enabled&&airWeight<.1f&&(owner.isPlayer||!StormGame.I||!StormGame.I.cam||(owner.transform.position-StormGame.I.cam.transform.position).sqrMagnitude<70*70))
            {GroundFoot(lt,lk,lf,Mathf.Clamp01(1-Mathf.Max(0,-cycle)*moving));GroundFoot(rt,rk,rf,Mathf.Clamp01(1-Mathf.Max(0,cycle)*moving));}
            FinishPose();SaveArms(groundArms);
            equipmentRecovery=dt<=0?0:Mathf.MoveTowards(equipmentRecovery,0,dt/.16f);
            if(equipmentRecovery>0)
                for(int i=0;i<armPoseBones.Length;i++)armPoseBones[i].localRotation=Quaternion.Slerp(groundArms[i],equipmentArms[i],Mathf.SmoothStep(0,1,equipmentRecovery));
            if(owner.headHitbox)owner.headHitbox.transform.position=owner.Eye;
        }
        void SaveArms(Quaternion[] pose)
        {for(int i=0;i<armPoseBones.Length;i++)pose[i]=armPoseBones[i].localRotation;}
        void BlendFrom(Quaternion[] pose,float weight)
        {for(int i=0;i<armPoseBones.Length;i++)armPoseBones[i].localRotation=Quaternion.Slerp(pose[i],armPoseBones[i].localRotation,weight);}
        void GroundFoot(Transform thigh,Transform knee,Transform foot,float weight)
        {
            if(crouchWeight>.1f)
            {
                // Lowering the hips can put the old ankle probe under the floor.
                // Probe from the controller instead and solve a genuinely bent leg.
                float side=Vector3.Dot(thigh.position-owner.transform.position,owner.transform.right)>0?1:-1;
                Vector3 probe=owner.transform.position+owner.transform.right*(side*.14f)+owner.transform.forward*.08f+Vector3.up*.8f;
                if(Physics.Raycast(probe,Vector3.down,out var ground,1.4f,~0,QueryTriggerInteraction.Ignore)&&!ground.collider.GetComponentInParent<Combatant>())
                {SolveArm(thigh,knee,foot,ground.point+Vector3.up*.055f,owner.transform.forward);return;}
            }
            Vector3 ankle=foot.position;
            if(!Physics.Raycast(ankle+Vector3.up*.3f,Vector3.down,out var hit,.6f,~0,QueryTriggerInteraction.Ignore)||hit.collider.GetComponentInParent<Combatant>())return;
            float correction=Mathf.Clamp(hit.point.y+.055f-ankle.y,-.16f,.18f)*weight;
            SolveArm(thigh,knee,foot,ankle+Vector3.up*correction,owner.transform.forward);
            Quaternion slope=Quaternion.FromToRotation(owner.transform.up,hit.normal);
            foot.rotation=Quaternion.Slerp(foot.rotation,slope*foot.rotation,weight*.7f);
        }
        void HoldWeapon(PlayerAgent p)
        {
            float pitch=p?Mathf.Clamp(p.pitch,-50,55):0;
            if(owner is BotAgent b&&b.target)
            {Vector3 aim=b.target.Eye-owner.Eye;pitch=-Mathf.Atan2(aim.y,new Vector2(aim.x,aim.z).magnitude)*Mathf.Rad2Deg;}
            var gun=owner.gun;gun.rotation=owner.transform.rotation*Quaternion.Euler(pitch,0,0);
            float reach=Mathf.Min(Vector3.Distance(lu.position,ll.position)+Vector3.Distance(ll.position,lh.position),Vector3.Distance(ru.position,rl.position)+Vector3.Distance(rl.position,rh.position));
            float shoulderWidth=Vector3.Distance(lu.position,ru.position);
            gun.localScale=Vector3.one*(reach/.68f/root.lossyScale.x);
            gun.position=(lu.position+ru.position)*.5f+owner.transform.right*(shoulderWidth*.05f)-owner.transform.up*(reach*.12f)+gun.rotation*new Vector3(0,-reach*.2f,reach*.12f);
            Vector3 rightGrip=gun.TransformPoint(new Vector3(0,-.17f,-.11f));
            Vector3 leftGrip=gun.TransformPoint(new Vector3(0,-.09f,.34f));
            if(p&&p.reloadRemaining>0)leftGrip=Vector3.Lerp(leftGrip,gun.TransformPoint(new Vector3(0,-.33f,.1f)),Mathf.Sin(p.ReloadFraction*Mathf.PI));
            SolveArm(ru,rl,rh,rightGrip,root.TransformDirection(new Vector3(.7f,-1,-.1f)));
            SolveArm(lu,ll,lh,leftGrip,root.TransformDirection(new Vector3(-.7f,-1,-.1f)));
            // VRM normalized wrist axes match the model root; palms face the grips.
            rh.rotation=gun.rotation*Quaternion.Euler(0,0,-80);lh.rotation=gun.rotation*Quaternion.Euler(0,0,80);
            for(int i=0;i<fingers.Count;i++)
            {float side=fingerSide[i];fingers[i].localRotation=fingerRest[i]*Quaternion.Euler(0,0,side*45);}
        }
        static void SolveArm(Transform upper,Transform lower,Transform hand,Vector3 target,Vector3 pole)
        {
            Vector3 shoulder=upper.position;float a=Vector3.Distance(shoulder,lower.position),b=Vector3.Distance(lower.position,hand.position);
            Vector3 direction=target-shoulder;float d=Mathf.Clamp(direction.magnitude,Mathf.Abs(a-b)+.001f,a+b-.001f);direction.Normalize();
            Vector3 bend=Vector3.ProjectOnPlane(pole,direction).normalized;
            float along=(a*a-b*b+d*d)/(2*d);float height=Mathf.Sqrt(Mathf.Max(0,a*a-along*along));
            Vector3 elbow=shoulder+direction*along+bend*height;
            upper.rotation=Quaternion.FromToRotation(lower.position-shoulder,elbow-shoulder)*upper.rotation;
            lower.rotation=Quaternion.FromToRotation(hand.position-lower.position,target-lower.position)*lower.rotation;
        }
        public void Airborne(DeploymentStage state,float dt=-1)
        {
            BeginPose(10+(int)state,dt);ResetBase();
            if(state==DeploymentStage.Landed){Relax();FinishPose();return;}
            if(state==DeploymentStage.Aboard)
            {Rotate(lt,-85);Rotate(rt,-85);Rotate(lk,85);Rotate(rk,85);hips.localPosition+=Vector3.down*.08f;Relax();FinishPose();return;}
            if(state==DeploymentStage.Freefall)
            {
                root.localRotation=Quaternion.Euler(65,0,0);
                Point(lu,ll,new Vector3(-.4f,-.06f,.1f));Point(ru,rl,new Vector3(.4f,-.06f,.1f));
                Point(ll,lh,new Vector3(-.12f,.1f,.27f));Point(rl,rh,new Vector3(.12f,.1f,.27f));
                Rotate(lt,8,0,8);Rotate(rt,8,0,-8);Rotate(lk,35);Rotate(rk,35);
            }
            else
            {
                Point(lu,ll,new Vector3(-.25f,.30f,.08f));Point(ru,rl,new Vector3(.25f,.30f,.08f));
                Point(ll,lh,new Vector3(-.03f,.3f,.12f));Point(rl,rh,new Vector3(.03f,.3f,.12f));
                Rotate(lt,-12);Rotate(rt,-12);Rotate(lk,20);Rotate(rk,20);
            }
            FinishPose();
        }
        public void Swim(float time,float dt=-1)
        {
            BeginPose(2,dt);ResetBase();root.localRotation=Quaternion.Euler(75,0,0);root.localPosition=Vector3.up*.55f;
            float stroke=Mathf.Sin(time*4.8f),kick=Mathf.Sin(time*7);
            Point(lu,ll,new Vector3(-.22f,stroke*.4f,.3f));Point(ru,rl,new Vector3(.22f,-stroke*.4f,.3f));
            Point(ll,lh,new Vector3(-.12f,.12f,.28f));Point(rl,rh,new Vector3(.12f,.12f,.28f));
            Rotate(lt,kick*17);Rotate(rt,-kick*17);Rotate(lk,12+Mathf.Max(0,kick)*20);Rotate(rk,12+Mathf.Max(0,-kick)*20);
            FinishPose();
        }
        public void Punch(bool left,float amount)
        {
            float side=left?-1:1;var upper=left?lu:ru;var lower=left?ll:rl;var hand=left?lh:rh;
            var upperBase=upper.localRotation;var lowerBase=lower.localRotation;
            Vector3 target=upper.position+root.TransformDirection(new Vector3(-side*.05f,-.03f,Mathf.Lerp(.17f,.43f,amount)));
            SolveArm(upper,lower,hand,target,root.TransformDirection(new Vector3(side,-1,0)));
            float weight=Mathf.SmoothStep(0,1,Mathf.Clamp01(amount/.35f));
            upper.localRotation=Quaternion.Slerp(upperBase,upper.localRotation,weight);
            lower.localRotation=Quaternion.Slerp(lowerBase,lower.localRotation,weight);
        }
    }
}
