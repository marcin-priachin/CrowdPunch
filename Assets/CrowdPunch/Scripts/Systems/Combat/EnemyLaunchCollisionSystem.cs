using CrowdPunch.Components;
using CrowdPunch.Systems.Groups;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Physics.Systems;
using Unity.Transforms;

namespace CrowdPunch.Systems.Combat
{
    /// <summary>
    /// Resolves solver contacts outward from launched enemies before explosions and recovery.
    /// </summary>
    [BurstCompile]
    [UpdateInGroup(typeof(GamePostPhysicsGroup))]
    [UpdateBefore(typeof(CrowdPunch.Systems.Physics.EnemyRecoverySystem))]
    public partial struct EnemyLaunchCollisionSystem : ISystem
    {
        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<SimulationSingleton>();
            state.RequireForUpdate<PhysicsWorldSingleton>();
            state.RequireForUpdate<Enemy>();
            state.RequireForUpdate<EnemyLaunchSettings>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // COMBAT-003/012. The planar buffer is final at this point. With
            // no contacts there is no graph or aim-correction snapshot to build.
            // A committed motor can still provide its own swept contact.
            Entity planarEntity = Entity.Null;
            bool planarStep = SystemAPI.TryGetSingleton<PlanarCrowdStep>(out var planar) && planar.Active;
            if (planarStep) SystemAPI.TryGetSingletonEntity<PlanarImpact>(out planarEntity);
            bool contacts = !planarStep || (planarEntity != Entity.Null
                && !SystemAPI.GetSingletonBuffer<PlanarImpact>(true).IsEmpty);
            bool sweeps = !planarStep || !SystemAPI.QueryBuilder()
                .WithAll<Enemy, EnemyLaunchState, AuthoritativeLaunchPath>().WithNone<RespawnRequest>().Build().IsEmpty;
            if (!contacts && !sweeps) return;

            EnemyLaunchSettings settings = SystemAPI.GetSingleton<EnemyLaunchSettings>();
            SystemAPI.TryGetSingletonEntity<LevelClearScore>(out var score);
            var damage = new CollisionDamageQueue
            {
                Score = score,
                Signals = SystemAPI.GetBufferLookup<AchievementSignal>(),
                Requests = SystemAPI.GetComponentLookup<DamageRequest>(),
                History = SystemAPI.GetBufferLookup<CollisionDamageHistory>(),
                Health = SystemAPI.GetComponentLookup<Health>(true),
                Tiers = SystemAPI.GetComponentLookup<EnemyTier>(true),
                Settings = settings
            };
            if (contacts) ScheduleContacts(ref state, settings, damage, planarEntity);
            if (!sweeps) return;

            // The motor can turn at a verified sweep contact without a solver event.
            state.Dependency = new SweptContactJob
            {
                Damage = damage,
                Enemies = SystemAPI.GetComponentLookup<Enemy>(true),
                Dashers = SystemAPI.GetComponentLookup<DasherSettings>(true),
                Launches = SystemAPI.GetComponentLookup<EnemyLaunchState>(true),
                Tiers = SystemAPI.GetComponentLookup<EnemyTier>(true),
                Respawns = SystemAPI.GetComponentLookup<RespawnRequest>(true),
                Feedbacks = SystemAPI.GetComponentLookup<EnemyImpactFeedback>(),
                MushroomImpacts = SystemAPI.GetBufferLookup<MushroomBeamImpact>(),
                MushroomBodyHits = SystemAPI.GetBufferLookup<MushroomBodyHit>(),
                Transforms = SystemAPI.GetComponentLookup<LocalTransform>(true),
                SporellaTuning = SystemAPI.GetComponentLookup<SporellaSettings>(true),
                SporellaBursts = SystemAPI.GetComponentLookup<SporellaImpactBurst>(),
                SporellaHistory = SystemAPI.GetBufferLookup<SporellaImpactHistory>(),
                Lifetimes = SystemAPI.GetComponentLookup<EnemyLifetime>(true),
                Now = SystemAPI.Time.ElapsedTime
            }.Schedule(state.Dependency);
        }

        private void ScheduleContacts(ref SystemState state, in EnemyLaunchSettings settings,
            in CollisionDamageQueue damage, Entity planarEntity)
        {
            EntityQuery correctionCandidateQuery = SystemAPI.QueryBuilder()
                .WithAll<LocalTransform>().WithAny<Enemy, Barricade, FallingPillar>()
                .Build();
            var contacts = new NativeList<LaunchContact>(Allocator.TempJob);
            SystemAPI.TryGetSingletonEntity<CrowdSolverSlot>(out var slotEntity);
            EnemyCollisionJob job = new EnemyCollisionJob
            {
                EnemyContacts = contacts,
                SurfaceContacts = new NativeList<LaunchContact>(Allocator.TempJob),
                Colliders = SystemAPI.GetComponentLookup<PhysicsCollider>(true),
                Tracks = SystemAPI.GetComponentLookup<TrackObject>(true),
                BossParts = SystemAPI.GetComponentLookup<BossPart>(true),
                Bosses = SystemAPI.GetComponentLookup<BossEncounter>(true),
                PlanarEntity = planarEntity,
                PlanarContacts = SystemAPI.GetBufferLookup<PlanarImpact>(true),
                SlotEntity = slotEntity,
                Slots = SystemAPI.GetBufferLookup<CrowdSolverSlot>(true),
                ExplosiveStates = SystemAPI.GetComponentLookup<ExplosiveEnemyState>(true),
                DetonationRequests = SystemAPI.GetComponentLookup<ExplosiveDetonationRequest>(),
                MushroomImpacts = SystemAPI.GetBufferLookup<MushroomBeamImpact>(),
                MushroomBodyHits = SystemAPI.GetBufferLookup<MushroomBodyHit>(),
                SporellaTuning = SystemAPI.GetComponentLookup<SporellaSettings>(true),
                SporellaBursts = SystemAPI.GetComponentLookup<SporellaImpactBurst>(),
                SporellaHistory = SystemAPI.GetBufferLookup<SporellaImpactHistory>(),
                SpikeBursts = SystemAPI.GetBufferLookup<AlienSpikeBurst>(),
                SpikeHistory = SystemAPI.GetBufferLookup<AlienSpikeBurstHistory>(),
                Lifetimes = SystemAPI.GetComponentLookup<EnemyLifetime>(true),
                SnakeHeads = SystemAPI.GetComponentLookup<SnakeHead>(true),
                Commitments = SystemAPI.GetComponentLookup<CommittedLaunchFlight>(),
                AuthoritativePaths = SystemAPI.GetComponentLookup<AuthoritativeLaunchPath>(),
                PairEndpoints = SystemAPI.GetComponentLookup<LinkedPairEndpoint>(),
                SnakeSegments = SystemAPI.GetComponentLookup<SnakeSegment>(),
                Armors = SystemAPI.GetComponentLookup<EnemyArmor>(),
                Barricades = SystemAPI.GetComponentLookup<Barricade>(true),
                Covers = SystemAPI.GetComponentLookup<RotatingCover>(true),
                Pillars = SystemAPI.GetComponentLookup<FallingPillar>(true),
                PillarTunings = SystemAPI.GetComponentLookup<PillarTuning>(true),
                FinaleAnchors = SystemAPI.GetComponentLookup<FinaleAnchor>(true),
                FinaleBosses = SystemAPI.GetComponentLookup<FinaleBoss>(true),
                ArmorSettings = SystemAPI.GetComponentLookup<EnemyArmorSettings>(true),
                ArmorHistory = SystemAPI.GetBufferLookup<ArmorHitHistory>(),
                MassLookup = SystemAPI.GetComponentLookup<PhysicsMass>(true),
                FeedbackLookup = SystemAPI.GetComponentLookup<EnemyImpactFeedback>(),
                ElapsedTime = SystemAPI.Time.ElapsedTime,
                EnemyLookup = SystemAPI.GetComponentLookup<Enemy>(true),
                LaunchStateLookup = SystemAPI.GetComponentLookup<EnemyLaunchState>(),
                RespawnLookup = SystemAPI.GetComponentLookup<RespawnRequest>(true),
                Damage = damage,
                DasherSettingsLookup = SystemAPI.GetComponentLookup<DasherSettings>(true),
                DasherStateLookup = SystemAPI.GetComponentLookup<DasherState>(true),
                TierLookup = SystemAPI.GetComponentLookup<EnemyTier>(true),
                TransformLookup = SystemAPI.GetComponentLookup<LocalTransform>(true),
                HealthLookup = SystemAPI.GetComponentLookup<Health>(true),
                VelocityLookup = SystemAPI.GetComponentLookup<PhysicsVelocity>(),
                CorrectionCandidates = settings.PropagationAimCorrectionRadius > 0f
                    ? correctionCandidateQuery.ToEntityArray(Allocator.TempJob)
                    : new NativeArray<Entity>(0, Allocator.TempJob),
                World = SystemAPI.GetSingleton<PhysicsWorldSingleton>().PhysicsWorld,
                MinimumPropagationImpulse = math.max(0f, settings.MinimumPropagationImpulse),
                PropagationAimCorrectionRadius = math.max(0f, settings.PropagationAimCorrectionRadius),
                PropagationAimMaximumAngleDegrees = settings.PropagationAimMaximumAngleDegrees,
                HomingDuration = settings.LaunchHomingDuration,
                LeadSeconds = settings.AimLeadSeconds,
                LeadMaximumDistance = settings.AimLeadMaximumDistance,
                MinimumDamageImpulse = math.max(0f, settings.MinimumDamageImpulse)
            };
            SystemAPI.TryGetSingleton(out job.Player);

            state.Dependency = job.Schedule(SystemAPI.GetSingleton<SimulationSingleton>(), state.Dependency);
            // CollisionEvent references the solver stream. Finish reading it in this physics step.
            state.Dependency = job.Schedule(state.Dependency);
            state.Dependency = JobHandle.CombineDependencies(contacts.Dispose(state.Dependency),
                job.CorrectionCandidates.Dispose(state.Dependency), job.SurfaceContacts.Dispose(state.Dependency));
        }

