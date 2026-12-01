using CrowdPunch.Authoring;
using CrowdPunch.Components;
using Unity.Entities;

namespace CrowdPunch.Bakers
{
    public sealed class DragonBaker : Baker<DragonAuthoring>
    {
        public override void Bake(DragonAuthoring authoring)
        {
            if (authoring.settings == null) return;
            DependsOn(authoring.settings);
            var entity = GetEntity(TransformUsageFlags.Dynamic);
            AddComponent(entity, authoring.settings.Tuning);
            AddComponent<DragonFlameState>(entity);
            AddBuffer<DragonFlameClock>(entity);
            var mouth = AddBuffer<DragonMouthFrame>(entity);
            if (authoring.mouthFrames == null) return;
            var outletLifts = authoring.flameOutletLifts;
            bool hasOutletLifts = outletLifts != null && outletLifts.Length == authoring.mouthFrames.Length;
            for (int i = 0; i < authoring.mouthFrames.Length; i++)
                mouth.Add(new DragonMouthFrame
                {
                    Position = authoring.mouthFrames[i],
                    FlameOutletLift = hasOutletLifts ? outletLifts[i] : 0f
                });
        }
    }
}
