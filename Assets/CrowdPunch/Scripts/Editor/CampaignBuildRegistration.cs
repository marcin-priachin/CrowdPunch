using System.Linq;
using CrowdPunch.Configuration;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace CrowdPunch.Editor
{
    /// <summary>Keeps legacy authoring recipes and validation scenes out of campaign player builds.</summary>
    [InitializeOnLoad]
    public sealed class CampaignBuildRegistration : IPreprocessBuildWithReport
    {
        public const string CatalogPath = "Assets/CrowdPunch/Data/Campaign/Campaign.asset";
        public const string BootstrapPath = "Assets/CrowdPunch/Scenes/Bootstrap.unity";
        private static bool applying;
        static CampaignBuildRegistration() => EditorBuildSettings.sceneListChanged += Apply;
        public int callbackOrder => 0;
        public void OnPreprocessBuild(BuildReport report)
        {
            ValidateCampaign(AssetDatabase.LoadAssetAtPath<CampaignCatalog>(CatalogPath));
            Apply();
        }

        // LOOP-007, FINALE-001. A deliberate ID change also requires a save migration.
        internal static void ValidateCampaign(CampaignCatalog catalog)
        {
            if (catalog == null || catalog.Count != 81 || catalog.chapterNames?.Length != 9
                || catalog.chapterStarts == null || !catalog.chapterStarts.SequenceEqual(Enumerable.Range(0, 9).Select(i => i * 10)))
                throw new BuildFailedException("Expected 81 campaign levels and nine chapter starts through the finale.");

            var guids = new System.Collections.Generic.HashSet<string>();
            for (int i = 0; i < catalog.Count; i++)
            {
                var level = catalog.Get(i);
                string expected = $"cp-{i + 1:000}";
                if (level?.id != expected || level.scenePath != $"Assets/CrowdPunch/Scenes/Campaign/Campaign_{i + 1:00}.unity")
                    throw new BuildFailedException($"Check the stable ID and scene for {expected} before building.");
                string guid = AssetDatabase.AssetPathToGUID(level.scenePath);
                if (string.IsNullOrEmpty(guid) || !guids.Add(guid) || AssetDatabase.LoadAssetAtPath<SceneAsset>(level.scenePath) == null)
                    throw new BuildFailedException($"Missing or duplicate campaign scene for {expected}.");
            }
        }

        public static void Apply()
        {
            if (applying) return;
            var catalog = AssetDatabase.LoadAssetAtPath<CampaignCatalog>(CatalogPath);
            if (catalog == null) return;
            var desired = new[] { new EditorBuildSettingsScene(BootstrapPath, true) }
                .Concat(catalog.levels.Where(level => level.Available)
                    .Select(level => new EditorBuildSettingsScene(level.scenePath, true))).ToArray();
            if (EditorBuildSettings.scenes.Select(s => s.path + s.enabled)
                .SequenceEqual(desired.Select(s => s.path + s.enabled))) return;
            applying = true;
            try { EditorBuildSettings.scenes = desired; }
            finally { applying = false; }
        }
    }
}
