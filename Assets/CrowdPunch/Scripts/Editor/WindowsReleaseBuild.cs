using System;
using System.IO;
using System.Linq;
using CrowdPunch.Configuration;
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

        internal const string DemoPath = "Assets/CrowdPunch/Data/Campaign/DemoCampaign.asset";
        internal const string DemoDefine = "CROWDPUNCH_DEMO";

        [MenuItem("Crowd Punch/Build/Windows Demo")]
        public static void BuildDemo()
        {
            var demo = AssetDatabase.LoadAssetAtPath<DemoCampaign>(DemoPath);
            if (demo == null) throw new BuildFailedException($"Missing demo lineup at {DemoPath}.");
            string root = Path.GetFullPath($"Builds/Windows-Demo-{DateTime.UtcNow:yyyyMMdd-HHmmss}");
            if (Directory.Exists(root)) throw new BuildFailedException($"Build directory already exists: {root}");
            string path = Path.Combine(root, "player", "CrowdPunchDemo.exe");
            BuildPlayer(Options(path, demo));
        }

        internal static BuildPlayerOptions Options(string path, DemoCampaign demo)
        {
            if (PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Standalone).Split(';').Contains(DemoDefine))
                throw new BuildFailedException($"Remove {DemoDefine} from Player Settings. Use Windows Demo instead.");
            var source = AssetDatabase.LoadAssetAtPath<CampaignCatalog>(CampaignBuildRegistration.CatalogPath);
            string[] scenes;
            if (demo != null)
            {
                try
                {
                    scenes = new[] { CampaignBuildRegistration.BootstrapPath }
                        .Concat(DemoCampaign.Resolve(source, demo.levelIds).Select(l => l.scenePath)).ToArray();
                }
                catch (InvalidOperationException ex) { throw new BuildFailedException(ex.Message); }
                foreach (string scene in scenes)
                    if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scene) == null)
                        throw new BuildFailedException($"Missing demo scene: {scene}. Restore the scene or change DemoCampaign.");
            }
            else
            {
                CampaignBuildRegistration.Apply();
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            }
            CampaignBuildRegistration.ValidateCampaign(source);
            return new BuildPlayerOptions
            {
                target = BuildTarget.StandaloneWindows64,
                scenes = scenes,
                extraScriptingDefines = demo == null ? Array.Empty<string>() : new[] { DemoDefine },
                locationPathName = path,
                options = BuildOptions.DetailedBuildReport
            };
        }

        public static void BuildAt(string path) => BuildPlayer(Options(path, null));

        private static void BuildPlayer(BuildPlayerOptions options)
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneWindows64)
                throw new BuildFailedException("Select Windows x64 before building the release.");
            var target = NamedBuildTarget.Standalone;
            var original = PlayerSettings.GetAdditionalCompilerArguments(target);
            string projectRoot = Path.GetFullPath(".").TrimEnd(Path.DirectorySeparatorChar);
            string map = "/pathmap:\"" + projectRoot.Replace(",", ",,").Replace("=", "==") + "=/_/CrowdPunch\"";
            try
            {
                PlayerSettings.SetAdditionalCompilerArguments(target, original.Append(map).ToArray());
                var result = BuildPipeline.BuildPlayer(options);
                if (result == null || result.summary.result != BuildResult.Succeeded)
                    throw new BuildFailedException("Windows player build failed. Check the build report.");
                if (options.extraScriptingDefines.Contains(DemoDefine))
                {
                    string root = Path.GetDirectoryName(Path.GetDirectoryName(options.locationPathName));
                    File.WriteAllLines(Path.Combine(root, "packed-scenes.txt"), result.packedAssets
                        .SelectMany(p => p.contents).Select(c => c.sourceAssetPath)
                        .Where(p => p != null && p.EndsWith(".unity", StringComparison.OrdinalIgnoreCase)).Distinct());
                    File.WriteAllLines(Path.Combine(root, "build-files.txt"),
                        result.GetFiles().Select(f => $"{f.role} {f.path}"));
                    File.WriteAllLines(Path.Combine(root, "requested-scenes.txt"), options.scenes);
                }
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
