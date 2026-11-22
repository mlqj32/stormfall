using System.IO;
using UniGLTF;
using UnityEditor;
using UnityEngine;
using VRM;

namespace Stormfall
{
    public static class StormVrmImport
    {
        static int waitFrames;

        public static void ImportReplacement()
        {
            const string path="Assets/ThirdParty/CC0_Vroid/Models/HairSample_Female.prefab";
            var importer=System.Type.GetType("VRM.vrmAssetPostprocessor, UniVRM.Editor")?.GetMethod("ImportVrmAndCreatePrefab",System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.Static);
            if(importer==null)throw new System.Exception("VRM importer unavailable");
            importer.Invoke(null,new object[]{Path.GetFullPath("Assets/ThirdParty/CC0_Vroid/Models/HairSample_Female.vrm"),UnityPath.FromUnityPath(path)});
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            waitFrames=0;EditorApplication.update+=FinishReplacement;
        }
        static void FinishReplacement()
        {
            const string path="Assets/ThirdParty/CC0_Vroid/Models/HairSample_Female.prefab";
            var source=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if(!source){if(++waitFrames>1200){Debug.LogError("Female replacement import timed out");EditorApplication.Exit(1);}return;}
            EditorApplication.update-=FinishReplacement;
            var instance=(GameObject)PrefabUtility.InstantiatePrefab(source);
            PrefabUtility.UnpackPrefabInstance(instance,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
            PrefabUtility.SaveAsPrefabAsset(instance,"Assets/Resources/Stormfall/Characters/AnimeFemale_F.prefab");
            Object.DestroyImmediate(instance);AssetDatabase.SaveAssets();
            Debug.Log("STORM_FEMALE_REPLACEMENT_PASS HairSample_Female");
            EditorApplication.Exit(0);
        }

        public static void ImportFemaleVrm()
        {
            const string sourceFolder = "Assets/ThirdParty/CC0_Vroid/Models";
            var names = new[] { "AvatarSample_D_Darkness", "AvatarSample_E", "AvatarSample_F", "AvatarSample_G", "Base_Female", "HairSample_Female", "Sendagaya_Shino" };
            foreach (var name in names)
            {
                var vrmPath = $"{sourceFolder}/{name}.vrm";
                var prefabPath = $"{sourceFolder}/{name}.prefab";
                if (!File.Exists(vrmPath))
                {
                    Debug.LogError($"Missing VRM source: {vrmPath}");
                    continue;
                }
                var importerType = System.Type.GetType("VRM.vrmAssetPostprocessor, UniVRM.Editor");
                var importer = importerType?.GetMethod("ImportVrmAndCreatePrefab", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                if (importer == null)
                {
                    Debug.LogError("UniVRM editor importer was not found");
                    continue;
                }
                importer.Invoke(null, new object[] { Path.GetFullPath(vrmPath), UnityPath.FromUnityPath(prefabPath) });
            }
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            waitFrames = 0;
            EditorApplication.update += WaitForPrefabImport;
            Debug.Log("STORM_VRM_IMPORT_REQUESTED");
        }

        public static void InspectFemalePrefabs()
        {
            foreach (var name in new[] { "AvatarSample_D_Darkness", "AvatarSample_E", "AvatarSample_F", "AvatarSample_G", "Base_Female", "HairSample_Female", "Sendagaya_Shino" })
            {
                var path = $"Assets/ThirdParty/CC0_Vroid/Models/{name}.prefab";
                var root = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!root)
                {
                    Debug.LogError($"Missing prefab: {path}");
                    continue;
                }
                var animator = root.GetComponentInChildren<Animator>(true);
                var renderers = root.GetComponentsInChildren<Renderer>(true);
                var bounds = new Bounds(root.transform.position, Vector3.zero);
                foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
                Debug.Log($"STORM_VRM_INSPECT name={name} renderers={renderers.Length} animator={(animator ? 1 : 0)} avatar={(animator && animator.avatar ? 1 : 0)} bounds={bounds.size}");
                if (animator)
                {
                    foreach (var t in animator.GetComponentsInChildren<Transform>(true))
                    {
                        var lower = t.name.ToLowerInvariant();
                        if (lower.Contains("head") || lower.Contains("hand") || lower.Contains("hips") || lower.Contains("chest"))
                            Debug.Log($"STORM_VRM_BONE {name} {t.name}");
                    }
                }
            }
        }

        static void WaitForPrefabImport()
        {
            waitFrames++;
            var names = new[] { "AvatarSample_D_Darkness", "AvatarSample_E", "AvatarSample_F", "AvatarSample_G", "Base_Female", "HairSample_Female", "Sendagaya_Shino" };
            var imported = 0;
            foreach (var name in names) if (AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/ThirdParty/CC0_Vroid/Models/{name}.prefab")) imported++;
            if (imported == names.Length || waitFrames > 900)
            {
                Debug.Log($"STORM_VRM_PREFAB_PASS imported={imported}/{names.Length} frames={waitFrames}");
                EditorApplication.update -= WaitForPrefabImport;
                EditorApplication.Exit(0);
            }
        }
    }
}
