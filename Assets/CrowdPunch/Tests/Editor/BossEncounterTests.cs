using CrowdPunch.Components;
using CrowdPunch.Configuration;
using CrowdPunch.Mono.Levels;
using CrowdPunch.Mono.Player;
using CrowdPunch.Mono.UI;
using CrowdPunch.Systems.AI;
using CrowdPunch.Systems.Combat;
using CrowdPunch.Systems.Initialization;
using CrowdPunch.Systems.Lifetime;
using CrowdPunch.Systems.Movement;
using CrowdPunch.Systems.Presentation;
using NUnit.Framework;
using Unity.Collections;
using Unity.Core;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;
using UnityEngine;

namespace CrowdPunch.Tests
{
    public sealed class BossEncounterTests
    {
        private World world;
        private EntityManager em;
        private Entity head,left,right,source;
        private BossTuning tuning;

        [SetUp] public void SetUp()
        {
            world=new World("Boss encounter regression"); em=world.EntityManager;
            var asset=ScriptableObject.CreateInstance<BossEncounterSettings>(); tuning=asset.Bake(); Object.DestroyImmediate(asset);
            tuning.Health=240; // Fixed fixture health; production balance remains independently tunable.
            head=Part(BossPartKind.Head); left=Part(BossPartKind.LeftHand); right=Part(BossPartKind.RightHand);
            foreach(var e in new[]{head,left,right}) { var p=em.GetComponentData<BossPart>(e); p.Encounter=head; em.SetComponentData(e,p); }
            em.AddComponentData(head,tuning);
            em.AddComponentData(head,new BossEncounter { LeftHand=left,RightHand=right,Stage=1,Cycle=BossCycle.Opening });
            em.AddComponentData(head,new Health { Current=240,Max=240 });
            source=em.CreateEntity(typeof(Enemy),typeof(EnemyTier),typeof(EnemyLaunchState),typeof(Health),typeof(LocalTransform),typeof(PhysicsVelocity),typeof(ExternalImpulse),typeof(DamageRequest),typeof(RespawnRequest));
            em.SetComponentEnabled<RespawnRequest>(source,false);
            em.SetComponentData(source,new Health { Current=100,Max=100 });
            em.SetComponentData(source,LocalTransform.FromPosition(new float3(0,0,1)));
            Launch(EnemyLaunchCause.PlayerPunch);
        }
        [TearDown] public void TearDown() { world.Dispose(); }
        [TestCase(BossAttack.Lunge, false)]
        [TestCase(BossAttack.Sweep, false)]
        [TestCase(BossAttack.Lunge, true)]
        [TestCase(BossAttack.Sweep, true)]
        public void Boss008_WarningFollowsClampedHandWithRoundedEnds(BossAttack kind, bool nearWall)
        {
            tuning.Center = float2.zero;
            tuning.BoundsExtents = new float2(30);
            tuning.HandCourtRadius = 30;
            var hand = new BossHand { Attack = kind, Start = new float3(0, 0, -12),
                Target = new float3(0, 0, nearWall ? 26 : 0), Direction = math.forward() };
            var attack = BossHandCoordinationSystem.AttackTuning(kind, tuning);
            FixedList512Bytes<float2> path = default;
            BossPresentationSystem.SampleStrike(hand, attack, tuning, 3.5f, ref path);
            float radius = BossPlayerImpactSystem.StrikeRadius(kind, 2.6f, tuning.Lunge.Width);
            var border = new Vector3[2 * BossAttackTelegraphs.SliceCount];
            bool sweep = kind == BossAttack.Sweep;
            BossAttackTelegraphs.BuildStrikeOutline(path, sweep ? Vector3.right : Vector3.forward, radius, 0, border);
            foreach (var point in border)
            {
                float closest = float.MaxValue;
                for (int i = 1; i < path.Length; i++)
                {
                    float2 delta = path[i] - path[i - 1];
                    float2 offset = new float2(point.x, point.z) - path[i - 1];
                    float t = math.saturate(math.dot(offset, delta) / math.max(.000001f, math.lengthsq(delta)));
                    closest = math.min(closest, math.length(offset - t * delta));
                }
                Assert.That(closest, Is.EqualTo(radius).Within(.002f));
            }
            if (!nearWall)
            {
                int middle = BossAttackTelegraphs.SliceCount / 2;
                float front = sweep ? math.max(border[middle].z, border[border.Length - 1 - middle].z)
                    : border[BossAttackTelegraphs.SliceCount - 1].z;
                Assert.That(front, Is.EqualTo(sweep ? .6f : 3f).Within(.01f),
                    "The L40 +0.80 sweep and +2.10 lunge cases must overlap the player's 0.50 radius.");
            }
        }

