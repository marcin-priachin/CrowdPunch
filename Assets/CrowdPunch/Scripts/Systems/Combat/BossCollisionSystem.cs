using CrowdPunch.Components;
using CrowdPunch.Systems.Groups;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

namespace CrowdPunch.Systems.Combat
{
    [UpdateInGroup(typeof(GamePostPhysicsGroup))]
    [UpdateBefore(typeof(EnemyLaunchCollisionSystem)), UpdateBefore(typeof(DasherEnemyImpactSystem))]
    public partial struct BossCollisionSystem : ISystem
    {
        private struct Contact : System.IComparable<Contact>
        {
            public Entity Part, Body;
            public float Impulse, HeadDamage;
            public float3 Point, Normal;
            public byte ActiveHand;
            public uint Punch;

            public int CompareTo(Contact other) =>
                BossHitOrder.Compare(HeadDamage, Punch, Point, other.HeadDamage, other.Punch, other.Point);
        }
        public void OnCreate(ref SystemState state)
        { state.RequireForUpdate<BossEncounter>(); state.RequireForUpdate<SimulationSingleton>(); state.RequireForUpdate<EnemyLaunchSettings>(); }

        public void OnUpdate(ref SystemState state)
        {
            var contacts=new NativeList<Contact>(Allocator.TempJob);
            var job=new Collect { Parts=SystemAPI.GetComponentLookup<BossPart>(true),
                Hands=SystemAPI.GetComponentLookup<BossHand>(true), Enemies=SystemAPI.GetComponentLookup<Enemy>(true),
                World=SystemAPI.GetSingleton<PhysicsWorldSingleton>().PhysicsWorld, Contacts=contacts };
            if (SystemAPI.TryGetSingleton<PlanarCrowdStep>(out var planar) && planar.Active)
                LaunchContact.Dispatch(ref state, job, SystemAPI.GetSingletonBuffer<PlanarImpact>(true));
            else
                state.Dependency = job.Schedule(SystemAPI.GetSingleton<SimulationSingleton>(), state.Dependency);
            state.Dependency.Complete();
            var em=state.EntityManager; double now=SystemAPI.Time.ElapsedTime;
            var settings=SystemAPI.GetSingleton<EnemyLaunchSettings>();
            // Kinematic/static solver contacts have no useful impulse. Use the motor's live sweep
            // and original gameplay mass, replacing any event for the same pair in this step.
            foreach (var (path, launch, body) in SystemAPI.Query<RefRO<AuthoritativeLaunchPath>, RefRO<EnemyLaunchState>>().WithEntityAccess())
            {
                Entity surface = path.ValueRO.Contact;
                if (!AuthoritativeLaunchPlan.Owns(em, body, launch.ValueRO) || !em.HasComponent<BossPart>(surface)
                    || math.abs(path.ValueRO.ContactNormal.y) > .7f) continue;
                for (int i=contacts.Length-1;i>=0;i--)
                    if (contacts[i].Body==body && contacts[i].Part==surface) contacts.RemoveAtSwapBack(i);
                contacts.Add(new Contact { Part=surface, Body=body, Impulse=path.ValueRO.ContactImpulse, Point=path.ValueRO.ContactPoint, Normal=path.ValueRO.ContactNormal,
                    ActiveHand=(byte)(em.HasComponent<BossHand>(surface)&&em.GetComponentData<BossHand>(surface).Phase==BossHandPhase.Active?1:0) });
            }
            // Resolve incoming stagger before an active strike deliberately takes ownership.
            foreach(var c in contacts) if(em.GetComponentData<BossPart>(c.Part).Kind!=BossPartKind.Head) Hit(em,c,settings,now);
            foreach(var c in contacts) if(c.ActiveHand!=0) Scatter(em,c);
            // Every boss-caused ownership change is visible before head damage or ordinary propagation.
            // BOSS-001: rank after interception, while retaining every blocked contact for history.
            for (int i = 0; i < contacts.Length; i++)
            {
                var contact = contacts[i];
                if (em.GetComponentData<BossPart>(contact.Part).Kind != BossPartKind.Head
                    || !em.HasComponent<EnemyLaunchState>(contact.Body)) continue;
                var launch = em.GetComponentData<EnemyLaunchState>(contact.Body);
                contact.HeadDamage = em.HasComponent<DasherSettings>(contact.Body)
                    ? DasherEnemyImpactSystem.BossContactDamage(em, contact.Body, contact.Impulse, settings.MinimumDamageImpulse)
                    : EnemyCollisionDamage.Calculate(launch.LaunchDamage, contact.Impulse, settings);
                contact.Punch = launch.OriginatingPunchSequence;
                contacts[i] = contact;
            }
            if (contacts.Length > 1) contacts.AsArray().Sort();
            foreach (var c in contacts)
                if (c.HeadDamage > 0f)
                    BossImpactResolution.TryHit(em, c.Body, c.Part, c.Impulse, c.HeadDamage, now, c.Point, c.Normal);
            foreach(var c in contacts) RequestExplosiveContact(em,c.Body);
            contacts.Dispose();
        }

