#if UNITY_6000_6
using System.Collections.Generic;
using CrowdPunch.Components;
using CrowdPunch.Systems.Groups;
using Unity.Collections;
using Unity.Entities;
using Unity.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace CrowdPunch.Systems.Presentation
{
    [CreateAfter(typeof(EntitiesGraphicsSystem))]
    [UpdateInGroup(typeof(GamePresentationGroup))]
    public partial class EnemyDeformationMeshRegistrationSystem : SystemBase
    {
        private struct RegisteredMesh
        {
            public BatchMeshID Id;
            public int Users;
        }

        private readonly Dictionary<EntityId, RegisteredMesh> registeredMeshes = new();
        private EntityQuery pendingMeshes;
        private EntityQuery releasedMeshes;
        // World system lookups are unavailable during teardown.
        private EntitiesGraphicsSystem graphics;

        protected override void OnCreate()
        {
            graphics = World.GetExistingSystemManaged<EntitiesGraphicsSystem>();
            pendingMeshes = SystemAPI.QueryBuilder()
                .WithAll<MaterialMeshInfo, EnemyDeformationMeshPending, RenderMeshArray>().Build();
            releasedMeshes = SystemAPI.QueryBuilder()
                .WithAll<EnemyDeformationMeshRegistration>().WithAbsent<EnemyDeformationMeshPending>().Build();
            RequireAnyForUpdate(pendingMeshes, releasedMeshes);
        }

        protected override void OnUpdate()
        {
            if (graphics == null || !graphics.Enabled || (pendingMeshes.IsEmpty && releasedMeshes.IsEmpty))
                return;

            using var commands = new EntityCommandBuffer(Allocator.Temp);
            // Entities Graphics 6.6.0 skips negative RenderMeshArray shared indices in
            // deformation. A runtime mesh ID bypasses that lookup and keeps the baked material.
            foreach (var (info, pending, entity) in SystemAPI
                         .Query<RefRW<MaterialMeshInfo>, EnabledRefRW<EnemyDeformationMeshPending>>()
                         .WithAll<RenderMeshArray>().WithEntityAccess())
            {
                if (info.ValueRO.Mesh < 0 && !info.ValueRO.HasMaterialMeshIndexRange)
                {
                    var mesh = EntityManager.GetSharedComponent<RenderMeshArray>(entity).GetMesh(info.ValueRO);
                    if (mesh == null)
                        continue;

                    EntityId key = mesh.GetEntityId();
                    if (!registeredMeshes.TryGetValue(key, out RegisteredMesh registration))
                    {
                        registration.Id = graphics.RegisterMesh(mesh);
                        if (registration.Id == BatchMeshID.Null)
                            continue;
                    }
                    registration.Users++;
                    registeredMeshes[key] = registration;
                    info.ValueRW.MeshID = registration.Id;
                    commands.AddComponent(entity, new EnemyDeformationMeshRegistration { Mesh = key });
                }

                pending.ValueRW = false;
            }

            // CP-LS-02 (LOOP-006/007): scene teardown strips the pending marker and
            // leaves the cleanup component so each registration can release its mesh.
            foreach (var (cleanup, entity) in SystemAPI.Query<RefRO<EnemyDeformationMeshRegistration>>()
                         .WithNone<EnemyDeformationMeshPending>()
                         .WithOptions(EntityQueryOptions.IgnoreComponentEnabledState)
                         .WithEntityAccess())
            {
                EntityId key = cleanup.ValueRO.Mesh;
                RegisteredMesh registration = registeredMeshes[key];
                if (--registration.Users == 0)
                {
                    graphics.UnregisterMesh(registration.Id);
                    registeredMeshes.Remove(key);
                }
                else
                {
                    registeredMeshes[key] = registration;
                }
                commands.RemoveComponent<EnemyDeformationMeshRegistration>(entity);
            }

            commands.Playback(EntityManager);
        }

        protected override void OnDestroy()
        {
            if (graphics != null)
                foreach (RegisteredMesh mesh in registeredMeshes.Values)
                    graphics.UnregisterMesh(mesh.Id);
        }
    }
}
#endif
