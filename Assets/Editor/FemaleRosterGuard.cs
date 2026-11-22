using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Stormfall
{
    // An explicit, reviewed source roster, not a guess based on a renamed prefab.
    public sealed class FemaleRosterGuard : IPreprocessBuildWithReport
    {
        internal static readonly string[] ReplacedSourcePaths={
            "Assets/ThirdParty/GithubCharacters/Acheron/ahceron.fbx",
            "Assets/ThirdParty/GithubCharacters/Acheron/Prepared/Mesh-0.asset",
            "Assets/ThirdParty/GithubCharacters/Acheron/Prepared/Mesh-1.asset",
            "Assets/ThirdParty/PmxCharacters/Dehya/Prepared/HumanoidMesh.asset",
            "Assets/ThirdParty/GithubCharacters/Firefly/Art_Firefly_00.fbx",
            "Assets/ThirdParty/GithubCharacters/Firefly/Prepared/Mesh-0.asset",
            "Assets/ThirdParty/GithubCharacters/Firefly/Prepared/Mesh-1.asset",
            "Assets/ThirdParty/GithubCharacters/Firefly/Prepared/Mesh-2.asset",
            "Assets/ThirdParty/GithubCharacters/FuXuan/Art_FuXuan_00.fbx",
            "Assets/ThirdParty/GithubCharacters/FuXuan/Prepared/Mesh-0.asset",
            "Assets/ThirdParty/GithubCharacters/FuXuan/Prepared/Mesh-1.asset",
            "Assets/ThirdParty/GithubCharacters/FuXuan/Prepared/Mesh-2.asset"
        };
        public int callbackOrder=>0;
        public void OnPreprocessBuild(BuildReport report)=>Validate();
        public static void Validate()
        {
            string[] sources=CharacterRoster.Sources;
            if(sources.Length!=CharacterRoster.Names.Length||sources.Length!=CharacterRoster.Paths.Length)throw new BuildFailedException("Character roster metadata mismatch");
            string[] femaleSources={"HuTao_Github","Barbara_OfficialMMD","Raiden_OfficialMMD","Ayaka_OfficialMMD","Yoimiya_OfficialMMD","Ganyu_OfficialMMD","YaeMiko_OfficialMMD","Keqing_OfficialMMD","Kirara_OfficialMMD","Layla_OfficialMMD","Furina_OfficialMMD","Navia_OfficialMMD","Nilou_OfficialMMD","Shenhe_OfficialMMD","Kokomi_OfficialMMD"};
            if(!sources.SequenceEqual(femaleSources.Concat(new[]{"LuoWei_UserProvided"})))throw new BuildFailedException("Roster must contain the reviewed 15 female sources and the user-provided LuoWei character");
            foreach(string path in Directory.EnumerateFileSystemEntries("Assets","*",SearchOption.AllDirectories))
            {
                string name=Path.GetFileName(path).ToLowerInvariant();
                if(name.Contains("sakurada_fumiriya")||name.Contains("sendagaya_shibu")||name.Contains("base_male")||name.Contains("hairsample_male"))
                    throw new BuildFailedException("Excluded character asset is still in project: "+path);
                if(path.Replace('\\','/').StartsWith("Assets/Resources/")&&File.Exists(path)&&Path.GetExtension(path)==".asset"&&
                    File.ReadLines(path).Take(40).Any(line=>line.Contains("m_Name: Zhongli")||line.Contains("m_Name: Kazuha")))
                    throw new BuildFailedException("Retired male mesh is still in Resources: "+path);
            }
            for(int i=0;i<sources.Length;i++)
            {
                string path="Assets/Resources/Stormfall/Characters/AnimeFemale_"+(char)('A'+i)+".prefab";
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);
                string sourcePath=sources[i]=="LuoWei_UserProvided"?"Assets/Art/LuoWei/LuoWei_Rigged.fbx":i==0?"Assets/ThirdParty/GithubCharacters/HuTao/HuTao@Base.fbx":
                    "Assets/ThirdParty/PmxCharacters/"+sources[i].Replace("_OfficialMMD","")+"/source.json";
                if(!File.Exists(sourcePath))throw new BuildFailedException("Missing female source model: "+sourcePath);
                if(!prefab)throw new BuildFailedException("Missing female runtime prefab: "+path);
                // Unity's AssetDatabase name is the slot filename (AnimeFemale_A), so
                // validate the preserved imported root marker instead of prefab.name.
                string yaml=File.ReadAllText(path);
                if(!yaml.Contains("m_Name: "+sources[i]))throw new BuildFailedException("Female roster source marker mismatch: "+path+" expected "+sources[i]);
                var a=prefab.GetComponentInChildren<Animator>(true);
                if(!a||!a.avatar||!a.avatar.isValid||!a.avatar.isHuman)throw new BuildFailedException("Invalid female Humanoid: "+path);
                foreach(var bone in new[]{HumanBodyBones.Hips,HumanBodyBones.Chest,HumanBodyBones.Head,HumanBodyBones.LeftUpperArm,HumanBodyBones.LeftLowerArm,HumanBodyBones.LeftHand,HumanBodyBones.RightUpperArm,HumanBodyBones.RightLowerArm,HumanBodyBones.RightHand,HumanBodyBones.LeftUpperLeg,HumanBodyBones.LeftLowerLeg,HumanBodyBones.LeftFoot,HumanBodyBones.RightUpperLeg,HumanBodyBones.RightLowerLeg,HumanBodyBones.RightFoot})
                    if(!a.GetBoneTransform(bone))throw new BuildFailedException("Missing "+bone+" in "+path);
                if(!prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true).Any(r=>r.sharedMesh))throw new BuildFailedException("Missing female mesh: "+path);
            }
            var catalog=Resources.Load<CharacterLodCatalog>("Stormfall/CharacterLods/Catalog");
            if(!catalog||catalog.entries.Any(e=>e.source&&(e.source.name.StartsWith("Zhongli")||e.source.name.StartsWith("Kazuha"))))throw new BuildFailedException("Retired male source is still in runtime LOD catalog");
            foreach(string retired in ReplacedSourcePaths)
            {
                string guid=AssetDatabase.AssetPathToGUID(retired);
                if(string.IsNullOrEmpty(guid))continue;
                if(Directory.GetFiles("Assets/Resources/Stormfall/CharacterLods",guid+"-*.asset").Length>0||catalog.entries.Any(e=>e.source&&AssetDatabase.GetAssetPath(e.source)==retired))
                    throw new BuildFailedException("Replaced character remains in runtime LOD assets: "+retired);
                foreach(string prefab in CharacterRoster.Paths)
                    if(AssetDatabase.GetDependencies("Assets/Resources/"+prefab+".prefab",true).Contains(retired))
                        throw new BuildFailedException("Replaced character remains in runtime prefab: "+retired);
            }
            Debug.Log("STORM_FEMALE_ROSTER_PASS models="+sources.Length+" excludedSources=0 humanoids="+sources.Length+" femaleOnly=true genshinModels=15 userOriginalModels=1");
        }
    }
}
