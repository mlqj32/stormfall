using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using VRM;

public static class GithubCharacterImport
{
    const string Source="Assets/ThirdParty/GithubCharacters";
    public static void Prepare()
    {
        try
        {
            foreach(string path in Directory.GetFiles(Source,"*.png",SearchOption.AllDirectories))
            {var t=(TextureImporter)AssetImporter.GetAtPath(path);t.maxTextureSize=2048;t.mipmapEnabled=true;t.anisoLevel=8;t.alphaIsTransparency=true;t.textureCompression=TextureImporterCompression.CompressedHQ;t.SaveAndReimport();}
            Make("HuTao","HuTao@Base.fbx",'A',new[]{"面","发","服"},new[]{"面","发","服"});
            Make("Acheron","ahceron.fbx",'B',new[]{"emoji","hair","outfit","outfit_metal","outfit_skin","skin_face"},new[]{"emoji","hair","outfit","outfit","outfit","skin_face"});
            var library=ScriptableObject.CreateInstance<Stormfall.LocomotionClipSet>();
            library.idle=Clip("HumanoidIdle");library.run=Clip("HumanoidRun");library.walk=library.run;
            const string dest="Assets/Resources/Stormfall/Locomotion.asset";
            var old=AssetDatabase.LoadAssetAtPath<Stormfall.LocomotionClipSet>(dest);if(old){EditorUtility.CopySerialized(library,old);UnityEngine.Object.DestroyImmediate(library);}else AssetDatabase.CreateAsset(library,dest);
            AssetDatabase.SaveAssets();Debug.Log("GITHUB_CHARACTER_PREPARE_PASS models=2 locomotionClips=3");
            if(Array.Exists(Environment.GetCommandLineArgs(),s=>s=="-storm-export-lods"))CharacterLodBuild.Export();else EditorApplication.Exit(0);
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
    public static void PrepareAdditional()
    {
        try
        {
            Make("Firefly","Art_Firefly_00.fbx",'I',new[]{"Firefly_00_Mat_Body1_D","Firefly_00_Mat_Body1_S","Firefly_00_Mat_Body2_Trans","Firefly_Mat_Face","Mat_EyeShadow","Mat_FaceMask","Firefly_Mat_Hair","Sam_00_Mat_Weapon1"},new[]{"Avatar_Firefly_00_Body_Color_A_L","Avatar_Firefly_00_Body_Color_A_L","Avatar_Firefly_00_Body_Color_A_L","Avatar_Firefly_00_Face_Color","Avatar_Firefly_00_Face_Color","Avatar_Firefly_00_Face_Color","Avatar_Firefly_00_Hair_Color","Avatar_Sam_00_Weapon_Color_A"});
            Make("FuXuan","Art_FuXuan_00.fbx",'J',new[]{"FuXuan_00_Mat_Body1","FuXuan_00_Mat_Body2","FuXuan_Mat_Face","Mat_EyeShadow","Mat_FaceMask","FuXuan_Mat_Hair","FuXuan_00_Mat_Weapon"},new[]{"Avatar_FuXuan_00_Body1_Color","Avatar_FuXuan_00_Body2_Color","Avatar_FuXuan_00_Face_Color","Avatar_FuXuan_00_Face_Color","Avatar_FuXuan_00_Face_Color","Avatar_FuXuan_00_Hair_Color","Avatar_FuXuan_00_Weapon_Color"});
            AssetDatabase.SaveAssets();Debug.Log("ADDITIONAL_CHARACTER_PREPARE_PASS");CharacterLodBuild.Export();
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
    public static void TuneAdditionalMaterials()
    {
        try
        {
            foreach(string character in new[]{"Firefly","FuXuan"})
                foreach(string path in Directory.GetFiles(Source+"/"+character+"/Prepared","Material-*.mat"))
                {
                    var material=AssetDatabase.LoadAssetAtPath<Material>(path);
                    // HSR diffuse alpha stores material data, not body/face coverage.
                    material.SetFloat("_BlendMode",0);material.SetColor("_Color",Color.white);
                    Type.GetType("MToon.Utils, MToon",true).GetMethod("ValidateProperties").Invoke(null,new object[]{material,true});
                    EditorUtility.SetDirty(material);
                }
            AssetDatabase.SaveAssets();MapCycleCharacterCheck.Run();
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
    static void HangRibbons(GameObject instance)
    {
        foreach(var existing in instance.GetComponents<VRMSpringBone>())if(existing.m_comment=="Hanging clothing ribbons")UnityEngine.Object.DestroyImmediate(existing);
        var ribbons=instance.GetComponentsInChildren<Transform>().Where(t=>t.name.StartsWith("Ribbon")&&t.childCount>0&&!t.parent.name.StartsWith("Ribbon")).ToList();
        var chest=instance.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Chest);
        foreach(var ribbon in ribbons)
        {
            // Clothing hangs from the torso; retargeting the upper arm must not
            // rotate the whole tassel horizontally when the arm drops from T-pose.
            ribbon.SetParent(chest,true);
            var direction=ribbon.GetChild(0).position-ribbon.position;
            if(direction.sqrMagnitude<.00001f)continue;
            var hanging=new Vector3(Mathf.Sign(ribbon.position.x)*.12f,-1,-.12f).normalized;
            ribbon.rotation=Quaternion.FromToRotation(direction,hanging)*ribbon.rotation;
        }
        if(ribbons.Count>0)
        {
            var spring=instance.AddComponent<VRMSpringBone>();spring.m_comment="Hanging clothing ribbons";spring.RootBones=ribbons;
            spring.m_stiffnessForce=1.2f;spring.m_dragForce=.85f;spring.m_gravityPower=.12f;spring.ColliderGroups=Array.Empty<VRMSpringBoneColliderGroup>();
        }
    }
    public static void TuneAdditionalRibbons()
    {
        try
        {
            string path="Assets/Resources/Stormfall/Characters/AnimeFemale_J.prefab";var root=PrefabUtility.LoadPrefabContents(path);
            HangRibbons(root);PrefabUtility.SaveAsPrefabAsset(root,path);PrefabUtility.UnloadPrefabContents(root);
            AssetDatabase.SaveAssets();MapCycleCharacterCheck.Run();
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
    public static void InspectAdditional()
    {
        try
        {
            var rows=new List<string>();
            foreach(string name in new[]{"Firefly","FuXuan"})
            {
                string path=Source+"/"+name+"/Art_"+name+"_00.fbx";
                var importer=(ModelImporter)AssetImporter.GetAtPath(path);importer.isReadable=true;importer.animationType=ModelImporterAnimationType.Human;importer.avatarSetup=ModelImporterAvatarSetup.CreateFromThisModel;importer.SaveAndReimport();
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);var animator=prefab.GetComponent<Animator>();
                rows.Add(name+" humanoid="+(animator&&animator.avatar&&animator.avatar.isHuman&&animator.avatar.isValid));
                foreach(var renderer in prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))rows.Add("MESH "+renderer.name+" triangles="+renderer.sharedMesh.triangles.Length/3+" materials="+string.Join(",",renderer.sharedMaterials.Select(m=>m?m.name:"NULL")));
                File.WriteAllLines("Validation/MapCycle/"+name+"-bones.txt",prefab.GetComponentsInChildren<Transform>().Select(t=>t.name+" parent="+(t.parent?t.parent.name:"ROOT")));
            }
            File.WriteAllLines("Validation/MapCycle/additional-inspection.txt",rows);Debug.Log(string.Join("\n",rows));EditorApplication.Exit(0);
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
    static AnimationClip Clip(string name)=>AssetDatabase.LoadAllAssetsAtPath(Source+"/Locomotion/"+name+".fbx").OfType<AnimationClip>().First(c=>!c.name.StartsWith("__"));
    static void Make(string name,string file,char slot,string[] materialNames,string[] textures)
    {
        string folder=Source+"/"+name,path=folder+"/"+file,output=folder+"/Prepared";Directory.CreateDirectory(output);AssetDatabase.Refresh();
        var importer=(ModelImporter)AssetImporter.GetAtPath(path);
        for(int i=0;i<materialNames.Length;i++)
        {
            var mat=new Material(Shader.Find("VRM/MToon")){name=name+" "+materialNames[i]};var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(folder+"/"+textures[i]+".png");
            if(!tex)throw new Exception("Missing character texture "+textures[i]);
            mat.SetTexture("_MainTex",tex);mat.SetTexture("_ShadeTexture",tex);mat.SetColor("_Color",Color.white);mat.SetColor("_ShadeColor",new Color(.8f,.8f,.8f));mat.SetFloat("_CullMode",0);mat.SetFloat("_OutlineWidthMode",0);mat.SetFloat("_BlendMode",1);mat.SetFloat("_Cutoff",.45f);Type.GetType("MToon.Utils, MToon",true).GetMethod("ValidateProperties").Invoke(null,new object[]{mat,true});
            if(name=="Firefly"||name=="FuXuan")
            {
                // Their diffuse alpha is a shader data mask; these surfaces are opaque.
                // Face_Mask is removed and EyeShadow geometry is emptied below.
                mat.SetFloat("_BlendMode",0);
                Type.GetType("MToon.Utils, MToon",true).GetMethod("ValidateProperties").Invoke(null,new object[]{mat,true});
            }
            string materialPath=output+"/Material-"+i+".mat";var old=AssetDatabase.LoadAssetAtPath<Material>(materialPath);if(old){EditorUtility.CopySerialized(mat,old);UnityEngine.Object.DestroyImmediate(mat);mat=old;}else AssetDatabase.CreateAsset(mat,materialPath);
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material),materialNames[i]),mat);
        }
        importer.isReadable=true;importer.SaveAndReimport();var source=AssetDatabase.LoadAssetAtPath<GameObject>(path);var instance=UnityEngine.Object.Instantiate(source);instance.name=name+"_Github";
        if(name=="Firefly"||name=="FuXuan")foreach(var renderer in instance.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if(renderer.name=="Weapon"||renderer.name=="Face_Mask"){UnityEngine.Object.DestroyImmediate(renderer.gameObject);continue;}
            // The game's shader-only face shadow masks are not visible facial surfaces.
            var materials=renderer.sharedMaterials;var original=renderer.sharedMesh;bool copied=false;
            for(int sub=0;sub<materials.Length;sub++)if(materials[sub].name.Contains("EyeShadow"))
            {if(!copied){renderer.sharedMesh=UnityEngine.Object.Instantiate(original);copied=true;}renderer.sharedMesh.SetTriangles(Array.Empty<int>(),sub);}
        }
        var animator=instance.GetComponent<Animator>();if(!animator||!animator.avatar||!animator.avatar.isValid||!animator.avatar.isHuman)throw new Exception("Invalid Humanoid "+name);
        float stature=animator.GetBoneTransform(HumanBodyBones.Head).position.y-instance.transform.position.y;
        if(stature<=.01f)throw new Exception("Invalid source character units "+name);
        instance.transform.localScale*=1.58f/stature;
        VRMBoneNormalizer.Execute(instance,true,false);
        animator=instance.GetComponent<Animator>();
        MergeStaticSkinParts(instance);
        // Persist normalized meshes individually so offline LOD identities remain unique.
        int index=0;foreach(var r in instance.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {r.sharedMesh=Save(r.sharedMesh,output+"/Mesh-"+(index++)+".asset");r.updateWhenOffscreen=false;var bounds=r.sharedMesh.bounds;bounds.Expand(bounds.size*.25f);r.localBounds=bounds;}
        animator.avatar=Save(animator.avatar,output+"/Avatar.asset");
        var transforms=instance.GetComponentsInChildren<Transform>();
        var hairs=transforms.Where(t=>t.childCount>0&&(t.name.ToLowerInvariant().Contains("hair")||t.name.Contains("髪")||t.name.Contains("发"))).ToList();
        hairs=hairs.Where(t=>!hairs.Any(parent=>parent!=t&&t.IsChildOf(parent))).ToList();
        if(hairs.Count>0){var spring=instance.AddComponent<VRMSpringBone>();spring.m_comment="Github character hair";spring.RootBones=hairs;spring.m_stiffnessForce=4f;spring.m_dragForce=.85f;spring.m_gravityPower=.06f;spring.m_hitRadius=.02f;spring.ColliderGroups=Array.Empty<VRMSpringBoneColliderGroup>();}
        if(name=="FuXuan")HangRibbons(instance);
        // Unity may rename the prefab root to its slot filename on serialization.
        // Keep the reviewed source identity as a separate marker, like the VRM slots.
        new GameObject(name+"_Github").transform.SetParent(instance.transform,false);
        PrefabUtility.SaveAsPrefabAsset(instance,"Assets/Resources/Stormfall/Characters/AnimeFemale_"+slot+".prefab");
        Debug.Log("GITHUB_CHARACTER_NORMALIZED "+name+" meshes="+index+" hairRoots="+hairs.Count+" head="+animator.GetBoneTransform(HumanBodyBones.Head).position);
        File.WriteAllLines((name=="Firefly"||name=="FuXuan"?"Validation/MapCycle/":"Validation/GithubCharacters/")+name+"-bones.txt",transforms.Select(t=>t.name+" parent="+(t.parent?t.parent.name:"ROOT")));
        UnityEngine.Object.DestroyImmediate(instance);
    }
    static T Save<T>(T value,string path) where T:UnityEngine.Object
    {var old=AssetDatabase.LoadAssetAtPath<T>(path);if(old){EditorUtility.CopySerialized(value,old);EditorUtility.SetDirty(old);UnityEngine.Object.DestroyImmediate(value);return old;}AssetDatabase.CreateAsset(value,path);return value;}
    public static void TuneSecondaryMotion()
    {
        foreach(char slot in new[]{'A','B'})
        {
            string path="Assets/Resources/Stormfall/Characters/AnimeFemale_"+slot+".prefab";var root=PrefabUtility.LoadPrefabContents(path);
            foreach(var spring in root.GetComponentsInChildren<VRMSpringBone>(true)){spring.m_stiffnessForce=4;spring.m_dragForce=.85f;spring.m_gravityPower=.06f;}
            PrefabUtility.SaveAsPrefabAsset(root,path);PrefabUtility.UnloadPrefabContents(root);
        }
        AssetDatabase.SaveAssets();StormBuild.Build();
    }
    static void MergeStaticSkinParts(GameObject root)
    {
        // Keep facial morph meshes intact. Merge other skinned accessory renderers,
        // remapping their influences rather than multiplying draw calls per bot.
        var parts=root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(r=>r.sharedMesh.blendShapeCount==0&&!r.name.ToLowerInvariant().Contains("hair")).ToArray();if(parts.Length<2)return;
        var vertices=new List<Vector3>();var normals=new List<Vector3>();var uv=new List<Vector2>();var weights=new List<BoneWeight>();
        var bones=new List<Transform>();var materials=new List<Material>();var triangles=new List<List<int>>();
        foreach(var r in parts)
        {
            var mesh=r.sharedMesh;var matrix=root.transform.worldToLocalMatrix*r.transform.localToWorldMatrix;int offset=vertices.Count;var mapping=new int[r.bones.Length];
            for(int i=0;i<r.bones.Length;i++){int slot=bones.IndexOf(r.bones[i]);if(slot<0){slot=bones.Count;bones.Add(r.bones[i]);}mapping[i]=slot;}
            vertices.AddRange(mesh.vertices.Select(v=>matrix.MultiplyPoint3x4(v)));normals.AddRange(mesh.normals.Select(n=>matrix.MultiplyVector(n).normalized));uv.AddRange(mesh.uv);
            foreach(var source in mesh.boneWeights){var b=source;b.boneIndex0=mapping[b.boneIndex0];b.boneIndex1=mapping[b.boneIndex1];b.boneIndex2=mapping[b.boneIndex2];b.boneIndex3=mapping[b.boneIndex3];weights.Add(b);}
            for(int i=0;i<mesh.subMeshCount;i++){var mat=r.sharedMaterials[i];int slot=materials.IndexOf(mat);if(slot<0){slot=materials.Count;materials.Add(mat);triangles.Add(new List<int>());}triangles[slot].AddRange(mesh.GetTriangles(i).Select(n=>n+offset));}
        }
        var combined=new Mesh{name=root.name+" merged skin",indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};combined.SetVertices(vertices);combined.SetNormals(normals);combined.SetUVs(0,uv);combined.boneWeights=weights.ToArray();combined.bindposes=bones.Select(b=>b.worldToLocalMatrix*root.transform.localToWorldMatrix).ToArray();combined.subMeshCount=materials.Count;
        for(int i=0;i<triangles.Count;i++)combined.SetTriangles(triangles[i],i);combined.RecalculateBounds();
        foreach(var r in parts)UnityEngine.Object.DestroyImmediate(r);
        var child=new GameObject("Batched skinned accessories");child.transform.SetParent(root.transform,false);var renderer=child.AddComponent<SkinnedMeshRenderer>();renderer.sharedMesh=combined;renderer.bones=bones.ToArray();renderer.rootBone=root.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Hips);renderer.sharedMaterials=materials.ToArray();
    }
    public static void Inspect()
    {
        try
        {
            var rows=new List<string>();
            foreach(string path in Directory.GetFiles(Source,"*.fbx",SearchOption.AllDirectories))
            {
                var importer=(ModelImporter)AssetImporter.GetAtPath(path);importer.isReadable=true;importer.animationType=ModelImporterAnimationType.Human;importer.avatarSetup=ModelImporterAvatarSetup.CreateFromThisModel;importer.SaveAndReimport();
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);var a=prefab.GetComponent<Animator>();
                rows.Add(path+" humanoid="+(a&&a.avatar&&a.avatar.isValid&&a.avatar.isHuman));
                foreach(var r in prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))rows.Add("MESH "+r.name+" verts="+r.sharedMesh.vertexCount+" tris="+r.sharedMesh.triangles.Length/3+" materials="+string.Join(",",r.sharedMaterials.Select(m=>m?m.name:"NULL")));
                foreach(var c in AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>())if(!c.name.StartsWith("__"))rows.Add("CLIP "+c.name+" seconds="+c.length+" human="+c.humanMotion+" looping="+c.isLooping);
                if(a&&a.avatar&&a.avatar.isHuman)foreach(var bone in new[]{HumanBodyBones.Hips,HumanBodyBones.Chest,HumanBodyBones.Head,HumanBodyBones.LeftHand,HumanBodyBones.LeftFoot})rows.Add("BONE "+bone+" "+a.GetBoneTransform(bone));
            }
            File.WriteAllLines("Validation/GithubCharacters/import-inspection.txt",rows);Debug.Log(string.Join("\n",rows));EditorApplication.Exit(0);
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
}
