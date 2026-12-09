using CrowdPunch.Authoring;
using System;
using System.Linq;
using CrowdPunch.Components;
using CrowdPunch.Configuration;
using CrowdPunch.Mono.Player;
using CrowdPunch.Systems.AI;
using CrowdPunch.Systems.Combat;
using CrowdPunch.Systems.Groups;
using CrowdPunch.Systems.Movement;
using NUnit.Framework;
using Unity.Collections;
using Unity.Core;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;
using UnityEngine;
using UnityEditor;
using Object = UnityEngine.Object;

namespace CrowdPunch.Tests
{
    public sealed class AlienSpikeTests
    {
        private World world;
        private EntityManager em;
        private PhysicsWorld physics;
        private bool physicsCreated;
        private BlobAssetReference<Unity.Physics.Collider> collider;
        private PlayerEcsBridge bridge, previousBridge;
        private Entity player;
        private float playerDamage;

        [SetUp]
        public void SetUp()
        {
            world = new World("Alien Spike");
            world.SetTime(new TimeData(1, 1));
            em = world.EntityManager;
            collider = Unity.Physics.BoxCollider.Create(new BoxGeometry
            {
                Size = new float3(1, 2, 1), Orientation = quaternion.identity
            }, CollisionFilter.Default);
            player = em.CreateEntity(typeof(PlayerSnapshot));
            bridge = new GameObject("Alien Spike test player").AddComponent<PlayerEcsBridge>();
            bridge.PublishPlayerHealth(100, 100);
            PlayerBridgeRegistry.TryGetBridge(out previousBridge);
            PlayerBridgeRegistry.Register(bridge);
            playerDamage = 0;
            bridge.EnemyContactHitReceived += (damagePercent, protection, push) => playerDamage += damagePercent * bridge.MaxHealth;
        }

        [TearDown]
        public void TearDown()
        {
            world.Dispose();
            if (physicsCreated) physics.Dispose();
            physicsCreated = false;
            collider.Dispose();
            PlayerBridgeRegistry.Unregister(bridge);
            if (previousBridge != null) PlayerBridgeRegistry.Register(previousBridge);
            Object.DestroyImmediate(bridge.gameObject);
        }

        [Test]
        public void VolleyAndPunchSystemsSortInTheGameplayGroups()
        {
            var group = world.GetOrCreateSystemManaged<GamePrePhysicsGroup>();
            world.GetOrCreateSystemManaged<GamePostPhysicsGroup>();
            var systems = DefaultWorldInitialization.GetAllSystems(WorldSystemFilterFlags.Default)
                .Where(type => Attribute.GetCustomAttributes(type, typeof(UpdateInGroupAttribute), true)
                    .Cast<UpdateInGroupAttribute>().Any(group => group.GroupType == typeof(GamePrePhysicsGroup)
                        || group.GroupType == typeof(GamePostPhysicsGroup)))
                .ToArray();
            DefaultWorldInitialization.AddSystemsToRootLevelSystemGroups(world, systems);
            group.SortSystems();
            using var order = group.GetAllSystems();
            var volley = world.GetExistingSystem<AlienSpikeVolleySystem>();
            var navigation = world.GetExistingSystem<EnemyNavigationSystem>();
            var movement = world.GetExistingSystem<EnemyMovementSystem>();
            var punch = world.GetExistingSystem<PunchDetectionSystem>();
            Assert.That(order.IndexOf(volley), Is.GreaterThanOrEqualTo(0));
            Assert.That(order.IndexOf(volley), Is.LessThan(order.IndexOf(navigation)));
            Assert.That(order.IndexOf(navigation), Is.LessThan(order.IndexOf(movement)));
            Assert.That(order.IndexOf(movement), Is.LessThan(order.IndexOf(punch)));
        }

        [Test]
        public void CommittedVolleyFiresOutOfRangeAndLaunchRestartsCooldown()
        {
            var t = new AlienSpikeTuning { Cooldown = 3, TelegraphSeconds = 1 };
            var volley = new AlienSpikeVolley();
            Assert.That(AlienSpikeVolleySystem.Advance(ref volley, t, EnemyLaunchPhase.Active, false, 1), Is.False);
            Assert.That(AlienSpikeVolleySystem.Advance(ref volley, t, EnemyLaunchPhase.Active, true, 1), Is.True);
            Assert.That(volley.Phase, Is.EqualTo(AlienSpikeVolleyPhase.Telegraph));
            AlienSpikeVolleySystem.Advance(ref volley, t, EnemyLaunchPhase.Active, false, 1);
            Assert.That(volley.Phase, Is.EqualTo(AlienSpikeVolleyPhase.Release));
            AlienSpikeVolleySystem.Advance(ref volley, t, EnemyLaunchPhase.Launched, true, 1);
            AlienSpikeVolleySystem.Advance(ref volley, t, EnemyLaunchPhase.Recovering, true, 2);
            Assert.That(volley.Phase, Is.EqualTo(AlienSpikeVolleyPhase.Moving));
            Assert.That(volley.Remaining, Is.EqualTo(3));
            Assert.That(AlienSpikeVolleySystem.Advance(ref volley, t, EnemyLaunchPhase.Active, true, 2), Is.False);
        }

