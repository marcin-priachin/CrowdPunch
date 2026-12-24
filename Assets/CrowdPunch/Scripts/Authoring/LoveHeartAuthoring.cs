using UnityEngine;

namespace CrowdPunch.Authoring
{
    [DisallowMultipleComponent]
    public sealed class LoveHeartAuthoring : MonoBehaviour
    {
        [Min(.1f), Tooltip("Seconds available to hit the heart. A heart already flying to the player is safe.")]
        public float lifetimeSeconds = 30f;
        [Min(.1f)] public float warningSeconds = 5f;
        [Min(.1f)] public float hitRadius = 1.35f;
        [Min(.1f)] public float cruiseSpeed = 4.5f;
        [Min(.1f)] public float escapeSpeed = 24f;

        [Header("Campaign entrance")]
        [Tooltip("Leave empty to start in flight, as in Legacy 35.")]
        public EnemyWaveSequenceAuthoring sequence;
        [Min(1)] public int wave = 1;
        [Min(1)] public int batch = 1;
        [Tooltip("Spawn motion used by the Love Heart Animator. Its length determines when targeting opens.")]
        public AnimationClip spawnClip;
    }
}
