using CrowdPunch.Components;
using CrowdPunch.Mono.Player;
using CrowdPunch.Systems.Groups;
using CrowdPunch.Systems.Physics;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

namespace CrowdPunch.Systems.Combat
{
    // Bounded swept segments preserve pass-through contacts, including multiple wall bounces in one step.
    [UpdateInGroup(typeof(GamePostPhysicsGroup)), UpdateAfter(typeof(ExplosionResolutionSystem))]
    [UpdateBefore(typeof(ChickenDamageSystem)), UpdateBefore(typeof(EnemyRecoverySystem))]
    public partial struct ChickenProjectileSystem : ISystem
    {
        public void OnUpdate(ref SystemState state)
        {
            var em=state.EntityManager; float dt=SystemAPI.Time.DeltaTime;
            var player=SystemAPI.HasSingleton<PlayerSnapshot>()?SystemAPI.GetSingleton<PlayerSnapshot>():default;
            var commands=new EntityCommandBuffer(Allocator.Temp);
            SystemAPI.TryGetSingleton<EnemyLaunchSettings>(out var launchTuning);
            var heartSweeps = SystemAPI.TryGetSingleton<LoveHeart>(out var heart) && heart.Phase == LoveHeartPhase.Flying
                ? SystemAPI.GetSingletonBuffer<LoveHeartSweep>() : default;
            foreach(var (projectile,pose,history,entity) in SystemAPI.Query<RefRW<ChickenProjectile>,RefRW<LocalTransform>,DynamicBuffer<ChickenProjectileHit>>().WithEntityAccess())
            {
                ref var p=ref projectile.ValueRW;
                if(!em.HasComponent<ChickenBoss>(p.Boss) || em.GetComponentData<ChickenBoss>(p.Boss).Phase==ChickenPhase.Defeated)
                { commands.DestroyEntity(entity); continue; }
                var t=em.GetComponentData<ChickenTuning>(p.Boss);
                float3 position = ClampToArena(pose.ValueRO.Position, t);
                Guide(em,entity,ref p,position,launchTuning,dt);
                float remaining=math.min(dt,math.max(0,t.Lifetime-p.Age)); p.Age+=dt;
                float duration = remaining;
                bool destroy=false;
                float3? impactPosition = null;
                bool hasBridge = PlayerBridgeRegistry.TryGetBridge(out var bridge);
                var burstOwner = p.Redirected != 0 ? EnemyLaunchOwner.Player : EnemyLaunchOwner.None;
                bool canHitPlayer = player.CanBeHitByAttack(burstOwner);
                for(int segment=0;segment<=t.BounceLimit && remaining>.000001f;segment++)
                {
                    float fraction = SweepArena(position, p.Velocity * remaining, t, out float3 end, out float3 normal);
                    float stop=1; bool playerHit=false,bossHit=false;
                    if(canHitPlayer && Sweep(position,end,player.Position,t.ProjectileRadius+player.Radius,out float playerAt))
                    { stop=playerAt; playerHit=true; }
                    var bossPose=em.GetComponentData<LocalTransform>(p.Boss).Position;
                    if(p.Redirected!=0 && Sweep(position,end,bossPose,t.ProjectileRadius+t.BodyRadius,out float bossAt) && bossAt<stop)
                    { stop=bossAt; playerHit=false; bossHit=true; }
                    if (stop < 1f) end = ClampToArena(math.lerp(position, end, stop), t);
                    if (heartSweeps.IsCreated && p.Redirected != 0)
                    {
                        float from = (duration - remaining) / dt;
                        LoveHeartSweepSystem.RecordProjectile(heartSweeps, position, end, t.ProjectileRadius,
                            from, from + remaining * fraction * stop / dt);
                    }
                    foreach(var (enemyPose,launch,tier,contact,enemy) in
                        SystemAPI.Query<RefRO<LocalTransform>,RefRO<EnemyLaunchState>,RefRO<EnemyTier>,RefRO<EnemyContactDamageSettings>>()
                            .WithAll<Enemy>().WithNone<RespawnRequest>().WithEntityAccess())
                    {
                        if(tier.ValueRO.Value!=EnemyCombatTier.Normal || launch.ValueRO.Phase==EnemyLaunchPhase.Defeated) continue;
                        // Projectile height is fixed. Vertical separation can make an airborne body miss.
                        if(math.abs(enemyPose.ValueRO.Position.y-position.y)>t.ProjectileRadius+contact.ValueRO.ContactRadius) continue;
                        if(!Sweep(position,end,enemyPose.ValueRO.Position,t.ProjectileRadius+contact.ValueRO.ContactRadius,out float enemyAt)) continue;
                        uint lifetime=em.HasComponent<EnemyLifetime>(enemy)?em.GetComponentData<EnemyLifetime>(enemy).Generation:0;
                        bool seen=false; foreach(var hit in history) if(hit.Target==enemy && hit.Lifetime==lifetime) { seen=true; break; }
                        if(seen) continue;
                        history.Add(new ChickenProjectileHit { Target=enemy,Lifetime=lifetime });
                        p.HomingTarget=Entity.Null;p.HomingSecondsRemaining=0;
                        HitEnemy(em,enemy,entity,p,t,SystemAPI.Time.ElapsedTime);
                        impactPosition ??= math.lerp(position, end, enemyAt);
                    }
                    position=end;
                    if (playerHit || bossHit)
                    {
                        impactPosition = null;
                        if (hasBridge) bridge.ReceiveGameplaySfx(GameplaySfxCue.GoblinWizardProjectileDischarge, position);
                    }
                    if(playerHit)
                    {
                        if (hasBridge)
                        {
                            bridge.ReceiveProjectileBurst(ProjectileVisualKind.Boss, position, -p.Velocity, owner: burstOwner);
                            bridge.ReceiveEnemyHit(t.ProjectileDamage,t.PlayerProtection,math.normalizesafe(p.Velocity)*t.PlayerPush);
                        }
                        destroy=true; break; // Consumed even when player invulnerability rejects the hit.
                    }
                    if(bossHit)
                    {
                        if (hasBridge) bridge.ReceiveProjectileBurst(ProjectileVisualKind.Boss, position, -p.Velocity, .85f, burstOwner);
                        SystemAPI.GetComponentRW<ChickenBoss>(p.Boss).ValueRW.OrbContactPending = 1;
                        float3 surfaceNormal = math.normalizesafe((position - bossPose) * new float3(1f, 0f, 1f),
                            math.normalizesafe(-p.Velocity));
                        ChickenDamageResolution.Queue(em, p.Boss, entity, p.Launch, t.ReturnedBossDamage,
                            new ReturnedOrbContact { Position = position - surfaceNormal * t.ProjectileRadius,
                                Normal = surfaceNormal, Pending = 1 }, p.PunchSequence);
                        destroy = true;
                        break;
                    }
                    if (!math.any(normal.xz != 0f)) break;
                    remaining*=1-fraction;
                    impactPosition ??= position;
                    Reflect(ref p,normal);
                    if (hasBridge) bridge.ReceiveProjectileBurst(ProjectileVisualKind.Boss, position, math.normalize(normal), .65f, burstOwner);
                    if(p.Bounces>=t.BounceLimit) { destroy=true; break; }
                }
                pose.ValueRW.Position=position;
                if (hasBridge && impactPosition.HasValue)
                    bridge.ReceiveGameplaySfx(GameplaySfxCue.GoblinWizardProjectileImpact, impactPosition.Value);
                if (!destroy && p.Age >= t.Lifetime && hasBridge)
                    bridge.ReceiveProjectileBurst(ProjectileVisualKind.Boss, position, -p.Velocity, .45f, burstOwner);
                if(destroy || p.Age>=t.Lifetime) commands.DestroyEntity(entity);
            }
            commands.Playback(em); commands.Dispose();
        }

