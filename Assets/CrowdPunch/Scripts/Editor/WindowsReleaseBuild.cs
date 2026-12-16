using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace CrowdPunch.Editor
{
    // Build a fresh player with reproducible source paths. Keep the Editor's
    // normal source paths for local debugging after the build.
    public static class WindowsReleaseBuild
    {
        [MenuItem("Crowd Punch/Build/Windows Release")]
        public static void Build()
        {
            string path = Path.GetFullPath($"Builds/Windows-{DateTime.UtcNow:yyyyMMdd-HHmmss}/CrowdPunch.exe");
            BuildAt(path);
        }

        public static void BuildAt(string path)
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneWindows64)
                throw new BuildFailedException("Select Windows x64 before building the release.");
            var target = NamedBuildTarget.Standalone;
            var original = PlayerSettings.GetAdditionalCompilerArguments(target);
            string root = Path.GetFullPath(".").TrimEnd(Path.DirectorySeparatorChar);
            string map = "/pathmap:\"" + root.Replace(",", ",,").Replace("=", "==") + "=/_/CrowdPunch\"";
            try
            {
                PlayerSettings.SetAdditionalCompilerArguments(target, original.Append(map).ToArray());
                var result = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    target = BuildTarget.StandaloneWindows64,
                    scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                    locationPathName = path,
                    options = BuildOptions.DetailedBuildReport
                });
                if (result.summary.result != BuildResult.Succeeded)
                    throw new BuildFailedException("Windows player build failed. Check the build report.");
            }
            finally
            {
                PlayerSettings.SetAdditionalCompilerArguments(target, original);
                // BuildPipeline flushes the temporary settings to disk. Save the
                // restored values as well, including on a failed player build.
                AssetDatabase.SaveAssets();
            }
        }
    }
}
