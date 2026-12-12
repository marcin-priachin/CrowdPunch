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
            foreach(var (projectile,pose,history,entity) in SystemAPI.Query<RefRW<ChickenProjectile>,RefRW<LocalTransform>,DynamicBuffer<ChickenProjectileHit>>().WithEntityAccess())
            {
                ref var p=ref projectile.ValueRW;
                if(!em.HasComponent<ChickenBoss>(p.Boss) || em.GetComponentData<ChickenBoss>(p.Boss).Phase==ChickenPhase.Defeated)
                { commands.DestroyEntity(entity); continue; }
                var t=em.GetComponentData<ChickenTuning>(p.Boss);
                Guide(em,entity,ref p,pose.ValueRO.Position,launchTuning,dt);
                float remaining=math.min(dt,math.max(0,t.Lifetime-p.Age)); p.Age+=dt;
                bool destroy=false; float3 position=pose.ValueRO.Position;
                float3? impactPosition = null;
                bool hasBridge = PlayerBridgeRegistry.TryGetBridge(out var bridge);
                var burstOwner = p.Redirected != 0 ? EnemyLaunchOwner.Player : EnemyLaunchOwner.None;
                bool canHitPlayer = player.CanBeHitByAttack(burstOwner);
                for(int segment=0;segment<=t.BounceLimit && remaining>.000001f;segment++)
                {
                    float fraction=WallFraction(position,p.Velocity*remaining,t,out float3 normal);
                    float3 end=position+p.Velocity*remaining*fraction;
                    float stop=1; bool playerHit=false,bossHit=false;
                    if(canHitPlayer && Sweep(position,end,player.Position,t.ProjectileRadius+player.Radius,out float playerAt))
                    { stop=playerAt; playerHit=true; }
                    var bossPose=em.GetComponentData<LocalTransform>(p.Boss).Position;
                    if(p.Redirected!=0 && Sweep(position,end,bossPose,t.ProjectileRadius+t.BodyRadius,out float bossAt) && bossAt<stop)
                    { stop=bossAt; playerHit=false; bossHit=true; }
                    end=math.lerp(position,end,stop);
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
                    if(fraction>=1) break;
                    remaining*=1-fraction;
                    impactPosition ??= position;
                    Reflect(ref p,normal); position+=normal*.001f;
                    if (hasBridge) bridge.ReceiveProjectileBurst(ProjectileVisualKind.Boss, position, normal, .65f, burstOwner);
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

        internal static void Reflect(ref ChickenProjectile p,float3 normal)
        { p.Velocity=math.reflect(p.Velocity,normal); p.Bounces++; p.HomingTarget=Entity.Null;p.HomingSecondsRemaining=0; }

        internal static float WallFraction(float3 start,float3 displacement,in ChickenTuning t,out float3 normal)
        {
            float2 limit=math.max(new float2(.01f),t.ArenaHalfSize-t.ProjectileRadius);
            float2 min=t.ArenaCenter-limit,max=t.ArenaCenter+limit;
            float fraction=1; normal=float3.zero;
            if(math.abs(displacement.x)>.00001f)
            {
                float f=((displacement.x>0?max.x:min.x)-start.x)/displacement.x;
                if(f>=0 && f<fraction) { fraction=f; normal=new float3(displacement.x>0?-1:1,0,0); }
            }
            if(math.abs(displacement.z)>.00001f)
            {
                float f=((displacement.z>0?max.y:min.y)-start.z)/displacement.z;
                if(f>=0 && f<fraction) { fraction=f; normal=new float3(0,0,displacement.z>0?-1:1); }
            }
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
