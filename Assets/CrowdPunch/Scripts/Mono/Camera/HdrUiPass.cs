using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace CrowdPunch.Mono.Camera
{
    // URP draws the overlay before post-processing, then multiplies it by scene paper white
    // during HDR encoding. Rescale its linear premultiplied RGB without changing coverage.
    internal sealed class HdrUiPass : ScriptableRenderPass, System.IDisposable
    {
        private static readonly int Overlay = Shader.PropertyToID("_OverlayUITexture");
        private static readonly int Levels = Shader.PropertyToID("_HdrLevels");
        private static readonly int Strip = Shader.PropertyToID("_CalibrationStrip");
        private readonly Material material;
        private readonly Vector3[] corners = new Vector3[4];
        private RTHandle target;

        internal HdrUiPass()
        {
            renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
            material = CoreUtils.CreateEngineMaterial(Resources.Load<Shader>("Shaders/HdrUi"));
        }

        private sealed class PassData
        {
            internal TextureHandle Source;
            internal Material Material;
        }

        internal static Vector4 LevelsFor(int paper, int ui, int peak) =>
            new Vector4((float)ui / paper, (float)peak / paper, 1f / paper, 0);

        private Vector4 ScreenRect(RectTransform strip)
        {
            if (strip == null || !strip.gameObject.activeInHierarchy) return Vector4.zero;
            strip.GetWorldCorners(corners);
            var low = RectTransformUtility.WorldToScreenPoint(null, corners[0]);
            var high = RectTransformUtility.WorldToScreenPoint(null, corners[2]);
            return new Vector4(low.x / Screen.width, low.y / Screen.height,
                (high.x - low.x) / Screen.width, (high.y - low.y) / Screen.height);
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
        {
            var camera = frameData.Get<UniversalCameraData>();
            if (!camera.isHDROutputActive || !camera.rendersOverlayUI) return;
            var source = frameData.Get<UniversalResourceData>().overlayUITexture;
            if (!source.IsValid()) return;

            RecordOverlay(graph, source, ScreenRect(GameplayGraphics.CalibrationStrip));
        }

        private void RecordOverlay(RenderGraph graph, TextureHandle source, Vector4 rect)
        {
            material.SetVector(Strip, rect);
            material.SetVector(Levels, LevelsFor(GameplayGraphics.PaperWhiteNits,
                GameplayGraphics.UiWhiteNits, GameplayGraphics.PeakNits));

            // URP's 8-bit overlay cannot store values above paper white. Import a persistent
            // target because the final URP pass samples the global, not this graph handle.
            var desc = graph.GetTextureDesc(source);
            desc.format = GraphicsFormat.R16G16B16A16_SFloat;
            RenderingUtils.ReAllocateHandleIfNeeded(ref target, desc, "Crowd Punch HDR UI");
            var adjusted = graph.ImportTexture(target);
            using var builder = graph.AddRasterRenderPass<PassData>("HDR UI brightness", out var data);
            data.Source = source;
            data.Material = material;
            builder.UseTexture(source);
            builder.SetRenderAttachment(adjusted, 0, AccessFlags.WriteAll);
            builder.SetGlobalTextureAfterPass(adjusted, Overlay);
            builder.AllowPassCulling(false);
            builder.SetRenderFunc(static (PassData d, RasterGraphContext ctx) =>
                Blitter.BlitTexture(ctx.cmd, d.Source, new Vector4(1, 1, 0, 0), d.Material, 0));
        }

        internal void ReleaseTarget()
        {
            target?.Release();
            target = null;
        }

        public void Dispose()
        {
            ReleaseTarget();
            CoreUtils.Destroy(material);
        }
    }
}