        private Entity Part(BossPartKind kind)
        {
            var e=em.CreateEntity(typeof(BossPart),typeof(BossImpactFeedback),typeof(BossMotionTarget),typeof(PhysicsVelocity),typeof(LocalTransform));
            em.SetComponentData(e,new BossPart { Kind=kind,Radius=kind==BossPartKind.Head?2:2.6f,InitialRotation=quaternion.identity });
            em.SetComponentData(e,LocalTransform.Identity); em.AddBuffer<CollisionDamageHistory>(e);
            if(kind!=BossPartKind.Head) { em.AddComponentData(e,new BossHand { Phase=BossHandPhase.Active }); em.AddBuffer<BossScatterHistory>(e); }
            return e;
        }
        private void Launch(EnemyLaunchCause cause)
        { var l=em.GetComponentData<EnemyLaunchState>(source); EnemyLaunchTransition.Begin(ref l,cause,10); em.SetComponentData(source,l); }
        private bool Hit(Entity part,double now=10,float damage=10) => BossImpactResolution.TryHit(em,source,part,10,damage,now,float3.zero,math.forward());

        [TestCase(EnemyLaunchCause.ElitePunch)]
        [TestCase(EnemyLaunchCause.BossAttack)]
        [TestCase(EnemyLaunchCause.Explosion)]
        public void Boss001_NonPlayerBodiesAndDescendantsCannotDamageHead(EnemyLaunchCause cause)
        {
            Launch(cause); Assert.IsFalse(Hit(head));
            var original=em.GetComponentData<EnemyLaunchState>(source); var descendant=default(EnemyLaunchState);
            EnemyLaunchTransition.Begin(ref descendant,EnemyLaunchCause.EnemyCollision,10,original.Owner);
            em.SetComponentData(source,descendant); Assert.IsFalse(Hit(head)); Assert.AreEqual(240,em.GetComponentData<Health>(head).Current);
        }
        [Test] public void Boss001_PlayerPropagationRemainsEligible()
        {
            var l=default(EnemyLaunchState); EnemyLaunchTransition.Begin(ref l,EnemyLaunchCause.EnemyCollision,10,EnemyLaunchOwner.Player);
            em.SetComponentData(source,l); Assert.IsTrue(Hit(head));
            Assert.That(em.GetComponentData<BossImpactFeedback>(head).Hit, Is.EqualTo(BossHitCue.HeadDamage));
            Launch(EnemyLaunchCause.PlayerPunch);
            Assert.IsFalse(Hit(head, 10.1));
            Assert.That(em.GetComponentData<BossImpactFeedback>(head).Hit, Is.EqualTo(BossHitCue.HeadDamage));
        }
        [Test] public void Boss001_ExplosiveBodyContactRequestsOrdinaryDetonationOnlyWhileLaunched()
        {
            em.AddComponentData(source,new ExplosiveEnemyState());
            em.AddComponent<ExplosiveDetonationRequest>(source);
            em.SetComponentEnabled<ExplosiveDetonationRequest>(source,false);
            BossCollisionSystem.RequestExplosiveContact(em,source);
            Assert.IsTrue(em.IsComponentEnabled<ExplosiveDetonationRequest>(source));
            em.SetComponentEnabled<ExplosiveDetonationRequest>(source,false);
            em.SetComponentData(source,new ExplosiveEnemyState { HasExploded=1 });
            BossCollisionSystem.RequestExplosiveContact(em,source);
            Assert.IsFalse(em.IsComponentEnabled<ExplosiveDetonationRequest>(source));
            em.SetComponentData(source,new ExplosiveEnemyState());
            em.SetComponentData(source,default(EnemyLaunchState));
            BossCollisionSystem.RequestExplosiveContact(em,source);
            Assert.IsFalse(em.IsComponentEnabled<ExplosiveDetonationRequest>(source));
            Assert.AreEqual(240,em.GetComponentData<Health>(head).Current);
        }
        [Test] public void Boss003_RealFreshPunchReclaimsBossBodyAndReplacesMomentum()
        {
            Launch(EnemyLaunchCause.BossAttack); em.SetComponentData(source,new PhysicsVelocity { Linear=new float3(90,0,-90) });
            Assert.IsTrue(PunchResolution.TryApply(em,source,new PunchSpecification { Origin=float3.zero,Direction=math.forward(),Range=3,Radius=2,
                Cause=EnemyLaunchCause.PlayerPunch,AffectLaunched=1,Strength=90,Damage=10 }));
            Assert.AreEqual(EnemyLaunchOwner.Player,em.GetComponentData<EnemyLaunchState>(source).Owner);
            Assert.AreEqual(float3.zero,em.GetComponentData<PhysicsVelocity>(source).Linear); Assert.IsTrue(Hit(head));
        }
        [TestCase(BossPartKind.Head)] [TestCase(BossPartKind.LeftHand)]
        public void Boss002_PlayerPunchCannotAffectParts(BossPartKind kind)
        {
            var p=kind==BossPartKind.Head?head:left;
            Assert.IsFalse(PunchResolution.TryApply(em,p,new PunchSpecification { Direction=math.forward(),Range=100,Radius=100,
                AffectActive=1,AffectLaunched=1,AffectRecovering=1,ApplyDamage=1,Damage=9999,Cause=EnemyLaunchCause.PlayerPunch }));
            Assert.IsFalse(em.HasComponent<EnemyLaunchState>(p)); Assert.IsFalse(em.HasComponent<ExternalImpulse>(p));
        }
        [Test] public void Boss001_InvulnerabilityAndDuplicateContactsNeverBecomeDelayedDamage()
        {
            Assert.IsTrue(Hit(head)); Assert.IsFalse(Hit(head,20));
            Launch(EnemyLaunchCause.PlayerPunch); Assert.IsFalse(Hit(head,10.2)); Assert.IsFalse(Hit(head,30));
            Launch(EnemyLaunchCause.PlayerPunch); Assert.IsTrue(Hit(head,30));
            Assert.AreEqual(220,em.GetComponentData<Health>(head).Current);
        }
        [TestCase(EnemyLaunchOwner.Player,true)] [TestCase(EnemyLaunchOwner.Boss,false)] [TestCase(EnemyLaunchOwner.Enemy,false)]
        public void Boss001_DasherUsesSameEligibilityAndInvulnerability(EnemyLaunchOwner owner,bool expected)
        {
            var l=em.GetComponentData<EnemyLaunchState>(source); l.Owner=owner; em.SetComponentData(source,l);
            em.AddComponentData(source,new DasherSettings { BossDamage=12 });
            Assert.AreEqual(expected,DasherEnemyImpactSystem.ResolveBossContact(em,source,head,10,2,10,float3.zero,math.forward()));
            Assert.IsFalse(DasherEnemyImpactSystem.ResolveBossContact(em,source,head,10,2,20,float3.zero,math.forward()));
            Assert.AreEqual(expected?228:240,em.GetComponentData<Health>(head).Current);
        }
        [Test] public void Boss002_StaggerInterruptsActiveStrikeAndHasRepeatProtection()
        {
            Assert.IsTrue(Hit(left)); Assert.AreEqual(BossHandPhase.Staggered,em.GetComponentData<BossHand>(left).Phase);
            Assert.That(em.GetComponentData<BossImpactFeedback>(left).Hit, Is.EqualTo(BossHitCue.HandStun));
            Assert.That(em.GetComponentData<BossHand>(left).Duration, Is.EqualTo(tuning.StaggerDuration));
            Assert.IsFalse(em.HasComponent<Health>(left)); Assert.IsFalse(em.HasComponent<DeathRequest>(left));
            Launch(EnemyLaunchCause.PlayerPunch); Assert.IsFalse(Hit(left,10.2));
            Launch(EnemyLaunchCause.PlayerPunch); Assert.IsTrue(Hit(left,20));
        }

