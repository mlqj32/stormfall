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
        sealed class Entry {public Combatant owner;public VRMSpringBone[] springs;public FastSpringBoneBuffer buffer;public bool registered;public float distance;public bool selected;}
        readonly List<Entry> entries=new List<Entry>();
        readonly List<FastSpringBoneBuffer> retired=new List<FastSpringBoneBuffer>();
        readonly List<Entry> visible=new List<Entry>();readonly Plane[] planes=new Plane[6];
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
            var luowei=LuoWeiHairMotion.Attach(owner);
            // World-space tails lag hundreds of metres behind a moving aircraft.
            // Use the actor's travelling frame for both the serial and jobs solvers.
            foreach(var spring in owner.visual.GetComponentsInChildren<VRMSpringBone>(true))
            {spring.m_center=luowei?luowei.Center:owner.transform;spring.Setup(true);}
        }
        void OnEnable(){combiner=new FastSpringBoneBufferCombiner();scheduler=new FastSpringBoneScheduler(combiner);}
        void LateUpdate()
        {
            long start=FrameCosts.Begin();
            try
            {
                ActiveModels=0;
#if (UNITY_WEBGL && !UNITY_EDITOR) || STORM_COMPARE_WEB
                // Web jobs execute on the browser's main thread. Updating all 100
                // wigs in the cabin consumed more than an entire 60 FPS frame.
                var game=StormGame.I;visible.Clear();
                if(game&&game.cam)GeometryUtility.CalculateFrustumPlanes(game.cam,planes);
                foreach(var candidate in entries)
                {
                    candidate.selected=false;if(!candidate.owner||!candidate.owner.gameObject.activeInHierarchy)continue;
                    candidate.distance=game&&game.cam?(candidate.owner.transform.position-game.cam.transform.position).sqrMagnitude:0;
                    if(candidate.owner.isPlayer){candidate.selected=true;continue;}
                    if(candidate.distance>24*24||game&&game.cam&&!GeometryUtility.TestPlanesAABB(planes,new Bounds(candidate.owner.transform.position+Vector3.up, new Vector3(2,3,2))))continue;
                    visible.Add(candidate);
                }
                visible.Sort((a,b)=>a.distance.CompareTo(b.distance));
                for(int index=0;index<Mathf.Min(6,visible.Count);index++)visible[index].selected=true;
#endif
                for(int i=entries.Count-1;i>=0;i--)
                {
                    var entry=entries[i];bool active=false;
                    if(entry.owner&&entry.owner.gameObject.activeInHierarchy&&entry.owner.visual.gameObject.activeInHierarchy)
                        foreach(var spring in entry.springs)if(spring&&spring.enabled){active=true;break;}
                    #if (UNITY_WEBGL && !UNITY_EDITOR) || STORM_COMPARE_WEB
                    active=active&&entry.selected;
#endif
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
