using CrowdPunch.Components;
using Unity.Entities;
using Unity.Mathematics;
namespace CrowdPunch.Systems.Combat
{
    internal static class ChickenProjectilePunch
    {
        internal static bool TryGetTuning(EntityManager em, in ChickenProjectile projectile, float3 position,
            in PunchSpecification punch, out ChickenTuning tuning)
        {
            tuning = default;
            Entity boss = projectile.Boss;
            if (!PunchResolution.Contains(position, punch) || !em.HasComponent<ChickenBoss>(boss)
                || !em.HasComponent<ChickenTuning>(boss)
                || em.GetComponentData<ChickenBoss>(boss).Phase == ChickenPhase.Defeated)
                return false;

            tuning = em.GetComponentData<ChickenTuning>(boss);
            return true;
        }

        internal static float3 Direction(EntityManager em,Entity shot,float3 position,in PunchSpecification punch)
        {
            if(PunchAimAssist.TryGetCommittedDirection(em,shot,punch.AimRevision,out var committed,out _)) return committed;
            if(PunchAimAssist.TryGetLockedDirection(em,shot,position,out var assisted)) return assisted;
            float3 forward=math.normalizesafe(new float3(punch.Direction.x,0,punch.Direction.z),new float3(0,0,1));
            float3 radial=math.normalizesafe(new float3(position.x-punch.Origin.x,0,position.z-punch.Origin.z),forward);
            return math.normalizesafe(math.lerp(forward,radial,math.saturate(punch.PositionWeight)),forward);
        }
        internal static void Redirect(EntityManager em,Entity shot,ref ChickenProjectile p,float3 position,in PunchSpecification punch,in ChickenTuning t)
        {
            p.Velocity=Direction(em,shot,position,punch)*t.ReturnSpeed;
            p.HomingTarget=PunchAimAssist.TryGetCommittedDirection(em,shot,punch.AimRevision,out _,out var target)
                ? target : em.GetComponentData<PunchAimAssistTarget>(shot).Target;
            p.HomingSecondsRemaining=p.HomingTarget!=Entity.Null?punch.HomingDuration:0;
            p.PunchSequence = punch.PunchSequence;
            p.Redirected=1; p.Age=0; p.Bounces=0; p.Launch++;
            em.GetBuffer<ChickenProjectileHit>(shot).Clear();
        }
    }
}
