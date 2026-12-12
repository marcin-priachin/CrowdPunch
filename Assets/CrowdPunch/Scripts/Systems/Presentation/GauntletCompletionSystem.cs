using CrowdPunch.Components;
using CrowdPunch.Mono.Levels;
using CrowdPunch.Mono.Player;
using CrowdPunch.Mono.UI;
using CrowdPunch.Systems.Groups;
using CrowdPunch.Systems.Lifetime;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;

namespace CrowdPunch.Systems.Presentation
{
    /// <summary>Reports the loaded encounter's authoritative clear condition once.</summary>
    [UpdateInGroup(typeof(GamePresentationGroup))]
    [UpdateAfter(typeof(EnemyAnimationSystem))]
    public partial class GauntletCompletionSystem : SystemBase
    {
        private bool completionReported;
        private bool failureReported;
        private Entity trackedSubject;
        private uint observedRestart;

        protected override void OnUpdate()
        {
            if (observedRestart != GameRestartRegistry.Sequence)
            {
                observedRestart = GameRestartRegistry.Sequence;
                completionReported = failureReported = false;
                trackedSubject = Entity.Null;
            }
            if (FeedbackTimeController.IsTransitioning) return;

            var waveOutcome = World.GetExistingSystemManaged<WaveClearOutcomeSystem>();
            bool waveWon = waveOutcome != null && waveOutcome.HasWon;
            bool hasProtectedPoint = SystemAPI.TryGetSingleton<ProtectedPoint>(out var point);
            if (hasProtectedPoint && point.Failed && !waveWon)
            {
                bool hasFocus = TryGetSubjectPosition(point.BreachingEnemy, out var failurePosition);
                if (!failureReported) GauntletFailureRegistry.ReportFailure(hasFocus ? failurePosition : null);
                else if (hasFocus) GauntletFailureRegistry.UpdateFocus(failurePosition);
                failureReported = true;
                completionReported = false;
                return;
            }
            failureReported = false;
            bool isComplete = waveWon;
            var kind = GauntletCompletionKind.Gauntlet;
            Entity subject = Entity.Null;
            Vector3? focus = null;
            if (waveWon && !completionReported && waveOutcome.Subject.Entity != Entity.Null)
            {
                subject = waveOutcome.Subject.Entity;
                focus = waveOutcome.Subject.Position;
            }
            if (hasProtectedPoint)
            {
                kind = GauntletCompletionKind.Objective;
                float height = SystemAPI.TryGetSingleton<ArenaGroundPlane>(out var ground) ? ground.SurfaceHeight : 0f;
                subject = Entity.Null;
                focus = new Vector3(point.Center.x, height, point.Center.y);
            }
            // BARRICADE-001: surviving enemies are irrelevant; reaching the exposed exit is required.
            bool hasBarricade = false, allBarricadesComplete = true;
            double bestWall = double.NegativeInfinity;
            var player = SystemAPI.TryGetSingleton<PlayerSnapshot>(out var snapshot) ? snapshot : default;
            foreach (var (wall, entity) in SystemAPI.Query<RefRO<Barricade>>().WithEntityAccess())
            {
                hasBarricade = true;
                bool destruction = wall.ValueRO.CompleteOnDestruction != 0;
                float exitDistance = math.distancesq(player.Position.xz, wall.ValueRO.ExitPosition.xz);
                bool cleared = wall.ValueRO.HitsRemaining == 0 && (destruction || player.IsAvailable
                    && exitDistance <= wall.ValueRO.ExitRadius * wall.ValueRO.ExitRadius);
                allBarricadesComplete &= cleared;
                double priority = destruction ? wall.ValueRO.LastHitTime : -exitDistance;
                if (!cleared || priority <= bestWall) continue;
                bestWall = priority;
                subject = destruction ? entity : Entity.Null;
                focus = destruction ? wall.ValueRO.LastHitPosition : wall.ValueRO.ExitPosition;
            }
            if (hasBarricade)
            {
                isComplete = allBarricadesComplete;
                kind = GauntletCompletionKind.Objective;
            }

            // BOSS-007: the boss owns completion even when the arena has other clear conditions.
            foreach (var (boss, entity) in SystemAPI.Query<RefRO<BossEncounter>>().WithEntityAccess())
                SetBossResult(boss.ValueRO.Cycle == BossCycle.Defeated, entity);
            foreach (var (boss, entity) in SystemAPI.Query<RefRO<ChickenBoss>>().WithEntityAccess())
                SetBossResult(boss.ValueRO.Phase == ChickenPhase.Defeated, entity);
            foreach (var (boss, entity) in SystemAPI.Query<RefRO<RollingBoss>>().WithEntityAccess())
                SetBossResult(boss.ValueRO.Phase == RollingPhase.Defeated, entity);
            foreach (var (boss, entity) in SystemAPI.Query<RefRO<DinoBoss>>().WithEntityAccess())
                SetBossResult(boss.ValueRO.Phase == DinoPhase.Defeated, entity);
            foreach (var (boss, entity) in SystemAPI.Query<RefRO<FinaleBoss>>().WithEntityAccess())
                SetBossResult(boss.ValueRO.Phase == FinalePhase.Defeated, entity);

            if (isComplete && !completionReported)
            {
                completionReported = true;
                trackedSubject = subject;
                SystemAPI.TryGetSingleton<LevelClearScore>(out var score);
                GauntletCompletionRegistry.ReportCompletion(waveWon ? waveOutcome.Score : score,
                    TryGetSubjectPosition(subject, out var position) ? position : focus, kind);
            }
            else if (isComplete)
            {
                if (TryGetSubjectPosition(trackedSubject, out var position))
                    GauntletCompletionRegistry.UpdateFocus(position);
                if (SystemAPI.TryGetSingleton<LevelClearScore>(out var latest) && latest.UsesObjectiveScoring)
                    GauntletCompletionRegistry.UpdateScore(latest);
            }
            else if (!isComplete)
            {
                completionReported = false;
            }

            void SetBossResult(bool defeated, Entity entity)
            {
                isComplete = defeated;
                kind = GauntletCompletionKind.Boss;
                subject = entity;
                focus = null;
            }
        }

        private bool TryGetSubjectPosition(Entity entity, out Vector3 position)
        {
            position = default;
            if (entity == Entity.Null || !EntityManager.HasComponent<LocalTransform>(entity)
                || EntityManager.HasComponent<Disabled>(entity)
                || EntityManager.HasComponent<RespawnRequest>(entity)
                    && EntityManager.GetComponentData<RespawnRequest>(entity).IsPooled != 0)
                return false;
            float3 worldPosition = EntityManager.GetComponentData<LocalTransform>(entity).Position;
            position = worldPosition;
            return math.all(math.isfinite(worldPosition));
        }
    }
}
