using CrowdPunch.Components;
using Unity.Mathematics;

namespace CrowdPunch.Utilities
{
    public enum GroundHazardParticleKind : byte { Smoke, Flame, Ember }

    public struct GroundHazardParticleSample
    {
        public float3 Position;
        public float Radius, Height, Opacity, Bend, Heading;
        public GroundHazardParticleKind Kind;
    }

    // GROUND-007: bounded, stateless presentation lanes reset with the existing wave clock.
    public static class GroundHazardParticleGeometry
    {
        public static int Count(in GroundHazard h, in GroundHazardState state)
        {
            if(state.Introduced==0)return 0;
            if(state.Phase==GroundHazardPhase.Inactive)return 2;
            float area=h.Shape==GroundHazardShape.Circle?math.PI*h.Radius*h.Radius:h.HalfSize.x*h.HalfSize.y*4;
            return state.Phase==GroundHazardPhase.Warning?math.clamp((int)math.ceil(area*.3f),4,10):math.clamp((int)math.ceil(area*.7f),8,20);
        }

        public static bool TrySample(in GroundHazard h, in GroundHazardState state, double now, int lane, out GroundHazardParticleSample sample)
        {
            sample=default;
            if(lane<0 || lane>=Count(h,state))return false;
            double phaseAge=math.max(0,now-state.WaveStartedAt);
            if(h.Operation==GroundHazardOperation.Periodic)
            {
                double cycle=math.max(.01,h.InactiveDuration+h.WarningDuration+h.ActiveDuration);
                phaseAge=(phaseAge+h.CycleOffset)%cycle;if(phaseAge<0)phaseAge+=cycle;
                if(state.Phase==GroundHazardPhase.Warning)phaseAge-=h.InactiveDuration;
                else if(state.Phase==GroundHazardPhase.Active)phaseAge-=h.InactiveDuration+h.WarningDuration;
            }
            uint seed = math.hash(new uint4(math.asuint(h.Position.x), math.asuint(h.Position.z), state.RunGeneration ^ (uint)state.WaveIndex, (uint)lane));
            bool active = state.Phase == GroundHazardPhase.Active;
            sample.Kind = !active ? GroundHazardParticleKind.Smoke
                : lane % 8 == 1 ? GroundHazardParticleKind.Ember
                : lane % 8 == 2 ? GroundHazardParticleKind.Smoke : GroundHazardParticleKind.Flame;
            bool flame = sample.Kind == GroundHazardParticleKind.Flame;
            bool ember = sample.Kind == GroundHazardParticleKind.Ember;
            float lifetime = flame ? .63f : ember ? 1.1f : state.Phase == GroundHazardPhase.Inactive ? 2.2f : 1.45f;
            float delay = flame ? 0f : Random(seed) * .28f;
            if (phaseAge < delay && !flame) return false;
            // Start the tongues together with the damaging phase. Stable anchors keep the
            // hottest parts of the patch readable as the smoke and embers recycle.
            double cycles = math.max(0, phaseAge - delay) / lifetime + (flame ? Random(seed) : 0f);
            double emission = math.floor(cycles);
            float age = (float)(cycles - emission);
            if (!flame) seed = math.hash(new uint2(seed, (uint)emission));

            float minimum = h.Shape == GroundHazardShape.Circle ? h.Radius : math.cmin(h.HalfSize);
            float size = flame ? .43f : ember ? .065f : state.Phase == GroundHazardPhase.Inactive ? .17f : .30f;
            float growth = !flame && !ember ? math.lerp(.65f, 1.25f, age) : 1f;
            sample.Radius = math.min(size * math.lerp(.8f, 1.25f, Random(seed + 1)) * growth,
                minimum * (flame ? .26f : .16f));
            float driftSpan = math.min(.12f, minimum * .08f);
            float margin = sample.Radius * 1.55f + driftSpan * 1.12f;
            float2 local;
            if (flame && lane == 0) local = 0;
            else if(h.Shape==GroundHazardShape.Circle)
            {float angle=Random(seed+2)*math.PI*2;local=new float2(math.cos(angle),math.sin(angle))*math.sqrt(Random(seed+3))*math.max(0,h.Radius-margin);}
            else local=(new float2(Random(seed+2),Random(seed+3))*2-1)*math.max(0,h.HalfSize-margin);
            float drift = driftSpan * math.sin(age * (flame ? 2f * math.PI : 3f) + Random(seed + 4) * 6f);
            local+=new float2(drift,-drift*.5f);
            float c=math.cos(h.Angle),s=math.sin(h.Angle);
            float2 world=new float2(c*local.x+s*local.y,-s*local.x+c*local.y);
            float rise = flame ? 0f : ember ? 2.55f : state.Phase == GroundHazardPhase.Inactive ? .40f : 1.10f;
            sample.Position = h.Position + new float3(world.x, .06f + age * rise, world.y);
            float pulse = .5f + .5f * math.sin(age * 2f * math.PI + Random(seed + 5) * 6f);
            float height = math.lerp(1.05f, 2.65f, math.saturate(minimum / 1.5f));
            sample.Height = flame ? height * math.lerp(.72f, 1f, Random(seed + 6)) * math.lerp(.76f, 1f, pulse) : sample.Radius * 2f;
            sample.Bend = math.sin(age * 2f * math.PI + Random(seed + 7) * 6f) * .35f;
            sample.Heading = h.Angle + Random(seed + 8) * (2f * math.PI);
            float peak = ember ? .9f : state.Phase == GroundHazardPhase.Inactive ? .10f : active ? .22f : .34f;
            sample.Opacity = flame ? math.lerp(.80f, 1f, pulse)
                : peak * math.smoothstep(0f, .12f, age) * (1f - math.smoothstep(.62f, 1f, age));
            return sample.Opacity>.002f;
        }

        private static float Random(uint seed)=> (math.hash(new uint2(seed,0x9e3779b9u))&0x00ffffffu)/16777216f;
    }
}
