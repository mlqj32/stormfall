using System.Collections.Generic;
using UnityEngine;

namespace Stormfall
{
    // Projected size includes scope magnification. Preserve rig, textures and hitboxes.
    public sealed class CharacterRenderDetail : MonoBehaviour
    {
        sealed class Part {public SkinnedMeshRenderer renderer;public Mesh full,medium,far;public Material[] original,simple;public float[] expressions;public bool hair;}
        readonly List<Part> parts=new List<Part>();
        Combatant owner;int level;int readyFrame;bool appliedHair=true;
        readonly List<Behaviour> expressions=new List<Behaviour>();
        readonly List<bool> expressionEnabled=new List<bool>();
        public int Level=>level;
        public void Initialize(Combatant actor)
        {
            owner=actor;
            readyFrame=Time.frameCount+2;
            foreach(var b in actor.visual.GetComponentsInChildren<Behaviour>(true))
                if(b.GetType().Name=="VRMBlendShapeProxy"||b.GetType().Name=="VRMLookAtBlendShapeApplyer"||b.GetType().Name=="Blinker")
                {expressions.Add(b);expressionEnabled.Add(b.enabled);}
            foreach(var renderer in actor.visual.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var full=renderer.sharedMesh;if(!full)continue;
                var meshes=CharacterMeshBatch.DetailMeshes(full);
                var materials=renderer.sharedMaterials;var simple=new Material[materials.Length];
                for(int i=0;i<simple.Length;i++)simple[i]=CharacterMeshBatch.DistantSurface(materials[i]);
                parts.Add(new Part{renderer=renderer,full=full,medium=meshes[0],far=meshes[1],original=materials,simple=simple,expressions=new float[full.blendShapeCount],hair=full.name.IndexOf("hair",System.StringComparison.OrdinalIgnoreCase)>=0});
            }
        }
        public void Apply(Camera camera)
        {
            if(!owner||!camera||Time.frameCount<readyFrame)return;
            float distance=Vector3.Distance(camera.transform.position,owner.transform.position);
            float pixels=camera.orthographic?1.8f*camera.pixelHeight/(2*camera.orthographicSize):1.8f*camera.pixelHeight/(2*Mathf.Tan(camera.fieldOfView*Mathf.Deg2Rad*.5f)*Mathf.Max(1,distance));
            int next=owner.isPlayer?0:pixels>(level==0?180:210)?0:pixels>(level==2?60:48)?1:2;
            if(next==level&&appliedHair==CharacterMeshBatch.HairLodEnabled)return;
            appliedHair=CharacterMeshBatch.HairLodEnabled;
            if(level==0)foreach(var part in parts)for(int i=0;i<part.expressions.Length;i++)part.expressions[i]=part.renderer.GetBlendShapeWeight(i);
            level=next;
            if(level!=0)for(int i=0;i<expressions.Count;i++)if(expressions[i])expressions[i].enabled=false;
            foreach(var part in parts)if(part.renderer){part.renderer.sharedMesh=level==0||part.hair&&!appliedHair?part.full:level==1?part.medium:part.far;part.renderer.sharedMaterials=level==0?part.original:part.simple;if(level==0)for(int i=0;i<part.expressions.Length;i++)part.renderer.SetBlendShapeWeight(i,part.expressions[i]);}
            if(level==0)for(int i=0;i<expressions.Count;i++)if(expressions[i])expressions[i].enabled=expressionEnabled[i];
        }
        void LateUpdate(){var g=StormGame.I;if(g&&g.cam&&g.cam.gameObject.activeInHierarchy)Apply(g.cam);}
        void OnDisable(){bool restore=level!=0;level=0;foreach(var p in parts)if(p.renderer){p.renderer.sharedMesh=p.full;p.renderer.sharedMaterials=p.original;if(restore)for(int i=0;i<p.expressions.Length;i++)p.renderer.SetBlendShapeWeight(i,p.expressions[i]);}for(int i=0;i<expressions.Count;i++)if(expressions[i])expressions[i].enabled=expressionEnabled[i];}
    }
}
