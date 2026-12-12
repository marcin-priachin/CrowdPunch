using System;
using System.IO;
using System.Linq;
using CrowdPunch.Authoring;
using CrowdPunch.Components;
using CrowdPunch.Configuration;
using CrowdPunch.Mono.Levels;
using CrowdPunch.Mono.Player;
using CrowdPunch.Systems.AI;
using CrowdPunch.Systems.Combat;
using CrowdPunch.Systems.Groups;
using CrowdPunch.Systems.InputBridge;
using CrowdPunch.Systems.Lifetime;
using CrowdPunch.Systems.Physics;
using CrowdPunch.Systems.Presentation;
using NUnit.Framework;
using Unity.Core;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CrowdPunch.Tests
{
    public sealed class FinaleTests
    {
        private World world;
        private EntityManager em;
        private Entity boss,source,anchor;
        [SetUp] public void Setup()
        {
            world=new World("Finale rules"); em=world.EntityManager;
            boss=em.CreateEntity(typeof(FinaleBoss),typeof(FinaleTuning),typeof(LocalTransform));
            em.SetComponentData(boss,new FinaleBoss {Health=100,Stage=1});
            em.SetComponentData(boss,new FinaleTuning {Health=100,FallSeconds=2,GroundHeight=3,ReboundSafetyDegrees=35});
            em.SetComponentData(boss,LocalTransform.Identity); em.AddBuffer<FinaleHit>(boss);
            source=em.CreateEntity(typeof(EnemyLaunchState)); Launch(EnemyLaunchOwner.Player);
            anchor=Anchor();
        }
        [TearDown] public void Cleanup() => world.Dispose();
        private Entity Anchor()
        {
            var e=em.CreateEntity(typeof(Barricade),typeof(FinaleAnchor),typeof(PhysicsCollider),typeof(LocalTransform));
            em.SetComponentData(e,new Barricade {HitsRemaining=2,RequiredHits=2,CompleteOnDestruction=1});
            em.SetComponentData(e,new FinaleAnchor {Boss=boss,Landing=new float3(15,3,18)});
            em.SetComponentData(e,LocalTransform.Identity); em.AddBuffer<BarricadeHitHistory>(e); em.AddBuffer<BarricadeRebound>(e); return e;
        }
        private void Launch(EnemyLaunchOwner owner,uint sequence=1) => em.SetComponentData(source,new EnemyLaunchState {Owner=owner,Phase=EnemyLaunchPhase.Launched,LaunchSequence=sequence});
        private void Phase(FinalePhase phase) {var b=em.GetComponentData<FinaleBoss>(boss);b.Phase=phase;em.SetComponentData(boss,b);}

        [Test]
        public void Finale003_FlightDoesNotReverseOnSingleTickAndSweepUsesCommittedLane()
        {
            const float dt = .02f;
            em.AddComponent<Barricade>(boss);
            em.AddComponent<PhysicsCollider>(boss);
            em.SetComponentData(boss, LocalTransform.FromPosition(new float3(0, 6, 0)));
            em.SetComponentData(boss, new FinaleTuning { Health = 100, FlightHeight = 6, FlightSpeed = 9,
                FlightOffset = 22, TurnSpeed = 1, SweepLength = 26 });
            em.SetComponentData(boss, new FinaleBoss { Health = 100, AttackRemaining = 10 });
            var player = em.CreateEntity(typeof(PlayerSnapshot));
            var snapshot = new PlayerSnapshot { IsAvailable = true, Position = new float3(0, 0, -2), Forward = math.forward() };
            em.SetComponentData(player, snapshot);
            var cycle = world.GetOrCreateSystem<FinaleCycleSystem>();
            for (int tick = 1; tick <= 20; tick++)
            {
                world.SetTime(new TimeData(tick * dt, dt));
                cycle.Update(world.Unmanaged);
            }

            float previousZ = em.GetComponentData<LocalTransform>(boss).Position.z;
            snapshot.Forward = -snapshot.Forward;
            em.SetComponentData(player, snapshot);
            cycle.Update(world.Unmanaged);
            Assert.That(em.GetComponentData<LocalTransform>(boss).Position.z, Is.GreaterThan(previousZ));

            var state = em.GetComponentData<FinaleBoss>(boss);
            state.Attack = FinaleAttack.Sweep;
            state.WarningDirection = new float3(1, 0, 0);
            em.SetComponentData(boss, state);
            var pose = em.GetComponentData<LocalTransform>(boss);
            cycle.Update(world.Unmanaged);
            var step = em.GetComponentData<LocalTransform>(boss).Position - pose.Position;
            Assert.That(step.x, Is.GreaterThan(0));
            Assert.That(step.z, Is.LessThan(0));
            Assert.That(math.length(step), Is.EqualTo(9f * dt).Within(.0001f));
        }

        [Test]
        public void Finale003_AttacksUseCurrentPositionAgainstCommittedWarning(
            [Values(FinaleAttack.Strike, FinaleAttack.Sweep, FinaleAttack.Landing, FinaleAttack.Slam, FinaleAttack.Shockwave)]
            FinaleAttack attack, [Values] bool movingOut)
        {
            const float radius = .5f;
            float edge = attack switch
            {
                FinaleAttack.Strike => 16,
                FinaleAttack.Sweep => 8,
                FinaleAttack.Landing => 11,
                _ => 24
            } + radius;
            var previous = Vector3.right * (edge + (movingOut ? -.2f : .2f));
            var current = Vector3.right * (edge + (movingOut ? .2f : -.2f));
            var direction = math.forward();
            QueueFinaleAttack(attack, direction);
            em.CreateSingleton(new PlayerSnapshot { IsAvailable = true, Position = previous, Radius = radius });
            using var playerQueries = em.CreateEntityQuery(typeof(PlayerSnapshot));
            Entity player = playerQueries.GetSingletonEntity();
            em.AddComponent<PlayerHealthSnapshot>(player);
            em.AddComponent<PunchRequest>(player);
            int hitCount = 0;
            var root = new GameObject("Finale warning edge test");
            var bridge = root.AddComponent<PlayerEcsBridge>();
            PlayerBridgeRegistry.TryGetBridge(out var previousBridge);
            PlayerBridgeRegistry.Register(bridge);
            try
            {
                bridge.PublishPlayerHealth(100, 100);
                bridge.EnemyContactHitReceived += (_, _, _) => hitCount++;
                var provisional = current + (current - previous);
                bridge.PublishPlayerSnapshot(provisional, Vector3.forward, radius);
                var movement = bridge.PublishMovement(previous, provisional, radius, .02f);
                bridge.ResolveMovement(movement, current);
                TickPrePhysics();

                Assert.That(hitCount, Is.EqualTo(movingOut ? 0 : 1));
                var resolved = em.GetComponentData<FinaleBoss>(boss);
                Assert.That(resolved.ResolvedAttack, Is.EqualTo(attack));
                Assert.That(resolved.ResolvedAttackCenter, Is.EqualTo(float3.zero));
                Assert.That(resolved.ResolvedAttackDirection, Is.EqualTo(direction));
            }
            finally
            {
                PlayerBridgeRegistry.Unregister(bridge);
                if (previousBridge != null) PlayerBridgeRegistry.Register(previousBridge);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void Finale003_LethalContactDiscardsSameStepPunch()
        {
            QueueFinaleAttack(FinaleAttack.Strike, math.forward());
            Entity player = em.CreateEntity(typeof(PlayerSnapshot), typeof(PlayerHealthSnapshot), typeof(PunchRequest));
            em.SetComponentData(player, new PlayerSnapshot { IsAvailable = true, Radius = .5f });
            Entity score = em.CreateSingleton(new LevelClearScore { Punches = 3 });
            var root = new GameObject("Finale lethal hit test");
            var bridge = root.AddComponent<PlayerEcsBridge>();
            PlayerBridgeRegistry.TryGetBridge(out var previousBridge);
            PlayerBridgeRegistry.Register(bridge);
            try
            {
                bridge.PublishPlayerHealth(1, 100);
                bridge.PublishPlayerSnapshot(Vector3.zero, Vector3.forward, .5f);
                bridge.PublishPunch(Vector3.zero, Vector3.forward, 1, 10, 90, .1f, 10, 0);
                bridge.EnemyContactHitReceived += (_, _, _) => bridge.PublishPlayerHealth(0, 100);
                TickPrePhysics();

                Assert.That(bridge.PlayerDefeated, Is.True);
                Assert.That(em.GetComponentData<PlayerSnapshot>(player).IsAvailable, Is.False);
                Assert.That(em.GetComponentData<PlayerHealthSnapshot>(player).Current, Is.Zero);
                Assert.That(em.IsComponentEnabled<PunchRequest>(player), Is.False);
                Assert.That(em.GetComponentData<LevelClearScore>(score).Punches, Is.EqualTo(3));
            }
            finally
            {
                PlayerBridgeRegistry.Unregister(bridge);
                if (previousBridge != null) PlayerBridgeRegistry.Register(previousBridge);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private void QueueFinaleAttack(FinaleAttack attack, float3 direction)
        {
            em.AddComponent<Barricade>(boss);
            em.AddComponent<PhysicsCollider>(boss);
            em.SetComponentData(boss, new FinaleTuning
            {
                Health = 100, FallSeconds = 2.5f, DownedSeconds = 10, StunSeconds = 7,
                StrikeRadius = 16, SweepWidth = 16, SweepLength = 52, LandingRadius = 11,
                SlamRadius = 24, ShockwaveRadius = 24, PlayerDamage = 1, PushSpeed = 13
            });
            em.SetComponentData(boss, new FinaleBoss
            {
                Health = 100, Attack = attack, AttackSequence = 1, AttackRemaining = .001f,
                Remaining = attack == FinaleAttack.Landing ? .001f : 5,
                Phase = attack switch
                {
                    FinaleAttack.Landing => FinalePhase.Falling,
                    FinaleAttack.Slam or FinaleAttack.Shockwave => FinalePhase.Downed,
                    _ => FinalePhase.Flying
                },
                WarningDirection = direction
            });
        }

        private void TickPrePhysics()
        {
            var group = world.GetOrCreateSystemManaged<GamePrePhysicsGroup>();
            group.AddSystemToUpdateList(world.GetOrCreateSystem<FinaleCycleSystem>());
            group.AddSystemToUpdateList(world.GetOrCreateSystem<TrackNavigationSystem>());
            group.AddSystemToUpdateList(world.GetOrCreateSystem<PlayerBridgeSystem>());
            group.SortSystems();
            world.SetTime(new TimeData(.02, .02f));
            group.Update();
        }

        [TestCase(FinaleAttack.Slam)]
        [TestCase(FinaleAttack.Shockwave)]
        public void Finale003_GroundedAttacksCoverFullCircleAndRespectRadius(FinaleAttack attack)
        {
            var b = new FinaleBoss { Attack=attack, WarningCenter=new float3(7,0,-4), WarningDirection=new float3(0,0,1) };
            var t = new FinaleTuning { SlamRadius=12, ShockwaveRadius=12 };
            for (int i=0;i<32;i++)
            {
                float angle=i*math.PI*2/32;
                float3 axis=new float3(math.cos(angle),0,math.sin(angle));
                Assert.That(FinaleAreaAttack.Contains(b,t,b.WarningCenter+axis*11.9f,0),Is.True,"All directions inside the warning are dangerous.");
                Assert.That(FinaleAreaAttack.Contains(b,t,b.WarningCenter+axis*12.1f,0),Is.False,"Outside the warning stays safe.");
                Assert.That(FinaleAreaAttack.Contains(b,t,b.WarningCenter+axis*12.3f,.5f),Is.True,"Body radius overlaps the circle.");
            }
        }

        [Test]
        public void Finale003_ConsecutiveAreaAttacksDealOnlyTheirOwnDamage()
        {
            var enemy = CreateAreaAttackTarget(100, EnemyCombatTier.Elite);
            var tuning = new FinaleTuning { EnemyDamage = 15, LandingRadius = 11, SlamRadius = 24 };
            var damage = world.GetOrCreateSystem<DamageApplicationSystem>();

            var attack = new FinaleBoss { Attack = FinaleAttack.Landing, AttackSequence = 1 };
            FinaleAreaAttack.Resolve(em, boss, attack, tuning, default);
            damage.Update(world.Unmanaged);
            Assert.That(em.GetComponentData<Health>(enemy).Current, Is.EqualTo(85));
            Assert.That(em.IsComponentEnabled<DamageRequest>(enemy), Is.False);

            attack.Attack = FinaleAttack.Slam;
            attack.AttackSequence++;
            FinaleAreaAttack.Resolve(em, boss, attack, tuning, default);
            damage.Update(world.Unmanaged);
            Assert.That(em.GetComponentData<Health>(enemy).Current, Is.EqualTo(70));
        }

        [TestCase(5, 0u, 0)]
        [TestCase(20, 42u, 1)]
        public void Finale003_AreaAttackPreservesPendingDamageAndFirstLethalCredit(
            float pendingDamage, uint expectedPunch, byte expectedDefeatAnimation)
        {
            const float health = 20;
            var enemy = CreateAreaAttackTarget(health, EnemyCombatTier.Normal);
            var pending = new DamageRequest();
            pending.Add(pendingDamage, health, punchSequence: 42, playDefeatAnimation: true);
            em.SetComponentData(enemy, pending);
            em.SetComponentEnabled<DamageRequest>(enemy, true);

            var attack = new FinaleBoss { Attack = FinaleAttack.Landing, AttackSequence = 1 };
            var tuning = new FinaleTuning { EnemyDamage = 15, LandingRadius = 11 };
            FinaleAreaAttack.Resolve(em, boss, attack, tuning, default);
            world.GetOrCreateSystem<DamageApplicationSystem>().Update(world.Unmanaged);

            Assert.That(em.GetComponentData<Health>(enemy).Current, Is.Zero);
            var defeat = em.GetComponentData<EnemyDamageState>(enemy);
            Assert.That(defeat.LastDamageReceived, Is.EqualTo(pendingDamage + tuning.EnemyDamage));
            Assert.That(defeat.DefeatPunchSequence, Is.EqualTo(expectedPunch));
            Assert.That(defeat.PlayDefeatAnimation, Is.EqualTo(expectedDefeatAnimation));
            Assert.That(defeat.IsDefeatDeferred, Is.EqualTo(1));
            var launch = em.GetComponentData<EnemyLaunchState>(enemy);
            Assert.That(launch.Owner, Is.EqualTo(EnemyLaunchOwner.Boss));
            Assert.That(launch.Phase, Is.EqualTo(EnemyLaunchPhase.Launched));
        }

        private Entity CreateAreaAttackTarget(float health, EnemyCombatTier tier)
        {
            var enemy = em.CreateEntity(typeof(Enemy), typeof(EnemyTier), typeof(EnemyLaunchState),
                typeof(Health), typeof(LocalTransform), typeof(PhysicsVelocity), typeof(RespawnRequest),
                typeof(DamageRequest), typeof(EnemyDamageState), typeof(EnemyHealthBarVisibility),
                typeof(DeathRequest));
            em.SetComponentData(enemy, new EnemyTier { Value = tier });
            em.SetComponentData(enemy, new Health { Current = health, Max = health });
            em.SetComponentData(enemy, LocalTransform.FromPosition(new float3(1, 0, 0)));
            em.SetComponentEnabled<RespawnRequest>(enemy, false);
            em.SetComponentEnabled<DamageRequest>(enemy, false);
            em.SetComponentEnabled<EnemyHealthBarVisibility>(enemy, false);
            em.SetComponentEnabled<DeathRequest>(enemy, false);
            return enemy;
        }

        [Test] public void Finale002_CompletionCancelsAttackAndRejectsOtherAnchorsInSameFrame()
        {
            var other=Anchor(); var b=em.GetComponentData<FinaleBoss>(boss); b.Attack=FinaleAttack.Sweep; em.SetComponentData(boss,b);
            Assert.That(BarricadeHitResolution.TryHit(em,anchor,source,1,0,default),Is.True);
            Assert.That(BarricadeHitResolution.TryHit(em,anchor,source,1,0,default),Is.False);
            Launch(EnemyLaunchOwner.Player,2);
            Assert.That(BarricadeHitResolution.TryHit(em,anchor,source,2,0,default),Is.True);
            b=em.GetComponentData<FinaleBoss>(boss);
            Assert.That(b.Phase,Is.EqualTo(FinalePhase.Falling)); Assert.That(b.Attack,Is.EqualTo(FinaleAttack.Landing));
            Assert.That(b.SpentCount,Is.EqualTo(1));
            Assert.That(BarricadeHitResolution.TryHit(em,other,source,2,0,default),Is.False);
            Assert.That(em.GetComponentData<Barricade>(other).HitsRemaining,Is.EqualTo(2));
            Phase(FinalePhase.Flying);
            Assert.That(FinaleHitResolution.Active(em,anchor),Is.False,"Spent remains unavailable on next flight");
            Assert.That(FinaleHitResolution.Active(em,other),Is.True);
        }

        [TestCase(EnemyLaunchOwner.Boss)] [TestCase(EnemyLaunchOwner.Enemy)] [TestCase(EnemyLaunchOwner.None)]
        public void Finale004_NonPlayerLaunchCannotDamageHitCountAnchorOrExposedCore(EnemyLaunchOwner owner)
        {
            Launch(owner); Assert.That(BarricadeHitResolution.TryHit(em,anchor,source,1,0,default),Is.False);
            em.AddComponentData(anchor,new ShellTarget {RequiredExplosions=3,CoreHealth=100,CoreMaxHealth=100});
            ShellHitResolution.Explosion(em,anchor,30,0,default,source);
            Assert.That(em.GetComponentData<ShellTarget>(anchor).CoreHealth,Is.EqualTo(100));
        }

        [TestCase(3f, FinalePhase.Flying, false, 0)]
        [TestCase(3.1f, FinalePhase.Flying, false, 1)]
        [TestCase(3f, FinalePhase.Downed, false, 1)]
        [TestCase(3f, FinalePhase.Flying, true, 1)]
        public void Finale004_PlayerContactDetonationBreaksPlateWithinReachOfActiveShell(
            float shellX, FinalePhase phase, bool spent, int remaining)
        {
            Phase(phase);
            var shell = new ShellTarget { RequiredExplosions = 1, ExplosionsRemaining = 1, CoreHealth = 30, CoreMaxHealth = 30 };
            em.AddComponentData(anchor, shell);
            em.SetComponentData(anchor, LocalTransform.FromPosition(new float3(shellX, 0, 0)));
            em.SetComponentData(anchor, new FinaleAnchor { Boss = boss, Spent = spent ? (byte)1 : (byte)0 });
            var wall = new Barricade { HitsRemaining = 1, Size = new float3(2f) };
            em.SetComponentData(anchor, wall);

            var ordinaryShell = em.CreateEntity(typeof(Barricade), typeof(ShellTarget), typeof(LocalTransform));
            em.SetComponentData(ordinaryShell, shell);
            em.SetComponentData(ordinaryShell, wall);
            em.SetComponentData(ordinaryShell, LocalTransform.FromPosition(new float3(-3f, 0, 0)));

            var player = em.CreateEntity(typeof(PlayerSnapshot));
            em.SetComponentData(player, new PlayerSnapshot { IsAvailable = true, Position = new float3(.25f, 0, 0), Radius = .5f });
            var exploder = em.CreateEntity(typeof(Enemy), typeof(EnemyLaunchState), typeof(LocalTransform),
                typeof(ExplosiveEnemySettings), typeof(ExplosiveEnemyState), typeof(ExplosiveDetonationRequest),
                typeof(EnemyContactDamageSettings), typeof(Health), typeof(DeathRequest), typeof(DamageRequest), typeof(ExternalImpulse));
            em.SetComponentData(exploder, LocalTransform.Identity);
            em.SetComponentData(exploder, new EnemyLaunchState { Phase = EnemyLaunchPhase.Active });
            em.SetComponentData(exploder, new ExplosiveEnemySettings { Radius = 2f, Damage = 100 });
            em.SetComponentEnabled<ExplosiveDetonationRequest>(exploder, false);

            world.GetOrCreateSystemManaged<ExplosionResolutionSystem>().Update();

            Assert.That(em.GetComponentData<ExplosiveEnemyState>(exploder).HasExploded, Is.EqualTo(1));
            Assert.That(em.GetComponentData<ShellTarget>(ordinaryShell).ExplosionsRemaining, Is.Zero);
            Assert.That(em.GetComponentData<ShellTarget>(anchor).ExplosionsRemaining, Is.EqualTo(remaining));
            Assert.That(em.GetComponentData<ShellTarget>(anchor).CoreHealth, Is.EqualTo(30));
            Assert.That(em.GetComponentData<FinaleBoss>(boss).Phase, Is.EqualTo(phase));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Finale004_ShellBreakingBlastLeavesCoreForOnePunchOrBodyImpact(bool bodyImpact)
        {
            const string settings = "Assets/CrowdPunch/Data/Settings/";
            var shell = AssetDatabase.LoadAssetAtPath<ShellTargetSettings>("Assets/CrowdPunch/Data/Campaign/Settings/L81_Shell.asset");
            var punch = AssetDatabase.LoadAssetAtPath<PlayerPunchSettings>(settings + "PlayerPunchSettings.asset");
            em.AddComponentData(anchor, new ShellTarget { RequiredExplosions = shell.requiredExplosions,
                ExplosionsRemaining = 1, CoreHealth = shell.coreMaxHealth, CoreMaxHealth = shell.coreMaxHealth });
            ShellHitResolution.Punch(em, anchor, punch.Damage, 0, default);
            Assert.That(em.GetComponentData<ShellTarget>(anchor).ExplosionsRemaining, Is.EqualTo(1));
            ShellHitResolution.Explosion(em, anchor, 100, 0, default, source);
            Assert.That(em.GetComponentData<ShellTarget>(anchor).CoreHealth, Is.EqualTo(shell.coreMaxHealth));
            Assert.That(em.GetComponentData<FinaleBoss>(boss).Phase, Is.EqualTo(FinalePhase.Flying));

            Phase(FinalePhase.Downed);
            ShellHitResolution.Punch(em, anchor, punch.Damage, 0, default);
            Assert.That(em.GetComponentData<ShellTarget>(anchor).CoreHealth, Is.EqualTo(shell.coreMaxHealth));
            Phase(FinalePhase.Flying);
            if (bodyImpact)
            {
                var tuning = AssetDatabase.LoadAssetAtPath<GameRuntimeSettings>(settings + "GameRuntimeSettings.asset");
                var launch = new EnemyLaunchSettings { MinimumDamageImpulse = tuning.MinimumDamageImpulse,
                    BaseCollisionDamageMultiplier = tuning.BaseCollisionDamageMultiplier,
                    MaximumCollisionDamageMultiplier = tuning.MaximumCollisionDamageMultiplier };
                float damage = EnemyCollisionDamage.Calculate(punch.Damage, launch.MinimumDamageImpulse, launch);
                ShellHitResolution.Impact(em, anchor, source, 1, damage, 0, default);
            }
            else
                ShellHitResolution.Punch(em, anchor, punch.Damage, 0, default);

            Assert.That(em.GetComponentData<ShellTarget>(anchor).CoreHealth, Is.Zero);
            Assert.That(em.GetComponentData<FinaleBoss>(boss).Phase, Is.EqualTo(FinalePhase.Falling));
        }

        [Test] public void Finale005_BossWindowOwnershipAndIndependentImpactExplosionIdentity()
        {
            var contact = new float3(2,.5f,-3);
            var blast = new float3(3,1,-1);
            FinaleHitResolution.Damage(em,boss,source,20,false,contact);
            Assert.That(em.GetComponentData<FinaleBoss>(boss).Health,Is.EqualTo(100));
            Assert.That(em.GetComponentData<FinaleBoss>(boss).DamageCue.Sequence,Is.Zero);
            Phase(FinalePhase.Downed);
            FinaleHitResolution.Damage(em,boss,source,20,false,contact);
            FinaleHitResolution.Damage(em,boss,source,20,false,blast);
            var hit = em.GetComponentData<FinaleBoss>(boss).DamageCue;
            Assert.That(hit.Sequence,Is.EqualTo(1));
            Assert.That(hit.Point,Is.EqualTo(contact));
            Assert.That(hit.Explosion,Is.False);
            FinaleHitResolution.Damage(em,boss,source,15,true,blast);
            FinaleHitResolution.Damage(em,boss,source,15,true,contact);
            hit = em.GetComponentData<FinaleBoss>(boss).DamageCue;
            Assert.That(hit.Sequence,Is.EqualTo(2));
            Assert.That(hit.Point,Is.EqualTo(blast));
            Assert.That(hit.Explosion,Is.True);
            Assert.That(em.GetComponentData<FinaleBoss>(boss).Health,Is.EqualTo(65));
            Launch(EnemyLaunchOwner.Boss,2); FinaleHitResolution.Damage(em,boss,source,50,false,0);
            Assert.That(em.GetComponentData<FinaleBoss>(boss).Health,Is.EqualTo(65));
            Launch(EnemyLaunchOwner.Player,3); FinaleHitResolution.Damage(em,boss,source,10,false,0);
            Assert.That(em.GetComponentData<FinaleBoss>(boss).Health,Is.EqualTo(55));
            Phase(FinalePhase.TakingOff); FinaleHitResolution.Damage(em,boss,source,30,true,0);
            Assert.That(em.GetComponentData<FinaleBoss>(boss).Health,Is.EqualTo(55));
            Assert.That(em.GetComponentData<FinaleBoss>(boss).DamageCue.Sequence,Is.EqualTo(3));
        }

        [Test] public void Finale005_ReboundAvoidsPlayerAndRetainsLaunch()
        {
            em.AddComponentData(boss,new Barricade {HitsRemaining=1,ReboundMultiplier=1});
            em.AddBuffer<BarricadeRebound>(boss).Add(new BarricadeRebound {Source=source,LaunchSequence=1,Normal=new float3(0,0,-1),IncomingVelocity=new float3(0,0,30)});
            em.AddComponentData(source,LocalTransform.Identity); em.AddComponentData(source,new PhysicsVelocity());
            var p=em.CreateEntity(typeof(PlayerSnapshot)); em.SetComponentData(p,new PlayerSnapshot {IsAvailable=true,Position=new float3(0,0,-10)});
            world.GetOrCreateSystem<BarricadeReboundSystem>().Update(world.Unmanaged);
            var v=em.GetComponentData<PhysicsVelocity>(source).Linear;
            Assert.That(math.length(v.xz),Is.EqualTo(30).Within(.001));
            Assert.That(math.dot(math.normalize(v.xz),new float2(0,-1)),Is.LessThan(math.cos(math.radians(35))));
            Assert.That(em.GetComponentData<EnemyLaunchState>(source).Phase,Is.EqualTo(EnemyLaunchPhase.Launched));
        }

        [Test] public void Finale007_CompletionReportsLethalHitWithRemainingAnchors()
        {
            var system=world.GetOrCreateSystemManaged<GauntletCompletionSystem>(); uint before=GauntletCompletionRegistry.Sequence;
            system.Update(); Assert.That(GauntletCompletionRegistry.Sequence,Is.EqualTo(before));
            Phase(FinalePhase.Downed); FinaleHitResolution.Damage(em,boss,source,1000,false,0);
            system.Update(); Assert.That(GauntletCompletionRegistry.Sequence,Is.EqualTo(before+1));
            Assert.That(GauntletCompletionRegistry.Kind, Is.EqualTo(GauntletCompletionKind.Boss));
            system.Update(); Assert.That(GauntletCompletionRegistry.Sequence,Is.EqualTo(before+1));
        }

        [Test] public void Finale007_VictoryRemovesInFlightShooterEffects()
        {
            var effects=new[]{
                em.CreateEntity(typeof(MushroomBeam)),
                em.CreateEntity(typeof(AlienSpikeProjectile)),
                em.CreateEntity(typeof(SporellaProjectile))
            };
            var system=world.GetOrCreateSystem<FinaleVictorySystem>();
            Phase(FinalePhase.Flying);
            system.Update(world.Unmanaged);
            Assert.That(effects.All(e=>em.Exists(e)),Is.True);

            Phase(FinalePhase.Defeated);
            system.Update(world.Unmanaged);
            Assert.That(effects.Any(e=>em.Exists(e)),Is.False);
        }

        [Test] public void Finale002_RailPausesInMotionAndDownsOnlyOnPhysicalDocking()
        {
            em.AddComponentData(anchor,new TrackObject {Start=float3.zero,Direction=new float3(0,0,1),Length=8,RequiredNetHits=4,SlideDuration=1,PlayerBodiesOnly=1});
            em.AddComponentData(anchor,new TrackObjectState {TargetStep=4,Distance=6,NextDistance=6,Moving=1,Elapsed=.5f,SlideStart=4});
            em.AddComponentData(anchor,new PhysicsVelocity()); em.AddBuffer<TrackPushHistory>(anchor); em.AddBuffer<TrackPushContact>(anchor);
            Phase(FinalePhase.Downed); world.SetTime(new Unity.Core.TimeData(1,.1f));
            world.GetOrCreateSystem<TrackObjectMotionSystem>().Update(world.Unmanaged);
            world.GetOrCreateSystem<TrackObjectArrivalSystem>().Update(world.Unmanaged);
            var motion=em.GetComponentData<TrackObjectState>(anchor);
            Assert.That(motion.Distance,Is.EqualTo(6)); Assert.That(motion.Elapsed,Is.EqualTo(.5f));
            Phase(FinalePhase.Flying);
            world.GetOrCreateSystem<TrackObjectArrivalSystem>().Update(world.Unmanaged);
            Assert.That(em.GetComponentData<FinaleBoss>(boss).Phase,Is.EqualTo(FinalePhase.Flying),"Selecting the end is insufficient");
            motion.Elapsed=1; motion.NextDistance=8; em.SetComponentData(anchor,motion);
            world.GetOrCreateSystem<TrackObjectArrivalSystem>().Update(world.Unmanaged);
            Assert.That(em.GetComponentData<TrackObjectState>(anchor).Locked,Is.EqualTo(1));
            Assert.That(em.GetComponentData<FinaleBoss>(boss).Phase,Is.EqualTo(FinalePhase.Falling));
        }

        [Test] public void Finale001_PreFinaleSaveUnlocksOneLevelChapterWithoutChangingOldCompletions()
        {
            string path=Path.GetFullPath("Temp/FinaleTests/"+Guid.NewGuid()+".json");
            try {
                var c=AssetDatabase.LoadAssetAtPath<CampaignCatalog>("Assets/CrowdPunch/Data/Campaign/Campaign.asset");
                var progress=new CampaignProgress(path);
                for(int i=0;i<80;i++) progress.Complete($"cp-{i+1:000}");
                progress=new CampaignProgress(path);
                Assert.That(progress.NextUnfinished(c),Is.EqualTo(80)); Assert.That(progress.IsUnlocked(c,80),Is.True);
                Assert.That(c.ChapterStart(8),Is.EqualTo(80)); Assert.That(c.ChapterEnd(8),Is.EqualTo(81));
                Assert.That(c.levels.Take(80).Select(l=>l.id),Is.EqualTo(Enumerable.Range(1,80).Select(i=>$"cp-{i:000}")));
                progress.Complete("cp-081"); Assert.That(new CampaignProgress(path).NextUnfinished(c),Is.EqualTo(81));
            }
            finally { foreach(string suffix in new[]{"",".bak",".tmp"}) if(File.Exists(path+suffix)) File.Delete(path+suffix); }
        }

        [Test] public void Finale006_AuthoredSceneHasFourTypesAndBoundedStageSupply()
        {
            var setup=EditorSceneManager.GetSceneManagerSetup();
            try {
                EditorSceneManager.OpenScene("Assets/CrowdPunch/Scenes/Campaign/Campaign_81/Campaign_81 Sub Scene.unity");
                var anchors=UnityEngine.Object.FindObjectsByType<FinaleAnchorAuthoring>(FindObjectsSortMode.None);
                Assert.That(anchors.Length,Is.EqualTo(4)); Assert.That(anchors.Count(a=>a.GetComponent<ShellTargetAuthoring>()!=null),Is.EqualTo(1));
                Assert.That(anchors.Count(a=>a.GetComponent<TrackObjectAuthoring>()!=null),Is.EqualTo(1));
                Assert.That(anchors.Count(a=>a.GetComponent<BarricadeAuthoring>().cover!=null),Is.EqualTo(1));
                var supplies=UnityEngine.Object.FindObjectsByType<EnemyWaveSequenceAuthoring>(FindObjectsSortMode.None);
                Assert.That(supplies.Length,Is.EqualTo(19)); Assert.That(supplies.All(a=>a.finaleBoss!=null && a.barricade==null),Is.True);
                Assert.That(supplies.All(a=>a.Waves.Count==1 && a.Waves[0].ReplenishWhileBossLives),Is.True);
                Assert.That(supplies.Count(a=>a.GetComponent<FinaleSupplyAuthoring>().localAmmunition),Is.EqualTo(12));
                var specialists = supplies.Where(sequence => {
                    var supply = sequence.GetComponent<FinaleSupplyAuthoring>();
                    return !supply.localAmmunition && !supply.pairOnly;
                }).ToDictionary(sequence => sequence.Waves.Single().name);
                var recipes = new (string Name, int Stage, int Delay, int Elites, string[] Profiles)[]
                {
                    ("Specialists_Stage_1", 1, 5, 1, new[]{"MushroomShooterSpawnSettings","EnemyDasherSpawnSettings",
                        "ArmoredEnemySpawnSettings","WizardEnemySpawnSettings","TrailEnemySpawnSettings",
                        "DragonEnemySpawnSettings","SnakeEnemySpawnSettings","NinjaEnemySpawnSettings"}),
                    ("Opening_Ranged", 1, 7, 0, new[]{"RangedEnemySpawnSettings"}),
                    ("Opening_Alien_Spike", 1, 9, 0, new[]{"AlienSpikeEnemySpawnSettings"}),
                    ("Opening_Sporella", 1, 11, 0, new[]{"SporellaSpawnSettings"}),
                    ("Specialists_Stage_2", 2, 5, 0, new[]{"EnemyDasherSpawnSettings","ArmoredEnemySpawnSettings"}),
                    ("Specialists_Stage_3", 3, 5, 1, new[]{"EnemySpawnSettings","RangedEnemySpawnSettings","NinjaEnemySpawnSettings"})
                };
                Assert.That(specialists.Count, Is.EqualTo(recipes.Length));
                foreach (var recipe in recipes) {
                    var sequence = specialists["CP81_" + recipe.Name];
                    var wave = sequence.Waves.Single();
                    Assert.That(sequence.GetComponent<FinaleSupplyAuthoring>().minimumStage, Is.EqualTo(recipe.Stage));
                    Assert.That(wave.Enemies.Select(e=>e.Settings.name), Is.EquivalentTo(recipe.Profiles));
                    Assert.That(wave.Enemies.All(e=>e.MinimumCount==1 && e.Weight==0 && e.Settings.EnemyPrefab!=null),Is.True);
                    Assert.That(wave.EliteEnemies.Sum(e=>e.Count), Is.EqualTo(recipe.Elites));
                    Assert.That(wave.EliteEnemies.All(e=>e.Settings.name == "EliteEnemySpawnSettings" && e.Settings.EnemyPrefab != null), Is.True);
                    Assert.That(wave.DelayBeforeWave, Is.EqualTo(recipe.Delay));
                    Assert.That(wave.BossReplenishDelay,Is.EqualTo(7));
                    Assert.That(wave.ArmoredAmmunitionProfile,Is.Null);
                    Assert.That(wave.WizardAmmunitionProfile,Is.Null);
                }
                foreach(int stage in new[]{1,2,3}) {
                    int population=supplies.Where(a=>a.GetComponent<FinaleSupplyAuthoring>().minimumStage<=stage)
                        .Sum(a=>CampaignEnemyRevisionTests.PhysicalPopulation(a.Waves[0]));
                    Assert.That(population,Is.EqualTo(new[]{40,50,66}[stage-1]),"FINALE-006 phase "+stage);
                }
                var pairSupply = supplies.Single(a=>a.GetComponent<FinaleSupplyAuthoring>().pairOnly);
                Assert.That(pairSupply.GetComponent<FinaleSupplyAuthoring>().minimumStage, Is.EqualTo(1));
                Assert.That(pairSupply.Waves.Single().LinkedPairCount, Is.EqualTo(1));
                foreach(var bank in supplies.Where(a=>a.GetComponent<FinaleSupplyAuthoring>().localAmmunition)
                    .GroupBy(a=>a.GetComponent<FinaleSupplyAuthoring>().bank)) {
                    Assert.That(bank.Count(),Is.EqualTo(3));
                    foreach(int stage in new[]{1,2,3}) {
                        var profiles=bank.Where(a=>a.GetComponent<FinaleSupplyAuthoring>().minimumStage<=stage)
                            .SelectMany(a=>a.Waves[0].Enemies).ToArray();
                        Assert.That(profiles.Where(p=>p.Settings.Archetype==CrowdPunch.Configuration.EnemyArchetype.Baseline).Sum(p=>p.MinimumCount),Is.EqualTo(new[]{4,6,8}[stage-1]));
                        Assert.That(profiles.Where(p=>p.Settings.Archetype==CrowdPunch.Configuration.EnemyArchetype.Explosive).Sum(p=>p.MinimumCount),Is.EqualTo(stage==3?2:1));
                    }
                }
            } finally {
                if(setup.Any(s=>s.isLoaded && s.isActive)) EditorSceneManager.RestoreSceneManagerSetup(setup);
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            }
        }
    }
}
