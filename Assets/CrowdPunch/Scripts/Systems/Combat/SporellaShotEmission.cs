using CrowdPunch.Components;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace CrowdPunch.Systems.Combat
{
    internal static class SporellaShotEmission
    {
        internal static SporellaProjectile Create(Entity arena, Entity emitter, uint lifetime,
            SporellaShotKind kind, in SporellaSettings settings, in RangedEnemySettings ranged)
            => new SporellaProjectile
            {
                Arena = arena, Emitter = emitter, EmitterLifetime = lifetime, Kind = kind,
                Radius = math.max(.01f, ranged.ProjectileRadius), Range = math.max(.01f, settings.Range),
                Speed = math.max(.01f, settings.ForwardSpeed), EnemyDamage = math.max(.01f, settings.EnemyDamage),
                PlayerDamage = ranged.ProjectileDamage, PlayerInvincibility = ranged.PlayerInvincibilitySeconds,
                PlayerLayers = ranged.ProjectilePlayerLayers, CanRedirect = settings.CanRedirect
            };

        internal static void FireSweepShot(EntityCommandBuffer commands, SporellaProjectile shot,
            in SporellaSweep sweep, int shotsRemaining, DynamicBuffer<EnemyAttackAudioEvent> audio)
        {
            shot.Direction = SporellaShotGeometry.ShotDirection(sweep, sweep.ShotCount - shotsRemaining, out _);
            float3 origin = SporellaShotGeometry.ShotOrigin(sweep, shot.Direction);
            var entity = commands.CreateEntity();
            commands.AddComponent(entity, LocalTransform.FromPosition(origin));
            commands.AddComponent(entity, shot);
            if (shot.CanRedirect || shot.Kind != SporellaShotKind.EnemyShot)
                commands.AddBuffer<BodyProjectileHit>(entity);
            audio.Record(shot.Kind == SporellaShotKind.ImpactShot ? EnemyAttackAudioKind.SporellaImpactFire
                : EnemyAttackAudioKind.SporellaFire, origin);
        }

        internal static float Interval(in SporellaSettings settings) => math.max(.01f, settings.ShotInterval);

        internal static int FireDueShots(EntityCommandBuffer commands, in SporellaProjectile shot,
            in SporellaSweep sweep, float interval, DynamicBuffer<EnemyAttackAudioEvent> audio,
            ref int remaining, ref float wait)
        {
            int fired = 0;
            while (remaining > 0 && wait <= .00001f)
            {
                FireSweepShot(commands, shot, sweep, remaining, audio);
                remaining--;
                wait += interval;
                fired++;
            }
            return fired;
        }
    }
}
