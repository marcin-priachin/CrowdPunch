using CrowdPunch.Components;
using CrowdPunch.Systems.Combat;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Physics.Systems;

namespace CrowdPunch.Systems.Physics
{
    // COMBAT-003/012. Unity sorts and batches constraints by body index. Assign enemy
    // slots by geometry before pair generation so a different chunk order cannot
    // reverse the solve through a compressed line. Leave non-enemy slots alone.
    [BurstCompile, UpdateInGroup(typeof(PhysicsSystemGroup))]
    [UpdateAfter(typeof(PhysicsInitializeGroup)), UpdateBefore(typeof(PhysicsSimulationGroup))]
    public partial struct CrowdSolverOrderSystem : ISystem
    {
        public void OnCreate(ref SystemState state)
        {
            state.EntityManager.CreateEntity(typeof(CrowdSolverSlot));
            state.RequireForUpdate<PhysicsWorldSingleton>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // Planar contacts already reference the original export slots.
            if (SystemAPI.TryGetSingleton<PlanarCrowdStep>(out var planar) && planar.Active) return;
            var world = SystemAPI.GetSingletonRW<PhysicsWorldSingleton>().ValueRW.PhysicsWorld;
            var step = SystemAPI.TryGetSingleton<PhysicsStep>(out var settings) ? settings : PhysicsStep.Default;
            var slots = SystemAPI.GetSingletonBuffer<CrowdSolverSlot>();
            if (SystemAPI.QueryBuilder().WithAll<Enemy>().Build().IsEmptyIgnoreFilter)
            {
                slots.Clear();
                return;
            }
            slots.ResizeUninitialized(world.NumDynamicBodies);
            if (slots.IsEmpty) return;
            bool sort = world.NumJoints == 0 && !step.IncrementalDynamicBroadphase
                && step.SimulationType == SimulationType.UnityPhysics && world.NumDynamicBodies > 1;
            state.Dependency = new OrderBodies
            {
                Bodies = world.DynamicBodies, Motions = world.MotionDatas, Velocities = world.MotionVelocities,
                Slots = slots.AsNativeArray(),
                Enemies = SystemAPI.GetComponentLookup<Enemy>(true),
                // Joints and incremental trees retain their own body indices.
                Sort = sort
            }.Schedule(state.Dependency);
            // The parallel broadphase also needs its branch ranges regenerated.
            if (!sort) return;
            state.Dependency = world.CollisionWorld.ScheduleUpdateDynamicTree(ref world, SystemAPI.Time.DeltaTime,
                step.Gravity, state.Dependency, step.MultiThreaded != 0);
            state.Dependency = new RefreshIndices { World = world }.Schedule(state.Dependency);
        }

        [BurstCompile]
        private struct RefreshIndices : IJob
        {
            public PhysicsWorld World;
            public void Execute() => World.CollisionWorld.UpdateBodyIndexMap();
        }

        private struct Key : System.IComparable<Key>
        {
            public float3 Position, Velocity;
            public int Index;
            public int CompareTo(Key other)
            {
                int order = ImpactPriority.ComparePosition(Position, other.Position);
                if (order != 0) return order;
                order = ImpactPriority.ComparePosition(Velocity, other.Velocity);
                return order != 0 ? order : Index.CompareTo(other.Index);
            }
        }

        [BurstCompile]
        private struct OrderBodies : IJob
        {
            public NativeArray<RigidBody> Bodies;
            public NativeArray<MotionData> Motions;
            public NativeArray<MotionVelocity> Velocities;
            public NativeArray<CrowdSolverSlot> Slots;
            [ReadOnly] public ComponentLookup<Enemy> Enemies;
            public bool Sort;

            public void Execute()
            {
                var bodies = Bodies;
                using var keys = new NativeList<Key>(Slots.Length, Allocator.Temp);
                using var indices = new NativeList<int>(Slots.Length, Allocator.Temp);
                for (int i = 0; i < Slots.Length; ++i)
                {
                    float3 v = Velocities[i].LinearVelocity;
                    Slots[i] = new CrowdSolverSlot { ExportIndex = i, Incoming = v };
                    if (!Sort || !Enemies.HasComponent(bodies[i].Entity)) continue;
                    keys.Add(new Key { Position = bodies[i].WorldFromBody.pos, Velocity = v, Index = i });
                    indices.Add(i);
                }
                if (keys.Length < 2) return;
                keys.AsArray().Sort();
                bool changed = false;
                for (int i = 0; i < keys.Length; i++)
                {
                    changed |= indices[i] != keys[i].Index;
                    Slots[indices[i]] = new CrowdSolverSlot { ExportIndex = keys[i].Index, Incoming = keys[i].Velocity };
                }
                if (!changed) return;
                using var before = new NativeArray<RigidBody>(bodies, Allocator.Temp);
                for (int i = 0; i < indices.Length; i++) bodies[indices[i]] = before[keys[i].Index];
                CrowdMotionOrder.Copy(Motions, Velocities, Slots, false);
            }
        }
    }
}
