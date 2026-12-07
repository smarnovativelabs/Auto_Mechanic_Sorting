// Based on Tenjin's Unity SDK build processor and the verified Lab Sorting setup.
using System.IO;
using System.IO.Compression;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Callbacks;
#if UNITY_IOS
using UnityEditor.iOS.Xcode;
using UnityEditor.iOS.Xcode.Extensions;
#endif

public static class TenjinBuildPostProcessor
{
    [PostProcessBuild(50)]
    public static void OnPostprocessBuild(BuildTarget target, string path)
    {
#if UNITY_IOS
        if (target != BuildTarget.iOS) return;
        const string archive = "Assets/Plugins/iOS/TenjinSDK.xcframework.zip";
        const string projectRelativePath = "Frameworks/TenjinSDK.xcframework";
        if (!File.Exists(archive))
            throw new BuildFailedException("Tenjin iOS SDK archive is missing.");

        string outputRoot = Path.GetFullPath(path) + Path.DirectorySeparatorChar;
        string frameworksPath = Path.Combine(outputRoot, "Frameworks");
        // Overwrite archive entries so appending to an existing Xcode export also works.
        using (var zip = ZipFile.OpenRead(archive))
        {
            foreach (var entry in zip.Entries)
            {
                if (!entry.FullName.StartsWith("TenjinSDK.xcframework/", System.StringComparison.Ordinal)) continue;
                string destination = Path.GetFullPath(Path.Combine(frameworksPath, entry.FullName));
                if (!destination.StartsWith(outputRoot, System.StringComparison.Ordinal))
                    throw new BuildFailedException("Invalid path in Tenjin SDK archive.");
                if (string.IsNullOrEmpty(entry.Name)) Directory.CreateDirectory(destination);
                else
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(destination));
                    entry.ExtractToFile(destination, true);
                }
            }
        }
        if (!File.Exists(Path.Combine(outputRoot, projectRelativePath, "Info.plist")))
            throw new BuildFailedException("Tenjin iOS framework extraction failed.");

        string projectPath = PBXProject.GetPBXProjectPath(path);
        var project = new PBXProject();
        project.ReadFromFile(projectPath);
        string mainTarget = project.GetUnityMainTargetGuid();
        string frameworkTarget = project.GetUnityFrameworkTargetGuid();
        string fileGuid = project.FindFileGuidByProjectPath(projectRelativePath);
        // Remove all old link/embed entries before re-adding this owned framework.
        if (!string.IsNullOrEmpty(fileGuid)) project.RemoveFile(fileGuid);
        fileGuid = project.AddFile(projectRelativePath, projectRelativePath, PBXSourceTree.Source);
        // Unity's generic AddFileToBuild does not classify .xcframework bundles.
        project.AddFileToBuildSection(mainTarget, project.GetFrameworksBuildPhaseByTarget(mainTarget), fileGuid);
        project.AddFileToBuildSection(frameworkTarget, project.GetFrameworksBuildPhaseByTarget(frameworkTarget), fileGuid);
        project.AddFileToEmbedFrameworks(mainTarget, fileGuid);
        foreach (string framework in new[] { "AdServices.framework", "AdSupport.framework", "AppTrackingTransparency.framework", "StoreKit.framework" })
            project.AddFrameworkToProject(frameworkTarget, framework, true);
        project.UpdateBuildProperty(frameworkTarget, "OTHER_LDFLAGS", new[] { "-ObjC" }, null);
        project.WriteToFile(projectPath);

        string plistPath = Path.Combine(path, "Info.plist");
        var plist = new PlistDocument();
        plist.ReadFromFile(plistPath);
        if (!plist.root.values.ContainsKey("NSUserTrackingUsageDescription"))
            plist.root.SetString("NSUserTrackingUsageDescription", "Your permission helps us show relevant ads and measure ad performance.");
        plist.WriteToFile(plistPath);
#endif
    }
}
