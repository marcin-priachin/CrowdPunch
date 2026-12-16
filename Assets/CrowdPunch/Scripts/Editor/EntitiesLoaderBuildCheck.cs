using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.PackageManager;
using UnityEngine;

namespace CrowdPunch.Editor
{
    // HW-01 / LOOP-006. Resolving packages during a build is too late to change the compiled loader.
    public sealed class EntitiesLoaderBuildCheck : IPreprocessBuildWithReport, IPostprocessBuildWithReport
    {
        internal const string Loader = "Unity.Scenes/AsyncLoadSceneOperation.cs";
        internal const string ExpectedHash = "54752443548DBB8136AC69B07C9961CE2FBCC152E0C7E4A298440445C3247BB2";
        private const string Instructions = "Run Tools/UnityPatches/Install-EntitiesSceneStreamingFix.ps1 " +
            "with the pinned Unity Editor before opening the project, then restart Unity. See Tools/UnityPatches/README.md.";

        public int callbackOrder => -100;

        internal static bool Required(BuildTarget target, BuildOptions options) =>
            target == BuildTarget.StandaloneWindows64 && (options & BuildOptions.Development) == 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            if (!Required(report.summary.platform, report.summary.options)) return;
            Debug.Log($"CP-LS-01 verified for {report.summary.outputPath}: {VerifyResolvedLoader()}");
        }

        public void OnPostprocessBuild(BuildReport report)
        {
            var summary = report.summary;
            if (!Required(summary.platform, summary.options)) return;
            const string directory = "Library/CrowdPunch/Builds";
            Directory.CreateDirectory(directory);
            File.WriteAllText($"{directory}/{summary.guid}.txt",
                $"{summary.outputPath}\nUnity {Application.unityVersion}\n{VerifyResolvedLoader()}\n");
        }

        internal static string VerifyResolvedLoader()
        {
            var package = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(Unity.Scenes.SceneSystem).Assembly);
            return Verify(package?.name, package?.version, package?.source, package?.resolvedPath);
        }

        internal static string Verify(string name, string version, PackageSource? source, string directory)
        {
            if (source != PackageSource.Embedded || name != "com.unity.entities" || version != "6.6.0"
                || string.IsNullOrEmpty(directory) || !File.Exists(Path.Combine(directory, Loader)))
                throw new BuildFailedException($"CP-LS-01 requires embedded com.unity.entities 6.6.0. " +
                    $"Resolved {name} {version} ({source}) at {directory}. {Instructions}");

            // git apply can produce CRLF on a Windows worker and LF on another.
            string text = File.ReadAllText(Path.Combine(directory, Loader)).Replace("\r\n", "\n");
            using var sha = SHA256.Create();
            string hash = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-", "");
            if (hash != ExpectedHash)
                throw new BuildFailedException($"CP-LS-01 loader SHA-256 mismatch at {directory}. " +
                    $"Expected {ExpectedHash}, found {hash}. {Instructions}");
            return $"{name} {version} ({source}) {Loader} SHA-256 (UTF-8 LF) {hash}";
        }
    }
}
