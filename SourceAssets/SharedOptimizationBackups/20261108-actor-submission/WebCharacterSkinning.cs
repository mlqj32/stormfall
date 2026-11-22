using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Stormfall
{
    // WebGL 2 can sample bone matrices in the vertex stage even though Unity's
    // compute deformation backend is unavailable. Preserve source mesh/rig/LODs.
    [DefaultExecutionOrder(12000)]
    public sealed class WebCharacterSkinning : MonoBehaviour
    {
        sealed class Part
        {
            public SkinnedMeshRenderer source;public MeshRenderer output;public MeshFilter filter;
            public Transform[] bones;public Matrix4x4[] bind;public PalettePage page;public int slot;public Color[] pixels;
            public float nextPalette;public int[] used;public Mesh last;public Material[] original;public MaterialPropertyBlock block=new MaterialPropertyBlock();
        }
        sealed class PalettePage
        {
            public Texture2D texture;public int rows;public bool dirty;
            public readonly Stack<int> free=new Stack<int>();
            public PalettePage(int bones)
            {
                rows=Mathf.NextPowerOfTwo(bones);int slots=Mathf.Min(16,SystemInfo.maxTextureSize/rows);
                texture=new Texture2D(4,rows*slots,TextureFormat.RGBAFloat,false,true){name="Shared Web bone palette",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
                for(int i=slots-1;i>=0;i--)free.Push(i);
            }
        }
        sealed class Cache : MonoBehaviour
        {
            public readonly Plane[] planes=new Plane[6];public int frame=-1;
            public readonly Dictionary<Mesh,Mesh> meshes=new Dictionary<Mesh,Mesh>();
            public readonly Dictionary<(Material,PalettePage),Material> materials=new Dictionary<(Material,PalettePage),Material>();
            public readonly Dictionary<Mesh,List<PalettePage>> pages=new Dictionary<Mesh,List<PalettePage>>();
            public PalettePage Allocate(Mesh mesh,int bones)
            {
                if(!pages.TryGetValue(mesh,out var list)){list=new List<PalettePage>();pages.Add(mesh,list);}
                foreach(var page in list)if(page.free.Count>0)return page;
                var next=new PalettePage(bones);list.Add(next);return next;
            }
            void OnEnable(){Camera.onPreCull+=Flush;}
            void OnDisable(){Camera.onPreCull-=Flush;}
            void Flush(Camera camera)
            {
                var g=StormGame.I;if(!g||camera!=g.cam)return;
                // All character LateUpdates have finished before camera culling.
                // Upload each shared page once, including newly spawned operators.
                long start=FrameCosts.Begin();
                foreach(var list in pages.Values)foreach(var page in list)if(page.dirty){page.texture.Apply(false,false);page.dirty=false;}
                FrameCosts.End(start,ref FrameCosts.Skin);
            }
            void OnDestroy(){foreach(var m in meshes.Values)if(m)ReleaseObject(m);foreach(var m in materials.Values)if(m)ReleaseObject(m);foreach(var list in pages.Values)foreach(var page in list)if(page.texture)ReleaseObject(page.texture);}
        }
        readonly List<Part> parts=new List<Part>();readonly List<Material> materialScratch=new List<Material>();Cache cache;Combatant owner;
        static readonly int Palette=Shader.PropertyToID("_BonePalette");
        static readonly int PaletteOffset=Shader.PropertyToID("_BonePaletteOffset");
        public static int UpdatedParts,VisibleParts;
        public static void Attach(Combatant actor)
        {
            if(!SystemInfo.supportsInstancing||!SystemInfo.SupportsTextureFormat(TextureFormat.RGBAFloat))return;
            var skin=actor.gameObject.AddComponent<WebCharacterSkinning>();skin.Initialize(actor);
        }
        void Initialize(Combatant actor)
        {
            owner=actor;cache=IslandWorld.I.GetComponent<Cache>();if(!cache)cache=IslandWorld.I.gameObject.AddComponent<Cache>();
            foreach(var source in actor.visual.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if(!source.sharedMesh||!source.sharedMesh.isReadable||source.bones.Length==0)continue;
                bool supported=true;foreach(var m in source.sharedMaterials)if(!m||!(m.shader.name=="VRM/MToon"||m.shader.name=="Stormfall/CharacterSurface"||m.shader.name=="Stormfall/CharacterDistant"))supported=false;
                if(!supported)continue;
                var child=new GameObject("Web vertex skin / "+source.name);child.transform.SetParent(source.transform,false);child.layer=source.gameObject.layer;
                var filter=child.AddComponent<MeshFilter>();var output=child.AddComponent<MeshRenderer>();output.lightProbeUsage=LightProbeUsage.Off;output.reflectionProbeUsage=source.reflectionProbeUsage;
                var page=cache.Allocate(source.sharedMesh,source.bones.Length);
                var p=new Part{source=source,filter=filter,output=output,bones=source.bones,bind=source.sharedMesh.bindposes,page=page,slot=page.free.Pop(),pixels=new Color[4*page.rows]};
                source.forceRenderingOff=true;parts.Add(p);UpdateMesh(p);UpdatePalette(p);
            }
        }
        void UpdateMesh(Part p)
        {
            var mesh=p.source.sharedMesh;if(!mesh)return;
            if(!cache.meshes.TryGetValue(mesh,out var result))
            {
                var weights=mesh.boneWeights;var indices=new List<Vector4>(weights.Length);var values=new List<Vector4>(weights.Length);
                foreach(var w in weights){indices.Add(new Vector4(w.boneIndex0,w.boneIndex1,w.boneIndex2,w.boneIndex3));values.Add(new Vector4(w.weight0,w.weight1,w.weight2,w.weight3));}
                result=Instantiate(mesh);result.name=mesh.name+" / vertex skin";result.SetUVs(2,indices);result.SetUVs(3,values);
                // Conservative local animated bounds; source geometry is never reduced here.
                result.bounds=new Bounds(new Vector3(0,1,0),new Vector3(4,5,4));cache.meshes.Add(mesh,result);
            }
            p.filter.sharedMesh=result;p.last=mesh;p.nextPalette=0;
            var used=new HashSet<int>();foreach(var w in mesh.boneWeights){if(w.weight0>0)used.Add(w.boneIndex0);if(w.weight1>0)used.Add(w.boneIndex1);if(w.weight2>0)used.Add(w.boneIndex2);if(w.weight3>0)used.Add(w.boneIndex3);}p.used=new int[used.Count];used.CopyTo(p.used);
            var original=p.source.sharedMaterials;var converted=new Material[original.Length];
            for(int i=0;i<original.Length;i++)
            {
                var m=original[i];var key=(m,p.page);if(!cache.materials.TryGetValue(key,out var material))
                {
                    material=new Material(m){name=m.name+" / instanced vertex skin",shader=Shader.Find("Stormfall/WebCharacterSkin"),renderQueue=m.renderQueue,enableInstancing=true};
                    material.SetTexture(Palette,p.page.texture);material.SetVector("_BonePalette_TexelSize",new Vector4(.25f,1f/p.page.texture.height,4,p.page.texture.height));cache.materials.Add(key,material);
                }
                converted[i]=material;
            }
            p.original=original;p.output.sharedMaterials=converted;
            p.source.GetPropertyBlock(p.block);p.block.SetFloat(PaletteOffset,p.slot*p.page.rows);p.output.SetPropertyBlock(p.block);
        }
        void UpdatePalette(Part p)
        {
            long start=FrameCosts.Begin();
            Matrix4x4 inverse=p.source.transform.worldToLocalMatrix;
            foreach(int i in p.used)
            {
                if(!p.bones[i])continue;Matrix4x4 m=inverse*p.bones[i].localToWorldMatrix*p.bind[i];int at=i*4;
                for(int row=0;row<4;row++){var v=m.GetRow(row);p.pixels[at+row]=new Color(v.x,v.y,v.z,v.w);}
            }
            p.page.texture.SetPixels(0,p.slot*p.page.rows,4,p.page.rows,p.pixels);p.page.dirty=true;UpdatedParts++;FrameCosts.End(start,ref FrameCosts.Skin);
        }
        void LateUpdate()
        {
            var g=StormGame.I;if(!g||!g.cam)return;
            if(cache.frame!=Time.frameCount){cache.frame=Time.frameCount;GeometryUtility.CalculateFrustumPlanes(g.cam,cache.planes);}
            float distance=(owner.transform.position-g.cam.transform.position).sqrMagnitude;
            bool visible=distance<3*3||GeometryUtility.TestPlanesAABB(cache.planes,new Bounds(owner.transform.position+Vector3.up,new Vector3(3,4,3)));
            foreach(var p in parts)
            {
                bool faceNear=p.source.sharedMesh.blendShapeCount>0&&(owner.transform.position-g.cam.transform.position).sqrMagnitude<3*3;
                bool show=p.source.enabled&&p.source.gameObject.activeInHierarchy&&!faceNear;
                p.source.forceRenderingOff=!faceNear;p.output.enabled=show;p.output.shadowCastingMode=p.source.shadowCastingMode;p.output.receiveShadows=p.source.receiveShadows;
                if(!show)continue;VisibleParts++;
                materialScratch.Clear();p.source.GetSharedMaterials(materialScratch);bool changed=p.last!=p.source.sharedMesh||materialScratch.Count!=p.original.Length;
                if(!changed)for(int i=0;i<materialScratch.Count;i++)if(materialScratch[i]!=p.original[i]){changed=true;break;}
                if(changed)UpdateMesh(p);
                // Renderer visibility includes shadow views. Initialize immediately,
                // then stop texture uploads for culled characters.
                if(visible&&Time.time>=p.nextPalette)
                {
                    UpdatePalette(p);
                    // Match the authored pose cadence; root movement is already in
                    // the renderer transform and does not require a bone re-upload.
                    p.nextPalette=Time.time+(distance<100*100?0:distance<300*300?.08f:.25f);
                }
            }
        }
        static void ReleaseObject(Object value){if(!value)return;if(Application.isPlaying)Destroy(value);else DestroyImmediate(value);}
        void OnDestroy(){foreach(var p in parts){if(p.source)p.source.forceRenderingOff=false;if(p.output)ReleaseObject(p.output.gameObject);p.page.free.Push(p.slot);}}
    }
}
