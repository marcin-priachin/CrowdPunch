using Unity.Entities;

namespace CrowdPunch.Components
{
    /// <summary>
    /// Pending damage to apply without changing archetypes every hit.
    /// </summary>
    public struct DamageRequest : IComponentData, IEnableableComponent
    {
        public float Amount;
        public uint DefeatPunchSequence;
        public byte PlayDefeatAnimation;

        public void Add(float amount, float currentHealth, uint punchSequence, bool playDefeatAnimation = false)
        {
            // Preserve the first queued hit that crosses zero.
            if (Amount < currentHealth && Amount + amount >= currentHealth)
            {
                DefeatPunchSequence = punchSequence;
                PlayDefeatAnimation = (byte)(playDefeatAnimation ? 1 : 0);
            }
            Amount += amount;
        }
    }
}
