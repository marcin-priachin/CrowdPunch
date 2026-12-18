using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace CrowdPunch.Mono.Camera
{
    // Work on opaque color only. Contact discs, telegraphs, particles and UI render afterwards.
    internal sealed class HarvestPrintPass : ScriptableRenderPass
    {
        private readonly Material material;
        internal bool CharactersOnly { get; set; }

        internal HarvestPrintPass(Material material)
        {
            this.material = material;
            renderPassEvent = RenderPassEvent.BeforeRenderingTransparents;
            requiresIntermediateTexture = true;
            SetNormals(false);
        }

        internal void SetNormals(bool enabled) => ConfigureInput(enabled
            ? ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Normal
            : ScriptableRenderPassInput.Depth);

        private sealed class PassData
        {
            public TextureHandle source;
            public Material material;
            public bool charactersOnly;
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
        {
            var resources = frameData.Get<UniversalResourceData>();
            if (resources.isActiveTargetBackBuffer || !resources.cameraDepthTexture.IsValid()) return;

            var source = resources.activeColorTexture;
            var desc = graph.GetTextureDesc(source);
            desc.name = "Harvest Print";
            desc.clearBuffer = false;
            var output = graph.CreateTexture(desc);
            using (var builder = graph.AddRasterRenderPass<PassData>("Harvest Print", out var data))
            {
                data.source = source;
                data.material = material;
                data.charactersOnly = CharactersOnly;
                if (CharactersOnly)
                    builder.SetRenderAttachmentDepth(resources.activeDepthTexture, AccessFlags.Read);
                builder.UseTexture(source);
                builder.UseTexture(resources.cameraDepthTexture);
                if ((input & ScriptableRenderPassInput.Normal) != 0)
                    builder.UseTexture(resources.cameraNormalsTexture);
                builder.SetRenderAttachment(output, 0);
                builder.SetRenderFunc(static (PassData d, RasterGraphContext ctx) =>
                {
                    var scale = new Vector4(1, 1, 0, 0);
                    // Preserve untouched scenery where the character stencil rejects the draw.
                    if (d.charactersOnly) Blitter.BlitTexture(ctx.cmd, d.source, scale, 0, false);
                    Blitter.BlitTexture(ctx.cmd, d.source, scale, d.material, 0);
                });
            }
            resources.cameraColor = output;
        }
    }
}
