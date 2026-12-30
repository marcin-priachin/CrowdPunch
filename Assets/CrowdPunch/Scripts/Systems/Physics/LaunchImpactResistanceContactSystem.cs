using CrowdPunch.Components;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Physics;
using Unity.Physics.Systems;

namespace CrowdPunch.Systems.Physics
{
    [BurstCompile, UpdateInGroup(typeof(PhysicsSimulationGroup))]
    [UpdateAfter(typeof(PhysicsCreateContactsGroup)), UpdateBefore(typeof(PhysicsCreateJacobiansGroup))]
    public partial struct LaunchImpactResistanceContactSystem : ISystem
    {
        public void OnCreate(ref SystemState state) => state.RequireForUpdate<EnemyLaunchState>();

        internal static void RequireResistantTargets(ref SystemState state) =>
            state.RequireAnyForUpdate(
                state.GetEntityQuery(ComponentType.ReadOnly<ElitePunchState>()),
                state.GetEntityQuery(ComponentType.ReadOnly<DinoBoss>()),
                state.GetEntityQuery(ComponentType.ReadOnly<MushroomBodyHit>()),
                state.GetEntityQuery(ComponentType.ReadOnly<SporellaSettings>()));

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            if (SystemAPI.GetSingleton<SimulationSingleton>().Type == SimulationType.NoPhysics) return;
            var world = SystemAPI.GetSingleton<PhysicsWorldSingleton>().PhysicsWorld;
            state.Dependency = new MarkContacts
            {
                Arcade = SystemAPI.TryGetSingleton<EnemyLaunchSettings>(out var settings) && settings.Arcade.Enabled,
                Dashers = SystemAPI.GetComponentLookup<DasherState>(true),
                Endpoints = SystemAPI.GetComponentLookup<LinkedPairEndpoint>(true),
                Segments = SystemAPI.GetComponentLookup<SnakeSegment>(true),
                Heads = SystemAPI.GetComponentLookup<SnakeHead>(true),
                BossParts = SystemAPI.GetComponentLookup<BossPart>(true),
                Tiers = SystemAPI.GetComponentLookup<EnemyTier>(true),
                Dinos = SystemAPI.GetComponentLookup<DinoBoss>(true),
                Mushrooms = SystemAPI.GetBufferLookup<MushroomBodyHit>(true),
                Sporellas = SystemAPI.GetComponentLookup<SporellaSettings>(true),
                Launches = SystemAPI.GetComponentLookup<EnemyLaunchState>(true)
            }.Schedule(SystemAPI.GetSingleton<SimulationSingleton>(), ref world, state.Dependency);
        }

        internal static bool Resists(Entity target, Entity source,
            in ComponentLookup<EnemyTier> tiers, in ComponentLookup<DinoBoss> dinos,
            in ComponentLookup<EnemyLaunchState> launches, in BufferLookup<MushroomBodyHit> mushrooms,
            in ComponentLookup<SporellaSettings> sporellas)
        {
            if (!launches.TryGetComponent(source, out var launch) || launch.Phase != EnemyLaunchPhase.Launched) return false;
            if (dinos.HasComponent(target) || tiers.TryGetComponent(target, out var tier) && tier.Value == EnemyCombatTier.Elite)
                return true;
            return (mushrooms.HasBuffer(target)
                    || sporellas.TryGetComponent(target, out var sporella) && sporella.FireInPlaceOnHit)
                && launches.TryGetComponent(target, out var stationary)
                && stationary.Phase is EnemyLaunchPhase.Active or EnemyLaunchPhase.Recovering;
        }

        [BurstCompile]
        private struct MarkContacts : IContactsJob
        {
            public bool Arcade;
            [ReadOnly] public ComponentLookup<DasherState> Dashers;
            [ReadOnly] public ComponentLookup<LinkedPairEndpoint> Endpoints;
            [ReadOnly] public ComponentLookup<SnakeSegment> Segments;
            [ReadOnly] public ComponentLookup<SnakeHead> Heads;
            [ReadOnly] public ComponentLookup<BossPart> BossParts;
            [ReadOnly] public ComponentLookup<EnemyTier> Tiers;
            [ReadOnly] public ComponentLookup<DinoBoss> Dinos;
            [ReadOnly] public BufferLookup<MushroomBodyHit> Mushrooms;
            [ReadOnly] public ComponentLookup<SporellaSettings> Sporellas;
            [ReadOnly] public ComponentLookup<EnemyLaunchState> Launches;

            private bool InFlight(Entity entity) =>
                Launches.TryGetComponent(entity, out var launch) && launch.Phase == EnemyLaunchPhase.Launched
                && Tiers.TryGetComponent(entity, out var tier) && tier.Value == EnemyCombatTier.Normal
                && !Dashers.HasComponent(entity) && !Endpoints.HasComponent(entity) && !Heads.HasComponent(entity)
                && !Segments.HasComponent(entity) && !BossParts.HasComponent(entity);

            public void Execute(ref ModifiableContactHeader header, ref ModifiableContactPoint contact)
            {
                // Native fallback uses the same sliding rule as V5. Do not spend
                // the horizontal slowdown twice or convert yaw to launch speed.
                if (Arcade && (InFlight(header.EntityA) || InFlight(header.EntityB)))
                    header.CoefficientOfFriction = 0f;
                // The solver allocates mass-factor storage when building this Jacobian.
                if (Resists(header.EntityA, header.EntityB, Tiers, Dinos, Launches, Mushrooms, Sporellas)
                    || Resists(header.EntityB, header.EntityA, Tiers, Dinos, Launches, Mushrooms, Sporellas))
                    header.JacobianFlags |= JacobianFlags.EnableMassFactors;
            }
        }
    }
}