        [BurstCompile]
        private partial struct EnemyCollisionJob : ICollisionEventsJob, IJob
        {
            public NativeList<LaunchContact> EnemyContacts;
            public NativeList<LaunchContact> SurfaceContacts;
            [ReadOnly] public ComponentLookup<PhysicsCollider> Colliders;
            [ReadOnly] public ComponentLookup<TrackObject> Tracks;
            [ReadOnly] public ComponentLookup<BossPart> BossParts;
            [ReadOnly] public ComponentLookup<BossEncounter> Bosses;
            public Entity PlanarEntity;
            [ReadOnly] public BufferLookup<PlanarImpact> PlanarContacts;
            public Entity SlotEntity;
            [ReadOnly] public BufferLookup<CrowdSolverSlot> Slots;
            [ReadOnly] public ComponentLookup<ExplosiveEnemyState> ExplosiveStates;
            public ComponentLookup<ExplosiveDetonationRequest> DetonationRequests;
            public ComponentLookup<CommittedLaunchFlight> Commitments;
            public ComponentLookup<AuthoritativeLaunchPath> AuthoritativePaths;
            public BufferLookup<MushroomBeamImpact> MushroomImpacts;
            public BufferLookup<MushroomBodyHit> MushroomBodyHits;
            [ReadOnly] public ComponentLookup<SporellaSettings> SporellaTuning;
            public ComponentLookup<SporellaImpactBurst> SporellaBursts;
            public BufferLookup<SporellaImpactHistory> SporellaHistory;
            public BufferLookup<AlienSpikeBurst> SpikeBursts;
            public BufferLookup<AlienSpikeBurstHistory> SpikeHistory;
            [ReadOnly] public ComponentLookup<EnemyLifetime> Lifetimes;
            [ReadOnly] public ComponentLookup<SnakeHead> SnakeHeads;
            public ComponentLookup<LinkedPairEndpoint> PairEndpoints;
            public ComponentLookup<SnakeSegment> SnakeSegments;
            public ComponentLookup<EnemyArmor> Armors;
            [ReadOnly] public ComponentLookup<Barricade> Barricades;
            [ReadOnly] public ComponentLookup<RotatingCover> Covers;
            [ReadOnly] public ComponentLookup<FallingPillar> Pillars;
            [ReadOnly] public ComponentLookup<PillarTuning> PillarTunings;
            [ReadOnly] public ComponentLookup<FinaleAnchor> FinaleAnchors;
            [ReadOnly] public ComponentLookup<FinaleBoss> FinaleBosses;
            [ReadOnly] public ComponentLookup<EnemyArmorSettings> ArmorSettings;
            public BufferLookup<ArmorHitHistory> ArmorHistory;
            [ReadOnly] public ComponentLookup<PhysicsMass> MassLookup;
            public ComponentLookup<EnemyImpactFeedback> FeedbackLookup;
            public double ElapsedTime;
            [ReadOnly] public ComponentLookup<Enemy> EnemyLookup;
            public ComponentLookup<EnemyLaunchState> LaunchStateLookup;
            [ReadOnly] public ComponentLookup<RespawnRequest> RespawnLookup;
            public CollisionDamageQueue Damage;
            [ReadOnly] public ComponentLookup<DasherSettings> DasherSettingsLookup;
            [ReadOnly] public ComponentLookup<DasherState> DasherStateLookup;
            [ReadOnly] public ComponentLookup<EnemyTier> TierLookup;
            [ReadOnly] public ComponentLookup<LocalTransform> TransformLookup;
            [ReadOnly] public ComponentLookup<Health> HealthLookup;
            public ComponentLookup<PhysicsVelocity> VelocityLookup;
            [ReadOnly] public NativeArray<Entity> CorrectionCandidates;
            [ReadOnly] public PhysicsWorld World;
            public float MinimumPropagationImpulse;
            public float PropagationAimCorrectionRadius;
            public float PropagationAimMaximumAngleDegrees, HomingDuration, LeadSeconds, LeadMaximumDistance;
            public float MinimumDamageImpulse;
            public PlayerSnapshot Player;

            public void Execute(CollisionEvent contact) => Process(new LaunchContact(contact));

