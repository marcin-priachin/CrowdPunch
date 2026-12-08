using CrowdPunch.Components;
using CrowdPunch.Systems.Groups;
using CrowdPunch.Systems.Lifetime;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

namespace CrowdPunch.Systems.Physics
{
    [BurstCompile]
    [UpdateInGroup(typeof(GamePostPhysicsGroup))]
    [UpdateAfter(typeof(EnemyRespawnSystem))]
    [UpdateAfter(typeof(DasherRotationLockSystem))]
    public partial struct EnemyFacingSystem : ISystem
    {
        [BurstCompile]
        public void OnCreate(ref SystemState state) => state.RequireForUpdate<PlayerSnapshot>();

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            PlayerSnapshot player = SystemAPI.GetSingleton<PlayerSnapshot>();
            state.Dependency = new FacePlayerJob
            {
                Wizards = SystemAPI.GetComponentLookup<WizardSettings>(true),
                Dragons = SystemAPI.GetComponentLookup<DragonTuning>(true),
                Spikes = SystemAPI.GetComponentLookup<AlienSpikeVolley>(true),
                SporellaBursts = SystemAPI.GetComponentLookup<SporellaNormalBurst>(true),
                SporellaImpacts = SystemAPI.GetComponentLookup<SporellaImpactBurst>(true),
                MushroomLanes = SystemAPI.GetComponentLookup<MushroomWarningLane>(true),
                Defending = SystemAPI.HasSingleton<ProtectedPoint>(),
                Movements = SystemAPI.GetComponentLookup<DesiredMovement>(true),
                Contacts = SystemAPI.GetComponentLookup<EnemyContactAttemptState>(true),
                Elites = SystemAPI.GetComponentLookup<ElitePunchState>(true),
                Archetypes = SystemAPI.GetComponentLookup<EnemyArchetype>(true),
                DeltaTime = SystemAPI.Time.DeltaTime,
                PlayerPosition = player.Position,
                PlayerAvailable = player.IsAvailable,
                Dashers = SystemAPI.GetComponentLookup<DasherState>(true)
            }.ScheduleParallel(state.Dependency);
        }

        [BurstCompile]
        [WithAll(typeof(Enemy))]
        [WithNone(typeof(RespawnRequest))]
        private partial struct FacePlayerJob : IJobEntity
        {
            [ReadOnly] public ComponentLookup<WizardSettings> Wizards;
            [ReadOnly] public ComponentLookup<DragonTuning> Dragons;
            [ReadOnly] public ComponentLookup<AlienSpikeVolley> Spikes;
            [ReadOnly] public ComponentLookup<SporellaNormalBurst> SporellaBursts;
            [ReadOnly] public ComponentLookup<SporellaImpactBurst> SporellaImpacts;
            [ReadOnly] public ComponentLookup<MushroomWarningLane> MushroomLanes;
            public bool Defending;
            [ReadOnly] public ComponentLookup<DesiredMovement> Movements;
            [ReadOnly] public ComponentLookup<EnemyContactAttemptState> Contacts;
            [ReadOnly] public ComponentLookup<ElitePunchState> Elites;
            [ReadOnly] public ComponentLookup<EnemyArchetype> Archetypes;
            public float DeltaTime;
            public float3 PlayerPosition;
            public bool PlayerAvailable;
            [ReadOnly] public ComponentLookup<DasherState> Dashers;

