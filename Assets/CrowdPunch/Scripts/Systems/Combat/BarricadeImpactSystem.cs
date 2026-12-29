using CrowdPunch.Components;
using CrowdPunch.Systems.Groups;
using CrowdPunch.Systems.Physics;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

namespace CrowdPunch.Systems.Combat
{
    // Resolve swept contacts before the physics build so a destroying shot retains its incoming velocity.
    [UpdateInGroup(typeof(GamePrePhysicsGroup), OrderLast = true)]
    [UpdateAfter(typeof(EnemyLaunchHomingSystem))]
    [UpdateAfter(typeof(EnemyGroundConstraintSystem))]
    public partial struct BarricadeImpactSystem : ISystem
    {
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<Barricade>();
            state.RequireForUpdate<PhysicsWorldSingleton>();
        }

        public void OnUpdate(ref SystemState state)
        {
            var em = state.EntityManager;
            double now = SystemAPI.Time.ElapsedTime;
            bool hasSolidWall = false;
            foreach (var (_, entity) in SystemAPI.Query<RefRO<Barricade>>().WithEntityAccess())
            {
                if (BarricadeHitResolution.IsBroken(em, entity)) continue;
                hasSolidWall = true;
                break;
            }
            if (!hasSolidWall) return;
            float invincibilitySeconds = SystemAPI.TryGetSingleton<ObjectiveDamageSettings>(out var objectiveSettings)
                ? objectiveSettings.HitInvincibilitySeconds : ObjectiveDamageSettings.DefaultHitInvincibilitySeconds;
            foreach (var history in SystemAPI.Query<DynamicBuffer<BarricadeHitHistory>>())
                for (int i = history.Length - 1; i >= 0; i--)
                {
                    var h = history[i];
                    if (!em.Exists(h.Source) || !em.HasComponent<EnemyLaunchState>(h.Source)
                        || em.GetComponentData<EnemyLaunchState>(h.Source).LaunchSequence != h.LaunchSequence
                        || em.HasComponent<RespawnRequest>(h.Source) && em.IsComponentEnabled<RespawnRequest>(h.Source))
                        history.RemoveAtSwapBack(i);
                }

            var world = SystemAPI.GetSingleton<PhysicsWorldSingleton>().CollisionWorld;
            using var trackHits = new NativeList<TrackObjectHitResolution.Impact>(Allocator.Temp);
            using var wallBounds = new NativeList<Aabb>(Allocator.Temp);
            foreach (var (wall, transform) in SystemAPI.Query<RefRO<Barricade>, RefRO<LocalTransform>>())
                if (wall.ValueRO.HitsRemaining > 0)
                    wallBounds.Add(wall.ValueRO.IntactCollider.Value.CalculateAabb(
                        new RigidTransform(transform.ValueRO.Rotation, transform.ValueRO.Position), transform.ValueRO.Scale));
            using var covers = new NativeList<RigidBody>(Allocator.Temp);
            foreach (var (cover, collider, transform, entity) in
                SystemAPI.Query<RefRO<RotatingCover>, RefRO<PhysicsCollider>, RefRO<LocalTransform>>().WithEntityAccess())
            {
                var body = new RigidBody { Entity = entity, Collider = collider.ValueRO.Value,
                    WorldFromBody = new RigidTransform(transform.ValueRO.Rotation, transform.ValueRO.Position), Scale = transform.ValueRO.Scale };
                covers.Add(body);
                wallBounds.Add(body.Collider.Value.CalculateAabb(body.WorldFromBody, body.Scale));
            }
            foreach (var (track, collider, transform, entity) in
                SystemAPI.Query<RefRO<TrackObject>, RefRO<PhysicsCollider>, RefRO<LocalTransform>>().WithEntityAccess())
            {
                covers.Add(new RigidBody { Entity = entity, Collider = collider.ValueRO.Value,
                    WorldFromBody = new RigidTransform(transform.ValueRO.Rotation, transform.ValueRO.Position), Scale = transform.ValueRO.Scale });
                var swept = collider.ValueRO.Value.Value.CalculateAabb(new RigidTransform(transform.ValueRO.Rotation, transform.ValueRO.Position), transform.ValueRO.Scale);
                float3 delta = TrackDisplacement(em, entity, SystemAPI.Time.DeltaTime);
                swept.Min = math.min(swept.Min, swept.Min + delta); swept.Max = math.max(swept.Max, swept.Max + delta);
                wallBounds.Add(swept);
            }
            var hits = new NativeList<ColliderCastHit>(Allocator.Temp);
            foreach (var (transform, collider, launch, velocity, source) in
                SystemAPI.Query<RefRO<LocalTransform>, RefRO<PhysicsCollider>, RefRO<EnemyLaunchState>, RefRO<PhysicsVelocity>>()
                    .WithAll<Enemy>().WithNone<RespawnRequest>().WithEntityAccess())
            {
                if (launch.ValueRO.Phase != EnemyLaunchPhase.Launched || !collider.ValueRO.Value.IsCreated) continue;
                float3 incoming = velocity.ValueRO.Linear;
                ColliderCastHit closest = default;
                float3 contactCenter;
                if (AuthoritativeLaunchPlan.Owns(em, source, launch.ValueRO))
                {
                    var path = em.GetComponentData<AuthoritativeLaunchPath>(source);
                    if (path.Contact == Entity.Null || math.abs(path.ContactNormal.y) > .7f
                        || math.dot(path.IncomingVelocity, path.ContactNormal) >= -.001f) continue;
                    closest = new ColliderCastHit { Entity = path.Contact, Position = path.ContactPoint, SurfaceNormal = path.ContactNormal };
                    incoming = path.IncomingVelocity;
                    contactCenter = path.ScheduledPosition;
                }
                else
                {
                    if (math.lengthsq(incoming.xz) < .0001f) continue;
                    float3 displacement = incoming * SystemAPI.Time.DeltaTime;
                    var bounds = collider.ValueRO.Value.Value.CalculateAabb(
                        new RigidTransform(transform.ValueRO.Rotation, transform.ValueRO.Position), transform.ValueRO.Scale);
                    bounds.Min = math.min(bounds.Min, bounds.Min + displacement);
                    bounds.Max = math.max(bounds.Max, bounds.Max + displacement);
                    bool nearWall = false;
                    foreach (var wallAabb in wallBounds) nearWall |= bounds.Overlaps(wallAabb);
                    if (!nearWall) continue;
                    hits.Clear();
                    var input = new ColliderCastInput(collider.ValueRO.Value, transform.ValueRO.Position,
                        transform.ValueRO.Position + displacement, transform.ValueRO.Rotation, transform.ValueRO.Scale);
                    world.CastCollider(input, ref hits);
                    // The broadphase still contains the previous step's rotating pose. Query the
                    // current authored shield pose directly, keeping nearer ordinary bodies authoritative.
                    for (int i = hits.Length - 1; i >= 0; i--)
                        if (em.HasComponent<CoverEnclosure>(hits[i].Entity) || em.HasComponent<RotatingCover>(hits[i].Entity)
                            || em.HasComponent<TrackObject>(hits[i].Entity))
                            hits.RemoveAtSwapBack(i);
                    foreach (var coverBody in covers)
                    {
                        float3 trackDelta = TrackDisplacement(em, coverBody.Entity, SystemAPI.Time.DeltaTime);
                        var relativeInput = new ColliderCastInput(collider.ValueRO.Value, transform.ValueRO.Position,
                            transform.ValueRO.Position + displacement - trackDelta, transform.ValueRO.Rotation, transform.ValueRO.Scale);
                        int first = hits.Length;
                        coverBody.CastCollider(relativeInput, ref hits);
                        for (int i = first; i < hits.Length; i++)
                        {
                            var hit = hits[i]; hit.Position += trackDelta * hit.Fraction; hits[i] = hit;
                        }
                    }
                    float fraction = float.MaxValue;
                    foreach (var hit in hits)
                    {
                        if (hit.Entity == source || math.abs(hit.SurfaceNormal.y) > .7f || hit.Fraction >= fraction) continue;
                        if (SnakeProjectileCollision.IgnoresOwner(em,source,hit.Entity)
                            || LinkedPairLaunchResolution.ArePartners(em, source, hit.Entity)) continue;
                        if (BarricadeHitResolution.IsBroken(em, hit.Entity)) continue;
                        float3 relativeIncoming = incoming - TrackDisplacement(em, hit.Entity, SystemAPI.Time.DeltaTime)
                            / math.max(.0001f, SystemAPI.Time.DeltaTime);
                        if (math.dot(relativeIncoming, hit.SurfaceNormal) >= -.001f) continue;
                        closest = hit; fraction = hit.Fraction;
                    }
                    if (fraction == float.MaxValue) continue;
                    contactCenter = transform.ValueRO.Position + displacement * closest.Fraction;
                }
                if (em.HasComponent<RotatingCover>(closest.Entity))
                {
                    var player = SystemAPI.HasSingleton<PlayerSnapshot>() ? SystemAPI.GetSingleton<PlayerSnapshot>() : default;
                    em.GetBuffer<CoverReflection>(closest.Entity).Add(new CoverReflection {
                        Source = source, LaunchSequence = launch.ValueRO.LaunchSequence,
                        ContactCenter = contactCenter, Normal = math.normalizesafe(new float3(closest.SurfaceNormal.x, 0, closest.SurfaceNormal.z)),
                        IncomingVelocity = incoming, PlayerPosition = player.IsAvailable ? player.Position : contactCenter - incoming });
                    ImpactFeedbackRecording.RecordObjectContact(em, source, launch.ValueRO, closest.Position,
                        closest.SurfaceNormal, incoming, now, confirmedHit: false);
                    continue;
                }
                if (!em.HasComponent<Barricade>(closest.Entity)) continue;
                var wall = em.GetComponentData<Barricade>(closest.Entity);
                if (em.HasComponent<FinaleBoss>(closest.Entity))
                {
                    float inverseMass = em.HasComponent<PhysicsMass>(source) ? em.GetComponentData<PhysicsMass>(source).InverseMass : 0;
                    float impulse = inverseMass > .0001f ? math.max(0, -math.dot(incoming, closest.SurfaceNormal)) / inverseMass : 0;
                    float damage = SystemAPI.HasSingleton<EnemyLaunchSettings>()
                        ? EnemyCollisionDamage.Calculate(launch.ValueRO.LaunchDamage, impulse, SystemAPI.GetSingleton<EnemyLaunchSettings>()) : 0;
                    FinaleHitResolution.Damage(em, closest.Entity, source, damage, false, closest.Position);
                }
                else if (em.HasComponent<TrackObject>(closest.Entity))
                {
                    float3 relativeIncoming = incoming - TrackDisplacement(em, closest.Entity, SystemAPI.Time.DeltaTime)
                        / math.max(.0001f, SystemAPI.Time.DeltaTime);
                    TrackObjectHitResolution.Collect(em, trackHits, closest.Entity, source,
                        launch.ValueRO.LaunchSequence, incoming, false, closest.Position,
                        ObjectiveScoreCredit.PlayerPunch(launch.ValueRO), closest.Fraction,
                        closest.SurfaceNormal, relativeIncoming);
                }
                else if (em.HasComponent<ShellTarget>(closest.Entity))
                {
                    float inverseMass = em.HasComponent<PhysicsMass>(source) ? em.GetComponentData<PhysicsMass>(source).InverseMass : 0;
                    float impulse = inverseMass > .0001f ? math.max(0, -math.dot(incoming, closest.SurfaceNormal)) / inverseMass : 0;
                    float damage = SystemAPI.HasSingleton<EnemyLaunchSettings>()
                        ? EnemyCollisionDamage.Calculate(launch.ValueRO.LaunchDamage, impulse, SystemAPI.GetSingleton<EnemyLaunchSettings>()) : 0;
                    bool hitCore = ShellHitResolution.Impact(em, closest.Entity, source, launch.ValueRO.LaunchSequence, damage, now,
                        closest.Position, invincibilitySeconds, ObjectiveScoreCredit.PlayerPunch(launch.ValueRO));
                    ImpactFeedbackRecording.RecordObjectContact(em, source, launch.ValueRO, closest.Position,
                        closest.SurfaceNormal, incoming, now, confirmedHit: hitCore);
                }
                else
                {
                    bool counted = BarricadeHitResolution.Allows(wall.Sources, launch.ValueRO.Owner)
                        && BarricadeHitResolution.TryHit(em, closest.Entity, source, launch.ValueRO.LaunchSequence, now,
                            closest.Position, bodyImpact: em.HasComponent<EnemyImpactFeedback>(source),
                            invincibilitySeconds: invincibilitySeconds, punch: ObjectiveScoreCredit.PlayerPunch(launch.ValueRO));
                    ImpactFeedbackRecording.RecordObjectContact(em, source, launch.ValueRO, closest.Position,
                        closest.SurfaceNormal, incoming, now, confirmedHit: counted);
                }

                // An explosive body requests its ordinary explosion even if this launch already hit the wall.
                if (em.HasComponent<ExplosiveDetonationRequest>(source)
                    && em.GetComponentData<ExplosiveEnemyState>(source).HasExploded == 0)
                    ExplosionResolutionSystem.RequestDetonation(em, source, EnemyLaunchTransition.CaptureChain(em, source, launch.ValueRO));

                if (!BarricadeHitResolution.IsBroken(em, closest.Entity))
                {
                    float3 normal = math.normalizesafe(new float3(closest.SurfaceNormal.x, 0, closest.SurfaceNormal.z));
                    em.GetBuffer<BarricadeRebound>(closest.Entity).Add(new BarricadeRebound {
                        Source = source, LaunchSequence = launch.ValueRO.LaunchSequence,
                        ContactCenter = contactCenter,
                        Normal = normal, IncomingVelocity = incoming });
                }
            }
            TrackObjectHitResolution.Resolve(em, trackHits, now);
            hits.Dispose();
        }

        private static float3 TrackDisplacement(EntityManager em, Entity entity, float dt)
        {
            if (!em.HasComponent<TrackObject>(entity)) return float3.zero;
            if (!FinaleHitResolution.Active(em, entity)) return float3.zero;
            var track = em.GetComponentData<TrackObject>(entity);
            var motion = em.GetComponentData<TrackObjectState>(entity);
            var path = em.HasBuffer<TrackPathPoint>(entity) ? em.GetBuffer<TrackPathPoint>(entity, true) : default;
            float next = TrackObjectMotion.Next(track, path, ref motion, dt);
            return TrackPathGeometry.Position(track, path, next) - TrackPathGeometry.Position(track, path, motion.Distance);
        }
    }
}
