using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

namespace Limbbound.EditorTools
{
    /// <summary>
    /// Command-line / Editor entry point for a standalone Quest APK.
    /// Batch mode: Unity -batchmode -nographics -quit -projectPath . -executeMethod Limbbound.EditorTools.QuestBuild.BuildQuest
    /// Unverified: has not been run in Unity yet. Check the build log for errors.
    /// </summary>
    public static class QuestBuild
    {
        // CHANGE THIS to your own identifier before the first build. Must be unique on the Store.
        private const string PackageId = "com.example.limbbound";
        private const string ProductName = "LIMBBOUND";
        private const string OutputPath = "Builds/LIMBBOUND.apk";

        [MenuItem("LIMBBOUND/Build Quest APK")]
        public static void BuildQuest()
        {
            // Platform and identity
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, PackageId);
            PlayerSettings.productName = ProductName;
            PlayerSettings.companyName = "Example";

            // ARM64 only, IL2CPP, Quest 3S minimum API level
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel32;

            // Vulkan only, which the Quest runtime uses. Use the Meta XR graphics settings in the Editor if they differ.
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan });

            // Scenes: use the ones already enabled in Build Profiles. Fail if none.
            var scenes = EditorBuildSettings.scenes;
            var enabled = System.Array.FindAll(scenes, s => s.enabled);
            if (enabled.Length == 0)
            {
                Debug.LogError("QuestBuild: no enabled scenes in Build Profiles. Add the LIMBBOUND scene(s) and save.");
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(OutputPath));

            var options = new BuildPlayerOptions
            {
                scenes = System.Array.ConvertAll(enabled, s => s.path),
                locationPathName = OutputPath,
                target = BuildTarget.Android,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;

            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"QuestBuild: SUCCESS. {summary.totalSize} bytes at {OutputPath}");
                if (Application.isBatchMode) EditorApplication.Exit(0);
            }
            else
            {
                Debug.LogError($"QuestBuild: FAILED with result {summary.result}. {summary.totalErrors} error(s).");
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        }
    }
}