        [TestCase(AlienSpikeVolleyMode.TimerWhileMoving, 5f, true)]
        [TestCase(AlienSpikeVolleyMode.MidRangePositioning, 5f, false)]
        [TestCase(AlienSpikeVolleyMode.MidRangePositioning, 7f, true)]
        [TestCase(AlienSpikeVolleyMode.TimerWhileMoving, 12f, false)]
        public void VolleyModeControlsPositioningBeforeCommit(AlienSpikeVolleyMode mode, float distance, bool commits)
        {
            var spike = em.CreateEntity(typeof(AlienSpikeTuning), typeof(EnemyLaunchState),
                typeof(LocalTransform), typeof(NavigationAgent), typeof(EnemyMovementSettings), typeof(AlienSpikeVolley),
                typeof(DesiredMovement), typeof(NavigationIntent));
            em.SetComponentData(spike, new AlienSpikeTuning
            {
                VolleyMode = mode, Cooldown = 3, TelegraphSeconds = 1, EngagementRadius = 11, PreferredDistance = 7
            });
            em.SetComponentData(spike, new EnemyMovementSettings { MoveSpeed = 3f });
            em.SetComponentData(spike, LocalTransform.Identity);
            em.SetComponentData(player, new PlayerSnapshot { IsAvailable = true, Position = new float3(distance, 0, 0) });
            world.GetOrCreateSystem<AlienSpikeVolleySystem>().Update(world.Unmanaged);
            var state = em.GetComponentData<AlienSpikeVolley>(spike);
            Assert.That(state.Phase == AlienSpikeVolleyPhase.Telegraph, Is.EqualTo(commits));
            Assert.That(em.GetComponentData<DesiredMovement>(spike).Speed, Is.EqualTo(commits ? 0 : 3));
            if (!commits && mode == AlienSpikeVolleyMode.MidRangePositioning)
                Assert.That(em.GetComponentData<NavigationIntent>(spike).Destination.x, Is.LessThan(0));
        }

        [TestCase(AlienSpikeVolleyMode.TimerWhileMoving, true)]
        [TestCase(AlienSpikeVolleyMode.MidRangePositioning, true)]
        [TestCase(AlienSpikeVolleyMode.TimerWhileMoving, false)]
        public void Spike001_SolidCoverMakesSpikeRepositionBeforeTelegraph(AlienSpikeVolleyMode mode, bool solidCover)
        {
            var spike = em.CreateEntity(typeof(AlienSpikeTuning), typeof(EnemyLaunchState), typeof(LocalTransform),
                typeof(NavigationAgent), typeof(EnemyMovementSettings), typeof(AlienSpikeVolley), typeof(DesiredMovement),
                typeof(NavigationIntent));
            em.SetComponentData(spike, new AlienSpikeTuning
            {
                VolleyMode = mode, EngagementRadius = 11, PreferredDistance = 7, TelegraphSeconds = 1,
                Shot = new AlienSpikeShotTuning { Radius = .2f }
            });
            em.SetComponentData(spike, new NavigationAgent { Radius = .5f });
            em.SetComponentData(spike, new EnemyMovementSettings { MoveSpeed = 3f });
            em.SetComponentData(spike, LocalTransform.FromPosition(new float3(0, .9f, 0)));
            em.SetComponentData(player, new PlayerSnapshot { IsAvailable = true, Position = new float3(7, 1, 0) });
            var obstruction = solidCover ? em.CreateEntity() : Enemy();
            BuildPhysics(new[] { obstruction }, new[] { 3f });
            var system = world.GetOrCreateSystem<AlienSpikeVolleySystem>();

            system.Update(world.Unmanaged);

            if (solidCover)
            {
                Assert.That(em.GetComponentData<AlienSpikeVolley>(spike).Phase, Is.EqualTo(AlienSpikeVolleyPhase.Moving));
                var goal = em.GetComponentData<NavigationIntent>(spike);
                Assert.That(goal.Mode, Is.EqualTo(NavigationMode.Travel));
                Assert.That(math.abs(goal.Destination.z), Is.GreaterThan(.5f));
                Assert.That(em.GetComponentData<DesiredMovement>(spike).Speed, Is.EqualTo(3));

                world.SetTime(new TimeData(1.02, .02f));
                em.SetComponentData(spike, LocalTransform.FromPosition(new float3(0, .9f, .35f)));
                system.Update(world.Unmanaged);
                Assert.That(em.GetComponentData<NavigationIntent>(spike).Destination, Is.EqualTo(goal.Destination));

                em.SetComponentData(spike, LocalTransform.FromPosition(goal.Destination));
                system.Update(world.Unmanaged);
            }

            Assert.That(em.GetComponentData<AlienSpikeVolley>(spike).Phase, Is.EqualTo(AlienSpikeVolleyPhase.Telegraph));
            Assert.That(em.GetComponentData<DesiredMovement>(spike).Speed, Is.Zero);
        }

