using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Rendering;

namespace CrowdPunch.Editor
{
    public sealed class RenderPipelineBuildPreparation : IPreprocessBuildWithReport
    {
        // Run before CorePreprocessBuild and URPPreprocessBuild cache the assets for this build.
        public int callbackOrder => int.MinValue;

        public void OnPreprocessBuild(BuildReport report)
        {
            var buildData = CoreBuildData.instance;
            foreach (var pipelineAsset in buildData.renderPipelineAssets)
            {
                if (pipelineAsset == null)
                {
                    // A reimport can invalidate the render pipeline cached by earlier shader processing.
                    buildData.Dispose();
                    return;
                }
            }
        }
    }
}
