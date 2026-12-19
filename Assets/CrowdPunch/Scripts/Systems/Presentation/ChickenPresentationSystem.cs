using CrowdPunch.Components;
using CrowdPunch.Configuration;
using CrowdPunch.Systems.Groups;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Rendering;
using UnityEngine;
namespace CrowdPunch.Systems.Presentation
{
    [UpdateInGroup(typeof(GamePresentationGroup))]
    public partial struct ChickenPresentationSystem : ISystem
    {
        public const float ProjectileEmission = 1.3f;
        internal static readonly float4 OrbColor = new float4(.48f, .12f, 1f, 1f);
        private UnityObjectRef<CombatVfxLibrary> library;

        public void OnCreate(ref SystemState state)
        {
            library = Resources.Load<CombatVfxLibrary>("CombatVfxLibrary");
        }

        public void OnUpdate(ref SystemState state)
        {
            foreach(var (owner,color) in SystemAPI.Query<RefRO<ChickenVisualOwner>,RefRW<URPMaterialPropertyBaseColor>>())
            {
                if(!SystemAPI.HasComponent<ChickenBoss>(owner.ValueRO.Value)) continue;
                color.ValueRW.Value=new float4(1);
            }
            var playerColor = CombatOwnershipTint.PlayerProjectileColor(library.Value);
            var returnedTint = new float3(playerColor.r, playerColor.g, playerColor.b);
            foreach (var (shot, color, emission) in SystemAPI.Query<RefRO<ChickenProjectile>,
                         RefRW<URPMaterialPropertyBaseColor>, RefRW<URPMaterialPropertyEmissionColor>>())
            {
                float3 tint = shot.ValueRO.Redirected != 0 ? returnedTint : OrbColor.xyz;
                color.ValueRW.Value = new float4(tint, 1);
                emission.ValueRW.Value = new float4(tint * ProjectileEmission, 1);
            }
        }
    }
}
