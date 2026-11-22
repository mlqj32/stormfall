using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using VRM;

// Imports reviewed PMX interchange only. No downloaded code or MMD scripts run.
public static class PmxCharacterImport
{
    [Serializable] class Bone {public string name;public float[] position;public int parent,grant,flags;public float grantWeight;}
    [Serializable] class Surface {public string name,texture;public float[] diffuse;public int flags;}
    [Serializable] class Source {public string name;public Bone[] bones;public Surface[] materials;}
    const string Root="Assets/ThirdParty/PmxCharacters";
    static Vector3 ReadVector(BinaryReader reader)=>new Vector3(-reader.ReadSingle(),reader.ReadSingle(),-reader.ReadSingle());
    static Vector3 Position(float[] p)=>new Vector3(-p[0],p[1],-p[2]);
    static T Save<T>(T value,string path) where T:UnityEngine.Object
    {var old=AssetDatabase.LoadAssetAtPath<T>(path);if(old){EditorUtility.CopySerialized(value,old);EditorUtility.SetDirty(old);UnityEngine.Object.DestroyImmediate(value);return old;}AssetDatabase.CreateAsset(value,path);return value;}
    public static void Prepare()
    {
        try
        {
            Make("Keqing",'H');
            AssetDatabase.SaveAssets();Debug.Log("PMX_CHARACTER_IMPORT_PASS");
            if(Array.Exists(Environment.GetCommandLineArgs(),s=>s=="-storm-export-lods"))CharacterLodBuild.Export();else EditorApplication.Exit(0);
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
    public static void PrepareRoster()
    {
        try
        {
            string[] names={"Raiden","Ayaka","Yoimiya","Ganyu","YaeMiko"};
            for(int i=0;i<names.Length;i++)
            {
                Make(names[i],(char)('C'+i));AssetDatabase.SaveAssets();
                EditorUtility.UnloadUnusedAssetsImmediate();GC.Collect();
            }
            Debug.Log("HOYOVERSE_ROSTER_IMPORT_PASS newModels=5");CharacterLodBuild.Export();
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
    public static void PrepareExpansion()
    {
        try
        {
            string[] names={"Furina","Navia","Nilou","Shenhe","Kokomi"};
            for(int i=0;i<names.Length;i++)
            {
                Make(names[i],(char)('K'+i));AssetDatabase.SaveAssets();
                EditorUtility.UnloadUnusedAssetsImmediate();GC.Collect();GC.WaitForPendingFinalizers();
            }
            Debug.Log("HOYOVERSE_EXPANSION_IMPORT_PASS newModels=5");CharacterLodBuild.Export();
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
    public static void PrepareFemaleReplacements()
    {
        try
        {
            string[] names={"Shenhe","Kokomi"};
            for(int i=0;i<names.Length;i++)
            {
                Make(names[i],(char)('N'+i));AssetDatabase.SaveAssets();
                EditorUtility.UnloadUnusedAssetsImmediate();GC.Collect();GC.WaitForPendingFinalizers();
            }
            // Loose Resources assets ship even when no catalog refers to them.
            // Retire the old male LODs outside Resources, preserving source data.
            foreach(string previous in new[]{"Zhongli","Kazuha"})
            {
                string prepared=Root+"/"+previous+"/Prepared";
                string guid=AssetDatabase.AssetPathToGUID(prepared+"/HumanoidMesh.asset");
                if(string.IsNullOrEmpty(guid))continue;
                string retired=prepared+"/RetiredLOD";Directory.CreateDirectory(retired);AssetDatabase.Refresh();
                for(int level=1;level<=2;level++)
                {
                    string file=guid+"-"+level+".asset",path="Assets/Resources/Stormfall/CharacterLods/"+file;
                    if(!File.Exists(path))continue;
                    string error=AssetDatabase.MoveAsset(path,retired+"/"+file);if(!string.IsNullOrEmpty(error))throw new Exception(error);
                }
            }
            AssetDatabase.SaveAssets();Debug.Log("FEMALE_REPLACEMENTS_IMPORT_PASS newModels=2 retiredMaleModels=2");CharacterLodBuild.Export();
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
    public static void PrepareYouthfulReplacements()
    {
        try
        {
            foreach(var replacement in new[]{("Barbara",'B'),("Kokomi",'O')})
            {
                Make(replacement.Item1,replacement.Item2);AssetDatabase.SaveAssets();
                EditorUtility.UnloadUnusedAssetsImmediate();GC.Collect();GC.WaitForPendingFinalizers();
            }
            RetireReplacedLods();
            AssetDatabase.SaveAssets();Debug.Log("YOUTHFUL_REPLACEMENTS_IMPORT_PASS newModels=2 retiredModels=2");CharacterLodBuild.Export();
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
    public static void FinalizeYouthfulLods()
    {
        try{RetireReplacedLods();CharacterLodBuild.Import();}
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
    public static void PrepareGenshinReplacements()
    {
        try
        {
            foreach(var replacement in new[]{("Kirara",'I'),("Layla",'J')})
            {
                Make(replacement.Item1,replacement.Item2);AssetDatabase.SaveAssets();
                EditorUtility.UnloadUnusedAssetsImmediate();GC.Collect();GC.WaitForPendingFinalizers();
            }
            RetireReplacedLods();
            Debug.Log("GENSHIN_REPLACEMENTS_IMPORT_PASS newModels=2 retiredModels=2");CharacterLodBuild.Export();
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
    static void RetireReplacedLods()
    {
            // Include extracted meshes: their GUIDs differ from the original FBX.
            foreach(string source in Stormfall.FemaleRosterGuard.ReplacedSourcePaths)
            {
                string guid=AssetDatabase.AssetPathToGUID(source);
                if(string.IsNullOrEmpty(guid))throw new Exception("Missing retired source: "+source);
                string retired=Path.GetDirectoryName(source).Replace('\\','/')+"/RetiredLOD";
                Directory.CreateDirectory(retired);AssetDatabase.Refresh();
                foreach(string path in Directory.GetFiles("Assets/Resources/Stormfall/CharacterLods",guid+"-*.asset"))
                {
                    string error=AssetDatabase.MoveAsset(path.Replace('\\','/'),retired+"/"+Path.GetFileName(path));
                    if(!string.IsNullOrEmpty(error))throw new Exception(error);
                }
            }
            AssetDatabase.SaveAssets();
    }
    static void Make(string character,char slot)
    {
        string folder=Root+"/"+character,output=folder+"/Prepared";Directory.CreateDirectory(output);AssetDatabase.Refresh();
        var source=JsonUtility.FromJson<Source>(File.ReadAllText(folder+"/source.json"));
        var root=new GameObject(character+"_OfficialMMD");var bones=new Transform[source.bones.Length];
        for(int i=0;i<bones.Length;i++){bones[i]=new GameObject(i.ToString("D3")+"_"+source.bones[i].name).transform;bones[i].SetParent(root.transform);bones[i].position=Position(source.bones[i].position);}
        for(int i=0;i<bones.Length;i++)if(source.bones[i].parent>=0)bones[i].SetParent(bones[source.bones[i].parent],true);
        for(int i=0;i<bones.Length;i++)
        {
            var definition=source.bones[i];
            if(definition.grant>=0&&Mathf.Abs(definition.grantWeight-1)<.0001f&&definition.name.EndsWith("D")&&!bones[definition.grant].IsChildOf(bones[i]))bones[i].SetParent(bones[definition.grant],true);
        }
        var mapped=new Dictionary<HumanBodyBones,Transform>();
        void Map(HumanBodyBones id,params string[] names)
        {
            foreach(string name in names){int index=Array.FindIndex(source.bones,b=>b.name==name);if(index>=0){mapped[id]=bones[index];return;}}
            if((int)id< (int)HumanBodyBones.LeftToes)throw new Exception("Missing Humanoid bone "+id+" in "+character);
        }
        Map(HumanBodyBones.Hips,"下半身","腰");Map(HumanBodyBones.Spine,"上半身");Map(HumanBodyBones.Chest,"上半身2");Map(HumanBodyBones.Neck,"首");Map(HumanBodyBones.Head,"頭","头");
        mapped[HumanBodyBones.Spine].SetParent(mapped[HumanBodyBones.Hips],true);
        foreach(bool left in new[]{true,false})
        {
            string side=left?"左":"右",suffix=left?"L":"R",prefix=left?"Left":"Right";
            void Side(string id,params string[] aliases)=>Map((HumanBodyBones)Enum.Parse(typeof(HumanBodyBones),prefix+id),aliases);
            Side("Shoulder",side+"肩","肩"+suffix);Side("UpperArm",side+"腕","腕"+suffix);Side("LowerArm",side+"ひじ","ひじ"+suffix);Side("Hand",side+"手首","手首"+suffix);
            Side("UpperLeg",side+"足","足"+suffix);Side("LowerLeg",side+"ひざ","ひざ"+suffix);Side("Foot",side+"足首","足首"+suffix);Side("Toes",side+"つま先","つま先"+suffix,side+"足先EX");
            Side("Eye",side+"目","目"+suffix);
            string[] fingers={"Thumb","Index","Middle","Ring","Little"},japanese={"親指","人指","中指","薬指","小指"},joints={"Proximal","Intermediate","Distal"};
            for(int f=0;f<5;f++)for(int j=0;j<3;j++)
            {int n=f==0?j:j+1;string full="０１２３"[n].ToString();Side(fingers[f]+joints[j],side+japanese[f]+full,side+japanese[f]+n,japanese[f]+full+suffix,japanese[f]+n+suffix);}
        }
        float scale=1.58f/mapped[HumanBodyBones.Head].position.y;
        // PMX twist helpers rely on MMD append-rotation evaluation. Unity Humanoid
        // does not evaluate those grants; use the corresponding limb's skin transform.
        foreach(bool left in new[]{true,false})
        {
            var upper=mapped[left?HumanBodyBones.LeftUpperArm:HumanBodyBones.RightUpperArm];
            var lower=mapped[left?HumanBodyBones.LeftLowerArm:HumanBodyBones.RightLowerArm];
            var hand=mapped[left?HumanBodyBones.LeftHand:HumanBodyBones.RightHand];
            lower.SetParent(upper,true);hand.SetParent(lower,true);
        }
        int SkinBone(int index)
        {
            string name=source.bones[index].name;
            if(name.Contains("腕捩"))return Array.IndexOf(bones,mapped[name.StartsWith("左")?HumanBodyBones.LeftUpperArm:HumanBodyBones.RightUpperArm]);
            if(name.Contains("手捩"))return Array.IndexOf(bones,mapped[name.StartsWith("左")?HumanBodyBones.LeftLowerArm:HumanBodyBones.RightLowerArm]);
            return index;
        }
        var mesh=new Mesh{name=character+" full skin",indexFormat=IndexFormat.UInt32};
        var renderer=new GameObject("Character skin").AddComponent<SkinnedMeshRenderer>();renderer.transform.SetParent(root.transform,false);renderer.bones=bones;renderer.rootBone=mapped[HumanBodyBones.Hips];renderer.updateWhenOffscreen=false;
        var materials=new List<Material>();var groups=new Dictionary<string,int>();var groupIndices=new List<List<int>>();
        int MaterialIndex(Surface surface)
        {
            string key=surface.texture+"|"+string.Join(",",surface.diffuse);
            if(groups.TryGetValue(key,out var existing))return existing;
            var mat=new Material(Shader.Find("VRM/MToon")){name=character+" "+surface.name};
            if(!string.IsNullOrEmpty(surface.texture))
            {
                string path=folder+"/"+surface.texture.Replace('\\','/');var importer=(TextureImporter)AssetImporter.GetAtPath(path);
                if(!importer)throw new Exception("Missing texture "+path);
                importer.maxTextureSize=2048;importer.mipmapEnabled=true;importer.anisoLevel=8;importer.alphaIsTransparency=true;importer.textureCompression=TextureImporterCompression.CompressedHQ;importer.SaveAndReimport();
                var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(path);mat.SetTexture("_MainTex",texture);mat.SetTexture("_ShadeTexture",texture);
            }
            mat.SetColor("_Color",new Color(surface.diffuse[0],surface.diffuse[1],surface.diffuse[2],surface.diffuse[3]));mat.SetColor("_ShadeColor",new Color(.8f,.8f,.8f));
            mat.SetFloat("_CullMode",0);mat.SetFloat("_OutlineWidthMode",0);mat.SetFloat("_BlendMode",1);mat.SetFloat("_Cutoff",.45f);
            Type.GetType("MToon.Utils, MToon",true).GetMethod("ValidateProperties").Invoke(null,new object[]{mat,true});
            int index=materials.Count;materials.Add(Save(mat,output+"/Material-"+index+".mat"));groups[key]=index;groupIndices.Add(new List<int>());return index;
        }
        using(var reader=new BinaryReader(File.OpenRead(folder+"/mesh.bytes")))
        {
            int count=reader.ReadInt32();var positions=new Vector3[count];var normals=new Vector3[count];var uv=new Vector2[count];var weights=new BoneWeight[count];
            for(int i=0;i<count;i++)
            {
                positions[i]=ReadVector(reader);normals[i]=ReadVector(reader);uv[i]=new Vector2(reader.ReadSingle(),1-reader.ReadSingle());
                weights[i]=new BoneWeight{boneIndex0=reader.ReadInt32(),boneIndex1=reader.ReadInt32(),boneIndex2=reader.ReadInt32(),boneIndex3=reader.ReadInt32(),weight0=reader.ReadSingle(),weight1=reader.ReadSingle(),weight2=reader.ReadSingle(),weight3=reader.ReadSingle()};
                var weight=weights[i];weight.boneIndex0=SkinBone(weight.boneIndex0);weight.boneIndex1=SkinBone(weight.boneIndex1);weight.boneIndex2=SkinBone(weight.boneIndex2);weight.boneIndex3=SkinBone(weight.boneIndex3);weights[i]=weight;
            }
            mesh.vertices=positions;mesh.normals=normals;mesh.uv=uv;mesh.boneWeights=weights;mesh.bindposes=bones.Select(b=>b.worldToLocalMatrix*root.transform.localToWorldMatrix).ToArray();
            int subsets=reader.ReadInt32();if(subsets!=source.materials.Length)throw new Exception("Submesh mismatch");
            for(int i=0;i<subsets;i++){int group=MaterialIndex(source.materials[i]),length=reader.ReadInt32();for(int j=0;j<length;j++)groupIndices[group].Add(reader.ReadInt32());}
            mesh.subMeshCount=groupIndices.Count;for(int i=0;i<groupIndices.Count;i++)mesh.SetTriangles(groupIndices[i],i,false);
            int morphs=reader.ReadInt32();for(int i=0;i<morphs;i++)
            {
                string name=System.Text.Encoding.UTF8.GetString(reader.ReadBytes(reader.ReadInt32()));var delta=new Vector3[count];int changed=reader.ReadInt32();
                for(int j=0;j<changed;j++){int vertex=reader.ReadInt32();delta[vertex]=ReadVector(reader);}
                mesh.AddBlendShapeFrame(name,100,delta,null,null);
            }
        }
        mesh.RecalculateBounds();renderer.sharedMesh=mesh;renderer.sharedMaterials=materials.ToArray();
        // AvatarBuilder expects a true T-pose. The PMX is authored with upper arms
        // angled down; merely assigning an avatar makes that angle persist in every
        // retargeted clip and pushes the hands through the torso.
        foreach(bool left in new[]{true,false})
        {
            var upper=mapped[left?HumanBodyBones.LeftUpperArm:HumanBodyBones.RightUpperArm];
            var lower=mapped[left?HumanBodyBones.LeftLowerArm:HumanBodyBones.RightLowerArm];
            var hand=mapped[left?HumanBodyBones.LeftHand:HumanBodyBones.RightHand];
            Vector3 outward=left?Vector3.left:Vector3.right;
            upper.rotation=Quaternion.FromToRotation(lower.position-upper.position,outward)*upper.rotation;
            lower.rotation=Quaternion.FromToRotation(hand.position-lower.position,outward)*lower.rotation;
        }
        // Bake skinning on the CPU before rebinding. This must also work in a
        // headless importer, where a renderer can retain its previous skin buffer.
        var transforms=bones.Select((bone,i)=>bone.localToWorldMatrix*mesh.bindposes[i]).ToArray();
        var skinWeights=mesh.boneWeights;
        Vector3 SkinVector(Vector3 v,int vertex,bool point)
        {
            var b=skinWeights[vertex];
            Vector3 Apply(int i)=>point?transforms[i].MultiplyPoint3x4(v):transforms[i].MultiplyVector(v);
            return Apply(b.boneIndex0)*b.weight0+Apply(b.boneIndex1)*b.weight1+Apply(b.boneIndex2)*b.weight2+Apply(b.boneIndex3)*b.weight3;
        }
        mesh.vertices=mesh.vertices.Select((v,i)=>SkinVector(v,i,true)*scale).ToArray();
        mesh.normals=mesh.normals.Select((v,i)=>SkinVector(v,i,false).normalized).ToArray();
        var morphNames=new List<string>();var morphDeltas=new List<Vector3[]>();
        for(int i=0;i<mesh.blendShapeCount;i++)
        {
            var delta=new Vector3[mesh.vertexCount];mesh.GetBlendShapeFrameVertices(i,0,delta,null,null);
            morphNames.Add(mesh.GetBlendShapeName(i));morphDeltas.Add(delta.Select((v,j)=>SkinVector(v,j,false)*scale).ToArray());
        }
        mesh.ClearBlendShapes();for(int i=0;i<morphNames.Count;i++)mesh.AddBlendShapeFrame(morphNames[i],100,morphDeltas[i],null,null);
        var hierarchy=root.GetComponentsInChildren<Transform>().Where(t=>t!=root.transform).ToArray();
        var positionsByBone=hierarchy.ToDictionary(t=>t,t=>t.position*scale);
        foreach(var bone in hierarchy){bone.rotation=Quaternion.identity;bone.position=positionsByBone[bone];}
        mesh.bindposes=bones.Select(b=>b.worldToLocalMatrix*renderer.transform.localToWorldMatrix).ToArray();mesh.RecalculateBounds();
        var description=new HumanDescription{human=mapped.Select(pair=>new HumanBone{humanName=HumanTrait.BoneName[(int)pair.Key],boneName=pair.Value.name,limit=new HumanLimit{useDefaultValues=true}}).ToArray(),skeleton=root.GetComponentsInChildren<Transform>().Select(t=>new SkeletonBone{name=t.name,position=t.localPosition,rotation=t.localRotation,scale=t.localScale}).ToArray(),upperArmTwist=.5f,lowerArmTwist=.5f,upperLegTwist=.5f,lowerLegTwist=.5f,armStretch=.05f,legStretch=.05f,feetSpacing=0,hasTranslationDoF=false};
        var animator=root.AddComponent<Animator>();animator.avatar=AvatarBuilder.BuildHumanAvatar(root,description);
        if(!animator.avatar.isValid||!animator.avatar.isHuman)throw new Exception("Invalid Humanoid "+character);
        renderer.sharedMesh=Save(mesh,output+"/HumanoidMesh.asset");animator.avatar=Save(animator.avatar,output+"/HumanoidAvatar.asset");
        AssetDatabase.SaveAssets();
        var hair=bones.Where(t=>t.childCount>0&&(t.name.Contains("发")||t.name.Contains("髪"))).ToList();hair=hair.Where(t=>!hair.Any(parent=>parent!=t&&t.IsChildOf(parent))).ToList();
        if(hair.Count>0){var spring=root.AddComponent<VRMSpringBone>();spring.RootBones=hair;spring.m_stiffnessForce=4;spring.m_dragForce=.85f;spring.m_gravityPower=.06f;spring.m_hitRadius=.02f;spring.ColliderGroups=Array.Empty<VRMSpringBoneColliderGroup>();}
        var bounds=renderer.sharedMesh.bounds;bounds.Expand(bounds.size*.25f);renderer.localBounds=bounds;
        new GameObject(character+"_OfficialMMD").transform.SetParent(root.transform,false);
        PrefabUtility.SaveAsPrefabAsset(root,"Assets/Resources/Stormfall/Characters/AnimeFemale_"+slot+".prefab");
        Debug.Log("PMX_CHARACTER_READY name="+character+" bones="+bones.Length+" materials="+materials.Count+" vertices="+renderer.sharedMesh.vertexCount+" morphs="+renderer.sharedMesh.blendShapeCount+" head="+animator.GetBoneTransform(HumanBodyBones.Head).position);
        UnityEngine.Object.DestroyImmediate(root);
    }
}
