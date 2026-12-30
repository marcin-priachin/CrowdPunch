using System.Collections.Generic;
using CrowdPunch.Components;
using CrowdPunch.Systems.Groups;
using CrowdPunch.Utilities;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

namespace CrowdPunch.Systems.AI
{
    /// <summary>Lets active normal enemies stage shots and clear the firing lane for a living elite.</summary>
    [UpdateInGroup(typeof(GamePrePhysicsGroup))]
    [UpdateAfter(typeof(ElitePunchSystem))]
    [UpdateBefore(typeof(CrowdPunch.Systems.Movement.EnemyMovementSystem))]
    public partial class EliteCrowdSupportSystem : SystemBase
    {
        private EntityQuery normalEnemyQuery;
        private readonly Dictionary<Entity, EliteStagingSearch> stagingSearches = new();
        private readonly List<Entity> expiredSearches = new();

        protected override void OnCreate()
        {
            RequireForUpdate<PlayerSnapshot>();
            normalEnemyQuery = GetEntityQuery(
                ComponentType.ReadOnly<Enemy>(),
                ComponentType.ReadOnly<EnemyTier>(),
                ComponentType.ReadOnly<LocalTransform>(),
                ComponentType.ReadWrite<DesiredMovement>(),
                ComponentType.ReadOnly<EnemyMovementSettings>(),
                ComponentType.ReadOnly<EnemyLaunchState>(),
                ComponentType.Exclude<RespawnRequest>());
        }

