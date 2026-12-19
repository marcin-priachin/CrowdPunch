using CrowdPunch.Authoring;
using CrowdPunch.Components;
using Unity.Entities;
using Unity.Rendering;
using CrowdPunch.Systems.Presentation;
namespace CrowdPunch.Bakers
{
    public sealed class ChickenProjectileBaker : Baker<ChickenProjectileAuthoring>
    {
        public override void Bake(ChickenProjectileAuthoring a)
        {
            var e=GetEntity(TransformUsageFlags.Dynamic);
            AddComponent<ChickenProjectile>(e); AddComponent<PunchAimAssistTarget>(e);
            AddBuffer<ChickenProjectileHit>(e);
            AddComponent(e,new URPMaterialPropertyBaseColor { Value=ChickenPresentationSystem.OrbColor });
            AddComponent<URPMaterialPropertyEmissionColor>(e);
        }
    }
}