        [Test]
        public void PunchOnTheReleaseStepCancelsNormalVolley()
        {
            var audioEntity = em.CreateSingletonBuffer<EnemyAttackAudioEvent>();
            var spike = em.CreateEntity(typeof(AlienSpikeTuning), typeof(AlienSpikeVolley),
                typeof(EnemyLaunchState), typeof(LocalTransform));
            em.SetComponentData(spike, LocalTransform.Identity);
            em.SetComponentData(spike, new AlienSpikeTuning { Cooldown = 3 });
            em.SetComponentData(spike, new AlienSpikeVolley { Phase = AlienSpikeVolleyPhase.Release });
            em.SetComponentData(spike, new EnemyLaunchState { Phase = EnemyLaunchPhase.Launched });
            em.AddBuffer<AlienSpikeSocket>(spike).Add(new AlienSpikeSocket
            {
                ReleaseTip = new float3(.4f, .5f, 0), ReleaseDirection = new float2(1, 0)
            });
            em.AddBuffer<AlienSpikeBurst>(spike);

            world.GetOrCreateSystem<AlienSpikeEmissionSystem>().Update(world.Unmanaged);

            using var shots = em.CreateEntityQuery(typeof(AlienSpikeProjectile));
            Assert.That(shots.IsEmpty, Is.True);
            Assert.That(em.GetBuffer<EnemyAttackAudioEvent>(audioEntity).IsEmpty, Is.True);
            var volley = em.GetComponentData<AlienSpikeVolley>(spike);
            Assert.That(volley.Phase, Is.EqualTo(AlienSpikeVolleyPhase.Moving));
            Assert.That(volley.Remaining, Is.EqualTo(3));
        }