        protected override void OnUpdate()
        {
            PlayerSnapshot player = SystemAPI.GetSingleton<PlayerSnapshot>();
            if (!player.IsAvailable)
            {
                stagingSearches.Clear();
                return;
            }

            using NativeArray<Entity> normalEnemies = normalEnemyQuery.ToEntityArray(Allocator.Temp);
            using NativeList<SupportElite> elites = new NativeList<SupportElite>(Allocator.Temp);

            foreach ((RefRO<LocalTransform> eliteTransform, RefRO<ElitePunchSettings> settings,
                         RefRO<ElitePunchState> punchState, RefRO<EnemyLaunchState> launchState, Entity elite) in
                     SystemAPI.Query<RefRO<LocalTransform>, RefRO<ElitePunchSettings>, RefRO<ElitePunchState>,
                             RefRO<EnemyLaunchState>>()
                         .WithAll<Enemy>()
                         .WithNone<RespawnRequest>()
                         .WithEntityAccess())
            {
                if (launchState.ValueRO.Phase != EnemyLaunchPhase.Active)
                {
                    continue;
                }

                elites.Add(new SupportElite
                {
                    Entity = elite,
                    Position = eliteTransform.ValueRO.Position,
                    Settings = settings.ValueRO,
                    CommittedSweep = punchState.ValueRO.Phase == ElitePunchPhase.CommittedSweep,
                    SelectedProjectile = punchState.ValueRO.Target
                });
            }

            expiredSearches.Clear();
            foreach (var entry in stagingSearches)
            {
                bool present = false;
                foreach (var elite in elites)
                {
                    present |= elite.Entity == entry.Key;
                }
                if (!present)
                {
                    expiredSearches.Add(entry.Key);
                }
            }
            foreach (var expired in expiredSearches)
            {
                stagingSearches.Remove(expired);
            }

            for (int eliteIndex = 0; eliteIndex < elites.Length; eliteIndex++)
            {
                SupportElite elite = elites[eliteIndex];
                Entity projectile = elite.CommittedSweep ? elite.SelectedProjectile : IsActiveNormal(elite.SelectedProjectile)
                    && GetClosestEliteIndex(
                        EntityManager.GetComponentData<LocalTransform>(elite.SelectedProjectile).Position,
                        elites) == eliteIndex
                    ? elite.SelectedProjectile
                    : FindClosestActiveNormal(eliteIndex, normalEnemies, elites);
                if (projectile == Entity.Null || elite.CommittedSweep && !IsActiveNormal(projectile))
                {
                    continue;
                }

                float3 projectilePosition = EntityManager.GetComponentData<LocalTransform>(projectile).Position;
                bool isStaged = elite.CommittedSweep;
                float3 stagingPosition = elite.CommittedSweep ? projectilePosition : FindStagingPosition(
                    elite.Entity,
                    projectile,
                    elite.Position,
                    projectilePosition,
                    player.Position,
                    elite.Settings,
                    normalEnemies,
                    out isStaged);
                if (!isStaged)
                    ClearProjectileReentry(elite, projectile, projectilePosition, stagingPosition);
                if (!isStaged)
                    stagingPosition = GetProjectileApproachDestination(projectile, elite.Entity,
                        projectilePosition, elite.Position, stagingPosition);

                for (int index = 0; index < normalEnemies.Length; index++)
                {
                    Entity enemy = normalEnemies[index];
                    if (!IsActiveNormal(enemy)
                        || GetClosestEliteIndex(
                            EntityManager.GetComponentData<LocalTransform>(enemy).Position,
                            elites) != eliteIndex)
                    {
                        continue;
                    }

                    if (enemy != projectile && EntityManager.HasComponent<EnemyArmor>(enemy)) continue;
                    LocalTransform transform = EntityManager.GetComponentData<LocalTransform>(enemy);
                    EnemyMovementSettings movementSettings = EntityManager.GetComponentData<EnemyMovementSettings>(enemy);
                    DesiredMovement movement = EntityManager.GetComponentData<DesiredMovement>(enemy);

                    if (enemy == projectile)
                    {
                        CancelContactCommitment(enemy);
                        movement = GetStagingMovement(
                            transform.Position,
                            stagingPosition,
                            movementSettings.MoveSpeed,
                            elite.Settings.PositionTolerance);
                        EntityManager.SetComponentData(enemy, NavigationIntent.Travel(stagingPosition, movement.Speed,
                            elite.Settings.PositionTolerance, float3.zero, NavigationGoalKind.ExactSetup));
                        ElitePunchReservation reservation = EntityManager.GetComponentData<ElitePunchReservation>(enemy);
                        if (reservation.Owner == elite.Entity)
                        {
                            reservation.IsStaged = isStaged ? (byte)1 : (byte)0;
                            EntityManager.SetComponentData(enemy, reservation);
                        }
                    }
                    else if (TryGetCorridorExitDirection(
                                 transform.Position,
                                 projectilePosition,
                                 player.Position,
                                 elite.Settings.CrowdCorridorRadius,
                                 out float3 exitDirection))
                    {
                        CancelContactCommitment(enemy);
                        movement.Direction = exitDirection;
                        movement.Speed = math.max(0f, movementSettings.MoveSpeed);
                        EntityManager.SetComponentData(enemy, NavigationIntent.Travel(
                            transform.Position + exitDirection * math.max(1f, elite.Settings.CrowdCorridorRadius),
                            movement.Speed, .2f, float3.zero));
                    }

                    EntityManager.SetComponentData(enemy, movement);
                }
            }
        }

        private void CancelContactCommitment(Entity enemy)
        {
            // ENEMY-009 overrides contact intent; do not show a contact wind-up that cannot execute.
            EnemyContactAttemptState contact = EntityManager.GetComponentData<EnemyContactAttemptState>(enemy);
            uint seed = EntityManager.HasComponent<EnemyWaveOwnership>(enemy)
                ? EntityManager.GetComponentData<EnemyWaveOwnership>(enemy).SteeringSeed : 0u;
            EnemyContactCommitment.Cancel(enemy,
                EntityManager.GetComponentData<EnemyContactDamageSettings>(enemy), ref contact, seed);
            EntityManager.SetComponentData(enemy, contact);
        }

