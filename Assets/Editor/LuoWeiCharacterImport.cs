using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using VRM;
using Stormfall;

public static class LuoWeiCharacterImport
{
    const string Root="Assets/Art/LuoWei";
    const string Model=Root+"/LuoWei_Rigged.fbx";
    public const string Prefab="Assets/Resources/Stormfall/Characters/AnimeFemale_P.prefab";
    public static void Prepare()
    {
        try
        {
            AssetDatabase.Refresh();Directory.CreateDirectory(Root+"/Prepared");AssetDatabase.Refresh();
            var texture=(TextureImporter)AssetImporter.GetAtPath(Root+"/LuoWei_Color.png");
            texture.maxTextureSize=4096;texture.mipmapEnabled=true;texture.anisoLevel=8;texture.alphaSource=TextureImporterAlphaSource.None;
            texture.textureCompression=TextureImporterCompression.CompressedHQ;texture.SaveAndReimport();
            var atlas=Material("Illustration",AssetDatabase.LoadAssetAtPath<Texture2D>(Root+"/LuoWei_Color.png"),Color.white);
            var sleeve=Material("InnerSleeve",null,new Color(.94f,.96f,1));
            var importer=(ModelImporter)AssetImporter.GetAtPath(Model);
            importer.isReadable=true;importer.importAnimation=false;importer.optimizeGameObjects=false;importer.importCameras=false;importer.importLights=false;
            importer.meshCompression=ModelImporterMeshCompression.Off;importer.animationType=ModelImporterAnimationType.Generic;importer.SaveAndReimport();
            var source=AssetDatabase.LoadAssetAtPath<GameObject>(Model);
            var transforms=source.GetComponentsInChildren<Transform>(true);
            var human=transforms.Where(t=>Enum.TryParse<HumanBodyBones>(t.name,out var bone)&&bone!=HumanBodyBones.LastBone)
                .Select(t=>new HumanBone{boneName=t.name,humanName=HumanTrait.BoneName[(int)Enum.Parse<HumanBodyBones>(t.name)],limit=new HumanLimit{useDefaultValues=true}}).ToArray();
            var description=new HumanDescription {
                human=human,skeleton=transforms.Select(t=>new SkeletonBone{name=t.name,position=t.localPosition,rotation=t.localRotation,scale=t.localScale}).ToArray(),
                upperArmTwist=.5f,lowerArmTwist=.5f,upperLegTwist=.5f,lowerLegTwist=.5f,armStretch=.03f,legStretch=.03f,feetSpacing=0,hasTranslationDoF=false
            };
            importer.humanDescription=description;importer.animationType=ModelImporterAnimationType.Human;
            importer.avatarSetup=ModelImporterAvatarSetup.CreateFromThisModel;importer.SaveAndReimport();
            source=AssetDatabase.LoadAssetAtPath<GameObject>(Model);
            var instance=UnityEngine.Object.Instantiate(source);instance.name="LuoWei_UserProvided";
            var animator=instance.GetComponent<Animator>();
            if(!animator||!animator.avatar||!animator.avatar.isHuman||!animator.avatar.isValid)throw new Exception("LuoWei Humanoid import failed");
            foreach(var renderer in instance.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                renderer.sharedMaterials=renderer.sharedMaterials.Select(m=>m&&m.name.Contains("InnerSleeve")?sleeve:atlas).ToArray();
            float head=instance.transform.InverseTransformPoint(animator.GetBoneTransform(HumanBodyBones.Head).position).y;
            instance.transform.localScale*=1.58f/head;
            VRMBoneNormalizer.Execute(instance,true,false);
            animator=instance.GetComponent<Animator>();
            var skins=instance.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var full=skins.Single(r=>r.name=="LuoWei_Body");
            var medium=skins.Single(r=>r.name=="LuoWei_LOD1");var far=skins.Single(r=>r.name=="LuoWei_LOD2");
            full.sharedMesh=Save(full.sharedMesh,Root+"/Prepared/FullSkin.asset");
            var mid=Save(medium.sharedMesh,Root+"/Prepared/MediumSkin.asset");var low=Save(far.sharedMesh,Root+"/Prepared/FarSkin.asset");
            animator.avatar=Save(animator.avatar,Root+"/Prepared/HumanoidAvatar.asset");
            // All LODs must use exactly the full skin's bone order.
            AlignBones(mid,medium.bones,full.bones);AlignBones(low,far.bones,full.bones);
            UnityEngine.Object.DestroyImmediate(medium.gameObject);UnityEngine.Object.DestroyImmediate(far.gameObject);
            full.updateWhenOffscreen=false;var bounds=full.sharedMesh.bounds;bounds.Expand(new Vector3(.7f,.5f,.7f));full.localBounds=bounds;
            var catalog=Resources.Load<CharacterLodCatalog>("Stormfall/CharacterLods/Catalog");
            if(!catalog)throw new Exception("Missing existing character LOD catalog");
            catalog.entries.RemoveAll(e=>e.source&&AssetDatabase.GetAssetPath(e.source).StartsWith(Root+"/"));
            catalog.entries.Add(new CharacterLodCatalog.Entry{source=full.sharedMesh,medium=mid,far=low});EditorUtility.SetDirty(catalog);
            var all=instance.GetComponentsInChildren<Transform>();
            var chest=animator.GetBoneTransform(HumanBodyBones.Chest);
            var collider=chest.gameObject.AddComponent<VRMSpringBoneColliderGroup>();
            collider.Colliders=new[]{new VRMSpringBoneColliderGroup.SphereCollider{Offset=new Vector3(0,-.10f,0),Radius=.13f}};
            // Long front strands reach the skirt. A chest-only collider leaves
            // their tips free to pass through the waist during locomotion.
            var hips=animator.GetBoneTransform(HumanBodyBones.Hips);
            var waistCollider=hips.gameObject.AddComponent<VRMSpringBoneColliderGroup>();
            waistCollider.Colliders=new[]{new VRMSpringBoneColliderGroup.SphereCollider{Offset=new Vector3(0,-.045f,0),Radius=.225f}};
            var spring=instance.AddComponent<VRMSpringBone>();spring.m_comment="LuoWei long hair";
            spring.RootBones=all.Where(t=>t.name=="HairLeft0"||t.name=="HairRight0"||t.name=="HairBack0").ToList();
            spring.m_stiffnessForce=2.8f;spring.m_dragForce=.86f;spring.m_gravityPower=.06f;spring.m_hitRadius=.025f;
            spring.ColliderGroups=new[]{collider,waistCollider};spring.m_center=instance.transform;
            var skirt=instance.AddComponent<LuoWeiSkirtMotion>();skirt.hips=animator.GetBoneTransform(HumanBodyBones.Hips);
            skirt.leftThigh=animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);skirt.leftKnee=animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            skirt.rightThigh=animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);skirt.rightKnee=animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            skirt.panels=Enumerable.Range(0,8).Select(i=>all.Single(t=>t.name=="Skirt"+i)).ToArray();skirt.rest=skirt.panels.Select(t=>t.localRotation).ToArray();
            new GameObject("LuoWei_UserProvided").transform.SetParent(instance.transform,false);
            int vertices=full.sharedMesh.vertexCount;
            PrefabUtility.SaveAsPrefabAsset(instance,Prefab);UnityEngine.Object.DestroyImmediate(instance);
            AssetDatabase.SaveAssets();FemaleRosterGuard.Validate();MainAnimationGuard.Validate();
            Debug.Log("LUOWEI_IMPORT_PASS humanoid=true originalMainAnimations=true roster="+CharacterRoster.Names.Length+" vertices="+vertices);
            EditorApplication.Exit(0);
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
    static void AlignBones(Mesh mesh,Transform[] source,Transform[] target)
    {
        int[] map=source.Select(b=>Array.FindIndex(target,t=>t==b)).ToArray();if(map.Any(i=>i<0))throw new Exception("LOD bone mismatch");
        mesh.boneWeights=mesh.boneWeights.Select(w=>{w.boneIndex0=map[w.boneIndex0];w.boneIndex1=map[w.boneIndex1];w.boneIndex2=map[w.boneIndex2];w.boneIndex3=map[w.boneIndex3];return w;}).ToArray();
        var original=mesh.bindposes;var poses=new Matrix4x4[target.Length];for(int i=0;i<map.Length;i++)poses[map[i]]=original[i];mesh.bindposes=poses;EditorUtility.SetDirty(mesh);
    }
    static Material Material(string name,Texture2D tex,Color color)
    {
        var mat=new Material(Shader.Find("VRM/MToon")){name="LuoWei "+name};
        mat.SetTexture("_MainTex",tex);mat.SetTexture("_ShadeTexture",tex);mat.SetColor("_Color",color);mat.SetColor("_ShadeColor",new Color(.87f,.82f,.88f));
        mat.SetFloat("_CullMode",0);mat.SetFloat("_BlendMode",0);mat.SetFloat("_OutlineWidthMode",0);mat.SetFloat("_ShadeToony",.8f);
        Type.GetType("MToon.Utils, MToon",true).GetMethod("ValidateProperties").Invoke(null,new object[]{mat,true});
        return Save(mat,Root+"/Prepared/"+name+".mat");
    }
    static T Save<T>(T value,string path) where T:UnityEngine.Object
    {var old=AssetDatabase.LoadAssetAtPath<T>(path);if(old){EditorUtility.CopySerialized(value,old);EditorUtility.SetDirty(old);UnityEngine.Object.DestroyImmediate(value);return old;}AssetDatabase.CreateAsset(value,path);return value;}
}
