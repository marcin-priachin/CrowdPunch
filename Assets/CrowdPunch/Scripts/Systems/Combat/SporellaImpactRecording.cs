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
            Entity source, uint lifetime, in EnemyLaunchState launch, float3 direction, int chainDepth, float impulse)
        {
            // Once the first shot has locked the arena and aim, the sweep owns the turn.
            if (burst.InPlace && (burst.Shot.Arena != Entity.Null || impulse <= burst.PendingImpulse)) return;
            var chain = GetChain(source, lifetime, launch);
            if ((chain.Source != Entity.Null || chain.PunchSequence != 0) && HasRecorded(history, chain)) return;
            burst = new SporellaImpactBurst
            {
                InPlace = true,
                DirectPunch = source == Entity.Null,
                PendingChain = chain,
                PendingImpulse = impulse,
                Sweep = new SporellaSweep { Forward = direction },
                Shot = new SporellaProjectile
                {
                    ChainDepth = chainDepth,
                    FallbackChain = new LaunchChainOrigin
                    {
                        Source = chain.Source, Lifetime = chain.SourceLifetime, Sequence = chain.LaunchSequence
                    }
                }
            };
        }

        internal static bool TryRecord(DynamicBuffer<SporellaImpactHistory> history, Entity emitter,
            uint lifetime, in EnemyLaunchState launch)
        {
            var chain = GetChain(emitter, lifetime, launch);
            if (HasRecorded(history, chain)) return false;
            history.Add(chain);
            return true;
        }

        private static SporellaImpactHistory GetChain(Entity source, uint lifetime, in EnemyLaunchState launch)
        {
            var origin = EnemyLaunchTransition.GetFallbackChain(source, lifetime, launch);
            return new SporellaImpactHistory
            {
                PunchSequence = launch.OriginatingPunchSequence, Source = origin.Source,
                SourceLifetime = origin.Lifetime, LaunchSequence = origin.Sequence
            };
        }

        private static bool HasRecorded(DynamicBuffer<SporellaImpactHistory> history, in SporellaImpactHistory chain)
        {
            foreach (var previous in history)
            {
                bool same = chain.PunchSequence != 0 ? previous.PunchSequence == chain.PunchSequence
                    : previous.PunchSequence == 0 && previous.Source == chain.Source
                        && previous.SourceLifetime == chain.SourceLifetime && previous.LaunchSequence == chain.LaunchSequence;
                if (same) return true;
            }
            return false;
        }
    }
}