        internal static void RequestExplosiveContact(EntityManager em, Entity body)
        {
            // The body impact resolves first. Its ordinary detonation remains separate from boss damage.
            if(em.HasComponent<ExplosiveEnemyState>(body) && em.HasComponent<ExplosiveDetonationRequest>(body)
                && em.HasComponent<EnemyLaunchState>(body)
                && em.GetComponentData<EnemyLaunchState>(body).Phase==EnemyLaunchPhase.Launched
                && em.GetComponentData<ExplosiveEnemyState>(body).HasExploded==0)
                ExplosionResolutionSystem.RequestDetonation(em, body,
                    EnemyLaunchTransition.CaptureChain(em, body, em.GetComponentData<EnemyLaunchState>(body)));
        }

        private static void Hit(EntityManager em,Contact c,EnemyLaunchSettings settings,double now)
        {
            if(!em.HasComponent<EnemyLaunchState>(c.Body)) return;
            if(em.HasComponent<DasherSettings>(c.Body))
            {
                DasherEnemyImpactSystem.ResolveBossContact(em,c.Body,c.Part,c.Impulse,settings.MinimumDamageImpulse,now,c.Point,c.Normal);
                return;
            }
            float damage=EnemyCollisionDamage.Calculate(em.GetComponentData<EnemyLaunchState>(c.Body).LaunchDamage,c.Impulse,settings);
            BossImpactResolution.TryHit(em,c.Body,c.Part,c.Impulse,damage,now,c.Point,c.Normal);
        }

        private static void Scatter(EntityManager em,Contact c)
        {
            var part=em.GetComponentData<BossPart>(c.Part);
            var boss=em.GetComponentData<BossEncounter>(part.Encounter);
            if(boss.Cycle==BossCycle.Defeated || boss.Cycle==BossCycle.Transition
                || !em.HasComponent<EnemyLaunchState>(c.Body) || !em.HasComponent<EnemyTier>(c.Body)
                || ArmorHitResolution.IsProtected(em, c.Body)
                || !EnemyLaunchTransition.IsLaunchable(em.GetComponentData<EnemyTier>(c.Body))
                || em.IsComponentEnabled<RespawnRequest>(c.Body)) return;
            var launch=em.GetComponentData<EnemyLaunchState>(c.Body);
            if(launch.Phase==EnemyLaunchPhase.Defeated) return;
            var hand=em.GetComponentData<BossHand>(c.Part);
            var history=em.GetBuffer<BossScatterHistory>(c.Part);
            for(int i=0;i<history.Length;i++) if(history[i].Body==c.Body && history[i].AttackSequence==hand.AttackSequence) return;
            history.Add(new BossScatterHistory { Body=c.Body, AttackSequence=hand.AttackSequence });
            if (hand.Attack != BossAttack.Slam && hand.StrikeContactSequence != hand.AttackSequence)
            {
                hand.StrikeContactSequence = hand.AttackSequence;
                hand.StrikeContactPosition = c.Point;
                em.SetComponentData(c.Part, hand);
            }
            var t=em.GetComponentData<BossTuning>(part.Encounter);
            // Active interception starts a new boss launch even if this body was already player-owned.
            EnemyLaunchTransition.Begin(ref launch,EnemyLaunchCause.BossAttack,t.ScatterDamage);
            em.SetComponentData(c.Body,launch);
            var velocity=em.GetComponentData<PhysicsVelocity>(c.Body);
            float3 direction=em.GetComponentData<LocalTransform>(c.Body).Position-em.GetComponentData<LocalTransform>(c.Part).Position;
            direction.y=0; direction=math.normalizesafe(direction,hand.Direction);
            velocity.Linear.xz=direction.xz*math.max(t.ScatterSpeed,math.length(velocity.Linear.xz));
            velocity.Angular=0; em.SetComponentData(c.Body,velocity);
            if(em.HasComponent<DasherState>(c.Body))
            {
                var dash=em.GetComponentData<DasherState>(c.Body);
                dash.Phase=DasherPhase.Positioning; dash.PreservedLaunchedVelocity=velocity.Linear;
                em.SetComponentData(c.Body,dash);
            }
        }

        private struct Collect : ICollisionEventsJob, ILaunchContactListener
        {
            [ReadOnly] public ComponentLookup<BossPart> Parts;
            [ReadOnly] public ComponentLookup<BossHand> Hands;
            [ReadOnly] public ComponentLookup<Enemy> Enemies;
            [ReadOnly] public PhysicsWorld World;
            public NativeList<Contact> Contacts;
            public void Execute(CollisionEvent e) => Process(new LaunchContact(e));
            public void Process(LaunchContact e)
            {
                Entity p=Parts.HasComponent(e.EntityA)?e.EntityA:e.EntityB;
                Entity b=p==e.EntityA?e.EntityB:e.EntityA;
                if(!Parts.HasComponent(p)||!Enemies.HasComponent(b)) return;
                var d=e.CalculateDetails(ref World);
                Contacts.Add(new Contact { Part=p, Body=b, Impulse=math.max(0,d.EstimatedImpulse), Point=d.AverageContactPointPosition,
                    Normal=p==e.EntityA?-e.Normal:e.Normal,
                    ActiveHand=(byte)(Hands.HasComponent(p)&&Hands[p].Phase==BossHandPhase.Active?1:0) });
            }
        }
    }
}
