using System.Collections.Generic;
using CrowdPunch.Components;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace CrowdPunch.Systems.Combat
{
    // CHICKEN-005 / ROLL-005: the first accepted entry starts protection. Keep every
    // entry for history consumption, including those subsequently blocked by protection.
    internal struct BossHitOrder : IComparer<ChickenHit>, IComparer<RollingHit>
    {
        public ComponentLookup<LocalTransform> Transforms;

        public int Compare(ChickenHit a, ChickenHit b)
        {
            int order = b.ReturnedOrb.Pending.CompareTo(a.ReturnedOrb.Pending);
            if (order != 0) return order;
            return Compare(a.Damage, a.PunchSequence, a.ReturnedOrb.Pending != 0 ? a.ReturnedOrb.Position : Position(a.Source),
                b.Damage, b.PunchSequence, b.ReturnedOrb.Pending != 0 ? b.ReturnedOrb.Position : Position(b.Source));
        }

        public int Compare(RollingHit a, RollingHit b) =>
            Compare(a.Damage, a.PunchSequence, Position(a.Source), b.Damage, b.PunchSequence, Position(b.Source));

        private float3 Position(Entity source) =>
            Transforms.TryGetComponent(source, out var pose) ? pose.Position : default;

        public static int Compare(float damageA, uint punchA, float3 pointA, float damageB, uint punchB, float3 pointB)
        {
            int order = damageB.CompareTo(damageA);
            if (order != 0) return order;
            order = punchB.CompareTo(punchA);
            return order != 0 ? order : ImpactPriority.ComparePosition(pointA, pointB);
        }
    }
}
