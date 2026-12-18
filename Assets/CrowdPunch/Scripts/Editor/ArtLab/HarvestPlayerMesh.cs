using UnityEngine;
using UnityEngine.Rendering;

namespace CrowdPunch.Editor.ArtLab
{
    // Camera.Render can reuse the skin Unity calculated before beginCameraRendering.
    // Sample one transient mesh instead, so comparing a frozen pose works too.
    internal sealed class HarvestPlayerMesh
    {
        private readonly SkinnedMeshRenderer source;
        private readonly MaterialPropertyBlock properties = new();
        private readonly Mesh mesh;
        private readonly MeshRenderer preview;
        private bool showing;

        internal HarvestPlayerMesh(SkinnedMeshRenderer source)
        {
            this.source = source;
            mesh = new Mesh { name = "Punch Pop pose", hideFlags = HideFlags.HideAndDontSave };
            mesh.MarkDynamic();
            var model = new GameObject("Punch Pop player")
            {
                hideFlags = HideFlags.HideAndDontSave,
                layer = source.gameObject.layer
            };
            model.AddComponent<MeshFilter>().sharedMesh = mesh;
            preview = model.AddComponent<MeshRenderer>();
            preview.enabled = false;
            preview.sharedMaterials = source.sharedMaterials;
            preview.renderingLayerMask = source.renderingLayerMask;
            preview.shadowCastingMode = ShadowCastingMode.Off;
            preview.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        }

        internal void Show()
        {
            if (source == null || !source.enabled || source.forceRenderingOff || !source.gameObject.activeInHierarchy)
                return;
            // BakeMesh already compensates for the scaled player hierarchy. Keep the
            // detached preview at unit scale so the costume and feet remain aligned.
            source.BakeMesh(mesh);
            preview.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
            source.GetPropertyBlock(properties);
            preview.SetPropertyBlock(properties);
            showing = true;
            source.forceRenderingOff = true;
            preview.enabled = true;
        }

        internal void Hide()
        {
            if (!showing) return;
            if (source != null) source.forceRenderingOff = false;
            if (preview != null) preview.enabled = false;
            showing = false;
        }

        internal void Release()
        {
            Hide();
            if (preview != null) Object.DestroyImmediate(preview.gameObject);
            Object.DestroyImmediate(mesh);
        }
    }
}
