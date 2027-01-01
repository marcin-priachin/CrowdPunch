using System.Collections.Generic;
using CrowdPunch.Components;
using CrowdPunch.Mono.Player;
using CrowdPunch.Systems.Groups;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace CrowdPunch.Systems.Combat
{
    /// <summary>
    /// Detects ECS enemy contact against the GameObject player and reports accepted hit data through the player bridge.
    /// </summary>
    [UpdateInGroup(typeof(GamePostPhysicsGroup))]
    public partial class PlayerContactDamageSystem : SystemBase
    {
        // A tenth of a millimeter keeps numerical ties together without masking a 1 mm lead.
        private const float ContactTieDistance = .0001f;
        private readonly List<(float Distance, float3 ToPlayer)> contacts = new();

        private struct Contact
        {
            public float Distance;
            public float3 ToPlayer;
            public EnemyContactDamageSettings Settings;

            public readonly bool Precedes(in Contact other)
            {
                if (Distance != other.Distance) return Distance < other.Distance;
                int order = ImpactPriority.ComparePosition(ToPlayer, other.ToPlayer);
                if (order != 0) return order > 0;
                // Even coincident enemies must supply one complete, repeatable profile.
                if (Settings.DamagePercent != other.Settings.DamagePercent)
                    return Settings.DamagePercent > other.Settings.DamagePercent;
                if (Settings.PushStrength != other.Settings.PushStrength)
                    return Settings.PushStrength > other.Settings.PushStrength;
                return Settings.PlayerInvincibilitySeconds > other.Settings.PlayerInvincibilitySeconds;
            }
        }

        internal static bool HasOrdinaryContact(EnemyArchetypeKind archetype) =>
            archetype is not (EnemyArchetypeKind.Explosive or EnemyArchetypeKind.Dasher or EnemyArchetypeKind.Wizard
                or EnemyArchetypeKind.Trail or EnemyArchetypeKind.Ninja or EnemyArchetypeKind.Dragon);

        private bool IsDirectPunchSweep(Entity entity, EnemyArchetypeKind kind)
        {
            if (kind == EnemyArchetypeKind.Sporella)
                return SystemAPI.HasComponent<SporellaImpactBurst>(entity)
                    && SystemAPI.GetComponent<SporellaImpactBurst>(entity).DirectPunch;
            if (kind != EnemyArchetypeKind.MushroomShooter) return false;
            if (SystemAPI.HasComponent<MushroomWarningLane>(entity)
                && SystemAPI.GetComponent<MushroomWarningLane>(entity).DirectPunch) return true;

            // Contact can run before the queued impact becomes a beam this step.
            if (!SystemAPI.GetBufferLookup<MushroomBeamImpact>(true).TryGetBuffer(entity, out var impacts)) return false;
            foreach (var hit in impacts)
                if (hit.InPlace && hit.DirectPunch) return true;
            return false;
        }

        protected override void OnCreate()
        {
            RequireForUpdate<PlayerSnapshot>();
            RequireForUpdate<EnemyContactDamageSettings>();
        }

        protected override void OnUpdate()
        {
            if (!PlayerBridgeRegistry.TryGetBridge(out PlayerEcsBridge bridge))
            {
                return;
            }

            PlayerSnapshot playerSnapshot = SystemAPI.GetSingleton<PlayerSnapshot>();
            if (!playerSnapshot.IsAvailable)
            {
                return;
            }

            contacts.Clear();
            bool defending = SystemAPI.HasSingleton<ProtectedPoint>();
            var attackers = defending ? SystemAPI.GetSingletonBuffer<ProtectedPointAttacker>(true).AsNativeArray() : default;
            var closest = new Contact { Distance = float.MaxValue };

            foreach ((RefRO<LocalTransform> transform, RefRO<EnemyContactDamageSettings> contactSettings,
                         RefRO<EnemyLaunchState> launchState,
                         RefRO<EnemyArchetype> archetype, Entity entity) in
                     SystemAPI.Query<RefRO<LocalTransform>, RefRO<EnemyContactDamageSettings>, RefRO<EnemyLaunchState>, RefRO<EnemyArchetype>>()
                         .WithAll<Enemy>()
                         .WithNone<RespawnRequest>().WithEntityAccess())
            {
                if (LinkedPairLaunchResolution.TryGet(EntityManager, entity, out _, out _)) continue;
                bool committed = SystemAPI.HasComponent<EnemyContactAttemptState>(entity)
                    && SystemAPI.GetComponent<EnemyContactAttemptState>(entity).IsAttempting != 0;
                if (defending && !ProtectedPointAttacker.Contains(attackers, entity) && !committed) continue;
                if (launchState.ValueRO.Phase != EnemyLaunchPhase.Active || !HasOrdinaryContact(archetype.ValueRO.Value))
                {
                    continue;
                }

                float3 toPlayer = playerSnapshot.Position - transform.ValueRO.Position;
                float distanceSquared = math.lengthsq(toPlayer);
                if (distanceSquared > contactSettings.ValueRO.ContactDistanceSq(playerSnapshot.Radius)) continue;
                if (IsDirectPunchSweep(entity, archetype.ValueRO.Value)) continue;

                var hit = new Contact
                {
                    Distance = math.sqrt(distanceSquared), ToPlayer = toPlayer, Settings = contactSettings.ValueRO
                };
                if (hit.Distance > closest.Distance + ContactTieDistance) continue;
                if (hit.Precedes(closest)) closest = hit;
                contacts.Add((hit.Distance, hit.ToPlayer));
            }

            if (contacts.Count == 0) return;
            var fallback = -math.normalizesafe(new float3(playerSnapshot.Forward.x, 0, playerSnapshot.Forward.z), math.forward());
            // Anchor the band to the true minimum. Pairwise epsilon comparisons drift with query order.
            var push = new ContactPushDirection();
            foreach (var hit in contacts)
                if (hit.Distance <= closest.Distance + ContactTieDistance)
                    push.Add(math.normalizesafe(hit.ToPlayer, fallback));

            var settings = closest.Settings;
            bridge.ReceiveEnemyContactHit(settings.DamagePercent, settings.PlayerInvincibilitySeconds,
                push.Direction * math.max(0f, settings.PushStrength));
        }
    }
}
