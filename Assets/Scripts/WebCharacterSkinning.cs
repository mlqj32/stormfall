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
        const int PaletteSlots=16;
        sealed class Part
        {
            public SkinnedMeshRenderer source;public MeshRenderer output;public MeshFilter filter;
            public MeshRenderer transparent;public Mesh vertexMesh;public Material[] converted;public ulong opaqueMask;public bool present,batched,hasTransparent;
            public Transform[] bones;public Matrix4x4[] bind;public PalettePage page;public int slot;public Color[] pixels;
            public float nextPalette;public int[] used;public Mesh last;public Material[] original;public MaterialPropertyBlock block=new MaterialPropertyBlock();
            public Transform transform;public bool presentationReady,lastShow,lastFaceNear,lastBatched,lastReceive;public int lastLayer;public ShadowCastingMode lastShadows;
            public bool grouped;public bool colourHidden,restoreOutput,savedEnabled;public ShadowCastingMode savedShadows;
        }
        sealed class PalettePage
        {
            public Texture2D texture;public int rows;public bool dirty;
            public readonly Stack<int> free=new Stack<int>();
            public PalettePage(int bones)
            {
                rows=Mathf.NextPowerOfTwo(bones);int slots=Mathf.Min(PaletteSlots,SystemInfo.maxTextureSize/rows);
                texture=new Texture2D(4,rows*slots,TextureFormat.RGBAFloat,false,true){name="Shared Web bone palette",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
                for(int i=slots-1;i>=0;i--)free.Push(i);
            }
        }
        sealed class Cache : MonoBehaviour
        {
            public readonly Plane[] planes=new Plane[6];public int frame=-1;
            public readonly List<Part> parts=new List<Part>();
            public readonly Dictionary<(Mesh,ulong),Mesh> transparentMeshes=new Dictionary<(Mesh,ulong),Mesh>();
            readonly Dictionary<(Mesh,Material,int,bool,int),Batch> batches=new Dictionary<(Mesh,Material,int,bool,int),Batch>();
            sealed class Batch
            {
                // Material identity includes its palette page, which has at most 16 slots.
                public readonly Matrix4x4[] matrices=new Matrix4x4[PaletteSlots];public readonly float[] offsets=new float[PaletteSlots];
                public readonly MaterialPropertyBlock block=new MaterialPropertyBlock();public int count;
            }
            public readonly WebCharacterMaterialGroups grouped=new WebCharacterMaterialGroups();
            public readonly Dictionary<Mesh,Mesh> meshes=new Dictionary<Mesh,Mesh>();
            public readonly Dictionary<Mesh,int[]> usedBones=new Dictionary<Mesh,int[]>();
            public readonly Dictionary<(Material,PalettePage),Material> materials=new Dictionary<(Material,PalettePage),Material>();
            public readonly Dictionary<Mesh,List<PalettePage>> pages=new Dictionary<Mesh,List<PalettePage>>();
            public PalettePage Allocate(Mesh mesh,int bones)
            {
                if(!pages.TryGetValue(mesh,out var list)){list=new List<PalettePage>();pages.Add(mesh,list);}
                foreach(var page in list)if(page.free.Count>0)return page;
                var next=new PalettePage(bones);list.Add(next);return next;
            }
            void OnEnable(){Camera.onPreCull+=Flush;Camera.onPostRender+=RestoreColour;}
            void OnDisable(){Camera.onPreCull-=Flush;Camera.onPostRender-=RestoreColour;RestoreColour(null);}
            void RestoreColour(Camera camera)
            {
                var g=StormGame.I;if(camera&&(!g||camera!=g.cam))return;
                foreach(var p in parts){if(p.transparent)p.transparent.forceRenderingOff=false;if(p.restoreOutput&&p.output){p.output.enabled=p.savedEnabled;p.output.shadowCastingMode=p.savedShadows;}p.restoreOutput=false;p.colourHidden=false;}
            }
            void Flush(Camera camera)
            {
                var g=StormGame.I;if(!g||camera!=g.cam)return;
                // All character LateUpdates have finished before camera culling.
                // Upload each shared page once, including newly spawned operators.
                long start=FrameCosts.Begin();
                OpaqueBatches=OpaqueInstances=OccludedParts=0;
                foreach(var list in pages.Values)foreach(var page in list)if(page.dirty){page.texture.Apply(false,false);page.dirty=false;}
                foreach(var batch in batches.Values)batch.count=0;
                GeometryUtility.CalculateFrustumPlanes(camera,planes);
                var buildings=IslandWorld.I?IslandWorld.I.GetComponent<BuildingInstances>():null;
                var occlusion=buildings&&BuildingOcclusion.Enabled?buildings.Occlusion:null;occlusion?.Begin(camera);
                if(occlusion!=null&&occlusion.VolumeCount>0)foreach(var p in parts)
                {
                    p.colourHidden=false;
                    if(occlusion==null||!p.present||!p.output||!p.source||!GeometryUtility.TestPlanesAABB(planes,p.output.bounds))continue;
                    var shadows=p.source.shadowCastingMode;
                    if(!p.batched&&(shadows==ShadowCastingMode.TwoSided||shadows==ShadowCastingMode.ShadowsOnly||p.source.HasPropertyBlock()))continue;
                    if(!occlusion.Hidden(p.output.bounds))continue;
                    p.colourHidden=true;OccludedParts++;
                    if(p.batched){if(p.transparent)p.transparent.forceRenderingOff=true;}
                    else {p.restoreOutput=true;p.savedEnabled=p.output.enabled;p.savedShadows=p.output.shadowCastingMode;if(shadows==ShadowCastingMode.Off)p.output.enabled=false;else p.output.shadowCastingMode=ShadowCastingMode.ShadowsOnly;}
                }
                if(BatchOpaque)
                {
                    GeometryUtility.CalculateFrustumPlanes(camera,planes);
                    foreach(var p in parts)
                    {
                        if(!p.batched||!p.present||p.colourHidden||!p.source||!p.source.gameObject.activeInHierarchy||!p.output)continue;
                        int layer=p.output.gameObject.layer;if((camera.cullingMask&(1<<layer))==0||!GeometryUtility.TestPlanesAABB(planes,p.output.bounds))continue;
                        Matrix4x4 matrix=OptimizeUpdates?p.transform.localToWorldMatrix:Matrix4x4.identity;
                        for(int sub=0;sub<p.converted.Length;sub++)if((p.opaqueMask&(1UL<<sub))!=0)
                        {
                            var key=(p.vertexMesh,p.converted[sub],sub,p.source.receiveShadows,layer);
                            if(!batches.TryGetValue(key,out var batch)){batch=new Batch();batches.Add(key,batch);}
                            if(batch.count==batch.matrices.Length)Submit(key,batch,camera);
                            batch.matrices[batch.count]=OptimizeUpdates?matrix:p.transform.localToWorldMatrix;batch.offsets[batch.count++]=p.slot*p.page.rows;
                        }
                    }
                    foreach(var pair in batches)if(pair.Value.count>0)Submit(pair.Key,pair.Value,camera);
                }
                FrameCosts.End(start,ref FrameCosts.Skin);
            }
            static void Submit((Mesh mesh,Material material,int sub,bool receive,int layer) key,Batch batch,Camera camera)
            {
                batch.block.SetFloatArray(PaletteOffset,batch.offsets);
                Graphics.DrawMeshInstanced(key.mesh,key.sub,key.material,batch.matrices,batch.count,batch.block,ShadowCastingMode.Off,key.receive,key.layer,camera,LightProbeUsage.Off);
                OpaqueBatches++;OpaqueInstances+=batch.count;
                batch.count=0;
            }
            public Mesh TransparentMesh(Mesh mesh,ulong opaque)
            {
                var key=(mesh,opaque);if(transparentMeshes.TryGetValue(key,out var result))return result;
                // Empty submeshes still generate WebGL draw calls in Unity. Compact
                // slots and materials together, preserving every transparent index
                // and its order instead of leaving opaque slots with zero indices.
                var indices=new List<int[]>();for(int sub=0;sub<mesh.subMeshCount;sub++)if((opaque&(1UL<<sub))==0)indices.Add(mesh.GetTriangles(sub));
                result=Instantiate(mesh);result.name=mesh.name+" / transparent slots";result.subMeshCount=indices.Count;
                for(int sub=0;sub<indices.Count;sub++)result.SetTriangles(indices[sub],sub,false);
                result.bounds=mesh.bounds;transparentMeshes.Add(key,result);return result;
            }
            void OnDestroy(){grouped.Dispose();foreach(var m in transparentMeshes.Values)if(m)ReleaseObject(m);foreach(var m in meshes.Values)if(m)ReleaseObject(m);foreach(var m in materials.Values)if(m)ReleaseObject(m);foreach(var list in pages.Values)foreach(var page in list)if(page.texture)ReleaseObject(page.texture);}
        }
        readonly List<Part> parts=new List<Part>();readonly List<Material> materialScratch=new List<Material>();Cache cache;Combatant owner;
        static readonly int Palette=Shader.PropertyToID("_BonePalette");
        static readonly int PaletteOffset=Shader.PropertyToID("_BonePaletteOffset");
        public static int UpdatedParts,VisibleParts,OpaqueBatches,OpaqueInstances,OccludedParts;
        // Explicit opaque/cutout batches. Transparent colour and all shadow views
        // keep Unity's original per-renderer sorting and shadow culling.
        public static bool BatchOpaque=true;
        public static bool GroupMaterials=true;
        public static void MaterialGroupStats(out int groupedParts,out int savedSlots,out long textureBytes){
            groupedParts=savedSlots=0;textureBytes=0;if(!IslandWorld.I)return;var c=IslandWorld.I.GetComponent<Cache>();if(!c)return;textureBytes=c.grouped.ArrayBytes;
            foreach(var p in c.parts)if(p.present&&p.vertexMesh&&p.original!=null&&p.converted!=null&&p.original.Length>p.converted.Length){groupedParts++;savedSlots+=p.original.Length-p.converted.Length;}
        }
        public static void SetMaterialGrouping(bool enabled){GroupMaterials=enabled;}
        public static bool OptimizeUpdates=true;
        public static int BoneWeightReads,PresentationWrites;
        static int[] UsedBones(BoneWeight[] weights)
        {
            var used=new HashSet<int>();foreach(var w in weights){if(w.weight0>0)used.Add(w.boneIndex0);if(w.weight1>0)used.Add(w.boneIndex1);if(w.weight2>0)used.Add(w.boneIndex2);if(w.weight3>0)used.Add(w.boneIndex3);}
            var result=new int[used.Count];used.CopyTo(result);return result;
        }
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
                var p=new Part{source=source,transform=source.transform,filter=filter,output=output,bones=source.bones,bind=source.sharedMesh.bindposes,page=page,slot=page.free.Pop(),pixels=new Color[4*page.rows]};
                source.forceRenderingOff=true;parts.Add(p);cache.parts.Add(p);UpdateMesh(p);UpdatePalette(p);
            }
        }
        void UpdateMesh(Part p)
        {
            var mesh=p.source.sharedMesh;if(!mesh)return;
            if(!cache.meshes.TryGetValue(mesh,out var result))
            {
                var weights=mesh.boneWeights;BoneWeightReads++;cache.usedBones[mesh]=UsedBones(weights);var indices=new List<Vector4>(weights.Length);var values=new List<Vector4>(weights.Length);
                foreach(var w in weights){indices.Add(new Vector4(w.boneIndex0,w.boneIndex1,w.boneIndex2,w.boneIndex3));values.Add(new Vector4(w.weight0,w.weight1,w.weight2,w.weight3));}
                result=Instantiate(mesh);result.name=mesh.name+" / vertex skin";result.SetUVs(2,indices);result.SetUVs(3,values);
                // Conservative local animated bounds; source geometry is never reduced here.
                result.bounds=new Bounds(new Vector3(0,1,0),new Vector3(4,5,4));cache.meshes.Add(mesh,result);
            }
            p.vertexMesh=result;p.filter.sharedMesh=result;p.last=mesh;p.nextPalette=0;
            // LOD meshes are shared by many operators. Reading boneWeights copies
            // the full vertex array; keep its small immutable bone list per mesh.
            if(OptimizeUpdates)p.used=cache.usedBones[mesh];
            else {BoneWeightReads++;p.used=UsedBones(mesh.boneWeights);}
            p.presentationReady=false;
            var original=p.source.sharedMaterials;var display=original;
            p.grouped=GroupMaterials;
            var group=GroupMaterials&&!p.source.HasPropertyBlock()?cache.grouped.Get(result,original):null;
            if(group!=null){result=group.mesh;display=group.materials;p.vertexMesh=result;p.filter.sharedMesh=result;}
            var converted=new Material[display.Length];
            for(int i=0;i<display.Length;i++)
            {
                var m=display[i];var key=(m,p.page);if(!cache.materials.TryGetValue(key,out var material))
                {
                    material=new Material(m){name=m.name+" / instanced vertex skin",shader=m.shader.name=="Stormfall/WebCharacterGrouped"?m.shader:Shader.Find("Stormfall/WebCharacterSkin"),renderQueue=m.renderQueue,enableInstancing=true};
                    material.SetTexture(Palette,p.page.texture);material.SetVector("_BonePalette_TexelSize",new Vector4(.25f,1f/p.page.texture.height,4,p.page.texture.height));cache.materials.Add(key,material);
                }
                converted[i]=material;
            }
            p.original=original;p.converted=converted;p.output.sharedMaterials=converted;p.opaqueMask=0;
            if(converted.Length<=64&&!p.source.HasPropertyBlock())for(int sub=0;sub<converted.Length;sub++)
            {
                var m=converted[sub];
                if(m.renderQueue<=2500&&m.GetFloat("_ZWrite")!=0&&m.GetFloat("_SrcBlend")==1&&m.GetFloat("_DstBlend")==0)p.opaqueMask|=1UL<<sub;
            }
            p.hasTransparent=p.opaqueMask!=(converted.Length==64?ulong.MaxValue:(1UL<<converted.Length)-1);
            if(p.opaqueMask!=0&&p.hasTransparent)
            {
                if(!p.transparent)
                {
                    var child=new GameObject("Web transparent colour / "+p.source.name);child.transform.SetParent(p.source.transform,false);child.AddComponent<MeshFilter>();
                    p.transparent=child.AddComponent<MeshRenderer>();p.transparent.lightProbeUsage=p.output.lightProbeUsage;p.transparent.reflectionProbeUsage=p.output.reflectionProbeUsage;
                }
                p.transparent.GetComponent<MeshFilter>().sharedMesh=cache.TransparentMesh(result,p.opaqueMask);
                var transparentMaterials=new List<Material>();for(int sub=0;sub<converted.Length;sub++)if((p.opaqueMask&(1UL<<sub))==0)transparentMaterials.Add(converted[sub]);
                p.transparent.sharedMaterials=transparentMaterials.ToArray();p.transparent.shadowCastingMode=ShadowCastingMode.Off;p.transparent.enabled=false;
            }
            p.source.GetPropertyBlock(p.block);p.block.SetFloat(PaletteOffset,p.slot*p.page.rows);p.output.SetPropertyBlock(p.block);
            if(p.transparent)p.transparent.SetPropertyBlock(p.block);
        }
        void UpdatePalette(Part p)
        {
            long start=FrameCosts.Begin();
            Matrix4x4 inverse=p.transform.worldToLocalMatrix;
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
                var sourceMesh=p.source.sharedMesh;
                bool faceNear=sourceMesh.blendShapeCount>0&&distance<3*3;
                bool show=p.source.enabled&&p.source.gameObject.activeInHierarchy&&!faceNear;
                if(show)
                {
                    materialScratch.Clear();p.source.GetSharedMaterials(materialScratch);bool changed=p.grouped!=GroupMaterials||p.last!=sourceMesh||materialScratch.Count!=p.original.Length;
                    if(!changed)for(int i=0;i<materialScratch.Count;i++)if(materialScratch[i]!=p.original[i]){changed=true;break;}
                    if(changed)UpdateMesh(p);
                }
                var shadows=p.source.shadowCastingMode;bool receive=p.source.receiveShadows;int layer=p.output.gameObject.layer;
                p.present=show;p.batched=BatchOpaque&&p.opaqueMask!=0&&shadows!=ShadowCastingMode.TwoSided&&shadows!=ShadowCastingMode.ShadowsOnly&&!p.source.HasPropertyBlock();
                // These renderers belong to this component. Resubmit presentation
                // state only when it changes, while still observing source state,
                // material/property-block changes and diagnostic layers every frame.
                if(!OptimizeUpdates||!p.presentationReady||show!=p.lastShow||faceNear!=p.lastFaceNear||p.batched!=p.lastBatched||receive!=p.lastReceive||shadows!=p.lastShadows||layer!=p.lastLayer)
                {
                    p.source.forceRenderingOff=!faceNear;p.output.receiveShadows=receive;
                    p.output.enabled=show&&(!p.batched||shadows!=ShadowCastingMode.Off);
                    p.output.shadowCastingMode=p.batched?ShadowCastingMode.ShadowsOnly:shadows;
                    if(p.transparent){p.transparent.enabled=show&&p.batched&&p.hasTransparent;p.transparent.gameObject.layer=layer;p.transparent.receiveShadows=receive;}
                    p.presentationReady=true;p.lastShow=show;p.lastFaceNear=faceNear;p.lastBatched=p.batched;p.lastReceive=receive;p.lastShadows=shadows;p.lastLayer=layer;PresentationWrites++;
                }
                if(!show)continue;VisibleParts++;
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
        void OnDisable(){foreach(var p in parts){p.present=false;p.presentationReady=false;if(p.source)p.source.forceRenderingOff=false;if(p.output)p.output.enabled=false;if(p.transparent)p.transparent.enabled=false;}}
        void OnDestroy(){foreach(var p in parts){if(cache)cache.parts.Remove(p);if(p.source)p.source.forceRenderingOff=false;if(p.output)ReleaseObject(p.output.gameObject);if(p.transparent)ReleaseObject(p.transparent.gameObject);p.page.free.Push(p.slot);}}
    }
}