        // Shared return guidance keeps the dotted forecast and live shot turning rules aligned.
        internal static void Guide(EntityManager em,Entity entity,ref ChickenProjectile p,float3 position,
            in EnemyLaunchSettings tuning,float dt)
        {
            if(p.Redirected!=0 && p.HomingTarget!=Entity.Null)
            {
                if(p.HomingSecondsRemaining<=0 || !PunchAimAssist.IsValidTarget(em,entity,p.HomingTarget)
                    || !LaunchAimPrediction.WithinAngle(p.Velocity,
                        em.GetComponentData<LocalTransform>(p.HomingTarget).Position-position,tuning.LaunchHomingMaximumAngleDegrees))
                { p.HomingTarget=Entity.Null;p.HomingSecondsRemaining=0; }
                else
                {
                    var velocity=em.HasComponent<PhysicsVelocity>(p.HomingTarget)?em.GetComponentData<PhysicsVelocity>(p.HomingTarget).Linear:float3.zero;
                    float3 point=LaunchAimPrediction.Point(position,em.GetComponentData<LocalTransform>(p.HomingTarget).Position,
                        velocity,math.length(p.Velocity.xz),tuning.AimLeadSeconds,tuning.AimLeadMaximumDistance);
                    p.Velocity=EnemyLaunchHoming.RotateHorizontalVelocity(p.Velocity,
                        point-position,math.radians(tuning.LaunchHomingDegreesPerSecond)*math.min(dt,p.HomingSecondsRemaining));
                    p.HomingSecondsRemaining=math.max(0,p.HomingSecondsRemaining-dt);
                    if(p.HomingSecondsRemaining<=0)p.HomingTarget=Entity.Null;
                }
            }
        }

        internal static void Reflect(ref ChickenProjectile p, float3 normal)
        {
            // A corner hits both perpendicular walls at once. Flip each contacted axis.
            p.Velocity.xz = math.select(p.Velocity.xz, -p.Velocity.xz, normal.xz != 0f);
            p.Bounces++;
            p.HomingTarget = Entity.Null;
            p.HomingSecondsRemaining = 0f;
        }

