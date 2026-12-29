using Unity.Mathematics;

namespace CrowdPunch.Systems.Combat
{
    // ENEMY-012/014. Ties affect direction only. Never stack or cancel the authored push.
    internal struct ContactPushDirection
    {
        private double3 sum;
        private float3 fallback;

        public void Add(float3 unitDirection)
        {
            // Sum in double precision so swapping contributors cannot amplify float rounding
            // when the directions nearly cancel. Prefer an actual push in +X, then +Z, then +Y order.
            sum += (double3)unitDirection;
            if (math.all(fallback == 0) || ImpactPriority.ComparePosition(unitDirection, fallback) > 0)
                fallback = unitDirection;
        }

        public readonly float3 Direction =>
            math.lengthsq(sum) <= 1e-8 ? fallback : (float3)math.normalize(sum);
    }
}