            private void Execute(Entity entity, ref LocalTransform transform, ref PhysicsVelocity velocity,
                in EnemyLaunchState launch)
            {
                bool launched = launch.Phase == EnemyLaunchPhase.Launched;
                bool hasMushroomLane = MushroomLanes.TryGetComponent(entity, out var lane);
                if (!launched && launch.Phase != EnemyLaunchPhase.Defeated
                    && SporellaImpacts.TryGetComponent(entity, out var impact) && impact.InPlace)
                {
                    transform.Rotation = quaternion.LookRotationSafe(impact.FacingDirection, math.up());
                    velocity.Angular.y = 0f;
                    return;
                }
                if (hasMushroomLane && lane.FacingBeam != Entity.Null
                    && launch.Phase is EnemyLaunchPhase.Active or EnemyLaunchPhase.Recovering)
                {
                    transform.Rotation = quaternion.LookRotationSafe(lane.Direction, math.up());
                    velocity.Angular.y = 0f;
                    return;
                }
                if (!launched && Spikes.HasComponent(entity) && Spikes[entity].Phase != AlienSpikeVolleyPhase.Moving)
                {
                    velocity.Angular.y = 0;
                    return;
                }
                bool activeBaseline = launch.Phase == EnemyLaunchPhase.Active
                    && Archetypes.TryGetComponent(entity, out var archetype) && archetype.Value == EnemyArchetypeKind.Baseline;
                var contact = activeBaseline && Contacts.TryGetComponent(entity, out var attempt) ? attempt : default;
                bool charging = contact.IsAttempting != 0;
                if (!launched && ((!PlayerAvailable && !charging) ||
                    (launch.Phase != EnemyLaunchPhase.Active && launch.Phase != EnemyLaunchPhase.Recovering)))
                    return;
                bool hasDasher = Dashers.TryGetComponent(entity, out var dash);
                bool dasherTravel = hasDasher && launch.Phase == EnemyLaunchPhase.Active && dash.Phase == DasherPhase.Positioning;
                if (Defending && (dasherTravel || activeBaseline && !charging && contact.IsWindingUp == 0))
                {
                    // Separation and route changes can reverse the steering command before the body turns.
                    const float minimumTravelSpeed = .3f;
                    const float travelTurnDegreesPerSecond = 360f;
                    float2 travel = velocity.Linear.xz;
                    if (math.lengthsq(travel) >= math.square(minimumTravelSpeed))
                        transform.Rotation = TurnPlanar(transform.Rotation, travel,
                            math.radians(travelTurnDegreesPerSecond) * DeltaTime);
                    velocity.Angular.y = 0f;
                    return;
                }
                bool committedDash = hasDasher && dash.Phase == DasherPhase.Dashing;
                bool committedSweep = Elites.HasComponent(entity) && Elites[entity].Phase == ElitePunchPhase.CommittedSweep;
                float3 toward = committedDash
                    ? dash.LockedDirection
                    : launched ? velocity.Linear : PlayerPosition - transform.Position;
                toward.y = 0f;
                if (!launched && committedSweep) toward = Elites[entity].CommittedDirection;
                if (charging)
                {
                    // Match resolved motion after collisions; never steer the committed charge toward the player.
                    toward = new float3(velocity.Linear.x, 0f, velocity.Linear.z);
                    if (math.lengthsq(toward) <= .0001f && Movements.HasComponent(entity) && Movements[entity].Speed > 0)
                        toward = new float3(Movements[entity].Direction.x, 0f, Movements[entity].Direction.z);
                    if (math.lengthsq(toward) <= .0001f) toward = contact.CommittedDirection;
                    toward.y = 0f;
                }
                if (Defending && !activeBaseline && !launched && !committedDash
                    && Movements.HasComponent(entity) && Movements[entity].Speed > 0)
                    toward = Movements[entity].Direction;
                if (launch.Phase == EnemyLaunchPhase.Active && hasMushroomLane
                    && math.lengthsq(lane.Direction) > .001f)
                    toward = lane.Direction;
                if (launch.Phase == EnemyLaunchPhase.Active && SporellaBursts.TryGetComponent(entity, out var burst)
                    && math.lengthsq(burst.Sweep.Forward) > .001f)
                    toward = burst.Sweep.Forward;
                if (math.lengthsq(toward) <= 0.0001f) return;
                // Keep the physics capsule upright; animation supplies launched visual pitch.
                var originalRotation = transform.Rotation;
                var facing = quaternion.LookRotationSafe(toward, math.up());
                transform.Rotation = !launched && Wizards.HasComponent(entity)
                    ? math.slerp(transform.Rotation, facing, 1 - math.exp(-math.max(0, Wizards[entity].TurnSpeed) * DeltaTime)) : facing;
                if (!launched && Dragons.HasComponent(entity))
                {
                    float step = math.radians(Dragons[entity].TurnDegreesPerSecond) * DeltaTime;
                    // Use the original yaw: ordinary facing above is instantaneous for other archetypes.
                    transform.Rotation = TurnPlanar(originalRotation, toward.xz, step);
                }
                velocity.Angular.y = 0f;
            }

            private static quaternion TurnPlanar(quaternion rotation, float2 direction, float maximumTurn)
            {
                float3 forward = math.forward(rotation);
                float current = math.atan2(forward.x, forward.z);
                float target = math.atan2(direction.x, direction.y);
                float delta = math.atan2(math.sin(target - current), math.cos(target - current));
                return quaternion.RotateY(current + math.clamp(delta, -maximumTurn, maximumTurn));
            }
        }
    }
}
