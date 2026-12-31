using CrowdPunch.Components;
using CrowdPunch.Systems.Groups;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
namespace CrowdPunch.Systems.Combat
{
    [UpdateInGroup(typeof(GamePostPhysicsGroup))]
    [UpdateBefore(typeof(EnemyLaunchCollisionSystem))]
    [UpdateBefore(typeof(ExplosionResolutionSystem))]
    public partial struct ChickenCollisionSystem : ISystem
    {
        private struct Contact { public Entity Boss,Body; public float Impulse; }
        public void OnCreate(ref SystemState state) { state.RequireForUpdate<ChickenBoss>(); state.RequireForUpdate<SimulationSingleton>(); state.RequireForUpdate<EnemyLaunchSettings>(); }
        public void OnUpdate(ref SystemState state)
        {
            var contacts=new NativeList<Contact>(Allocator.TempJob);
            var job = new Collect { Bosses=SystemAPI.GetComponentLookup<ChickenBoss>(true),
                Enemies=SystemAPI.GetComponentLookup<Enemy>(true), World=SystemAPI.GetSingleton<PhysicsWorldSingleton>().PhysicsWorld,
                Contacts=contacts };
            if (SystemAPI.TryGetSingleton<PlanarCrowdStep>(out var planar) && planar.Active)
                LaunchContact.Dispatch(ref state, job, SystemAPI.GetSingletonBuffer<PlanarImpact>(true));
            else
                state.Dependency = job.Schedule(SystemAPI.GetSingleton<SimulationSingleton>(), state.Dependency);
            state.Dependency.Complete();
            var em=state.EntityManager; var settings=SystemAPI.GetSingleton<EnemyLaunchSettings>();
            // Kinematic/static solver contacts have no useful impulse. Use the motor's live sweep
            // and original gameplay mass, replacing any event for the same pair in this step.
            foreach (var (path, launch, body) in SystemAPI.Query<RefRO<AuthoritativeLaunchPath>, RefRO<EnemyLaunchState>>().WithEntityAccess())
            {
                Entity surface = path.ValueRO.Contact;
                if (!AuthoritativeLaunchPlan.Owns(em, body, launch.ValueRO) || !em.HasComponent<ChickenBoss>(surface)
                    || math.abs(path.ValueRO.ContactNormal.y) > .7f) continue;
                for (int i=contacts.Length-1;i>=0;i--)
                    if (contacts[i].Body==body && contacts[i].Boss==surface) contacts.RemoveAtSwapBack(i);
                contacts.Add(new Contact { Boss=surface, Body=body, Impulse=path.ValueRO.ContactImpulse });
            }
            foreach(var c in contacts)
            {
                if(!em.HasComponent<EnemyLaunchState>(c.Body) || em.IsComponentEnabled<RespawnRequest>(c.Body)) continue;
                var launch=em.GetComponentData<EnemyLaunchState>(c.Body);
                if(launch.Phase!=EnemyLaunchPhase.Launched) continue;
                ChickenDamageResolution.QueueBody(em,c.Boss,c.Body,c.Impulse,settings);
                // A boss-owned Exploder body is ineligible, but its ensuing blast remains eligible.
                BossCollisionSystem.RequestExplosiveContact(em,c.Body);
            }
            contacts.Dispose();
        }
        private struct Collect : ICollisionEventsJob, ILaunchContactListener
        {
            [ReadOnly] public ComponentLookup<ChickenBoss> Bosses;
            [ReadOnly] public ComponentLookup<Enemy> Enemies;
            [ReadOnly] public PhysicsWorld World;
            public NativeList<Contact> Contacts;
            public void Execute(CollisionEvent e) => Process(new LaunchContact(e));
            public void Process(LaunchContact e)
            {
                Entity boss=Bosses.HasComponent(e.EntityA)?e.EntityA:e.EntityB;
                Entity body=boss==e.EntityA?e.EntityB:e.EntityA;
                if(!Bosses.HasComponent(boss)||!Enemies.HasComponent(body)) return;
                var details=e.CalculateDetails(ref World);
                Contacts.Add(new Contact { Boss=boss,Body=body,Impulse=math.max(0,details.EstimatedImpulse) });
            }
        }
    }
}
