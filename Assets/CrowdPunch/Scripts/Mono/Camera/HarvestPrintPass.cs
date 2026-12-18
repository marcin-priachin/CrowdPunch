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
        private readonly string passName;
        internal Material Background { get; set; }
        internal Mesh Scenery { get; set; }
        internal bool UseStencil { get; set; }

        internal HarvestPrintPass(Material material, string passName = "Harvest Print")
        {
            this.material = material;
            this.passName = passName;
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
            public Material background;
            public Mesh scenery;
            public bool useStencil;
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
        {
            var resources = frameData.Get<UniversalResourceData>();
            if (resources.isActiveTargetBackBuffer || !resources.cameraDepthTexture.IsValid()) return;

            var source = resources.activeColorTexture;
            var desc = graph.GetTextureDesc(source);
            desc.name = passName;
            desc.clearBuffer = false;
            var output = graph.CreateTexture(desc);
            using (var builder = graph.AddRasterRenderPass<PassData>(passName, out var data))
            {
                data.source = source;
                data.material = material;
                data.useStencil = UseStencil;
                data.background = Background;
                data.scenery = Scenery;
                if (Scenery != null || UseStencil)
                    builder.SetRenderAttachmentDepth(resources.activeDepthTexture,
                        Scenery != null ? AccessFlags.ReadWrite : AccessFlags.Read);
                builder.UseTexture(source);
                builder.UseTexture(resources.cameraDepthTexture);
                if ((input & ScriptableRenderPassInput.Normal) != 0)
                    builder.UseTexture(resources.cameraNormalsTexture);
                builder.SetRenderAttachment(output, 0);
                builder.SetRenderFunc(static (PassData d, RasterGraphContext ctx) =>
                {
                    var scale = new Vector4(1, 1, 0, 0);
                    // The foundry and character stencils are complementary. Both sample the
                    // same opaque source, so no extra full-screen copy or color target is needed.
                    if (d.background != null)
                        Blitter.BlitTexture(ctx.cmd, d.source, scale, d.background, 0);
                    else if (d.useStencil) Blitter.BlitTexture(ctx.cmd, d.source, scale, 0, false);
                    Blitter.BlitTexture(ctx.cmd, d.source, scale, d.material, 0);
                    if (d.scenery != null)
                        ctx.cmd.DrawMesh(d.scenery, Matrix4x4.identity, d.background != null ? d.background : d.material, 0, 1);
                });
            }
            resources.cameraColor = output;
        }
    }
}
