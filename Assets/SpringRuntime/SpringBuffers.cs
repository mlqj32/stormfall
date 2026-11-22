using UnityEngine;
using UniGLTF.SpringBoneJobs.InputPorts;
using System.Collections.Generic;
using UniGLTF.SpringBoneJobs.Blittables;
using VRM;

namespace Stormfall
{
    public static class SpringBuffers
    {
        public static FastSpringBoneBuffer Create(GameObject root,out VRMSpringBone[] accelerated)
        {
            var output=new List<FastSpringBoneSpring>();var converted=new List<VRMSpringBone>();var used=new HashSet<Transform>();
            var sources=root.GetComponentsInChildren<VRMSpringBone>();var ownership=new HashSet<Transform>();
            // An overlapping authoring graph cannot mix parallel and serial writers.
            // Validate all components before converting any of them.
            foreach(var source in sources)foreach(var start in source.RootBones)if(start)
            {
                var pending=new Stack<Transform>();pending.Push(start);
                while(pending.Count>0){var node=pending.Pop();if(!ownership.Add(node)){accelerated=new VRMSpringBone[0];return null;}foreach(Transform child in node)pending.Push(child);}
            }
            foreach(var source in sources)
            {
                // The jobs solver expects one linear chain per spring. Keep branched
                // components on the original solver rather than joining unrelated roots.
                bool linear=source.RootBones.Count>0;var seen=new HashSet<Transform>();
                foreach(var start in source.RootBones)for(var node=start;node;node=node.childCount==1?node.GetChild(0):null)
                    if(node.childCount>1||used.Contains(node)||!seen.Add(node))linear=false;
                if(!linear)continue;
                var colliders=new List<FastSpringBoneCollider>();
                if(source.ColliderGroups!=null)foreach(var group in source.ColliderGroups)if(group)
                    foreach(var c in group.Colliders)if(c!=null)colliders.Add(new FastSpringBoneCollider{Transform=group.transform,Collider=new BlittableCollider(offset:c.Offset,radius:c.Radius,colliderType:BlittableColliderType.Sphere)});
                foreach(var start in source.RootBones)
                {
                    if(!start)continue;var joints=new List<FastSpringBoneJoint>();var node=start;
                    while(true)
                    {
                        used.Add(node);joints.Add(Joint(source,node));
                        if(node.childCount==0)
                        {
                            // VRM 0.x also simulates the leaf with a virtual 7 cm tail;
                            // VRM 1.x's job input needs that tail as an explicit transform.
                            var tail=new GameObject("Spring simulation tail").transform;tail.SetParent(node,false);
                            Vector3 direction=(node.position-node.parent.position).normalized;
                            var scale=node.lossyScale;float uniform=Mathf.Max(Mathf.Abs(scale.x),Mathf.Max(Mathf.Abs(scale.y),Mathf.Abs(scale.z)));
                            tail.position=node.position+direction*.07f*uniform;
                            joints.Add(Joint(source,tail));break;
                        }
                        node=node.GetChild(0);
                    }
                    output.Add(new FastSpringBoneSpring{center=source.m_center,joints=joints.ToArray(),colliders=colliders.ToArray()});
                }
                converted.Add(source);
            }
            accelerated=converted.ToArray();return output.Count==0?null:new FastSpringBoneBuffer(root.transform,output.ToArray());
        }
        static FastSpringBoneJoint Joint(VRMSpringBone source,Transform node)=>new FastSpringBoneJoint
        {
            Transform=node,DefaultLocalRotation=node.localRotation,
            Joint=new BlittableJointMutable(radius:source.m_hitRadius,dragForce:source.m_dragForce,gravityDir:source.m_gravityDir,gravityPower:source.m_gravityPower,stiffnessForce:source.m_stiffnessForce)
        };
    }
}
