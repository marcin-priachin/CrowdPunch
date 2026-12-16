using CrowdPunch.Mono.Player;
using Unity.Entities;

namespace CrowdPunch.Systems.Groups
{
    /// <summary>
    /// Runs visual synchronization after simulation.
    /// </summary>
    [UpdateInGroup(typeof(PresentationSystemGroup))]
    [UpdateBefore(typeof(Unity.Rendering.DeformationsInPresentation))]
    public partial class GamePresentationGroup : ComponentSystemGroup
    {
        protected override void OnUpdate()
        {
            base.OnUpdate();
            // Mono LateUpdate has already run. Submit this frame's accents before rendering.
            if (World == World.DefaultGameObjectInjectionWorld && PlayerBridgeRegistry.TryGetBridge(out var bridge))
                bridge.FinishPresentation();
        }
    }
}
