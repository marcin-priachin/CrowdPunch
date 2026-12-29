using CrowdPunch.Components;
using CrowdPunch.Systems.Groups;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

namespace CrowdPunch.Systems.Combat
{
    [UpdateInGroup(typeof(GamePostPhysicsGroup)), UpdateAfter(typeof(ExplosionResolutionSystem))]
    [UpdateBefore(typeof(Lifetime.BossCrowdReplenishmentSystem))]
    public partial struct RollingDamageSystem : ISystem
    {
        public void OnUpdate(ref SystemState state)
        {
            var em=state.EntityManager;
            var order = new BossHitOrder { Transforms = SystemAPI.GetComponentLookup<Unity.Transforms.LocalTransform>(true) };
            foreach(var (boss,health,tuning,hits,history,e) in
                SystemAPI.Query<RefRW<RollingBoss>,RefRW<Health>,RefRO<RollingTuning>,DynamicBuffer<RollingHit>,DynamicBuffer<RollingHitHistory>>().WithEntityAccess())
            {
                for(int i=history.Length-1;i>=0;i--)
                {
                    var old=history[i];
                    if(!em.Exists(old.Source)
                        || em.HasComponent<EnemyLaunchState>(old.Source) && em.GetComponentData<EnemyLaunchState>(old.Source).LaunchSequence!=old.Launch
                        || em.HasComponent<EnemyLifetime>(old.Source) && em.GetComponentData<EnemyLifetime>(old.Source).Generation!=old.Lifetime)
                        history.RemoveAt(i);
                }
                if (hits.Length > 1) hits.AsNativeArray().Sort(order);
                foreach(var hit in hits)
                {
                    bool duplicate=false;
                    foreach(var old in history) if(old.Source==hit.Source && old.Launch==hit.Launch && old.Lifetime==hit.Lifetime) { duplicate=true; break; }
                    if(duplicate) continue;
                    history.Add(new RollingHitHistory { Source=hit.Source,Launch=hit.Launch,Lifetime=hit.Lifetime });
                    ref var rolling = ref boss.ValueRW;
                    bool windingUp = rolling.Phase == RollingPhase.WindUp;
                    float before = health.ValueRO.Current;
                    if (!RollingDamageResolution.Apply(ref rolling, ref health.ValueRW, tuning.ValueRO, hit.Damage,
                        SystemAPI.Time.ElapsedTime)) continue;

                    if (windingUp && health.ValueRO.Current <= 0f)
                        AchievementRecording.Unlock(em, CampaignAchievement.BeforeYouRoll);
                    if (hit.PunchSequence != 0 && em.HasComponent<LocalTransform>(e))
                        ObjectiveScoreCredit.Record(em, e, hit.PunchSequence, ObjectiveScoreCredit.HealthLoss(before,
                            health.ValueRO.Current, health.ValueRO.Max, ObjectiveScoreCredit.BossHealth), em.GetComponentData<LocalTransform>(e).Position);
                    float3 fromSource = float3.zero;
                    if (em.HasComponent<LocalTransform>(hit.Source) && em.HasComponent<LocalTransform>(e))
                        fromSource = em.GetComponentData<LocalTransform>(hit.Source).Position
                            - em.GetComponentData<LocalTransform>(e).Position;
                    fromSource.y = 0f;
                    rolling.HitDirection = math.normalizesafe(fromSource, -rolling.Direction);
                    rolling.HitEffectPending = 1;
                }
                if(boss.ValueRO.Phase==RollingPhase.Defeated) em.SetComponentData(e,new PhysicsVelocity());
                hits.Clear();
            }
        }
    }
}
