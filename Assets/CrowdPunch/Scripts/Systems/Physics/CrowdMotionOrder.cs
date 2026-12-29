using CrowdPunch.Components;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;
using Unity.Physics;
using Unity.Physics.Systems;

namespace CrowdPunch.Systems.Physics
{
    // ExportPhysicsWorld writes motion arrays in ECS query order. Only that reader
    // needs the inverse permutation. CollisionEvent indices stay in solver order.
    [BurstCompile]
    internal struct CrowdMotionOrder : IJob
    {
        public NativeArray<MotionData> Motions;
        public NativeArray<MotionVelocity> Velocities;
        [ReadOnly] public NativeArray<CrowdSolverSlot> Slots;
        public bool Export;

        public void Execute()
        {
            for (int i = 0; i < Slots.Length; i++)
                if (Slots[i].ExportIndex != i)
                {
                    Copy(Motions, Velocities, Slots, Export);
                    return;
                }
        }

        public static void Copy(NativeArray<MotionData> motions, NativeArray<MotionVelocity> velocities,
            NativeArray<CrowdSolverSlot> slots, bool export)
        {
            using var oldMotions = new NativeArray<MotionData>(motions, Allocator.Temp);
            using var oldVelocities = new NativeArray<MotionVelocity>(velocities, Allocator.Temp);
            for (int i = 0; i < slots.Length; ++i)
            {
                int j = slots[i].ExportIndex;
                if (i == j) continue;
                int from = export ? i : j;
                int to = export ? j : i;
                motions[to] = oldMotions[from];
                velocities[to] = oldVelocities[from];
            }
        }

        public static JobHandle Schedule(PhysicsWorld world, DynamicBuffer<CrowdSolverSlot> slots,
            bool export, JobHandle input)
        {
            if (slots.Length < 2 || slots.Length != world.NumDynamicBodies) return input;
            return new CrowdMotionOrder { Velocities = world.MotionVelocities, Motions = world.MotionDatas,
                Slots = slots.AsNativeArray(), Export = export }.Schedule(input);
        }
    }

    [BurstCompile, UpdateInGroup(typeof(PhysicsSystemGroup))]
    [UpdateAfter(typeof(PhysicsSimulationGroup)), UpdateBefore(typeof(ExportPhysicsWorld))]
    public partial struct CrowdExportOrderSystem : ISystem
    {
        public void OnCreate(ref SystemState state) => state.RequireForUpdate<CrowdSolverSlot>();
        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            var world = SystemAPI.GetSingletonRW<PhysicsWorldSingleton>().ValueRW.PhysicsWorld;
            state.Dependency = CrowdMotionOrder.Schedule(world, SystemAPI.GetSingletonBuffer<CrowdSolverSlot>(true),
                true, state.Dependency);
        }
    }

    [BurstCompile, UpdateInGroup(typeof(PhysicsSystemGroup)), UpdateAfter(typeof(ExportPhysicsWorld))]
    public partial struct CrowdRestoreOrderSystem : ISystem
    {
        public void OnCreate(ref SystemState state) => state.RequireForUpdate<CrowdSolverSlot>();
        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            var world = SystemAPI.GetSingletonRW<PhysicsWorldSingleton>().ValueRW.PhysicsWorld;
            state.Dependency = CrowdMotionOrder.Schedule(world, SystemAPI.GetSingletonBuffer<CrowdSolverSlot>(true),
                false, state.Dependency);
        }
    }
}
