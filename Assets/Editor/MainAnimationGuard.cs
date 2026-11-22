using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Stormfall
{
    // Main-project animations are independent of the TOY publication assets.
    public sealed class MainAnimationGuard : IPreprocessBuildWithReport
    {
        public int callbackOrder => -100;
        public void OnPreprocessBuild(BuildReport report) => Validate();
        public static void Validate()
        {
            if (Path.GetFileName(Path.GetDirectoryName(Application.dataPath)) != "Stormfall")
                throw new BuildFailedException("MainAnimationGuard belongs only in the Stormfall main project.");
            var set = Resources.Load<LocomotionClipSet>("Stormfall/Locomotion");
            if (!set) throw new BuildFailedException("Main locomotion library is missing.");
            CheckClip(set.idle, "dffa50cfe77e0434bbfa71245b3dd529", "idle");
            CheckClip(set.walk, "1cb8ed3cbba15f0479fbae54e0a963df", "walk");
            CheckClip(set.run, "1cb8ed3cbba15f0479fbae54e0a963df", "run");
            if (typeof(AuthoredLocomotion).GetMethod("Blend").GetParameters().Length != 4)
                throw new BuildFailedException("Main locomotion must retain its original blend contract, not the TOY gait mixer.");
            var paths = CharacterRoster.Paths.Select(p => "Assets/Resources/" + p + ".prefab")
                .Concat(new[] { "Assets/Resources/Stormfall/Locomotion.asset" }).ToArray();
            foreach (var path in AssetDatabase.GetDependencies(paths, true))
                if (path.StartsWith("Assets/Art/ToyAnimations/", StringComparison.Ordinal) ||
                    path.StartsWith("Assets/ThirdParty/CC0Animations/", StringComparison.Ordinal))
                    throw new BuildFailedException("TOY animation leaked into main runtime dependencies: " + path);
            Debug.Log("MAIN_ANIMATION_GUARD_PASS originalHumanoidIdleRun=true toyAnimationDependencies=0");
        }
        static void CheckClip(AnimationClip clip, string guid, string label)
        {
            if (!clip || !clip.isHumanMotion || clip.length <= 0 ||
                AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(clip)) != guid)
                throw new BuildFailedException("Main " + label + " must reference its original Humanoid FBX animation.");
        }
    }
}
