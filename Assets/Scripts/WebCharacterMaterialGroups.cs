using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace Stormfall
{
    // Runtime-only meshes/textures. Authored rigs, materials and LOD assets stay intact.
    public sealed class WebCharacterMaterialGroups : IDisposable
    {
        public sealed class Result { public Mesh mesh;public Material[] materials;public int savedSlots; }
        sealed class Group { public readonly List<int> slots=new List<int>();public Material material;public RenderTexture main,shade,bump,sphere; }
        sealed class Entry { public Mesh source;public Material[] materials;public Result result; }
        readonly List<Entry> entries=new List<Entry>();
        readonly List<UnityEngine.Object> owned=new List<UnityEngine.Object>();
        readonly Dictionary<RenderTexture,Dictionary<Texture2D,int>> layers=new Dictionary<RenderTexture,Dictionary<Texture2D,int>>();
        readonly Dictionary<string,RenderTexture> arrays=new Dictionary<string,RenderTexture>();
        Material copier;bool capabilitiesLogged;
        public int SavedSlots {get;private set;}
        public long ArrayBytes {get;private set;}
        static readonly HashSet<string> varying=new HashSet<string>{"_Color","_ShadeColor","_EmissionColor","_ShadeShift","_ShadeToony","_Cutoff","_BumpScale","_MToonVersion","_DebugMode","_BlendMode","_AlphaToMask"};
        static readonly HashSet<string> arrayProperties=new HashSet<string>{"_MainTex","_ShadeTexture","_BumpMap","_SphereAdd"};
        static readonly string[] keywords={"_ALPHATEST_ON","_ALPHABLEND_ON","_NORMALMAP"};
        static Texture2D Tex(Material m,string property)=>m.GetTexture(property) as Texture2D;
        static bool Supported(Material m)
        {
            foreach(var p in arrayProperties){var t=Tex(m,p);if(!t||t.mipmapCount!=1||t.filterMode!=FilterMode.Bilinear||t.wrapModeU!=TextureWrapMode.Repeat||t.wrapModeV!=TextureWrapMode.Repeat||t.anisoLevel>1)return false;}
            return Tex(m,"_MainTex").width==Tex(m,"_ShadeTexture").width&&Tex(m,"_MainTex").height==Tex(m,"_ShadeTexture").height;
        }
        static bool Compatible(Material a,Material b)
        {
            if(a.renderQueue!=b.renderQueue)return false;
            foreach(var k in keywords)if(a.IsKeywordEnabled(k)!=b.IsKeywordEnabled(k))return false;
            var schema=Shader.Find("Stormfall/WebCharacterSkin");
            for(int i=0;i<schema.GetPropertyCount();i++)
            {
                string p=schema.GetPropertyName(i);if(p.StartsWith("_BonePalette")||p.StartsWith("_Outline")||varying.Contains(p))continue;
                var type=schema.GetPropertyType(i);
                if(type==ShaderPropertyType.Texture){if(a.GetTextureScale(p)!=b.GetTextureScale(p)||a.GetTextureOffset(p)!=b.GetTextureOffset(p))return false;if(!arrayProperties.Contains(p)&&a.GetTexture(p)!=b.GetTexture(p))return false;}
                else if(type==ShaderPropertyType.Color){if(a.GetColor(p)!=b.GetColor(p))return false;}
                else if(type==ShaderPropertyType.Vector){if(a.GetVector(p)!=b.GetVector(p))return false;}
                else if(a.GetFloat(p)!=b.GetFloat(p))return false;
            }
            return true;
        }
        RenderTexture ArrayFor(Material[] materials,List<int> slots,string property,bool linear)
        {
            var textures=slots.Select(i=>Tex(materials[i],property)).Distinct().OrderBy(t=>t.GetInstanceID()).ToArray();
            string key=(linear?"linear:":"srgb:")+string.Join(",",textures.Select(t=>t.GetInstanceID()));
            if(arrays.TryGetValue(key,out var cached))return cached;
            int w=textures.Max(t=>t.width)+2,h=textures.Max(t=>t.height)+2;
            if(textures.Length>16||w>SystemInfo.maxTextureSize||h>SystemInfo.maxTextureSize)throw new NotSupportedException("Character array exceeds maximum texture size");
            var result=new RenderTexture(w,h,0,RenderTextureFormat.ARGB32,linear?RenderTextureReadWrite.Linear:RenderTextureReadWrite.sRGB){name="Web grouped "+property,dimension=TextureDimension.Tex2DArray,volumeDepth=textures.Length,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp,anisoLevel=1,useMipMap=false,autoGenerateMips=false};
            if(!result.Create())throw new NotSupportedException("Cannot create character texture array render target");
            owned.Add(result);
            var active=RenderTexture.active;bool srgb=GL.sRGBWrite;
            try{
                copier.SetVector("_TargetSize",new Vector4(w,h,0,0));
                for(int slice=0;slice<textures.Length;slice++){
                    var t=textures[slice];copier.SetVector("_SourceSize",new Vector4(t.width,t.height,0,0));GL.sRGBWrite=!linear&&QualitySettings.activeColorSpace==ColorSpace.Linear;
                    Graphics.SetRenderTarget(result,0,CubemapFace.Unknown,slice);copier.SetTexture("_MainTex",t);
                    GL.PushMatrix();try{GL.LoadOrtho();if(!copier.SetPass(0))throw new NotSupportedException("Character texture array copy shader unavailable");
                        GL.Begin(GL.QUADS);GL.TexCoord2(0,0);GL.Vertex3(0,0,.1f);GL.TexCoord2(1,0);GL.Vertex3(1,0,.1f);GL.TexCoord2(1,1);GL.Vertex3(1,1,.1f);GL.TexCoord2(0,1);GL.Vertex3(0,1,.1f);GL.End();
                    }finally{GL.PopMatrix();}
                }
            }finally{GL.sRGBWrite=srgb;RenderTexture.active=active;}
            // Render targets have no duplicate CPU texture storage and need no CopyTexture support.
            arrays.Add(key,result);layers.Add(result,textures.Select((t,i)=>(t,i)).ToDictionary(x=>x.t,x=>x.i));ArrayBytes+=(long)w*h*textures.Length*4;return result;
        }
        static Color VertexColor(Material m,string property)
        {var c=m.GetColor(property);return QualitySettings.activeColorSpace==ColorSpace.Linear?c.linear:c;}
        public Result Get(Mesh source,Material[] materials)
        {
            foreach(var e in entries)if(e.source==source&&e.materials.SequenceEqual(materials))return e.result;
            Result result=null;
            if(!capabilitiesLogged){capabilitiesLogged=true;Debug.Log("MATERIAL_GROUP_CAPABILITIES arrays="+SystemInfo.supports2DArrayTextures+" rgba8Target="+SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGB32)+" storage=RGBA8 colour=sRGB copy="+SystemInfo.copyTextureSupport);}
            // Draw directly into individual array layers; WebGL does not expose RTToTexture copies.
            if(!SystemInfo.supports2DArrayTextures||!SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGB32)||source.subMeshCount!=materials.Length)return null;
            try{
                if(!copier){var shader=Shader.Find("Hidden/Stormfall/WebGroupCopy");if(!shader||!shader.isSupported)return null;copier=new Material(shader);owned.Add(copier);}
                var shaderGroup=Shader.Find("Stormfall/WebCharacterGrouped");if(!shaderGroup||!shaderGroup.isSupported)return null;
                var groups=new List<Group>();
                for(int slot=0;slot<materials.Length;slot++){
                    var m=materials[slot];Group found=null;
                    if(Supported(m)){
                        bool opaque=m.renderQueue<=2500&&m.GetFloat("_ZWrite")!=0;
                        // Blended triangles only join the immediately preceding group.
                        foreach(var g in opaque?groups:groups.Skip(Math.Max(0,groups.Count-1)))if(Supported(materials[g.slots[0]])&&Compatible(materials[g.slots[0]],m)){found=g;break;}
                    }
                    if(found==null){found=new Group();groups.Add(found);}found.slots.Add(slot);
                }
                int saving=materials.Length-groups.Count;
                if(saving==0){entries.Add(new Entry{source=source,materials=(Material[])materials.Clone()});return null;}
                foreach(var g in groups){
                    if(g.slots.Count==1){g.material=materials[g.slots[0]];continue;}
                    g.main=ArrayFor(materials,g.slots,"_MainTex",false);g.shade=ArrayFor(materials,g.slots,"_ShadeTexture",false);g.bump=ArrayFor(materials,g.slots,"_BumpMap",true);g.sphere=ArrayFor(materials,g.slots,"_SphereAdd",false);
                    g.material=new Material(materials[g.slots[0]]){name=materials[g.slots[0]].name+" / grouped",shader=shaderGroup,renderQueue=materials[g.slots[0]].renderQueue,enableInstancing=true};owned.Add(g.material);
                    foreach(var pair in new[]{("_GroupMain",g.main),("_GroupShade",g.shade),("_GroupBump",g.bump),("_GroupSphere",g.sphere)})g.material.SetTexture(pair.Item1,pair.Item2);
                    g.material.SetVector("_GroupMainStep",new Vector4(1f/g.main.width,1f/g.main.height,0,0));g.material.SetVector("_GroupBumpStep",new Vector4(1f/g.bump.width,1f/g.bump.height,0,0));g.material.SetVector("_GroupSphereStep",new Vector4(1f/g.sphere.width,1f/g.sphere.height,0,0));
                }
                var positions=source.vertices;var normals=source.normals;var tangents=source.tangents;var originalUv=source.uv;
                var bones=new List<Vector4>();var weights=new List<Vector4>();source.GetUVs(2,bones);source.GetUVs(3,weights);
                var v=new List<Vector3>();var n=new List<Vector3>();var tan=new List<Vector4>();var channels=new List<Vector4>[8];for(int i=0;i<8;i++)channels[i]=new List<Vector4>();var tris=new List<int[]>();
                foreach(var g in groups){var indices=new List<int>();
                    for(int layer=0;layer<g.slots.Count;layer++){
                        int slot=g.slots[layer];var m=materials[slot];var remap=new Dictionary<int,int>();bool grouped=g.slots.Count>1;
                        var main=grouped?Tex(m,"_MainTex"):null;var bump=grouped?Tex(m,"_BumpMap"):null;var sphere=grouped?Tex(m,"_SphereAdd"):null;
                        Color lit=VertexColor(m,"_Color"),shade=VertexColor(m,"_ShadeColor"),emission=VertexColor(m,"_EmissionColor");
                        int mainLayer=grouped?layers[g.main][main]:0,shadeLayer=grouped?layers[g.shade][Tex(m,"_ShadeTexture")]:0;
                        int bumpLayer=grouped?layers[g.bump][bump]:0,sphereLayer=grouped?layers[g.sphere][sphere]:0;
                        // Four-bit indices are decoded in the vertex shader. UV scales retain full precision.
                        shade.a=mainLayer+bumpLayer/16f+sphereLayer/256f;
                        foreach(int index in source.GetTriangles(slot)){
                            if(!remap.TryGetValue(index,out int next)){
                                next=v.Count;remap.Add(index,next);v.Add(positions[index]);n.Add(normals[index]);tan.Add(tangents.Length==positions.Length?tangents[index]:new Vector4(1,0,0,1));
                                channels[0].Add(new Vector4(originalUv[index].x,originalUv[index].y,grouped?(float)main.width/g.main.width:0,grouped?(float)main.height/g.main.height:0));
                                channels[1].Add(grouped?new Vector4((float)bump.width/g.bump.width,(float)bump.height/g.bump.height,(float)sphere.width/g.sphere.width,(float)sphere.height/g.sphere.height):Vector4.zero);
                                channels[2].Add(bones[index]);channels[3].Add(weights[index]);channels[4].Add(lit);channels[5].Add(shade);
                                channels[6].Add(new Vector4(m.GetFloat("_ShadeShift"),m.GetFloat("_ShadeToony"),m.GetFloat("_Cutoff"),m.GetFloat("_BumpScale")));channels[7].Add(new Vector4(emission.r,emission.g,emission.b,shadeLayer));
                            }indices.Add(next);
                        }
                    }tris.Add(indices.ToArray());
                }
                var mesh=new Mesh{name=source.name+" / grouped materials",indexFormat=v.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16};owned.Add(mesh);mesh.SetVertices(v);mesh.SetNormals(n);mesh.SetTangents(tan);for(int i=0;i<8;i++)mesh.SetUVs(i,channels[i]);mesh.subMeshCount=tris.Count;for(int i=0;i<tris.Count;i++)mesh.SetTriangles(tris[i],i,false);mesh.bounds=source.bounds;
                result=new Result{mesh=mesh,materials=groups.Select(g=>g.material).ToArray(),savedSlots=saving};SavedSlots+=saving;
            }catch(Exception ex){Debug.LogWarning("Character material grouping kept original path: "+ex.Message);}
            entries.Add(new Entry{source=source,materials=(Material[])materials.Clone(),result=result});return result;
        }
        public void Dispose(){foreach(var o in owned)if(o){if(o is RenderTexture rt)rt.Release();if(Application.isPlaying)UnityEngine.Object.Destroy(o);else UnityEngine.Object.DestroyImmediate(o);}owned.Clear();entries.Clear();arrays.Clear();layers.Clear();}
    }
}