        private Entity FindClosestActiveNormal(
            int eliteIndex,
            NativeArray<Entity> normalEnemies,
            NativeList<SupportElite> elites)
        {
            Entity closest = Entity.Null;
            float closestDistanceSq = float.MaxValue;
            for (int index = 0; index < normalEnemies.Length; index++)
            {
                Entity enemy = normalEnemies[index];
                if (!IsActiveNormal(enemy))
                {
                    continue;
                }

                float3 enemyPosition = EntityManager.GetComponentData<LocalTransform>(enemy).Position;
                if (GetClosestEliteIndex(enemyPosition, elites) != eliteIndex)
                {
                    continue;
                }

                float distanceSq = math.distancesq(
                    elites[eliteIndex].Position.xz,
                    enemyPosition.xz);
                if (distanceSq < closestDistanceSq
                    || distanceSq == closestDistanceSq && (closest == Entity.Null || enemy.Index < closest.Index))
                {
                    closest = enemy;
                    closestDistanceSq = distanceSq;
                }
            }

            return closest;
        }

        private bool IsActiveNormal(Entity entity)
        {
            return entity != Entity.Null
                && EntityManager.Exists(entity)
                && !CrowdPunch.Systems.Combat.ArmorHitResolution.IsProtected(EntityManager, entity)
                && EntityManager.HasComponent<EnemyTier>(entity)
                && EntityManager.GetComponentData<EnemyTier>(entity).Value == EnemyCombatTier.Normal
                && EntityManager.HasComponent<EnemyLaunchState>(entity)
                && EntityManager.GetComponentData<EnemyLaunchState>(entity).Phase == EnemyLaunchPhase.Active
                && (!EntityManager.HasComponent<RespawnRequest>(entity)
                    || !EntityManager.IsComponentEnabled<RespawnRequest>(entity));
        }

        private float3 FindStagingPosition(
            Entity elite,
            Entity projectile,
            float3 elitePosition,
            float3 projectilePosition,
            float3 playerPosition,
            ElitePunchSettings settings,
            NativeArray<Entity> enemies,
            out bool isStaged)
        {
            isStaged = false;
            if (TryGetNavigationReentry(projectile, projectilePosition, out float3 reentry))
                return reentry;
            float clearance = math.max(0.1f, settings.CrowdCorridorRadius);
            if (IsApproachLaneClear(
                    elite,
                    projectile,
                    elitePosition,
                    projectilePosition,
                    playerPosition,
                    clearance,
                    settings.DesiredPunchDistance,
                    enemies))
            {
                isStaged = true;
                stagingSearches.Remove(elite);
                return projectilePosition;
            }

            float3 shotDirection = ElitePunchSystem.HorizontalDirection(projectilePosition, playerPosition);
            float3 perpendicular = new float3(-shotDirection.z, 0f, shotDirection.x);
            for (int ring = 1; ring <= 2; ring++)
            {
                float distance = clearance * ring;
                for (int index = 0; index < 8; index++)
                {
                    float3 direction = GetStagingSampleDirection(index, shotDirection, perpendicular);
                    float3 candidate = projectilePosition + direction * distance;
                    candidate.y = projectilePosition.y;
                    if (math.distancesq(candidate.xz, elitePosition.xz) < clearance * clearance
                        || HasWorldObstruction(projectilePosition, candidate)
                        || !IsApproachLaneClear(
                            elite,
                            projectile,
                            elitePosition,
                            candidate,
                            playerPosition,
                            clearance,
                            settings.DesiredPunchDistance,
                            enemies))
                    {
                        continue;
                    }

                    stagingSearches.Remove(elite);
                    return candidate;
                }
            }

            if (TryFindDistantStagingPosition(
                    elite,
                    projectile,
                    elitePosition,
                    projectilePosition,
                    playerPosition,
                    clearance,
                    settings.DesiredPunchDistance,
                    enemies,
                    out float3 distantStagingPosition))
            {
                return distantStagingPosition;
            }

            return projectilePosition;
        }