        [TestCase(BossAttack.Slam)]
        [TestCase(BossAttack.Lunge)]
        [TestCase(BossAttack.Sweep)]
        public void Boss002_HeavyStrikePlaysOnceAtLandingContactOrRecovery(BossAttack attack)
        {
            var root = new GameObject("Gatekeeper feedback test player");
            var bridge = root.AddComponent<PlayerEcsBridge>();
            PlayerBridgeRegistry.TryGetBridge(out var previous);
            PlayerBridgeRegistry.Register(bridge);
            try
            {
                int strikes = 0;
                var position = new float3(2f, tuning.HandHeight + 5f, 4f);
                var contactPosition = new float3(1f, 1f, 5f);
                var hand = new BossHand { Attack = attack, AttackSequence = 1, Phase = BossHandPhase.Active,
                    Direction = math.forward() };
                em.SetComponentData(left, hand);
                em.SetComponentData(left, LocalTransform.FromPosition(position));
                bridge.GatekeeperStrikeReceived += (kind, point, direction, contact) =>
                {
                    strikes++;
                    Assert.That(kind, Is.EqualTo(attack));
                    Assert.That(point.y, Is.EqualTo(-.88f).Within(.0001f));
                    Assert.That(point.x, Is.EqualTo(attack == BossAttack.Lunge ? contactPosition.x : position.x));
                    Assert.That(contact, Is.EqualTo(attack != BossAttack.Sweep));
                };
                var feedback = world.GetOrCreateSystem<BossPresentationSystem>();
                feedback.Update(world.Unmanaged);
                Assert.That(strikes, Is.Zero);
                if (attack == BossAttack.Slam)
                    em.SetComponentData(left, LocalTransform.FromPosition(new float3(position.x, tuning.HandHeight, position.z)));
                else if (attack == BossAttack.Lunge)
                {
                    hand.StrikeContactPosition = contactPosition;
                    hand.StrikeContactSequence = hand.AttackSequence;
                }
                else hand.Phase = BossHandPhase.Recovery;
                em.SetComponentData(left, hand);
                feedback.Update(world.Unmanaged);
                hand.Phase = BossHandPhase.Recovery;
                em.SetComponentData(left, hand);
                feedback.Update(world.Unmanaged);
                Assert.That(strikes, Is.EqualTo(1));
            }
            finally
            {
                PlayerBridgeRegistry.Unregister(bridge);
                if (previous != null) PlayerBridgeRegistry.Register(previous);
                Object.DestroyImmediate(root);
            }
        }

