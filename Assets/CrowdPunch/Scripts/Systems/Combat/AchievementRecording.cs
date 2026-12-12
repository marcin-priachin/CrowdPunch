using CrowdPunch.Components;
using CrowdPunch.Systems.Lifetime;
using Unity.Entities;

namespace CrowdPunch.Systems.Combat
{
    internal static class AchievementRecording
    {
        internal static void Unlock(EntityManager em, CampaignAchievement award) =>
            Record(em, new AchievementSignal { Award = award });

        // Resolve the world's existing score entity only on qualifying events.
        internal static void Record(EntityManager em, AchievementSignal signal)
        {
            var owner = em.WorldUnmanaged.GetExistingUnmanagedSystem<EnemyWaveDefeatCountSystem>();
            if (owner == SystemHandle.Null) return;
            var inbox = em.GetComponentData<AchievementInbox>(owner);
            em.GetBuffer<AchievementSignal>(inbox.Score).Add(signal);
        }
    }
}
