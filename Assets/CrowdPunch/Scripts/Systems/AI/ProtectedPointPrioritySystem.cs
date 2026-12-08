using CrowdPunch.Components;
using CrowdPunch.Systems.Combat;
using CrowdPunch.Systems.Groups;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace CrowdPunch.Systems.AI
{
    [BurstCompile, UpdateInGroup(typeof(GamePrePhysicsGroup))]
    [UpdateAfter(typeof(InputBridge.PlayerBridgeSystem))]
    [UpdateAfter(typeof(Initialization.EnemyWaveSpawnSystem))]
    [UpdateBefore(typeof(EnemyChaseSystem)), UpdateBefore(typeof(WizardCastSystem))]
    [UpdateBefore(typeof(RangedEnemyAttackSystem))]
    public partial struct ProtectedPointPrioritySystem : ISystem
    {
        public void OnCreate(ref SystemState state) { state.RequireForUpdate<ProtectedPoint>(); state.RequireForUpdate<PlayerSnapshot>(); }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            var objective = SystemAPI.GetSingleton<ProtectedPoint>();
            var owner = SystemAPI.GetSingletonEntity<ProtectedPoint>();
            var sequence = SystemAPI.GetComponent<EnemyWaveSequence>(owner);
            var selected = SystemAPI.GetBuffer<ProtectedPointAttacker>(owner);
            selected.Clear();
            var player = SystemAPI.GetSingleton<PlayerSnapshot>();
            if (objective.Failed || !player.IsAvailable || objective.MaximumPlayerAttackers <= 0) return;
            float deltaTime = SystemAPI.Time.DeltaTime;
            double now = SystemAPI.Time.ElapsedTime;
            bool hasRoom = SystemAPI.HasComponent<BarricadeRoom>(owner);
            var room = hasRoom ? SystemAPI.GetComponent<BarricadeRoom>(owner) : default;
            bool playerInRoom = !hasRoom || BarricadeRoomMovement.Contains(room, player.Position);
            var neighbors = default(NativeList<EnemySeparationNeighbor>);
            foreach (var (pose, launch, contact, ownership, archetype, entity) in
                SystemAPI.Query<RefRO<LocalTransform>, RefRO<EnemyLaunchState>, RefRO<EnemyContactDamageSettings>,
                    RefRO<EnemyWaveOwnership>, RefRO<EnemyArchetype>>()
                    .WithAll<Enemy>().WithNone<RespawnRequest>().WithEntityAccess())
            {
                if (launch.ValueRO.Phase != EnemyLaunchPhase.Active || ownership.ValueRO.Sequence != owner
                    || ownership.ValueRO.RunGeneration != sequence.RunGeneration) continue;
                if (SystemAPI.HasComponent<EnemyArmor>(entity) && now < SystemAPI.GetComponent<EnemyArmor>(entity).StaggerUntil) continue;

                float3 position = pose.ValueRO.Position;
                float3 toPlayer = player.Position - position;
                float distanceSq = math.lengthsq(toPlayer.xz);
                int index = 0;
                while (index < selected.Length && (selected[index].DistanceSq < distanceSq
                    || selected[index].DistanceSq == distanceSq && selected[index].Enemy.Index < entity.Index)) index++;
                if (index >= objective.MaximumPlayerAttackers) continue;

                switch (archetype.ValueRO.Value)
                {
                    case EnemyArchetypeKind.Baseline:
                        if (!SystemAPI.HasComponent<EnemyContactAttemptState>(entity)
                            || !EnemyContactCommitment.CanStart(math.sqrt(distanceSq), deltaTime, contact.ValueRO,
                                SystemAPI.GetComponent<EnemyContactAttemptState>(entity))) continue;
                        break;
                    case EnemyArchetypeKind.Ranged:
                        if (!playerInRoom || !SystemAPI.HasComponent<RangedEnemySettings>(entity)
                            || !SystemAPI.HasComponent<RangedAttackState>(entity)
                            || !RangedEnemyAttackSystem.CanStart(math.sqrt(distanceSq), deltaTime,
                                SystemAPI.GetComponent<RangedEnemySettings>(entity),
                                SystemAPI.GetComponent<RangedAttackState>(entity))) continue;
                        break;
                    case EnemyArchetypeKind.Wizard:
                        if (!SystemAPI.HasComponent<WizardSettings>(entity) || !SystemAPI.HasComponent<WizardCastState>(entity)) continue;
                        var wizard = SystemAPI.GetComponent<WizardSettings>(entity);
                        var cast = SystemAPI.GetComponent<WizardCastState>(entity);
                        toPlayer.y = 0;
                        if (!WizardCastSystem.IsCheckDue(wizard, cast, deltaTime) || math.sqrt(distanceSq) > wizard.EngagementRange
                            || !WizardCastSystem.RollCast(wizard, cast.RandomState, -toPlayer, player.Velocity, out _)) continue;
                        break;
                    case EnemyArchetypeKind.Dasher:
                        if (!playerInRoom || hasRoom && !BarricadeRoomMovement.Contains(room, position)
                            || !SystemAPI.HasComponent<DasherSettings>(entity) || !SystemAPI.HasComponent<DasherState>(entity)
                            || SystemAPI.GetComponent<DasherState>(entity).Phase != DasherPhase.Positioning) continue;
                        var dash = SystemAPI.GetComponent<DasherSettings>(entity);
                        float distance = math.sqrt(distanceSq);
                        if (!DasherDecisionSystem.IsInPreparationRange(distance, dash)) continue;
                        if (dash.AvoidancePolicy != DasherAvoidancePolicy.None)
                        {
                            if (!neighbors.IsCreated)
                            {
                                neighbors = new NativeList<EnemySeparationNeighbor>(Allocator.Temp);
                                foreach (var (neighborPose, neighborLaunch, _) in
                                    SystemAPI.Query<RefRO<LocalTransform>, RefRO<EnemyLaunchState>, RefRO<EnemyArchetype>>()
                                        .WithAll<Enemy>().WithNone<RespawnRequest>())
                                    if (neighborLaunch.ValueRO.Phase == EnemyLaunchPhase.Active)
                                        neighbors.Add(new EnemySeparationNeighbor { Position = neighborPose.ValueRO.Position });
                            }
                            toPlayer.y = 0;
                            if (!DasherDecisionSystem.IsPathSuitable(position, math.normalizesafe(toPlayer), distance,
                                dash, neighbors.AsArray())) continue;
                        }
                        break;
                    case EnemyArchetypeKind.Explosive:
                        if (!SystemAPI.HasComponent<ExplosiveEnemyState>(entity)
                            || SystemAPI.GetComponent<ExplosiveEnemyState>(entity).HasExploded != 0
                            || !SystemAPI.HasComponent<ExplosiveDetonationRequest>(entity)
                            || SystemAPI.IsComponentEnabled<ExplosiveDetonationRequest>(entity)
                            || distanceSq > contact.ValueRO.ContactDistanceSq(player.Radius)) continue;
                        break;
                    default:
                        if (!PlayerContactDamageSystem.HasOrdinaryContact(archetype.ValueRO.Value)
                            || math.lengthsq(toPlayer) > contact.ValueRO.ContactDistanceSq(player.Radius)
                            || LinkedPairLaunchResolution.TryGet(state.EntityManager, entity, out _, out _)) continue;
                        break;
                }

                selected.Insert(index, new ProtectedPointAttacker { Enemy = entity, DistanceSq = distanceSq });
                if (selected.Length > objective.MaximumPlayerAttackers) selected.RemoveAt(selected.Length - 1);
            }
            if (neighbors.IsCreated) neighbors.Dispose();
        }
    }
}
