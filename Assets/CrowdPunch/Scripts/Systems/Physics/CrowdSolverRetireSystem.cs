using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;
using Unity.Physics;
using Unity.Physics.Systems;

namespace CrowdPunch.Systems.Physics
{
    // Unity Physics retains the body array at peak capacity. UpdateBodyIndexMap
    // scans that allocation, so a stale entry past the new end can overwrite a
    // live body's mapping. Retire only the disappearing tail while it is in range.
    [BurstCompile, UpdateInGroup(typeof(PhysicsInitializeGroup))]
    [CreateAfter(typeof(BuildPhysicsWorld))]
    public partial struct CrowdSolverRetireSystem : ISystem
    {
        private SystemHandle builder;

        public void OnCreate(ref SystemState state)
        {
            builder = state.WorldUnmanaged.GetExistingUnmanagedSystem<BuildPhysicsWorld>();
            state.RequireForUpdate<PhysicsWorldSingleton>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            var previous = SystemAPI.GetSingletonRW<PhysicsWorldSingleton>().ValueRW.PhysicsWorld;
            if (previous.NumBodies <= 1) return;
            var data = state.EntityManager.GetComponentData<BuildPhysicsWorldData>(builder);
            // The final slot is Unity's default static body.
            int next = data.DynamicEntityGroup.CalculateEntityCount() + data.StaticEntityGroup.CalculateEntityCount() + 1;
            if (next < previous.NumBodies)
                state.Dependency = new Retire { Bodies = previous.Bodies, First = next }.Schedule(state.Dependency);
        }

        [BurstCompile]
        private struct Retire : IJob
        {
            public NativeArray<RigidBody> Bodies;
            public int First;
            public void Execute()
            {
                for (int i = First; i < Bodies.Length; ++i) Bodies[i] = default;
            }
        }
    }
}
