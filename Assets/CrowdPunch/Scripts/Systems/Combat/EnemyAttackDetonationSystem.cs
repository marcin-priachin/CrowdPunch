using CrowdPunch.Components;
using CrowdPunch.Systems.Groups;
using CrowdPunch.Systems.Lifetime;
using CrowdPunch.Systems.Physics;
using Unity.Entities;

namespace CrowdPunch.Systems.Combat
{
    // These attacks can consume launches from the first explosion pass.
    [CreateAfter(typeof(ExplosionResolutionSystem))]
    [UpdateInGroup(typeof(GamePostPhysicsGroup))]
    [UpdateAfter(typeof(SporellaProjectileSystem)), UpdateAfter(typeof(MushroomBeamSystem))]
    [UpdateAfter(typeof(ChickenProjectileSystem))]
    [UpdateAfter(typeof(TrailDamageSystem))]
    [UpdateBefore(typeof(EnemyRecoverySystem)), UpdateBefore(typeof(PlayerContactDamageSystem))]
    [UpdateBefore(typeof(ChickenDamageSystem)), UpdateBefore(typeof(RollingDamageSystem))]
    [UpdateBefore(typeof(BarricadeCrowdReplenishmentSystem)), UpdateBefore(typeof(ShellExploderReplenishmentSystem))]
    public partial class EnemyAttackDetonationSystem : SystemBase
    {
        private ExplosionResolutionSystem explosions;

        protected override void OnCreate()
        {
            explosions = World.GetOrCreateSystemManaged<ExplosionResolutionSystem>();
            RequireForUpdate<PlayerSnapshot>();
        }

        protected override void OnUpdate() => explosions.ResolvePending(SystemAPI.GetSingleton<PlayerSnapshot>());
    }
}