            private void Process(LaunchContact collisionEvent)
            {
                Entity entityA = collisionEvent.EntityA;
                Entity entityB = collisionEvent.EntityB;
                if (LinkedPairLaunchResolution.ArePartners(PairEndpoints, entityA, entityB)) return;
                bool enemyA = EnemyLookup.HasComponent(entityA);
                bool enemyB = EnemyLookup.HasComponent(entityB);
                if (enemyA && enemyB
                    && LaunchStateLookup.HasComponent(entityA) && LaunchStateLookup.HasComponent(entityB)
                    && !IsUnavailable(entityA) && !IsUnavailable(entityB))
                {
                    EnemyContacts.Add(collisionEvent);
                    return;
                }

                // CCD may report a resting contact after the impact in this same
                // step. It carries no load and cannot turn a clean bank into a corner.
                if (Damage.Settings.Arcade.Enabled && enemyA != enemyB && math.abs(collisionEvent.Normal.y) < .7f
                    && collisionEvent.CalculateDetails(ref World).EstimatedImpulse >= .01f)
                    SurfaceContacts.Add(collisionEvent);
                RecordContactResponses(collisionEvent, entityA, entityB);
                if (enemyA != enemyB)
                {
                    Entity body = enemyA ? entityA : entityB;
                    Entity surface = enemyA ? entityB : entityA;
                    if (!IsUnavailable(body) && LaunchStateLookup.HasComponent(body)
                        && math.abs(collisionEvent.Normal.y) < .7f)
                    {
                        var launch = LaunchStateLookup[body];
                        if (launch.Phase == EnemyLaunchPhase.Launched && launch.Owner == EnemyLaunchOwner.Player)
                        {
                            float3 normal = enemyA ? collisionEvent.Normal : -collisionEvent.Normal;
                            bool staticSurface = (enemyA ? collisionEvent.BodyIndexB : collisionEvent.BodyIndexA)
                                >= World.NumDynamicBodies;
                            bool bank = staticSurface && !Barricades.HasComponent(surface) && !Covers.HasComponent(surface)
                                && !(AuthoritativePaths.HasComponent(body) && AuthoritativePaths.IsComponentEnabled(body))
                                && FeedbackLookup.TryGetComponent(body, out var feedback)
                                && VelocityLookup.TryGetComponent(body, out var velocity)
                                && LaunchContactResponse.IsWallBank(feedback.IncomingVelocity, velocity.Linear, normal);
                            bool canAssist = PropagationAimCorrectionRadius > 0f && PropagationAimMaximumAngleDegrees > 0f;
                            if (bank || canAssist)
                            {
                                float impulse = collisionEvent.CalculateDetails(ref World).EstimatedImpulse;
                                if (bank && impulse >= .01f) launch.WallBankPending = 1;
                                if (canAssist && LaunchContactResponse.Meaningful(normal, impulse, MinimumPropagationImpulse))
                                {
                                    launch.RicochetSurface = surface;
                                    launch.RicochetNormal = normal;
                                }
                                LaunchStateLookup[body] = launch;
                            }
                        }
                    }
                    if (!IsUnavailable(body) && LaunchStateLookup.HasComponent(body)
                        && LaunchStateLookup[body].Phase == EnemyLaunchPhase.Launched && FeedbackLookup.HasComponent(body))
                    {
                        var feedback = FeedbackLookup[body];
                        if (ElapsedTime >= feedback.NextContactTime)
                        {
                            float speed = math.abs(math.dot(feedback.IncomingVelocity, collisionEvent.Normal));
                            if (speed <= .0001f) return;
                            var contact = collisionEvent.CalculateDetails(ref World);
                            ImpactFeedbackRecording.RecordWorldContact(ref feedback,
                                contact.AverageContactPointPosition, enemyA ? collisionEvent.Normal : -collisionEvent.Normal,
                                speed, contact.EstimatedImpulse, LaunchStateLookup[body], ElapsedTime);
                            FeedbackLookup[body] = feedback;
                        }
                    }
                }
            }

            public void Execute()
            {
                if (PlanarEntity != Entity.Null)
                {
                    var contacts = PlanarContacts[PlanarEntity];
                    for (int i = 0; i < contacts.Length; ++i) Process(new LaunchContact(contacts[i]));
                }

                for (int i = 0; i < SurfaceContacts.Length; ++i) ResolveBank(SurfaceContacts[i]);

                // Skip building an adjacency map when the step only contains ordinary crowd contacts.
                for (int i = 0; i < EnemyContacts.Length; i++)
                {
                    var contact = EnemyContacts[i];
                    if (IsLaunched(contact.EntityA) || IsLaunched(contact.EntityB))
                    {
                        ResolveEnemyContacts();
                        return;
                    }
                }
            }

            private struct FrontierBody
            {
                public Entity Body, Parent;
                public int ParentBodyIndex;
            }

            private struct Impact : System.IComparable<Impact>
            {
                public Entity Source, Target;
                public int Event;
                public ImpactPriority Priority;
                public float3 Point;

                public int CompareTo(Impact other) => Priority.CompareTo(other.Priority);
            }

            private void ResolveEnemyContacts()
            {
                using var adjacency = new NativeParallelMultiHashMap<Entity, int>(2 * EnemyContacts.Length, Allocator.Temp);
                using var pending = new NativeList<FrontierBody>(Allocator.Temp);
                using var impacts = new NativeList<Impact>(Allocator.Temp);
                using var processed = new NativeBitArray(EnemyContacts.Length, Allocator.Temp);
                // Only allocate for a step that actually removes armor.
                NativeHashMap<Entity, ShieldRecoil> recoils = default;
                for (int i = 0; i < EnemyContacts.Length; i++)
                {
                    var contact = EnemyContacts[i];
                    Entity a = contact.EntityA;
                    Entity b = contact.EntityB;
                    if (!adjacency.ContainsKey(a) && IsLaunched(a)) pending.Add(new FrontierBody { Body = a });
                    if (!adjacency.ContainsKey(b) && IsLaunched(b)) pending.Add(new FrontierBody { Body = b });
                    adjacency.Add(a, i);
                    adjacency.Add(b, i);
                }

                // COMBAT-003/012: gather the whole depth before any candidate can change eligibility.
                // A newly launched body still propagates on the next depth of this same solver step.
                int first = 0;
                while (first < pending.Length)
                {
                    int end = pending.Length;
                    impacts.Clear();
                    if (recoils.IsCreated) recoils.Clear();
                    for (int i = first; i < end; i++)
                    {
                        Entity source = pending[i].Body;
                        foreach (int index in adjacency.GetValuesForKey(source))
                        {
                            if (processed.IsSet(index)) continue;
                            processed.Set(index, true);
                            var contact = EnemyContacts[index];
                            Entity target = source == contact.EntityA ? contact.EntityB : contact.EntityA;
                            RecordContactResponses(contact, contact.EntityA, contact.EntityB);
                            var launch = LaunchStateLookup[source];
                            var victim = LaunchStateLookup[target];
                            RequestExplosiveContact(source, target, launch, victim);
                            RequestExplosiveContact(target, source, victim, launch);
                            if (victim.Phase == EnemyLaunchPhase.Launched || DasherSettingsLookup.HasComponent(source))
                                continue;

                            // A propagated body can transfer a real impulse without any
                            // pre-step speed. A resting seed's depenetration cannot start a chain.
                            if (pending[i].Parent == Entity.Null && !HasIncomingMotion(contact, source, adjacency))
                                continue;
                            var details = contact.CalculateDetails(ref World);
                            impacts.Add(new Impact
                            {
                                Source = source, Target = target, Event = index,
                                Point = details.AverageContactPointPosition,
                                Priority = new ImpactPriority
                                {
                                    Strength = math.max(0f, details.EstimatedImpulse), Damage = launch.LaunchDamage,
                                    Owner = launch.Owner, Punch = launch.OriginatingPunchSequence,
                                    Depth = launch.FeedbackChainDepth,
                                    Position = TransformLookup.TryGetComponent(source, out var pose) ? pose.Position : default,
                                    Direction = source == contact.EntityA ? -contact.Normal : contact.Normal
                                }
                            });
                        }
                    }

                    if (impacts.Length > 1) impacts.AsArray().Sort();
                    foreach (var hit in impacts)
                    {
                        var phase = LaunchStateLookup[hit.Target].Phase;
                        if (phase == EnemyLaunchPhase.Launched) continue;
                        ResolveImpact(EnemyContacts[hit.Event], hit.Source, hit.Target, phase, hit.Priority.Strength,
                            hit.Point, ref recoils);
                        if (IsLaunched(hit.Target))
                        {
                            if (Damage.Settings.Arcade.Enabled && adjacency.CountValuesForKey(hit.Source) == 1
                                && adjacency.CountValuesForKey(hit.Target) == 1)
                                ResolveCut(hit, EnemyContacts[hit.Event]);
                            var pair = EnemyContacts[hit.Event];
                            pending.Add(new FrontierBody
                            {
                                Body = hit.Target, Parent = hit.Source,
                                ParentBodyIndex = pair.EntityA == hit.Source ? pair.BodyIndexA : pair.BodyIndexB
                            });
                        }
                    }
                    // Siblings launched together must not become one another's aim targets.
                    for (int i = end; i < pending.Length; i++)
                    {
                        var child = pending[i];
                        bool inherited = Damage.Settings.LaunchDirectionInheritanceDepth > 0
                            && InheritLaunchDirection(child, first != 0);
                        CorrectPropagatedDirection(child.Parent, child.Body, inherited);
                    }
                    first = end;
                }
                if (recoils.IsCreated) recoils.Dispose();
            }