        private bool TryFindDistantStagingPosition(
            Entity elite,
            Entity projectile,
            float3 elitePosition,
            float3 projectilePosition,
            float3 playerPosition,
            float clearance,
            float desiredPunchDistance,
            NativeArray<Entity> enemies,
            out float3 stagingPosition)
        {
            stagingPosition = projectilePosition;
            if (!SystemAPI.HasSingleton<NavigationGrid>() || !SystemAPI.HasSingleton<NavigationRuntimeSettings>()
                || SystemAPI.GetSingleton<NavigationRuntimeSettings>().Enabled == 0)
            {
                return false;
            }

            NavigationGrid grid = SystemAPI.GetSingleton<NavigationGrid>();
            if (!grid.Data.IsCreated)
            {
                return false;
            }

            ref NavigationGridBlob geometry = ref grid.Data.Value;
            int originCell = NavigationGeometry.Cell(ref geometry, projectilePosition.xz);
            if (originCell < 0)
            {
                return false;
            }

            Entity arena = SystemAPI.GetSingletonEntity<NavigationGrid>();
            double now = SystemAPI.Time.ElapsedTime;
            if (!stagingSearches.TryGetValue(elite, out var search)
                || search.Projectile != projectile || search.Arena != arena
                || math.distancesq(search.ProjectileOrigin, projectilePosition.xz) > 16
                || math.distancesq(search.PlayerOrigin, playerPosition.xz) > 16
                || math.distancesq(search.EliteOrigin, elitePosition.xz) > 16
                || (search.RetryAt > 0 && now >= search.RetryAt))
            {
                search = new EliteStagingSearch
                {
                    Projectile = projectile,
                    Arena = arena,
                    ProjectileOrigin = projectilePosition.xz,
                    PlayerOrigin = playerPosition.xz,
                    EliteOrigin = elitePosition.xz,
                    Origin = new int2(originCell % geometry.Size.x, originCell / geometry.Size.x)
                };
                stagingSearches[elite] = search;
            }
            if (search.RetryAt > now)
            {
                return false;
            }
            // ENEMY-009: revalidate the chosen position against current bodies/terrain.
            if (search.HasCandidate && TryStagingCell(search.Candidate, ref geometry, elite, projectile,
                    elitePosition, projectilePosition, playerPosition, clearance,
                    desiredPunchDistance, enemies, out stagingPosition))
            {
                return true;
            }
            search.HasCandidate = false;
            // Large arenas must not scan every cell synchronously when no nearby shot fits.
            // Retain outward progress; waiting remains unstaged until a valid position is found.
            for (int scanned = 0, checkedCells = 0; scanned < 256 && checkedCells < 32; scanned++)
            {
                if (!search.TryNext(geometry.Size, out var cell))
                {
                    search.RetryAt = now + .5;
                    break;
                }
                if (math.any(cell < 0) || math.any(cell >= geometry.Size))
                {
                    continue;
                }
                checkedCells++;
                if (!TryStagingCell(cell, ref geometry, elite, projectile, elitePosition, projectilePosition,
                        playerPosition, clearance, desiredPunchDistance, enemies, out stagingPosition))
                {
                    continue;
                }
                search.Candidate = cell;
                search.HasCandidate = true;
                return true;
            }
            return false;
        }

        private bool TryStagingCell(
            int2 coordinates,
            ref NavigationGridBlob geometry,
            Entity elite,
            Entity projectile,
            float3 elitePosition,
            float3 projectilePosition,
            float3 playerPosition,
            float clearance,
            float desiredPunchDistance,
            NativeArray<Entity> enemies,
            out float3 stagingPosition)
        {
            stagingPosition = projectilePosition;
            if (math.any(coordinates < 0) || math.any(coordinates >= geometry.Size))
            {
                return false;
            }

            int cell = coordinates.y * geometry.Size.x + coordinates.x;
            float2 centre = NavigationGeometry.Center(ref geometry, cell);
            float3 candidate = new float3(centre.x, projectilePosition.y, centre.y);
            if (math.distancesq(candidate.xz, elitePosition.xz) < clearance * clearance
                || !HasDistantStagingClearance(elite, projectile, elitePosition, candidate,
                    playerPosition, desiredPunchDistance)
                || IsStagingPositionOccupied(elite, projectile, candidate, clearance, enemies))
            {
                return false;
            }

            stagingPosition = candidate;
            return true;
        }

