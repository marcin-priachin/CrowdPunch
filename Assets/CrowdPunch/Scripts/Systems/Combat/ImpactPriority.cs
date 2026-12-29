using CrowdPunch.Components;
using Unity.Mathematics;

namespace CrowdPunch.Systems.Combat
{
    // COMBAT-012 / ENEMY-007. Earlier sweep entries win. For simultaneous entries,
    // use impact strength and chain data before geometry, never chunk or entity order.
    internal struct ImpactPriority : System.IComparable<ImpactPriority>
    {
        public float Fraction, Strength, Damage;
        public EnemyLaunchOwner Owner;
        public uint Punch;
        public int Depth;
        public float3 Position, Direction;

        public int CompareTo(ImpactPriority other)
        {
            int order = Fraction.CompareTo(other.Fraction);
            if (order != 0) return order;
            order = other.Strength.CompareTo(Strength);
            if (order != 0) return order;
            order = other.Damage.CompareTo(Damage);
            if (order != 0) return order;
            order = OwnerRank(Owner).CompareTo(OwnerRank(other.Owner));
            if (order != 0) return order;
            order = other.Punch.CompareTo(Punch);
            if (order != 0) return order;
            order = Depth.CompareTo(other.Depth);
            if (order != 0) return order;
            order = ComparePosition(Position, other.Position);
            return order != 0 ? order : ComparePosition(Direction, other.Direction);
        }

        internal static int OwnerRank(EnemyLaunchOwner owner) => owner switch
        {
            EnemyLaunchOwner.Player => 0,
            EnemyLaunchOwner.Enemy => 1,
            EnemyLaunchOwner.Boss => 2,
            EnemyLaunchOwner.Environment => 3,
            _ => 4
        };

        internal static int ComparePosition(float3 a, float3 b)
        {
            int order = a.x.CompareTo(b.x);
            if (order != 0) return order;
            order = a.z.CompareTo(b.z);
            return order != 0 ? order : a.y.CompareTo(b.y);
        }
    }
}