            private bool HasIncomingMotion(LaunchContact contact, Entity source,
                NativeParallelMultiHashMap<Entity, int> adjacency)
            {
                if (SlotEntity == Entity.Null || contact.SolvedApproach) return true;
                var slots = Slots[SlotEntity];
                if (slots.Length != World.NumDynamicBodies || Closing(contact, slots)) return true;
                // The committed motor can end a step on a vertex with zero displacement.
                if (AuthoritativePaths.TryGetComponent(source, out var path) && AuthoritativePaths.IsComponentEnabled(source)
                    && path.LaunchSequence == LaunchStateLookup[source].LaunchSequence)
                {
                    bool fromA = contact.EntityA == source;
                    var target = fromA ? contact.EntityB : contact.EntityA;
                    var incoming = path.CrowdSurface == target ? path.CrowdIncomingVelocity : path.IncomingVelocity;
                    if (math.dot(incoming.xz, fromA ? -contact.Normal.xz : contact.Normal.xz) > .01f) return true;
                }
                // A launch already in low-speed grace can itself be struck in this solve.
                foreach (int index in adjacency.GetValuesForKey(source))
                    if (Closing(EnemyContacts[index], slots)) return true;
                return false;
            }

            private static bool Closing(LaunchContact pair, DynamicBuffer<CrowdSolverSlot> slots)
            {
                if (pair.BodyIndexA >= slots.Length || pair.BodyIndexB >= slots.Length) return true;
                return ClosingSpeed(pair, slots) > .01f;
            }

            private static float ClosingSpeed(LaunchContact pair, DynamicBuffer<CrowdSolverSlot> slots)
            {
                var relative = slots[pair.BodyIndexB].Incoming - slots[pair.BodyIndexA].Incoming;
                return math.dot(relative.xz, pair.Normal.xz);
            }

            private bool IsLaunched(Entity entity) => LaunchStateLookup[entity].Phase == EnemyLaunchPhase.Launched;

            private void RequestExplosiveContact(Entity entity, Entity other, in EnemyLaunchState ownLaunch,
                in EnemyLaunchState otherLaunch)
            {
                if (!ExplosiveStates.TryGetComponent(entity, out var explosive) || explosive.HasExploded != 0
                    || !DetonationRequests.HasComponent(entity)) return;

                bool useOther = EnemyLaunchTransition.UseOtherTrigger(ownLaunch, otherLaunch);
                Entity source = useOther ? other : entity;
                var trigger = EnemyLaunchTransition.CaptureChain(source,
                    Lifetimes.TryGetComponent(source, out var life) ? life.Generation : 0,
                    useOther ? otherLaunch : ownLaunch);
                ExplosionResolutionSystem.RequestDetonation(ref DetonationRequests, entity, trigger);
            }

            private void RecordContactResponses(LaunchContact contact, Entity a, Entity b)
            {
                if (Damage.Settings.Arcade.Enabled && math.abs(contact.Normal.y) <= .7f)
                {
                    EndFirstLeg(contact, a, b);
                    EndFirstLeg(contact, b, a);
                }
                RecordCommittedContact(contact, a, b, contact.Normal);
                RecordCommittedContact(contact, b, a, -contact.Normal);
                StopHomingOnImpact(contact, a);
                StopHomingOnImpact(contact, b);
                RecordSnakeBounce(contact, a, b, contact.BodyIndexB >= World.NumDynamicBodies);
                RecordSnakeBounce(contact, b, a, contact.BodyIndexA >= World.NumDynamicBodies);
            }

            private bool IsUnavailable(Entity entity)
            {
                return RespawnLookup.HasComponent(entity) && RespawnLookup.IsComponentEnabled(entity);
            }

            private void EndFirstLeg(LaunchContact contact, Entity body, Entity other)
            {
                if (!Commitments.HasComponent(body) || !Commitments.IsComponentEnabled(body)
                    || !Ordinary(body) || !IsLaunched(body)
                    || !LaunchContactResponse.Meaningful(contact.Normal, contact.CalculateDetails(ref World).EstimatedImpulse,
                        MinimumPropagationImpulse)) return;
                bool motor = AuthoritativePaths.HasComponent(body) && AuthoritativePaths.IsComponentEnabled(body);
                if (motor && (!EnemyLookup.HasComponent(other) || !TierLookup.TryGetComponent(other, out var tier)
                    || !EnemyLaunchTransition.IsLaunchable(tier) || MushroomBodyHits.HasBuffer(other)
                    || SporellaTuning.HasComponent(other))) return;
                Commitments.SetComponentEnabled(body, false);
                if (!motor) return;
                var path = AuthoritativePaths[body];
                path.CrowdRelease = 1;
                AuthoritativePaths[body] = path;
                var v = VelocityLookup[body];
                v.Linear = path.IncomingVelocity;
                VelocityLookup[body] = v;
            }

            private void RecordCommittedContact(LaunchContact collision, Entity source, Entity other, float3 normal)
            {
                if (!Commitments.HasComponent(source) || !Commitments.IsComponentEnabled(source)
                    || !LaunchStateLookup.HasComponent(source)) return;
                var flight = Commitments[source];
                var launch = LaunchStateLookup[source];
                if (flight.LaunchSequence != launch.LaunchSequence || flight.Cancelled != 0
                    || launch.Phase != EnemyLaunchPhase.Launched || math.abs(normal.y) > .7f) return;
                var details = collision.CalculateDetails(ref World);
                if (!LaunchContactResponse.Meaningful(normal, details.EstimatedImpulse, MinimumPropagationImpulse)) return;
                CommittedLaunchPlan.RecordContact(ref flight, other, normal);
                Commitments[source] = flight;
            }

            private void StopHomingOnImpact(LaunchContact collision, Entity entity)
            {
                if (!LaunchStateLookup.HasComponent(entity) || math.abs(collision.Normal.y) > .7f) return;
                var launch = LaunchStateLookup[entity];
                if (launch.Phase != EnemyLaunchPhase.Launched || launch.HomingTarget == Entity.Null) return;
                var details = collision.CalculateDetails(ref World);
                if (!LaunchContactResponse.Meaningful(collision.Normal, details.EstimatedImpulse, MinimumPropagationImpulse)) return;
                LaunchAimPrediction.StopHoming(ref launch);
                LaunchStateLookup[entity] = launch;
            }

            private void RecordSnakeBounce(LaunchContact collision, Entity source, Entity other, bool staticSurface)
            {
                if (!SnakeSegments.HasComponent(source) || !FeedbackLookup.HasComponent(source)
                    || !LaunchStateLookup.HasComponent(source)
                    || LaunchStateLookup[source].Phase != EnemyLaunchPhase.Launched) return;
                var segment = SnakeSegments[source];
                bool wall = staticSurface && !EnemyLookup.HasComponent(other) && math.abs(collision.Normal.y) <= .7f;
                if (segment.Detached == 0 || (segment.BouncedOutsideOwner != 0 && !wall) || other == segment.Head
                    || SnakeSegments.HasComponent(other) && SnakeSegments[other].Head == segment.Head
                        && SnakeSegments[other].Generation == segment.Generation) return;
                float3 incoming = FeedbackLookup[source].IncomingVelocity;
                if (FeedbackLookup.HasComponent(other)) incoming -= FeedbackLookup[other].IncomingVelocity;
                if (math.abs(math.dot(incoming.xz, collision.Normal.xz)) <= .1f) return;
                var details = collision.CalculateDetails(ref World);
                SnakeProjectileCollision.RecordExternalBounce(ref segment, incoming, collision.Normal, details.EstimatedImpulse);
                if (wall)
                    SnakeProjectileCollision.RecordWallBounce(ref segment, incoming, collision.Normal,
                        details.EstimatedImpulse, details.AverageContactPointPosition, ElapsedTime);
                SnakeSegments[source] = segment;
            }