        private bool HasDistantStagingClearance(Entity elite, Entity projectile, float3 elitePosition,
            float3 stagingPosition, float3 playerPosition, float desiredPunchDistance)
        {
            float3 desiredElitePosition = ElitePunchSystem.DesiredPosition(
                stagingPosition, playerPosition, desiredPunchDistance);
            desiredElitePosition.y = elitePosition.y;
            return HasNavigationClearance(elite, projectile, elitePosition, stagingPosition,
                       desiredElitePosition, false)
                && !HasWorldObstruction(elitePosition, desiredElitePosition);
        }

        private bool IsStagingPositionOccupied(Entity elite, Entity projectile, float3 stagingPosition,
            float clearance, NativeArray<Entity> enemies)
        {
            float clearanceSq = clearance * clearance;
            for (int index = 0; index < enemies.Length; index++)
            {
                Entity blocker = enemies[index];
                if (blocker == elite || blocker == projectile || !EntityManager.Exists(blocker)
                    || EntityManager.HasComponent<RespawnRequest>(blocker)
                    && EntityManager.IsComponentEnabled<RespawnRequest>(blocker)
                    || EntityManager.GetComponentData<EnemyLaunchState>(blocker).Phase == EnemyLaunchPhase.Defeated)
                {
                    continue;
                }

                if (math.distancesq(
                        EntityManager.GetComponentData<LocalTransform>(blocker).Position.xz,
                        stagingPosition.xz) < clearanceSq)
                {
                    return true;
                }
            }

            return false;
        }

        private bool TryGetNavigationReentry(Entity projectile, float3 position, out float3 destination)
        {
            destination = position;
            if (!SystemAPI.HasSingleton<NavigationGrid>() || !SystemAPI.HasSingleton<NavigationRuntimeSettings>()
                || SystemAPI.GetSingleton<NavigationRuntimeSettings>().Enabled == 0) return false;
            NavigationGrid grid = SystemAPI.GetSingleton<NavigationGrid>();
            if (!grid.Data.IsCreated) return false;
            ref NavigationGridBlob geometry = ref grid.Data.Value;
            float radius = EntityManager.GetComponentData<NavigationAgent>(projectile).Radius;
            int clearance = NavigationGeometry.ClearanceClass(ref geometry, radius);
            if (clearance < 0 || NavigationGeometry.Anchor(ref geometry, position.xz, clearance) >= 0) return false;
            bool escaped = NavigationGeometry.TryEscape(ref geometry, position.xz, radius, clearance, out float2 entry);
            if (!escaped && SystemAPI.HasSingleton<PhysicsWorldSingleton>() && EntityManager.HasComponent<PhysicsCollider>(projectile))
                escaped = NavigationPhysicalEscape.TryFind(ref geometry, SystemAPI.GetSingleton<PhysicsWorldSingleton>().CollisionWorld,
                    projectile, EntityManager.GetComponentData<LocalTransform>(projectile), EntityManager.GetComponentData<PhysicsCollider>(projectile),
                    GetComponentLookup<Enemy>(true), clearance, out entry);
            if (!escaped) return false;
            destination = new float3(entry.x, position.y, entry.y);
            return true;
        }