        [TestCase(BossAttack.Slam)]
        [TestCase(BossAttack.Lunge)]
        [TestCase(BossAttack.Sweep)]
        public void Boss008_AttackCurveKeepsTheAuthoredPhaseBoundaries(BossAttack attack)
        {
            float Pose(BossHandPhase phase, float t) => GatekeeperArmAnimationSystem.AttackPosePhase(attack, phase, t);
            Assert.That(Pose(BossHandPhase.Anticipation, 1f), Is.EqualTo(Pose(BossHandPhase.Active, 0f)).Within(.0001f));
            Assert.That(Pose(BossHandPhase.Active, 1f), Is.EqualTo(Pose(BossHandPhase.Recovery, 0f)).Within(.0001f));
            Assert.That(Pose(BossHandPhase.Anticipation, .30f), Is.LessThan(.45f * .30f));
            Assert.That(Pose(BossHandPhase.Recovery, .5f), Is.GreaterThan(.875f));
            if (attack == BossAttack.Slam) Assert.That(Pose(BossHandPhase.Active, .5f), Is.LessThan(.6f));
        }
        [Test] public void Boss004_BurstStopsAtEachThresholdAndCancelsBothHitboxes()
        {
            Assert.IsTrue(Hit(head,10,99999)); var b=em.GetComponentData<BossEncounter>(head);
            Assert.AreEqual(2,b.Stage); Assert.AreEqual(1,b.TransitionCount); Assert.AreEqual(BossCycle.Transition,b.Cycle);
            Assert.That(em.GetComponentData<Health>(head).Current,Is.EqualTo(160).Within(.001f));
            Assert.AreEqual(BossHandPhase.Returning,em.GetComponentData<BossHand>(left).Phase);
            Assert.AreEqual(BossHandPhase.Returning,em.GetComponentData<BossHand>(right).Phase);
            Launch(EnemyLaunchCause.PlayerPunch); Assert.IsFalse(Hit(head,20,99999));
            b.Cycle=BossCycle.Opening; em.SetComponentData(head,b); Launch(EnemyLaunchCause.PlayerPunch);
            Assert.IsTrue(Hit(head,30,99999)); b=em.GetComponentData<BossEncounter>(head); Assert.AreEqual(3,b.Stage); Assert.AreEqual(2,b.TransitionCount);
            Assert.That(em.GetComponentData<Health>(head).Current,Is.EqualTo(80).Within(.001f));
            b.Cycle=BossCycle.Opening; em.SetComponentData(head,b); Launch(EnemyLaunchCause.PlayerPunch); Assert.IsTrue(Hit(head,40,99999));
            Assert.AreEqual(BossCycle.Defeated,em.GetComponentData<BossEncounter>(head).Cycle);
        }
        [Test] public void Boss006_ReplenishmentStopsWithBossDeathAndDoesNotCreateExtraEntities()
        {
            em.AddComponentData(source,new BossCrowdMember { Encounter=head,ReplenishDelay=4 }); em.AddComponent<EnemyRespawnSettings>(source);
            var s=world.GetOrCreateSystem<BossCrowdReplenishmentSystem>(); s.Update(world.Unmanaged);
            Assert.AreEqual(1,em.GetComponentData<EnemyRespawnSettings>(source).Enabled);
            var b=em.GetComponentData<BossEncounter>(head); b.Cycle=BossCycle.Defeated; em.SetComponentData(head,b); s.Update(world.Unmanaged);
            Assert.AreEqual(0,em.GetComponentData<EnemyRespawnSettings>(source).Enabled);
        }
        [Test] public void Boss007_CrowdCompletionCannotWinAndHeadDefeatReportsOnce()
        {
            em.CreateEntity(typeof(EnemyWaveSequence),typeof(EnemyWaveEncounterComplete));
            var s=world.GetOrCreateSystemManaged<GauntletCompletionSystem>(); uint before=GauntletCompletionRegistry.Sequence;
            s.Update(); Assert.AreEqual(before,GauntletCompletionRegistry.Sequence);
            var b=em.GetComponentData<BossEncounter>(head); b.Cycle=BossCycle.Defeated; em.SetComponentData(head,b);
            s.Update(); s.Update(); Assert.AreEqual(before+1,GauntletCompletionRegistry.Sequence);
            BossEncounterReset.Reset(em); s.Update(); Assert.AreEqual(before+1,GauntletCompletionRegistry.Sequence);
        }
        [Test] public void Boss007_RestartClearsAllBossAndCrowdOwnership()
        {
            em.CreateEntity(typeof(MatchState)); em.AddComponentData(source,new EnemyWaveOwnership());
            var restart=world.GetOrCreateSystemManaged<GameRestartSystem>();
            Hit(head); Hit(left); em.GetBuffer<BossScatterHistory>(left).Add(new BossScatterHistory { Body=source,AttackSequence=3 });
            GameRestartRegistry.RequestRestart(); restart.Update();
            Assert.IsFalse(em.Exists(source)); Assert.AreEqual(240,em.GetComponentData<Health>(head).Current);
            var b=em.GetComponentData<BossEncounter>(head); Assert.AreEqual(1,b.Stage); Assert.AreEqual(0,b.AcceptedHits); Assert.AreEqual(0,b.InvulnerableUntil);
            Assert.AreEqual(0,em.GetBuffer<CollisionDamageHistory>(head).Length); Assert.AreEqual(0,em.GetBuffer<BossScatterHistory>(left).Length);
            Assert.AreEqual(BossHandPhase.Returning,em.GetComponentData<BossHand>(left).Phase);
        }
        [Test] public void Boss005_RoundedPerimeterIsContinuousAndAlwaysInsideBounds()
        {
            float3 previous=BossPerimeterRoute.Position(0,tuning);
            for(float d=.05f;d<400;d+=.05f)
            {
                float3 p=BossPerimeterRoute.Position(d,tuning);
                Assert.LessOrEqual(math.distance(previous,p),.051f); Assert.IsTrue(math.all(math.abs(p.xz-tuning.Center)<tuning.BoundsExtents-2)); previous=p;
            }
        }
        [Test] public void Boss005_HandRetargetCannotCarryItsEnlargedColliderOutOfBounds()
        {
            float radius=em.GetComponentData<BossPart>(left).Radius;
            float3 position=new float3(0,tuning.HandHeight,-tuning.BoundsExtents.y+radius+.05f);
            float3 incoming=new float3(0,0,-30);
            float dt=.02f;
            float3 limited=BossMotionSystem.LimitToBounds(position,incoming,dt,tuning,radius);
            Assert.Greater(limited.z,incoming.z);
            Assert.GreaterOrEqual(position.z+limited.z*dt,-tuning.BoundsExtents.y+radius-.0001f);
        }
        [TestCase(0)] [TestCase(1)] [TestCase(2)]
        public void Boss002_AttackLocksThePlayersPositionAcrossTheCourt(int attackIndex)
        {
            var player=em.CreateEntity(typeof(PlayerSnapshot));
            em.SetComponentData(head,LocalTransform.FromPosition(new float3(15,tuning.HeadHeight,13)));
            em.SetComponentData(left,LocalTransform.FromPosition(new float3(15,tuning.HandHeight,13)));
            em.SetComponentData(right,LocalTransform.FromPosition(new float3(17,tuning.HandHeight,13)));
            em.SetComponentData(left,new BossHand { Phase=BossHandPhase.Ready });
            em.SetComponentData(right,new BossHand { Phase=BossHandPhase.Ready });
            world.SetTime(new TimeData(1,.02f));
            var coordinator=world.GetOrCreateSystem<BossHandCoordinationSystem>();

            foreach(var target in new[]{new float3(20,0,18),new float3(-18,0,-16)})
            {
                em.SetComponentData(player,new PlayerSnapshot { Position=target,IsAvailable=true });
                em.SetComponentData(head,new BossEncounter { LeftHand=left,RightHand=right,Stage=1,
                    Cycle=BossCycle.Opening,Remaining=0,AttackIndex=attackIndex });
                em.SetComponentData(left,new BossHand { Phase=BossHandPhase.Ready });
                em.SetComponentData(right,new BossHand { Phase=BossHandPhase.Ready });
                coordinator.Update(world.Unmanaged);

                var hand=em.GetComponentData<BossHand>(left);
                Assert.AreEqual((BossAttack)attackIndex,hand.Attack);
                Assert.That(math.distance(hand.Target.xz,target.xz),Is.LessThan(.001f));
                em.SetComponentData(player,new PlayerSnapshot { Position=float3.zero,IsAvailable=true });
                coordinator.Update(world.Unmanaged);
                Assert.That(math.distance(em.GetComponentData<BossHand>(left).Target.xz,target.xz),Is.LessThan(.001f));
            }
        }
        [TestCase(0,.016666667f,2.65f)] [TestCase(1,.033333333f,5.25f)] [TestCase(2,.008333333f,7.85f)]
        public void Boss005ConstantSizedHandsStayInsideRoundBarrierAndFinishRecovery(int attack,float dt,float envelope)
        {
            tuning.HandCourtRadius=19; tuning.BoundsExtents=new float2(27);
            tuning.RouteExtents=new float2(18.29f); tuning.RouteCornerRadius=18.29f; em.SetComponentData(head,tuning);
            var player=em.CreateEntity(typeof(PlayerSnapshot));
            em.SetComponentData(player,new PlayerSnapshot { Position=new float3(0,0,-18.2f),IsAvailable=true });
            em.SetComponentData(head,LocalTransform.FromPosition(new float3(0,tuning.HeadHeight,18.29f)));
            foreach(var hand in new[]{left,right})
            {
                em.AddComponentData(hand,new GatekeeperHandFootprint { Radius=envelope });
                em.SetComponentData(hand,LocalTransform.FromPosition(new float3(0,tuning.HandHeight,18.95f-envelope)));
                em.SetComponentData(hand,new BossHand { Phase=BossHandPhase.Ready });
                em.SetComponentData(hand,new PhysicsVelocity { Linear=new float3(0,0,100) });
            }
            em.SetComponentData(head,new BossEncounter { LeftHand=left,RightHand=right,Stage=1,Cycle=BossCycle.Opening,AttackIndex=attack });
            var coordinator=world.GetOrCreateSystem<BossHandCoordinationSystem>(); var motor=world.GetOrCreateSystem<BossMotionSystem>();
            bool active=false,recovery=false,finished=false;
            for(int tick=0;tick<2400;tick++)
            {
                world.SetTime(new TimeData(tick*dt,dt)); coordinator.Update(world.Unmanaged);motor.Update(world.Unmanaged);em.CompleteAllTrackedJobs();
                foreach(var part in new[]{head,left,right})
                {
                    var transform=em.GetComponentData<LocalTransform>(part);
                    transform.Position+=em.GetComponentData<PhysicsVelocity>(part).Linear*dt;em.SetComponentData(part,transform);
                    if(part!=head)Assert.That(math.length(transform.Position.xz)+envelope,Is.LessThanOrEqualTo(19.0001f));
                }
                var current=em.GetComponentData<BossHand>(left); active|=current.Phase==BossHandPhase.Active; recovery|=current.Phase==BossHandPhase.Recovery;
                if(recovery&&(current.Phase==BossHandPhase.Ready||current.Phase==BossHandPhase.Shielding)){finished=true;break;}
            }
            Assert.That(active,Is.True);Assert.That(recovery,Is.True);Assert.That(finished,Is.True);
        }

