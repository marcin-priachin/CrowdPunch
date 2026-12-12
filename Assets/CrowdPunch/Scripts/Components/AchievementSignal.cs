using Unity.Entities;

namespace CrowdPunch.Components
{
    internal enum AchievementEvent : byte
    {
        Unlock, Explosion, SporellaKnockout, CargoReversed, WraithDowning
    }

    // Only the presentation bridge reads these. Never retain a pooled entity for later lookup.
    [InternalBufferCapacity(8)]
    internal struct AchievementSignal : IBufferElementData
    {
        public AchievementEvent Event;
        public CampaignAchievement Award;
        public uint Punch;
        public Entity Emitter;
        public uint Lifetime;
    }

    internal struct AchievementInbox : IComponentData
    {
        public Entity Score;
    }
}