        private void ClearProjectileReentry(SupportElite elite, Entity projectile, float3 position, float3 entry)
        {
            if (!SystemAPI.HasSingleton<NavigationGrid>() || !SystemAPI.HasSingleton<NavigationRuntimeSettings>()
                || SystemAPI.GetSingleton<NavigationRuntimeSettings>().Enabled == 0) return;
            NavigationGrid grid = SystemAPI.GetSingleton<NavigationGrid>();
            if (!grid.Data.IsCreated) return;
            ref NavigationGridBlob geometry = ref grid.Data.Value;
            float projectileRadius = EntityManager.GetComponentData<NavigationAgent>(projectile).Radius;
            int projectileClass = NavigationGeometry.ClearanceClass(ref geometry, projectileRadius);
            if (projectileClass < 0 || NavigationGeometry.Anchor(ref geometry, position.xz, projectileClass) >= 0
                || math.distancesq(position.xz, entry.xz) < .0001f) return;
            float eliteRadius = EntityManager.GetComponentData<NavigationAgent>(elite.Entity).Radius;
            float clearance = projectileRadius + eliteRadius + .1f;
            if (DistanceSqToSegment(elite.Position, position, entry) >= clearance * clearance) return;

            // ENEMY-009 / COMBAT-017: a waiting owner must not physically seal its
            // projectile's ingress. Yield away from it before resuming the staging hold.
            float3 away = ElitePunchSystem.HorizontalDirection(position, elite.Position);
            float3 destination = elite.Position + away * (2f * clearance);
            int eliteClass = NavigationGeometry.ClearanceClass(ref geometry, eliteRadius);
            if (eliteClass < 0 || NavigationGeometry.Anchor(ref geometry, destination.xz, eliteClass) < 0
                || !NavigationGeometry.Segment(ref geometry, elite.Position.xz, destination.xz, geometry.Radii[eliteClass])) return;
            float speed = math.max(0f, EntityManager.GetComponentData<EnemyMovementSettings>(elite.Entity).MoveSpeed);
            EntityManager.SetComponentData(elite.Entity, new DesiredMovement { Direction = away, Speed = speed });
            EntityManager.SetComponentData(elite.Entity, NavigationIntent.Travel(destination, speed, .1f,
                float3.zero, NavigationGoalKind.ExactSetup));
        }

        private float3 GetProjectileApproachDestination(Entity projectile, Entity elite,
            float3 position, float3 elitePosition, float3 destination)
        {
            float clearance = EntityManager.GetComponentData<NavigationAgent>(projectile).Radius
                + EntityManager.GetComponentData<NavigationAgent>(elite).Radius + .1f;
            float3 direct = destination - position;
            direct.y = 0;
            float3 approach = ElitePunchSystem.GetCollisionAvoidingApproachDirection(
                position, elitePosition, destination, clearance);
            if (math.dot(math.normalizesafe(direct), approach) >= .99f || math.lengthsq(direct) < .0001f)
                return destination;

            float3 waypoint = position + approach * math.min(2f, math.length(direct));
            if (!SystemAPI.HasSingleton<NavigationGrid>() || !SystemAPI.HasSingleton<NavigationRuntimeSettings>()
                || SystemAPI.GetSingleton<NavigationRuntimeSettings>().Enabled == 0) return waypoint;
            NavigationGrid grid = SystemAPI.GetSingleton<NavigationGrid>();
            if (!grid.Data.IsCreated) return waypoint;
            ref NavigationGridBlob geometry = ref grid.Data.Value;
            int cls = NavigationGeometry.ClearanceClass(ref geometry,
                EntityManager.GetComponentData<NavigationAgent>(projectile).Radius);
            if (cls < 0) return destination;
            if (NavigationGeometry.Segment(ref geometry, position.xz, waypoint.xz, geometry.Radii[cls]))
                return waypoint;

            // If terrain blocks the chosen side, try the opposite side of the waiting elite.
            float3 perpendicular = math.normalizesafe(new float3(-direct.z, 0, direct.x));
            float side = math.dot(position - elitePosition, perpendicular) < 0f ? -1f : 1f;
            float3 opposite = elitePosition - perpendicular * side * clearance;
            opposite.y = position.y;
            return NavigationGeometry.Segment(ref geometry, position.xz, opposite.xz, geometry.Radii[cls])
                ? opposite : destination;
        }