        [Test] public void Boss001_HeadBounceTurnsAPlayerBoundShotSidewaysWithoutAddingSpeed()
        {
            float3 before=new float3(1,2,-12);
            float3 body=new float3(0,0,8), head=new float3(0,0,10), player=new float3(0,0,0);
            float3 after=BossHeadBounceSystem.Redirect(before,body,head,player,source.Index);
            Assert.That(math.dot(after.xz,math.normalizesafe((player-body).xz)),Is.LessThanOrEqualTo(.0001f));
            Assert.That(math.length(after.xz),Is.EqualTo(math.length(before.xz)).Within(.0001f));
            Assert.AreEqual(before.y,after.y);
            Assert.That(math.dot(after.xz,math.normalizesafe((body-head).xz)),Is.GreaterThanOrEqualTo(-.0001f));
        }
        [Test] public void Boss001_HeadBouncePreservesAlreadySafeSolverMotion()
        {
            float3 body=new float3(0,0,8), head=new float3(0,0,10), player=new float3(0,0,0);
            foreach(var before in new[]{new float3(0,1,8),new float3(0,1,0)})
                Assert.AreEqual(before,BossHeadBounceSystem.Redirect(before,body,head,player,source.Index));
        }
        [Test] public void Boss001_HeadBounceChoosesTheSideAwayFromTheHead()
        {
            float3 body=new float3(1,0,8), head=new float3(0,0,10), player=new float3(0,0,0);
            float3 after=BossHeadBounceSystem.Redirect(new float3(-2,0,-10),body,head,player,source.Index);
            Assert.That(math.dot(after.xz,math.normalizesafe((player-body).xz)),Is.LessThanOrEqualTo(.0001f));
            Assert.That(math.dot(after.xz,math.normalizesafe((body-head).xz)),Is.GreaterThanOrEqualTo(-.0001f));
        }
        [Test] public void Boss001_ExplosionAndGenericDamageCannotDamageOrLaunchParts()
        {
            em.CreateEntity(typeof(PlayerSnapshot));
            var explosive=em.CreateEntity(typeof(Enemy),typeof(LocalTransform),typeof(ExplosiveEnemySettings),typeof(ExplosiveEnemyState),
                typeof(ExplosiveDetonationRequest),typeof(EnemyLaunchState),typeof(DeathRequest),typeof(DamageRequest),typeof(ExternalImpulse),
                typeof(Health),typeof(EnemyDamageState));
            em.SetComponentData(explosive,LocalTransform.Identity);
            em.SetComponentData(explosive,new Health { Current=20,Max=20 });
            em.SetComponentData(explosive,new ExplosiveEnemySettings { Radius=5,Damage=9999,NormalEnemyKnockbackForce=20 });
            world.GetOrCreateSystemManaged<ExplosionResolutionSystem>().Update();
            Assert.AreEqual(240,em.GetComponentData<Health>(head).Current);
            foreach(var part in new[]{head,left,right}) Assert.IsFalse(em.HasComponent<EnemyLaunchState>(part));
            em.AddComponentData(head,new DamageRequest { Amount=99999 });
            world.GetOrCreateSystem<DamageApplicationSystem>().Update(world.Unmanaged);
            Assert.AreEqual(240,em.GetComponentData<Health>(head).Current);
        }
        [Test] public void Boss001_RangedProjectileCrossingHeadCannotDamageIt()
        {
            em.CreateEntity(typeof(PlayerSnapshot));
            var shot=em.CreateEntity(typeof(RangedProjectile),typeof(LocalTransform));
            em.SetComponentData(shot,LocalTransform.FromPosition(new float3(-1,0,0)));
            em.SetComponentData(shot,new RangedProjectile { Start=new float3(-1,0,0),Target=new float3(1,0,0),TravelDuration=1,Lifetime=10,MinimumAltitude=-10,Damage=9999 });
            world.SetTime(new TimeData(1,.5f)); world.GetOrCreateSystemManaged<RangedProjectileSystem>().Update();
            Assert.AreEqual(240,em.GetComponentData<Health>(head).Current); Assert.IsFalse(em.HasComponent<EnemyLaunchState>(head));
        }
    }
}