        [TestCase(EnemyLaunchOwner.Player, 20f, 1)]
        [TestCase(EnemyLaunchOwner.Player, 5f, 1)]
        [TestCase(EnemyLaunchOwner.Enemy, 5f, 0)]
        public void Spike002_AcceptedDasherSweepEmitsInSameStep(EnemyLaunchOwner owner, float spikeHealth, int expectedBursts)
        {
            const uint punchSequence = 56;
            const float impactDamage = 10f;
            var spike = Enemy(spikeHealth);
            var pose = LocalTransform.FromPosition(new float3(2f, 1f, 3f));
            em.AddComponentData(spike, pose);
            em.AddComponentData(spike, new EnemyContactDamageSettings { ContactRadius = .5f });
            em.AddComponent<KnockbackResponse>(spike);
            em.AddComponent<AlienSpikeVolley>(spike);
            em.AddComponentData(spike, new AlienSpikeTuning
            {
                Shot = new AlienSpikeShotTuning { Radius = .13f, Speed = 9f, Lifetime = 2f }
            });
            em.AddBuffer<AlienSpikeSocket>(spike).Add(new AlienSpikeSocket
            {
                IdleTip = new float3(.4f, 0f, 0f), IdleDirection = new float2(1f, 0f)
            });
            em.AddBuffer<AlienSpikeBurst>(spike);
            em.AddBuffer<AlienSpikeBurstHistory>(spike);

            var dasher = Enemy();
            em.AddComponentData(dasher, LocalTransform.FromPosition(new float3(2f, 1f, 6f)));
            em.AddComponentData(dasher, new EnemyContactDamageSettings { ContactRadius = .5f });
            em.AddComponentData(dasher, new EnemyLifetime { Generation = 3 });
            em.AddComponentData(dasher, new DasherSettings { LaunchedEnemyDamage = impactDamage });
            em.AddComponentData(dasher, new DasherState
            {
                Phase = DasherPhase.Dashing, NormalizedLaunchSequence = 8,
                PreviousPosition = new float3(2f, 1f, 0f), PreservedLaunchedVelocity = new float3(0f, 0f, 20f)
            });
            em.AddBuffer<DasherHitHistory>(dasher);
            em.SetComponentData(dasher, new EnemyLaunchState
            {
                Phase = EnemyLaunchPhase.Launched, Owner = owner, LaunchSequence = 8,
                OriginatingPunchSequence = owner == EnemyLaunchOwner.Player ? punchSequence : 0,
                FeedbackChainDepth = 2
            });

            var postPhysics = world.GetOrCreateSystemManaged<GamePostPhysicsGroup>();
            postPhysics.AddSystemToUpdateList(world.GetOrCreateSystem<AlienSpikeEmissionSystem>());
            postPhysics.AddSystemToUpdateList(world.GetOrCreateSystem<DasherEnemyImpactSystem>());
            postPhysics.SortSystems();
            postPhysics.Update();

            Assert.That(em.GetComponentData<EnemyLaunchState>(spike).Phase, Is.EqualTo(EnemyLaunchPhase.Launched));
            Assert.That(em.IsComponentEnabled<DamageRequest>(spike), Is.True);
            var damage = em.GetComponentData<DamageRequest>(spike);
            Assert.That(damage.Amount, Is.EqualTo(impactDamage));
            if (owner == EnemyLaunchOwner.Player && spikeHealth <= impactDamage)
                Assert.That(damage.DefeatPunchSequence, Is.EqualTo(punchSequence));

            using var shots = em.CreateEntityQuery(typeof(AlienSpikeProjectile));
            Assert.That(shots.CalculateEntityCount(), Is.EqualTo(expectedBursts));
            Assert.That(em.GetBuffer<AlienSpikeBurstHistory>(spike).Length, Is.EqualTo(expectedBursts));
            if (expectedBursts == 0) return;

            var shot = shots.GetSingleton<AlienSpikeProjectile>();
            Assert.That(shot.Emitter, Is.EqualTo(spike));
            Assert.That(shot.Source, Is.EqualTo(dasher));
            Assert.That(shot.SourceLifetime, Is.EqualTo(3u));
            Assert.That(shot.LaunchSequence, Is.EqualTo(8u));
            Assert.That(shot.PunchSequence, Is.EqualTo(punchSequence));
            Assert.That(shot.ChainDepth, Is.EqualTo(3));
            Assert.That(shot.PlayerOwned, Is.EqualTo(1));

            var recovered = em.GetComponentData<EnemyLaunchState>(spike);
            recovered.Phase = EnemyLaunchPhase.Recovering;
            em.SetComponentData(spike, recovered);
            postPhysics.Update();
            Assert.That(shots.CalculateEntityCount(), Is.EqualTo(1));
            Assert.That(em.GetComponentData<DamageRequest>(spike).Amount, Is.EqualTo(impactDamage));
        }

        [Test]
        public void QueuedImpactEmitsFromItsRecordedPoseEvenAfterLethalImpact()
        {
            var audioEntity = em.CreateSingletonBuffer<EnemyAttackAudioEvent>();
            var spike = em.CreateEntity(typeof(AlienSpikeTuning), typeof(AlienSpikeVolley),
                typeof(EnemyLaunchState), typeof(LocalTransform));
            em.SetComponentData(spike, LocalTransform.FromPosition(new float3(10, 1, 10)));
            var streamedSection = em.CreateEntity();
            em.AddSharedComponent(spike, new SceneTag { SceneEntity = streamedSection });
            em.SetComponentData(spike, new EnemyLaunchState { Phase = EnemyLaunchPhase.Defeated });
            em.SetComponentData(spike, new AlienSpikeTuning
            {
                Shot = new AlienSpikeShotTuning { Radius = .13f, Speed = 9, Lifetime = 2 }
            });
            em.AddComponent<ArenaGroundPlane>(em.CreateEntity());
            em.AddBuffer<AlienSpikeSocket>(spike).Add(new AlienSpikeSocket
            {
                IdleTip = new float3(.4f, 3f, 0), IdleDirection = new float2(1, 0)
            });
            em.AddBuffer<AlienSpikeBurst>(spike).Add(new AlienSpikeBurst
            {
                Pose = LocalTransform.FromPosition(new float3(2, 1, 3)), PunchSequence = 56, LaunchSequence = 8
            });

            var emission = world.GetOrCreateSystem<AlienSpikeEmissionSystem>();
            emission.Update(world.Unmanaged);
            emission.Update(world.Unmanaged);
            using var projectiles = em.CreateEntityQuery(typeof(AlienSpikeProjectile));
            var shot = projectiles.GetSingleton<AlienSpikeProjectile>();
            Assert.That(em.GetSharedComponent<SceneTag>(projectiles.GetSingletonEntity()).SceneEntity,
                Is.EqualTo(streamedSection), "An in-flight spike must unload with its baked gradient.");
            Assert.That(shot.PunchSequence, Is.EqualTo(56));
            Assert.That(shot.LaunchSequence, Is.EqualTo(8));
            Assert.That(shot.PlayerOwned, Is.EqualTo(1));
            Assert.That(shot.Velocity, Is.EqualTo(new float3(9, 0, 0)));
            var position = em.GetComponentData<LocalTransform>(projectiles.GetSingletonEntity()).Position;
            Assert.That(position, Is.EqualTo(new float3(2.4f, 1.45f, 3)));
            var audio = em.GetBuffer<EnemyAttackAudioEvent>(audioEntity);
            Assert.That(audio.Length, Is.EqualTo(1));
            Assert.That(audio[0].Kind, Is.EqualTo(EnemyAttackAudioKind.AlienSpikeBurst));
            Assert.That(audio[0].Position, Is.EqualTo(new float3(2, 1, 3)));
        }

