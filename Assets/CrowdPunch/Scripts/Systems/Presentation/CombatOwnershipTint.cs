using CrowdPunch.Components;
using CrowdPunch.Configuration;
using UnityEngine;

namespace CrowdPunch.Systems.Presentation
{
    internal static class CombatOwnershipTint
    {
        private static readonly int PlayerProjectileTintId = Shader.PropertyToID("_PlayerProjectileTint");

        internal static Color PlayerProjectileColor(CombatVfxLibrary library)
        {
            Color color = library != null ? library.PlayerOwnedProjectileTint : CombatVfxLibrary.DefaultPlayerOwnedProjectileTint;
            color.a = 1f;
            return color;
        }

        internal static Color AttackAccent(EnemyLaunchOwner owner, CombatVfxLibrary library)
            => owner == EnemyLaunchOwner.Player ? PlayerProjectileColor(library) : Color.clear;

        internal static float PlayerTintWeight(EnemyLaunchOwner owner)
            => owner == EnemyLaunchOwner.Player ? 1f : 0f;

        internal static void SetShaderTint(MaterialPropertyBlock properties, CombatVfxLibrary library)
            => properties.SetColor(PlayerProjectileTintId, PlayerProjectileColor(library));

        internal static Color Blend(Color original, Color accent, float strength)
        {
            accent.a *= strength;
            var tinted = Color.Lerp(original, accent, accent.a);
            tinted.a = original.a;
            return tinted;
        }
    }
}
