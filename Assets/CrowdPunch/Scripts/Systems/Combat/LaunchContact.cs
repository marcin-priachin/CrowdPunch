using CrowdPunch.Components;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;

namespace CrowdPunch.Systems.Combat
{
    internal interface ILaunchContactListener
    {
        void Process(LaunchContact contact);
    }

    // Keep Unity's stream-backed details lazy. A planar impulse is already solved
    // and excludes overlap correction, including after a same-step bank.
    internal readonly struct LaunchContact
    {
        private readonly CollisionEvent unity;
        private readonly PlanarImpact planar;

        public LaunchContact(CollisionEvent contact) { unity = contact; planar = default; }
        public LaunchContact(PlanarImpact contact) { planar = contact; unity = default; }

        private bool IsPlanar => planar.EntityA != Entity.Null;
        public bool SolvedApproach => IsPlanar && planar.Impulse > .01f;
        public Entity EntityA => IsPlanar ? planar.EntityA : unity.EntityA;
        public Entity EntityB => IsPlanar ? planar.EntityB : unity.EntityB;
        public int BodyIndexA => IsPlanar ? planar.BodyIndexA : unity.BodyIndexA;
        public int BodyIndexB => IsPlanar ? planar.BodyIndexB : unity.BodyIndexB;
        public float3 Normal => IsPlanar ? planar.Normal : unity.Normal;

        // The native stream is absent on accepted steps. Feed the listener
        // synchronously in its original post-physics system, before gameplay
        // consumes its output or changes launch state.
        public static void Dispatch<T>(ref SystemState state, T listener, DynamicBuffer<PlanarImpact> contacts)
            where T : struct, ILaunchContactListener
        {
            if (contacts.IsEmpty) return;
            state.Dependency.Complete();
            foreach (var contact in contacts) listener.Process(new LaunchContact(contact));
        }

        public struct Details
        {
            public float EstimatedImpulse;
            public float3 AverageContactPointPosition;
        }

        public Details CalculateDetails(ref PhysicsWorld world)
        {
            if (IsPlanar)
                return new Details { EstimatedImpulse = planar.Impulse, AverageContactPointPosition = planar.Point };

            var details = unity.CalculateDetails(ref world);
            return new Details { EstimatedImpulse = details.EstimatedImpulse,
                AverageContactPointPosition = details.AverageContactPointPosition };
        }
    }
}
