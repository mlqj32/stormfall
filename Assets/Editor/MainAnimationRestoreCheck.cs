using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using Stormfall;

public static class MainAnimationRestoreCheck
{
    const string Folder = "Validation/MainAnimationRestore20261117";
    const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
    static int samples;
    public static void RunAndBuild()
    {
        Directory.CreateDirectory(Folder);
        try
        {
            MainAnimationGuard.Validate();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var rows = new List<string>();
            for (int index = 0; index < CharacterRoster.Paths.Length; index++)
            {
                CheckCharacter(index);
                rows.Add("PASS " + CharacterRoster.Names[index] + " original clips animated; ground/crouch/prone/air/swim/drive poses finite");
                EditorUtility.UnloadUnusedAssetsImmediate();
                GC.Collect();
            }
            if (StormGame.MatchPopulation != 100 || IslandWorld.WorldSize != 8000)
                throw new Exception("Main match profile changed.");
            rows.Add("PASS main profile: 100 participants / 8000 metres");
            File.WriteAllLines(Folder + "/checks.txt", rows);
            Debug.Log("MAIN_ANIMATION_RESTORE_PASS models=" + CharacterRoster.Paths.Length + " samples=" + samples);
            var build = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                target = BuildTarget.StandaloneWindows64,
                locationPathName = "Builds/AnimationRestored-20261117/Stormfall.exe",
                options = BuildOptions.None
            });
            string result = "MAIN_ANIMATION_BUILD_" + build.summary.result + " errors=" + build.summary.totalErrors + " warnings=" + build.summary.totalWarnings;
            File.WriteAllText(Folder + "/build.txt", result);
            Debug.Log(result);
            if (build.summary.result != BuildResult.Succeeded) throw new Exception(result);
            EditorApplication.Exit(0);
        }
        catch (Exception e)
        {
            File.WriteAllText(Folder + "/error.txt", e.ToString());
            Debug.LogException(e);
            EditorApplication.Exit(1);
        }
    }
    static void CheckCharacter(int index)
    {
        var go = new GameObject("Original main animation check");
        AuthoredLocomotion authored = null;
        try
        {
            var actor = go.AddComponent<PlayerAgent>();
            actor.enabled = false; actor.isPlayer = true; actor.handsSelected = true; actor.deployment = DeploymentStage.Landed;
            actor.motor = go.AddComponent<CharacterController>();
            actor.motor.height = 1.8f; actor.motor.center = Vector3.up * .9f; actor.motor.enabled = false;
            var prefab = Resources.Load<GameObject>(CharacterRoster.Paths[index]);
            if (!prefab) throw new Exception("Missing main character " + index);
            var model = UnityEngine.Object.Instantiate(prefab, go.transform);
            actor.visual = model.transform;
            foreach (var behaviour in model.GetComponentsInChildren<Behaviour>()) behaviour.enabled = false;
            var animator = model.GetComponentInChildren<Animator>();
            model.transform.localScale = Vector3.one * (1.58f / model.transform.InverseTransformPoint(animator.GetBoneTransform(HumanBodyBones.Head).position).y);
            var rig = new FemaleCharacterRig(actor, animator);
            authored = model.GetComponent<AuthoredLocomotion>();
            if (!rig.UsesAuthoredLocomotion) throw new Exception("Animation graph not ready for " + index);
            var thigh = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            Quaternion first = Quaternion.identity; float movement = 0;
            for (int frame = 0; frame < 120; frame++)
            {
                authored.ResetPose(); authored.Blend(8.6f, 1, 1, 1f / 60);
                if (frame == 0) first = thigh.localRotation;
                movement = Mathf.Max(movement, Quaternion.Angle(first, thigh.localRotation));
                CheckBones(animator);
            }
            if (movement < 5) throw new Exception("Original run clip did not move the leg for " + index);
            foreach (string pose in new[] { "idle", "walk", "run", "strafe", "crouch", "prone", "freefall", "parachute", "swim", "drive" })
            {
                actor.crouching = pose == "crouch";
                typeof(PlayerAgent).GetProperty("prone").SetValue(actor, pose == "prone");
                actor.motor.height = actor.prone ? .72f : actor.crouching ? 1.15f : 1.8f;
                actor.velocity = pose == "walk" ? Vector3.forward * 4 : pose == "run" ? Vector3.forward * 8.6f : pose == "strafe" ? Vector3.right * 4 : Vector3.zero;
                for (int frame = 0; frame < 30; frame++)
                {
                    if (pose == "freefall") rig.Airborne(DeploymentStage.Freefall);
                    else if (pose == "parachute") rig.Airborne(DeploymentStage.Parachute);
                    else if (pose == "swim") rig.Swim(frame / 60f);
                    else if (pose == "drive") rig.DrivingPose();
                    else rig.Ground(actor.velocity.magnitude, 1f / 60);
                    CheckBones(animator);
                }
            }
            Debug.Log("MAIN_ANIMATION_CHARACTER_PASS index=" + index + " legSwingDegrees=" + movement.ToString("F2"));
        }
        finally
        {
            if (authored) typeof(AuthoredLocomotion).GetMethod("OnDestroy", Flags).Invoke(authored, null);
            UnityEngine.Object.DestroyImmediate(go);
        }
    }
    static void CheckBones(Animator animator)
    {
        for (int i = 0; i < (int)HumanBodyBones.LastBone; i++)
        {
            var bone = animator.GetBoneTransform((HumanBodyBones)i);
            if (!bone) continue;
            var p = bone.position; var q = bone.localRotation;
            if (!float.IsFinite(p.x) || !float.IsFinite(p.y) || !float.IsFinite(p.z) || !float.IsFinite(q.x) || !float.IsFinite(q.y) || !float.IsFinite(q.z) || !float.IsFinite(q.w))
                throw new Exception("Nonfinite bone " + bone.name);
        }
        samples++;
    }
}
