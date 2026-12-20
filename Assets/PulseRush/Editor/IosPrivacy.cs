#if UNITY_IOS
using System.IO;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;

namespace PulseRush.Editor
{
    public static class IosPrivacy
    {
        [PostProcessBuild(100)]
        public static void Configure(BuildTarget target, string build)
        {
            if (target != BuildTarget.iOS) return;
            string plistPath = Path.Combine(build, "Info.plist");
            var plist = new PlistDocument();
            plist.ReadFromFile(plistPath);
            plist.root.SetBoolean("GADDelayAppMeasurementInit", true);
            plist.WriteToFile(plistPath);

            const string privacyPath = "PulseRush/PrivacyInfo.xcprivacy";
            Directory.CreateDirectory(Path.Combine(build, "PulseRush"));
            File.Copy("Assets/PulseRush/Editor/Templates/PrivacyInfo.xml", Path.Combine(build, privacyPath), true);
            string projectPath = PBXProject.GetPBXProjectPath(build);
            var project = new PBXProject();
            project.ReadFromFile(projectPath);
            string file = project.FindFileGuidByProjectPath(privacyPath);
            if (string.IsNullOrEmpty(file))
            {
                file = project.AddFile(privacyPath, privacyPath, PBXSourceTree.Source);
                string targetGuid = project.GetUnityMainTargetGuid();
                project.AddFileToBuildSection(targetGuid, project.GetResourcesBuildPhaseByTarget(targetGuid), file);
            }
            project.WriteToFile(projectPath);
        }
    }
}
#endif
