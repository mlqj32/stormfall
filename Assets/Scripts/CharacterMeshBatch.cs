using System.Collections.Generic;
using UnityEngine;

namespace Stormfall
{
    // VRoid exports many separate hair strands using the same cutout material.
    // Keep the complete rig, vertices and blend shapes; only regroup index buffers.
    public sealed class CharacterMeshBatch : MonoBehaviour
    {
        sealed class Entry {public Mesh source,mesh;public Material[] original,materials;public int[] slots;}
        readonly List<Entry> cache=new List<Entry>();
        readonly Dictionary<Material,Material> surfaces=new Dictionary<Material,Material>();
        readonly Dictionary<Mesh,Mesh[]> lodMeshes=new Dictionary<Mesh,Mesh[]>();
        CharacterLodCatalog catalog;
        readonly Dictionary<Mesh,Mesh> lodSources=new Dictionary<Mesh,Mesh>();
        readonly List<Mesh> ownedHair=new List<Mesh>();
        public static bool HairLodEnabled=true;
        public static Mesh[] DetailMeshes(Mesh full)
        {
            var library=Library;
            if(library.lodMeshes.TryGetValue(full,out var result))return result;
            if(!library.catalog)library.catalog=Resources.Load<CharacterLodCatalog>("Stormfall/CharacterLods/Catalog");
            if(!library.catalog)throw new MissingReferenceException("Character LOD catalog must be built before shipping.");
            // Only the dedicated boundary-preserving pipeline may enable hair LOD.
            // Catalogs in other projects retain complete hair until prepared there.
            if(full.name.IndexOf("Hair",System.StringComparison.OrdinalIgnoreCase)>=0&&!library.catalog.hairCoveragePreserved)return new[]{full,full};
            Entry grouped=library.cache.Find(e=>e.mesh==full);Mesh source=grouped!=null?grouped.source:full;
            var entry=library.catalog.entries.Find(e=>e.source==source);
            if(entry==null)throw new MissingReferenceException("Character LOD missing: "+source.name);
            var generated=entry.hairIndices?BuildHairLod(source,entry.hairIndices):null;
            result=generated?new[]{source,generated}:new[]{entry.medium,entry.far};
            if(grouped!=null)for(int level=0;level<2;level++)
            {
                var indices=new List<int>[grouped.materials.Length];for(int i=0;i<indices.Length;i++)indices[i]=new List<int>();
                for(int sub=0;sub<grouped.original.Length;sub++)indices[grouped.slots[sub]].AddRange(result[level].GetTriangles(sub));
                var mesh=Instantiate(result[level]);mesh.subMeshCount=indices.Length;
                for(int sub=0;sub<indices.Length;sub++)mesh.SetTriangles(indices[sub],sub,false);result[level]=mesh;
            }
            if(generated){if(grouped==null)library.ownedHair.Add(generated);else if(Application.isPlaying)Destroy(generated);else DestroyImmediate(generated);}
            foreach(var mesh in result)if(mesh)library.lodSources[mesh]=source;
            library.lodMeshes.Add(full,result);return result;
        }
        public static Mesh BuildHairLod(Mesh source,TextAsset data)
        {
            var used=new List<int>();var remap=new Dictionary<int,int>();var indices=new List<int[]>();
            using(var reader=new System.IO.BinaryReader(new System.IO.MemoryStream(data.bytes)))
            {
                int subs=reader.ReadInt32();if(subs!=source.subMeshCount)throw new System.InvalidOperationException("Hair LOD material slots changed");
                for(int sub=0;sub<subs;sub++){int count=reader.ReadInt32();if(count<3||count%3!=0||count>source.GetIndexCount(sub))throw new System.InvalidOperationException("Invalid hair topology");var t=new int[count];for(int i=0;i<count;i++){int original=reader.ReadInt32();if(original<0||original>=source.vertexCount)throw new System.InvalidOperationException("Invalid hair vertex");if(!remap.TryGetValue(original,out int mapped)){mapped=used.Count;remap.Add(original,mapped);used.Add(original);}t[i]=mapped;}indices.Add(t);}
                if(reader.BaseStream.Position!=reader.BaseStream.Length)throw new System.InvalidOperationException("Trailing hair LOD data");
            }
            var p=source.vertices;var n=source.normals;var uv=source.uv;var tangent=source.tangents;var bones=source.boneWeights;var colors=source.colors32;
            var result=new Mesh{name=source.name+" / boundary-preserved far hair",indexFormat=used.Count>65535?UnityEngine.Rendering.IndexFormat.UInt32:UnityEngine.Rendering.IndexFormat.UInt16};
            result.vertices=used.ConvertAll(i=>p[i]).ToArray();result.normals=used.ConvertAll(i=>n[i]).ToArray();result.uv=used.ConvertAll(i=>uv[i]).ToArray();
            if(tangent.Length==p.Length)result.tangents=used.ConvertAll(i=>tangent[i]).ToArray();if(colors.Length==p.Length)result.colors32=used.ConvertAll(i=>colors[i]).ToArray();
            result.boneWeights=used.ConvertAll(i=>bones[i]).ToArray();result.bindposes=source.bindposes;result.subMeshCount=indices.Count;
            for(int sub=0;sub<indices.Count;sub++)result.SetTriangles(indices[sub],sub,false);result.bounds=source.bounds;
            for(int shape=0;shape<source.blendShapeCount;shape++)for(int frame=0;frame<source.GetBlendShapeFrameCount(shape);frame++)
            {var dp=new Vector3[p.Length];var dn=new Vector3[p.Length];var dt=new Vector3[p.Length];source.GetBlendShapeFrameVertices(shape,frame,dp,dn,dt);result.AddBlendShapeFrame(source.GetBlendShapeName(shape),source.GetBlendShapeFrameWeight(shape,frame),used.ConvertAll(i=>dp[i]).ToArray(),used.ConvertAll(i=>dn[i]).ToArray(),used.ConvertAll(i=>dt[i]).ToArray());}
            return result;
        }
        readonly Dictionary<Material,Material> distantSurfaces=new Dictionary<Material,Material>();
        public static Material DistantSurface(Material source)
        {
            if(!source||!(source.shader.name=="VRM/MToon"||source.shader.name=="Stormfall/CharacterSurface"))return source;
            var library=Library;if(library.distantSurfaces.TryGetValue(source,out var result))return result;
            result=new Material(source){name=source.name+" / distant",shader=Shader.Find("Stormfall/CharacterDistant"),renderQueue=source.renderQueue};
            library.distantSurfaces.Add(source,result);return result;
        }
        Material Surface(Material source)
        {
            if(!source||source.shader.name!="VRM/MToon"||source.IsKeywordEnabled("MTOON_OUTLINE_WIDTH_WORLD")||source.IsKeywordEnabled("MTOON_OUTLINE_WIDTH_SCREEN"))return source;
            if(surfaces.TryGetValue(source,out var result))return result;
            // MToon otherwise submits and skins a complete outline pass whose fragment
            // shader discards every pixel. Omit that empty pass, keeping the lit pass intact.
            result=new Material(source){name=source.name};
            result.shader=Shader.Find("Stormfall/CharacterSurface");result.renderQueue=source.renderQueue;surfaces.Add(source,result);return result;
        }
        static CharacterMeshBatch Library
        {get{var world=IslandWorld.I;var library=world.GetComponent<CharacterMeshBatch>();return library?library:world.gameObject.AddComponent<CharacterMeshBatch>();}}
        static bool Same(Material[] a,Material[] b)
        {if(a.Length!=b.Length)return false;for(int i=0;i<a.Length;i++)if(a[i]!=b[i])return false;return true;}
        public static void Compact(Transform root)
        {
            var library=Library;
            foreach(var renderer in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var source=renderer.sharedMesh;var materials=renderer.sharedMaterials;
                for(int i=0;i<materials.Length;i++)materials[i]=library.Surface(materials[i]);
                renderer.sharedMaterials=materials;
                if(!source||!source.isReadable||source.subMeshCount!=materials.Length)continue;
                Entry found=null;
                foreach(var entry in library.cache)if(entry.source==source&&Same(entry.original,materials)){found=entry;break;}
                if(found==null)
                {
                    // Blended surfaces retain their original draw order. Opaque and
                    // alpha-tested surfaces write depth, so same-material grouping is safe.
                    bool safe=true,opaque=true;
                    foreach(var material in materials){if(!material)safe=false;else if(material.renderQueue>2500||material.HasProperty("_ZWrite")&&material.GetFloat("_ZWrite")==0)opaque=false;}
                    if(!safe)continue;
                    var groups=new List<Material>();var triangles=new List<List<int>>();
                    var slots=new int[materials.Length];
                    for(int sub=0;sub<materials.Length;sub++)
                    {
                        if(source.GetTopology(sub)!=MeshTopology.Triangles){safe=false;break;}
                        // Mixed transparent meshes can still merge adjacent identical
                        // slots without changing the order of a single triangle.
                        int group=opaque?groups.IndexOf(materials[sub]):groups.Count>0&&groups[groups.Count-1]==materials[sub]?groups.Count-1:-1;
                        if(group<0){group=groups.Count;groups.Add(materials[sub]);triangles.Add(new List<int>());}
                        slots[sub]=group;
                        triangles[group].AddRange(source.GetTriangles(sub));
                    }
                    if(!safe||groups.Count==materials.Length)continue;
                    var mesh=Instantiate(source);mesh.name=source.name+" / grouped materials";mesh.subMeshCount=groups.Count;
                    for(int sub=0;sub<groups.Count;sub++)mesh.SetTriangles(triangles[sub],sub,false);
                    mesh.bounds=source.bounds;
                    found=new Entry{source=source,mesh=mesh,original=materials,materials=groups.ToArray(),slots=slots};library.cache.Add(found);
                }
                renderer.sharedMesh=found.mesh;renderer.sharedMaterials=found.materials;
            }
        }
        public static Mesh Source(Mesh mesh)
        {if(Library.lodSources.TryGetValue(mesh,out var source))return source;foreach(var entry in Library.cache)if(entry.mesh==mesh)return entry.source;return mesh;}
        void OnDestroy(){foreach(var entry in cache){if(entry.mesh&&lodMeshes.TryGetValue(entry.mesh,out var lods))foreach(var mesh in lods)if(mesh)Destroy(mesh);if(entry.mesh)Destroy(entry.mesh);}foreach(var mesh in ownedHair)if(mesh)Destroy(mesh);foreach(var material in surfaces.Values)if(material)Destroy(material);foreach(var material in distantSurfaces.Values)if(material)Destroy(material);}
    }
}