            private struct ShieldRecoil
            {
                public float ClosingSpeed, Impulse, InverseMass;
                public ContactPushDirection Push;
            }

            // ENEMY-014. Keep the strongest accepted hit and its normal single-hit response. The
            // solver can give equal incoming hits different impulses, especially against a wall.
            private void ResolveShieldRecoil(LaunchContact contact, Entity source, Entity target,
                float impulse, bool absorbed, ref NativeHashMap<Entity, ShieldRecoil> recoils)
            {
                ShieldRecoil recoil = default;
                if (!absorbed && (!recoils.IsCreated || !recoils.TryGetValue(target, out recoil))) return;
                if (!VelocityLookup.TryGetComponent(target, out var velocity)) return;
                var normal = source == contact.EntityA ? -contact.Normal : contact.Normal;
                float2 offset = TransformLookup[target].Position.xz - TransformLookup[source].Position.xz;
                float2 direction = math.normalizesafe(offset, new float2(0, 1));
                float closing = 0;
                if (SlotEntity != Entity.Null)
                {
                    var slots = Slots[SlotEntity];
                    if (slots.Length == World.NumDynamicBodies &&
                        contact.BodyIndexA < slots.Length && contact.BodyIndexB < slots.Length)
                        closing = ClosingSpeed(contact, slots);
                }
                float inverseMass = MassLookup.TryGetComponent(source, out var mass) ? mass.InverseMass : 0;
                if (absorbed)
                {
                    if (!recoils.IsCreated) recoils = new NativeHashMap<Entity, ShieldRecoil>(4, Allocator.Temp);
                    recoil.ClosingSpeed = closing;
                    recoil.Impulse = impulse;
                    recoil.InverseMass = inverseMass;
                }
                else
                {
                    // For a same-step transfer with no incoming motion, compare the actual impulses.
                    bool tied = math.max(closing, recoil.ClosingSpeed) > .01f
                        ? inverseMass == recoil.InverseMass && math.abs(closing - recoil.ClosingSpeed) <= .001f
                        : math.abs(impulse - recoil.Impulse) <= .001f;
                    if (!tied) return;
                }

                float2 incoming = math.normalizesafe(normal.xz, direction);
                recoil.Push.Add(new float3(incoming.x, 0, incoming.y));
                recoils[target] = recoil;
                velocity.Linear.xz = (absorbed ? direction : recoil.Push.Direction.xz) * ArmorSettings[target].KnockbackSpeed;
                VelocityLookup[target] = velocity;
            }

            private void ResolveImpact(
                LaunchContact collisionEvent,
                Entity source,
                Entity target,
                EnemyLaunchPhase targetPhase, float estimatedImpulse, float3 point,
                ref NativeHashMap<Entity, ShieldRecoil> recoils)
            {
                if (SnakeHitRules.Protected(target, SnakeHeads, SnakeSegments)) return;
                if (DasherStateLookup.HasComponent(target)
                    && DasherStateLookup[target].Phase == DasherPhase.Dashing) return;
                if (targetPhase != EnemyLaunchPhase.Active && targetPhase != EnemyLaunchPhase.Recovering)
                {
                    return;
                }

                var triggeringLaunch = LaunchStateLookup[source];
                float threshold = math.min(MinimumDamageImpulse, MinimumPropagationImpulse);
                if (Armors.HasComponent(target) && Armors[target].Stages > 0)
                    threshold = MinimumPropagationImpulse;
                if (triggeringLaunch.Owner == EnemyLaunchOwner.Player && estimatedImpulse >= math.max(.01f, threshold)
                    && SnakeSegments.TryGetComponent(source, out var orb) && orb.Detached != 0)
                    Damage.Unlock(CampaignAchievement.Tailspin);
                if (triggeringLaunch.Owner == EnemyLaunchOwner.Player
                    && estimatedImpulse >= math.max(.01f, threshold)
                    && (SpikeBursts.HasBuffer(source) || SpikeBursts.HasBuffer(target)))
                {
                    uint lifetime = Lifetimes.HasComponent(source) ? Lifetimes[source].Generation : 0;
                    RecordSpikeBurst(source, source, triggeringLaunch, lifetime);
                    RecordSpikeBurst(target, source, triggeringLaunch, lifetime);
                }

                if (Armors.HasComponent(target))
                {
                    // Use the existing meaningful-impact thresholds, independent of launch ownership.
                    var armor = Armors[target];
                    if (armor.Stages > 0 && estimatedImpulse < math.max(.01f, MinimumPropagationImpulse)) return;
                    float damage = EnemyCollisionDamage.Calculate(LaunchStateLookup[source].LaunchDamage,
                        estimatedImpulse, Damage.Settings);
                    var history = ArmorHistory[target];
                    int previousCount = history.Length;
                    var outcome = ArmorHitResolution.Resolve(ref armor, ArmorSettings[target], history,
                        source, triggeringLaunch.LaunchSequence, ElapsedTime, damage);
                    Armors[target] = armor;
                    if (outcome != ArmorHitOutcome.Ordinary)
                    {
                        // Only a newly consumed, meaningful contact can contribute to this depth's recoil.
                        if (history.Length > previousCount && estimatedImpulse >= math.max(.01f, MinimumPropagationImpulse))
                            ResolveShieldRecoil(collisionEvent, source, target, estimatedImpulse,
                                outcome == ArmorHitOutcome.Absorbed, ref recoils);
                        return;
                    }
                }
                bool mushroom = MushroomBodyHits.HasBuffer(target);
                SporellaTuning.TryGetComponent(target, out var sporella);
                if (mushroom || sporella.FireInPlaceOnHit)
                {
                    if (estimatedImpulse >= math.max(.01f, threshold))
                        ReboundFromShooter(source, target, triggeringLaunch, mushroom, sporella, collisionEvent, estimatedImpulse);
                }
                // Establish launch before queuing damage so lethal collision damage is deferred deterministically.
                else if (estimatedImpulse >= MinimumPropagationImpulse)
                {
                    PropagateLaunch(source, target, collisionEvent, estimatedImpulse);
                }

                TryQueueDamage(source, target, collisionEvent, estimatedImpulse);
                if (FeedbackLookup.HasComponent(source) && FeedbackLookup.HasComponent(target))
                {
                    var feedback = FeedbackLookup[target];
                    float3 relative = FeedbackLookup[source].IncomingVelocity - feedback.IncomingVelocity;
                    // Only closing speed along the contact normal counts, not grazing travel speed.
                    float speed = math.abs(math.dot(relative, collisionEvent.Normal));
                    // A body may receive and transfer momentum within the same solver step.
                    // Its pre-step speed is then zero; impulse/mass estimates that transferred delta-v.
                    if (MassLookup.HasComponent(source))
                        speed = math.max(speed, estimatedImpulse * MassLookup[source].InverseMass);
                    var significance = LaunchStateLookup[source];
                    significance.FeedbackChainDepth = math.min(64, significance.FeedbackChainDepth + 1);
                    ImpactFeedbackRecording.Record(ref feedback, CombatImpactKind.EnemyCollision,
                        point, math.normalizesafe(relative,
                            source == collisionEvent.EntityA ? -collisionEvent.Normal : collisionEvent.Normal), speed,
                        estimatedImpulse, significance, ElapsedTime);
                    FeedbackLookup[target] = feedback;
                }
            }

