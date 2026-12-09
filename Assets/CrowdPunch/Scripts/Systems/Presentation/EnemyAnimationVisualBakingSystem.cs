using CrowdPunch.Components;
using Unity.Collections;
using Unity.Entities;
using Unity.Entities.Hybrid.Baking;
using Unity.Mathematics;
using Unity.Rendering;

namespace CrowdPunch.Systems.Presentation
{
    // Entities Graphics creates separate rendering entities for skinned submeshes.
    [WorldSystemFilter(WorldSystemFilterFlags.BakingSystem)]
    [UpdateInGroup(typeof(PostBakingSystemGroup))]
    public partial struct EnemyAnimationVisualBakingSystem : ISystem
    {
        public void OnUpdate(ref SystemState state)
        {
            using var commands = new EntityCommandBuffer(Allocator.Temp);
            using var dinoBodies = new NativeHashMap<Entity, Entity>(1, Allocator.Temp);
            foreach (var (animation, grounding, entity) in SystemAPI.Query<RefRO<EnemyAnimation>, RefRO<EnemyAnimationGrounding>>()
                         .WithOptions(EntityQueryOptions.IncludePrefab | EntityQueryOptions.IncludeDisabledEntities).WithEntityAccess())
                if (grounding.ValueRO.PlantOnGround) dinoBodies.TryAdd(animation.ValueRO.Owner, entity);

            foreach (var (animation, additional, animationEntity) in SystemAPI.Query<RefRO<EnemyAnimation>, DynamicBuffer<AdditionalEntitiesBakingData>>()
                         .WithOptions(EntityQueryOptions.IncludePrefab | EntityQueryOptions.IncludeDisabledEntities).WithEntityAccess())
            {
                bool chicken = SystemAPI.HasComponent<ChickenBoss>(animation.ValueRO.Owner);
                bool rolling = SystemAPI.HasComponent<RollingBoss>(animation.ValueRO.Owner);
                bool dino = SystemAPI.HasComponent<DinoBoss>(animation.ValueRO.Owner);
                bool groundedEquipment = dinoBodies.TryGetValue(animation.ValueRO.Owner, out Entity body) && body != animationEntity;
                if (groundedEquipment)
                    commands.AddComponent(animationEntity, new DinoEquipmentGrounding { Body = body });
                bool gatekeeper = SystemAPI.HasComponent<BossPart>(animation.ValueRO.Owner);
                // Bakers write to the animation entity. Transfer origin lookups to the enemy root.
                if (SystemAPI.HasComponent<RangedProjectileOrigin>(animationEntity))
                {
                    commands.AddComponent(animation.ValueRO.Owner, SystemAPI.GetComponent<RangedProjectileOrigin>(animationEntity));
                    commands.RemoveComponent<RangedProjectileOrigin>(animationEntity);
                }
                if (SystemAPI.HasComponent<WizardSporeOrigin>(animationEntity))
                {
                    commands.AddComponent(animation.ValueRO.Owner, SystemAPI.GetComponent<WizardSporeOrigin>(animationEntity));
                    commands.RemoveComponent<WizardSporeOrigin>(animationEntity);
                }
                if (animation.ValueRO.SpawnMotion >= 0 && animation.ValueRO.SpawnMotion < EnemyAnimationSamples.MotionCount
                    && SystemAPI.HasComponent<EnemySpawnAnimation>(animation.ValueRO.Owner))
                    commands.SetComponent(animation.ValueRO.Owner, new EnemySpawnAnimation
                    {
                        Duration = animation.ValueRO.Samples.Value.Durations[animation.ValueRO.SpawnMotion]
                    });
                if (!chicken && !rolling && !dino && !gatekeeper) commands.AddComponent(animation.ValueRO.Owner, new EnemyLandingAnimation
                {
                    Visual = animationEntity,
                    Duration = animation.ValueRO.Samples.Value.Durations[EnemyAnimationSamples.ImpactMotion],
                    OrdinaryDefeatDuration = (EnemyAnimationProfile)animation.ValueRO.Profile switch
                    {
                        EnemyAnimationProfile.Explosive => animation.ValueRO.Samples.Value.Durations[8],
                        EnemyAnimationProfile.Sporella => animation.ValueRO.Samples.Value.Durations[EnemyAnimationSamples.ImpactMotion],
                        _ => 0f
                    }
                });
                foreach (var child in additional)
                {
                    Entity entity = child.Value;
                    if (!SystemAPI.HasComponent<RenderBounds>(entity)) continue;
#if UNITY_6000_6
                    commands.AddComponent<EnemyDeformationMeshPending>(entity);
#endif
                    if (SystemAPI.HasComponent<EnemyTrailVisual>(animationEntity))
                        commands.AddComponent(entity, new EnemyPerimeterRenderer { Animation = animationEntity });
                    if (groundedEquipment || SystemAPI.HasComponent<EnemyAnimationGrounding>(animationEntity))
                        commands.AddComponent(entity, new EnemyGroundingVisual
                        {
                            Animation = animationEntity,
                            AuthoredBounds = SystemAPI.GetComponent<RenderBounds>(entity).Value
                        });
                    if (animation.ValueRO.Profile == (byte)EnemyAnimationProfile.Wizard)
                        commands.AddComponent(entity, new EnemyAnimationBounds
                        {
                            Animation = animationEntity,
                            Original = SystemAPI.GetComponent<RenderBounds>(entity).Value
                        });
                    if (SystemAPI.HasComponent<EnemyArmorVisual>(animationEntity))
                    {
                        var armorVisual = SystemAPI.GetComponent<EnemyArmorVisual>(animationEntity);
                        armorVisual.AuthoredBounds = SystemAPI.GetComponent<RenderBounds>(entity).Value;
                        if (entity == animationEntity) commands.SetComponent(entity, armorVisual);
                        else commands.AddComponent(entity, armorVisual);
                    }
                    if (gatekeeper)
                    {
                        commands.AddComponent(entity, new BossVisualOwner { Value = animation.ValueRO.Owner, Color = new float4(1) });
                        commands.AddComponent<GatekeeperHandStunTint>(entity);
                    }
                    else if (dino) commands.AddComponent(entity, new DinoVisualOwner { Value = animation.ValueRO.Owner });
                    else if (rolling) continue; // Spike uses authored animation and its constant source palette.
                    else if (chicken) commands.AddComponent(entity, new ChickenVisualOwner { Value = animation.ValueRO.Owner });
                    else
                    {
                        commands.AddComponent<EnemyVisualDeformation>(entity);
                        commands.AddComponent(entity, new EnemyVisualOwner { Value = animation.ValueRO.Owner, UsesAtlas = 1,
                            AnimationDriven = (byte)(animation.ValueRO.Profile == (byte)EnemyAnimationProfile.Goblin
                                || animation.ValueRO.Profile == (byte)EnemyAnimationProfile.GoblinArmored
                                || animation.ValueRO.Profile == (byte)EnemyAnimationProfile.Dasher
                                || animation.ValueRO.Profile == (byte)EnemyAnimationProfile.Dragon
                                || animation.ValueRO.Profile == (byte)EnemyAnimationProfile.AlienSpike
                                || animation.ValueRO.Profile == (byte)EnemyAnimationProfile.Ninja
                                || animation.ValueRO.Profile == (byte)EnemyAnimationProfile.Trail
                                || animation.ValueRO.Profile == (byte)EnemyAnimationProfile.Wizard
                                || animation.ValueRO.Profile == (byte)EnemyAnimationProfile.Slime
                                || animation.ValueRO.Profile == (byte)EnemyAnimationProfile.SlimeSegment
                                || animation.ValueRO.Profile == (byte)EnemyAnimationProfile.Explosive ? 1 : 0) });
                        if (SystemAPI.HasComponent<SnakeHead>(animation.ValueRO.Owner)
                            || animation.ValueRO.Profile == (byte)EnemyAnimationProfile.SlimeSegment)
                        {
                            commands.AddComponent(entity, new SnakeBodyColor { Value = new float4(1f) });
                            commands.AddComponent<SnakeBodyTintAmount>(entity);
                        }
                    }
                    if (!gatekeeper) commands.AddComponent(entity, new URPMaterialPropertyBaseColor { Value = new float4(1f) });
                }
            }
            commands.Playback(state.EntityManager);
        }
    }
}
