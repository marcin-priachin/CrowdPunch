using CrowdPunch.Components;
using Unity.Entities;
using Unity.Transforms;

namespace CrowdPunch.Systems.Combat
{
    internal static class AlienSpikeBurstRecording
    {
        internal static void Queue(DynamicBuffer<AlienSpikeBurst> bursts, DynamicBuffer<AlienSpikeBurstHistory> history,
            in LocalTransform pose, Entity source, in EnemyLaunchState launch, uint lifetime)
        {
            var contact = new AlienSpikeBurst
            {
                Pose = pose,
                Source = source,
                LaunchSequence = launch.LaunchSequence,
                SourceLifetime = lifetime,
                PunchSequence = launch.OriginatingPunchSequence,
                ChainDepth = launch.FeedbackChainDepth + 1
            };
            if (TryRecord(history, contact))
                bursts.Add(contact);
        }

        internal static bool TryRecord(DynamicBuffer<AlienSpikeBurstHistory> history, in AlienSpikeBurst contact)
        {
            foreach (var previous in history)
            {
                // Per-body launch counters are local. Propagated launches share the initiating punch.
                if (contact.PunchSequence != 0 ? previous.PunchSequence == contact.PunchSequence
                    : previous.Source == contact.Source && previous.LaunchSequence == contact.LaunchSequence
                        && previous.SourceLifetime == contact.SourceLifetime) return false;
            }
            history.Add(new AlienSpikeBurstHistory
            {
                Source = contact.Source, LaunchSequence = contact.LaunchSequence,
                PunchSequence = contact.PunchSequence, SourceLifetime = contact.SourceLifetime
            });
            return true;
        }
    }
}