        [TestCase(AlienSpikeAuthoring.SpawnMotion, TestName = "SpawnEmergesOnceAndStaysAboveTheFloor")]
        [TestCase(EnemyAnimationSamples.ImpactMotion, TestName = "DefeatIsGroundedFromTheFirstFrame")]
        public void SampledPoseGrounding(int motion)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/CrowdPunch/Prefabs/EnemyAlienSpike.prefab");
            var instance = Object.Instantiate(prefab);
            try
            {
                var animation = instance.GetComponentInChildren<EnemyAnimationAuthoring>();
                var skin = animation.GetComponent<SkinnedMeshRenderer>();
                var visual = skin.GetComponentInParent<Animator>().transform;
                var capsule = instance.GetComponent<UnityEngine.CapsuleCollider>();
                float floor = capsule.center.y - capsule.height * .5f;
                var vertices = skin.sharedMesh.vertices;
                var weights = skin.sharedMesh.boneWeights;
                using var reader = new System.IO.BinaryReader(new System.IO.MemoryStream(animation.Samples.bytes));
                reader.ReadInt32();
                reader.ReadString();
                int bones = reader.ReadInt32();
                int frames = reader.ReadInt32();
                for (int i = 0; i < bones; i++) reader.ReadString();
                reader.BaseStream.Position += sizeof(float) * (EnemyAnimationSamples.MotionCount + motion * frames * bones * 12);

                var pose = new Matrix4x4[bones];
                bool emerged = false;
                for (int frame = 0; frame < frames; frame++)
                {
                    for (int bone = 0; bone < bones; bone++)
                    {
                        var matrix = Matrix4x4.identity;
                        for (int column = 0; column < 4; column++)
                        for (int row = 0; row < 3; row++)
                            matrix[row, column] = reader.ReadSingle();
                        pose[bone] = instance.transform.worldToLocalMatrix * visual.localToWorldMatrix * matrix;
                    }
                    float lowest = float.PositiveInfinity;
                    for (int i = 0; i < vertices.Length; i++)
                    {
                        var w = weights[i];
                        var v = vertices[i];
                        float y = pose[w.boneIndex0].MultiplyPoint3x4(v).y * w.weight0
                            + pose[w.boneIndex1].MultiplyPoint3x4(v).y * w.weight1
                            + pose[w.boneIndex2].MultiplyPoint3x4(v).y * w.weight2
                            + pose[w.boneIndex3].MultiplyPoint3x4(v).y * w.weight3;
                        lowest = Mathf.Min(lowest, y);
                    }
                    if (motion == EnemyAnimationSamples.ImpactMotion)
                    {
                        Assert.That(lowest - floor, Is.InRange(0f, .025f), $"Defeat frame {frame}");
                    }
                    else
                    {
                        if (frame == 0) Assert.That(lowest, Is.LessThan(floor));
                        emerged |= lowest >= floor;
                        if (emerged) Assert.That(lowest, Is.GreaterThanOrEqualTo(floor), $"Spawn frame {frame}");
                    }
                }
                if (motion == AlienSpikeAuthoring.SpawnMotion) Assert.That(emerged, Is.True);
            }
            finally { Object.DestroyImmediate(instance); }
        }

