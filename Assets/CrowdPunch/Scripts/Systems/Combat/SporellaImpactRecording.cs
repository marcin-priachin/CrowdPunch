using CrowdPunch.Components;
using Unity.Entities;
using Unity.Mathematics;

namespace CrowdPunch.Systems.Combat
{
    internal static class SporellaImpactRecording
    {
        internal static SporellaImpactBurst BodyLaunch(uint sequence, float3 incoming) => new SporellaImpactBurst
        {
            LaunchSequence = sequence,
            Sweep = new SporellaSweep { Forward = incoming }
        };

        internal static void QueueInPlace(ref SporellaImpactBurst burst, DynamicBuffer<SporellaImpactHistory> history,
            Entity source, uint lifetime, in EnemyLaunchState launch, float3 direction, int chainDepth)
        {
            if (burst.InPlace || (source != Entity.Null || launch.OriginatingPunchSequence != 0)
                && !TryRecord(history, source, lifetime, launch)) return;
            burst = new SporellaImpactBurst
            {
                InPlace = true,
                Sweep = new SporellaSweep { Forward = direction },
                Shot = new SporellaProjectile
                {
                    PunchSequence = launch.OriginatingPunchSequence, ChainDepth = chainDepth,
                    FallbackChain = EnemyLaunchTransition.GetFallbackChain(source, lifetime, launch)
                }
            };
        }

        internal static bool TryRecord(DynamicBuffer<SporellaImpactHistory> history, Entity emitter,
            uint lifetime, in EnemyLaunchState launch)
        {
            var origin = EnemyLaunchTransition.GetFallbackChain(emitter, lifetime, launch);
            var chain = new SporellaImpactHistory
            {
                PunchSequence = launch.OriginatingPunchSequence, Source = origin.Source,
                SourceLifetime = origin.Lifetime, LaunchSequence = origin.Sequence
            };
            foreach (var previous in history)
            {
                bool same = chain.PunchSequence != 0 ? previous.PunchSequence == chain.PunchSequence
                    : previous.PunchSequence == 0 && previous.Source == chain.Source
                        && previous.SourceLifetime == chain.SourceLifetime && previous.LaunchSequence == chain.LaunchSequence;
                if (same) return false;
            }

            history.Add(chain);
            return true;
        }
    }
}
