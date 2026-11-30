using CrowdPunch.Components;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;

namespace CrowdPunch.Systems.Combat
{
    internal static class ImpactFeedbackRecording
    {
        public static bool IsObstacleContact(float3 normal) => math.abs(normal.y) < .7f;

        public static void RecordWorldContact(ref EnemyImpactFeedback feedback, float3 position, float3 normal,
            float speed, float impulse, in EnemyLaunchState launch, double time)
        {
            bool obstacle = IsObstacleContact(normal);
            // The object's sweep already captured the impact, including surfaces removed by the hit.
            if (obstacle && feedback.ObjectImpact.Pending != 0) return;
            Record(ref feedback, obstacle ? CombatImpactKind.Obstacle : CombatImpactKind.Environment, position,
                normal, speed, impulse, launch, time);
        }

        public static void Record(ref EnemyImpactFeedback feedback, CombatImpactKind kind,
            float3 position, float3 direction, float speed, float impulse, in EnemyLaunchState launch, double time)
        {
            if (kind != CombatImpactKind.Punch && time < feedback.NextContactTime) return;
            if (kind != CombatImpactKind.Punch && feedback.Pending != 0 && (feedback.Kind == CombatImpactKind.Punch || feedback.Speed > speed)) return;
            feedback.Pending = 1;
            feedback.Kind = kind;
            feedback.Position = position;
            feedback.Direction = math.normalizesafe(direction, math.up());
            feedback.Speed = math.max(0f, speed);
            feedback.Impulse = math.max(0f, impulse);
            feedback.ChainDepth = launch.FeedbackChainDepth;
            feedback.PlayerOwned = (byte)(launch.Owner == EnemyLaunchOwner.Player ? 1 : 0);
        }

        public static void RecordObjectContact(EntityManager entities, Entity source, in EnemyLaunchState launch,
            float3 point, float3 normal, float3 incoming, double time, bool confirmedHit)
        {
            if (!entities.HasComponent<EnemyImpactFeedback>(source)) return;
            var feedback = entities.GetComponentData<EnemyImpactFeedback>(source);
            if (!confirmedHit && time < feedback.NextContactTime) return;
            float speed = math.max(0f, -math.dot(incoming, normal));
            var pending = feedback.ObjectImpact;
            if (pending.Pending != 0 && ((pending.Confirmed != 0 && !confirmedHit)
                || confirmedHit == (pending.Confirmed != 0) && pending.Speed > speed)) return;

            float inverseMass = entities.HasComponent<PhysicsMass>(source)
                ? entities.GetComponentData<PhysicsMass>(source).InverseMass : 1f;
            // Count this as the next link for the visual taper without advancing the launch chain itself.
            feedback.ObjectImpact = new InteractiveObjectImpact
            {
                Position = point, Direction = math.normalizesafe(incoming, -normal),
                Speed = speed, Impulse = speed / math.max(.0001f, inverseMass),
                ChainDepth = math.min(64, launch.FeedbackChainDepth + 1),
                Pending = 1, PlayerOwned = (byte)(launch.Owner == EnemyLaunchOwner.Player ? 1 : 0),
                Confirmed = (byte)(confirmedHit ? 1 : 0)
            };
            entities.SetComponentData(source, feedback);
        }
    }
}
