using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace PulseRush.Editor
{
    public static class MobileBuilds
    {
        public const string Scene = "Assets/PulseRush/Scenes/PulseRush.unity";
        const string Icon = "Assets/PulseRush/Editor/PulseIcon.png";

        [MenuItem("Pulse Rush/Open Game Scene")]
        public static void OpenScene()
        {
            if (UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                UnityEditor.SceneManagement.EditorSceneManager.OpenScene(Scene);
        }

        [MenuItem("Pulse Rush/Build Android Development APK")]
        public static void AndroidDevelopment()
        {
            bool previous = EditorUserBuildSettings.buildAppBundle;
            try
            {
                EditorUserBuildSettings.buildAppBundle = false;
                Build(BuildTarget.Android, "Builds/Android/PulseRush.apk", BuildOptions.Development);
            }
            finally { EditorUserBuildSettings.buildAppBundle = previous; }
        }

        [MenuItem("Pulse Rush/Export iOS Development Project")]
        public static void IosDevelopment() => Build(BuildTarget.iOS, "Builds/iOS", BuildOptions.Development);

        [MenuItem("Pulse Rush/Set Default App Icon")]
        public static void ApplyIcon()
        {
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(Icon);
            if (icon == null) throw new BuildFailedException("PulseIcon.png is missing.");
            int[] sizes = PlayerSettings.GetIconSizes(NamedBuildTarget.Unknown, IconKind.Any);
            var textures = new Texture2D[sizes.Length];
            for (int i = 0; i < textures.Length; i++) textures[i] = icon;
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, textures, IconKind.Any);
            AssetDatabase.SaveAssets();
        }

        static void Build(BuildTarget target, string path, BuildOptions options)
        {
            var group = BuildPipeline.GetBuildTargetGroup(target);
            if (!BuildPipeline.IsBuildTargetSupported(group, target))
                throw new BuildFailedException("Install the " + target + " build module in Unity Hub.");
            if (EditorUserBuildSettings.activeBuildTarget != target)
                throw new BuildFailedException("Switch to " + target + " in File > Build Profiles, then try again.");
            ApplyIcon();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { Scene }, target = target, locationPathName = path, options = options
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException("Pulse Rush " + target + " build " + report.summary.result + ".");
            Debug.Log("Pulse Rush build saved to " + Path.GetFullPath(path));
        }
    }
}
