using CrowdPunch.Components;
using Unity.Entities;
using Unity.Mathematics;

namespace CrowdPunch.Systems.Combat
{
    public partial struct EnemyLaunchCollisionSystem
    {
        private partial struct EnemyCollisionJob
        {
            // COMBAT-002/003. A body touching a second receiver or a wall
            // keeps the coupled solve, including simultaneous forks and compression.
            private bool Ordinary(Entity body) =>
                TierLookup.TryGetComponent(body, out var tier) && EnemyLaunchTransition.IsLaunchable(tier)
                && !DasherSettingsLookup.HasComponent(body) && !SnakeHeads.HasComponent(body)
                && !SnakeSegments.HasComponent(body) && !PairEndpoints.HasComponent(body)
                && !BossParts.HasComponent(body) && MassLookup.TryGetComponent(body, out var mass)
                && math.abs(mass.InverseMass - 1f) < .0001f;

            private bool Incoming(Entity body, int index, out float2 velocity)
            {
                if (AuthoritativePaths.TryGetComponent(body, out var path) && AuthoritativePaths.IsComponentEnabled(body))
                {
                    velocity = path.IncomingVelocity.xz;
                    return true;
                }
                if (SlotEntity != Entity.Null && (uint)index < (uint)Slots[SlotEntity].Length)
                {
                    velocity = Slots[SlotEntity][index].Incoming.xz;
                    return true;
                }
                bool available = FeedbackLookup.TryGetComponent(body, out var feedback);
                velocity = feedback.IncomingVelocity.xz;
                return available;
            }

            private void ResolveCut(in Impact hit, LaunchContact pair)
            {
                var a = hit.Source;
                var b = hit.Target;
                if (!Ordinary(a) || !Ordinary(b) || math.abs(pair.Normal.y) > .7f
                    || LaunchStateLookup[b].LastCause != EnemyLaunchCause.EnemyCollision
                    || !Incoming(a, pair.EntityA == a ? pair.BodyIndexA : pair.BodyIndexB, out var incoming)
                    || !Incoming(b, pair.EntityA == b ? pair.BodyIndexA : pair.BodyIndexB, out var walking)) return;
                foreach (var wall in SurfaceContacts)
                    if (wall.EntityA == a || wall.EntityB == a || wall.EntityA == b || wall.EntityB == b) return;
                if (!ArcadeLaunchResponse.Split(incoming, walking, hit.Priority.Direction.xz, Damage.Settings.Arcade,
                    Damage.Settings.UsefulMomentumSpeed, out var outgoing, out var launched)) return;
                var source = VelocityLookup[a];
                var target = VelocityLookup[b];
                source.Linear.xz = outgoing;
                target.Linear.xz = launched;
                VelocityLookup[a] = source;
                VelocityLookup[b] = target;
            }

            private void ResolveBank(LaunchContact wall)
            {
                bool fromA = EnemyLookup.HasComponent(wall.EntityA);
                Entity body = fromA ? wall.EntityA : wall.EntityB;
                Entity surface = fromA ? wall.EntityB : wall.EntityA;
                if ((fromA ? wall.BodyIndexB : wall.BodyIndexA) < World.NumDynamicBodies
                    || !LaunchStateLookup.TryGetComponent(body, out var launch) || launch.Phase != EnemyLaunchPhase.Launched
                    || !Ordinary(body) || Barricades.HasComponent(surface) || Covers.HasComponent(surface)
                    || Pillars.HasComponent(surface) || Tracks.HasComponent(surface) || BossParts.HasComponent(surface)
                    || Bosses.HasComponent(surface) || AuthoritativePaths.HasComponent(body) && AuthoritativePaths.IsComponentEnabled(body)
                    || !Incoming(body, fromA ? wall.BodyIndexA : wall.BodyIndexB, out var incoming)) return;
                foreach (var pair in EnemyContacts)
                    if (pair.EntityA == body || pair.EntityB == body) return;
                int count = 0;
                foreach (var other in SurfaceContacts)
                    if ((other.EntityA == body || other.EntityB == body) && ++count > 1) return;
                float2 normal = fromA ? wall.Normal.xz : -wall.Normal.xz;
                if (math.dot(incoming, normal) >= -.0001f) return;
                var velocity = VelocityLookup[body];
                velocity.Linear.xz = ArcadeLaunchResponse.Mirror(incoming, normal, Damage.Settings.Arcade.Bank);
                VelocityLookup[body] = velocity;
                if (launch.Owner == EnemyLaunchOwner.Player && math.dot(velocity.Linear.xz, normal) > .0001f)
                {
                    launch.WallBankPending = 1;
                    LaunchStateLookup[body] = launch;
                }
            }
        }
    }
}