        private bool IsApproachLaneClear(
            Entity elite,
            Entity projectile,
            float3 elitePosition,
            float3 projectilePosition,
            float3 playerPosition,
            float clearance,
            float desiredPunchDistance,
            NativeArray<Entity> enemies,
            bool requireDirectProjectilePath = true)
        {
            float3 desiredElitePosition = ElitePunchSystem.DesiredPosition(
                projectilePosition,
                playerPosition,
                desiredPunchDistance);
            desiredElitePosition.y = elitePosition.y;
            if (!HasNavigationClearance(elite, projectile, elitePosition, projectilePosition,
                    desiredElitePosition, requireDirectProjectilePath)
                || HasWorldObstruction(elitePosition, desiredElitePosition))
            {
                return false;
            }

            float clearanceSq = clearance * clearance;
            for (int index = 0; index < enemies.Length; index++)
            {
                Entity blocker = enemies[index];
                if (blocker == elite || blocker == projectile || !EntityManager.Exists(blocker)
                    || EntityManager.HasComponent<RespawnRequest>(blocker)
                    && EntityManager.IsComponentEnabled<RespawnRequest>(blocker))
                {
                    continue;
                }

                EnemyLaunchState blockerState = EntityManager.GetComponentData<EnemyLaunchState>(blocker);
                if (blockerState.Phase == EnemyLaunchPhase.Defeated)
                {
                    continue;
                }

                float3 blockerPosition = EntityManager.GetComponentData<LocalTransform>(blocker).Position;
                if (math.distancesq(blockerPosition.xz, projectilePosition.xz) < clearanceSq
                    || DistanceSqToSegment(blockerPosition, elitePosition, desiredElitePosition) < clearanceSq)
                {
                    return false;
                }
            }

            return true;
        }

        private bool HasNavigationClearance(Entity elite, Entity projectile, float3 elitePosition,
            float3 stagingPosition, float3 desiredElitePosition, bool requireDirectProjectilePath)
        {
            if (!SystemAPI.HasSingleton<NavigationGrid>() || !SystemAPI.HasSingleton<NavigationRuntimeSettings>()
                || SystemAPI.GetSingleton<NavigationRuntimeSettings>().Enabled == 0)
                return true;

            NavigationGrid grid = SystemAPI.GetSingleton<NavigationGrid>();
            if (!grid.Data.IsCreated) return true;
            ref NavigationGridBlob geometry = ref grid.Data.Value;
            float eliteRadius = EntityManager.GetComponentData<NavigationAgent>(elite).Radius;
            float projectileRadius = EntityManager.GetComponentData<NavigationAgent>(projectile).Radius;
            int eliteClass = NavigationGeometry.ClearanceClass(ref geometry, eliteRadius);
            int projectileClass = NavigationGeometry.ClearanceClass(ref geometry, projectileRadius);
            if (eliteClass < 0 || projectileClass < 0) return false;

            // ENEMY-009: a centre ray can pass where the elite's full body cannot.
            // Use the same inflated terrain/bounds and anchored endpoints as ExactSetup navigation.
            float2 projectilePosition = EntityManager.GetComponentData<LocalTransform>(projectile).Position.xz;
            int projectileStart = NavigationGeometry.Anchor(ref geometry, projectilePosition, projectileClass);
            int projectileEnd = NavigationGeometry.Anchor(ref geometry, stagingPosition.xz, projectileClass);
            var settings = EntityManager.GetComponentData<ElitePunchSettings>(elite);
            return projectileStart >= 0
                && projectileEnd >= 0
                && NavigationGeometry.Region(ref geometry, projectileStart, projectileClass)
                    == NavigationGeometry.Region(ref geometry, projectileEnd, projectileClass)
                && (!requireDirectProjectilePath
                    || NavigationGeometry.Segment(ref geometry, projectilePosition, stagingPosition.xz,
                        geometry.Radii[projectileClass]))
                && EliteApproachRoute.TryFind(elitePosition, stagingPosition, desiredElitePosition,
                    math.max(settings.PunchRadius, eliteRadius + projectileRadius), settings.PositionTolerance,
                    grid, eliteClass, out _);
        }