            private void ReboundFromShooter(Entity source, Entity target, EnemyLaunchState launch,
                bool mushroom, in SporellaSettings sporella, LaunchContact collision, float impulse)
            {
                var targetVelocity = VelocityLookup[target];
                float3 position = TransformLookup[target].Position;
                float3 normal = source == collision.EntityA ? collision.Normal : -collision.Normal;
                float3 incoming = IncomingVelocity(source, target, launch, normal, impulse);
                bool motorContact = AuthoritativePaths.TryGetComponent(source, out var path)
                    && AuthoritativePaths.IsComponentEnabled(source) && path.LaunchSequence == launch.LaunchSequence;
                float sweepImpulse = motorContact && path.Contact == target
                    ? math.max(impulse, path.ContactImpulse) : impulse;
                float3 direction = MushroomShotGeometry.Horizontal(incoming, math.forward());
                targetVelocity.Linear.xz = float2.zero;
                VelocityLookup[target] = targetVelocity;
                if (HealthLookup[target].Current > 0f)
                {
                    if (mushroom)
                        MushroomShooterAttackSystem.RecordStationaryBodyHitOnce(MushroomImpacts[target], MushroomBodyHits[target],
                            source, position, direction, launch, sweepImpulse);
                    else if (launch.Owner == EnemyLaunchOwner.Player && sporella.CanEmitOnLaunch(EnemyLaunchCause.EnemyCollision))
                    {
                        var burst = SporellaBursts[target];
                        SporellaImpactRecording.QueueInPlace(ref burst, SporellaHistory[target], source,
                            Lifetimes.TryGetComponent(source, out var life) ? life.Generation : 0,
                            launch, direction, math.min(64, launch.FeedbackChainDepth + 1), sweepImpulse);
                        SporellaBursts[target] = burst;
                    }
                }
                if (math.abs(normal.y) > .7f) return;
                if (motorContact)
                {
                    if (path.Contact == Entity.Null)
                    {
                        path.Contact = target;
                        path.ContactNormal = normal;
                        path.ContactImpulse = impulse;
                        path.IncomingVelocity = incoming;
                        AuthoritativePaths[source] = path;
                    }
                    return;
                }

                var velocity = VelocityLookup[source];
                velocity.Linear = LaunchContactResponse.PlantedShooterRebound(velocity.Linear, incoming,
                    TransformLookup[source].Position, normal, Player);
                VelocityLookup[source] = velocity;
                if (Commitments.HasComponent(source) && Commitments.IsComponentEnabled(source))
                {
                    var flight = Commitments[source];
                    CommittedLaunchPlan.Cancel(ref flight, ref launch);
                    Commitments[source] = flight;
                }
                LaunchAimPrediction.StopHoming(ref launch);
                LaunchStateLookup[source] = launch;
            }

            private float3 IncomingVelocity(Entity source, Entity target, in EnemyLaunchState launch, float3 normal, float impulse)
            {
                if (AuthoritativePaths.TryGetComponent(source, out var path) && AuthoritativePaths.IsComponentEnabled(source)
                    && path.LaunchSequence == launch.LaunchSequence)
                {
                    return path.CrowdSurface == target && path.Contact != target ? path.CrowdIncomingVelocity : path.IncomingVelocity;
                }
                if (FeedbackLookup.TryGetComponent(source, out var feedback) && math.lengthsq(feedback.IncomingVelocity.xz) > .0001f)
                    return feedback.IncomingVelocity;
                if (VelocityLookup.TryGetComponent(source, out var velocity) && math.dot(velocity.Linear.xz, normal.xz) < -.0001f)
                    return velocity.Linear;

                float3 towardContact = MushroomShotGeometry.Horizontal(-normal,
                    MushroomShotGeometry.Horizontal(TransformLookup[target].Position - TransformLookup[source].Position, math.forward()));
                float speed = MassLookup.TryGetComponent(source, out var mass) ? impulse * mass.InverseMass : 0f;
                return towardContact * math.max(.01f, speed);
            }

            private void RecordSpikeBurst(Entity spike, Entity source, in EnemyLaunchState launch, uint lifetime)
            {
                if (SpikeBursts.TryGetBuffer(spike, out var bursts))
                    AlienSpikeBurstRecording.Queue(bursts, SpikeHistory[spike], TransformLookup[spike], source, launch, lifetime);
            }

            private void PropagateLaunch(Entity source, Entity target, LaunchContact collision, float estimatedImpulse)
            {
                if (!TierLookup.HasComponent(target)
                    || !EnemyLaunchTransition.IsLaunchable(TierLookup[target])) return;
                EnemyLaunchState sourceState = LaunchStateLookup[source];
                EnemyLaunchState targetState = LaunchStateLookup[target];
                var trigger = EnemyLaunchTransition.CaptureChain(source,
                    Lifetimes.TryGetComponent(source, out var life) ? life.Generation : 0, sourceState);
                EnemyLaunchTransition.BeginFromChain(ref targetState, EnemyLaunchCause.EnemyCollision, sourceState.LaunchDamage, trigger);
                if (sourceState.Owner == EnemyLaunchOwner.Player
                    && (sourceState.LastCause == EnemyLaunchCause.PlayerPunch || sourceState.PunchTransferDepth > 0))
                    targetState.PunchTransferDepth = sourceState.PunchTransferDepth + 1;
                targetState.PropagatedLaunchCount++;
                targetState.LastPropagationImpulse = estimatedImpulse;
                LaunchStateLookup[target] = targetState;
                bool linked = PairEndpoints.TryGetComponent(target, out var endpoint) && endpoint.Pair != Entity.Null;
                bool shooter = targetState.Owner == EnemyLaunchOwner.Player
                    && (MushroomImpacts.HasBuffer(target) || SporellaBursts.HasComponent(target));
                if (!linked && !shooter) return;
                float3 normal = source == collision.EntityA ? collision.Normal : -collision.Normal;
                float3 incoming = IncomingVelocity(source, target, sourceState, normal, estimatedImpulse);
                if (linked)
                {
                    endpoint.BodySwing = LinkedPairLaunchResolution.CreateBodySwing(targetState.LaunchSequence, incoming);
                    PairEndpoints[target] = endpoint;
                }
                if (!shooter) return;
                if (MushroomImpacts.TryGetBuffer(target, out var impacts))
                {
                    MushroomShooterAttackSystem.RecordLaunchHit(impacts, TransformLookup[target].Position, incoming, targetState);
                }
                else SporellaBursts[target] = SporellaImpactRecording.BodyLaunch(targetState.LaunchSequence, incoming);
            }

            private bool InheritLaunchDirection(in FrontierBody child, bool parentLaunchedThisStep)
            {
                int depth = LaunchStateLookup[child.Body].PunchTransferDepth;
                if (depth <= 0 || depth > Damage.Settings.LaunchDirectionInheritanceDepth
                    || !Ordinary(child.Parent) || !Ordinary(child.Body)
                    || !VelocityLookup.TryGetComponent(child.Body, out var velocity)) return false;

                // A same-step parent was walking or stationary at the start of the solve.
                // Its preceding transfer already established the heading for this depth.
                float2 incoming;
                if (parentLaunchedThisStep) incoming = VelocityLookup[child.Parent].Linear.xz;
                else if (!Incoming(child.Parent, child.ParentBodyIndex, out incoming)) return false;
                if (!ArcadeLaunchResponse.InheritDirection(incoming, ref velocity.Linear)) return false;
                VelocityLookup[child.Body] = velocity;
                return true;
            }

