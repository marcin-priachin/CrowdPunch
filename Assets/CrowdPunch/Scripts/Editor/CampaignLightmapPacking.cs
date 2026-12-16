using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CrowdPunch.Editor
{
    // VISION-006. Leave the authored EXRs and the Entities bake intact. Only the
    // player's scene copy can share color data, never the UV charts or masks.
    public sealed class CampaignLightmapPacking : IProcessSceneWithReport, IPreprocessBuildWithReport
    {
        private static readonly Dictionary<Hash128, string> Colors = new();

        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report) => Colors.Clear();

        public void OnProcessScene(Scene scene, BuildReport report)
        {
            if (report == null || !BuildPipeline.isBuildingPlayer ||
                report.summary.platform != BuildTarget.StandaloneWindows64 ||
                !scene.path.StartsWith("Assets/CrowdPunch/Scenes/Campaign/Campaign_", System.StringComparison.Ordinal) ||
                scene.path.EndsWith(" Sub Scene.unity", System.StringComparison.Ordinal))
                return;

            var maps = LightmapSettings.lightmaps;
            int shared = 0;
            foreach (var map in maps)
            {
                var color = map.lightmapColor;
                if (color == null || !color.imageContentsHash.isValid || map.shadowMask == null) continue;
                string path = AssetDatabase.GetAssetPath(color);
                if (!path.EndsWith("_comp_light.exr", System.StringComparison.Ordinal)) continue;
                if (Colors.TryAdd(color.imageContentsHash, path)) continue;
                var source = AssetDatabase.LoadAssetAtPath<Texture2D>(Colors[color.imageContentsHash]);
                if (source == null || source == color || !Matches(source, color)) continue;
                map.lightmapColor = source;
                shared++;
            }
            if (shared > 0) LightmapSettings.lightmaps = maps;
            Debug.Log($"Campaign lightmaps {scene.name}: {shared}/{maps.Length} shared colors.");
        }

        internal static bool Matches(Texture2D a, Texture2D b) =>
            a.imageContentsHash.isValid && a.imageContentsHash == b.imageContentsHash &&
            a.width == b.width && a.height == b.height && a.graphicsFormat == b.graphicsFormat &&
            a.mipmapCount == b.mipmapCount && a.ignoreMipmapLimit == b.ignoreMipmapLimit &&
            a.streamingMipmaps == b.streamingMipmaps && a.streamingMipmapsPriority == b.streamingMipmapsPriority &&
            a.filterMode == b.filterMode && a.anisoLevel == b.anisoLevel && a.mipMapBias == b.mipMapBias &&
            a.wrapModeU == b.wrapModeU && a.wrapModeV == b.wrapModeV;
    }
}