        [Test]
        public void PrefabSocketsMatchTheAuthoredReleasePose()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/CrowdPunch/Prefabs/EnemyAlienSpike.prefab");
            var instance = Object.Instantiate(prefab);
            try
            {
                var authoring = instance.GetComponent<AlienSpikeAuthoring>();
                var skin = instance.GetComponentInChildren<SkinnedMeshRenderer>();
                var animator = instance.GetComponentInChildren<Animator>();
                authoring.projectileAttack.SampleAnimation(animator.gameObject,
                    authoring.projectileAttack.length * AlienSpikeAuthoring.ReleasePhase);
                var weights = skin.sharedMesh.boneWeights;
                var vertices = skin.sharedMesh.vertices;
                var bindposes = skin.sharedMesh.bindposes;
                Assert.That(authoring.sockets.Length, Is.EqualTo(12));
                for (int socket = 0; socket < authoring.sockets.Length; socket++)
                {
                    int apex = 331 + socket * 9;
                    var weight = weights[apex];
                    var vertex = vertices[apex];
                    Vector3 Bone(int bone) => skin.bones[bone].TransformPoint(bindposes[bone].MultiplyPoint3x4(vertex));
                    Vector3 worldTip = Bone(weight.boneIndex0) * weight.weight0 + Bone(weight.boneIndex1) * weight.weight1
                        + Bone(weight.boneIndex2) * weight.weight2 + Bone(weight.boneIndex3) * weight.weight3;
                    var localTip = instance.transform.InverseTransformPoint(worldTip);
                    Assert.That(Vector3.Distance(authoring.sockets[socket].releaseTip, localTip), Is.LessThan(.006f));
                }
            }
            finally { Object.DestroyImmediate(instance); }
        }

        [Test]
        public void BodyContactsDeduplicateAcrossPropagatedPunchAndAcceptANewPunch()
        {
            var origin = new AlienSpikeBurst { Source = em.CreateEntity(), LaunchSequence = 3, PunchSequence = 7 };
            var propagated = new AlienSpikeBurst { Source = em.CreateEntity(), LaunchSequence = 6, PunchSequence = 7 };
            var history = em.AddBuffer<AlienSpikeBurstHistory>(em.CreateEntity());
            Assert.That(AlienSpikeBurstRecording.TryRecord(history, origin), Is.True);
            Assert.That(AlienSpikeBurstRecording.TryRecord(history, origin), Is.False);
            Assert.That(AlienSpikeBurstRecording.TryRecord(history, propagated), Is.False);
            origin.PunchSequence++;
            origin.LaunchSequence++;
            Assert.That(AlienSpikeBurstRecording.TryRecord(history, origin), Is.True);
            Assert.That(AlienSpikeBurstRecording.TryRecord(history, propagated), Is.False);
        }

        [TestCase(false, false, false, 0, 8, 2.5f)]
        [TestCase(false, true, false, 0, 0, 1.5f)]
        [TestCase(true, false, false, 15, 0, 3.5f)]
        [TestCase(true, false, true, 0, 15, 2.5f)]
        [TestCase(true, true, true, 0, 0, 1.5f)]
        public void Combat019_SweptSpikeContactResolvesNearestEligibleTargetOrCover(bool owned, bool cover,
            bool damagePlayer, float expectedEnemyDamage, float expectedPlayerDamage, float impactX)
        {
            var enemy = Enemy();
            var wall = em.CreateEntity();
            if (cover) BuildPhysics(new[] { enemy, wall }, new[] { 4f, 2f });
            else BuildPhysics(new[] { enemy }, new[] { 4f });
            em.SetComponentData(player, new PlayerSnapshot { IsAvailable = true, Radius = .5f, Position = new float3(3, 1, 0),
                PlayerOwnedAttacksDamagePlayer = damagePlayer });
            int bursts = 0;
            bridge.ProjectileBurstReceived += (kind, point, normal, _, owner) =>
            {
                bursts++;
                Assert.That(kind, Is.EqualTo(ProjectileVisualKind.AlienSpike));
                Assert.That(owner, Is.EqualTo(owned ? EnemyLaunchOwner.Player : EnemyLaunchOwner.Enemy));
                Assert.That(point.x, Is.EqualTo(impactX).Within(.03f));
                Assert.That(normal.x, Is.LessThan(-.9f));
            };
            var projectile = Fire(owned);
            Tick();
            Assert.That(em.Exists(projectile), Is.False);
            Assert.That(bursts, Is.EqualTo(1), "SPIKE-003: one burst at the first solid or eligible contact.");
            Assert.That(em.GetComponentData<Health>(enemy).Current, Is.EqualTo(20 - expectedEnemyDamage));
            Assert.That(playerDamage, Is.EqualTo(expectedPlayerDamage).Within(.0001f));
            Assert.That(em.GetComponentData<PhysicsVelocity>(enemy).Linear, Is.EqualTo(new float3(1, 0, 0)));
        }

        [Test]
        public void DamageAfterLethalQueuedBodyImpactPreservesEarlierChainCredit()
        {
            var enemy = Enemy();
            em.SetComponentData(enemy, new DamageRequest { Amount = 20, DefeatPunchSequence = 99 });
            em.SetComponentEnabled<DamageRequest>(enemy, true);
            BuildPhysics(new[] { enemy }, new[] { 3f });
            Fire(true);
            Tick();
            Assert.That(em.GetComponentData<EnemyDamageState>(enemy).DefeatPunchSequence, Is.EqualTo(99));
        }

        [Test]
        public void Spike003_IntactArmorConsumesShotAndShieldsEnemyBehindIt()
        {
            var armored = Enemy();
            em.AddComponentData(armored, new EnemyArmor { Stages = 2 });
            var behindArmor = Enemy();
            BuildPhysics(new[] { armored, behindArmor }, new[] { 3f, 5f });
            var projectile = Fire(true);
            Tick();
            Assert.That(em.Exists(projectile), Is.False);
            Assert.That(em.GetComponentData<EnemyArmor>(armored).Stages, Is.EqualTo(2));
            Assert.That(em.GetComponentData<Health>(armored).Current, Is.EqualTo(20));
            Assert.That(em.GetComponentData<Health>(behindArmor).Current, Is.EqualTo(20));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Spike004_PunchLeavesVolleyAndImpactSpikesInFlight(bool owned)
        {
            var entity = Fire(owned);
            BuildPhysics(Array.Empty<Entity>(), Array.Empty<float>());
            em.AddComponentData(player, new PunchRequest
            {
                Origin = new float3(0, 1, -1), Direction = math.forward(), Range = 3f, Radius = 1f, Sequence = 41
            });
            em.SetComponentEnabled<PunchRequest>(player, true);

            var before = em.GetComponentData<AlienSpikeProjectile>(entity);
            world.GetOrCreateSystem<PunchDetectionSystem>().Update(world.Unmanaged);

            var request = em.GetComponentData<PunchRequest>(player);
            Assert.That(request.IsResolved, Is.True);
            Assert.That(request.HitEnemy, Is.False);
            Assert.That(request.RedirectedProjectile, Is.False);
            Assert.That(em.GetComponentData<AlienSpikeProjectile>(entity), Is.EqualTo(before));
        }

        [TestCase(AlienSpikeExploderMode.DetonateOnHit, 20, true, 20)]
        [TestCase(AlienSpikeExploderMode.OrdinaryDamageOnly, 20, false, 5)]
        [TestCase(AlienSpikeExploderMode.OrdinaryDamageOnly, 5, true, 0)]
        public void ExploderModesBothConsumeShot(AlienSpikeExploderMode mode, float health, bool detonate, float expectedHealth)
        {
            var exploder = Enemy(health);
            em.AddComponent<ExplosiveEnemyState>(exploder);
            em.AddComponent<ExplosiveDetonationRequest>(exploder);
            em.SetComponentEnabled<ExplosiveDetonationRequest>(exploder, false);
            BuildPhysics(new[] { exploder }, new[] { 3f });
            var projectile = Fire(true);
            var shot = em.GetComponentData<AlienSpikeProjectile>(projectile);
            shot.Tuning.ExploderMode = mode;
            em.SetComponentData(projectile, shot);
            Tick();
            Assert.That(em.Exists(projectile), Is.False);
            Assert.That(em.GetComponentData<Health>(exploder).Current, Is.EqualTo(expectedHealth));
            Assert.That(em.IsComponentEnabled<ExplosiveDetonationRequest>(exploder), Is.EqualTo(detonate));
            if (detonate)
            {
                var trigger = em.GetComponentData<ExplosiveDetonationRequest>(exploder).Trigger;
                Assert.That(trigger.Owner, Is.EqualTo(EnemyLaunchOwner.Player));
                Assert.That(trigger.PunchSequence, Is.EqualTo(22));
            }
        }

        private Entity Enemy(float health = 20)
        {
            var entity = em.CreateEntity(typeof(Enemy), typeof(EnemyTier), typeof(Health), typeof(EnemyLaunchState),
                typeof(EnemyDamageState), typeof(DamageRequest), typeof(DeathRequest), typeof(EnemyHealthBarVisibility),
                typeof(PhysicsVelocity), typeof(RespawnRequest));
            em.SetComponentData(entity, new Health { Current = health, Max = health });
            em.SetComponentData(entity, new PhysicsVelocity { Linear = new float3(1, 0, 0) });
            em.SetComponentEnabled<RespawnRequest>(entity, false);
            em.SetComponentEnabled<DamageRequest>(entity, false);
            em.SetComponentEnabled<DeathRequest>(entity, false);
            return entity;
        }

        private void BuildPhysics(Entity[] entities, float[] positions)
        {
            physics = new PhysicsWorld(entities.Length, 0, 0);
            physicsCreated = true;
            var bodies = physics.Bodies;
            for (int i = 0; i < entities.Length; i++)
                bodies[i] = new RigidBody { Collider = collider, Entity = entities[i], Scale = 1,
                    WorldFromBody = new RigidTransform(quaternion.identity, new float3(positions[i], 1, 0)) };
            physics.CollisionWorld.BuildBroadphase(ref physics, 1, float3.zero, true);
            em.SetComponentData(em.CreateEntity(typeof(PhysicsWorldSingleton)), new PhysicsWorldSingleton { PhysicsWorld = physics });
        }

        private Entity Fire(bool owned)
        {
            var shot = em.CreateEntity(typeof(LocalTransform), typeof(AlienSpikeProjectile));
            em.SetComponentData(shot, LocalTransform.FromPosition(new float3(0, 1, 0)));
            em.SetComponentData(shot, new AlienSpikeProjectile
            {
                Tuning = new AlienSpikeShotTuning { Radius = .13f, Speed = 12, Lifetime = 2, NormalDamage = 8, BurstDamage = 15 },
                Velocity = new float3(12, 0, 0), Remaining = 2, PunchSequence = 22, ChainDepth = 2,
                PlayerOwned = (byte)(owned ? 1 : 0)
            });
            return shot;
        }

        [TestCase(EnemyWaveActivationMode.DurationElapsed, true, false, true)]
        [TestCase(EnemyWaveActivationMode.AllCurrentAndPreviousEnemiesDefeated, true, false, false)]
        [TestCase(EnemyWaveActivationMode.DurationElapsed, false, false, false)]
        [TestCase(EnemyWaveActivationMode.DurationElapsed, true, true, false)]
        public void Loop011_ExistingShotSurvivesTimedOverlapButNotAnEncounterBoundary(
            EnemyWaveActivationMode transition, bool sameRun, bool complete, bool survives)
        {
            BuildPhysics(Array.Empty<Entity>(), Array.Empty<float>());
            var owner = em.CreateEntity(typeof(EnemyWaveSequence));
            var definitions = em.AddBuffer<EnemyWaveDefinition>(owner);
            definitions.Add(new EnemyWaveDefinition { ActivationMode = (byte)transition });
            definitions.Add(default);
            em.SetComponentData(owner, new EnemyWaveSequence
            {
                CurrentWaveIndex = 1, RunGeneration = 2,
                Phase = complete ? EnemyWaveRuntimePhase.Complete : EnemyWaveRuntimePhase.Spawning
            });
            var shot = Fire(true);
            var data = em.GetComponentData<AlienSpikeProjectile>(shot);
            data.Wave = new EnemyWaveOwnership { Sequence = owner, RunGeneration = sameRun ? 2u : 1u };
            em.SetComponentData(shot, data);

            Tick();

            Assert.That(em.Exists(shot), Is.EqualTo(survives));
            if (survives)
                Assert.That(em.GetComponentData<LocalTransform>(shot).Position.x, Is.EqualTo(12f).Within(.001f));
        }

        [Test]
        public void Barricade008_VolleyAndPursuitStartOnlyWhenPlayerIsInSpawnRoom()
        {
            var room = em.CreateEntity(typeof(BarricadeRoom));
            em.SetComponentData(room, new BarricadeRoom { Minimum = new float2(-5), Maximum = new float2(5), Activated = 1 });
            var spike = em.CreateEntity(typeof(AlienSpikeTuning), typeof(AlienSpikeVolley), typeof(EnemyLaunchState),
                typeof(LocalTransform), typeof(NavigationAgent), typeof(EnemyMovementSettings),
                typeof(DesiredMovement), typeof(NavigationIntent), typeof(EnemyWaveOwnership));
            em.SetComponentData(spike, new EnemyWaveOwnership { Sequence = room });
            em.SetComponentData(spike, new AlienSpikeTuning { EngagementRadius = 12, TelegraphSeconds = 1 });
            em.SetComponentData(spike, LocalTransform.Identity);
            var home = NavigationIntent.Travel(new float3(-2, 0, 0), 2, .2f, float3.zero);
            em.SetComponentData(spike, home);
            var system = world.GetOrCreateSystem<AlienSpikeVolleySystem>();

            em.SetComponentData(player, new PlayerSnapshot { IsAvailable = true, Position = new float3(6, 0, 0) });
            system.Update(world.Unmanaged);
            Assert.That(em.GetComponentData<AlienSpikeVolley>(spike).Phase, Is.EqualTo(AlienSpikeVolleyPhase.Moving));
            Assert.That(em.GetComponentData<NavigationIntent>(spike).Destination, Is.EqualTo(home.Destination));

            em.SetComponentData(player, new PlayerSnapshot { IsAvailable = true, Position = new float3(4, 0, 0) });
            system.Update(world.Unmanaged);
            Assert.That(em.GetComponentData<AlienSpikeVolley>(spike).Phase, Is.EqualTo(AlienSpikeVolleyPhase.Telegraph));
        }

        private void Tick() => world.GetOrCreateSystem<AlienSpikeProjectileSystem>().Update(world.Unmanaged);
    }
}