        private static float2 ArenaInset(in ChickenTuning tuning) =>
            math.max(float2.zero, tuning.ArenaHalfSize - tuning.ProjectileRadius);

        internal static float3 ClampToArena(float3 position, in ChickenTuning tuning)
        {
            float2 inset = ArenaInset(tuning);
            position.xz = math.clamp(position.xz, tuning.ArenaCenter - inset, tuning.ArenaCenter + inset);
            return position;
        }

        // CHICKEN-003: include exact endpoint hits and return a bounded endpoint for every segment.
        internal static float SweepArena(float3 start, float3 displacement, in ChickenTuning tuning,
            out float3 end, out float3 normal)
        {
            float2 inset = ArenaInset(tuning);
            float2 min = tuning.ArenaCenter - inset;
            float2 max = tuning.ArenaCenter + inset;
            float2 delta = displacement.xz;
            float2 target = start.xz + delta;
            float2 wall = math.select(min, max, delta > 0f);
            bool2 crosses = (delta > 0f & target >= max) | (delta < 0f & target <= min);
            float2 entry = new float2(
                crosses.x ? math.saturate((wall.x - start.x) / delta.x) : float.PositiveInfinity,
                crosses.y ? math.saturate((wall.y - start.z) / delta.y) : float.PositiveInfinity);
            float fraction = math.min(1f, math.cmin(entry));
            bool2 contact = entry <= fraction;
            normal = float3.zero;
            normal.xz = math.select(float2.zero, -math.sign(delta), contact);
            end = start + displacement * fraction;
            // Snap contacted axes to the wall so rounding cannot leak into the next sweep.
            end.xz = math.clamp(math.select(end.xz, wall, contact), min, max);
            return fraction;
        }
        internal static bool Sweep(float3 start,float3 end,float3 center,float radius,out float fraction)
        {
            float2 delta=end.xz-start.xz, offset=start.xz-center.xz;
            float c=math.lengthsq(offset)-radius*radius; fraction=0;
            if(c<=0) return true;
            float a=math.lengthsq(delta), b=math.dot(offset,delta);
            float disc=b*b-a*c;
            if(a<.000001f || disc<0) return false;
            fraction=(-b-math.sqrt(disc))/a;
            return fraction>=0 && fraction<=1;
        }
        private static void HitEnemy(EntityManager em,Entity enemy,Entity source,in ChickenProjectile p,in ChickenTuning t,double now)
        {
            var outcome=ArmorHitResolution.Resolve(em,enemy,source,p.Launch,now,t.ProjectileDamage);
            if(outcome==ArmorHitOutcome.Blocked) return;
            var velocity=em.GetComponentData<PhysicsVelocity>(enemy);
            float3 direction=math.normalizesafe(p.Velocity,new float3(0,0,1));
            if(outcome==ArmorHitOutcome.Absorbed)
            { velocity.Linear.xz=direction.xz*em.GetComponentData<EnemyArmorSettings>(enemy).KnockbackSpeed; em.SetComponentData(enemy,velocity); return; }
            var launch=em.GetComponentData<EnemyLaunchState>(enemy);
            var owner=p.Redirected!=0?EnemyLaunchOwner.Player:EnemyLaunchOwner.Boss;
            EnemyLaunchTransition.Begin(ref launch,EnemyLaunchCause.BossAttack,t.ProjectileDamage,owner,p.PunchSequence);
            if (owner == EnemyLaunchOwner.Player && p.PunchSequence == 0)
                launch.FallbackChain = new LaunchChainOrigin { Source = source, Sequence = p.Launch };
            em.SetComponentData(enemy,launch);
            EnemyLaunchTransition.QueueLaunchAttack(em, enemy, em.GetComponentData<LocalTransform>(enemy).Position, direction, launch);
            velocity.Linear=direction*t.ProjectileLaunchSpeed; velocity.Angular=0; em.SetComponentData(enemy,velocity);
            if(em.HasComponent<DasherState>(enemy))
            { var dash=em.GetComponentData<DasherState>(enemy); dash.Phase=DasherPhase.Positioning; dash.SecondsRemaining=0; em.SetComponentData(enemy,dash); }
            EnemyDamageResolution.ApplyPending(em,enemy,now);
            var damage = new DamageRequest();
            damage.Add(t.ProjectileDamage, em.GetComponentData<Health>(enemy).Current, p.PunchSequence, playDefeatAnimation: true);
            em.SetComponentData(enemy, damage);
            em.SetComponentEnabled<DamageRequest>(enemy, true);
            var trigger = EnemyLaunchTransition.CaptureChain(source, 0, launch);
            EnemyDamageResolution.ApplyPending(em, enemy, now, owner, source, trigger.Depth, detonationTrigger: trigger);
        }
    }
}