        private bool HasWorldObstruction(float3 start, float3 end)
        {
            if (math.distancesq(start, end) <= 0.0001f)
            {
                return false;
            }

            if (!SystemAPI.HasSingleton<PhysicsWorldSingleton>())
            {
                return false;
            }

            RaycastInput input = new RaycastInput
            {
                Start = start,
                End = end,
                Filter = new CollisionFilter
                {
                    BelongsTo = uint.MaxValue,
                    CollidesWith = ~(1u << 7),
                    GroupIndex = 0
                }
            };
            return SystemAPI.GetSingleton<PhysicsWorldSingleton>().CollisionWorld.CastRay(input);
        }

        public static DesiredMovement GetStagingMovement(
            float3 position,
            float3 destination,
            float moveSpeed,
            float tolerance)
        {
            float3 offset = destination - position;
            offset.y = 0f;
            float distance = math.length(offset);
            if (distance <= math.max(0f, tolerance))
            {
                return default;
            }

            return new DesiredMovement
            {
                Direction = offset / math.max(0.0001f, distance),
                Speed = math.max(0f, moveSpeed)
            };
        }

        public static float3 GetStagingSampleDirection(
            int index,
            float3 shotDirection,
            float3 perpendicular)
        {
            switch (index)
            {
                case 0: return perpendicular;
                case 1: return -perpendicular;
                case 2: return math.normalizesafe(perpendicular + shotDirection);
                case 3: return math.normalizesafe(-perpendicular + shotDirection);
                case 4: return math.normalizesafe(perpendicular - shotDirection);
                case 5: return math.normalizesafe(-perpendicular - shotDirection);
                case 6: return shotDirection;
                default: return -shotDirection;
            }
        }

        public static float DistanceSqToSegment(float3 point, float3 start, float3 end)
        {
            float2 segment = end.xz - start.xz;
            float lengthSq = math.lengthsq(segment);
            float time = lengthSq <= 0.0001f
                ? 0f
                : math.saturate(math.dot(point.xz - start.xz, segment) / lengthSq);
            return math.distancesq(point.xz, start.xz + segment * time);
        }

        private static int GetClosestEliteIndex(float3 normalPosition, NativeList<SupportElite> elites)
        {
            int closestIndex = -1;
            float closestDistanceSq = float.MaxValue;
            for (int index = 0; index < elites.Length; index++)
            {
                float distanceSq = math.distancesq(normalPosition.xz, elites[index].Position.xz);
                if (distanceSq < closestDistanceSq
                    || distanceSq == closestDistanceSq
                    && (closestIndex < 0 || elites[index].Entity.Index < elites[closestIndex].Entity.Index))
                {
                    closestIndex = index;
                    closestDistanceSq = distanceSq;
                }
            }

            return closestIndex;
        }

        private struct SupportElite
        {
            public Entity Entity;
            public float3 Position;
            public ElitePunchSettings Settings;
            public Entity SelectedProjectile;
            public bool CommittedSweep;
        }

        public static bool TryGetCorridorExitDirection(
            float3 position,
            float3 shotStart,
            float3 shotEnd,
            float corridorRadius,
            out float3 exitDirection)
        {
            float2 corridor = shotEnd.xz - shotStart.xz;
            float corridorLengthSq = math.lengthsq(corridor);
            float radius = math.max(0f, corridorRadius);
            if (corridorLengthSq <= 0.0001f || radius <= 0f)
            {
                exitDirection = float3.zero;
                return false;
            }

            float projection = math.dot(position.xz - shotStart.xz, corridor) / corridorLengthSq;
            if (projection <= 0f || projection >= 1f)
            {
                exitDirection = float3.zero;
                return false;
            }

            float2 closestPoint = shotStart.xz + corridor * projection;
            float2 away = position.xz - closestPoint;
            if (math.lengthsq(away) >= radius * radius)
            {
                exitDirection = float3.zero;
                return false;
            }

            float2 perpendicular = math.normalizesafe(new float2(-corridor.y, corridor.x));
            float side = math.dot(away, perpendicular) < 0f ? -1f : 1f;
            float2 horizontalDirection = math.normalizesafe(away, perpendicular * side);
            exitDirection = new float3(horizontalDirection.x, 0f, horizontalDirection.y);
            return true;
        }
    }
}