            private void CorrectPropagatedDirection(Entity source, Entity launchedTarget, bool inherited)
            {
                if (PropagationAimCorrectionRadius <= 0f || PropagationAimMaximumAngleDegrees <= 0f
                    || !VelocityLookup.HasComponent(launchedTarget)
                    || !TransformLookup.HasComponent(launchedTarget)) return;

                PhysicsVelocity velocity = VelocityLookup[launchedTarget];
                float horizontalSpeed = math.length(velocity.Linear.xz);
                if (horizontalSpeed <= 0.0001f) return;

                float bestEntry = float.MaxValue;
                float sourceRadius = Damage.Settings.Arcade.Enabled && Colliders.TryGetComponent(launchedTarget, out var collider)
                    ? ArcadeLaunchResponse.Radius(collider, TransformLookup[launchedTarget].Scale) : 0f;
                float range = sourceRadius > 0f && Ordinary(launchedTarget)
                    ? ArcadeLaunchResponse.GuidanceRange(horizontalSpeed, Damage.Settings) : PropagationAimCorrectionRadius;
                float3 launchedPosition = TransformLookup[launchedTarget].Position;
                Entity best = Entity.Null;
                float bestDot = float.MinValue;
                float bestDistanceSq = float.MaxValue;

                for (int i = 0; i < CorrectionCandidates.Length; i++)
                {
                    Entity candidate = CorrectionCandidates[i];
                    if (candidate == source || candidate == launchedTarget || !TransformLookup.HasComponent(candidate)
                        || LinkedPairLaunchResolution.ArePartners(PairEndpoints, launchedTarget, candidate)) continue;
                    float3 offset = TransformLookup[candidate].Position - launchedPosition;
                    if (math.lengthsq(offset.xz) > math.square(range)) continue;
                    float reach = sourceRadius > 0 && EnemyLookup.HasComponent(candidate) && Colliders.TryGetComponent(candidate, out var shape)
                        ? sourceRadius + ArcadeLaunchResponse.Radius(shape, TransformLookup[candidate].Scale) : 0f;
                    var motion = VelocityLookup.TryGetComponent(candidate, out var moving) ? moving.Linear : float3.zero;
                    if (!LaunchAimPrediction.PreferIntercept(velocity.Linear, offset, motion, reach, Damage.Settings,
                        candidate.Index, best == Entity.Null ? int.MaxValue : best.Index, bestEntry,
                        bestDot, bestDistanceSq, out float entry, out float dot, out float distanceSq, range)) continue;
                    if (SnakeSegments.HasComponent(launchedTarget))
                    {
                        var segment = SnakeSegments[launchedTarget];
                        if (segment.BouncedOutsideOwner == 0 && (candidate == segment.Head
                            || SnakeSegments.HasComponent(candidate) && SnakeSegments[candidate].Head == segment.Head
                                && SnakeSegments[candidate].Generation == segment.Generation)) continue;
                    }
                    if (SnakeHitRules.Protected(candidate, SnakeHeads, SnakeSegments) || IsUnavailable(candidate)
                        || !CanCorrectToward(candidate)) continue;

                    var obstruction = new LaunchObstructionCollector { Source = launchedTarget, Target = candidate, Enemies = EnemyLookup };
                    float3 end = TransformLookup[candidate].Position;
                    if (PillarTunings.TryGetComponent(candidate, out var tuning))
                        end = LaunchAimPrediction.PillarObstructionPoint(tuning, launchedPosition, end);
                    if (World.CollisionWorld.CastRay(new RaycastInput { Start = launchedPosition,
                        End = end, Filter = CollisionFilter.Default }, ref obstruction)) continue;
                    best = candidate;
                    bestDot = dot;
                    bestEntry = entry;
                    bestDistanceSq = distanceSq;
                }

                if (best == Entity.Null) return;
                EnemyLaunchState launchedState = LaunchStateLookup[launchedTarget];
                launchedState.HomingTarget = best;
                launchedState.HomingSecondsRemaining = HomingDuration;
                LaunchStateLookup[launchedTarget] = launchedState;
                // Only close near misses get the initial correction. Distant targets
                // use the same bounded turn on subsequent steps as wall banks.
                if (inherited || bestEntry < float.MaxValue || bestDistanceSq > math.square(PropagationAimCorrectionRadius)) return;
                float3 targetVelocity = VelocityLookup.HasComponent(best) ? VelocityLookup[best].Linear : float3.zero;
                velocity.Linear = LaunchAimPrediction.CorrectVelocity(velocity.Linear, launchedPosition, TransformLookup[best].Position,
                    targetVelocity, PropagationAimMaximumAngleDegrees, LeadSeconds, LeadMaximumDistance);
                VelocityLookup[launchedTarget] = velocity;
            }

            private bool CanCorrectToward(Entity candidate)
            {
                if (Pillars.TryGetComponent(candidate, out var pillar)) return PunchAimAssist.CanTargetPillar(pillar);
                if (Barricades.TryGetComponent(candidate, out var barricade))
                {
                    bool anchorActive = !FinaleAnchors.TryGetComponent(candidate, out var anchor)
                        || FinaleBosses.TryGetComponent(anchor.Boss, out var anchorBoss) && FinaleHitResolution.Active(anchor, anchorBoss);
                    bool isFinaleBoss = FinaleBosses.TryGetComponent(candidate, out var boss);
                    return PunchAimAssist.CanTargetBarricade(barricade, anchorActive, isFinaleBoss, boss);
                }
                return LaunchStateLookup.TryGetComponent(candidate, out var launch)
                    && (launch.Phase == EnemyLaunchPhase.Active || launch.Phase == EnemyLaunchPhase.Recovering)
                    && HealthLookup.TryGetComponent(candidate, out var health) && health.Current > 0f;
            }

            private void TryQueueDamage(Entity source, Entity target, LaunchContact contact, float estimatedImpulse)
            {
                var launch = LaunchStateLookup[source];
                if (TierLookup.TryGetComponent(target, out var tier) && tier.Value == EnemyCombatTier.Elite)
                {
                    if (!EnemyCollisionDamage.CanDamage(tier.Value, launch.Owner)) return;
                    estimatedImpulse = math.max(estimatedImpulse, EstimateEliteImpact(source, target, launch, contact));
                }

                Damage.TryQueue(source, target, launch, estimatedImpulse);
            }

            private float EstimateEliteImpact(Entity source, Entity target, in EnemyLaunchState launch, LaunchContact contact)
            {
                if (math.abs(contact.Normal.y) > .7f || !AuthoritativePaths.HasComponent(source)
                    || !AuthoritativePaths.IsComponentEnabled(source)) return 0f;
                var path = AuthoritativePaths[source];
                if (path.LaunchSequence != launch.LaunchSequence) return 0f;
                if (path.Contact == target && math.abs(path.ContactNormal.y) <= .7f) return path.ContactImpulse;
                if (!MassLookup.HasComponent(source) || !MassLookup.HasComponent(target)
                    || !FeedbackLookup.HasComponent(target)) return 0f;

                // The motor can slow to reach a vertex. Recover the incoming impulse for damage
                // on this real solver contact while leaving the elite's physical response alone.
                float3 incoming = path.CrowdSurface == target ? path.CrowdIncomingVelocity : path.IncomingVelocity;
                float3 towardTarget = source == contact.EntityA ? -contact.Normal : contact.Normal;
                float closingSpeed = math.dot(incoming - FeedbackLookup[target].IncomingVelocity, towardTarget);
                float inverseMass = MassLookup[source].InverseMass + MassLookup[target].InverseMass;
                return math.max(0f, closingSpeed) / math.max(.0001f, inverseMass);
            }
        }

