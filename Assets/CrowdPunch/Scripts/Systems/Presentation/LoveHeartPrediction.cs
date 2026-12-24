using CrowdPunch.Components;
using CrowdPunch.Mono.Player;
using CrowdPunch.Systems.Combat;
using CrowdPunch.Systems.Movement;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace CrowdPunch.Systems.Presentation
{
    internal static class LoveHeartPrediction
    {
        // HEART-001: run a copy of the flight against the saved launch vertices.
        // Each bend costs a fixed step in the committed motor, even on a partial cast.
        public static void MarkIntercept(PlayerEcsBridge bridge, LoveHeart heart, in ArenaBounds arena,
            float3 player, float bodyRadius, float dt, NativeList<LaunchPathPoint> path,
            NativeList<LaunchTrajectoryContact> firstContact, NavigationGrid grid)
        {
            float reach = LoveHeartSystem.PunchReach(bridge, player);
            bool firstOnly = !bridge.UseDottedTrajectory || bridge.TrajectoryRenderToFirstContact;
            for (int i = 1; i < path.Length && heart.Remaining > 0; i++)
            {
                var a = path[i - 1];
                var b = path[i];
                if (b.Seconds <= a.Seconds + .000001f && math.distancesq(a.Position, b.Position) < .000001f)
                    continue;

                float2 start = heart.Position.xz;
                LoveHeartFlight.Move(ref heart, arena, player.xz, reach, dt, grid);
                heart.Remaining -= dt;
                if (LoveHeartSystem.TryHit(a.Position.xz, b.Position.xz, start, heart.Position.xz,
                        heart.Radius + bodyRadius, out float fraction))
                {
                    float3 impact = math.lerp(a.Position, b.Position, fraction);
                    bridge.AddTrajectoryImpact(impact, math.normalizesafe(b.Position - a.Position), isLoveHeart: true);
                    if (firstOnly)
                    {
                        // Before the first physical contact the points and motor vertices
                        // have identical indices. Clip only the decoration, never the motor.
                        firstContact.Clear();
                        firstContact.Add(new LaunchTrajectoryContact { EndPointIndex = i, Position = impact });
                    }
                    return;
                }
                if (firstOnly && b.Surface != Entity.Null) return;
            }
        }
    }
}
