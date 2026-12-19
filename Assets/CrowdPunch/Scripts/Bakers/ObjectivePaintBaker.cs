using System;
using CrowdPunch.Authoring;
using CrowdPunch.Components;
using CrowdPunch.Utilities;
using Unity.Entities;
using UnityEngine;

namespace CrowdPunch.Bakers
{
    public sealed class ObjectivePaintBaker : Baker<MeshRenderer>
    {
        public override void Bake(MeshRenderer authoring)
        {
            float finish = ResolveFinish();
            if (finish != 0)
                AddComponent(GetEntity(TransformUsageFlags.Renderable), new ObjectivePaint { Value = finish });
        }

        private float ResolveFinish()
        {
            var panel = GetComponent<CoverPanelAuthoring>();
            if (panel != null)
                return panel.index == 0 || panel.index == CoverGeometry.PanelCount - 1
                    ? ObjectivePaint.Opening : ObjectivePaint.Shutter;

            if (GetComponent<TrackSocketVisualAuthoring>() != null) return ObjectivePaint.Dock;
            if (GetComponentInParent<FallingPillarAuthoring>() != null) return ObjectivePaint.Pillar;

            // Cargo, wheels and launch faces move with the track root without individual hit feedback.
            if (GetComponentInParent<TrackObjectAuthoring>() != null)
            {
                string part = GetName();
                return part == "Chunky launch target" || part == "Pale impact face" || part == "Ivory trolley strike face"
                    ? ObjectivePaint.Cart : ObjectivePaint.Panel;
            }

            string name = GetName();
            if (name == "Gate wall left" || name == "Gate wall right") return ObjectivePaint.GateWall;

            var visual = GetComponent<BarricadeVisualAuthoring>();
            if (visual == null || visual.crackStage != 0) return 0;
            var gate = GetComponent<VillageGatePieceAuthoring>();
            var shell = GetComponent<ShellFragmentAuthoring>();
            if ((gate != null && gate.kind != 0) || (shell != null && shell.kind != 0)) return 0;

            // Builders share the same solid-part kind for fittings and the panels they sit on.
            if (name.EndsWith("impact masonry", StringComparison.Ordinal) && visual.barricade != null)
            {
                DependsOn(visual.barricade);
                if (visual.barricade.exit != null) return ObjectivePaint.GateBlock;
            }
            if (name.EndsWith("strike face", StringComparison.Ordinal)) return ObjectivePaint.Strike;
            if (name == "Turquoise core lens") return ObjectivePaint.Lens;
            if (name.EndsWith("armour plate", StringComparison.Ordinal) || name == "Enamel breakaway plate")
                return ObjectivePaint.Armour;
            return ObjectivePaint.Panel;
        }
    }
}