        [BurstCompile]
        [WithAll(typeof(Enemy))]
        [WithNone(typeof(RespawnRequest))]
        private partial struct SweptContactJob : IJobEntity
        {
            public CollisionDamageQueue Damage;
            [ReadOnly] public ComponentLookup<Enemy> Enemies;
            [ReadOnly] public ComponentLookup<DasherSettings> Dashers;
            [ReadOnly] public ComponentLookup<EnemyLaunchState> Launches;
            [ReadOnly] public ComponentLookup<EnemyTier> Tiers;
            [ReadOnly] public ComponentLookup<RespawnRequest> Respawns;
            public ComponentLookup<EnemyImpactFeedback> Feedbacks;
            public BufferLookup<MushroomBeamImpact> MushroomImpacts;
            public BufferLookup<MushroomBodyHit> MushroomBodyHits;
            [ReadOnly] public ComponentLookup<LocalTransform> Transforms;
            [ReadOnly] public ComponentLookup<SporellaSettings> SporellaTuning;
            public ComponentLookup<SporellaImpactBurst> SporellaBursts;
            public BufferLookup<SporellaImpactHistory> SporellaHistory;
            [ReadOnly] public ComponentLookup<EnemyLifetime> Lifetimes;
            public double Now;

            private void Execute(Entity source, in EnemyLaunchState launch, in AuthoritativeLaunchPath path)
            {
                Entity target = path.Contact;
                if (target == Entity.Null || path.LaunchSequence != launch.LaunchSequence
                    || launch.Phase != EnemyLaunchPhase.Launched) return;

                if (!Enemies.HasComponent(target))
                {
                    float closingSpeed = -math.dot(path.IncomingVelocity, path.ContactNormal);
                    if (ImpactFeedbackRecording.IsObstacleContact(path.ContactNormal) && closingSpeed > 0f
                        && path.ContactImpulse > 0f && Feedbacks.TryGetComponent(source, out var worldFeedback))
                    {
                        // Share the solver's mailbox so a sweep and a collision event yield one accent.
                        ImpactFeedbackRecording.RecordWorldContact(ref worldFeedback, path.ContactPoint, path.ContactNormal,
                            closingSpeed, path.ContactImpulse, launch, Now);
                        Feedbacks[source] = worldFeedback;
                    }
                    return;
                }

                if (!Dashers.HasComponent(source) && MushroomBodyHits.TryGetBuffer(target, out var mushroomHistory)
                    && Launches.TryGetComponent(target, out var mushroom)
                    && mushroom.Phase is EnemyLaunchPhase.Active or EnemyLaunchPhase.Recovering
                    && (!Respawns.HasComponent(target) || !Respawns.IsComponentEnabled(target))
                    && LaunchContactResponse.Meaningful(path.ContactNormal, path.ContactImpulse,
                        math.min(Damage.Settings.MinimumPropagationImpulse, Damage.Settings.MinimumDamageImpulse)))
                {
                    if (Damage.Health[target].Current > 0f)
                        MushroomShooterAttackSystem.RecordStationaryBodyHitOnce(MushroomImpacts[target], mushroomHistory, source,
                            Transforms[target].Position, path.IncomingVelocity, launch, path.ContactImpulse);
                    Damage.TryQueue(source, target, launch, path.ContactImpulse);
                    return;
                }

                if (!Dashers.HasComponent(source)
                    && SporellaTuning.TryGetComponent(target, out var sporella) && sporella.FireInPlaceOnHit
                    && Launches.TryGetComponent(target, out var targetState)
                    && targetState.Phase is EnemyLaunchPhase.Active or EnemyLaunchPhase.Recovering
                    && (!Respawns.HasComponent(target) || !Respawns.IsComponentEnabled(target))
                    && LaunchContactResponse.Meaningful(path.ContactNormal, path.ContactImpulse,
                        math.min(Damage.Settings.MinimumPropagationImpulse, Damage.Settings.MinimumDamageImpulse)))
                {
                    if (Damage.Health[target].Current > 0f && launch.Owner == EnemyLaunchOwner.Player
                        && sporella.CanEmitOnLaunch(EnemyLaunchCause.EnemyCollision))
                    {
                        var burst = SporellaBursts[target];
                        SporellaImpactRecording.QueueInPlace(ref burst, SporellaHistory[target], source,
                            Lifetimes.TryGetComponent(source, out var life) ? life.Generation : 0,
                            launch, path.IncomingVelocity, math.min(64, launch.FeedbackChainDepth + 1), path.ContactImpulse);
                        SporellaBursts[target] = burst;
                    }
                    Damage.TryQueue(source, target, launch, path.ContactImpulse);
                    return;
                }

                if (Dashers.HasComponent(source) || math.abs(path.ContactNormal.y) > .7f
                    || !Tiers.TryGetComponent(target, out var tier) || tier.Value != EnemyCombatTier.Elite
                    || !EnemyCollisionDamage.CanDamage(tier.Value, launch.Owner)
                    || !Launches.TryGetComponent(target, out var targetLaunch)
                    || targetLaunch.Phase != EnemyLaunchPhase.Active && targetLaunch.Phase != EnemyLaunchPhase.Recovering
                    || Respawns.HasComponent(target) && Respawns.IsComponentEnabled(target))
                    return;

                if (!Damage.TryQueue(source, target, launch, path.ContactImpulse) || !Feedbacks.HasComponent(target)) return;
                var feedback = Feedbacks[target];
                var significance = launch;
                significance.FeedbackChainDepth = math.min(64, significance.FeedbackChainDepth + 1);
                ImpactFeedbackRecording.Record(ref feedback, CombatImpactKind.EnemyCollision,
                    path.ContactPoint, -path.ContactNormal, -math.dot(path.IncomingVelocity, path.ContactNormal),
                    path.ContactImpulse, significance, Now);
                Feedbacks[target] = feedback;
            }
        }

        private struct CollisionDamageQueue
        {
            public Entity Score;
            public BufferLookup<AchievementSignal> Signals;

            public void Unlock(CampaignAchievement award)
            {
                if (Score != Entity.Null && Signals.TryGetBuffer(Score, out var events))
                    events.Add(new AchievementSignal { Award = award });
            }

            public ComponentLookup<DamageRequest> Requests;
            public BufferLookup<CollisionDamageHistory> History;
            [ReadOnly] public ComponentLookup<Health> Health;
            [ReadOnly] public ComponentLookup<EnemyTier> Tiers;
            public EnemyLaunchSettings Settings;

            public bool TryQueue(Entity source, Entity target, in EnemyLaunchState launch, float impulse)
            {
                float damage = EnemyCollisionDamage.Calculate(launch.LaunchDamage, impulse, Settings);
                if (damage <= 0f || !Health.HasComponent(target) || !Requests.HasComponent(target)
                    || !History.HasBuffer(target)) return false;

                var history = History[target];
                uint bankCount = Tiers.TryGetComponent(target, out var tier) && tier.Value == EnemyCombatTier.Elite
                    ? launch.WallBankCount : 0;
                int index = 0;
                for (; index < history.Length; index++)
                {
                    var entry = history[index];
                    if (entry.Source != source || entry.SourceLaunchSequence != launch.LaunchSequence) continue;
                    if (entry.SourceWallBankCount == bankCount) return false;
                    break;
                }
                var hit = new CollisionDamageHistory
                {
                    Source = source,
                    SourceLaunchSequence = launch.LaunchSequence,
                    SourceWallBankCount = bankCount
                };
                bool repeated = index < history.Length;
                if (!repeated) history.Add(hit);
                else history[index] = hit;

                var request = Requests.IsComponentEnabled(target) ? Requests[target] : default;
                if (repeated && bankCount > 0 && launch.Owner == EnemyLaunchOwner.Player
                    && Health[target].Current > request.Amount)
                    Unlock(CampaignAchievement.DoubleTrouble);
                request.Add(damage, Health[target].Current, launch.OriginatingPunchSequence, playDefeatAnimation: true);
                Requests[target] = request;
                Requests.SetComponentEnabled(target, true);
                return true;
            }
        }
    }
}
