using System.Collections.Generic;
using UnityEngine;
using UniGLTF.SpringBoneJobs;
using UniGLTF.SpringBoneJobs.InputPorts;
using VRM;

namespace Stormfall
{
    // Use UniVRM's own parallel solver and collision data, after the procedural pose.
    // Only active nearby springs enter the combined buffer. Changes are combined once
    // per frame, and removed buffers stay alive until the jobs have finished reading.
    [DefaultExecutionOrder(11000)]
    public sealed class CharacterSpringBatch : MonoBehaviour
    {
        sealed class Entry {public Combatant owner;public VRMSpringBone[] springs;public FastSpringBoneBuffer buffer;public bool registered;}
        readonly List<Entry> entries=new List<Entry>();
        readonly List<FastSpringBoneBuffer> retired=new List<FastSpringBoneBuffer>();
        FastSpringBoneBufferCombiner combiner;FastSpringBoneScheduler scheduler;
        public int ActiveModels{get;private set;}
        public static void Register(Combatant owner)
        {
            AnchorToActor(owner);
            if(SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null)return;
            var host=StormGame.I.gameObject;var batch=host.GetComponent<CharacterSpringBatch>();if(!batch)batch=host.AddComponent<CharacterSpringBatch>();
            var buffer=SpringBuffers.Create(owner.visual.gameObject,out var springs);if(buffer==null)return;
            foreach(var spring in springs)spring.m_updateType=VRMSpringBone.SpringBoneUpdateType.Manual;
            batch.entries.Add(new Entry{owner=owner,springs=springs,buffer=buffer});
        }
        public static void AnchorToActor(Combatant owner)
        {
            // World-space tails lag hundreds of metres behind a moving aircraft.
            // Use the actor's travelling frame for both the serial and jobs solvers.
            foreach(var spring in owner.visual.GetComponentsInChildren<VRMSpringBone>(true))
            {spring.m_center=owner.transform;spring.Setup(true);}
        }
        void OnEnable(){combiner=new FastSpringBoneBufferCombiner();scheduler=new FastSpringBoneScheduler(combiner);}
        void LateUpdate()
        {
            long start=FrameCosts.Begin();
            try
            {
                ActiveModels=0;
                for(int i=entries.Count-1;i>=0;i--)
                {
                    var entry=entries[i];bool active=false;
                    if(entry.owner&&entry.owner.gameObject.activeInHierarchy&&entry.owner.visual.gameObject.activeInHierarchy)
                        foreach(var spring in entry.springs)if(spring&&spring.enabled){active=true;break;}
                    if(active!=entry.registered){if(active)entry.buffer.ResetSimulation();combiner.Register(active?entry.buffer:null,active?null:entry.buffer);entry.registered=active;}
                    if(active)ActiveModels++;
                    if(!entry.owner){retired.Add(entry.buffer);entries.RemoveAt(i);}
                }
                scheduler.Schedule(Mathf.Min(Time.deltaTime,.05f)).Complete();
                foreach(var buffer in retired)buffer.Dispose();retired.Clear();
            }
            finally{FrameCosts.End(start,ref FrameCosts.Springs);}
        }
        void OnDisable(){scheduler?.Dispose();scheduler=null;combiner=null;foreach(var entry in entries)entry.registered=false;}
        void OnDestroy(){foreach(var entry in entries)entry.buffer.Dispose();foreach(var buffer in retired)buffer.Dispose();}
    }
}
